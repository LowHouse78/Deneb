using Deneb.Plugins.Abstractions;

namespace Deneb.Plugins.Auto;

/// <summary>
/// Toyota C-HR+: Ladestand, Reichweite, Standort, Fahrzeugzustand, Verlauf.
/// </summary>
/// <remarks>
/// Gerüst: Liefert noch keine Daten (Endpunkte antworten mit 204).
/// ToyotaApiClient und Datenaufbereitung folgen in Schritt 2 und 3 (siehe CLAUDE.md).
/// </remarks>
public sealed class AutoPlugin : IDashboardPlugin
{
    public string Id => "auto";

    public string Name => "Toyota C-HR+";

    public TileSize TileSize => TileSize.Large2x2;

    /// <summary>Das Fahrzeug meldet nur, wenn es aktiv ist; häufigeres Abfragen bringt nichts.</summary>
    public TimeSpan PollInterval => TimeSpan.FromMinutes(15);

    public Task RefreshAsync(CancellationToken ct) => Task.CompletedTask;

    public Task<object?> GetTileDataAsync(CancellationToken ct) => Task.FromResult<object?>(null);

    public Task<object?> GetDetailDataAsync(CancellationToken ct) => Task.FromResult<object?>(null);
}
