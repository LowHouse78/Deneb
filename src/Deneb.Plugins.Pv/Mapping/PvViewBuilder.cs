using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Model;
using Deneb.Plugins.Pv.Wattpilot;

namespace Deneb.Plugins.Pv.Mapping;

/// <summary>Baut aus dem Stand der Anlagen die Daten für Kachel und Detailansicht (reine Funktionen).</summary>
internal static class PvViewBuilder
{
    public static PvTileData Tile(PvSourceData s, DateTimeOffset fetchedAt, DateTimeOffset now, TimeSpan staleAfter) => new(
        fetchedAt,
        Now(s, now, staleAfter),
        Energy(s, now).TodayWh,
        s.Systems.Count,
        s.Systems.Count(x => x.IsFresh(now, staleAfter)),
        VehicleSummary(s));

    public static PvDetailData Detail(
        PvSourceData s,
        DateTimeOffset fetchedAt,
        DateTimeOffset now,
        TimeSpan staleAfter,
        IReadOnlyList<PowerSample> today)
    {
        var day = Day(BerlinTime.StartOfDay(now), today, now);
        return new PvDetailData(
            fetchedAt,
            Now(s, now, staleAfter),
            Energy(s, now),
            Battery(s, now, staleAfter),
            Vehicle(s, day.VehicleWh),
            [.. s.Systems.Select(x => System(x, now, staleAfter))],
            day,
            s.Sources);
    }

    /// <summary>
    /// Momentanwerte über alle erreichbaren Anlagen. Gesamtverbrauch = Netz am Zähler + Wechselstromleistung aller
    /// Wechselrichter; der Datamanager mit Zähler kennt die übrigen Anlagen nicht, sein P_Load ist deshalb falsch.
    /// Die Wallbox hängt hinter dem Zähler: Ihre Leistung steckt im Gesamtverbrauch, der Hausverbrauch ist der Rest.
    /// </summary>
    internal static PvPowerNow Now(PvSourceData s, DateTimeOffset now, TimeSpan staleAfter)
    {
        double? vehicle = s.Wallbox is { IsCurrent: true, Status.PowerW: { } charging } ? Math.Max(0, charging) : null;
        var fresh = s.Systems.Where(x => x.IsFresh(now, staleAfter)).ToList();
        if (fresh.Count == 0)
        {
            return new PvPowerNow(null, null, null, null, Round(vehicle), null, null, null, null, null, Complete: false);
        }

        var pv = fresh.Sum(x => x.Flow!.Site?.PvPower ?? 0);
        var grid = fresh.Select(x => x.Flow!.Site?.GridPower).FirstOrDefault(g => g is not null);
        var ac = fresh.Sum(AcPower);
        double? load = grid is { } g ? Math.Max(0, g + ac) : null;
        double? home = load is { } l ? Math.Max(0, l - (vehicle ?? 0)) : null;

        var batteries = fresh.Select(x => x.Flow!.Site?.BatteryPower).Where(b => b is not null).ToList();
        double? battery = batteries.Count == 0 ? null : batteries.Sum();
        var soc = fresh
            .SelectMany(x => x.Flow!.Inverters?.Values ?? [])
            .Select(i => i.StateOfCharge)
            .FirstOrDefault(v => v is not null);

        int? autarky = load is > 0 && grid is { } imp ? Percent(1 - Math.Max(0, imp) / load.Value) : null;
        int? selfConsumption = pv > 0 && grid is { } exp ? Percent(1 - Math.Max(0, -exp) / pv) : null;

        return new PvPowerNow(
            fresh.Max(x => x.PowerFlow.LastSuccess),
            Round(pv),
            Round(load),
            Round(home),
            Round(vehicle),
            Round(grid),
            Round(battery),
            soc is { } v ? Math.Round(v, 1) : null,
            autarky,
            selfConsumption,
            Complete: fresh.Count == s.Systems.Count);
    }

    /// <summary>Erträge laut Wechselrichtern; Tages- und Jahreswerte nur aus Abrufen desselben Tags bzw. Jahrs.</summary>
    internal static PvEnergyTotals Energy(PvSourceData s, DateTimeOffset now)
    {
        var known = s.Systems.Where(x => x.Flow is not null && x.PowerFlow.LastSuccess is not null).ToList();
        return new PvEnergyTotals(
            Sum(known.Where(x => BerlinTime.SameDay(x.PowerFlow.LastSuccess!.Value, now)).Select(EnergyDay)),
            Sum(known.Where(x => BerlinTime.SameYear(x.PowerFlow.LastSuccess!.Value, now)).Select(x => x.Flow!.Site?.EnergyYear)),
            Sum(known.Select(x => x.Flow!.Site?.EnergyTotal)));
    }

    internal static PvBatteryInfo? Battery(PvSourceData s, DateTimeOffset now, TimeSpan staleAfter)
    {
        var system = s.Systems.FirstOrDefault(x => x.HasBattery);
        if (system is null)
        {
            return null;
        }
        var fresh = system.IsFresh(now, staleAfter);
        var flow = system.Flow!;
        var inverter = (flow.Inverters?.Values ?? []).FirstOrDefault(i => i.StateOfCharge is not null);
        var controller = system.Storage.Value?.Data.Values.Select(d => d.Controller).FirstOrDefault(c => c is not null);
        var model = string.Join(' ', new[] { controller?.Details?.Manufacturer, controller?.Details?.Model }.Where(p => !string.IsNullOrWhiteSpace(p)));
        var rawMode = fresh ? inverter?.BatteryMode : null;

        return new PvBatteryInfo(
            system.System.Id,
            fresh && inverter?.StateOfCharge is { } soc ? Math.Round(soc, 1) : null,
            fresh ? Round(flow.Site?.BatteryPower) : null,
            PvLabels.BatteryMode(rawMode),
            rawMode,
            Round(controller?.CapacityMaximum ?? controller?.DesignedCapacity),
            controller?.CellTemperature is { } t ? Math.Round(t, 1) : null,
            model.Length == 0 ? null : model);
    }

    internal static PvSystemInfo System(SystemSources x, DateTimeOffset now, TimeSpan staleAfter)
    {
        var fresh = x.IsFresh(now, staleAfter);
        var flow = x.Flow;
        var flowInverters = flow?.Inverters ?? new Dictionary<string, Fronius.Dtos.PowerFlowInverter>();
        var infos = x.Inverters.Value?.Data ?? new Dictionary<string, Fronius.Dtos.InverterInfo>();
        var keys = flowInverters.Keys.Union(infos.Keys).Order(StringComparer.Ordinal).ToList();

        var inverters = keys.Select(key =>
        {
            flowInverters.TryGetValue(key, out var live);
            infos.TryGetValue(key, out var info);
            return new PvInverterInfo(
                key,
                fresh ? Round(live?.Power ?? 0) : null,
                Round(info?.PeakPower),
                PvLabels.InverterState(info?.StatusCode),
                info?.StatusCode,
                info?.ErrorCode);
        }).ToList();

        var today = x.PowerFlow.LastSuccess is { } at && BerlinTime.SameDay(at, now) ? EnergyDay(x) : null;
        return new PvSystemInfo(
            x.System.Id,
            x.System.DisplayName,
            fresh,
            x.PowerFlow.LastSuccess,
            flow?.Site?.Mode,
            x.HasMeter,
            x.HasBattery,
            fresh ? Round(flow!.Site?.PvPower ?? 0) : null,
            fresh ? Round(AcPower(x)) : null,
            Wh(today),
            Wh(flow?.Site?.EnergyTotal),
            inverters);
    }

    /// <summary>Wallbox auf der Kachel; <c>null</c> ohne Wallbox.</summary>
    internal static PvVehicleSummary? VehicleSummary(PvSourceData s)
    {
        if (!s.HasWallbox)
        {
            return null;
        }
        var w = s.Wallbox!;
        var state = VehicleState(w);
        return new PvVehicleSummary(
            state,
            w.IsCurrent && w.Status!.PowerW is { } p ? Round(Math.Max(0, p)) : null,
            w.IsCurrent && CarPresent(state) ? Wh(w.Status!.SessionWh) : null);
    }

    /// <summary>Wallbox in der Detailansicht; <c>null</c> ohne Wallbox. Ohne Verbindung: letzter bekannter Stand.</summary>
    internal static PvVehicleInfo? Vehicle(PvSourceData s, long? todayWh)
    {
        if (!s.HasWallbox)
        {
            return null;
        }
        var w = s.Wallbox!;
        var st = w.Status;
        var current = w.IsCurrent;
        var state = VehicleState(w);
        var phases = state == VehicleChargeState.Charging
            ? st!.PhaseCurrentsA.Where(a => a is > 0.5).Select(a => a!.Value).ToList()
            : [];

        return new PvVehicleInfo(
            s.WallboxName,
            current,
            w.UpdatedAt,
            state,
            st?.CarState,
            current && st!.PowerW is { } p ? Round(Math.Max(0, p)) : null,
            phases.Count > 0 ? phases.Count : null,
            phases.Count > 0 ? Math.Round(phases.Max(), 1) : null,
            current ? st!.AllowedCurrentA : null,
            current && CarPresent(state) ? Wh(st!.SessionWh) : null,
            todayWh,
            Wh(st?.TotalWh),
            PvLabels.ChargeMode(st?.LogicMode),
            st?.ErrorCode,
            PvLabels.Device(w.DeviceType, w.Firmware),
            current ? null : w.LastError);
    }

    private static VehicleChargeState VehicleState(WattpilotState w) =>
        w.IsCurrent ? PvLabels.VehicleState(w.Status!.CarState) : VehicleChargeState.Offline;

    /// <summary>Ein Fahrzeug steckt an der Wallbox (nur dann ist „seit Anstecken“ sinnvoll).</summary>
    private static bool CarPresent(VehicleChargeState state) =>
        state is VehicleChargeState.Charging or VehicleChargeState.Waiting or VehicleChargeState.Complete or VehicleChargeState.Error;

    /// <summary>Tagesverlauf: Punkte ab Tagesbeginn und daraus berechnete Energien.</summary>
    internal static PvDayHistory Day(DateTimeOffset dayStart, IReadOnlyList<PowerSample> samples, DateTimeOffset now)
    {
        var bucket = PowerHistory.BucketSize;
        var points = samples.Where(p => p.Start >= dayStart && p.Start <= now).OrderBy(p => p.Start).ToList();

        double? pvWh = null, loadWh = null, vehicleWh = null, importWh = null, exportWh = null;
        foreach (var p in points)
        {
            // Abgeschlossene Abschnitte zählen voll, der laufende nur bis jetzt.
            var hours = Math.Clamp((now - p.Start).TotalHours, 0, bucket.TotalHours);
            pvWh = Accumulate(pvWh, p.PvW, hours);
            loadWh = Accumulate(loadWh, p.LoadW, hours);
            vehicleWh = Accumulate(vehicleWh, p.VehicleW, hours);
            importWh = Accumulate(importWh, p.GridImportW, hours);
            exportWh = Accumulate(exportWh, p.GridExportW, hours);
        }

        int? autarky = loadWh is > 0 && importWh is { } imp ? Percent(1 - imp / loadWh.Value) : null;
        int? selfConsumption = pvWh is > 0 && exportWh is { } exp ? Percent(1 - exp / pvWh.Value) : null;

        PvHistorySource? source = points.Count == 0 ? null
            : points.All(p => p.FromArchive) ? PvHistorySource.Archive
            : points.Any(p => p.FromArchive) ? PvHistorySource.Mixed
            : PvHistorySource.Recorded;

        return new PvDayHistory(
            dayStart,
            BerlinTime.StartOfDay(BerlinTime.DayOf(dayStart).AddDays(1)),
            source,
            (int)bucket.TotalMinutes,
            points.FirstOrDefault()?.Start,
            Wh(pvWh),
            Wh(loadWh),
            Wh(vehicleWh),
            Wh(importWh),
            Wh(exportWh),
            autarky,
            selfConsumption,
            [.. points.Select(p => new PvHistoryPoint(
                p.Start,
                Round(p.PvW),
                Round(p.LoadW),
                Round(p.LoadW is { } load ? Math.Max(0, load - (p.VehicleW ?? 0)) : null),
                Round(p.VehicleW),
                Difference(p.GridImportW, p.GridExportW),
                Difference(p.BatteryDischargeW, p.BatteryChargeW),
                p.Soc is { } soc ? Math.Round(soc, 1) : null))]);
    }

    /// <summary>Wechselstromleistung aller Wechselrichter einer Anlage (− = Aufnahme, z. B. Hybrid lädt aus dem Netz).</summary>
    private static double AcPower(SystemSources x) => (x.Flow?.Inverters?.Values ?? []).Sum(i => i.Power ?? 0);

    private static double? EnergyDay(SystemSources x) =>
        x.Flow?.Site?.EnergyDay ?? x.Flow?.Inverters?.Values.Sum(i => i.EnergyDay);

    private static double? Accumulate(double? sum, double? watts, double hours) =>
        watts is { } w ? (sum ?? 0) + w * hours : sum;

    private static int? Difference(double? plus, double? minus) =>
        plus is null && minus is null ? null : Round((plus ?? 0) - (minus ?? 0));

    private static long? Sum(IEnumerable<double?> values)
    {
        var present = values.Where(v => v is not null).ToList();
        return present.Count == 0 ? null : Wh(present.Sum());
    }

    private static int Percent(double ratio) => (int)Math.Round(Math.Clamp(ratio, 0, 1) * 100, MidpointRounding.AwayFromZero);

    private static int? Round(double? value) => value is { } v ? (int)Math.Round(v, MidpointRounding.AwayFromZero) : null;

    private static long? Wh(double? value) => value is { } v ? (long)Math.Round(v, MidpointRounding.AwayFromZero) : null;
}
