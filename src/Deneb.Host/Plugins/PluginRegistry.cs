using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Deneb.Plugins.Abstractions;

namespace Deneb.Host.Plugins;

/// <summary>Letzter bekannter Abrufstatus eines Plugins (alle Zeiten UTC).</summary>
/// <param name="LastRefresh">Zeitpunkt des letzten erfolgreichen Refresh („Abgerufen HH:MM“).</param>
/// <param name="LastAttempt">Zeitpunkt des letzten Versuchs, erfolgreich oder nicht.</param>
/// <param name="LastError">Fehlermeldung des letzten Versuchs, <c>null</c> wenn er erfolgreich war.</param>
public sealed record PluginStatus(DateTimeOffset? LastRefresh, DateTimeOffset? LastAttempt, string? LastError)
{
    public static readonly PluginStatus Initial = new(null, null, null);
}

/// <summary>
/// Alle registrierten Plugins in Registrierungsreihenfolge, plus ihr Abrufstatus.
/// Prüft beim Erzeugen (also beim Start des Hosts), dass die Plugins gültig konfiguriert sind.
/// </summary>
public sealed partial class PluginRegistry
{
    /// <summary>Obergrenze, weil das Intervall als Wartezeit in Millisekunden (int) verwendet wird.</summary>
    internal static readonly TimeSpan MaxPollInterval = TimeSpan.FromDays(1);

    private readonly Dictionary<string, IDashboardPlugin> _byId = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, PluginStatus> _status = new(StringComparer.Ordinal);

    public PluginRegistry(IEnumerable<IDashboardPlugin> plugins)
    {
        var list = plugins.ToList();
        foreach (var plugin in list)
        {
            Validate(plugin);
            if (!_byId.TryAdd(plugin.Id, plugin))
            {
                throw new InvalidOperationException(
                    $"Plugin-Id '{plugin.Id}' ist mehrfach registriert ({_byId[plugin.Id].GetType().Name}, {plugin.GetType().Name}).");
            }
            _status[plugin.Id] = PluginStatus.Initial;
        }
        Plugins = list;
    }

    /// <summary>Plugins in Registrierungsreihenfolge (= Reihenfolge der Kacheln).</summary>
    public IReadOnlyList<IDashboardPlugin> Plugins { get; }

    public bool TryGet(string id, out IDashboardPlugin plugin) => _byId.TryGetValue(id, out plugin!);

    public PluginStatus GetStatus(string id) =>
        _status.TryGetValue(id, out var status) ? status : throw new KeyNotFoundException($"Unbekanntes Plugin '{id}'.");

    internal void RecordSuccess(string id, DateTimeOffset at) =>
        _status[id] = new PluginStatus(LastRefresh: at, LastAttempt: at, LastError: null);

    internal void RecordFailure(string id, DateTimeOffset at, string error) =>
        _status.AddOrUpdate(
            id,
            _ => new PluginStatus(null, at, error),
            (_, previous) => previous with { LastAttempt = at, LastError = error });

    private static void Validate(IDashboardPlugin plugin)
    {
        var type = plugin.GetType().Name;
        if (string.IsNullOrEmpty(plugin.Id) || !IdPattern().IsMatch(plugin.Id))
        {
            throw new InvalidOperationException(
                $"{type}: Plugin-Id '{plugin.Id}' ist ungültig. Erlaubt sind Kleinbuchstaben, Ziffern und '-', z. B. \"auto\".");
        }
        if (string.IsNullOrWhiteSpace(plugin.Name))
        {
            throw new InvalidOperationException($"{type}: Plugin '{plugin.Id}' hat keinen Namen.");
        }
        if (plugin.PollInterval <= TimeSpan.Zero || plugin.PollInterval > MaxPollInterval)
        {
            throw new InvalidOperationException(
                $"{type}: PollInterval von '{plugin.Id}' muss größer als 0 und höchstens {MaxPollInterval.TotalHours:0} h sein (ist {plugin.PollInterval}).");
        }
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]*$")]
    private static partial Regex IdPattern();
}
