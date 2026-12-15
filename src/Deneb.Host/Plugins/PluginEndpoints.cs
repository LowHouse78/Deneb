using Deneb.Plugins.Abstractions;

namespace Deneb.Host.Plugins;

/// <summary>Eintrag in <c>GET /api/plugins</c>. Zeiten in UTC.</summary>
public sealed record PluginInfo(
    string Id,
    string Name,
    TileSize TileSize,
    int PollIntervalSeconds,
    DateTimeOffset? LastRefresh,
    DateTimeOffset? LastAttempt,
    string? LastError)
{
    public static PluginInfo From(IDashboardPlugin plugin, PluginStatus status) => new(
        plugin.Id,
        plugin.Name,
        plugin.TileSize,
        (int)plugin.PollInterval.TotalSeconds,
        status.LastRefresh,
        status.LastAttempt,
        status.LastError);
}

public static class PluginEndpoints
{
    /// <summary>
    /// <list type="bullet">
    /// <item><c>GET  /api/plugins</c> – alle Plugins in Kachel-Reihenfolge, mit Abrufstatus</item>
    /// <item><c>GET  /api/plugins/{id}</c> – ein Plugin mit Abrufstatus</item>
    /// <item><c>GET  /api/plugins/{id}/tile</c> – Kacheldaten (204, solange keine vorliegen)</item>
    /// <item><c>GET  /api/plugins/{id}/detail</c> – Detaildaten (204, solange keine vorliegen)</item>
    /// <item><c>POST /api/plugins/{id}/refresh</c> – sofortigen Refresh anstoßen (202); Ergebnis kommt per SignalR</item>
    /// </list>
    /// </summary>
    public static IEndpointRouteBuilder MapPluginApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/plugins");

        api.MapGet("/", (PluginRegistry registry) =>
            registry.Plugins.Select(p => PluginInfo.From(p, registry.GetStatus(p.Id))));

        api.MapGet("/{id}", (string id, PluginRegistry registry) =>
            registry.TryGet(id, out var plugin)
                ? Results.Ok(PluginInfo.From(plugin, registry.GetStatus(id)))
                : Results.NotFound());

        api.MapGet("/{id}/tile", (string id, PluginRegistry registry, CancellationToken ct) =>
            GetDataAsync(registry, id, static (p, c) => p.GetTileDataAsync(c), ct));

        api.MapGet("/{id}/detail", (string id, PluginRegistry registry, CancellationToken ct) =>
            GetDataAsync(registry, id, static (p, c) => p.GetDetailDataAsync(c), ct));

        api.MapPost("/{id}/refresh", (string id, PluginPollingService polling) =>
            polling.RequestRefresh(id) ? Results.Accepted() : Results.NotFound());

        // Unbekannte API-Pfade nicht auf die Angular-index.html umleiten.
        app.Map("/api/{**rest}", () => Results.NotFound());

        return app;
    }

    private static async Task<IResult> GetDataAsync(
        PluginRegistry registry,
        string id,
        Func<IDashboardPlugin, CancellationToken, Task<object?>> read,
        CancellationToken ct)
    {
        if (!registry.TryGet(id, out var plugin))
        {
            return Results.NotFound();
        }
        var data = await read(plugin, ct);
        return data is null ? Results.NoContent() : Results.Ok(data);
    }
}
