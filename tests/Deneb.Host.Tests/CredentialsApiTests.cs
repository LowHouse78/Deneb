using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Deneb.Host.Plugins;
using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Auto.Toyota;
using Deneb.Plugins.Pv.Fronius;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Deneb.Host.Tests;

/// <summary>
/// <c>/api/plugins/{id}/credentials</c> im echten Host (Toyota und Fronius im Fake-Modus, es wird nie angemeldet).
/// Auf dem Entwicklungsrechner können user-secrets Werte liefern – Tests prüfen daher für nicht gespeicherte Felder
/// nur, dass sie nicht als gespeichert gelten.
/// </summary>
public class CredentialsApiTests
{
    private const string Password = "Geheim 123!";
    private const string ApiKey = "key-0815";

    private static async Task<JsonElement[]> Fields(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return [.. body.GetProperty("fields").EnumerateArray()];
    }

    private static string Str(JsonElement e, string name) => e.GetProperty(name).GetString() ?? "";

    private static Task<HttpResponseMessage> Put(TestHost host, string id, object values) =>
        host.Client.PutAsJsonAsync($"/api/plugins/{id}/credentials", new { values });

    [Fact]
    public async Task Lists_the_toyota_fields_but_never_their_secrets()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var fields = await Fields(await host.Client.GetAsync("/api/plugins/auto/credentials"));

        Assert.Equal(["Toyota:Username", "Toyota:Password", "Toyota:ApiKey"], fields.Select(f => Str(f, "key")));
        Assert.Equal(["Identifier", "Secret", "Secret"], fields.Select(f => Str(f, "kind")));
        Assert.Equal(["Benutzername", "Passwort", "API-Schlüssel"], fields.Select(f => Str(f, "label")));
        Assert.All(fields, f => Assert.NotEqual("Stored", Str(f, "source")));
        Assert.All(fields.Skip(1), f => Assert.Equal(JsonValueKind.Null, f.GetProperty("display").ValueKind));
    }

    [Fact]
    public async Task Saves_toyota_credentials_encrypted_and_only_reports_them_masked()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var response = await Put(host, "auto", new Dictionary<string, string>
        {
            ["Toyota:Username"] = "  max.mustermann@example.com ",
            ["Toyota:Password"] = Password,
            ["Toyota:ApiKey"] = ApiKey,
        });
        var body = await response.Content.ReadAsStringAsync();
        var fields = await Fields(response);

        Assert.All(fields, f => Assert.Equal("Stored", Str(f, "source")));
        Assert.Equal("ma•••@example.com", Str(fields[0], "display"));
        Assert.DoesNotContain(Password, body);
        Assert.DoesNotContain(ApiKey, body);
        Assert.DoesNotContain("mustermann", body);

        // Das Plugin bekommt die Werte ohne Neustart; Kennungen ohne Leerzeichen am Rand, Geheimnisse unverändert.
        var toyota = host.Factory.Services.GetRequiredService<IOptionsMonitor<ToyotaApiOptions>>().CurrentValue;
        Assert.Equal("max.mustermann@example.com", toyota.Username);
        Assert.Equal(Password, toyota.Password);
        Assert.Equal(ApiKey, toyota.ApiKey);

        var file = await File.ReadAllBytesAsync(Path.Combine(host.DataDir, "settings.dat"));
        Assert.DoesNotContain(Password, Encoding.UTF8.GetString(file));

        // Leerer Wert entfernt den gespeicherten (dann gilt wieder die Konfiguration); fehlende Felder bleiben.
        fields = await Fields(await Put(host, "auto", new Dictionary<string, string> { ["Toyota:Password"] = "" }));
        Assert.Equal(["Stored", "Stored"], new[] { fields[0], fields[2] }.Select(f => Str(f, "source")));
        Assert.NotEqual("Stored", Str(fields[1], "source"));
    }

    [Fact]
    public async Task Rejects_unknown_fields_and_invalid_values_without_saving_anything()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var response = await Put(host, "auto", new Dictionary<string, string>
        {
            ["Toyota:Password"] = Password,
            ["Toyota:ApiKey"] = "zeile1\r\nx-evil: 1",
            ["Toyota:BaseUrl"] = "https://example.test",
            ["Toyota:Username"] = "   ",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(
            ["Toyota:ApiKey", "Toyota:BaseUrl", "Toyota:Username"],
            errors.EnumerateObject().Select(e => e.Name).Order());
        Assert.DoesNotContain(Password, await response.Content.ReadAsStringAsync());

        var fields = await Fields(await host.Client.GetAsync("/api/plugins/auto/credentials"));
        Assert.All(fields, f => Assert.NotEqual("Stored", Str(f, "source")));

        var pv = await Put(host, "pv", new Dictionary<string, string> { ["Fronius:Systems:0:BaseUrl"] = "ftp://192.0.2.5" });
        Assert.Equal(HttpStatusCode.BadRequest, pv.StatusCode);
    }

    [Fact]
    public async Task Shows_and_changes_the_addresses_of_the_fronius_systems()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var all = await Fields(await host.Client.GetAsync("/api/plugins/pv/credentials"));
        Assert.Equal(
            ["Fronius:Systems:0:BaseUrl", "Fronius:Systems:1:BaseUrl", "Wattpilot:Address", "Wattpilot:Password"],
            all.Select(f => Str(f, "key")));
        Assert.All(all[2..], f => Assert.Equal(("Missing", false), (Str(f, "source"), f.GetProperty("required").GetBoolean())));
        var fields = all[..2];
        Assert.All(fields, f => Assert.Equal("Address", Str(f, "kind")));
        Assert.All(fields, f => Assert.Equal("Configuration", Str(f, "source")));
        Assert.All(fields, f => Assert.StartsWith("http://", Str(f, "display")));

        fields = await Fields(await Put(host, "pv", new Dictionary<string, string> { ["Fronius:Systems:0:BaseUrl"] = "http://192.0.2.50" }));

        Assert.Equal("Stored", Str(fields[0], "source"));
        Assert.Equal("http://192.0.2.50", Str(fields[0], "display"));
        Assert.Equal("Configuration", Str(fields[1], "source"));
        var fronius = host.Factory.Services.GetRequiredService<IOptionsMonitor<FroniusOptions>>().CurrentValue;
        Assert.Equal(new Uri("http://192.0.2.50"), fronius.Systems[0].BaseUrl);
        Assert.Equal("wr2", fronius.Systems[1].Id);
    }

    [Fact]
    public async Task Plugins_without_credentials_have_no_fields_and_unknown_plugins_are_404()
    {
        await using var host = TestHost.WithPlugins(new TestPlugin("ohne"));

        Assert.Empty(await Fields(await host.Client.GetAsync("/api/plugins/ohne/credentials")));
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/plugins/gibts-nicht/credentials")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Put(host, "gibts-nicht", new Dictionary<string, string>())).StatusCode);
    }

    [Fact]
    public async Task Accepts_only_json_so_foreign_pages_cannot_post_a_form()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var form = new StringContent("values%5BToyota%3APassword%5D=x", Encoding.UTF8, "application/x-www-form-urlencoded");
        var response = await host.Client.PutAsync("/api/plugins/auto/credentials", form);

        // Der Endpunkt passt nur zu JSON; ein Formular landet bei „unbekannter API-Pfad“ (404).
        Assert.False(response.IsSuccessStatusCode);
        var fields = await Fields(await host.Client.GetAsync("/api/plugins/auto/credentials"));
        Assert.NotEqual("Stored", Str(fields[1], "source"));
    }

    [Fact]
    public async Task Generates_a_key_shows_it_once_and_replaces_the_previous_one()
    {
        await using var host = TestHost.WithDefaultPlugins();
        const string Url = "/api/plugins/astro/credentials";
        Task<HttpResponseMessage> Generate(string key) => host.Client.PostAsJsonAsync($"{Url}/generate", new { key });

        var response = await Generate("Astro:ApiKey");
        Assert.True(response.Headers.CacheControl!.NoStore);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var key = Str(body, "value");
        Assert.Matches("^([0-9A-HJKMNP-TV-Z]{5}-){4}[0-9A-HJKMNP-TV-Z]{5}$", key);
        Assert.Equal("Stored", Str(body.GetProperty("fields")[0], "source"));

        var later = await host.Client.GetAsync(Url);
        Assert.DoesNotContain(key, await later.Content.ReadAsStringAsync());
        var field = Assert.Single(await Fields(later));
        Assert.Equal(("Generated", "Stored", JsonValueKind.Null), (Str(field, "kind"), Str(field, "source"), field.GetProperty("display").ValueKind));

        var next = await (await Generate("Astro:ApiKey")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(key, Str(next, "value"));

        // Nicht frei wählbar, nur für erzeugte Felder, nur als JSON; entfernen geht.
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(host, "astro", new Dictionary<string, string> { ["Astro:ApiKey"] = "1234" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Generate("Astro:Mode")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await host.Client.PostAsJsonAsync("/api/plugins/auto/credentials/generate", new { key = "Toyota:Password" })).StatusCode);
        var form = new StringContent("key=Astro%3AApiKey", Encoding.UTF8, "application/x-www-form-urlencoded");
        Assert.False((await host.Client.PostAsync($"{Url}/generate", form)).IsSuccessStatusCode);
        field = Assert.Single(await Fields(await Put(host, "astro", new Dictionary<string, string> { ["Astro:ApiKey"] = "" })));
        Assert.Equal("Missing", Str(field, "source"));
    }

    [Theory]
    [InlineData("max.mustermann@example.com", "ma•••@example.com")]
    [InlineData("anna@example.com", "•••@example.com")]
    [InlineData("toyota-user", "to•••")]
    [InlineData("abc", "•••")]
    public void Masks_identifiers(string value, string expected) =>
        Assert.Equal(expected, CredentialEndpoints.MaskIdentifier(value));

    [Theory]
    [InlineData("http://192.168.178.20", true)]
    [InlineData("https://datamanager.local/", true)]
    [InlineData("192.168.178.20", false)]
    [InlineData("http://user:pw@192.168.178.20", false)]
    [InlineData("http://192.168.178.20/?x=1", false)]
    public void Accepts_only_plain_http_addresses(string value, bool valid)
    {
        var field = new CredentialField("Fronius:Systems:0:BaseUrl", "Hybrid", CredentialKind.Address);
        Assert.Equal(valid, CredentialEndpoints.Validate(field, value) is null);
    }
}
