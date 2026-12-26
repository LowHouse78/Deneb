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
        var path = options.CurrentValue.Paths.For(endpoint);
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ToyotaApiException(endpoint, $"Pfad ist nicht konfiguriert ({ToyotaApiOptions.SectionName}:Paths:{endpoint}).");
        }
        using var response = await SendAsync(endpoint, HttpMethod.Get, path, ct);
        // Antworten sind klein (< 20 KB): puffern, damit die Response hier freigegeben werden kann.
        return new MemoryStream(await response.Content.ReadAsByteArrayAsync(ct), writable: false);
    }

    public override async Task<bool> RequestElectricStatusAsync(CancellationToken ct)
    {
        if (options.CurrentValue.Paths.ElectricStatusRequest is not { } path || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }
        using var response = await SendAsync(ToyotaEndpoint.ElectricStatus, HttpMethod.Post, path, ct);
        return true;
    }

    /// <summary>Sendet eine angemeldete Anfrage; bei abgelaufenem Token einmal mit einem neuen. Andere Fehler werfen.</summary>
    private async Task<HttpResponseMessage> SendAsync(ToyotaEndpoint endpoint, HttpMethod method, string path, CancellationToken ct)
    {
        var current = options.CurrentValue;
        if (current.BaseUrl is null)
        {
            throw new ToyotaApiException(endpoint, $"{ToyotaApiOptions.SectionName}:BaseUrl ist nicht konfiguriert.");
        }

        // Basis darf selbst einen Pfad haben ("https://host/api"); daher nicht new Uri(base, "/v1/…").
        var uri = new Uri(current.BaseUrl.ToString().TrimEnd('/') + "/" + path.TrimStart('/'));

        var info = await GetSessionAsync(endpoint, ct);
        var response = await SendOnceAsync(endpoint, method, uri, current, info, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            // Token abgelaufen oder widerrufen: einmal erneuern und wiederholen.
            response.Dispose();
            session.Invalidate(info);
            info = await GetSessionAsync(endpoint, ct);
            response = await SendOnceAsync(endpoint, method, uri, current, info, ct);
        }

        if (!response.IsSuccessStatusCode)
        {
            using (response)
            {
                throw new ToyotaApiException(
                    endpoint,
                    $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}",
                    statusCode: response.StatusCode);
            }
        }
        return response;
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

    private async Task<HttpResponseMessage> SendOnceAsync(
        ToyotaEndpoint endpoint, HttpMethod method, Uri uri, ToyotaApiOptions current, ToyotaSessionInfo info, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, uri);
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
