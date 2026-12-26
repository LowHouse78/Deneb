using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto.Toyota;

/// <summary>Angemeldete Sitzung: Zugriffstoken, Benutzer-UUID (Header <c>x-guid</c>) und Fahrzeug.</summary>
public sealed record ToyotaSessionInfo(string AccessToken, string UserUuid, string Vin);

/// <summary>Anmeldung bei Toyota und Auswahl des Fahrzeugs; von allen Abrufen gemeinsam genutzt.</summary>
public interface IToyotaSession
{
    /// <summary>Gültige Sitzung; meldet sich bei Bedarf an oder erneuert das Token.</summary>
    /// <exception cref="ToyotaSessionException">Anmeldung oder Fahrzeugsuche fehlgeschlagen.</exception>
    Task<ToyotaSessionInfo> GetAsync(CancellationToken ct);

    /// <summary>Die API hat das Token abgelehnt (HTTP 401): beim nächsten <see cref="GetAsync"/> erneuern.</summary>
    void Invalidate(ToyotaSessionInfo session);
}

/// <summary>Anmeldung oder Fahrzeugsuche fehlgeschlagen. Die Meldung enthält nie Antwortinhalte oder Zugangsdaten.</summary>
public sealed class ToyotaSessionException(
    string message,
    Exception? innerException = null,
    HttpStatusCode? statusCode = null,
    bool rejected = false)
    : Exception(message, innerException)
{
    public HttpStatusCode? StatusCode { get; } = statusCode;

    /// <summary>Toyota hat die Zugangsdaten abgelehnt oder sie fehlen: nicht gleich wieder versuchen.</summary>
    public bool Rejected { get; } = rejected;
}

/// <summary>Header, die die API bei jeder Anfrage erwartet (wie die MyToyota-App).</summary>
internal static class ToyotaHeaders
{
    public static void Apply(HttpRequestMessage request, ToyotaApiOptions o, string accessToken, string userUuid, string? vin)
    {
        var h = request.Headers;
        h.TryAddWithoutValidation("x-api-key", o.ApiKey);
        h.TryAddWithoutValidation("API_KEY", o.ApiKey);
        h.TryAddWithoutValidation("x-guid", userUuid);
        h.TryAddWithoutValidation("guid", userUuid);
        h.TryAddWithoutValidation("x-client-ref", ClientRef(o.AppVersion, userUuid));
        h.TryAddWithoutValidation("x-correlationid", Guid.NewGuid().ToString());
        h.TryAddWithoutValidation("x-appversion", o.AppVersion);
        h.TryAddWithoutValidation("x-osname", o.OsName);
        h.TryAddWithoutValidation("x-osversion", o.OsVersion);
        h.TryAddWithoutValidation("x-channel", "ONEAPP");
        h.TryAddWithoutValidation("x-brand", o.Brand);
        h.TryAddWithoutValidation("x-region", o.Region);
        h.TryAddWithoutValidation("x-user-region", o.Region);
        h.TryAddWithoutValidation("User-Agent", "okhttp/4.10.0");
        if (o.Brand == "L")
        {
            h.TryAddWithoutValidation("x-appbrand", o.Brand);
            h.TryAddWithoutValidation("brand", o.Brand);
        }
        if (vin is not null)
        {
            h.TryAddWithoutValidation("vin", vin);
        }
        h.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        foreach (var (name, value) in o.Headers)
        {
            h.Remove(name);
            h.TryAddWithoutValidation(name, value);
        }
    }

    /// <summary>HMAC-SHA256 der Benutzer-UUID mit der App-Version als Schlüssel, hex.</summary>
    internal static string ClientRef(string appVersion, string userUuid) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(appVersion), Encoding.UTF8.GetBytes(userUuid)));
}

/// <summary>
/// Anmeldung am Toyota-Konto (ForgeRock-Dialog → OAuth-Code → Token) mit Erneuerung über das Refresh-Token,
/// danach Auswahl des Fahrzeugs. Ablauf wie im Open-Source-Projekt pytoyoda.
/// </summary>
/// <remarks>
/// Thread-sicher: Parallele Abrufe warten auf eine einzige Anmeldung. Nach einer abgelehnten Anmeldung wird
/// <see cref="ToyotaApiOptions.LoginRetryDelay"/> lang nicht erneut versucht, damit das Konto nicht gesperrt wird.
/// </remarks>
public sealed partial class ToyotaSession(
    IHttpClientFactory httpClientFactory,
    IOptionsMonitor<ToyotaApiOptions> options,
    TimeProvider time,
    ILogger<ToyotaSession> logger) : IToyotaSession, IDisposable
{
    public const string LoginClientName = "ToyotaLogin";

    private const string AuthenticatePath = "/json/realms/root/realms/tme/authenticate?authIndexType=service&authIndexValue=oneapp";
    private const string AuthorizePath = "/oauth2/realms/root/realms/tme/authorize?client_id=oneapp&scope=openid+profile+write"
        + "&response_type=code&redirect_uri=com.toyota.oneapp:/oauth2Callback&code_challenge=plain&code_challenge_method=plain";
    private const string TokenPath = "/oauth2/realms/root/realms/tme/access_token";
    private const string ClientId = "oneapp";
    private const string RedirectUri = "com.toyota.oneapp:/oauth2Callback";
    private const string SessionCookie = "iPlanetDirectoryPro";
    private const int MaxAuthenticateSteps = 10;
    private static readonly string ClientBasicAuth = Convert.ToBase64String("oneapp:oneapp"u8);
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan NetworkRetryDelay = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private Tokens? _tokens;
    private string? _vin;
    private string? _revokedToken;
    private Failure? _failure;
    private Credentials? _credentials;

    private sealed record Tokens(string Access, string Refresh, DateTimeOffset ExpiresAt, string UserUuid);

    private sealed record Failure(DateTimeOffset Until, ToyotaSessionException Error);

    /// <summary>Womit die aktuelle Sitzung angemeldet ist; nur zum Vergleich im Speicher, nie protokolliert.</summary>
    private sealed record Credentials(string? Username, string? Password, string? ApiKey, string? Vin);

    public async Task<ToyotaSessionInfo> GetAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var o = options.CurrentValue;
            var credentials = new Credentials(o.Username, o.Password, o.ApiKey, o.Vin);
            if (_credentials is not null && _credentials != credentials)
            {
                // Neue Zugangsdaten (Einstellungen): alte Sitzung verwerfen und auch eine laufende Pause nach
                // abgelehnter Anmeldung beenden – der Nutzer hat ja gerade etwas korrigiert.
                _tokens = null;
                _vin = null;
                _failure = null;
                LogCredentialsChanged();
            }
            _credentials = credentials;

            var now = time.GetUtcNow();
            if (_failure is { } failure && now < failure.Until)
            {
                var e = failure.Error;
                throw new ToyotaSessionException(e.Message, null, e.StatusCode, e.Rejected);
            }

            try
            {
                _tokens = await EnsureTokensAsync(o, now, ct);
                _vin ??= string.IsNullOrWhiteSpace(o.Vin) ? await FindVinAsync(o, _tokens, ct) : o.Vin.Trim();
                _failure = null;
                return new ToyotaSessionInfo(_tokens.Access, _tokens.UserUuid, _vin);
            }
            catch (ToyotaSessionException ex)
            {
                _failure = new Failure(now + (ex.Rejected ? o.LoginRetryDelay : NetworkRetryDelay), ex);
                LogSessionFailed(ex.Message);
                throw;
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Invalidate(ToyotaSessionInfo session) => Volatile.Write(ref _revokedToken, session.AccessToken);

    public void Dispose() => _lock.Dispose();

    private async Task<Tokens> EnsureTokensAsync(ToyotaApiOptions o, DateTimeOffset now, CancellationToken ct)
    {
        var current = _tokens;
        var revoked = Volatile.Read(ref _revokedToken) == current?.Access;
        if (current is not null && !revoked && now < current.ExpiresAt - RefreshMargin)
        {
            return current;
        }
        if (current is not null)
        {
            try
            {
                var refreshed = await RequestTokensAsync(o, null, new Dictionary<string, string>
                {
                    ["client_id"] = ClientId,
                    ["redirect_uri"] = RedirectUri,
                    ["grant_type"] = "refresh_token",
                    ["code_verifier"] = "plain",
                    ["refresh_token"] = current.Refresh,
                }, ct);
                LogTokenRefreshed(refreshed.ExpiresAt);
                return refreshed;
            }
            catch (ToyotaSessionException ex)
            {
                LogRefreshFailed(ex.Message);
            }
        }
        return await LoginAsync(o, ct);
    }

    private async Task<Tokens> LoginAsync(ToyotaApiOptions o, CancellationToken ct)
    {
        var missing = new[]
        {
            string.IsNullOrWhiteSpace(o.Username) ? "Username" : null,
            string.IsNullOrEmpty(o.Password) ? "Password" : null,
            string.IsNullOrWhiteSpace(o.ApiKey) ? "ApiKey" : null,
        }.OfType<string>().Select(k => $"{ToyotaApiOptions.SectionName}:{k}").ToList();
        if (missing.Count > 0)
        {
            throw new ToyotaSessionException(
                $"Zugangsdaten fehlen ({string.Join(", ", missing)}; setzen mit dotnet user-secrets oder Umgebungsvariablen).",
                rejected: true);
        }

        var cookies = new CookieContainer();
        var tokenId = await AuthenticateAsync(o, cookies, ct);
        var code = await AuthorizeAsync(o, cookies, tokenId, ct);
        var tokens = await RequestTokensAsync(o, cookies, new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["grant_type"] = "authorization_code",
            ["code_verifier"] = "plain",
        }, ct);
        LogLoggedIn(tokens.ExpiresAt);
        return tokens;
    }

    /// <summary>Schritt 1: ForgeRock-Dialog durchlaufen (Benutzername, Passwort), bis eine tokenId kommt.</summary>
    private async Task<string> AuthenticateAsync(ToyotaApiOptions o, CookieContainer cookies, CancellationToken ct)
    {
        var uri = Combine(o.LoginUrl, AuthenticatePath);
        JsonObject data = [];
        var lastStep = "";
        for (var step = 1; step <= MaxAuthenticateSteps; step++)
        {
            if (data["callbacks"] is JsonArray callbacks)
            {
                var seen = new List<string>();
                foreach (var cb in callbacks.OfType<JsonObject>())
                {
                    var type = cb["type"]?.ToString() ?? "?";
                    var prompt = cb["output"] is JsonArray { Count: > 0 } output ? output[0]?["value"]?.ToString() : null;
                    seen.Add(type);
                    if (type == "NameCallback" && prompt == "User Name")
                    {
                        SetInput(cb, o.Username!);
                    }
                    else if (type == "PasswordCallback")
                    {
                        SetInput(cb, o.Password!);
                    }
                    else if (type == "TextOutputCallback" && prompt == "User Not Found")
                    {
                        throw new ToyotaSessionException("Anmeldung abgelehnt: Benutzer nicht gefunden (Toyota:Username prüfen).", rejected: true);
                    }
                }
                lastStep = string.Join(", ", seen);
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, uri)
            {
                Content = new StringContent(data.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            using var response = await SendAsync(LoginClientName, request, cookies, ct);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new ToyotaSessionException(
                    "Anmeldung abgelehnt (HTTP 401) – Benutzername oder Passwort prüfen.", statusCode: response.StatusCode, rejected: true);
            }
            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw Http("Anmeldung", response);
            }

            data = await ReadJsonAsync(response, "Anmeldung", ct);
            if (data["tokenId"]?.ToString() is { Length: > 0 } tokenId)
            {
                return tokenId;
            }
        }

        // Unbekannter Zusatzschritt (z. B. Bestätigungscode): nicht ständig wiederholen.
        throw new ToyotaSessionException(
            $"Anmeldung nach {MaxAuthenticateSteps} Schritten nicht abgeschlossen (zuletzt verlangt: {lastStep}).", rejected: true);
    }

    private static void SetInput(JsonObject callback, string value)
    {
        if (callback["input"] is JsonArray { Count: > 0 } input && input[0] is JsonObject field)
        {
            field["value"] = value;
        }
    }

    /// <summary>Schritt 2: mit der tokenId (Session-Cookie) einen OAuth-Code holen; er steckt im Redirect.</summary>
    private async Task<string> AuthorizeAsync(ToyotaApiOptions o, CookieContainer cookies, string tokenId, CancellationToken ct)
    {
        var uri = Combine(o.LoginUrl, AuthorizePath);
        cookies.Add(new Cookie(SessionCookie, tokenId, "/", uri.Host));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await SendAsync(LoginClientName, request, cookies, ct);
        if (response.StatusCode != HttpStatusCode.Found)
        {
            throw Http("Anmeldung (authorize, erwartet 302)", response);
        }

        var location = response.Headers.NonValidated.TryGetValues("Location", out var values) ? values.ToString() : "";
        if (QueryValue(location, "code") is { Length: > 0 } code)
        {
            return code;
        }
        // error ist ein fester Code der OAuth-Spezifikation („access_denied“), keine Nutzerdaten.
        var error = QueryValue(location, "error") ?? "kein Code im Redirect";
        throw new ToyotaSessionException($"Anmeldung (authorize): {error}.");
    }

    /// <summary>Schritt 3 bzw. Erneuerung: Token am access_token-Endpunkt abholen.</summary>
    private async Task<Tokens> RequestTokensAsync(
        ToyotaApiOptions o, CookieContainer? cookies, Dictionary<string, string> form, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Combine(o.LoginUrl, TokenPath))
        {
            Content = new FormUrlEncodedContent(form),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", ClientBasicAuth);
        using var response = await SendAsync(LoginClientName, request, cookies, ct);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw Http($"Token ({form["grant_type"]})", response);
        }

        var json = await ReadJsonAsync(response, "Token", ct);
        string Require(string name) => json[name]?.ToString() is { Length: > 0 } value
            ? value
            : throw new ToyotaSessionException($"Token-Antwort ohne '{name}'.");

        var expiresIn = int.TryParse(Require("expires_in"), out var seconds) ? seconds : 3600;
        var uuid = ReadJwtClaim(Require("id_token"), "uuid") ?? throw new ToyotaSessionException("id_token ohne 'uuid'.");
        Volatile.Write(ref _revokedToken, null);
        return new Tokens(Require("access_token"), Require("refresh_token"), time.GetUtcNow().AddSeconds(expiresIn), uuid);
    }

    /// <summary>Erstes Fahrzeug des Kontos (oder das einzige); die VIN wird nicht protokolliert.</summary>
    private async Task<string> FindVinAsync(ToyotaApiOptions o, Tokens tokens, CancellationToken ct)
    {
        if (o.BaseUrl is null || string.IsNullOrWhiteSpace(o.Paths.Vehicles))
        {
            throw new ToyotaSessionException("Toyota:Vin ist nicht gesetzt und die Fahrzeugliste nicht konfiguriert (Toyota:BaseUrl, Toyota:Paths:Vehicles).");
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, Combine(o.BaseUrl, o.Paths.Vehicles));
        ToyotaHeaders.Apply(request, o, tokens.Access, tokens.UserUuid, vin: null);
        using var response = await SendAsync(ToyotaApiClient.HttpClientName, request, null, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw Http("Fahrzeugliste", response);
        }

        var json = await ReadJsonAsync(response, "Fahrzeugliste", ct);
        var vins = (json["payload"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Select(v => v["vin"]?.ToString())
            .OfType<string>()
            .Where(v => v.Length > 0)
            .ToList();
        if (vins.Count == 0)
        {
            throw new ToyotaSessionException("Kein Fahrzeug im Toyota-Konto gefunden.");
        }
        LogVehicleSelected(vins.Count);
        return vins[0];
    }

    private async Task<HttpResponseMessage> SendAsync(
        string clientName, HttpRequestMessage request, CookieContainer? cookies, CancellationToken ct)
    {
        var uri = request.RequestUri!;
        if (cookies?.GetCookieHeader(uri) is { Length: > 0 } cookieHeader)
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        }

        var client = httpClientFactory.CreateClient(clientName);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ToyotaSessionException($"{uri.Host} nicht erreichbar ({ex.HttpRequestError}).", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ToyotaSessionException($"{uri.Host}: keine Antwort innerhalb von {client.Timeout.TotalSeconds:0} s.", ex);
        }

        if (cookies is not null && response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            foreach (var value in setCookies)
            {
                try
                {
                    cookies.SetCookies(uri, value);
                }
                catch (CookieException)
                {
                    // Unlesbare Cookies ignorieren; der Ablauf braucht nur die Sitzung des Anmeldedienstes.
                }
            }
        }
        return response;
    }

    private static async Task<JsonObject> ReadJsonAsync(HttpResponseMessage response, string step, CancellationToken ct)
    {
        try
        {
            return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) as JsonObject
                ?? throw new ToyotaSessionException($"{step}: Antwort ist kein JSON-Objekt.");
        }
        catch (JsonException ex)
        {
            throw new ToyotaSessionException($"{step}: Antwort ist kein JSON.", ex);
        }
    }

    private static ToyotaSessionException Http(string step, HttpResponseMessage response) =>
        new($"{step}: HTTP {(int)response.StatusCode} {response.ReasonPhrase}", statusCode: response.StatusCode);

    private static Uri Combine(Uri baseUrl, string path) => new(baseUrl.ToString().TrimEnd('/') + "/" + path.TrimStart('/'));

    /// <summary>Claim aus dem JWT-Payload, ohne Signaturprüfung (wird nur als Header weitergegeben).</summary>
    internal static string? ReadJwtClaim(string jwt, string claim)
    {
        var parts = jwt.Split('.');
        if (parts.Length < 2)
        {
            return null;
        }
        try
        {
            var b64 = parts[1].Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            return (JsonNode.Parse(Convert.FromBase64String(b64)) as JsonObject)?[claim]?.ToString();
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }

    internal static string? QueryValue(string url, string name)
    {
        var q = url.IndexOf('?');
        if (q < 0)
        {
            return null;
        }
        foreach (var pair in url[(q + 1)..].Split('#')[0].Split('&'))
        {
            var kv = pair.Split('=', 2);
            if (kv[0] == name)
            {
                return Uri.UnescapeDataString(kv.Length > 1 ? kv[1].Replace('+', ' ') : "");
            }
        }
        return null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Toyota: Zugangsdaten geändert, neue Anmeldung.")]
    private partial void LogCredentialsChanged();

    [LoggerMessage(Level = LogLevel.Information, Message = "Toyota: angemeldet, Token gültig bis {ExpiresAt:u}.")]
    private partial void LogLoggedIn(DateTimeOffset expiresAt);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Toyota: Token erneuert, gültig bis {ExpiresAt:u}.")]
    private partial void LogTokenRefreshed(DateTimeOffset expiresAt);

    [LoggerMessage(Level = LogLevel.Information, Message = "Toyota: Token-Erneuerung fehlgeschlagen ({Reason}), neue Anmeldung.")]
    private partial void LogRefreshFailed(string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Toyota: {Count} Fahrzeug(e) im Konto, verwendet wird das erste.")]
    private partial void LogVehicleSelected(int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Toyota: {Reason}")]
    private partial void LogSessionFailed(string reason);
}
