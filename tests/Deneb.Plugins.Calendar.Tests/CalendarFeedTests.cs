using Deneb.Plugins.Calendar.Feeds;
using Deneb.Plugins.Calendar.Model;

namespace Deneb.Plugins.Calendar.Tests;

/// <summary>Lesen von iCal-Kalendern (alle Inhalte erfunden).</summary>
public class CalendarFeedTests
{
    private static readonly DateOnly From = new(2026, 11, 30);
    private static readonly DateOnly To = new(2027, 1, 24);

    private static CalendarFeed Parse(string events) => CalendarFeed.Parse("1", Ics.Calendar(events));

    private static List<CalendarEvent> Read(string events, DateOnly? from = null, DateOnly? to = null) =>
        [.. Parse(events).GetEvents(from ?? From, to ?? To).OrderBy(e => e.FirstDay)];

    private static DateTimeOffset Utc(int month, int day, int hour, int minute = 0) => new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void Reads_times_in_any_zone_and_whole_days_with_exclusive_end()
    {
        var events = Read(
            Ics.Event("a", "DTSTART:20261201T080000Z\nDTEND:20261201T090000Z\nSUMMARY:UTC\nLOCATION:Praxis\\, Hauptstraße 1\\nHinterhof")
            + Ics.Event("b", "DTSTART;TZID=Europe/Berlin:20261202T090000\nDURATION:PT30M\nSUMMARY:Berlin")
            + Ics.Event("c", "DTSTART;TZID=America/New_York:20261203T200000\nDTEND;TZID=America/New_York:20261203T210000\nSUMMARY:New York")
            + Ics.Event("d", "DTSTART;TZID=W. Europe Standard Time:20261205T090000\nDTEND;TZID=W. Europe Standard Time:20261205T100000\nSUMMARY:Outlook")
            + Ics.Event("e", "DTSTART:20261206T090000\nSUMMARY:Ohne Zone")
            + Ics.Event("f", "DTSTART;VALUE=DATE:20261207\nDTEND;VALUE=DATE:20261210\nSUMMARY:Drei Tage")
            + Ics.Event("g", "DTSTART;VALUE=DATE:20261211"));

        Assert.Equal(["UTC", "Berlin", "New York", "Outlook", "Ohne Zone", "Drei Tage", "(Ohne Titel)"], events.Select(e => e.Title));
        Assert.Equal("Praxis, Hauptstraße 1, Hinterhof", events[0].Location);
        Assert.Equal((Utc(12, 2, 8), Utc(12, 2, 8, 30)), (events[1].Start, events[1].End));
        Assert.Equal((Utc(12, 4, 1), new DateOnly(2026, 12, 4)), (events[2].Start, events[2].FirstDay));
        Assert.Equal(Utc(12, 5, 8), events[3].Start);
        Assert.Equal((Utc(12, 6, 8), Utc(12, 6, 8)), (events[4].Start, events[4].End));
        Assert.Equal((true, null, new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 9)), (events[5].AllDay, events[5].Start, events[5].FirstDay, events[5].LastDay));
        Assert.Equal(events[6].FirstDay, events[6].LastDay);
        Assert.Equal(events.Count, events.Select(e => e.Id).Distinct().Count());
    }

    [Fact]
    public void Series_keep_their_local_time_when_the_clocks_change()
    {
        var events = Read(
            Ics.Event("a", "DTSTART;TZID=Europe/Berlin:20260907T090000\nDTEND;TZID=Europe/Berlin:20260907T100000\nRRULE:FREQ=WEEKLY;BYDAY=MO\nSUMMARY:Planung"),
            new(2026, 10, 19), new(2026, 11, 1));

        Assert.Equal([Utc(10, 19, 7), Utc(10, 26, 8)], events.Select(e => e.Start!.Value));
        Assert.Equal([Utc(10, 19, 8), Utc(10, 26, 9)], events.Select(e => e.End!.Value));
    }

    [Fact]
    public void Series_end_leave_out_exceptions_and_add_extra_dates()
    {
        var events = Read(
            Ics.Event("a", "DTSTART;TZID=Europe/Berlin:20261201T190000\nDTEND;TZID=Europe/Berlin:20261201T200000\nRRULE:FREQ=DAILY;UNTIL=20261204T180000Z\nEXDATE;TZID=Europe/Berlin:20261202T190000\nSUMMARY:Kurs")
            + Ics.Event("b", "DTSTART;VALUE=DATE:20261210\nDTEND;VALUE=DATE:20261211\nRRULE:FREQ=WEEKLY;COUNT=3\nEXDATE;VALUE=DATE:20261217\nSUMMARY:Tonne")
            + Ics.Event("c", "DTSTART;TZID=Europe/Berlin:20261212T100000\nDURATION:PT1H\nRDATE;TZID=Europe/Berlin:20261220T110000\nSUMMARY:Extra"));

        Assert.Equal([1, 3, 4], events.Where(e => e.Title == "Kurs").Select(e => e.FirstDay.Day));
        Assert.Equal([10, 24], events.Where(e => e.Title == "Tonne").Select(e => e.FirstDay.Day));
        Assert.Equal([12, 20], events.Where(e => e.Title == "Extra").Select(e => e.FirstDay.Day));
    }

    [Fact]
    public void Changed_and_cancelled_occurrences_replace_the_original_even_in_another_month()
    {
        const string Series = "DTSTART;TZID=Europe/Berlin:20261007T190000\nDTEND;TZID=Europe/Berlin:20261007T200000\nRRULE:FREQ=WEEKLY\nSUMMARY:Probe";
        var feed = Parse(
            // Die Änderung darf vor der Serie stehen und den Zeitpunkt in einer anderen Zeitzone nennen.
            Ics.Event("a", "RECURRENCE-ID:20261209T180000Z\nDTSTART;TZID=Europe/Berlin:20270210T200000\nDTEND;TZID=Europe/Berlin:20270210T210000\nSUMMARY:Probe (verlegt)")
            + Ics.Event("a", Series)
            + Ics.Event("a", "RECURRENCE-ID;TZID=Europe/Berlin:20261216T190000\nDTSTART;TZID=Europe/Berlin:20261216T190000\nSTATUS:CANCELLED\nSUMMARY:Probe")
            + Ics.Event("x", "DTSTART;VALUE=DATE:20261212\nSTATUS:CANCELLED\nSUMMARY:Abgesagt")
            // Einladung nur zu einem Termin einer fremden Serie: Die Serie selbst fehlt.
            + Ics.Event("y", "RECURRENCE-ID;TZID=Europe/Berlin:20261214T100000\nDTSTART;TZID=Europe/Berlin:20261214T100000\nDURATION:PT1H\nSUMMARY:Einladung"));

        var december = feed.GetEvents(new(2026, 12, 1), new(2026, 12, 31)).OrderBy(e => e.FirstDay);
        Assert.Equal([(2, "Probe"), (14, "Einladung"), (23, "Probe"), (30, "Probe")], december.Select(e => (e.FirstDay.Day, e.Title)));

        var february = feed.GetEvents(new(2027, 2, 8), new(2027, 2, 14)).OrderBy(e => e.Start);
        Assert.Equal(["Probe", "Probe (verlegt)"], february.Select(e => e.Title));
    }

    [Fact]
    public void Occurrences_that_started_before_the_range_still_count()
    {
        var events = Read(
            Ics.Event("a", "DTSTART;VALUE=DATE:20251127\nDTEND;VALUE=DATE:20251205\nRRULE:FREQ=YEARLY\nSUMMARY:Urlaub")
            + Ics.Event("b", "DTSTART;TZID=Europe/Berlin:20261130T220000\nDTEND;TZID=Europe/Berlin:20261201T020000\nRRULE:FREQ=WEEKLY\nSUMMARY:Nacht")
            + Ics.Event("c", "DTSTART;VALUE=DATE:20261120\nDTEND;VALUE=DATE:20261202\nSUMMARY:Messe"),
            new(2026, 12, 1), new(2026, 12, 2));

        Assert.Equal(["Messe", "Nacht", "Urlaub"], events.Select(e => e.Title).Order(StringComparer.Ordinal));
        Assert.Equal(new DateOnly(2026, 12, 4), events.Single(e => e.Title == "Urlaub").LastDay);
    }

    [Fact]
    public void Unreadable_events_are_skipped_and_counted_the_others_stay()
    {
        var feed = Parse(
            Ics.Event("a", "DTSTART;TZID=Gibt/Es-Nicht:20261201T090000\nSUMMARY:Zone")
            + Ics.Event("b", "DTSTART;TZID=Gibt/Es-Nicht:20261201T090000\nRRULE:FREQ=DAILY\nSUMMARY:Serie")
            + Ics.Event("c", "DTSTART;VALUE=DATE:20260201\nRRULE:FREQ=MONTHLY;BYMONTH=2;BYMONTHDAY=30\nSUMMARY:Nie")
            + Ics.Event("d", "DTSTART;VALUE=DATE:20261202\nSUMMARY:Gut"));

        Assert.Equal("Gut", Assert.Single(feed.GetEvents(From, To)).Title);
        Assert.Equal(3, feed.Skipped);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<!doctype html><title>Anmelden</title>")]
    [InlineData("BEGIN:VCALENDAR\r\nGeheimer Inhalt\r\nEND:VCALENDAR")]
    public void Other_content_is_an_error_that_does_not_quote_it(string content)
    {
        var error = Assert.Throws<CalendarFeedException>(() => CalendarFeed.Parse("1", content));

        Assert.DoesNotContain("Geheim", error.ToString());
    }

    [Fact]
    public void An_empty_calendar_is_fine()
    {
        var feed = CalendarFeed.Parse("1", "\uFEFF" + Ics.Calendar("", name: "Leer"));

        Assert.Equal("Leer", feed.Name);
        Assert.Empty(feed.GetEvents(From, To));
    }
}
