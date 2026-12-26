using System.Globalization;
using Deneb.Plugins.Calendar.Model;
using Deneb.Plugins.Calendar.Source;

namespace Deneb.Plugins.Calendar.Mapping;

/// <summary>Kachel- und Detaildaten aus einem Stand der Quelle.</summary>
internal sealed class CalendarViews
{
    /// <summary>So viele Tage nach heute reicht die Kachel.</summary>
    public const int TileDaysAhead = 30;

    /// <summary>Höchstzahl kommender Termine in der Kachel; die von heute kommen immer alle.</summary>
    public const int TileEventsAhead = 12;

    /// <summary>Das Kalenderblatt zeigt immer sechs Wochen, die Tagesliste danach noch zwei.</summary>
    public const int MonthDays = 6 * 7 + 14;

    /// <summary>So weit lässt sich vor- und zurückblättern.</summary>
    public const int MaxYears = 10;

    private const string MonthFormat = "yyyy-MM";

    private readonly CalendarSourceKind _source;
    private readonly ICalendarSnapshot? _snapshot;
    private readonly DateTimeOffset _fetchedAt;
    private readonly DateOnly _today;

    public CalendarViews(CalendarSourceKind source, ICalendarSnapshot? snapshot, DateTimeOffset fetchedAt)
    {
        _source = snapshot is null ? CalendarSourceKind.None : source;
        _snapshot = snapshot;
        _fetchedAt = fetchedAt;
        _today = BerlinTime.DayOf(fetchedAt);
        Tile = BuildTile();
        CurrentMonth = BuildMonth(FirstOfMonth(_today));
    }

    public CalendarTileData Tile { get; }

    public CalendarMonthData CurrentMonth { get; }

    /// <summary><c>null</c>, wenn <paramref name="key"/> kein Monat ist oder zu weit weg liegt.</summary>
    public CalendarMonthData? Month(string key)
    {
        if (!DateOnly.TryParseExact(key, MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var month))
        {
            return null;
        }
        var current = FirstOfMonth(_today);
        return month >= current.AddYears(-MaxYears) && month <= current.AddYears(MaxYears) ? BuildMonth(month) : null;
    }

    /// <summary>Nach erstem Tag, darin ganztägige zuerst, dann nach Beginn, Ende und Titel.</summary>
    public static IEnumerable<CalendarEvent> InDisplayOrder(IEnumerable<CalendarEvent> events) => events
        .OrderBy(e => e.FirstDay)
        .ThenBy(e => !e.AllDay)
        .ThenBy(e => e.Start)
        .ThenBy(e => e.End)
        .ThenBy(e => e.Title, StringComparer.Ordinal);

    private CalendarTileData BuildTile()
    {
        var events = Events(_today, _today.AddDays(TileDaysAhead));
        var today = events.TakeWhile(e => e.FirstDay <= _today);
        var ahead = events.SkipWhile(e => e.FirstDay <= _today).Take(TileEventsAhead);
        return new(_source, _fetchedAt, Calendars, [.. today, .. ahead]);
    }

    private CalendarMonthData BuildMonth(DateOnly month)
    {
        var from = month.AddDays(-(((int)month.DayOfWeek + 6) % 7));
        var to = from.AddDays(MonthDays - 1);
        return new(_source, _fetchedAt, month.ToString(MonthFormat, CultureInfo.InvariantCulture), from, to, Calendars, Events(from, to));
    }

    private IReadOnlyList<CalendarInfo> Calendars => _snapshot?.Calendars ?? [];

    private List<CalendarEvent> Events(DateOnly from, DateOnly to) =>
        _snapshot is null ? [] : [.. InDisplayOrder(_snapshot.GetEvents(from, to))];

    private static DateOnly FirstOfMonth(DateOnly day) => new(day.Year, day.Month, 1);
}
