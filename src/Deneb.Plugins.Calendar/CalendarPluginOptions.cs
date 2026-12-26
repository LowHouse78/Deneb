namespace Deneb.Plugins.Calendar;

/// <summary>Konfigurationsabschnitt <c>Calendar</c>.</summary>
public sealed class CalendarPluginOptions
{
    public const string SectionName = "Calendar";

    /// <summary>So viele Kalender lassen sich einrichten.</summary>
    public const int MaxCalendars = 8;

    public CalendarMode Mode { get; set; } = CalendarMode.Live;

    /// <summary>Abstand der Abrufe. „in 45 min“ und beendete Termine rechnet die Oberfläche minütlich selbst.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Wartezeit je Kalender.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Kalender nach Platz (<c>"1"</c> bis <see cref="MaxCalendars"/>), erfasst in den Einstellungen. Bewusst keine Liste:
    /// Wird ein Kalender entfernt, rückt sonst beim Binden der nächste auf dessen Platz.
    /// </summary>
    public Dictionary<string, CalendarFeedOptions> Calendars { get; set; } = [];
}

/// <summary>Ein Kalender, z. B. <c>Calendar:Calendars:1:Address</c>.</summary>
public sealed class CalendarFeedOptions
{
    /// <summary>
    /// Geheime iCal-Adresse. Wer sie kennt, kann den Kalender lesen: nie protokollieren, ausliefern oder in appsettings ablegen.
    /// </summary>
    public string? Address { get; set; }

    /// <summary>Anzeigename; leer = Name aus dem Kalender.</summary>
    public string? Name { get; set; }
}

public enum CalendarMode
{
    /// <summary>Ruft die eingerichteten iCal-Adressen ab. Ohne Adresse: „Noch kein Kalender eingerichtet“.</summary>
    Live,

    /// <summary>Ruft nichts ab, auch wenn Adressen gespeichert sind.</summary>
    Off,

    /// <summary>Erfundene Termine rund um den heutigen Tag, für Entwicklung und Tests.</summary>
    Demo,
}
