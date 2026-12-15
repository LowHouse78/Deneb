using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Auto.History;
using Deneb.Plugins.Auto.Mapping;
using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto;

/// <summary>
/// Toyota C-HR+: Ladestand, Reichweite, Standort, Fahrzeugzustand, Verlauf.
/// </summary>
/// <remarks>
/// Ein Refresh ruft alle Toyota-Endpunkte parallel ab. Fällt einer aus, bleibt sein letzter Stand erhalten
/// und der Fehler steht in <see cref="AutoDetailData.Sources"/>; nur wenn alle ausfallen, schlägt der Refresh fehl.
/// Danach werden Kachel- und Detaildaten neu berechnet und – bei neuer Fahrzeugmeldung – ein Verlaufseintrag geschrieben.
/// </remarks>
public sealed partial class AutoPlugin(
    IToyotaApiClient client,
    ITelemetrySnapshotStore history,
    IOptions<AutoPluginOptions> options,
    TimeProvider time,
    ILogger<AutoPlugin> logger) : IDashboardPlugin
{
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private AutoSourceData _sources = AutoSourceData.Empty;
    private volatile Views? _views;

    private sealed record Views(AutoTileData Tile, AutoDetailData Detail);

    public string Id => "auto";

    public string Name => "Toyota C-HR+";

    public TileSize TileSize => TileSize.Large2x2;

    public TimeSpan PollInterval => options.Value.PollInterval;

    public Task<object?> GetTileDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Tile);

    public Task<object?> GetDetailDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Detail);

    public async Task RefreshAsync(CancellationToken ct)
    {
        await _refreshLock.WaitAsync(ct);
        try
        {
            await RefreshCoreAsync(ct);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task RefreshCoreAsync(CancellationToken ct)
    {
        var electric = FetchAsync(ToyotaEndpoint.ElectricStatus, client.GetElectricStatusAsync, ct);
        var telemetry = FetchAsync(ToyotaEndpoint.Telemetry, client.GetTelemetryAsync, ct);
        var location = FetchAsync(ToyotaEndpoint.Location, client.GetLocationAsync, ct);
        var vehicle = FetchAsync(ToyotaEndpoint.VehicleStatus, client.GetVehicleStatusAsync, ct);
        var health = FetchAsync(ToyotaEndpoint.VehicleHealth, client.GetVehicleHealthAsync, ct);
        var climate = FetchAsync(ToyotaEndpoint.ClimateStatus, client.GetClimateStatusAsync, ct);
        var service = FetchAsync(ToyotaEndpoint.ServiceHistory, client.GetServiceHistoryAsync, ct);
        var notifications = FetchAsync(ToyotaEndpoint.NotificationHistory, client.GetNotificationsAsync, ct);
        await Task.WhenAll(electric, telemetry, location, vehicle, health, climate, service, notifications);

        var now = time.GetUtcNow();
        var previous = _sources;
        var next = new AutoSourceData(
            previous.Electric.Apply(electric.Result, now),
            previous.Telemetry.Apply(telemetry.Result, now),
            previous.Location.Apply(location.Result, now),
            previous.VehicleStatus.Apply(vehicle.Result, now),
            previous.Health.Apply(health.Result, now),
            previous.Climate.Apply(climate.Result, now),
            previous.ServiceHistory.Apply(service.Result, now),
            previous.Notifications.Apply(notifications.Result, now));
        _sources = next;

        if (next.LastSuccess is { } fetchedAt)
        {
            _views = new Views(AutoViewBuilder.Tile(next, fetchedAt), AutoViewBuilder.Detail(next, fetchedAt));
        }

        if (electric.Result.Succeeded || telemetry.Result.Succeeded)
        {
            await RecordHistoryAsync(next, now, ct);
        }

        var failed = next.Sources.Where(s => s.LastError is not null).ToList();
        if (failed.Count == next.Sources.Count)
        {
            throw new InvalidOperationException($"Keine Toyota-Daten abrufbar. {failed[0].LastError}");
        }
    }

    private async Task<Fetched<T>> FetchAsync<T>(ToyotaEndpoint endpoint, Func<CancellationToken, Task<T>> fetch, CancellationToken ct)
        where T : class
    {
        try
        {
            return new Fetched<T>(await fetch(ct), null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            LogFetchFailed(endpoint, ex.Message);
            return new Fetched<T>(null, ex.Message);
        }
    }

    private async Task RecordHistoryAsync(AutoSourceData s, DateTimeOffset now, CancellationToken ct)
    {
        if (s.VehicleReportedAt is not { } vehicleTime)
        {
            return;
        }
        var e = s.Electric.Value;
        var t = s.Telemetry.Value;
        var snapshot = new TelemetrySnapshot(
            vehicleTime,
            now,
            e?.BatteryLevel ?? t?.BatteryLevel,
            e?.EvRangeWithAc?.Value ?? t?.DistanceToEmpty?.Value,
            e?.EvRange?.Value,
            t?.Odometer?.Value,
            e?.ChargingStatus ?? t?.ChargingStatus);
        try
        {
            if (await history.AddAsync(snapshot, ct))
            {
                LogHistoryRecorded(vehicleTime);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Der Verlauf ist Beiwerk: Ein Fehler hier darf die aktuelle Anzeige nicht verhindern.
            LogHistoryFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Toyota-Endpunkt {Endpoint} fehlgeschlagen: {Error}")]
    private partial void LogFetchFailed(ToyotaEndpoint endpoint, string error);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Verlaufseintrag für Fahrzeugmeldung {VehicleTime:o} gespeichert")]
    private partial void LogHistoryRecorded(DateTimeOffset vehicleTime);

    [LoggerMessage(Level = LogLevel.Error, Message = "Verlaufseintrag konnte nicht gespeichert werden")]
    private partial void LogHistoryFailed(Exception ex);
}
