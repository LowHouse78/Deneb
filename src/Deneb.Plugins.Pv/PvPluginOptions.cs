namespace Deneb.Plugins.Pv;

/// <summary>Konfigurationsabschnitt <c>Pv</c>. Die Anlagen selbst stehen im Abschnitt <c>Fronius</c>.</summary>
public sealed class PvPluginOptions
{
    public const string SectionName = "Pv";

    /// <summary>Abstand der Abrufe des Leistungsflusses. Die Datamanager sind lokal; 10–30 s sind unkritisch.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>Abstand der Abrufe von Wechselrichter-Status und Speicherdaten (ändern sich selten).</summary>
    public TimeSpan DeviceInfoInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// So lange gelten Momentanwerte einer Anlage nach ihrem letzten erfolgreichen Abruf noch (überbrückt kurze
    /// WLAN-Aussetzer). Danach zählt sie als nicht erreichbar und trägt nichts zu den Summen bei.
    /// </summary>
    public TimeSpan StaleAfter { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>SQLite-Datei für den Tagesverlauf; relativ zum Content-Root des Hosts. Ordner wird angelegt.</summary>
    public string DatabasePath { get; set; } = Path.Combine("data", "pv.db");
}
