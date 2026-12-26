using Deneb.Plugins.Calendar.Model;

namespace Deneb.Plugins.Calendar.Source;

/// <summary>Datenquelle für Termine, gewählt mit <c>Calendar:Mode</c>.</summary>
/// <remarks>Wird vom Polling des Hosts aufgerufen (eine Schleife je Plugin); muss nicht parallel aufrufbar sein.</remarks>
public interface ICalendarSource
{
    CalendarSourceKind Kind { get; }

    /// <summary>Aktueller Stand; <c>null</c>, wenn keine Quelle eingerichtet ist. Fehler als Ausnahme (→ <c>lastError</c>).</summary>
    Task<ICalendarSnapshot?> LoadAsync(CancellationToken ct);
}

/// <summary>
/// Stand der Quelle bei einem Abruf. Unveränderlich und thread-sicher: Beim Blättern wird er für weitere Zeiträume befragt.
/// </summary>
public interface ICalendarSnapshot
{
    /// <summary>Alle Kalender in Anzeige-Reihenfolge; daraus ergeben sich in der Oberfläche die Farben.</summary>
    IReadOnlyList<CalendarInfo> Calendars { get; }

    /// <summary>
    /// Termine, die mindestens einen der Tage von <paramref name="from"/> bis <paramref name="to"/> (einschließlich,
    /// Europe/Berlin) berühren, Serientermine einzeln aufgelöst. Reihenfolge beliebig.
    /// </summary>
    IEnumerable<CalendarEvent> GetEvents(DateOnly from, DateOnly to);
}

/// <summary>Keine Datenquelle eingerichtet (<c>Calendar:Mode = Off</c>): liefert nie Daten.</summary>
public sealed class NoCalendarSource : ICalendarSource
{
    public CalendarSourceKind Kind => CalendarSourceKind.None;

    public Task<ICalendarSnapshot?> LoadAsync(CancellationToken ct) => Task.FromResult<ICalendarSnapshot?>(null);
}
