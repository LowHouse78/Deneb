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
/// Ein Refresh ruft alle Toyota-Endpunkte parallel ab. Das liefert nur den letzten Stand der Cloud; aktualisiert der Nutzer
/// oder lädt das Fahrzeug, ohne sich gemeldet zu haben, wird es selbst gefragt und danach noch einmal abgerufen
/// (<see cref="VehicleReportRequester"/>). Fällt einer aus, bleibt sein letzter Stand erhalten
/// und der Fehler steht in <see cref="AutoDetailData.Sources"/>; nur wenn alle ausfallen, schlägt der Refresh fehl.
/// Danach wird – bei neuer Fahrzeugmeldung – ein Verlaufseintrag geschrieben, die Laufleistung im Vertragsjahr und
/// -monat aus dem Verlauf bestimmt und Kachel- und Detaildaten neu berechnet.
/// </remarks>
public sealed partial class AutoPlugin(
    IToyotaApiClient client,
    ITelemetrySnapshotStore history,
    IOptions<AutoPluginOptions> options,
    IEnumerable<IVehicleChargingSignal> chargingSignals,
    TimeProvider time,
    ILogger<AutoPlugin> logger) : IDashboardPlugin, IPluginCredentials, IPluginUserRefresh
{
    private const string Toyota = ToyotaApiOptions.SectionName;

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly VehicleReportRequester _vehicle = new(client, options.Value.VehicleRequest, chargingSignals, time, logger);
    private AutoSourceData _sources = AutoSourceData.Empty;
    private volatile Views? _views;

    private sealed record Views(AutoTileData Tile, AutoDetailData Detail);

    public string Id => "auto";

    public string Name => "Toyota C-HR+";

    public TileSize TileSize => TileSize.Large2x2;

    public TimeSpan PollInterval => options.Value.PollInterval;

    /// <summary>Anmeldung der MyToyota-App; die Sitzung meldet sich nach einer Änderung neu an.</summary>
    public IReadOnlyList<CredentialField> CredentialFields { get; } =
    [
        new($"{Toyota}:{nameof(ToyotaApiOptions.Username)}", "Benutzername", CredentialKind.Identifier,
            "E-Mail-Adresse des MyToyota-Kontos"),
        new($"{Toyota}:{nameof(ToyotaApiOptions.Password)}", "Passwort", CredentialKind.Secret,
            "Passwort des MyToyota-Kontos"),
        new($"{Toyota}:{nameof(ToyotaApiOptions.ApiKey)}", "API-Schlüssel", CredentialKind.Secret,
            "x-api-key der MyToyota-App"),
    ];

    public Task<object?> GetTileDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Tile);

    public Task<object?> GetDetailDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Detail);

    public void UserRefreshRequested() => _vehicle.UserRequested();

    public async Task RefreshAsync(CancellationToken ct)
    {
        await _refreshLock.WaitAsync(ct);
        try
        {
            var byUser = _vehicle.TakeUserRequest();
            await FetchAllAsync(ct);
            if (await _vehicle.RequestIfNeededAsync(_sources, byUser, ct))
            {
                await FetchAllAsync(ct);
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    /// <summary>Holt den Stand der Cloud und berechnet Verlauf, Kachel und Detail neu.</summary>
    private async Task FetchAllAsync(CancellationToken ct)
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

        if (electric.Result.Succeeded || telemetry.Result.Succeeded)
        {
            await RecordHistoryAsync(next, now, ct);
        }

        if (next.LastSuccess is { } fetchedAt)
        {
            var mileage = await MileageAsync(next, now, ct);
            _views = new Views(AutoViewBuilder.Tile(next, fetchedAt, mileage), AutoViewBuilder.Detail(next, fetchedAt, mileage));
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

    /// <summary>Laufleistung im aktuellen Vertragsjahr und -monat; <c>null</c>, wenn kein Starttag konfiguriert ist.</summary>
    private async Task<MileageInfo?> MileageAsync(AutoSourceData s, DateTimeOffset now, CancellationToken ct)
    {
        var o = options.Value.Mileage;
        if (o.StartDate is not { } start)
        {
            return null;
        }
        var today = BerlinTime.Date(now);
        var year = MileageBuilder.ContractYear(start, today);
        var month = MileageBuilder.ContractMonth(start, today);
        if (s.Telemetry.Value?.Odometer?.Value is not { } odometer || year is not { } y || month is not { } m)
        {
            return new MileageInfo(start, o.AnnualLimitKm, o.WarnAtPercent, null, null);
        }

        var yearStart = await OdometerAtAsync(y.Start, o, ct);
        var monthStart = m.Start == y.Start ? yearStart : await OdometerAtAsync(m.Start, o, ct);
        return new MileageInfo(
            start,
            o.AnnualLimitKm,
            o.WarnAtPercent,
            yearStart is null ? null : MileageBuilder.Period(y, o.AnnualLimitKm, o.WarnAtPercent, odometer, yearStart),
            monthStart is null
                ? null
                : MileageBuilder.Period(m, MileageBuilder.MonthLimitKm(o.AnnualLimitKm), o.WarnAtPercent, odometer, monthStart));
    }

    /// <summary>
    /// Kilometerstand zu Beginn von <paramref name="day"/>: am Starttag der konfigurierte Wert, sonst die letzte
    /// Fahrzeugmeldung vor Mitternacht aus dem Verlauf (ersatzweise die erste danach).
    /// </summary>
    private async Task<OdometerReference?> OdometerAtAsync(DateOnly day, MileageOptions o, CancellationToken ct)
    {
        if (day == o.StartDate && o.StartOdometerKm is { } configured)
        {
            return new OdometerReference(day, configured);
        }
        try
        {
            if (await history.FindOdometerAsync(BerlinTime.StartOf(day), ct) is not { OdometerKm: { } km } snapshot)
            {
                return null;
            }
            var reported = BerlinTime.Date(snapshot.VehicleTimestamp);
            return new OdometerReference(reported > day ? reported : day, km);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Wie beim Schreiben: Ohne Verlauf fehlt nur die Laufleistung, der Rest wird angezeigt.
            LogMileageFailed(ex);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Toyota-Endpunkt {Endpoint} fehlgeschlagen: {Error}")]
    private partial void LogFetchFailed(ToyotaEndpoint endpoint, string error);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Verlaufseintrag für Fahrzeugmeldung {VehicleTime:o} gespeichert")]
    private partial void LogHistoryRecorded(DateTimeOffset vehicleTime);

    [LoggerMessage(Level = LogLevel.Error, Message = "Verlaufseintrag konnte nicht gespeichert werden")]
    private partial void LogHistoryFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Kilometerstand für die Laufleistung konnte nicht aus dem Verlauf gelesen werden")]
    private partial void LogMileageFailed(Exception ex);
}
