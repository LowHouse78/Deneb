using System.Globalization;
using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota;
using Deneb.Plugins.Auto.Toyota.Dtos;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Tests;

/// <summary>Wann das Fahrzeug selbst gefragt wird und was danach angezeigt wird.</summary>
public class VehicleRequestTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-12-26T08:41:00Z", CultureInfo.InvariantCulture);

    private readonly ControllableToyotaClient _client = new();
    private readonly InMemorySnapshotStore _history = new();
    private readonly ManualTimeProvider _time = new(T0);
    private readonly StubSignal _wallbox = new();
    private readonly CancellationToken _ct = CancellationToken.None;
    private readonly VehicleRequestOptions _options = new()
    {
        AnswerTimeout = TimeSpan.FromMilliseconds(200),
        AnswerCheckInterval = TimeSpan.FromMilliseconds(1),
    };
    private readonly AutoPlugin _plugin;

    public VehicleRequestTests()
    {
        _client.Electric = Report(T0.AddMinutes(-17), 19, "none");
        _plugin = new AutoPlugin(
            _client,
            _history,
            Options.Create(new AutoPluginOptions { VehicleRequest = _options }),
            [_wallbox],
            _time,
            NullLogger<AutoPlugin>.Instance);
    }

    private sealed class StubSignal : IVehicleChargingSignal
    {
        public bool IsCharging { get; set; }
    }

    private static ElectricStatus Report(DateTimeOffset at, int level, string status) => new(level, status, null, null, null, at, at);

    /// <summary>Das Fahrzeug antwortet sofort mit einer neuen Meldung.</summary>
    private void Answers(int level, string status) => _client.OnRequest = () =>
    {
        _client.Electric = Report(_time.Now, level, status);
        return true;
    };

    private async Task<AutoTileData> TileAsync() => Assert.IsType<AutoTileData>(await _plugin.GetTileDataAsync(_ct));

    private Task UserRefreshAsync()
    {
        _plugin.UserRefreshRequested();
        return _plugin.RefreshAsync(_ct);
    }

    private Task PollAsync(double minutesLater)
    {
        _time.Now += TimeSpan.FromMinutes(minutesLater);
        return _plugin.RefreshAsync(_ct);
    }

    [Fact]
    public async Task Regular_polls_only_read_the_cloud()
    {
        await _plugin.RefreshAsync(_ct);
        await PollAsync(15);
        await PollAsync(15);

        Assert.Equal(0, _client.VehicleRequests);
    }

    [Fact]
    public async Task Refresh_by_the_user_shows_the_answer_of_the_vehicle()
    {
        Answers(21, "charging");

        await UserRefreshAsync();

        var tile = await TileAsync();
        Assert.Equal((T0, 21, ChargingState.Charging), (tile.VehicleReportedAt, tile.Charging!.BatteryLevel, tile.Charging.State));
        Assert.Equal(1, _client.VehicleRequests);
        // Beide Meldungen stehen im Verlauf.
        Assert.Equal([19, 21], _history.Items.Select(i => i.BatteryLevel));
    }

    [Fact]
    public async Task Request_of_the_user_counts_only_once()
    {
        Answers(19, "none");

        await UserRefreshAsync();
        await PollAsync(15);

        Assert.Equal(1, _client.VehicleRequests);
    }

    [Fact]
    public async Task Vehicle_is_not_asked_again_within_the_minimum_interval()
    {
        Answers(19, "none");

        await UserRefreshAsync();
        _time.Now += TimeSpan.FromMinutes(1);
        await UserRefreshAsync();
        Assert.Equal(1, _client.VehicleRequests);

        _time.Now += TimeSpan.FromMinutes(1);
        await UserRefreshAsync();
        Assert.Equal(2, _client.VehicleRequests);
    }

    [Fact]
    public async Task Without_answer_the_refresh_succeeds_with_the_state_of_the_cloud()
    {
        await UserRefreshAsync();

        var tile = await TileAsync();
        Assert.Equal((T0.AddMinutes(-17), 19), (tile.VehicleReportedAt, tile.Charging!.BatteryLevel));
        Assert.Equal(1, _client.VehicleRequests);
    }

    [Fact]
    public async Task Rejected_request_does_not_fail_the_refresh()
    {
        _client.OnRequest = () => throw new ToyotaApiException(ToyotaEndpoint.ElectricStatus, "HTTP 403 Forbidden");

        await UserRefreshAsync();

        Assert.Equal(19, (await TileAsync()).Charging!.BatteryLevel);
    }

    [Fact]
    public async Task Vehicle_is_not_asked_while_the_cloud_is_failing_or_when_turned_off()
    {
        _client.Failing.Add(ToyotaEndpoint.ElectricStatus);
        await UserRefreshAsync();

        _client.Failing.Clear();
        _options.Enabled = false;
        await UserRefreshAsync();

        Assert.Equal(0, _client.VehicleRequests);
    }

    [Fact]
    public async Task Cancelled_refresh_ends_the_waiting()
    {
        _options.AnswerTimeout = TimeSpan.FromMinutes(1);
        using var cts = new CancellationTokenSource();
        _client.OnRequest = () =>
        {
            cts.Cancel();
            return true;
        };
        _plugin.UserRefreshRequested();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _plugin.RefreshAsync(cts.Token));
    }

    [Fact]
    public async Task Charging_at_the_wallbox_asks_once_until_the_vehicle_has_reported()
    {
        await _plugin.RefreshAsync(_ct);
        Answers(20, "charging");

        _wallbox.IsCharging = true;
        await PollAsync(15);
        Assert.Equal(1, _client.VehicleRequests);
        Assert.Equal(ChargingState.Charging, (await TileAsync()).Charging!.State);

        // Danach meldet es sich von selbst.
        await PollAsync(15);
        Assert.Equal(1, _client.VehicleRequests);
    }

    [Fact]
    public async Task Another_car_at_the_wallbox_leads_to_a_single_request()
    {
        Answers(19, "none");
        _wallbox.IsCharging = true;

        for (var i = 0; i < 8; i++)
        {
            await PollAsync(15);
        }

        Assert.Equal(1, _client.VehicleRequests);
    }

    [Fact]
    public async Task Charging_vehicle_is_asked_when_its_report_is_overdue()
    {
        _client.Electric = Report(T0, 30, "charging");
        await _plugin.RefreshAsync(_ct);
        await PollAsync(30);
        Assert.Equal(0, _client.VehicleRequests);

        Answers(100, "none");
        await PollAsync(1);

        Assert.Equal(1, _client.VehicleRequests);
        Assert.Equal(ChargingState.NotCharging, (await TileAsync()).Charging!.State);
    }

    [Fact]
    public async Task Automatic_requests_stop_after_three_without_answer_until_the_next_report()
    {
        _wallbox.IsCharging = true;
        for (var i = 0; i < 6; i++)
        {
            await PollAsync(15);
        }
        Assert.Equal(VehicleReportRequester.MaxUnanswered, _client.VehicleRequests);

        // Der Nutzer darf weiterhin fragen.
        await UserRefreshAsync();
        Assert.Equal(4, _client.VehicleRequests);

        _client.Electric = Report(_time.Now, 40, "charging");
        await PollAsync(31);
        Assert.Equal(5, _client.VehicleRequests);
    }
}
