namespace Deneb.Plugins.Auto;

/// <summary>Konfigurationsabschnitt <c>Auto</c>.</summary>
public sealed class AutoPluginOptions
{
    public const string SectionName = "Auto";

    /// <summary>Abstand der Abrufe. Das Fahrzeug meldet nur, wenn es aktiv ist; 10–15 min reichen.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>SQLite-Datei für den Verlauf; relativ zum Content-Root des Hosts. Ordner wird angelegt.</summary>
    public string DatabasePath { get; set; } = Path.Combine("data", "auto.db");
}
