namespace Deneb.Host.Display;

/// <param name="Available">Es gibt ein Display mit regelbarer Helligkeit.</param>
public sealed record DisplayStatus(bool Available);

public sealed record DisplayRequest(DisplayLevel Level);

public static class DisplayEndpoints
{
    /// <summary>
    /// <list type="bullet">
    /// <item><c>GET /api/display</c> – lässt sich die Helligkeit regeln? (für die Einstellungen, von jedem Gerät)</item>
    /// <item><c>PUT /api/display</c> – abdunkeln, volle Helligkeit oder zurück zur vorherigen, <b>nur vom Gerät selbst</b> (Kiosk auf localhost), sonst 403:
    /// Ein Browser mit <c>?kiosk</c> am PC soll nicht das Display am Pi abdunkeln.</item>
    /// </list>
    /// </summary>
    public static IEndpointRouteBuilder MapDisplayApi(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/display", (DisplayBacklight backlight) => new DisplayStatus(backlight.IsAvailable));

        app.MapPut("/api/display", (DisplayRequest request, DisplayBacklight backlight, HttpContext context) =>
            LocalRequest.IsLocal(context)
                ? Results.Ok(new DisplayStatus(backlight.Set(request.Level)))
                : LocalRequest.Forbidden());

        return app;
    }
}
