using System.Net;

namespace Deneb.Plugins.Auto.Toyota;

/// <summary>
/// Abruf eines Endpunkts ist fehlgeschlagen (Konfiguration, Netzwerk, HTTP-Status oder Antwortformat).
/// Die Meldung enthält nie Antwortinhalte, weil diese personenbezogene Daten enthalten.
/// </summary>
public sealed class ToyotaApiException(
    ToyotaEndpoint endpoint,
    string message,
    Exception? innerException = null,
    HttpStatusCode? statusCode = null)
    : Exception($"Toyota-API {endpoint}: {message}", innerException)
{
    public ToyotaEndpoint Endpoint { get; } = endpoint;

    /// <summary>HTTP-Status, wenn die API geantwortet hat.</summary>
    public HttpStatusCode? StatusCode { get; } = statusCode;
}
