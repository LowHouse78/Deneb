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
