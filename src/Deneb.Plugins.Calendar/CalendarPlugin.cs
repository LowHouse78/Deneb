using System.Globalization;
using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Calendar.Mapping;
using Deneb.Plugins.Calendar.Model;
using Deneb.Plugins.Calendar.Source;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Calendar;

/// <summary>
/// Kalender: Die Kachel zeigt den nächsten Termin und die folgenden, die Detailansicht einen Monat mit Tagesliste.
/// Andere Monate ruft sie einzeln ab (<see cref="GetDetailItemAsync"/>).
/// </summary>
/// <remarks>
/// Datenquelle (<see cref="ICalendarSource"/>) nach <c>Calendar:Mode</c>. Abfragen lesen nur den Stand des letzten
/// Refreshs, auch beim Blättern.
/// </remarks>
public sealed class CalendarPlugin(ICalendarSource source, IOptionsMonitor<CalendarPluginOptions> options, TimeProvider time)
    : IDashboardPlugin, IPluginDetailItems, IPluginCredentials
{
    private readonly TimeSpan _pollInterval = options.CurrentValue.PollInterval;
    private volatile CalendarViews? _views;

    public const string PluginId = "calendar";

    public string Id => PluginId;

    public string Name => "Kalender";

    public TileSize TileSize => TileSize.Wide2x1;

    public TimeSpan PollInterval => _pollInterval;

    /// <summary>
    /// Alle eingerichteten Kalender und der nächste freie Platz. Die Adresse ist ein Geheimnis: Wer sie kennt, kann den
    /// Kalender lesen.
    /// </summary>
    public IReadOnlyList<CredentialField> CredentialFields
    {
        get
        {
            var calendars = options.CurrentValue.Calendars;
            var slots = Enumerable.Range(1, CalendarPluginOptions.MaxCalendars).Select(n => n.ToString(CultureInfo.InvariantCulture)).ToList();
            var free = slots.Find(slot => !IsUsed(slot));
            return [.. slots.Where(slot => slot == free || IsUsed(slot)).SelectMany(Fields)];

            bool IsUsed(string slot) =>
                calendars.TryGetValue(slot, out var c) && !(string.IsNullOrWhiteSpace(c.Address) && string.IsNullOrWhiteSpace(c.Name));
        }
    }

    private static IEnumerable<CredentialField> Fields(string slot)
    {
        var prefix = $"{CalendarPluginOptions.SectionName}:{nameof(CalendarPluginOptions.Calendars)}:{slot}";
        var group = $"Kalender {slot}";
        yield return new($"{prefix}:{nameof(CalendarFeedOptions.Address)}", "iCal-Adresse", CredentialKind.SecretAddress,
            "Beginnt mit https:// und endet bei Google auf basic.ics", Required: false, group);
        yield return new($"{prefix}:{nameof(CalendarFeedOptions.Name)}", "Name", CredentialKind.Text,
            "Leer lassen für den Namen aus dem Kalender", Required: false, group);
    }

    public async Task RefreshAsync(CancellationToken ct)
    {
        var snapshot = await source.LoadAsync(ct).ConfigureAwait(false);
        _views = new CalendarViews(source.Kind, snapshot, time.GetUtcNow());
    }

    public Task<object?> GetTileDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.Tile);

    public Task<object?> GetDetailDataAsync(CancellationToken ct) => Task.FromResult<object?>(_views?.CurrentMonth);

    /// <param name="key">Monat, z. B. <c>2026-12</c>.</param>
    public Task<object?> GetDetailItemAsync(string key, CancellationToken ct) => Task.FromResult<object?>(_views?.Month(key));
}
