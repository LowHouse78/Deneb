using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.Fronius.Dtos;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Mapping;
using Deneb.Plugins.Pv.Model;
using Deneb.Plugins.Pv.Wattpilot;
using static Deneb.Plugins.Pv.Tests.Fixtures;

namespace Deneb.Plugins.Pv.Tests;

/// <summary>Berechnungen ohne Plugin: Summen, Hausverbrauch, Tagesgrenzen, Tagesenergien, Übersetzungen.</summary>
public class PvViewBuilderTests
{
    private static readonly DateTimeOffset T0 = Utc("2026-12-17T09:00:00Z");
    private static readonly TimeSpan Stale = TimeSpan.FromMinutes(2);

    private static async Task<SystemSources> Loaded(FroniusSystemOptions system, DateTimeOffset at, Func<PowerFlow, PowerFlow>? change = null)
    {
        var flow = await FakeClient().GetPowerFlowAsync(system, CancellationToken.None);
        if (change is not null)
        {
            flow = flow with { Data = change(flow.Data) };
        }
        var empty = SystemSources.Empty(system);
        return empty with { PowerFlow = empty.PowerFlow.Apply(new Fetched<FroniusResponse<PowerFlow>>(flow, null), at) };
    }

    /// <summary>Nachts: keine PV-Leistung, Wechselrichter ohne Leistung (Werte null wie bei der echten API).</summary>
    private static PowerFlow Night(PowerFlow f) => f with
    {
        Site = f.Site! with { PvPower = null },
        Inverters = f.Inverters!.ToDictionary(i => i.Key, i => i.Value with { Power = null }),
    };

    [Fact]
    public async Task Consumption_is_grid_plus_ac_power_of_all_inverters()
    {
        var hybrid = await Loaded(Hybrid, T0, f => f with
        {
            Site = f.Site! with { GridPower = 250, BatteryPower = 400, PvPower = 0 },
            Inverters = new Dictionary<string, PowerFlowInverter> { ["1"] = f.Inverters!["1"] with { Power = 380 } },
        });
        var wr2 = await Loaded(Wr2, T0, f => f with
        {
            Site = f.Site! with { PvPower = 1000 },
            Inverters = new Dictionary<string, PowerFlowInverter> { ["1"] = f.Inverters!["1"] with { Power = 960 } },
        });

        var now = PvViewBuilder.Now(new PvSourceData([hybrid, wr2]), T0, Stale);

        Assert.Equal(1000, now.PvW);
        Assert.Equal(250 + 380 + 960, now.LoadW);
        Assert.Equal((250, 400), (now.GridW, now.BatteryW));
        Assert.Equal(84, now.AutarkyPercent); // 1 − 250 / 1590
        Assert.Equal(100, now.SelfConsumptionPercent); // nichts eingespeist
    }

    [Fact]
    public async Task Charging_vehicle_is_its_own_consumer()
    {
        var hybrid = await Loaded(Hybrid, T0, f => f with { Site = f.Site! with { GridPower = 3000 } });
        var wr2 = await Loaded(Wr2, T0);
        var charging = Wallbox.Connected(car: 2, powerW: 3680.4, currentsA: [16.1, 0.2, 0]);

        var now = PvViewBuilder.Now(new PvSourceData([hybrid, wr2], charging), T0, Stale);

        // Gesamt = 3000 + (−378 + 884) = 3506; davon Fahrzeug 3680 → Haus nie negativ
        Assert.Equal((3506, 0, 3680), (now.LoadW, now.HomeW, now.VehicleW));

        var lower = PvViewBuilder.Now(new PvSourceData([hybrid, wr2], charging with { Status = charging.Status! with { PowerW = 3000 } }), T0, Stale);
        Assert.Equal((3506, 506, 3000), (lower.LoadW, lower.HomeW, lower.VehicleW));
        Assert.Equal(14, lower.AutarkyPercent); // Autarkie aus dem Gesamtverbrauch: 1 − 3000 / 3506
    }

    [Fact]
    public async Task Without_current_wallbox_values_home_equals_total()
    {
        var hybrid = await Loaded(Hybrid, T0);
        var offline = new WattpilotState(WattpilotLink.Disconnected, T0, Wallbox.Connected(2, 3680).Status, "wattpilot", "40.7", "Verbindung getrennt.");

        var now = PvViewBuilder.Now(new PvSourceData([hybrid], offline), T0, Stale);

        Assert.Equal(now.LoadW, now.HomeW);
        Assert.Null(now.VehicleW);
    }

    [Fact]
    public void Vehicle_info_while_charging()
    {
        var s = new PvSourceData([], Wallbox.Connected(car: 2, powerW: 7350, currentsA: [16.04, 15.96, 0.1], sessionWh: 12_345.6), "Wattpilot");

        var info = PvViewBuilder.Vehicle(s, todayWh: 4200)!;
        var tile = PvViewBuilder.VehicleSummary(s)!;

        Assert.Equal(new PvVehicleInfo(
            "Wattpilot", true, T0, VehicleChargeState.Charging, 2, 7350, 2, 16.0, 16, 12_346, 4200, 412_300, "Eco", 0,
            "Wattpilot Flex · Firmware 42.7", null), info);
        Assert.Equal(new PvVehicleSummary(VehicleChargeState.Charging, 7350, 12_346), tile);
    }

    [Theory]
    [InlineData(1, VehicleChargeState.NoCar, false)]
    [InlineData(3, VehicleChargeState.Waiting, true)]
    [InlineData(4, VehicleChargeState.Complete, true)]
    [InlineData(5, VehicleChargeState.Error, true)]
    [InlineData(9, VehicleChargeState.Unknown, false)]
    public void Vehicle_states_and_session_energy_only_with_a_car(int car, VehicleChargeState state, bool session)
    {
        var info = PvViewBuilder.Vehicle(new PvSourceData([], Wallbox.Connected(car, 0)), null)!;

        Assert.Equal(state, info.State);
        Assert.Equal(session ? 8420 : null, info.SessionWh);
        Assert.Equal((0, (int?)null, (double?)null), (info.PowerW, info.Phases, info.CurrentA));
    }

    [Fact]
    public void Disconnected_wallbox_keeps_the_last_counter_and_reports_the_reason()
    {
        var last = Wallbox.Connected(2, 3680);
        var s = new PvSourceData([], last with { Link = WattpilotLink.Disconnected, LastError = "Keine Antwort." });

        var info = PvViewBuilder.Vehicle(s, 1000)!;

        Assert.Equal((false, VehicleChargeState.Offline, "Keine Antwort."), (info.Connected, info.State, info.LastError));
        Assert.Equal(((int?)null, (long?)null, 412_300L, 1000L), (info.PowerW, info.SessionWh, info.TotalWh, info.TodayWh));
        Assert.Equal(new PvVehicleSummary(VehicleChargeState.Offline, null, null), PvViewBuilder.VehicleSummary(s));
    }

    [Fact]
    public void Without_wallbox_there_is_no_vehicle()
    {
        Assert.Null(PvViewBuilder.Vehicle(new PvSourceData([]), null));
        Assert.Null(PvViewBuilder.VehicleSummary(new PvSourceData([], WattpilotState.NotConfigured)));
    }

    [Theory]
    [InlineData(3, "Standard")]
    [InlineData(4, "Eco")]
    [InlineData(5, "Nächste Fahrt")]
    [InlineData(7, "Modus 7")]
    [InlineData(null, null)]
    public void Charge_modes_are_translated(int? lmo, string? expected)
    {
        Assert.Equal(expected, PvLabels.ChargeMode(lmo));
    }

    [Theory]
    [InlineData("wattpilot_flex", "42.7", "Wattpilot Flex · Firmware 42.7")]
    [InlineData("wattpilot", null, "Wattpilot")]
    [InlineData("anderes_geraet", "1.0", "anderes_geraet · Firmware 1.0")]
    [InlineData(null, null, null)]
    public void Device_names(string? type, string? firmware, string? expected)
    {
        Assert.Equal(expected, PvLabels.Device(type, firmware));
    }

    [Fact]
    public async Task At_night_missing_values_count_as_zero()
    {
        var hybrid = await Loaded(Hybrid, T0, f => Night(f) with { Site = Night(f).Site! with { GridPower = 300 } });
        var wr2 = await Loaded(Wr2, T0, Night);

        var now = PvViewBuilder.Now(new PvSourceData([hybrid, wr2]), T0, Stale);

        Assert.Equal((0, 300, 300), (now.PvW, now.LoadW, now.GridW));
        Assert.Null(now.SelfConsumptionPercent);
        Assert.Equal(0, now.AutarkyPercent);
    }

    [Fact]
    public async Task Without_any_reachable_system_all_values_are_null()
    {
        var hybrid = await Loaded(Hybrid, T0);

        var now = PvViewBuilder.Now(new PvSourceData([hybrid]), T0.AddMinutes(3), Stale);

        Assert.Equal(new PvPowerNow(null, null, null, null, null, null, null, null, null, null, Complete: false), now);
    }

    [Fact]
    public async Task Daily_energy_only_counts_values_fetched_today()
    {
        var lateYesterday = Utc("2026-12-16T22:59:00Z"); // 23:59 in Berlin
        var hybrid = await Loaded(Hybrid, lateYesterday);
        var wr2 = await Loaded(Wr2, T0);

        var energy = PvViewBuilder.Energy(new PvSourceData([hybrid, wr2]), T0);

        Assert.Equal(552, energy.TodayWh);
        Assert.Equal(9475203, energy.YearWh);
        Assert.Equal(73534795, energy.TotalWh);
    }

    [Fact]
    public async Task Yearly_energy_resets_at_new_year_in_berlin()
    {
        var newYearsEve = Utc("2026-12-31T22:30:00Z"); // 23:30 in Berlin
        var wr2 = await Loaded(Wr2, newYearsEve);

        var energy = PvViewBuilder.Energy(new PvSourceData([wr2]), Utc("2026-12-31T23:30:00Z"));

        Assert.Equal((null, null, 38772000L), (energy.TodayWh, energy.YearWh, energy.TotalWh));
    }

    [Fact]
    public void Day_history_sums_energy_of_finished_and_running_buckets()
    {
        var dayStart = Utc("2026-12-16T23:00:00Z");
        var samples = new[]
        {
            new PowerSample(Utc("2026-12-17T08:00:00Z"), 20, 1200, 600, 0, 600, 0, 0, 50),
            new PowerSample(Utc("2026-12-17T08:05:00Z"), 10, 600, 600, 100, 100, 0, 200, 49),
            new PowerSample(Utc("2026-12-16T22:55:00Z"), 20, 0, 300, 300, 0, 0, 0, 20), // gestern
        };

        var day = PvViewBuilder.Day(dayStart, samples, Utc("2026-12-17T08:07:30Z"));

        // 08:00 voll (5 min), 08:05 bis jetzt (2,5 min)
        Assert.Equal((125L, 75L, 4L, 54L), (day.PvWh, day.LoadWh, day.ImportWh, day.ExportWh));
        Assert.Equal((94, 57), (day.AutarkyPercent, day.SelfConsumptionPercent));
        Assert.Equal(Utc("2026-12-17T08:00:00Z"), day.RecordedFrom);
        Assert.Equal((Utc("2026-12-17T23:00:00Z"), PvHistorySource.Recorded), (day.DayEnd, day.Source));
        Assert.Equal(
            [
                new PvHistoryPoint(Utc("2026-12-17T08:00:00Z"), 1200, 600, 600, null, -600, 0, 50),
                new PvHistoryPoint(Utc("2026-12-17T08:05:00Z"), 600, 600, 600, null, 0, 200, 49),
            ],
            day.Points);
    }

    [Fact]
    public void Day_history_separates_vehicle_from_home()
    {
        var samples = new[]
        {
            new PowerSample(Utc("2026-12-17T08:00:00Z"), 20, 1200, 4800, 3600, 0, 0, 0, 50, VehicleW: 3600),
            new PowerSample(Utc("2026-12-17T08:05:00Z"), 20, 1200, 1200, 0, 0, 0, 0, 50),
        };

        var day = PvViewBuilder.Day(Utc("2026-12-16T23:00:00Z"), samples, Utc("2026-12-17T08:10:00Z"));

        Assert.Equal((500L, 300L), (day.LoadWh, day.VehicleWh));
        Assert.Equal((1200, 3600), (day.Points[0].HomeW, day.Points[0].VehicleW));
        Assert.Equal((1200, (int?)null), (day.Points[1].HomeW, day.Points[1].VehicleW));
    }

    [Fact]
    public void Day_history_names_its_source()
    {
        var own = new PowerSample(Utc("2026-12-17T08:00:00Z"), 20, 1200, 600, 0, 600, 0, 0, 50);
        var archived = new PowerSample(Utc("2026-12-17T08:05:00Z"), 0, 1200, 600, 0, 600, null, null, 50);

        PvHistorySource? Source(params PowerSample[] samples) =>
            PvViewBuilder.Day(Utc("2026-12-16T23:00:00Z"), samples, T0).Source;

        Assert.Equal(PvHistorySource.Archive, Source(archived));
        Assert.Equal(PvHistorySource.Mixed, Source(own, archived));
        Assert.Null(Source());
    }

    [Theory]
    [InlineData("2026-03-29", 23)]
    [InlineData("2026-10-25", 25)]
    [InlineData("2026-12-17", 24)]
    public void Day_end_follows_daylight_saving(string day, int hours)
    {
        var start = BerlinTime.StartOfDay(DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(TimeSpan.FromHours(hours), PvViewBuilder.Day(start, [], T0).DayEnd - start);
    }

    [Fact]
    public void Empty_day_has_no_energies()
    {
        var day = PvViewBuilder.Day(Utc("2026-12-16T23:00:00Z"), [], T0);

        Assert.Empty(day.Points);
        Assert.Equal((null, null, null, null), (day.PvWh, day.LoadWh, day.AutarkyPercent, day.RecordedFrom));
    }

    [Theory]
    [InlineData("2026-12-17T09:00:00Z", "2026-12-17T00:00:00+01:00")]
    [InlineData("2026-12-16T23:30:00Z", "2026-12-17T00:00:00+01:00")]
    [InlineData("2026-07-01T21:59:00Z", "2026-07-01T00:00:00+02:00")]
    [InlineData("2026-07-01T22:00:00Z", "2026-07-02T00:00:00+02:00")]
    public void Days_start_at_midnight_in_berlin(string instant, string expected)
    {
        var start = BerlinTime.StartOfDay(Utc(instant));

        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), start);
        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture).Offset, start.Offset);
    }

    [Theory]
    [InlineData("normal", "Normalbetrieb")]
    [InlineData("Nearly Depleted", "Fast leer")]
    [InlineData("something new", "something new")]
    public void Battery_modes_are_translated_with_fallback(string raw, string expected)
    {
        Assert.Equal(expected, PvLabels.BatteryMode(raw));
    }

    [Theory]
    [InlineData(0, InverterState.Startup)]
    [InlineData(6, InverterState.Startup)]
    [InlineData(7, InverterState.Running)]
    [InlineData(8, InverterState.Standby)]
    [InlineData(10, InverterState.Error)]
    [InlineData(12, InverterState.Unknown)]
    [InlineData(null, InverterState.Unknown)]
    public void Inverter_status_codes_map_to_states(int? code, InverterState expected)
    {
        Assert.Equal(expected, PvLabels.InverterState(code));
    }
}
