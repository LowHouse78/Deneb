namespace Deneb.Host.Display;

/// <param name="Path">Ordner auf dem Gerät, in den die Bilder gehören.</param>
/// <param name="Count">Anzahl der Bilder darin.</param>
public sealed record SlideshowStatus(string Path, int Count);

public static class SlideshowEndpoints
{
    /// <summary>
    /// <list type="bullet">
    /// <item><c>GET /api/slideshow</c> – Ordner und Anzahl der Bilder (für die Einstellungen, von jedem Gerät)</item>
    /// <item><c>GET /api/slideshow/images</c> – Namen aller Bilder</item>
    /// <item><c>GET /api/slideshow/image?name=…</c> – ein Bild daraus, sonst 404</item>
    /// </list>
    /// Die Bilder selbst und ihre Namen gibt es <b>nur am Gerät</b> (Kiosk auf localhost), sonst 403: Ohne Anmeldung könnte
    /// sonst jeder im Heimnetz die Fotos abrufen.
    /// </summary>
    public static IEndpointRouteBuilder MapSlideshowApi(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/slideshow", (SlideshowFolder folder) => new SlideshowStatus(folder.FullPath, folder.List().Count));

        app.MapGet("/api/slideshow/images", (SlideshowFolder folder, HttpContext context) =>
            LocalRequest.IsLocal(context) ? Results.Ok(folder.List()) : LocalRequest.Forbidden());

        app.MapGet("/api/slideshow/image", (string name, SlideshowFolder folder, HttpContext context) =>
        {
            if (!LocalRequest.IsLocal(context))
            {
                return LocalRequest.Forbidden();
            }
            if (folder.Open(name) is not { } image)
            {
                return Results.NotFound();
            }
            // Nicht zwischenspeichern: Die Bilder liegen schon auf der SD-Karte, Chromium schriebe sie sonst ein zweites Mal.
            context.Response.Headers.CacheControl = "no-store";
            return Results.Stream(image.Content, image.ContentType);
        });

        return app;
    }
}
