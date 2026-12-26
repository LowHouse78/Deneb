using Deneb.Plugins.Calendar.Mapping;

namespace Deneb.Plugins.Calendar.Model;

public enum CalendarSourceKind
{
    /// <summary>Keine Datenquelle eingerichtet.</summary>
    None,

    /// <summary>Erfundene Termine.</summary>
    Demo,

    /// <summary>iCal-Adressen aus den Einstellungen.</summary>
    ICal,
}

/// <param name="Id">Eindeutig innerhalb der Quelle.</param>
/// <param name="Name">Anzeigename, z. B. „Familie“.</param>
/// <param name="Error">
/// Warum der letzte Abruf dieses Kalenders scheiterte, sonst <c>null</c>. Seine Termine sind dann die des letzten
/// erfolgreichen Abrufs (oder keine).
/// </param>
public sealed record CalendarInfo(string Id, string Name, string? Error = null);

/// <summary>Ein Termin; Serientermine erscheinen je Vorkommen einmal.</summary>
/// <param name="Id">Eindeutig je Vorkommen.</param>
/// <param name="CalendarId"><see cref="CalendarInfo.Id"/></param>
/// <param name="Start">Beginn (UTC); <c>null</c> bei ganztägigen Terminen.</param>
/// <param name="End">Ende (UTC); <c>null</c> bei ganztägigen Terminen.</param>
/// <param name="FirstDay">Erster Kalendertag in Europe/Berlin.</param>
/// <param name="LastDay">Letzter Kalendertag, einschließlich. Endet ein Termin um Mitternacht, zählt der neue Tag nicht dazu.</param>
public sealed record CalendarEvent(
    string Id,
    string CalendarId,
    string Title,
    string? Location,
    bool AllDay,
    DateTimeOffset? Start,
    DateTimeOffset? End,
    DateOnly FirstDay,
    DateOnly LastDay)
{
    public static CalendarEvent Timed(
        string id, string calendarId, string title, string? location, DateTimeOffset start, DateTimeOffset end)
    {
        var first = BerlinTime.DayOf(start);
        var last = end > start ? BerlinTime.DayOf(end.AddTicks(-1)) : first;
        return new(id, calendarId, title, location, false, start.ToUniversalTime(), end.ToUniversalTime(), first, last);
    }

    public static CalendarEvent WholeDays(
        string id, string calendarId, string title, string? location, DateOnly firstDay, DateOnly lastDay) =>
        new(id, calendarId, title, location, true, null, null, firstDay, lastDay);
}

/// <summary>
/// Kachel: Termine von heute und den nächsten Tagen, auch schon beendete von heute. Welcher der nächste ist, entscheidet
/// die Oberfläche zur aktuellen Uhrzeit.
/// </summary>
/// <param name="Calendars">Leer, wenn keine Quelle eingerichtet ist.</param>
/// <param name="Events">Je Tag erst ganztägige, dann nach Beginn (<see cref="CalendarViews.InDisplayOrder"/>).</param>
public sealed record CalendarTileData(
    CalendarSourceKind Source,
    DateTimeOffset FetchedAt,
    IReadOnlyList<CalendarInfo> Calendars,
    IReadOnlyList<CalendarEvent> Events);

/// <summary>Detailansicht: ein Monat samt Rand des Kalenderblatts und der Tage danach (für die Tagesliste).</summary>
/// <param name="Month">Monat, z. B. <c>2026-12</c>; zugleich Schlüssel für <c>detail/{key}</c>.</param>
/// <param name="From">Erster Tag, für den <paramref name="Events"/> vollständig ist: Montag der ersten Woche.</param>
/// <param name="To">Letzter Tag, für den <paramref name="Events"/> vollständig ist.</param>
public sealed record CalendarMonthData(
    CalendarSourceKind Source,
    DateTimeOffset FetchedAt,
    string Month,
    DateOnly From,
    DateOnly To,
    IReadOnlyList<CalendarInfo> Calendars,
    IReadOnlyList<CalendarEvent> Events);
