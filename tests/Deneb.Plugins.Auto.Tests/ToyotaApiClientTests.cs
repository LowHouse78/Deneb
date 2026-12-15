using System.Net;
using Deneb.Plugins.Auto.Toyota;

namespace Deneb.Plugins.Auto.Tests;

/// <summary>HTTP-Client gegen einen Stub: Adresse, Header, Fehlerbehandlung.</summary>
public class ToyotaApiClientTests
{
    private readonly CancellationToken _ct = CancellationToken.None;

    private static ToyotaApiOptions Options(Action<ToyotaApiOptions>? configure = null)
    {
        var o = new ToyotaApiOptions
        {
            BaseUrl = new Uri("https://api.example.test/base/"),
            Headers = { ["Authorization"] = "Bearer test-token", ["x-api-key"] = "test-key" },
        };
        configure?.Invoke(o);
        return o;
    }

    private static ToyotaApiClient Client(StubHttp http, ToyotaApiOptions? options = null) =>
        new(http, new TestOptionsMonitor<ToyotaApiOptions>(options ?? Options()));

    [Fact]
    public async Task Sends_GET_to_base_url_plus_path_with_configured_headers()
    {
        var http = StubHttp.Json(Fixtures.Read(ToyotaEndpoint.Telemetry));

        var telemetry = await Client(http).GetTelemetryAsync(_ct);

        var request = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.example.test/base/v3/telemetry", request.Uri.ToString());
        Assert.Equal("Bearer test-token", request.Headers["Authorization"]);
        Assert.Equal("test-key", request.Headers["x-api-key"]);
        Assert.Equal(491, telemetry.Odometer!.Value);
    }

    [Theory]
    [InlineData("https://api.example.test", "/v1/location", "https://api.example.test/v1/location")]
    [InlineData("https://api.example.test/", "v1/location", "https://api.example.test/v1/location")]
    [InlineData("https://api.example.test/api", "/v1/location", "https://api.example.test/api/v1/location")]
    public async Task Combines_base_url_and_path(string baseUrl, string path, string expected)
    {
        var http = StubHttp.Json(Fixtures.Read(ToyotaEndpoint.Location));
        var options = Options(o =>
        {
            o.BaseUrl = new Uri(baseUrl);
            o.Paths.Location = path;
        });

        await Client(http, options).GetLocationAsync(_ct);

        Assert.Equal(expected, Assert.Single(http.Requests).Uri.ToString());
    }

    [Fact]
    public async Task Http_error_becomes_ToyotaApiException_with_status_code()
    {
        var http = StubHttp.Json("""{"error":"unauthorized"}""", HttpStatusCode.Unauthorized);

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => Client(http).GetTelemetryAsync(_ct));

        Assert.Equal(ToyotaEndpoint.Telemetry, ex.Endpoint);
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Contains("401", ex.Message);
    }

    [Fact]
    public async Task Network_error_becomes_ToyotaApiException()
    {
        var http = new StubHttp(_ => throw new HttpRequestException("DNS", null, HttpStatusCode.ServiceUnavailable));

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => Client(http).GetLocationAsync(_ct));

        Assert.IsType<HttpRequestException>(ex.InnerException);
        Assert.Null(ex.StatusCode);
    }

    [Fact]
    public async Task Missing_base_url_fails_without_request()
    {
        var http = StubHttp.Json("{}");

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() =>
            Client(http, Options(o => o.BaseUrl = null)).GetTelemetryAsync(_ct));

        Assert.Contains("Toyota:BaseUrl", ex.Message);
        Assert.Empty(http.Requests);
    }

    [Fact]
    public async Task Vehicle_status_path_is_unknown_until_configured()
    {
        var http = StubHttp.Json(Fixtures.Read(ToyotaEndpoint.VehicleStatus));

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => Client(http).GetVehicleStatusAsync(_ct));
        Assert.Contains("Toyota:Paths:VehicleStatus", ex.Message);
        Assert.Empty(http.Requests);

        var status = await Client(http, Options(o => o.Paths.VehicleStatus = "/v1/test/vehicle-status")).GetVehicleStatusAsync(_ct);
        Assert.Equal("ok", status.OverallStatus);
        Assert.EndsWith("/v1/test/vehicle-status", Assert.Single(http.Requests).Uri.ToString());
    }

    [Theory]
    [InlineData("""{"status":"SUCCESS","code":200}""")]
    [InlineData("""{"payload":null}""")]
    public async Task Response_without_payload_is_an_error(string body)
    {
        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => Client(StubHttp.Json(body)).GetTelemetryAsync(_ct));

        Assert.Contains("payload", ex.Message);
    }

    [Fact]
    public async Task Format_error_does_not_leak_response_content()
    {
        var http = StubHttp.Json("""{"payload":{"batteryLevel":"Musterstraße 1"}}""");

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => Client(http).GetTelemetryAsync(_ct));

        Assert.Contains("$.payload.batteryLevel", ex.Message);
        Assert.DoesNotContain("Musterstraße", ex.ToString());
    }
}
