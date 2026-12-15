using Deneb.Plugins.Abstractions;

namespace Deneb.Plugins.Astro;

/// <summary>
/// Astrosession: Status der laufenden bzw. letzten Aufnahmenacht (StarMessenger / N.I.N.A.).
/// </summary>
/// <remarks>
/// Gerüst: Liefert noch keine Daten (Endpunkte antworten mit 204).
/// Datenquelle ist noch offen (N.I.N.A. Advanced API oder StarMessenger-Endpunkt, siehe CLAUDE.md).
/// </remarks>
public sealed class AstroPlugin : IDashboardPlugin
{
    public string Id => "astro";

    public string Name => "Astrosession";

    public TileSize TileSize => TileSize.Wide2x1;

    /// <summary>Vorläufig; während einer Session sollten Bilder und Status zeitnah erscheinen.</summary>
    public TimeSpan PollInterval => TimeSpan.FromMinutes(1);

    public Task RefreshAsync(CancellationToken ct) => Task.CompletedTask;

    public Task<object?> GetTileDataAsync(CancellationToken ct) => Task.FromResult<object?>(null);

    public Task<object?> GetDetailDataAsync(CancellationToken ct) => Task.FromResult<object?>(null);
}
