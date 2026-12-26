using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.Fronius.Dtos;
using Deneb.Plugins.Pv.Mapping;
using Microsoft.Extensions.Logging;

namespace Deneb.Plugins.Pv.History;

/// <param name="Samples">Alle Abschnitte des Tages, die jetzt gespeichert sind.</param>
/// <param name="SystemsWithoutData">Ids der Anlagen ohne Archivdaten für den Tag.</param>
/// <param name="FailedSystems">Ids der Anlagen, deren Archiv nicht abrufbar war (dann wurde nichts übernommen).</param>
internal sealed record PvDaySamples(
    IReadOnlyList<PowerSample> Samples, IReadOnlyList<string> SystemsWithoutData, IReadOnlyList<string> FailedSystems);

/// <summary>
/// Ergänzt den gespeicherten Verlauf um Tage und Lücken aus dem Archiv der Datamanager. Jeder abgeschlossene Tag wird nur
/// einmal geholt.
/// </summary>
/// <remarks>
/// Das Archiv der Geräte ist langsam und verklemmt sich, wenn Anfragen sich stapeln oder abgebrochen werden. Deshalb
/// läuft immer nur ein Tag gleichzeitig (die Anlagen darin parallel, es sind verschiedene Geräte), eine begonnene Abfrage
/// läuft auch dann zu Ende, wenn niemand mehr darauf wartet, und nach einem Fehler gilt eine Pause.
/// </remarks>
internal sealed partial class PvArchive(IFroniusClient client, IPowerHistoryStore history, TimeProvider time, ILogger logger)
{
    /// <summary>Pause nach einem fehlgeschlagenen Abruf.</summary>
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    /// <summary>So lange nach Mitternacht gilt ein Tag noch als unvollständig (Uhren gehen anders, letzte Werte fehlen noch).</summary>
    internal static readonly TimeSpan SettleTime = TimeSpan.FromHours(1);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _retryAfter;
    private IReadOnlyList<string> _lastFailed = [];

    /// <summary>Verlauf eines Tages; was fehlt, kommt vorher aus dem Archiv.</summary>
    /// <param name="ct">Beendet nur das Warten in der Schlange, keine laufende Abfrage.</param>
    public async Task<PvDaySamples> GetDayAsync(DateOnly day, IReadOnlyList<FroniusSystemOptions> systems, CancellationToken ct)
    {
        if (await FindStoredAsync(day, ct) is { } stored)
        {
            return stored;
        }

        await _gate.WaitAsync(ct);
        try
        {
            // Inzwischen von einer anderen Anfrage geholt?
            if (await FindStoredAsync(day, ct) is { } meanwhile)
            {
                return meanwhile;
            }
            if (time.GetUtcNow() < _retryAfter)
            {
                return new PvDaySamples(await LoadAsync(day, ct), [], _lastFailed);
            }
            return await FetchAsync(day, systems);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Der gespeicherte Tag, wenn er lückenlos aufgezeichnet oder sein Archiv schon übernommen ist.</summary>
    private async Task<PvDaySamples?> FindStoredAsync(DateOnly day, CancellationToken ct)
    {
        var samples = await LoadAsync(day, ct);
        if (await history.GetArchivedDayAsync(day, ct) is { } archived)
        {
            return new PvDaySamples(samples, archived.SystemsWithoutData, []);
        }
        var length = BerlinTime.StartOfDay(day.AddDays(1)) - BerlinTime.StartOfDay(day);
        return samples.Count(s => s.LoadW is not null) >= length / PowerHistory.BucketSize
            ? new PvDaySamples(samples, [], [])
            : null;
    }

    private async Task<PvDaySamples> FetchAsync(DateOnly day, IReadOnlyList<FroniusSystemOptions> systems)
    {
        var archives = await Task.WhenAll(systems.Select(s => TryFetchAsync(s, day)));
        var failed = systems.Where((_, i) => archives[i] is null).Select(s => s.Id).ToList();
        if (failed.Count > 0)
        {
            _lastFailed = failed;
            _retryAfter = time.GetUtcNow() + RetryDelay;
            return new PvDaySamples(await LoadAsync(day, CancellationToken.None), [], failed);
        }

        var now = time.GetUtcNow();
        var empty = systems.Where((_, i) => archives[i]!.Nodes.Count == 0).Select(s => s.Id).ToList();
        var settled = now >= BerlinTime.StartOfDay(day.AddDays(1)) + SettleTime;
        await history.FillFromArchiveAsync(
            ArchiveMapper.Samples(day, archives!, now),
            settled ? new ArchivedDay(day, empty) : null,
            CancellationToken.None);
        return new PvDaySamples(await LoadAsync(day, CancellationToken.None), empty, []);
    }

    private async Task<FroniusArchive?> TryFetchAsync(FroniusSystemOptions system, DateOnly day)
    {
        try
        {
            return (await client.GetArchiveAsync(system, day, CancellationToken.None)).Data;
        }
        catch (Exception ex)
        {
            LogArchiveFailed(system.Id, day, ex.Message);
            return null;
        }
    }

    private Task<IReadOnlyList<PowerSample>> LoadAsync(DateOnly day, CancellationToken ct) =>
        history.GetRangeAsync(BerlinTime.StartOfDay(day), BerlinTime.StartOfDay(day.AddDays(1)), ct);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fronius-Anlage {SystemId}: Archiv für {Day} fehlgeschlagen: {Error}")]
    private partial void LogArchiveFailed(string systemId, DateOnly day, string error);
}
