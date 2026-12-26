namespace Deneb.Plugins.Pv.Fronius;

/// <summary>
/// HTTP-Zugriff auf die Datamanager im Heimnetz (<see cref="FroniusSystemOptions.BaseUrl"/> + Pfad der Solar API).
/// Die Solar API braucht keine Anmeldung; Wartezeit je Anfrage aus <see cref="FroniusOptions.Timeout"/>, für das
/// langsame Archiv aus <see cref="FroniusOptions.ArchiveTimeout"/>.
/// </summary>
public sealed class FroniusHttpClient(IHttpClientFactory httpClientFactory) : FroniusClientBase
{
    public const string HttpClientName = "Fronius";
    public const string ArchiveHttpClientName = "FroniusArchive";

    protected override async Task<Stream> OpenAsync(FroniusSystemOptions system, FroniusEndpoint endpoint, DateOnly? day, CancellationToken ct)
    {
        if (system.BaseUrl is null)
        {
            throw new FroniusException(system.Id, endpoint, $"Adresse ist nicht konfiguriert ({FroniusOptions.SectionName}:Systems:…:BaseUrl).");
        }

        // Basis darf selbst einen Pfad haben ("http://host/fronius"); daher nicht new Uri(base, "/solar_api/…").
        var uri = new Uri(system.BaseUrl.ToString().TrimEnd('/') + "/" + FroniusEndpoints.PathFor(endpoint, day));
        var client = httpClientFactory.CreateClient(endpoint == FroniusEndpoint.Archive ? ArchiveHttpClientName : HttpClientName);
        HttpResponseMessage response;
        try
        {
            response = await client.GetAsync(uri, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new FroniusException(system.Id, endpoint, $"nicht erreichbar ({ex.HttpRequestError}).", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new FroniusException(system.Id, endpoint, $"keine Antwort innerhalb von {client.Timeout.TotalSeconds:0} s.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new FroniusException(
                    system.Id,
                    endpoint,
                    $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}",
                    statusCode: response.StatusCode);
            }
            // Antworten sind klein (< 5 KB, Archiv < 100 KB): puffern, damit die Response hier freigegeben werden kann.
            return new MemoryStream(await response.Content.ReadAsByteArrayAsync(ct), writable: false);
        }
    }
}
