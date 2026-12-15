using System.Globalization;
using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Tests;

public class AutoPluginTests
{
    private static readonly DateTimeOffset T0 = Utc("2026-12-15T13:39:00Z");
    private readonly ControllableToyotaClient _client = new();
    private readonly InMemorySnapshotStore _history = new();
    private readonly ManualTimeProvider _time = new(T0);
    private readonly CancellationToken _ct = CancellationToken.None;

    private static DateTimeOffset Utc(string iso) => DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture);

    private AutoPlugin Plugin(AutoPluginOptions? options = null) =>
        new(_client, _history, Options.Create(options ?? new AutoPluginOptions()), _time, NullLogger<AutoPlugin>.Instance);

    private static async Task<AutoTileData> Tile(AutoPlugin p) => Assert.IsType<AutoTileData>(await p.GetTileDataAsync(CancellationToken.None));

    private static async Task<AutoDetailData> Detail(AutoPlugin p) => Assert.IsType<AutoDetailData>(await p.GetDetailDataAsync(CancellationToken.None));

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
        var plugin = Plugin(new AutoPluginOptions { PollInterval = TimeSpan.FromMinutes(10) });

        Assert.Equal("auto", plugin.Id);
        Assert.Equal("Toyota C-HR+", plugin.Name);
        Assert.Equal(Abstractions.TileSize.Large2x2, plugin.TileSize);
        Assert.Equal(TimeSpan.FromMinutes(10), plugin.PollInterval);
    }

    [Fact]
    public async Task Tile_shows_the_values_of_the_start_screen()
    {
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        var tile = await Tile(plugin);

        Assert.Equal(T0, tile.FetchedAt);
        Assert.Equal(Utc("2026-12-14T17:18:04Z"), tile.VehicleReportedAt);
        Assert.Equal(69, tile.Charging!.BatteryLevel);
        Assert.Equal(ChargingState.NotCharging, tile.Charging.State);
        Assert.Equal(new RangeInfo(326, 351), tile.Range);
        Assert.Equal(new LockSummary(AllLocked: true, AllClosed: true), tile.Locks);
        Assert.Equal(new ClimateInfo(false, "stopped"), tile.Climate);
        Assert.Equal(new WarningSummary(1, "Reifendruck"), tile.Warnings);
        Assert.Equal(Utc("2026-12-14T17:08:02Z"), tile.ParkedSince);
        Assert.Equal(491, tile.OdometerKm);
        Assert.Equal(new NotificationSummary(13, 0), tile.Notifications);
    }

    [Fact]
    public async Task Detail_shows_the_values_of_the_status_screen()
    {
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        var d = await Detail(plugin);

        Assert.Equal("000000", d.VinSuffix);
        Assert.Equal(new ParkingLocation(50.0, 8.0, Utc("2026-12-14T17:08:02Z"), "Last Parked"), d.Location);

        var lastEvent = d.Charging!.LastEvent!;
        Assert.Equal("Ladevorgang unterbrochen", lastEvent.Title);
        Assert.Equal(Utc("2026-12-13T13:51:54.619Z"), lastEvent.At);

        var v = d.Vehicle!;
        Assert.Equal(Utc("2026-12-14T17:25:14Z"), v.StatusAt);
        Assert.True(v.Doors.AllLocked);
        Assert.True(v.Doors.AllClosed);
        Assert.Equal(5, v.Doors.Count);
        Assert.True(v.Windows.AllClosed);
        Assert.Equal(4, v.Windows.Count);
        Assert.False(v.HoodOpen);
        Assert.True(v.Lights.AllOff);
        Assert.Equal(new RearSeatInfo(false, "notDetected"), v.RearSeat);

        var warning = Assert.Single(d.Warnings!);
        Assert.Equal(new WarningItem("TIRW", "Reifendruck-Warnsystem", "Reifendruck", "Wartung", 4, Utc("2026-12-12T12:41:23Z")), warning);

        Assert.Equal(13, d.Notifications!.Count);
        var first = d.Notifications[0];
        Assert.Equal(("Ladevorgang unterbrochen", "Laden · Fernzugriff", NotificationKind.Charging, "charge"), (first.Title, first.Subtitle, first.Kind, first.Icon));
        Assert.Equal(["Fahrzeug nicht verriegelt", "Heckklappe geöffnet"], d.Notifications.Skip(1).Take(2).Select(n => n.Title));
        Assert.All(d.Notifications, n => Assert.DoesNotContain("VIN0", (n.Title ?? "") + n.Subtitle));

        Assert.Collection(
            d.ServiceHistory!,
            s => Assert.Equal(new ServiceItem(new DateOnly(2026, 12, 7), "RPR", "Reparatur", "Autohaus Muster GmbH", 10), s),
            s => Assert.Equal(new ServiceItem(new DateOnly(2026, 12, 3), "VDE", "Fahrzeugübergabe", "Autohaus Muster GmbH", 0), s));

        Assert.Equal(8, d.Sources.Count);
        Assert.All(d.Sources, s => Assert.Equal((T0, (string?)null), (s.LastSuccess!.Value, s.LastError)));
    }

    [Fact]
    public async Task Failing_endpoint_leaves_its_section_empty_but_refresh_succeeds()
    {
        _client.Failing.Add(ToyotaEndpoint.VehicleStatus);
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        var tile = await Tile(plugin);
        var detail = await Detail(plugin);

        Assert.Null(tile.Locks);
        Assert.Null(detail.Vehicle);
        Assert.Equal(69, tile.Charging!.BatteryLevel);
        var source = Assert.Single(detail.Sources, s => s.Endpoint == ToyotaEndpoint.VehicleStatus);
        Assert.Null(source.LastSuccess);
        Assert.Contains("simulierter Ausfall", source.LastError);
    }

    [Fact]
    public async Task Failing_endpoint_keeps_its_last_known_data()
    {
        var plugin = Plugin();
        await plugin.RefreshAsync(_ct);

        _time.Now = T0.AddMinutes(15);
        _client.Failing.Add(ToyotaEndpoint.Location);
        await plugin.RefreshAsync(_ct);
        var detail = await Detail(plugin);

        Assert.Equal(T0.AddMinutes(15), detail.FetchedAt);
        Assert.NotNull(detail.Location);
        var source = Assert.Single(detail.Sources, s => s.Endpoint == ToyotaEndpoint.Location);
        Assert.Equal(T0, source.LastSuccess);
        Assert.NotNull(source.LastError);
    }

    [Fact]
    public async Task Refresh_fails_only_when_every_endpoint_fails()
    {
        var plugin = Plugin();
        await plugin.RefreshAsync(_ct);

        _time.Now = T0.AddMinutes(15);
        _client.FailAll();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => plugin.RefreshAsync(_ct));
        var detail = await Detail(plugin);

        Assert.Contains("simulierter Ausfall", ex.Message);
        Assert.Equal(T0, detail.FetchedAt);
        Assert.All(detail.Sources, s => Assert.NotNull(s.LastError));
        Assert.Equal(69, detail.Charging!.BatteryLevel);
    }

    [Fact]
    public async Task Without_any_success_there_is_still_no_data()
    {
        _client.FailAll();
        var plugin = Plugin();

        await Assert.ThrowsAsync<InvalidOperationException>(() => plugin.RefreshAsync(_ct));

        Assert.Null(await plugin.GetTileDataAsync(_ct));
    }

    [Fact]
    public async Task Records_one_history_entry_per_vehicle_report()
    {
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);
        _time.Now = T0.AddMinutes(15);
        await plugin.RefreshAsync(_ct);

        var entry = Assert.Single(_history.Items);
        Assert.Equal(new History.TelemetrySnapshot(Utc("2026-12-14T17:18:04Z"), T0, 69, 326.1, 350.6, 491, "none"), entry);
        Assert.Equal(2, _history.AddCalls);
    }

    [Fact]
    public async Task No_history_entry_without_fresh_battery_data()
    {
        _client.Failing.UnionWith([ToyotaEndpoint.ElectricStatus, ToyotaEndpoint.Telemetry]);
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);

        Assert.Equal(0, _history.AddCalls);
    }

    [Fact]
    public async Task History_failure_does_not_break_the_display()
    {
        _history.ThrowOnAdd = true;
        var plugin = Plugin();

        await plugin.RefreshAsync(_ct);

        Assert.Equal(69, (await Tile(plugin)).Charging!.BatteryLevel);
    }
}
