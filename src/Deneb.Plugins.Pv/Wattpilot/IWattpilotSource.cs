using Microsoft.Extensions.Hosting;

namespace Deneb.Plugins.Pv.Wattpilot;

public enum WattpilotLink
{
    /// <summary>Keine Wallbox eingerichtet (Adresse oder Passwort fehlt).</summary>
    NotConfigured,

    /// <summary>Verbindungsaufbau oder Anmeldung läuft.</summary>
    Connecting,

    /// <summary>Angemeldet, Status ist aktuell.</summary>
    Connected,

    /// <summary>Getrennt; nächster Versuch läuft bald (Grund in <see cref="WattpilotState.LastError"/>).</summary>
    Disconnected,
}

/// <summary>Stand der Wallbox. <see cref="Status"/> bleibt nach einer Trennung als letzter bekannter Wert erhalten.</summary>
/// <param name="UpdatedAt">Letzte Nachricht mit Status.</param>
/// <param name="DeviceType">Aus der Begrüßung, z. B. "wattpilot_flex".</param>
public sealed record WattpilotState(
    WattpilotLink Link,
    DateTimeOffset? UpdatedAt,
    WattpilotStatus? Status,
    string? DeviceType,
    string? Firmware,
    string? LastError)
{
    public static readonly WattpilotState NotConfigured = new(WattpilotLink.NotConfigured, null, null, null, null, null);

    /// <summary>
    /// Werte sind aktuell: Der Wattpilot meldet nur Änderungen, solange die Verbindung steht, gilt der Status also.
    /// </summary>
    public bool IsCurrent => Link == WattpilotLink.Connected && Status is not null;
}

/// <summary>
/// Liefert den aktuellen Stand der Wallbox, ohne zu warten (die Verbindung läuft im Hintergrund).
/// Umsetzungen: <see cref="WattpilotConnection"/> (Live) und <see cref="FakeWattpilotSource"/>, Auswahl über
/// <c>Wattpilot:Mode</c>.
/// </summary>
public interface IWattpilotSource
{
    WattpilotState Current { get; }
}

/// <summary>Startet die Verbindung im Hintergrund, falls die gewählte Quelle eine braucht.</summary>
internal sealed class WattpilotRunner(IWattpilotSource source) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) =>
        source is IHostedService service ? service.StartAsync(cancellationToken) : Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) =>
        source is IHostedService service ? service.StopAsync(cancellationToken) : Task.CompletedTask;
}
