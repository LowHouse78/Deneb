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
            ApiKey = "test-key",
        };
        configure?.Invoke(o);
        return o;
    }

    private static ToyotaApiClient Client(StubHttp http, ToyotaApiOptions? options = null, FakeToyotaSession? session = null) =>
        new(http, new TestOptionsMonitor<ToyotaApiOptions>(options ?? Options()), session ?? new FakeToyotaSession());

    [Fact]
    public async Task Sends_GET_to_base_url_plus_path_with_session_headers()
    {
        var http = StubHttp.Json(Fixtures.Read(ToyotaEndpoint.Telemetry));

        var telemetry = await Client(http).GetTelemetryAsync(_ct);

        var request = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.example.test/base/v3/telemetry", request.Uri.ToString());
        Assert.Equal("Bearer token-1", request.Headers["Authorization"]);
        Assert.Equal("test-key", request.Headers["x-api-key"]);
        Assert.Equal("uuid-1", request.Headers["x-guid"]);
        Assert.Equal("VIN-TEST", request.Headers["vin"]);
        Assert.Equal(ToyotaHeaders.ClientRef("2.26.1", "uuid-1"), request.Headers["x-client-ref"]);
        Assert.Equal(("2.26.1", "Android", "14"), (request.Headers["x-appversion"], request.Headers["x-osname"], request.Headers["x-osversion"]));
        Assert.Equal(("ONEAPP", "T", "EU"), (request.Headers["x-channel"], request.Headers["x-brand"], request.Headers["x-region"]));
        Assert.Equal(491, telemetry.Odometer!.Value);
    }

    [Fact]
    public async Task Request_to_the_vehicle_is_a_POST_without_body()
    {
        var http = StubHttp.Json("{}");

        Assert.True(await Client(http).RequestElectricStatusAsync(_ct));

        var request = Assert.Single(http.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.example.test/base/v2/remote/electric/realtime-status", request.Uri.ToString());
        Assert.Equal(("Bearer token-1", "VIN-TEST"), (request.Headers["Authorization"], request.Headers["vin"]));
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Rejected_request_to_the_vehicle_throws_and_an_empty_path_turns_it_off()
    {
        var http = StubHttp.Json("{}", HttpStatusCode.Forbidden);

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => Client(http).RequestElectricStatusAsync(_ct));
        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);

        Assert.False(await Client(http, Options(o => o.Paths.ElectricStatusRequest = "")).RequestElectricStatusAsync(_ct));
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task Configured_headers_override_the_defaults()
    {
        var http = StubHttp.Json(Fixtures.Read(ToyotaEndpoint.Telemetry));

        await Client(http, Options(o => o.Headers["x-appversion"] = "9.9.9")).GetTelemetryAsync(_ct);

        Assert.Equal("9.9.9", Assert.Single(http.Requests).Headers["x-appversion"]);
    }

    [Fact]
    public async Task Rejected_token_is_renewed_once()
    {
        var calls = 0;
        var http = new StubHttp(_ => ++calls == 1
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Fixtures.Read(ToyotaEndpoint.Telemetry)) });
        var session = new FakeToyotaSession();

        await Client(http, session: session).GetTelemetryAsync(_ct);

        Assert.Equal(["Bearer token-1", "Bearer token-2"], http.Requests.Select(r => r.Headers["Authorization"]));
        Assert.Equal("token-1", Assert.Single(session.Invalidated).AccessToken);
    }

    [Fact]
    public async Task Failed_login_becomes_ToyotaApiException_without_request()
    {
        var http = StubHttp.Json("{}");
        var session = new FakeToyotaSession { Error = new ToyotaSessionException("Anmeldung abgelehnt (HTTP 401)", statusCode: HttpStatusCode.Unauthorized) };

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => Client(http, session: session).GetLocationAsync(_ct));

        Assert.Equal("Toyota-API Location: Anmeldung abgelehnt (HTTP 401)", ex.Message);
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Empty(http.Requests);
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
        Assert.Equal(2, http.Requests.Count); // ein neuer Versuch mit erneuertem Token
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
    public async Task Missing_base_url_or_path_fails_without_login_or_request()
    {
        var http = StubHttp.Json("{}");
        var session = new FakeToyotaSession();

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() =>
            Client(http, Options(o => o.BaseUrl = null), session).GetTelemetryAsync(_ct));
        var ex2 = await Assert.ThrowsAsync<ToyotaApiException>(() =>
            Client(http, Options(o => o.Paths.VehicleStatus = null), session).GetVehicleStatusAsync(_ct));

        Assert.Contains("Toyota:BaseUrl", ex.Message);
        Assert.Contains("Toyota:Paths:VehicleStatus", ex2.Message);
        Assert.Empty(http.Requests);
        Assert.Equal(0, session.Calls);
    }

    [Fact]
    public async Task Vehicle_status_uses_the_path_of_the_app()
    {
        var http = StubHttp.Json(Fixtures.Read(ToyotaEndpoint.VehicleStatus));

        var status = await Client(http).GetVehicleStatusAsync(_ct);

        Assert.Equal("ok", status.OverallStatus);
        Assert.EndsWith("/v1/vehicle/status", Assert.Single(http.Requests).Uri.ToString());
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
