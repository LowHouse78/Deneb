using System.Net;

namespace Deneb.Plugins.Pv.Fronius;

/// <summary>
/// Abruf eines Endpunkts ist fehlgeschlagen (Konfiguration, Netzwerk, HTTP-Status, Antwortformat oder Fehlercode
/// des Datamanagers). Die Meldung enthält keine Antwortinhalte (Seriennummern, Anlagenname).
/// </summary>
public sealed class FroniusException(
    string systemId,
    FroniusEndpoint endpoint,
    string message,
    Exception? innerException = null,
    HttpStatusCode? statusCode = null)
    : Exception($"Fronius {systemId} {endpoint}: {message}", innerException)
{
    public string SystemId { get; } = systemId;

    public FroniusEndpoint Endpoint { get; } = endpoint;

    /// <summary>HTTP-Status, wenn der Datamanager geantwortet hat.</summary>
    public HttpStatusCode? StatusCode { get; } = statusCode;
}
