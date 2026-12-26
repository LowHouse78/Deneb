namespace Deneb.Plugins.Auto;

/// <summary>Konfigurationsabschnitt <c>Auto</c>.</summary>
public sealed class AutoPluginOptions
{
    public const string SectionName = "Auto";

    /// <summary>Abstand der Abrufe. Das Fahrzeug meldet nur, wenn es aktiv ist; 10–15 min reichen.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>SQLite-Datei für den Verlauf; relativ zum Content-Root des Hosts. Ordner wird angelegt.</summary>
    public string DatabasePath { get; set; } = Path.Combine("data", "auto.db");

    /// <summary>Erlaubte Laufleistung (Abschnitt <c>Auto:Mileage</c>).</summary>
    public MileageOptions Mileage { get; set; } = new();

    /// <summary>Abfrage beim Fahrzeug selbst (Abschnitt <c>Auto:VehicleRequest</c>).</summary>
    public VehicleRequestOptions VehicleRequest { get; set; } = new();
}

/// <summary>
/// Konfigurationsabschnitt <c>Auto:VehicleRequest</c>: Das Fahrzeug nach seinem Ladestand fragen, wenn der Nutzer aktualisiert
/// oder wenn es lädt, ohne sich gemeldet zu haben. Belastet die 12-V-Batterie des Fahrzeugs.
/// </summary>
public sealed class VehicleRequestOptions
{
    /// <summary><c>false</c> = nur den Stand der Toyota-Cloud lesen.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Mindestabstand zweier Abfragen; dazwischen liefert ein Refresh nur den Stand der Cloud.</summary>
    public TimeSpan MinInterval { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// So lange auf die Antwort warten (gemessen am 26.12.2026 beim Laden: rund 20 s). Muss mit den Abrufen davor und danach
    /// in die 2 min passen, die der Host einem Refresh gibt.
    /// </summary>
    public TimeSpan AnswerTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>In diesem Abstand nachsehen, ob die Antwort da ist.</summary>
    public TimeSpan AnswerCheckInterval { get; set; } = TimeSpan.FromSeconds(5);
}

/// <summary>
/// Konfigurationsabschnitt <c>Auto:Mileage</c>: erlaubte Laufleistung, z. B. aus einem Leasingvertrag.
/// Gezählt wird je Vertragsjahr ab <see cref="StartDate"/> und je Vertragsmonat (ein Zwölftel des Jahreskontingents).
/// </summary>
public sealed class MileageOptions
{
    /// <summary>Erster Tag des ersten Vertragsjahres (Europe/Berlin). Leer = keine Laufleistungs-Anzeige.</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>Erlaubte Kilometer je Vertragsjahr; je Vertragsmonat gilt ein Zwölftel davon.</summary>
    public int AnnualLimitKm { get; set; } = 15_000;

    /// <summary>Ab diesem Anteil des Kontingents (in %) gilt ein Zeitraum als knapp – der Balken wird rot.</summary>
    public int WarnAtPercent { get; set; } = 80;

    /// <summary>
    /// Kilometerstand am <see cref="StartDate"/>. Leer = aus dem eigenen Verlauf (erste Fahrzeugmeldung ab dem Starttag).
    /// Für spätere Jahre und Monate kommt der Stand immer aus dem Verlauf (letzte Meldung vor Mitternacht).
    /// </summary>
    public int? StartOdometerKm { get; set; }
}
