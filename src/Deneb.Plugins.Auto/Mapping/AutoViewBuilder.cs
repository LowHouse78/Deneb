using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota.Dtos;

namespace Deneb.Plugins.Auto.Mapping;

/// <summary>Baut aus dem Stand der Endpunkte die Daten für Kachel und Detailansicht (reine Funktionen).</summary>
internal static class AutoViewBuilder
{
    /// <param name="mileage">Laufleistung; braucht den Verlauf und wird deshalb vom Plugin berechnet.</param>
    public static AutoTileData Tile(AutoSourceData s, DateTimeOffset fetchedAt, MileageInfo? mileage = null) =>
        new(fetchedAt, s.VehicleReportedAt, Charging(s, Notifications(s)), Range(s), mileage);

    /// <param name="mileage">Laufleistung; braucht den Verlauf und wird deshalb vom Plugin berechnet.</param>
    public static AutoDetailData Detail(AutoSourceData s, DateTimeOffset fetchedAt, MileageInfo? mileage = null)
    {
        var notifications = Notifications(s);
        return new AutoDetailData(
            fetchedAt,
            s.VehicleReportedAt,
            VinSuffix(s),
            Charging(s, notifications),
            Range(s),
            Location(s.Location.Value),
            Vehicle(s.VehicleStatus.Value),
            Climate(s.Climate.Value),
            Odometer(s),
            mileage,
            Warnings(s),
            NotificationSummary(notifications),
            notifications,
            ServiceHistory(s.ServiceHistory.Value),
            s.Sources);
    }

    internal static ChargingInfo? Charging(AutoSourceData s, IReadOnlyList<NotificationItem>? notifications)
    {
        var e = s.Electric.Value;
        var t = s.Telemetry.Value;
        if (e is null && t is null)
        {
            return null;
        }
        var raw = e?.ChargingStatus ?? t?.ChargingStatus;
        var state = State(raw);
        var lastEvent = notifications?.FirstOrDefault(n => n.Kind == NotificationKind.Charging);
        return new ChargingInfo(e?.BatteryLevel ?? t?.BatteryLevel, state, raw, lastEvent, EstimatedFullAt(e, state));
    }

    /// <summary>Das Fahrzeug hat zuletzt gemeldet, dass es lädt.</summary>
    internal static bool IsCharging(AutoSourceData s) =>
        State(s.Electric.Value?.ChargingStatus ?? s.Telemetry.Value?.ChargingStatus) == ChargingState.Charging;

    private static ChargingState State(string? chargingStatus) => chargingStatus?.ToLowerInvariant() switch
    {
        "none" => ChargingState.NotCharging,
        "charging" => ChargingState.Charging,
        _ => ChargingState.Unknown,
    };

    /// <summary>Höchstens ein Tag; größere Werte sind Platzhalter (65535 außerhalb des Ladens).</summary>
    private const int MaxRemainingChargeMinutes = 24 * 60;

    /// <summary>
    /// Meldezeit + Restladezeit. Die Restladezeit gilt ab der Meldung des Fahrzeugs, nicht ab dem Abruf – die Daten
    /// können Stunden alt sein. Deshalb eine Uhrzeit statt „noch 1 h 40 min“.
    /// </summary>
    private static DateTimeOffset? EstimatedFullAt(ElectricStatus? e, ChargingState state)
    {
        if (state != ChargingState.Charging || e?.RemainingChargeTime is not { } minutes
            || minutes is <= 0 or > MaxRemainingChargeMinutes)
        {
            return null;
        }
        return (e.DcmTimestamp ?? e.LastUpdateTimestamp)?.AddMinutes(minutes);
    }

    internal static RangeInfo? Range(AutoSourceData s)
    {
        var withAc = s.Electric.Value?.EvRangeWithAc?.Value ?? s.Telemetry.Value?.DistanceToEmpty?.Value;
        var withoutAc = s.Electric.Value?.EvRange?.Value;
        return withAc is null && withoutAc is null ? null : new RangeInfo(Round(withAc), Round(withoutAc));
    }

    internal static int? Odometer(AutoSourceData s) => Round(s.Telemetry.Value?.Odometer?.Value);

    internal static ParkingLocation? Location(LocationInfo? l) =>
        l?.VehicleLocation is { Latitude: { } lat, Longitude: { } lon } v
            ? new ParkingLocation(lat, lon, v.LocationAcquisitionDatetime, v.DisplayName)
            : null;

    internal static ClimateInfo? Climate(ClimateStatus? c) =>
        c is null ? null : new ClimateInfo(c.Status is { } st && !Is(st, "stopped"), c.Status);

    internal static VehicleInfo? Vehicle(VehicleStatus? v)
    {
        if (v is null)
        {
            return null;
        }
        var d = v.Doors;
        var doors = Present(("driver", d?.Driver), ("passenger", d?.Passenger), ("rearLeft", d?.RearLeft), ("rearRight", d?.RearRight), ("rearBack", d?.RearBack));
        var w = v.Windows;
        var windows = Present(("driver", w?.Driver), ("passenger", w?.Passenger), ("rearLeft", w?.RearLeft), ("rearRight", w?.RearRight));
        var l = v.Lights;
        var lights = Present(("hazard", l?.Hazard), ("tail", l?.Tail), ("head", l?.Head));
        bool? hoodOpen = d?.Hood?.OpenStatus?.Status is { } hood ? !Is(hood, "close") : null;

        return new VehicleInfo(
            v.LastUpdateTimestamp,
            new DoorsInfo(
                doors.Count,
                [.. doors.Where(x => !Is(x.Value.LockStatus?.Status, "locked")).Select(x => x.Name)],
                [.. doors.Where(x => !Is(x.Value.OpenStatus?.Status, "close")).Select(x => x.Name)]),
            new WindowsInfo(windows.Count, [.. windows.Where(x => !Is(x.Value.Status, "close")).Select(x => x.Name)]),
            hoodOpen,
            new LightsInfo(lights.Count, [.. lights.Where(x => !Is(x.Value.Status, "off")).Select(x => x.Name)]),
            v.RearSeatReminder is { } r ? new RearSeatInfo(r.Warning ?? false, r.Reason) : null);
    }

    internal static IReadOnlyList<WarningItem>? Warnings(AutoSourceData s) =>
        s.Health.Value is { } h ? [.. (h.Warning ?? []).Select(AutoLabels.Warning)] : null;

    internal static IReadOnlyList<NotificationItem>? Notifications(AutoSourceData s) =>
        s.Notifications.Value is { } n
            ? [.. n.Select(AutoLabels.Notification).OrderByDescending(x => x.At ?? DateTimeOffset.MinValue)]
            : null;

    internal static NotificationSummary? NotificationSummary(IReadOnlyList<NotificationItem>? n) =>
        n is null ? null : new NotificationSummary(n.Count, n.Count(x => !x.IsRead));

    internal static IReadOnlyList<ServiceItem>? ServiceHistory(ServiceHistorySummary? s) =>
        s is null
            ? null
            : [.. (s.ServiceHistories ?? []).Select(AutoLabels.Service).OrderByDescending(x => x.Date ?? DateOnly.MinValue)];

    internal static string? VinSuffix(AutoSourceData s)
    {
        var vin = new[] { s.Location.Value?.Vin, s.Health.Value?.Vin, s.VehicleStatus.Value?.Vin }
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
        return vin is null ? null : vin[^Math.Min(6, vin.Length)..];
    }

    private static List<(string Name, T Value)> Present<T>(params (string Name, T? Value)[] parts)
        where T : class =>
        [.. parts.Where(p => p.Value is not null).Select(p => (p.Name, p.Value!))];

    private static bool Is(string? value, string expected) => string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);

    private static int? Round(double? value) => value is { } v ? (int)Math.Round(v, MidpointRounding.AwayFromZero) : null;
}
