using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.Fronius.Dtos;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Mapping;
using Deneb.Plugins.Pv.Model;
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

        Assert.Equal(new PvPowerNow(null, null, null, null, null, null, null, null, Complete: false), now);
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
        Assert.Equal(
            [new PvHistoryPoint(Utc("2026-12-17T08:00:00Z"), 1200, 600, -600, 0, 50), new PvHistoryPoint(Utc("2026-12-17T08:05:00Z"), 600, 600, 0, 200, 49)],
            day.Points);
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
