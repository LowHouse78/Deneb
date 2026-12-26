using Deneb.Plugins.Calendar.Mapping;
using Deneb.Plugins.Calendar.Model;
using Deneb.Plugins.Calendar.Source;

namespace Deneb.Plugins.Calendar.Demo;

/// <summary>
/// Erfundene Termine (<c>Calendar:Mode = Demo</c>): Serien nach Wochentag, feste Feiertage und einige Termine rund um den
/// heutigen Tag, damit die Kachel immer etwas zu zeigen hat. In jedem Monat sind Termine, auch beim Blättern.
/// </summary>
public sealed class DemoCalendarSource(TimeProvider time) : ICalendarSource
{
    public CalendarSourceKind Kind => CalendarSourceKind.Demo;

    public Task<ICalendarSnapshot?> LoadAsync(CancellationToken ct) =>
        Task.FromResult<ICalendarSnapshot?>(new Snapshot(BerlinTime.DayOf(time.GetUtcNow())));

    private sealed class Snapshot(DateOnly today) : ICalendarSnapshot
    {
        private const string Private = "privat";
        private const string Family = "familie";
        private const string Work = "arbeit";
        private const string Waste = "abfuhr";
        private const string Holidays = "feiertage";

        /// <summary>Längster Demo-Termin: So weit vor dem Zeitraum kann einer begonnen haben.</summary>
        private const int LongestDays = 5;

        public IReadOnlyList<CalendarInfo> Calendars { get; } =
        [
            new(Private, "Privat"),
            new(Family, "Familie"),
            new(Work, "Arbeit"),
            new(Waste, "Müllabfuhr"),
            new(Holidays, "Feiertage"),
        ];

        public IEnumerable<CalendarEvent> GetEvents(DateOnly from, DateOnly to)
        {
            for (var day = from.AddDays(-LongestDays); day <= to; day = day.AddDays(1))
            {
                foreach (var e in StartingOn(day).Where(e => e.LastDay >= from))
                {
                    yield return e;
                }
            }
        }

        private IEnumerable<CalendarEvent> StartingOn(DateOnly day) =>
            HolidaysOn(day).Concat(WeeklyOn(day)).Concat(AroundToday(day));

        private static IEnumerable<CalendarEvent> HolidaysOn(DateOnly day)
        {
            var name = (day.Month, day.Day) switch
            {
                (1, 1) => "Neujahr",
                (5, 1) => "Tag der Arbeit",
                (10, 3) => "Tag der Deutschen Einheit",
                (12, 25) => "1. Weihnachtstag",
                (12, 26) => "2. Weihnachtstag",
                _ => null,
            };
            if (name is not null)
            {
                yield return WholeDays(Holidays, name, day);
            }
        }

        private static IEnumerable<CalendarEvent> WeeklyOn(DateOnly day)
        {
            var week = day.DayNumber / 7;
            switch (day.DayOfWeek)
            {
                case DayOfWeek.Monday:
                    yield return Timed(Work, "Wochenplanung", "Raum 2", day, (9, 0), 60);
                    break;
                case DayOfWeek.Tuesday:
                    yield return Timed(Private, "Training", "Sporthalle", day, (19, 0), 90);
                    break;
                case DayOfWeek.Wednesday when week % 2 == 0:
                    yield return WholeDays(Waste, "Papiertonne", day);
                    break;
                case DayOfWeek.Wednesday:
                    yield return WholeDays(Waste, "Restmüll", day);
                    yield return Timed(Work, "Projektrunde", null, day, (11, 0), 45);
                    break;
                case DayOfWeek.Thursday when week % 2 == 0:
                    yield return Timed(Family, "Elternabend", "Schule", day, (19, 30), 90);
                    break;
                case DayOfWeek.Saturday when week % 4 == 0:
                    // Über Mitternacht: gehört zu beiden Tagen
                    yield return Timed(Private, "Sternwarte: Beobachtungsabend", "Vereinsheim", day, (21, 0), 270);
                    break;
                case DayOfWeek.Sunday when week % 3 == 0:
                    yield return Timed(Family, "Kaffee bei den Großeltern", null, day, (15, 0), 120);
                    break;
            }
        }

        private IEnumerable<CalendarEvent> AroundToday(DateOnly day)
        {
            switch (day.DayNumber - today.DayNumber)
            {
                case 0:
                    yield return Timed(Work, "Teambesprechung", "Videokonferenz", day, (14, 0), 60);
                    yield return Timed(Private, "Zahnarzt", "Praxis am Markt", day, (16, 30), 45);
                    yield return Timed(Family, "Abendessen mit Freunden", null, day, (19, 0), 150);
                    break;
                case 1:
                    yield return Timed(Private, "Auto in die Werkstatt bringen", null, day, (9, 0), 30);
                    break;
                case 4:
                    yield return WholeDays(Family, "Kurzurlaub an der Nordsee", day, LongestDays);
                    break;
                case 12:
                    yield return WholeDays(Family, "Geburtstag Oma", day);
                    break;
            }
        }

        private static CalendarEvent WholeDays(string calendar, string title, DateOnly day, int days = 1) =>
            CalendarEvent.WholeDays($"{calendar}-{day:yyyyMMdd}", calendar, title, null, day, day.AddDays(days - 1));

        private static CalendarEvent Timed(
            string calendar, string title, string? location, DateOnly day, (int Hour, int Minute) start, int minutes)
        {
            var from = BerlinTime.At(day, new TimeOnly(start.Hour, start.Minute));
            return CalendarEvent.Timed(
                $"{calendar}-{day:yyyyMMdd}-{start.Hour:00}{start.Minute:00}", calendar, title, location, from, from.AddMinutes(minutes));
        }
    }
}
