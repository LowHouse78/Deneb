using System.Text.Json;
using Deneb.Host.Hubs;
using Deneb.Host.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace Deneb.Host.Plugins;

/// <summary>
/// Anzeige-Einstellungen der Plugin-Oberflächen (<see cref="PluginPreferencesStore"/>): ein JSON-Objekt je Plugin,
/// das der Host unverändert speichert und ausliefert. Nach dem Speichern meldet der Hub
/// <c>PluginPreferencesChanged(id)</c>, damit alle anderen Geräte die neuen Werte laden.
/// </summary>
public static class PreferenceEndpoints
{
    /// <summary>Größtes erlaubtes Objekt (als JSON). Die Astro-Einstellungen brauchen etwa 400 Byte.</summary>
    internal const int MaxBytes = 16 * 1024;

    public static RouteGroupBuilder MapPreferenceApi(this RouteGroupBuilder api)
    {
        api.MapGet("/{id}/preferences", (string id, PluginRegistry registry, PluginPreferencesStore store) =>
            !registry.TryGet(id, out _) ? Results.NotFound()
            : store.Get(id) is { } value ? Results.Json(value)
            : Results.NoContent());

        // Nur JSON: Eine fremde Webseite kann kein Formular an den Host schicken, ohne dass der Browser vorher per
        // CORS fragt – und CORS ist nicht freigegeben (wie bei den Zugangsdaten).
        api.MapPut("/{id}/preferences", async (
            string id,
            JsonElement value,
            PluginRegistry registry,
            PluginPreferencesStore store,
            IHubContext<DashboardHub, IDashboardClient> hub) =>
        {
            if (!registry.TryGet(id, out _))
            {
                return Results.NotFound();
            }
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
        })
        // Kestrel bricht größere Anfragen schon beim Lesen ab (die Prüfung oben gilt auch ohne Kestrel, z. B. in Tests).
        .WithMetadata(new RequestSizeLimitAttribute(MaxBytes * 2));

        return api;
    }
}
