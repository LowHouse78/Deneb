using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Deneb.Plugins.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Astro.StarMessenger;

/// <summary>
/// Empfang der Daten, die das N.I.N.A.-Plugin StarMessenger mit „Send Data to StarBoard“ sendet
/// (Vertrag: <c>docs/api/starmessenger-ingest.md</c>). Die Pfade sind absichtlich unabhängig von Deneb, damit StarBoard
/// dieselben anbieten kann.
/// </summary>
/// <remarks>
/// Anders als der Rest der API nur mit Schlüssel (<see cref="AstroPluginOptions.ApiKey"/>). Er wird geprüft, bevor der
/// Inhalt gelesen wird; deshalb lesen die Endpunkte den Body selbst statt per Parameterbindung.
/// </remarks>
public static class StarMessengerEndpoints
{
    public const string BasePath = "/api/starmessenger/v1";

    internal const int ProtocolVersion = 1;
    internal const int MaxJsonBytes = 64 * 1024;
    internal const int MaxPreviewBytes = 512 * 1024;

    public static IEndpointRouteBuilder MapStarMessengerApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup(BasePath).AddEndpointFilter(AuthorizeAsync);

        api.MapGet("/status", () => Results.Ok(new IngestStatus("Deneb", ProtocolVersion)));

        api.MapPut("/images/{id:guid}", (Guid id, HttpContext context, SqliteAstroStore store) =>
            ReceiveAsync<IngestImage>(context, static i => i.Validate(), (image, ct) => store.SaveImageAsync(id, image, ct)))
            .WithMetadata(new RequestSizeLimitAttribute(MaxJsonBytes));

        api.MapPut("/images/{id:guid}/preview", async (Guid id, HttpContext context, SqliteAstroStore store) =>
        {
            if (await ReadAsync(context.Request, MaxPreviewBytes) is not { } data)
            {
                return TooLarge(MaxPreviewBytes);
            }
            if (ImageType(data) is not { } mimeType)
            {
                return Results.Problem(title: "Vorschau muss ein JPEG oder PNG sein.", statusCode: StatusCodes.Status415UnsupportedMediaType);
            }
            if (!await store.SavePreviewAsync(id, mimeType, data, context.RequestAborted))
            {
                return Results.Problem(title: "Bild unbekannt, zuerst das Bild senden.", statusCode: StatusCodes.Status404NotFound);
            }
            RequestRefresh(context);
            return Results.NoContent();
        }).WithMetadata(new RequestSizeLimitAttribute(MaxPreviewBytes));

        api.MapPut("/messages/{id:guid}", (Guid id, HttpContext context, SqliteAstroStore store) =>
            ReceiveAsync<IngestMessage>(context, static m => m.Validate(), (message, ct) => store.SaveMessageAsync(id, message, ct)))
            .WithMetadata(new RequestSizeLimitAttribute(MaxJsonBytes));

        api.MapPut("/conditions", (HttpContext context, SqliteAstroStore store) =>
            ReceiveAsync<IngestConditions>(context, static c => c.Validate(), async (conditions, ct) =>
            {
                await store.ReplaceConditionsAsync(conditions.Conditions!, ct);
                return null;
            }))
            .WithMetadata(new RequestSizeLimitAttribute(MaxJsonBytes));

        return app;
    }

    /// <summary>Schlüssel prüfen; 503, solange der Empfang nicht eingerichtet ist, damit StarMessenger die Daten behält.</summary>
    private static async ValueTask<object?> AuthorizeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var options = http.RequestServices.GetRequiredService<IOptionsMonitor<AstroPluginOptions>>().CurrentValue;
        var expected = NormalizeKey(options.ApiKey);
        if (options.Mode != AstroMode.Live || expected.Length == 0)
        {
            return Results.Problem(
                title: options.Mode != AstroMode.Live
                    ? $"Empfang ausgeschaltet (Astro:Mode = {options.Mode})."
                    : "Empfang nicht eingerichtet: In den Einstellungen einen Schlüssel erzeugen.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        const string Scheme = "Bearer ";
        var header = http.Request.Headers.Authorization.ToString();
        var actual = header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) ? NormalizeKey(header[Scheme.Length..]) : "";
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(actual), Encoding.UTF8.GetBytes(expected)))
        {
            http.Response.Headers.WWWAuthenticate = "Bearer";
            return Results.Problem(title: "Schlüssel fehlt oder ist falsch.", statusCode: StatusCodes.Status401Unauthorized);
        }
        return await next(context);
    }

    /// <summary>Abgetippte Schlüssel verzeihen Kleinschreibung, Leerzeichen und fehlende Bindestriche.</summary>
    internal static string NormalizeKey(string? key) =>
        string.Concat((key ?? "").Where(c => c != '-' && !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <param name="save">Speichert; <c>true</c> = neu (201), <c>false</c> = ersetzt (200), <c>null</c> = ohne Unterschied (204).</param>
    private static async Task<IResult> ReceiveAsync<T>(
        HttpContext context, Func<T, Dictionary<string, string[]>> validate, Func<T, CancellationToken, Task<bool?>> save)
        where T : class
    {
        if (!context.Request.HasJsonContentType())
        {
            return Results.Problem(title: "Content-Type application/json erwartet.", statusCode: StatusCodes.Status415UnsupportedMediaType);
        }
        if (await ReadAsync(context.Request, MaxJsonBytes) is not { } body)
        {
            return TooLarge(MaxJsonBytes);
        }

        T? value;
        try
        {
            value = JsonSerializer.Deserialize<T>(body, JsonSerializerOptions.Web);
        }
        catch (JsonException ex)
        {
            return Results.Problem(title: "JSON nicht lesbar.", detail: ex.Path, statusCode: StatusCodes.Status400BadRequest);
        }
        if (value is null)
        {
            return Results.Problem(title: "JSON-Objekt erwartet.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (validate(value) is { Count: > 0 } errors)
        {
            return Results.ValidationProblem(errors, title: "Nicht gespeichert");
        }

        var created = await save(value, context.RequestAborted);
        RequestRefresh(context);
        return Results.StatusCode(created switch
        {
            true => StatusCodes.Status201Created,
            false => StatusCodes.Status200OK,
            null => StatusCodes.Status204NoContent,
        });
    }

    /// <summary>Anzeige sofort erneuern; mehrere Bilder kurz hintereinander fasst der Host zusammen.</summary>
    private static void RequestRefresh(HttpContext context) =>
        context.RequestServices.GetRequiredService<IPluginRefresher>().RequestRefresh(AstroPlugin.PluginId);

    /// <returns><c>null</c>, wenn der Body größer als <paramref name="max"/> ist.</returns>
    private static async Task<byte[]?> ReadAsync(HttpRequest request, int max)
    {
        if (request.ContentLength > max)
        {
            return null;
        }
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, request.HttpContext.RequestAborted)) > 0)
        {
            if (buffer.Length + read > max)
            {
                return null;
            }
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    private static IResult TooLarge(int max) =>
        Results.Problem(title: $"Höchstens {max / 1024} KiB.", statusCode: StatusCodes.Status413PayloadTooLarge);

    /// <summary>Am Inhalt erkannt, nicht am Content-Type: Die Vorschau landet als data:-URL im Browser.</summary>
    private static string? ImageType(ReadOnlySpan<byte> data) =>
        data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? "image/png"
        : null;
}
