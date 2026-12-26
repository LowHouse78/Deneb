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

    /// <summary>
    /// Lücken im heutigen Tagesverlauf (Dienst lief nicht) nach dem Start einmal aus dem Archiv der Datamanager
    /// nachfüllen. Vergangene Tage kommen unabhängig davon beim Blättern aus dem Archiv.
    /// </summary>
    public bool FillTodayFromArchive { get; set; } = true;

    /// <summary>SQLite-Datei für den Tagesverlauf; relativ zum Content-Root des Hosts. Ordner wird angelegt.</summary>
    /// <remarks>Mit Testdaten (Modus <c>Fake</c>) gilt <see cref="FakeDatabasePath"/>, damit sie nie im echten Verlauf landen.</remarks>
    public string DatabasePath { get; set; } = Path.Combine("data", "pv.db");

    /// <summary>Eigene Datei für Testdaten neben der echten: <c>pv.db</c> → <c>pv.fake.db</c>.</summary>
    internal static string FakeDatabasePath(string path) => Path.ChangeExtension(path, ".fake" + Path.GetExtension(path));
}
