namespace Deneb.Plugins.Pv.Fronius;

public enum FroniusMode
{
    /// <summary>HTTP-Abruf im Heimnetz über <see cref="FroniusHttpClient"/>.</summary>
    Live,

    /// <summary>Liest JSON-Dateien aus <see cref="FroniusOptions.FakeDataPath"/> (<see cref="FakeFroniusClient"/>).</summary>
    Fake,
}

/// <summary>
/// Konfigurationsabschnitt <c>Fronius</c>: die Datamanager im Heimnetz (lokale Fronius Solar API v1, ohne Anmeldung).
/// </summary>
public sealed class FroniusOptions
{
    public const string SectionName = "Fronius";

    public FroniusMode Mode { get; set; } = FroniusMode.Live;

    /// <summary>
    /// Ordner mit Beispielantworten für <see cref="FroniusMode.Fake"/>, relativ zum Content-Root des Hosts.
    /// Darin je Anlage ein Unterordner mit ihrer <see cref="FroniusSystemOptions.Id"/>.
    /// </summary>
    public string? FakeDataPath { get; set; }

    /// <summary>Wartezeit je Anfrage. Datamanager im WLAN antworten manchmal erst nach mehreren Sekunden.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Wartezeit für einen Tag aus dem Archiv. Großzügig: Der Hybrid braucht 10–15 s, und nach einer abgebrochenen
    /// Anfrage antwortet sein Archiv eine Weile gar nicht mehr.
    /// </summary>
    public TimeSpan ArchiveTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Alle Anlagen hinter demselben Netzanschluss. Höchstens eine davon sollte einen Zähler am Netzanschluss haben;
    /// ein Wechselrichter darf nur einmal vorkommen (nicht zusätzlich über einen anderen Datamanager).
    /// </summary>
    public List<FroniusSystemOptions> Systems { get; set; } = [];
}

/// <summary>Ein Datamanager (Fronius-Anlage) mit seinen Wechselrichtern.</summary>
public sealed class FroniusSystemOptions
{
    /// <summary>Kennung, z. B. "hybrid"; Kleinbuchstaben, Ziffern und '-'. Im Fake-Modus auch der Name des Unterordners.</summary>
    public string Id { get; set; } = "";

    /// <summary>Anzeigename, z. B. "Hybrid"; ohne Angabe die <see cref="Id"/>.</summary>
    public string? Name { get; set; }

    /// <summary>Adresse des Datamanagers, z. B. <c>http://192.168.2.181</c>. Nur für <see cref="FroniusMode.Live"/> nötig.</summary>
    public Uri? BaseUrl { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Id : Name;
}
