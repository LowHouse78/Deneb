using Deneb.Plugins.Calendar.Mapping;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using IcsCalendar = Ical.Net.Calendar;
using IcsEvent = Ical.Net.CalendarComponents.CalendarEvent;
using OurEvent = Deneb.Plugins.Calendar.Model.CalendarEvent;

namespace Deneb.Plugins.Calendar.Feeds;

/// <summary>
/// Ein gelesener iCal-Kalender (RFC 5545). Einzeltermine sind fertig umgerechnet, Serien werden je Anfrage für den
/// gefragten Zeitraum aufgelöst.
/// </summary>
/// <remarks>
/// Geänderte Termine einer Serie stehen im Kalender als eigene Einträge mit <c>RECURRENCE-ID</c>. Sie werden hier wie
/// Einzeltermine behandelt und ihr ursprünglicher Zeitpunkt aus der Serie ausgelassen; so stimmen sie auch, wenn sie in
/// einen anderen Monat verschoben wurden. Zeiten ohne Zeitzone gelten in Europe/Berlin.
/// </remarks>
internal sealed class CalendarFeed
{
    /// <summary>Schutz vor Regeln, die nie zutreffen („30. Februar“): so viele Schritte ohne Treffer sind erlaubt.</summary>
    private static readonly EvaluationOptions Limits = new() { MaxUnmatchedIncrementsLimit = 10_000 };

    /// <summary>Höchstzahl der Termine einer Serie je Anfrage, gegen Regeln im Sekundentakt.</summary>
    private const int MaxOccurrences = 1_000;

    private readonly string _calendarId;
    private readonly List<OurEvent> _single = [];
    private readonly List<Series> _series = [];

    /// <summary>Ical.Net sagt nicht zu, dass parallele Auswertungen derselben Serie sicher sind.</summary>
    private readonly Lock _evaluation = new();

    private CalendarFeed(string calendarId) => _calendarId = calendarId;

    /// <summary>Name aus dem Kalender (<c>X-WR-CALNAME</c>).</summary>
    public string? Name { get; private init; }

    /// <summary>Termine, die sich nicht lesen ließen (z. B. unbekannte Zeitzone) und deshalb fehlen.</summary>
    public int Skipped { get; private set; }

    /// <exception cref="CalendarFeedException">Kein lesbarer iCal-Kalender.</exception>
    public static CalendarFeed Parse(string calendarId, string content)
    {
        content = content.TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        if (!content.StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
        {
            throw new CalendarFeedException("Die Adresse liefert keinen iCal-Kalender.");
        }
        IcsCalendar? calendar;
        try
        {
            calendar = IcsCalendar.Load(content);
        }
        catch (Exception)
        {
            // Meldungen der Bibliothek zitieren Zeilen des Kalenders, daher ohne innere Ausnahme.
            throw new CalendarFeedException("Der Kalender ist nicht lesbar (ungültiges iCal-Format).");
        }
        if (calendar is null)
        {
            throw new CalendarFeedException("Die Adresse liefert keinen iCal-Kalender.");
        }

        var feed = new CalendarFeed(calendarId) { Name = Clean(calendar.Properties["X-WR-CALNAME"]?.Value as string) };
        var number = 0;
        foreach (var sameUid in calendar.Events.GroupBy(e => e.Uid ?? "", StringComparer.Ordinal))
        {
            var changed = new HashSet<string>(StringComparer.Ordinal);
            var series = new List<(IcsEvent Event, int Number)>();
            foreach (var e in sameUid)
            {
                number++;
                try
                {
                    if (e.RecurrenceIdentifier?.StartTime is { } original)
                    {
                        changed.Add(Moment(original));
                    }
                    else if (IsSeries(e))
                    {
                        series.Add((e, number));
                        continue;
                    }
                    if (!IsCancelled(e) && e.Start is { } start)
                    {
                        feed._single.Add(feed.Convert(e, number, start, e.End ?? start.Add(e.EffectiveDuration)));
                    }
                }
                catch (Exception)
                {
                    feed.Skipped++;
                }
            }
            feed._series.AddRange(series.Where(s => !IsCancelled(s.Event)).Select(s => new Series(s.Event, s.Number, changed)));
        }
        feed.DropUnreadableSeries();
        return feed;
    }

    /// <summary>Termine, die mindestens einen der Tage berühren (Europe/Berlin, einschließlich).</summary>
    public IEnumerable<OurEvent> GetEvents(DateOnly from, DateOnly to)
    {
        var events = _single.Where(e => e.FirstDay <= to && e.LastDay >= from).ToList();
        lock (_evaluation)
        {
            foreach (var series in _series)
            {
                try
                {
                    events.AddRange(Occurrences(series, from, to));
                }
                catch (Exception)
                {
                    // Beim Lesen ließ sich die Serie auswerten; ab hier trifft ihre Regel nur nicht mehr zu.
                }
            }
        }
        return events;
    }

    private List<OurEvent> Occurrences(Series series, DateOnly from, DateOnly to)
    {
        // Einen Tag früher beginnen: Der Tag in der Zeitzone des Termins kann ein anderer sein als in Berlin.
        var events = new List<OurEvent>();
        foreach (var occurrence in series.Event.GetOccurrences(new CalDateTime(from.AddDays(-1)), Limits).Take(MaxOccurrences))
        {
            var start = occurrence.Period.StartTime;
            if (start.Date > to.AddDays(1))
            {
                break;
            }
            if (series.Changed.Contains(Moment(start)))
            {
                continue;
            }
            var e = Convert(series.Event, series.Number, start, occurrence.Period.EffectiveEndTime ?? start);
            if (e.FirstDay <= to && e.LastDay >= from)
            {
                events.Add(e);
            }
        }
        return events;
    }

    /// <summary>Serien, die sich gar nicht auswerten lassen, einmal beim Lesen aussortieren und zählen.</summary>
    private void DropUnreadableSeries() => Skipped += _series.RemoveAll(series =>
    {
        try
        {
            if (series.Event.GetOccurrences(null, Limits).FirstOrDefault() is { } first)
            {
                _ = Moment(first.Period.StartTime);
            }
            return false;
        }
        catch (Exception)
        {
            return true;
        }
    });

    private OurEvent Convert(IcsEvent e, int number, CalDateTime start, CalDateTime end)
    {
        var id = $"{_calendarId}-{number}-{Moment(start)}";
        var title = Clean(e.Summary) ?? "(Ohne Titel)";
        var location = Clean(e.Location);
        if (!start.HasTime)
        {
            // Das Ende ist im iCal-Format der Tag danach.
            var last = end.Date > start.Date ? end.Date.AddDays(-1) : start.Date;
            return OurEvent.WholeDays(id, _calendarId, title, location, start.Date, last);
        }
        var from = Instant(start);
        var to = Instant(end);
        return OurEvent.Timed(id, _calendarId, title, location, from, to < from ? from : to);
    }

    private static bool IsSeries(IcsEvent e) => e.RecurrenceRule is not null || e.RecurrenceDates.GetAllDates().Any() || e.RecurrenceDates.GetAllPeriods().Any();

    private static bool IsCancelled(IcsEvent e) => string.Equals(e.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase);

    private static DateTimeOffset Instant(CalDateTime value) => value.IsFloating
        ? BerlinTime.At(value.Date, value.Time ?? TimeOnly.MinValue)
        : new DateTimeOffset(value.AsUtc, TimeSpan.Zero);

    /// <summary>Vergleichbarer Zeitpunkt: Kalendertag oder UTC, egal in welcher Zeitzone er angegeben ist.</summary>
    private static string Moment(CalDateTime value) =>
        value.HasTime ? $"{Instant(value).UtcDateTime:yyyyMMddTHHmmss}" : $"{value.Date:yyyyMMdd}";

    /// <summary>Einzeilig und ohne Rand; <c>null</c>, wenn nichts übrig bleibt.</summary>
    private static string? Clean(string? text)
    {
        var line = string.Join(", ", (text ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return line.Length == 0 ? null : line;
    }

    /// <param name="Changed">Ursprüngliche Zeitpunkte (<see cref="Moment"/>) geänderter oder abgesagter Termine.</param>
    private sealed record Series(IcsEvent Event, int Number, HashSet<string> Changed);
}
