using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Model;
using Deneb.Plugins.Pv.Wattpilot;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static Deneb.Plugins.Pv.Tests.Fixtures;

namespace Deneb.Plugins.Pv.Tests;

public class PvPluginTests
{
    /// <summary>Donnerstag, 17.12.2026, 10:00 in Berlin – passend zu den Fixtures.</summary>
    private static readonly DateTimeOffset T0 = Utc("2026-12-17T09:00:00Z");

    private readonly ControllableFroniusClient _client = new();
    private readonly InMemoryHistoryStore _history = new();
    private readonly ManualTimeProvider _time = new(T0);
    private readonly CancellationToken _ct = CancellationToken.None;

    private readonly TestOptionsMonitor<FroniusOptions> _fronius = new(new FroniusOptions());
    private readonly StubWattpilot _wallbox = new();
    private readonly TestOptionsMonitor<WattpilotOptions> _wallboxOptions = new(new WattpilotOptions { Name = "Wattpilot" });

    private PvPlugin Plugin(PvPluginOptions? options = null, params FroniusSystemOptions[] systems)
    {
        _fronius.CurrentValue = new FroniusOptions { Systems = systems.Length > 0 ? [.. systems] : [Hybrid, Wr2] };
        return new(
            _client,
            _history,
            Options.Create(options ?? new PvPluginOptions { FillTodayFromArchive = false }),
            _fronius,
            _wallbox,
            _wallboxOptions,
            _time,
            NullLogger<PvPlugin>.Instance);
    }

    private static async Task<PvTileData> Tile(PvPlugin p) => Assert.IsType<PvTileData>(await p.GetTileDataAsync(CancellationToken.None));

    private static async Task<PvDetailData> Detail(PvPlugin p) => Assert.IsType<PvDetailData>(await p.GetDetailDataAsync(CancellationToken.None));

    private async Task RefreshAt(PvPlugin plugin, DateTimeOffset at)
    {
        _time.Now = at;
        await plugin.RefreshAsync(_ct);
    }

    [Fact]
    public async Task No_data_before_first_refresh()
    {
        var plugin = Plugin();

        Assert.Null(await plugin.GetTileDataAsync(_ct));
        Assert.Null(await plugin.GetDetailDataAsync(_ct));
    }

    [Fact]
    public void Metadata_and_configurable_poll_interval()
    {
        var plugin = Plugin(new PvPluginOptions { PollInterval = TimeSpan.FromSeconds(30) });

        Assert.Equal(("pv", "Photovoltaik", Abstractions.TileSize.Wide2x1), (plugin.Id, plugin.Name, plugin.TileSize));
        Assert.Equal(TimeSpan.FromSeconds(30), plugin.PollInterval);
    }

    [Fact]
    public async Task Tile_combines_both_systems()
    {
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        var tile = await Tile(plugin);

        Assert.Equal(T0, tile.FetchedAt);
        // PV 375 + 884; Verbrauch = Netz −6,12 + Wechselrichter (−378 + 884) ≈ 500; Akku lädt mit 703 W.
        Assert.Equal(new PvPowerNow(T0, 1259, 500, 500, null, -6, -703, 14.5, 100, 100, Complete: true), tile.Now);
        Assert.Null(tile.Vehicle); // keine Wallbox eingerichtet
        Assert.Equal(625, tile.EnergyTodayWh);
        Assert.Equal((2, 2), (tile.SystemCount, tile.SystemsReachable));
    }

    [Fact]
    public async Task Detail_shows_energy_battery_and_systems()
    {
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        var d = await Detail(plugin);

        Assert.Equal(new PvEnergyTotals(625, 9475203, 73534795), d.Energy);
        Assert.Equal(new PvBatteryInfo("hybrid", 14.5, -703, "Normalbetrieb", "normal", 9800, 18.7, "LG-Chem Resu H"), d.Battery);

        Assert.Collection(
            d.Systems,
            h =>
            {
                Assert.Equal(("hybrid", "Hybrid", true, "bidirectional", true, true), (h.Id, h.Name, h.Reachable, h.Mode, h.HasMeter, h.HasBattery));
                Assert.Equal((375, -378, 74L, 34762795L), (h.PvW, h.AcPowerW, h.EnergyTodayWh, h.EnergyTotalWh));
                Assert.Equal(new PvInverterInfo("1", -378, 9920, InverterState.Running, 7, 0), Assert.Single(h.Inverters));
            },
            w =>
            {
                Assert.Equal(("wr2", "Wechselrichter 2", true, "produce-only", false, false), (w.Id, w.Name, w.Reachable, w.Mode, w.HasMeter, w.HasBattery));
                Assert.Equal((884, 884, 552L, 38772000L), (w.PvW, w.AcPowerW, w.EnergyTodayWh, w.EnergyTotalWh));
                Assert.Equal(new PvInverterInfo("1", 884, 4960, InverterState.Running, 7, 0), Assert.Single(w.Inverters));
            });

        Assert.Equal(
            [("hybrid", FroniusEndpoint.PowerFlow), ("hybrid", FroniusEndpoint.InverterInfo), ("hybrid", FroniusEndpoint.Storage), ("wr2", FroniusEndpoint.PowerFlow), ("wr2", FroniusEndpoint.InverterInfo)],
            d.Sources.Select(s => (s.SystemId, s.Endpoint)));
        Assert.All(d.Sources, s => Assert.Equal((T0, (string?)null), (s.LastSuccess!.Value, s.LastError)));
    }

    [Fact]
    public async Task Storage_is_only_queried_for_systems_with_a_battery()
    {
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);

        Assert.Contains(("hybrid", FroniusEndpoint.Storage), _client.Calls);
        Assert.DoesNotContain(("wr2", FroniusEndpoint.Storage), _client.Calls);
    }

    [Fact]
    public async Task Device_info_is_refreshed_less_often_than_the_power_flow()
    {
        var plugin = Plugin();

        await RefreshAt(plugin, T0);
        await RefreshAt(plugin, T0.AddSeconds(15));
        await RefreshAt(plugin, T0.AddMinutes(5));

        Assert.Equal(6, _client.Calls.Count(c => c.Endpoint == FroniusEndpoint.PowerFlow));
        Assert.Equal(4, _client.Calls.Count(c => c.Endpoint == FroniusEndpoint.InverterInfo));
        Assert.Equal(2, _client.Calls.Count(c => c.Endpoint == FroniusEndpoint.Storage));
    }

    [Fact]
    public async Task Unreachable_system_is_missing_from_the_sums_but_refresh_succeeds()
    {
        _client.FailSystem("wr2");
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        var tile = await Tile(plugin);
        var detail = await Detail(plugin);

        Assert.Equal((375, false), (tile.Now.PvW, tile.Now.Complete));
        Assert.Equal((2, 1), (tile.SystemCount, tile.SystemsReachable));
        Assert.Equal(74, tile.EnergyTodayWh);
        var wr2 = detail.Systems[1];
        Assert.Equal((false, (int?)null, (DateTimeOffset?)null), (wr2.Reachable, wr2.PvW, wr2.MeasuredAt));
        var source = Assert.Single(detail.Sources, s => s.SystemId == "wr2" && s.Endpoint == FroniusEndpoint.PowerFlow);
        Assert.Contains("simulierter Ausfall", source.LastError);
    }

    [Fact]
    public async Task Last_values_bridge_short_outages_until_they_are_stale()
    {
        var plugin = Plugin();
        await RefreshAt(plugin, T0);
        _client.FailSystem("wr2");

        await RefreshAt(plugin, T0.AddMinutes(1));
        var shortly = await Tile(plugin);
        await RefreshAt(plugin, T0.AddMinutes(3));
        var later = await Tile(plugin);

        Assert.Equal((1259, true), (shortly.Now.PvW, shortly.Now.Complete));
        Assert.Equal((375, false), (later.Now.PvW, later.Now.Complete));
        // Der Tagesertrag stammt vom letzten erfolgreichen Abruf (heute) und bleibt erhalten.
        Assert.Equal(625, later.EnergyTodayWh);
    }

    [Fact]
    public async Task Without_the_meter_system_there_is_no_consumption()
    {
        _client.FailSystem("hybrid");
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        var now = (await Tile(plugin)).Now;
        var detail = await Detail(plugin);

        Assert.Equal(884, now.PvW);
        Assert.Null(now.LoadW);
        Assert.Null(now.GridW);
        Assert.Null(now.BatteryW);
        Assert.Null(now.AutarkyPercent);
        Assert.Null(detail.Battery);
    }

    [Fact]
    public async Task Refresh_fails_only_when_no_system_delivers_its_power_flow()
    {
        var plugin = Plugin();
        await RefreshAt(plugin, T0);
        _client.FailSystem("hybrid");
        _client.FailSystem("wr2");

        _time.Now = T0.AddMinutes(1);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => plugin.RefreshAsync(_ct));
        var detail = await Detail(plugin);

        Assert.Contains("simulierter Ausfall", ex.Message);
        Assert.Equal(T0, detail.FetchedAt);
        Assert.All(detail.Sources.Where(s => s.Endpoint == FroniusEndpoint.PowerFlow), s => Assert.NotNull(s.LastError));
    }

    [Fact]
    public async Task Without_configured_systems_refresh_fails_with_a_hint()
    {
        var plugin = new PvPlugin(
            _client, _history, Options.Create(new PvPluginOptions()), _fronius, _wallbox, _wallboxOptions, _time, NullLogger<PvPlugin>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => plugin.RefreshAsync(_ct));

        Assert.Contains("Fronius:Systems", ex.Message);
    }

    [Fact]
    public async Task Wallbox_appears_on_tile_and_detail_and_in_the_history()
    {
        _wallbox.Current = Wallbox.Connected(car: 2, powerW: 400, currentsA: [1.8, 0, 0]);
        var plugin = Plugin();

        await RefreshAt(plugin, T0);
        await RefreshAt(plugin, T0.AddMinutes(5));
        var tile = await Tile(plugin);
        var detail = await Detail(plugin);

        Assert.Equal((500, 100, 400), (tile.Now.LoadW, tile.Now.HomeW, tile.Now.VehicleW));
        Assert.Equal(new PvVehicleSummary(VehicleChargeState.Charging, 400, 8420), tile.Vehicle);
        Assert.Equal(("Wattpilot", VehicleChargeState.Charging, 1, 33L), (detail.Vehicle!.Name, detail.Vehicle.State, detail.Vehicle.Phases, detail.Vehicle.TodayWh));
        Assert.Equal(400, Assert.Single(_history.Items).VehicleW);
        Assert.Equal((100, 400), (detail.Today.Points[0].HomeW, detail.Today.Points[0].VehicleW));
    }

    [Fact]
    public async Task Records_five_minute_averages_and_stores_finished_ones()
    {
        var plugin = Plugin();

        await RefreshAt(plugin, T0);
        await RefreshAt(plugin, T0.AddSeconds(15));
        Assert.Empty(_history.Items);

        await RefreshAt(plugin, T0.AddMinutes(5));
        var stored = Assert.Single(_history.Items);
        var today = (await Detail(plugin)).Today;

        Assert.Equal(new PowerSample(T0, 2, 1259, 500, 0, 6, 703, 0, 14.5), stored);
        Assert.Equal([T0, T0.AddMinutes(5)], today.Points.Select(p => p.At));
        Assert.Equal(new PvHistoryPoint(T0, 1259, 500, 500, null, -6, -703, 14.5), today.Points[0]);
        Assert.Equal((Utc("2026-12-16T23:00:00Z"), 5, (DateTimeOffset?)T0), (today.Day, today.BucketMinutes, today.RecordedFrom));
        Assert.Equal(105, today.PvWh); // 1259 W über 5 min, der laufende Abschnitt hat noch keine Dauer
    }

    [Fact]
    public async Task Loads_todays_history_from_the_store_on_first_refresh()
    {
        _history.Items.Add(new PowerSample(Utc("2026-12-16T22:55:00Z"), 20, 0, 300, 300, 0, 0, 0, 20)); // gestern 23:55
        _history.Items.Add(new PowerSample(T0.AddMinutes(-5), 20, 1000, 400, 0, 600, 0, 0, 14));
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        var today = (await Detail(plugin)).Today;

        Assert.Equal([T0.AddMinutes(-5), T0], today.Points.Select(p => p.At));
        Assert.Equal(T0.AddMinutes(-5), today.RecordedFrom);
    }

    [Fact]
    public async Task History_failures_do_not_break_the_display()
    {
        _history.ThrowOnLoad = true;
        _history.ThrowOnSave = true;
        var plugin = Plugin();

        await RefreshAt(plugin, T0);
        await RefreshAt(plugin, T0.AddMinutes(5));

        Assert.Equal(1259, (await Tile(plugin)).Now.PvW);
        Assert.Equal(2, (await Detail(plugin)).Today.Points.Count);
    }

    [Fact]
    public async Task Day_change_drops_yesterdays_points()
    {
        var plugin = Plugin();
        var lateEvening = Utc("2026-12-16T22:50:00Z"); // 23:50 in Berlin

        await RefreshAt(plugin, lateEvening);
        await RefreshAt(plugin, lateEvening.AddMinutes(5));
        await RefreshAt(plugin, lateEvening.AddMinutes(15)); // 00:05

        var today = (await Detail(plugin)).Today;
        Assert.Equal(Utc("2026-12-16T23:00:00Z"), today.Day);
        Assert.Equal([lateEvening.AddMinutes(15)], today.Points.Select(p => p.At));
        Assert.Equal(2, _history.Items.Count);
    }

    [Fact]
    public void Offers_the_address_of_each_system_and_the_optional_wallbox_for_the_settings()
    {
        var fields = Plugin().CredentialFields;

        Assert.Equal(["Fronius:Systems:0:BaseUrl", "Fronius:Systems:1:BaseUrl", "Wattpilot:Address", "Wattpilot:Password"], fields.Select(f => f.Key));
        Assert.Equal(["Hybrid", "Wechselrichter 2", "Wallbox (Wattpilot)", "Passwort der Wallbox"], fields.Select(f => f.Label));
        Assert.Equal([CredentialKind.Address, CredentialKind.Address, CredentialKind.Address, CredentialKind.Secret], fields.Select(f => f.Kind));
        Assert.Equal([true, true, false, false], fields.Select(f => f.Required));
    }

    [Fact]
    public async Task Uses_a_changed_address_from_the_next_refresh_on()
    {
        var plugin = Plugin();
        await plugin.RefreshAsync(_ct);
        Assert.Equal(new Uri("http://192.0.2.10"), _client.LastAddress["hybrid"]);

        var moved = new FroniusSystemOptions { Id = "hybrid", Name = "Hybrid", BaseUrl = new Uri("http://192.0.2.99") };
        _fronius.CurrentValue = new FroniusOptions { Systems = [moved, Wr2] };
        _time.Now += TimeSpan.FromSeconds(15);
        await plugin.RefreshAsync(_ct);

        Assert.Equal(new Uri("http://192.0.2.99"), _client.LastAddress["hybrid"]);
        Assert.Equal(new Uri("http://192.0.2.11"), _client.LastAddress["wr2"]);
        Assert.NotNull(await plugin.GetTileDataAsync(_ct)); // Stand der Anlage bleibt erhalten
    }
}
