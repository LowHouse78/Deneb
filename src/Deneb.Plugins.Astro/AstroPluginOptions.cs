namespace Deneb.Plugins.Astro;

/// <summary>Konfigurationsabschnitt <c>Astro</c>.</summary>
public sealed class AstroPluginOptions
{
    public const string SectionName = "Astro";

    /// <summary>Datenquelle; Standard <see cref="AstroMode.Live"/>.</summary>
    public AstroMode Mode { get; set; } = AstroMode.Live;

    /// <summary>
    /// Schlüssel, mit dem sich StarMessenger beim Senden ausweist. Entsteht in den Einstellungen und liegt dort
    /// verschlüsselt, nie in appsettings. Leer = Empfang nicht eingerichtet (503).
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>SQLite-Datei mit allen empfangenen Bildern und StarMessages, relativ zum Content-Root.</summary>
    public string DatabasePath { get; set; } = "data/astro.db";

    /// <summary>
    /// Abstand der Aktualisierungen. Neue Bilder erscheinen sofort nach dem Empfang; das Intervall sorgt nur dafür,
    /// dass aus „Läuft“ ohne weitere Bilder „Beendet“ wird.
    /// </summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMinutes(1);
}

public enum AstroMode
{
    /// <summary>Bilder und StarMessages, die StarMessenger an <c>/api/starmessenger/v1</c> sendet.</summary>
    Live,

    /// <summary>Keine Datenquelle: Kachel und Detail zeigen „Keine Datenquelle eingerichtet“.</summary>
    Off,

    /// <summary>
    /// Beispielnacht (M 33, L R G B Hα) wie in StarBoard: Beim Start sind 100 Bilder fertig, die übrigen folgen in
    /// Echtzeit; Windböe, Wolke, StarMessages und frühere Sessions zum Blättern inklusive. Für Entwicklung und Tests.
    /// </summary>
    Demo,
}
