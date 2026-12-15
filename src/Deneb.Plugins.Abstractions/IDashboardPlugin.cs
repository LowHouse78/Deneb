namespace Deneb.Plugins.Abstractions;

/// <summary>
/// Ein Dashboard-Plugin: eine Kachel auf dem Startbildschirm plus eine Detailansicht.
/// </summary>
/// <remarks>
/// Ablauf: Der Host ruft <see cref="RefreshAsync"/> beim Start und danach alle
/// <see cref="PollInterval"/> auf (oder sofort, wenn der Nutzer aktualisiert). Das Plugin holt
/// dort seine Daten aus der Quelle und hält sie vor. <see cref="GetTileDataAsync"/> und
/// <see cref="GetDetailDataAsync"/> liefern nur den vorgehaltenen Stand und sollten keine
/// externen Dienste aufrufen. Nach jedem erfolgreichen Refresh sendet der Host
/// <c>PluginUpdated(id)</c> über SignalR.
/// Plugins werden als Singleton registriert (<c>services.AddDashboardPlugin&lt;T&gt;()</c>) und
/// müssen thread-sicher sein: Refresh und Abfragen können gleichzeitig laufen.
/// </remarks>
public interface IDashboardPlugin
{
    /// <summary>Eindeutige, URL-taugliche Kennung, z. B. "auto" oder "astro".</summary>
    string Id { get; }

    /// <summary>Anzeigename, z. B. "Toyota C-HR+".</summary>
    string Name { get; }

    TileSize TileSize { get; }

    /// <summary>Abstand zwischen zwei automatischen Refreshes.</summary>
    TimeSpan PollInterval { get; }

    /// <summary>Holt neue Daten aus der Quelle. Fehler werfen; der Host protokolliert sie und versucht es im nächsten Intervall erneut.</summary>
    Task RefreshAsync(CancellationToken ct);

    /// <summary>Daten für die Kachel, oder <c>null</c>, solange noch keine vorliegen.</summary>
    Task<object?> GetTileDataAsync(CancellationToken ct);

    /// <summary>Daten für die Detailansicht, oder <c>null</c>, solange noch keine vorliegen.</summary>
    Task<object?> GetDetailDataAsync(CancellationToken ct);
}
