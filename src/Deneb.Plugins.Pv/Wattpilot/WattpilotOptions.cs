namespace Deneb.Plugins.Pv.Wattpilot;

public enum WattpilotMode
{
    /// <summary>WebSocket zum Wattpilot im Heimnetz (<see cref="WattpilotConnection"/>), sobald Adresse und Passwort gesetzt sind.</summary>
    Live,

    /// <summary>Liest Nachrichten aus <see cref="WattpilotOptions.FakeDataPath"/> (<see cref="FakeWattpilotSource"/>).</summary>
    Fake,
}

/// <summary>
/// Konfigurationsabschnitt <c>Wattpilot</c>: die Fronius-Wallbox im Heimnetz. Ohne Adresse und Passwort gibt es keine
/// Wallbox – die PV-Anzeige bleibt dann wie ohne. Adresse und Passwort werden in den Einstellungen erfasst
/// (verschlüsselt gespeichert), nie in appsettings.json.
/// </summary>
public sealed class WattpilotOptions
{
    public const string SectionName = "Wattpilot";

    public WattpilotMode Mode { get; set; } = WattpilotMode.Live;

    /// <summary>Adresse des Wattpilot, z. B. <c>http://192.168.178.30</c>; die Verbindung geht an <c>ws://…/ws</c>.</summary>
    public Uri? Address { get; set; }

    /// <summary>Passwort der Wallbox (Wattpilot-App: Einstellungen → WLAN → Passwort anzeigen, oder Aufkleber).</summary>
    public string? Password { get; set; }

    /// <summary>Anzeigename.</summary>
    public string Name { get; set; } = "Wallbox";

    /// <summary>Ordner für <see cref="WattpilotMode.Fake"/>, relativ zum Content-Root (darin <c>hello.json</c>, <c>fullStatus.json</c>).</summary>
    public string? FakeDataPath { get; set; }

    /// <summary>Wartezeit für den Verbindungsaufbau samt Anmeldung.</summary>
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Kommt so lange keine Nachricht, wird die Verbindung neu aufgebaut. Der Wattpilot meldet nur Änderungen (die
    /// Spannungen schwanken aber, daher kommt im Betrieb etwa sekündlich etwas).
    /// </summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Pause vor dem nächsten Versuch nach Verbindungsabbruch oder Netzwerkfehler.</summary>
    public TimeSpan ReconnectDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Pause nach abgelehnter Anmeldung (falsches Passwort), damit die Wallbox nicht dauernd Versuche sieht.</summary>
    public TimeSpan AuthRetryDelay { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Adresse und Passwort sind gesetzt.</summary>
    public bool IsConfigured => Address is not null && !string.IsNullOrEmpty(Password);

    /// <summary>WebSocket-Adresse: gleicher Host und Port, Schema ws (bzw. wss bei https), Pfad <c>/ws</c>.</summary>
    public static Uri WebSocketUri(Uri address) =>
        new UriBuilder(address)
        {
            Scheme = address.Scheme == Uri.UriSchemeHttps ? "wss" : "ws",
            Port = address.IsDefaultPort ? -1 : address.Port,
            Path = "/ws",
            Query = "",
            Fragment = "",
        }.Uri;
}
