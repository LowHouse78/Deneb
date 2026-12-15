using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Toyota;

/// <summary>
/// HTTP-Zugriff auf die Toyota-Cloud. Basisadresse, Pfade und Header kommen aus <see cref="ToyotaApiOptions"/>.
/// </summary>
/// <remarks>
/// Noch offen (CLAUDE.md, Abschnitt 6): Basisadresse, Anmeldung mit Token-Erneuerung, nötige Header und
/// der Pfad des Vehicle-Status. Bis dahin werden die Header unverändert aus der Konfiguration gesendet.
/// </remarks>
public sealed class ToyotaApiClient(IHttpClientFactory httpClientFactory, IOptionsMonitor<ToyotaApiOptions> options)
    : ToyotaApiClientBase
{
    public const string HttpClientName = "Toyota";

    protected override async Task<Stream> OpenAsync(ToyotaEndpoint endpoint, CancellationToken ct)
    {
        var current = options.CurrentValue;
        var section = ToyotaApiOptions.SectionName;
        if (current.BaseUrl is null)
        {
            throw new ToyotaApiException(endpoint, $"{section}:BaseUrl ist nicht konfiguriert.");
        }
        var path = current.Paths.For(endpoint);
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ToyotaApiException(endpoint, $"Pfad ist nicht konfiguriert ({section}:Paths:{endpoint}).");
        }

        // Basis darf selbst einen Pfad haben ("https://host/api"); daher nicht new Uri(base, "/v1/…").
        var uri = new Uri(current.BaseUrl.ToString().TrimEnd('/') + "/" + path.TrimStart('/'));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        foreach (var (name, value) in current.Headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ToyotaApiException(endpoint, $"nicht erreichbar ({ex.HttpRequestError}).", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ToyotaApiException(endpoint, $"keine Antwort innerhalb von {client.Timeout.TotalSeconds:0} s.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new ToyotaApiException(
                    endpoint,
                    $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}",
                    statusCode: response.StatusCode);
            }
            // Antworten sind klein (< 20 KB): puffern, damit die Response hier freigegeben werden kann.
            return new MemoryStream(await response.Content.ReadAsByteArrayAsync(ct), writable: false);
        }
    }
}
