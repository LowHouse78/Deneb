using System.Globalization;
using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Mapping;
using Deneb.Plugins.Pv.Model;
using Deneb.Plugins.Pv.Wattpilot;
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
/// Ist eine Wallbox (Wattpilot) eingerichtet, kommt ihr Stand aus der Verbindung im Hintergrund
/// (<see cref="IWattpilotSource"/>); ihre Ladeleistung wird wie in Solar.web als eigener Verbraucher gezeigt.
/// Vergangene Tage liefert <see cref="GetDetailItemAsync"/> aus dem gespeicherten Verlauf; was dort fehlt, wird einmal aus
/// dem Archiv der Datamanager geholt (<see cref="PvArchive"/>). Lücken von heute werden nach dem Start ebenso gefüllt.
/// </remarks>
public sealed partial class PvPlugin : IDashboardPlugin, IPluginCredentials, IPluginDetailItems
{
    /// <summary>Weiter zurück blättert niemand, und so lange heben die Datamanager nichts auf.</summary>
    private const int MaxYearsBack = 20;

    private static readonly TimeSpan BackfillRetry = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan BackfillSlack = TimeSpan.FromMinutes(15);

    private readonly IFroniusClient _client;
    private readonly IOptionsMonitor<FroniusOptions> _fronius;
    private readonly IWattpilotSource _wattpilot;
    private readonly IOptionsMonitor<WattpilotOptions> _wattpilotOptions;
    private readonly IPowerHistoryStore _history;
    private readonly PvArchive _archive;
    private readonly PvPluginOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<PvPlugin> _logger;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly PowerBucketAccumulator _bucket = new(PowerHistory.BucketSize);
    private readonly List<PowerSample> _today = [];
    private PvSourceData _sources;
    private DateTimeOffset? _todayStart;
    private Task<PvDaySamples>? _backfill;
    private DateTimeOffset _backfillAfter;
    private volatile Views? _views;

    private sealed record Views(PvTileData Tile, PvDetailData Detail);

    public PvPlugin(
        IFroniusClient client,
        IPowerHistoryStore history,
        IOptions<PvPluginOptions> options,
        IOptionsMonitor<FroniusOptions> fronius,
        IWattpilotSource wattpilot,
        IOptionsMonitor<WattpilotOptions> wattpilotOptions,
        TimeProvider time,
        ILogger<PvPlugin> logger)
    {
        _wattpilot = wattpilot;
        _wattpilotOptions = wattpilotOptions;
        _client = client;
        _history = history;
        _options = options.Value;
        _time = time;
        _logger = logger;
        _fronius = fronius;
        _archive = new PvArchive(client, history, time, logger);
        _backfillAfter = _options.FillTodayFromArchive ? DateTimeOffset.MinValue : DateTimeOffset.MaxValue;
        var systems = fronius.CurrentValue.Systems;
        _sources = new PvSourceData([.. systems.Select(SystemSources.Empty)]);
        CredentialFields = [.. systems.Select((system, i) => new CredentialField(
            $"{FroniusOptions.SectionName}:Systems:{i}:{nameof(FroniusSystemOptions.BaseUrl)}",
            system.DisplayName,
            CredentialKind.Address,
            "Adresse des Datamanagers im Heimnetz, z. B. http://192.168.178.20")),
            new CredentialField(
                $"{WattpilotOptions.SectionName}:{nameof(WattpilotOptions.Address)}",
                "Wallbox (Wattpilot)",
                CredentialKind.Address,
                "Adresse des Wattpilot im Heimnetz, z. B. http://192.168.178.30 – leer lassen, wenn es keine Wallbox gibt",
                Required: false),
            new CredentialField(
                $"{WattpilotOptions.SectionName}:{nameof(WattpilotOptions.Password)}",
                "Passwort der Wallbox",
                CredentialKind.Secret,
                "Aus der Wattpilot-App (Einstellungen → WLAN → Passwort anzeigen) oder vom Aufkleber – nicht das Passwort des Fronius-Kontos",
                Required: false)];
    }

    /// <summary>
    /// Adressen der Datamanager und Zugang zur Wallbox. Die lokale Solar API braucht keine Anmeldung; Name und
    /// Reihenfolge der Anlagen bleiben in appsettings.json, nur die Adresse lässt sich in den Einstellungen ändern
    /// (gilt ab dem nächsten Abruf). Die Wallbox verbindet sich nach dem Speichern neu.
    /// </summary>
    public IReadOnlyList<CredentialField> CredentialFields { get; }

    public string Id => "pv";

    public string Name => "Photovoltaik";

    public TileSize TileSize => TileSize.Wide2x1;

    public TimeSpan PollInterval => _options.PollInterval;

    public Task<object?> GetTileDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Tile);

    public Task<object?> GetDetailDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Detail);

    /// <summary>
    /// Ein vergangener Tag (<paramref name="key"/> = "yyyy-MM-dd", Berliner Kalendertag) als <see cref="PvPastDay"/>;
    /// <c>null</c> für heute, die Zukunft und Unlesbares. Der erste Aufruf eines Tages kann 10–20 s dauern (Archiv).
    /// </summary>
    public async Task<object?> GetDetailItemAsync(string key, CancellationToken ct)
    {
        var now = _time.GetUtcNow();
        var today = BerlinTime.DayOf(now);
        if (!DateOnly.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || day >= today || day < today.AddYears(-MaxYearsBack))
        {
            return null;
        }

        var systems = _fronius.CurrentValue.Systems;
        var result = await _archive.GetDayAsync(day, systems, ct);
        return new PvPastDay(
            PvViewBuilder.Day(BerlinTime.StartOfDay(day), result.Samples, now),
            Names(result.SystemsWithoutData),
            Names(result.FailedSystems));

        IReadOnlyList<string> Names(IReadOnlyList<string> ids) =>
            [.. ids.Select(id => systems.FirstOrDefault(s => s.Id == id)?.DisplayName ?? id)];
    }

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

        // Geänderte Adressen (Einstellungen) übernehmen; Anlagen kommen und gehen nur mit einem Neustart.
        var options = _fronius.CurrentValue.Systems;
        var systems = _sources.Systems.Select(s =>
            options.FirstOrDefault(o => o.Id == s.System.Id) is { } o && o.BaseUrl != s.System.BaseUrl ? s with { System = o } : s);
        var next = new PvSourceData(
            await Task.WhenAll(systems.Select(s => RefreshSystemAsync(s, ct))),
            _wattpilot.Current,
            _wattpilotOptions.CurrentValue.Name);
        _sources = next;

        var now = _time.GetUtcNow();
        await RecordHistoryAsync(next, now, ct);
        BackfillToday(now);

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
                _today.AddRange(await _history.GetRangeAsync(dayStart, BerlinTime.StartOfDay(BerlinTime.DayOf(now).AddDays(1)), ct));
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

    /// <summary>
    /// Füllt Lücken von heute aus dem Archiv, einmal je Programmlauf. Die Abfrage dauert länger als ein Refresh und läuft
    /// deshalb nebenher; übernommen wird ihr Ergebnis von dem Refresh, der sie fertig vorfindet.
    /// </summary>
    private void BackfillToday(DateTimeOffset now)
    {
        if (_backfill is null)
        {
            if (now >= _backfillAfter && HasGapToday(now))
            {
                var systems = _fronius.CurrentValue.Systems;
                _backfill = Task.Run(() => _archive.GetDayAsync(BerlinTime.DayOf(now), systems, CancellationToken.None), CancellationToken.None);
            }
            return;
        }
        if (!_backfill.IsCompleted)
        {
            return;
        }

        var finished = _backfill;
        _backfill = null;
        if (finished.IsCompletedSuccessfully && finished.Result.FailedSystems.Count == 0)
        {
            _backfillAfter = DateTimeOffset.MaxValue;
            // Die Datenbank enthält auch die eigenen Abschnitte; nur was dort (noch) nicht steht, bleibt aus dem Speicher.
            var stored = finished.Result.Samples.Where(s => s.Start >= _todayStart).ToList();
            var starts = stored.Select(s => s.Start).ToHashSet();
            stored.AddRange(_today.Where(s => !starts.Contains(s.Start)));
            _today.Clear();
            _today.AddRange(stored);
            return;
        }

        _backfillAfter = now + BackfillRetry;
        if (finished.Exception is { } ex)
        {
            LogBackfillFailed(ex.GetBaseException());
        }
    }

    /// <summary>Fehlt heute ein Abschnitt? Die letzten Minuten zählen nicht, sie stehen auch im Archiv noch nicht.</summary>
    private bool HasGapToday(DateTimeOffset now)
    {
        if (_todayStart is not { } start)
        {
            return false;
        }
        var known = _today.Where(s => s.LoadW is not null).Select(s => s.Start).ToHashSet();
        for (var at = start.ToUniversalTime(); at <= now - BackfillSlack; at += PowerHistory.BucketSize)
        {
            if (!known.Contains(at))
            {
                return true;
            }
        }
        return false;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Lücken im heutigen PV-Verlauf konnten nicht gefüllt werden")]
    private partial void LogBackfillFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fronius-Anlage {SystemId}, Endpunkt {Endpoint} fehlgeschlagen: {Error}")]
    private partial void LogFetchFailed(string systemId, FroniusEndpoint endpoint, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "PV-Tagesverlauf konnte nicht geladen werden")]
    private partial void LogHistoryLoadFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "PV-Verlaufseintrag konnte nicht gespeichert werden")]
    private partial void LogHistorySaveFailed(Exception ex);
}
