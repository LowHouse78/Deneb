using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Mapping;
using Deneb.Plugins.Pv.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv;

/// <summary>
/// Photovoltaik: Leistungsfluss (PV, Hausverbrauch, Netz, Akku), Erträge und Tagesverlauf aller Fronius-Anlagen
/// hinter einem Netzanschluss.
/// </summary>
/// <remarks>
/// Ein Refresh fragt alle Anlagen parallel ab (Leistungsfluss bei jedem Refresh, Wechselrichter-Status und Speicher
/// alle <see cref="PvPluginOptions.DeviceInfoInterval"/>). Fällt eine Anlage aus, bleibt ihr letzter Stand erhalten,
/// zählt nach <see cref="PvPluginOptions.StaleAfter"/> aber nicht mehr zu den Momentanwerten; der Fehler steht in
/// <see cref="PvDetailData.Sources"/>. Nur wenn der Leistungsfluss keiner Anlage abrufbar ist, schlägt der Refresh fehl.
/// Die Momentanwerte jedes Refreshs werden zu 5-Minuten-Mittelwerten zusammengefasst und gespeichert (Tagesverlauf).
/// </remarks>
public sealed partial class PvPlugin : IDashboardPlugin
{
    private readonly IFroniusClient _client;
    private readonly IPowerHistoryStore _history;
    private readonly PvPluginOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<PvPlugin> _logger;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly PowerBucketAccumulator _bucket = new(PowerHistory.BucketSize);
    private readonly List<PowerSample> _today = [];
    private PvSourceData _sources;
    private DateTimeOffset? _todayStart;
    private volatile Views? _views;

    private sealed record Views(PvTileData Tile, PvDetailData Detail);

    public PvPlugin(
        IFroniusClient client,
        IPowerHistoryStore history,
        IOptions<PvPluginOptions> options,
        IOptions<FroniusOptions> fronius,
        TimeProvider time,
        ILogger<PvPlugin> logger)
    {
        _client = client;
        _history = history;
        _options = options.Value;
        _time = time;
        _logger = logger;
        _sources = new PvSourceData([.. fronius.Value.Systems.Select(SystemSources.Empty)]);
    }

    public string Id => "pv";

    public string Name => "Photovoltaik";

    public TileSize TileSize => TileSize.Wide2x1;

    public TimeSpan PollInterval => _options.PollInterval;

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
        if (_sources.Systems.Count == 0)
        {
            throw new InvalidOperationException($"Keine Fronius-Anlage konfiguriert ({FroniusOptions.SectionName}:Systems).");
        }

        var next = new PvSourceData(await Task.WhenAll(_sources.Systems.Select(s => RefreshSystemAsync(s, ct))));
        _sources = next;

        var now = _time.GetUtcNow();
        await RecordHistoryAsync(next, now, ct);

        if (next.LastSuccess is { } fetchedAt)
        {
            // Gespeicherte Abschnitte plus der laufende (dieser ersetzt einen gleichen aus der Datenbank).
            IReadOnlyList<PowerSample> today = _bucket.Current is { } current
                ? [.. _today.Where(p => p.Start != current.Start), current]
                : [.. _today];
            _views = new Views(
                PvViewBuilder.Tile(next, fetchedAt, now, _options.StaleAfter),
                PvViewBuilder.Detail(next, fetchedAt, now, _options.StaleAfter, today));
        }

        if (next.Systems.All(s => s.PowerFlow.LastError is not null))
        {
            throw new InvalidOperationException($"Keine Fronius-Anlage erreichbar. {next.Systems[0].PowerFlow.LastError}");
        }
    }

    private async Task<SystemSources> RefreshSystemAsync(SystemSources current, CancellationToken ct)
    {
        var system = current.System;
        var flow = await FetchAsync(system.Id, FroniusEndpoint.PowerFlow, c => _client.GetPowerFlowAsync(system, c), ct);
        var next = current with { PowerFlow = current.PowerFlow.Apply(flow, _time.GetUtcNow()) };

        var now = _time.GetUtcNow();
        if (next.DeviceInfoAttempt is { } last && now - last < _options.DeviceInfoInterval)
        {
            return next;
        }

        var inverters = FetchAsync(system.Id, FroniusEndpoint.InverterInfo, c => _client.GetInverterInfoAsync(system, c), ct);
        // Ältere Datamanager ohne Speicher kennen den Endpunkt nicht (404): nur bei Anlagen mit Akku fragen.
        var storage = next.HasBattery
            ? FetchAsync(system.Id, FroniusEndpoint.Storage, c => _client.GetStorageAsync(system, c), ct)
            : null;
        if (storage is null)
        {
            await inverters;
        }
        else
        {
            await Task.WhenAll(inverters, storage);
        }

        now = _time.GetUtcNow();
        return next with
        {
            Inverters = next.Inverters.Apply(inverters.Result, now),
            Storage = storage is null ? next.Storage : next.Storage.Apply(storage.Result, now),
            DeviceInfoAttempt = now,
        };
    }

    private async Task<Fetched<T>> FetchAsync<T>(string systemId, FroniusEndpoint endpoint, Func<CancellationToken, Task<T>> fetch, CancellationToken ct)
        where T : class
    {
        try
        {
            return new Fetched<T>(await fetch(ct), null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            LogFetchFailed(systemId, endpoint, ex.Message);
            return new Fetched<T>(null, ex.Message);
        }
    }

    /// <summary>Nimmt die Momentanwerte in den Tagesverlauf auf und speichert abgeschlossene Abschnitte.</summary>
    private async Task RecordHistoryAsync(PvSourceData sources, DateTimeOffset now, CancellationToken ct)
    {
        var dayStart = BerlinTime.StartOfDay(now);
        if (_todayStart is null)
        {
            _todayStart = dayStart;
            try
            {
                _today.AddRange(await _history.GetRangeAsync(dayStart, dayStart.AddDays(1), ct));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                LogHistoryLoadFailed(ex);
            }
        }
        else if (_todayStart != dayStart)
        {
            _todayStart = dayStart;
            _today.RemoveAll(p => p.Start < dayStart);
        }

        var live = PvViewBuilder.Now(sources, now, _options.StaleAfter);
        if (live.PvW is null)
        {
            return; // keine Anlage mit aktuellen Werten
        }

        if (_bucket.Add(now, live) is not { } finished)
        {
            return;
        }
        if (finished.Start >= dayStart)
        {
            _today.RemoveAll(p => p.Start == finished.Start);
            _today.Add(finished);
        }
        try
        {
            await _history.SaveAsync(finished, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Der Verlauf ist Beiwerk: Ein Fehler hier darf die aktuelle Anzeige nicht verhindern.
            LogHistorySaveFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fronius-Anlage {SystemId}, Endpunkt {Endpoint} fehlgeschlagen: {Error}")]
    private partial void LogFetchFailed(string systemId, FroniusEndpoint endpoint, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "PV-Tagesverlauf konnte nicht geladen werden")]
    private partial void LogHistoryLoadFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "PV-Verlaufseintrag konnte nicht gespeichert werden")]
    private partial void LogHistorySaveFailed(Exception ex);
}
