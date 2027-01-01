using Deneb.Host.Display;

namespace Deneb.Host.Power;

/// <param name="Enabled">Herunterfahren ist auf diesem Gerät eingeschaltet (<c>Power:AllowPowerOff</c>, nur auf dem Pi).</param>
/// <param name="Local">Die Anfrage kommt vom Gerät selbst und darf es herunterfahren.</param>
public sealed record PowerStatus(bool Enabled, bool Local);

/// <param name="Confirm">Muss <c>true</c> sein.</param>
public sealed record PowerOffRequest(bool Confirm);

public static class PowerEndpoints
{
    /// <summary>
    /// <list type="bullet">
    /// <item><c>GET /api/power</c> – darf die Oberfläche das Herunterfahren anbieten?</item>
    /// <item><c>POST /api/power/off</c> mit <c>{ "confirm": true }</c> – herunterfahren (202), <b>nur vom Gerät selbst</b>, sonst 403:
    /// Ohne Anmeldung könnte sonst jeder im Heimnetz den Pi ausschalten. Nur JSON, damit keine fremde Webseite es per Formular
    /// auslöst. 404, solange <c>Power:AllowPowerOff</c> nicht gesetzt ist – sonst schaltete ein Klick den Entwicklungsrechner aus.</item>
    /// </list>
    /// </summary>
    public static IEndpointRouteBuilder MapPowerApi(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/power", (IConfiguration configuration, HttpContext context) =>
            new PowerStatus(IsEnabled(configuration), LocalRequest.IsLocal(context)));

        app.MapPost("/api/power/off", async (PowerOffRequest request, IConfiguration configuration, IPowerOff power, HttpContext context) =>
        {
            if (!IsEnabled(configuration))
            {
                return Results.NotFound();
            }
            if (!LocalRequest.IsLocal(context))
            {
                return LocalRequest.Forbidden();
            }
            if (!request.Confirm)
            {
                return Results.Problem(title: "Bestätigung fehlt.", statusCode: StatusCodes.Status400BadRequest);
            }
            // Bewusst ohne RequestAborted: Ein geschlossener Browser soll das Herunterfahren nicht mehr abbrechen.
            return await power.PowerOffAsync(CancellationToken.None)
                ? Results.Accepted()
                : Results.Problem(title: "Das System hat das Herunterfahren abgelehnt.", statusCode: StatusCodes.Status500InternalServerError);
        });

        return app;
    }

    private static bool IsEnabled(IConfiguration configuration) => configuration.GetValue("Power:AllowPowerOff", false);
}
