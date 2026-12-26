using Deneb.Plugins.Astro.Model;

namespace Deneb.Plugins.Astro.Source;

/// <summary>
/// Datenquelle für Astrosessions: von StarMessenger empfangene Daten
/// (<see cref="StarMessenger.StarMessengerAstroSource"/>), Beispielnächte (<see cref="Demo.DemoAstroSource"/>) oder keine.
/// </summary>
/// <remarks>Wird vom Polling des Hosts aufgerufen (eine Schleife je Plugin); muss nicht parallel aufrufbar sein.</remarks>
public interface IAstroSource
{
    AstroSourceKind Kind { get; }

    /// <summary>Aktueller Stand; <c>null</c>, wenn die Quelle noch nichts liefert. Fehler als Ausnahme (→ <c>lastError</c>).</summary>
    Task<AstroSnapshot?> LoadAsync(CancellationToken ct);
}

/// <summary>
/// Stand der Quelle bei einem Abruf: alle bekannten Aufnahmen, auch früherer Nächte. In Sessions teilt sie das Plugin
/// (<see cref="Mapping.AstroSessionSplitter"/>), die Quelle muss keine Session kennen.
/// </summary>
/// <param name="Messages">StarMessages zu diesen Aufnahmen; <see cref="AstroStarMessage.FrameId"/> verweist auf <see cref="AstroFrame.Id"/>.</param>
/// <param name="IsLive">Es kommen noch Bilder (Sequenz läuft); gilt für die neueste Session.</param>
/// <param name="Previews">Vorschaubilder nach <see cref="AstroFrame.Id"/>; gezeigt wird das des letzten Bildes einer Session.</param>
public sealed record AstroSnapshot(
    IReadOnlyList<AstroCapture> Captures,
    IReadOnlyList<AstroStarMessage> Messages,
    bool IsLive,
    AstroThresholds Thresholds,
    IReadOnlyDictionary<int, AstroPreview> Previews);

/// <summary>Ein gespeichertes Bild und das Ziel, auf das die Montierung dabei gerichtet war (<c>null</c> = unbekannt).</summary>
public sealed record AstroCapture(string? Target, AstroFrame Frame);

/// <summary>Kleines Vorschaubild, z. B. JPEG mit etwa 400 px Breite.</summary>
public sealed record AstroPreview(string MimeType, byte[] Data);

/// <summary>Keine Datenquelle eingerichtet (<c>Astro:Mode = Off</c>): liefert nie Daten.</summary>
public sealed class NoAstroSource : IAstroSource
{
    public AstroSourceKind Kind => AstroSourceKind.None;

    public Task<AstroSnapshot?> LoadAsync(CancellationToken ct) => Task.FromResult<AstroSnapshot?>(null);
}
