using System.Net;

namespace Deneb.Host.Display;

/// <summary>Für Endpunkte, die nur der Kiosk auf dem Gerät selbst (localhost) benutzen darf.</summary>
internal static class LocalRequest
{
    /// <summary>Ohne Adresse kommt die Anfrage nicht über das Netz (Tests im Speicher).</summary>
    public static bool IsLocal(HttpContext context) =>
        context.Connection.RemoteIpAddress is not { } address || IPAddress.IsLoopback(address);

    public static IResult Forbidden() =>
        Results.Problem(title: "Nur am Gerät selbst möglich.", statusCode: StatusCodes.Status403Forbidden);
}
