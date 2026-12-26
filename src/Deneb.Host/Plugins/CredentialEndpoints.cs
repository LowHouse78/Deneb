using System.Security.Cryptography;
using Deneb.Host.Settings;
using Deneb.Plugins.Abstractions;

namespace Deneb.Host.Plugins;

/// <summary>Woher der wirksame Wert eines Felds kommt.</summary>
public enum CredentialSource
{
    /// <summary>In den Einstellungen gespeichert (verschlüsselt, überschreibt die Konfiguration).</summary>
    Stored,

    /// <summary>Aus appsettings, user-secrets oder Umgebungsvariablen.</summary>
    Configuration,

    /// <summary>Nirgends gesetzt.</summary>
    Missing,
}

/// <summary>Ein Feld in <c>GET /api/plugins/{id}/credentials</c>. Geheimnisse haben nie einen <see cref="Display"/>.</summary>
/// <param name="Display">Was angezeigt werden darf: <c>null</c> bei Geheimnissen, gekürzt bei Kennungen, Adressen und Texte im Klartext.</param>
public sealed record CredentialFieldStatus(
    string Key,
    string Label,
    CredentialKind Kind,
    string? Hint,
    bool Required,
    string? Group,
    CredentialSource Source,
    string? Display);

public sealed record CredentialsStatus(IReadOnlyList<CredentialFieldStatus> Fields);

/// <summary>
/// Body von <c>PUT /api/plugins/{id}/credentials</c>: Schlüssel → neuer Wert. Fehlt ein Feld oder ist es <c>null</c>,
/// bleibt es unverändert; <c>""</c> entfernt den gespeicherten Wert (dann gilt wieder die Konfiguration).
/// </summary>
public sealed record CredentialsUpdate(Dictionary<string, string?>? Values);

/// <summary>Body von <c>POST /api/plugins/{id}/credentials/generate</c>: welches Feld einen neuen Schlüssel bekommt.</summary>
public sealed record CredentialGenerate(string? Key);

/// <param name="Value">Der neue Schlüssel im Klartext – nur in dieser einen Antwort.</param>
public sealed record GeneratedCredential(string Value, IReadOnlyList<CredentialFieldStatus> Fields);

/// <summary>
/// Zugangsdaten der Plugins (<see cref="IPluginCredentials"/>). Werte gehen nur in eine Richtung: Der Browser schickt
/// sie, der Host liefert Geheimnisse nie zurück, Kennungen nur gekürzt. Nach dem Speichern wird ein Refresh angestoßen.
/// </summary>
public static class CredentialEndpoints
{
    /// <summary>Längster erlaubter Wert; Toyota-Passwörter und API-Schlüssel sind deutlich kürzer.</summary>
    internal const int MaxLength = 1024;

    public static RouteGroupBuilder MapCredentialApi(this RouteGroupBuilder api)
    {
        api.MapGet("/{id}/credentials", (string id, PluginRegistry registry, IConfiguration config, ProtectedSettingsStore store) =>
            registry.TryGet(id, out var plugin) ? Results.Ok(Status(plugin, config, store)) : Results.NotFound());

        // Nur JSON (andere Content-Types passen nicht auf den Endpunkt → 404): Eine fremde Webseite kann damit kein
        // Formular an den Host schicken, ohne dass der Browser vorher per CORS fragt – und CORS ist nicht freigegeben.
        api.MapPut("/{id}/credentials", (
            string id,
            CredentialsUpdate update,
            PluginRegistry registry,
            IConfiguration config,
            ProtectedSettingsStore store,
            PluginPollingService polling) =>
        {
            if (!registry.TryGet(id, out var plugin))
            {
                return Results.NotFound();
            }

            var fields = Fields(plugin).ToDictionary(f => f.Key, StringComparer.OrdinalIgnoreCase);
            var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            var changes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, raw) in update.Values ?? [])
            {
                if (!fields.TryGetValue(key, out var field))
                {
                    errors[key] = ["Unbekanntes Feld."];
                }
                else if (raw is null)
                {
                    continue;
                }
                else if (raw.Length == 0)
                {
                    changes[field.Key] = null;
                }
                else if (field.Kind == CredentialKind.Generated)
                {
                    errors[field.Key] = ["Dieser Schlüssel wird erzeugt, nicht eingegeben."];
                }
                else
                {
                    // Geheimnisse unverändert (Leerzeichen können zum Passwort gehören), sonst ohne Rand.
                    var value = field.Kind == CredentialKind.Secret ? raw : raw.Trim();
                    if (Validate(field, value) is { } error)
                    {
                        errors[field.Key] = [error];
                    }
                    else
                    {
                        changes[field.Key] = value;
                    }
                }
            }
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors, title: "Zugangsdaten nicht gespeichert");
            }

            if (changes.Count > 0)
            {
                store.Update(changes);
                polling.RequestRefresh(id);
            }
            return Results.Ok(Status(plugin, config, store));
        });

        // Ersetzt den bisherigen Schlüssel sofort. JSON-Body aus demselben Grund wie oben.
        api.MapPost("/{id}/credentials/generate", (
            string id,
            CredentialGenerate request,
            HttpResponse response,
            PluginRegistry registry,
            IConfiguration config,
            ProtectedSettingsStore store,
            PluginPollingService polling) =>
        {
            if (!registry.TryGet(id, out var plugin)
                || Fields(plugin).FirstOrDefault(f => f.Kind == CredentialKind.Generated
                    && string.Equals(f.Key, request.Key, StringComparison.OrdinalIgnoreCase)) is not { } field)
            {
                return Results.NotFound();
            }

            var value = GenerateKey();
            store.Update(new Dictionary<string, string?> { [field.Key] = value });
            polling.RequestRefresh(id);
            response.Headers.CacheControl = "no-store";
            return Results.Ok(new GeneratedCredential(value, Status(plugin, config, store).Fields));
        });

        return api;
    }

    /// <summary>
    /// 25 Zeichen in Fünfergruppen, 125 Bit Zufall. Ohne I, L, O und U, damit er sich fehlerfrei abtippen lässt.
    /// </summary>
    internal static string GenerateKey()
    {
        var chars = RandomNumberGenerator.GetString("0123456789ABCDEFGHJKMNPQRSTVWXYZ", 25);
        return string.Join('-', chars.Chunk(5).Select(c => new string(c)));
    }

    internal static CredentialsStatus Status(IDashboardPlugin plugin, IConfiguration config, ProtectedSettingsStore store) =>
        new([.. Fields(plugin).Select(f => FieldStatus(f, config[f.Key], store.Contains(f.Key)))]);

    internal static CredentialFieldStatus FieldStatus(CredentialField field, string? value, bool stored)
    {
        var source = stored ? CredentialSource.Stored
            : string.IsNullOrEmpty(value) ? CredentialSource.Missing
            : CredentialSource.Configuration;
        var display = source == CredentialSource.Missing || value is null ? null : field.Kind switch
        {
            CredentialKind.Identifier => MaskIdentifier(value),
            CredentialKind.Address or CredentialKind.Text => value,
            _ => null,
        };
        return new(field.Key, field.Label, field.Kind, field.Hint, field.Required, field.Group, source, display);
    }

    /// <summary>
    /// Kennung gekürzt: die ersten zwei Zeichen, bei E-Mail-Adressen dazu die Domain
    /// (<c>max.mustermann@example.com</c> → <c>ma•••@example.com</c>). Genug zum Wiedererkennen, nicht zum Ablesen.
    /// </summary>
    internal static string MaskIdentifier(string value)
    {
        var at = value.LastIndexOf('@');
        var local = at > 0 ? value[..at] : value;
        var domain = at > 0 ? value[at..] : "";
        var visible = local.Length > 4 ? local[..2] : "";
        return $"{visible}•••{domain}";
    }

    /// <summary>Fehlermeldung für die Oberfläche oder <c>null</c>, wenn der Wert gespeichert werden darf.</summary>
    internal static string? Validate(CredentialField field, string value)
    {
        if (value.Length > MaxLength)
        {
            return $"Höchstens {MaxLength} Zeichen.";
        }
        // Werte landen in HTTP-Headern (x-api-key) und Formularen: Zeilenumbrüche & Co. nie zulassen.
        if (value.Any(char.IsControl))
        {
            return "Enthält unerlaubte Zeichen (z. B. einen Zeilenumbruch).";
        }
        return field.Kind switch
        {
            CredentialKind.Identifier when value.Length == 0 => "Darf nicht leer sein.",
            CredentialKind.Address when !IsAddress(value) => "Als http-Adresse angeben, z. B. http://192.168.178.20.",
            CredentialKind.SecretAddress when !IsSecretAddress(value) => "Als vollständige Adresse angeben, die mit https:// beginnt.",
            _ => null,
        };
    }

    /// <summary>Unverschlüsselt nur auf demselben Gerät: Unterwegs könnte sonst jeder die geheime Adresse mitlesen.</summary>
    private static bool IsSecretAddress(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme is "https" or "webcal" || (uri.Scheme is "http" && uri.IsLoopback))
        && uri.Host.Length > 0;

    private static bool IsAddress(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https"
        && uri.UserInfo.Length == 0
        && uri.Query.Length == 0
        && uri.Fragment.Length == 0;

    private static IReadOnlyList<CredentialField> Fields(IDashboardPlugin plugin) =>
        (plugin as IPluginCredentials)?.CredentialFields ?? [];
}
