using System.Net;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Toyota;

/// <summary>
/// HTTP-Zugriff auf die Toyota-Cloud (API der MyToyota-App). Anmeldung und Fahrzeugauswahl übernimmt
/// <see cref="IToyotaSession"/>; Basisadresse, Pfade und Zusatz-Header kommen aus <see cref="ToyotaApiOptions"/>.
/// </summary>
public sealed class ToyotaApiClient(
    IHttpClientFactory httpClientFactory,
    IOptionsMonitor<ToyotaApiOptions> options,
    IToyotaSession session)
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

        var info = await GetSessionAsync(endpoint, ct);
        var response = await SendAsync(endpoint, uri, current, info, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            // Token abgelaufen oder widerrufen: einmal erneuern und wiederholen.
            response.Dispose();
            session.Invalidate(info);
            info = await GetSessionAsync(endpoint, ct);
            response = await SendAsync(endpoint, uri, current, info, ct);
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

    private async Task<ToyotaSessionInfo> GetSessionAsync(ToyotaEndpoint endpoint, CancellationToken ct)
    {
        try
        {
            return await session.GetAsync(ct);
        }
        catch (ToyotaSessionException ex)
        {
            throw new ToyotaApiException(endpoint, ex.Message, ex, ex.StatusCode);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        ToyotaEndpoint endpoint, Uri uri, ToyotaApiOptions current, ToyotaSessionInfo info, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        ToyotaHeaders.Apply(request, current, info.AccessToken, info.UserUuid, info.Vin);

        var client = httpClientFactory.CreateClient(HttpClientName);
        try
        {
            return await client.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ToyotaApiException(endpoint, $"nicht erreichbar ({ex.HttpRequestError}).", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ToyotaApiException(endpoint, $"keine Antwort innerhalb von {client.Timeout.TotalSeconds:0} s.", ex);
        }
    }
}
