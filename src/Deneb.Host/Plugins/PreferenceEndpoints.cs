using System.Text.Json;
using Deneb.Host.Hubs;
using Deneb.Host.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace Deneb.Host.Plugins;

/// <summary>
/// Anzeige-Einstellungen der Oberfläche (<see cref="PluginPreferencesStore"/>): ein JSON-Objekt je Plugin und eines für
/// die allgemeinen Einstellungen (<c>/api/preferences</c>), das der Host unverändert speichert und ausliefert. Nach dem
/// Speichern meldet der Hub <c>PluginPreferencesChanged(id)</c> – bei den allgemeinen mit <see cref="GeneralId"/> –,
/// damit alle anderen Geräte die neuen Werte laden.
/// </summary>
public static class PreferenceEndpoints
{
    /// <summary>Größtes erlaubtes Objekt (als JSON). Die Astro-Einstellungen brauchen etwa 400 Byte.</summary>
    internal const int MaxBytes = 16 * 1024;

    /// <summary>Allgemeine Einstellungen im Speicher und in der Hub-Meldung; als Plugin-Id ungültig, daher nie doppelt.</summary>
    internal const string GeneralId = "$general";

    /// <summary><c>GET/PUT /api/preferences</c>: allgemeine Einstellungen, unabhängig von Plugins.</summary>
    public static IEndpointRouteBuilder MapGeneralPreferenceApi(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/preferences", (PluginPreferencesStore store) => Read(GeneralId, store));
        app.MapPut("/api/preferences", (
                JsonElement value, PluginPreferencesStore store, IHubContext<DashboardHub, IDashboardClient> hub) =>
            SaveAsync(GeneralId, value, store, hub))
            .WithMetadata(new RequestSizeLimitAttribute(MaxBytes * 2));
        return app;
    }

    public static RouteGroupBuilder MapPreferenceApi(this RouteGroupBuilder api)
    {
        api.MapGet("/{id}/preferences", (string id, PluginRegistry registry, PluginPreferencesStore store) =>
            registry.TryGet(id, out _) ? Read(id, store) : Results.NotFound());

        api.MapPut("/{id}/preferences", async (
            string id,
            JsonElement value,
            PluginRegistry registry,
            PluginPreferencesStore store,
            IHubContext<DashboardHub, IDashboardClient> hub) =>
            registry.TryGet(id, out _) ? await SaveAsync(id, value, store, hub) : Results.NotFound())
        // Kestrel bricht größere Anfragen schon beim Lesen ab (die Prüfung in SaveAsync gilt auch ohne Kestrel, z. B. in Tests).
        .WithMetadata(new RequestSizeLimitAttribute(MaxBytes * 2));

        return api;
    }

    private static IResult Read(string id, PluginPreferencesStore store) =>
        store.Get(id) is { } value ? Results.Json(value) : Results.NoContent();

    // Nur JSON: Eine fremde Webseite kann kein Formular an den Host schicken, ohne dass der Browser vorher per
    // CORS fragt – und CORS ist nicht freigegeben (wie bei den Zugangsdaten).
    private static async Task<IResult> SaveAsync(
        string id, JsonElement value, PluginPreferencesStore store, IHubContext<DashboardHub, IDashboardClient> hub)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return Results.Problem(title: "Einstellungen müssen ein JSON-Objekt sein.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (System.Text.Encoding.UTF8.GetByteCount(value.GetRawText()) > MaxBytes)
        {
            return Results.Problem(title: $"Höchstens {MaxBytes / 1024} KiB.", statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        store.Set(id, value);
        await hub.Clients.All.PluginPreferencesChanged(id);
        return Results.Json(value);
    }
}
