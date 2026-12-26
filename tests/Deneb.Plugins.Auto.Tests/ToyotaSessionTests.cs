using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.Logging.Abstractions;

namespace Deneb.Plugins.Auto.Tests;

/// <summary>
/// Anmeldung gegen einen nachgebildeten Anmeldedienst: ForgeRock-Dialog, OAuth-Code, Token, Erneuerung, Fahrzeugliste.
/// </summary>
public sealed class ToyotaSessionTests : IDisposable
{
    private const string Password = "geheim-123";
    private readonly CancellationToken _ct = CancellationToken.None;
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeLoginServer _server = new();
    private ToyotaSession? _session;

    private static ToyotaApiOptions Options(Action<ToyotaApiOptions>? configure = null)
    {
        var o = new ToyotaApiOptions
        {
            Username = "user@example.test",
            Password = Password,
            ApiKey = "test-key",
            BaseUrl = new Uri("https://api.example.test"),
            LoginUrl = new Uri("https://login.example.test"),
        };
        configure?.Invoke(o);
        return o;
    }

    private readonly TestOptionsMonitor<ToyotaApiOptions> _options = new(new ToyotaApiOptions());

    private ToyotaSession Session(ToyotaApiOptions? options = null)
    {
        _options.CurrentValue = options ?? Options();
        return _session = new ToyotaSession(_server.Http, _options, _time, NullLogger<ToyotaSession>.Instance);
    }

    public void Dispose() => _session?.Dispose();

    [Fact]
    public async Task Logs_in_and_selects_the_first_vehicle()
    {
        var info = await Session().GetAsync(_ct);

        Assert.Equal(new ToyotaSessionInfo("at-1", "uuid-42", "VIN-A"), info);
        Assert.Equal(["authenticate", "authenticate", "authorize", "token", "vehicles"], _server.Steps);

        var requests = _server.Http.Requests;
        Assert.Equal("{}", requests[0].Body);
        Assert.Contains("\"value\":\"user@example.test\"", requests[1].Body);
        Assert.Contains($"\"value\":\"{Password}\"", requests[1].Body);
        // Session-Cookie des Anmeldedienstes und tokenId gehen an authorize
        Assert.Contains("amlbcookie=01", requests[2].Headers["Cookie"]);
        Assert.Contains("iPlanetDirectoryPro=tok-1", requests[2].Headers["Cookie"]);
        Assert.Equal("Basic b25lYXBwOm9uZWFwcA==", requests[3].Headers["Authorization"]);
        Assert.Contains("grant_type=authorization_code", requests[3].Body);
        Assert.Contains("code=code-7", requests[3].Body);
        Assert.Equal("Bearer at-1", requests[4].Headers["Authorization"]);
        Assert.Equal("uuid-42", requests[4].Headers["x-guid"]);
        Assert.False(requests[4].Headers.ContainsKey("vin"));
    }

    [Fact]
    public async Task Reuses_the_session_until_shortly_before_expiry_then_refreshes()
    {
        var session = Session();
        await session.GetAsync(_ct);
        _time.Now += TimeSpan.FromMinutes(58);
        await session.GetAsync(_ct);
        Assert.Equal(5, _server.Steps.Count);

        _time.Now += TimeSpan.FromMinutes(1.5); // < 60 s vor Ablauf (Token gilt 3600 s)
        var info = await session.GetAsync(_ct);

        Assert.Equal(["token"], _server.Steps.Skip(5));
        Assert.Contains("grant_type=refresh_token", _server.Http.Requests[^1].Body);
        Assert.Contains("refresh_token=rt-1", _server.Http.Requests[^1].Body);
        Assert.Equal(new ToyotaSessionInfo("at-2", "uuid-42", "VIN-A"), info);
    }

    [Fact]
    public async Task Invalidated_token_is_refreshed_and_failed_refresh_logs_in_again()
    {
        var session = Session();
        var first = await session.GetAsync(_ct);
        _server.RefreshFails = true;

        session.Invalidate(first);
        var info = await session.GetAsync(_ct);

        Assert.Equal(["token", "authenticate", "authenticate", "authorize", "token"], _server.Steps.Skip(5));
        Assert.Equal("at-2", info.AccessToken);
    }

    [Fact]
    public async Task Configured_vin_skips_the_vehicle_list()
    {
        var info = await Session(Options(o => o.Vin = "VIN-B")).GetAsync(_ct);

        Assert.Equal("VIN-B", info.Vin);
        Assert.DoesNotContain("vehicles", _server.Steps);
    }

    [Fact]
    public async Task Parallel_requests_share_one_login()
    {
        var session = Session();

        var infos = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => session.GetAsync(_ct)));

        Assert.All(infos, i => Assert.Equal("at-1", i.AccessToken));
        Assert.Single(_server.Steps, s => s == "authorize");
    }

    [Fact]
    public async Task Rejected_login_is_not_retried_for_a_while()
    {
        _server.RejectPassword = true;
        var session = Session();

        var ex = await Assert.ThrowsAsync<ToyotaSessionException>(() => session.GetAsync(_ct));
        Assert.True(ex.Rejected);
        Assert.Contains("Benutzername oder Passwort", ex.Message);
        Assert.DoesNotContain(Password, ex.Message);
        Assert.DoesNotContain("user@example.test", ex.Message);

        _time.Now += TimeSpan.FromMinutes(9);
        await Assert.ThrowsAsync<ToyotaSessionException>(() => session.GetAsync(_ct));
        Assert.Equal(2, _server.Steps.Count);

        _server.RejectPassword = false;
        _time.Now += TimeSpan.FromMinutes(2);
        Assert.Equal("at-1", (await session.GetAsync(_ct)).AccessToken);
    }

    [Fact]
    public async Task New_credentials_end_the_pause_and_replace_the_session()
    {
        _server.RejectPassword = true;
        var session = Session();
        await Assert.ThrowsAsync<ToyotaSessionException>(() => session.GetAsync(_ct));

        // In den Einstellungen korrigiert: sofort neu anmelden, nicht erst nach LoginRetryDelay.
        _server.RejectPassword = false;
        _options.CurrentValue = Options(o => o.Password = "korrigiert");
        Assert.Equal("at-1", (await session.GetAsync(_ct)).AccessToken);
        Assert.Contains("\"value\":\"korrigiert\"", _server.Http.Requests[^4].Body);

        // Gleiche Werte: Sitzung bleibt; anderes Konto: neue Anmeldung und neues Fahrzeug.
        var steps = _server.Steps.Count;
        await session.GetAsync(_ct);
        Assert.Equal(steps, _server.Steps.Count);

        _options.CurrentValue = Options(o => o.Username = "other@example.test");
        await session.GetAsync(_ct);
        Assert.Equal(["authenticate", "authenticate", "authorize", "token", "vehicles"], _server.Steps.Skip(steps));
    }

    [Fact]
    public async Task Unknown_user_is_reported()
    {
        _server.UnknownUser = true;

        var ex = await Assert.ThrowsAsync<ToyotaSessionException>(() => Session().GetAsync(_ct));

        Assert.Contains("Benutzer nicht gefunden", ex.Message);
    }

    [Fact]
    public async Task Missing_credentials_fail_without_request()
    {
        var ex = await Assert.ThrowsAsync<ToyotaSessionException>(() =>
            Session(Options(o => { o.Password = null; o.ApiKey = ""; })).GetAsync(_ct));

        Assert.Contains("Toyota:Password, Toyota:ApiKey", ex.Message);
        Assert.Empty(_server.Steps);
    }

    [Fact]
    public async Task Network_errors_are_retried_after_a_minute()
    {
        _server.Offline = true;
        var session = Session();

        var ex = await Assert.ThrowsAsync<ToyotaSessionException>(() => session.GetAsync(_ct));
        Assert.False(ex.Rejected);
        Assert.Contains("login.example.test nicht erreichbar", ex.Message);

        _server.Offline = false;
        _time.Now += TimeSpan.FromSeconds(61);
        Assert.Equal("at-1", (await session.GetAsync(_ct)).AccessToken);
    }

    [Fact]
    public async Task Account_without_vehicle_is_an_error()
    {
        _server.Vehicles = "[]";

        var ex = await Assert.ThrowsAsync<ToyotaSessionException>(() => Session().GetAsync(_ct));

        Assert.Contains("Kein Fahrzeug", ex.Message);
    }

    [Fact]
    public void Reads_claims_from_jwt_and_values_from_redirects()
    {
        Assert.Equal("uuid-42", ToyotaSession.ReadJwtClaim(FakeLoginServer.IdToken("uuid-42"), "uuid"));
        Assert.Null(ToyotaSession.ReadJwtClaim("kein-jwt", "uuid"));
        Assert.Equal("a b", ToyotaSession.QueryValue("com.toyota.oneapp:/oauth2Callback?code=a+b&iss=x", "code"));
        Assert.Null(ToyotaSession.QueryValue("com.toyota.oneapp:/oauth2Callback", "code"));
    }

    /// <summary>Nachbildung von Anmeldedienst und Fahrzeugliste; merkt sich die Schritte.</summary>
    private sealed class FakeLoginServer
    {
        private int _tokens;

        public FakeLoginServer() => Http = new StubHttp(Respond);

        public StubHttp Http { get; }

        public List<string> Steps { get; } = [];

        public bool RejectPassword { get; set; }

        public bool UnknownUser { get; set; }

        public bool RefreshFails { get; set; }

        public bool Offline { get; set; }

        public string Vehicles { get; set; } = """[{"vin":"VIN-A","nickName":"Auto"},{"vin":"VIN-B"}]""";

        public static string IdToken(string uuid)
        {
            static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return $"{B64("""{"alg":"none"}""")}.{B64($$"""{"uuid":"{{uuid}}","sub":"x"}""")}.sig";
        }

        private HttpResponseMessage Respond(HttpRequestMessage request)
        {
            if (Offline)
            {
                throw new HttpRequestException("offline", null, HttpStatusCode.ServiceUnavailable);
            }
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/authenticate", StringComparison.Ordinal))
            {
                Steps.Add("authenticate");
                var body = JsonNode.Parse(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult())!.AsObject();
                if (!body.ContainsKey("callbacks"))
                {
                    var callbacks = UnknownUser
                        ? """[{"type":"TextOutputCallback","output":[{"name":"message","value":"User Not Found"}]}]"""
                        : """
                          [{"type":"NameCallback","output":[{"name":"prompt","value":"User Name"}],"input":[{"name":"IDToken1","value":""}]},
                           {"type":"PasswordCallback","output":[{"name":"prompt","value":"Password"}],"input":[{"name":"IDToken2","value":""}]}]
                          """;
                    var first = Json($$"""{"authId":"a1","callbacks":{{callbacks}}}""");
                    first.Headers.Add("Set-Cookie", "amlbcookie=01; Path=/");
                    return first;
                }
                return RejectPassword
                    ? Json("""{"code":401,"reason":"Unauthorized","message":"Login failure"}""", HttpStatusCode.Unauthorized)
                    : Json("""{"tokenId":"tok-1","successUrl":"/"}""");
            }
            if (path.EndsWith("/authorize", StringComparison.Ordinal))
            {
                Steps.Add("authorize");
                var redirect = new HttpResponseMessage(HttpStatusCode.Found);
                redirect.Headers.TryAddWithoutValidation("Location", "com.toyota.oneapp:/oauth2Callback?code=code-7&iss=x&client_id=oneapp");
                return redirect;
            }
            if (path.EndsWith("/access_token", StringComparison.Ordinal))
            {
                Steps.Add("token");
                var form = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                if (RefreshFails && form.Contains("grant_type=refresh_token", StringComparison.Ordinal))
                {
                    return Json("""{"error":"invalid_grant"}""", HttpStatusCode.BadRequest);
                }
                _tokens++;
                return Json($$"""
                    {"access_token":"at-{{_tokens}}","refresh_token":"rt-{{_tokens}}","expires_in":3600,
                     "id_token":"{{IdToken("uuid-42")}}","token_type":"Bearer"}
                    """);
            }
            if (path == "/v2/vehicle/guid")
            {
                Steps.Add("vehicles");
                return Json($$"""{"status":{"messages":[]},"payload":{{Vehicles}}}""");
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
