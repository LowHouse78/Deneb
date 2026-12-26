using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;

namespace Deneb.Host.Tests;

/// <summary><c>/api/starmessenger/v1</c> im echten Host (Vertrag: <c>docs/api/starmessenger-ingest.md</c>).</summary>
public class StarMessengerApiTests
{
    private const string Api = "/api/starmessenger/v1";
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 1, 2, 3];
    private static readonly DateTimeOffset Start = DateTimeOffset.UtcNow.AddMinutes(-3);

    private static TestHost LiveHost() => TestHost.WithDefaultPlugins(new() { ["Astro:Mode"] = "Live" });

    /// <summary>Erzeugt den Schlüssel wie die Einstellungen und schickt ihn ab dann mit.</summary>
    private static async Task<string> AuthorizeAsync(TestHost host)
    {
        var response = await host.Client.PostAsJsonAsync("/api/plugins/astro/credentials/generate", new { key = "Astro:ApiKey" });
        var key = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("value").GetString()!;
        host.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return key;
    }

    private static object Image(DateTimeOffset start, string target = "M 33") => new
    {
        exposureStart = start, exposureEnd = start.AddMinutes(2), targetName = target, filter = "L", duration = 120, hfr = 2.1, stars = 1500,
        rmsTotal = 0.5, kommtSpaeter = "unbekannte Felder stören nicht",
    };

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task Needs_a_key_and_accepts_it_as_typed()
    {
        await using var host = LiveHost();
        async Task<HttpStatusCode> Status(string? key)
        {
            host.Client.DefaultRequestHeaders.Authorization = key is null ? null : new AuthenticationHeaderValue("Bearer", key);
            return (await host.Client.GetAsync($"{Api}/status")).StatusCode;
        }

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Status(null)); // noch kein Schlüssel erzeugt
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Status("")); // leer passt nicht auf „nicht gesetzt“
        var key = await AuthorizeAsync(host);
        Assert.Equal(HttpStatusCode.OK, await Status(key));
        Assert.Equal(HttpStatusCode.OK, await Status(key.Replace("-", "").ToLowerInvariant()));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(null));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(key[..^1]));

        // Ohne Schlüssel wird auch ein ungültiger Inhalt nicht erst gelesen.
        host.Client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.PutAsync($"{Api}/images/{Guid.NewGuid()}", Json("{"))).StatusCode);

        await AuthorizeAsync(host);
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(key)); // ersetzt
    }

    [Fact]
    public async Task Demo_mode_does_not_accept_data()
    {
        await using var host = TestHost.WithDefaultPlugins();
        await AuthorizeAsync(host);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await host.Client.GetAsync($"{Api}/status")).StatusCode);
    }

    [Fact]
    public async Task Received_data_appears_immediately_in_the_detail_view()
    {
        await using var host = LiveHost();
        await AuthorizeAsync(host);
        await using var hub = await host.ConnectHubAsync();
        var updates = 0;
        hub.On<string>("PluginUpdated", id => { if (id == "astro") { Interlocked.Increment(ref updates); } });
        var id = Guid.NewGuid();

        var early = await host.Client.PutAsync($"{Api}/images/{id}/preview", new ByteArrayContent(Jpeg));
        Assert.Equal(HttpStatusCode.NotFound, early.StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await host.Client.PutAsJsonAsync($"{Api}/images/{id}", Image(Start))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.PutAsJsonAsync($"{Api}/images/{id}", Image(Start))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.PutAsync($"{Api}/images/{id}/preview", new ByteArrayContent(Jpeg))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await host.Client.PutAsJsonAsync($"{Api}/messages/{Guid.NewGuid()}", new
        {
            sentAt = Start.AddMinutes(2), imageId = id, triggerKind = "exposures", title = "Bild 1", channels = new[] { "ntfy" },
        })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.PutAsJsonAsync($"{Api}/conditions", new
        {
            conditions = new[] { new { parameter = "HFR", @operator = ">", value = "3.0", channel = "ntfy" } },
        })).StatusCode);

        JsonElement detail = default;
        await Eventually.TrueAsync(async () =>
        {
            detail = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/astro/detail");
            return detail.GetProperty("thresholds").GetProperty("hfrMax").ValueKind == JsonValueKind.Number;
        }, "Refresh nach dem Empfang");
        Assert.Equal("StarMessenger", detail.GetProperty("source").GetString());
        Assert.Equal("M 33", detail.GetProperty("session").GetProperty("target").GetString());
        Assert.True(detail.GetProperty("session").GetProperty("isLive").GetBoolean());
        var frame = Assert.Single(detail.GetProperty("frames").EnumerateArray());
        var message = Assert.Single(detail.GetProperty("messages").EnumerateArray());
        Assert.Equal(frame.GetProperty("id").GetInt32(), message.GetProperty("frameId").GetInt32());
        Assert.True(message.GetProperty("success").GetBoolean());
        Assert.StartsWith("data:image/jpeg;base64,", detail.GetProperty("previewDataUrl").GetString());
        await Eventually.TrueAsync(() => Volatile.Read(ref updates) > 0, "PluginUpdated per SignalR");
    }

    [Fact]
    public async Task Invalid_content_is_rejected_with_the_reason()
    {
        await using var host = LiveHost();
        await AuthorizeAsync(host);
        var image = $"{Api}/images/{Guid.NewGuid()}";
        var message = $"{Api}/messages/{Guid.NewGuid()}";
        async Task<HttpStatusCode> Put(string url, HttpContent content) => (await host.Client.PutAsync(url, content)).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, await Put(image, Json("{")));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(image, Json("null")));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(image, Json("""{ "exposureStart": "2026-12-17T21:30:00", "exposureEnd": "2026-12-17T21:32:00Z" }""")));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, await Put(image, new StringContent("{}", Encoding.UTF8, "text/plain")));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await Put(image, Json(new string(' ', 65 * 1024))));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, await Put($"{image}/preview", Json("<svg/>")));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await Put($"{image}/preview", new ByteArrayContent(new byte[513 * 1024])));
        Assert.Equal(HttpStatusCode.BadRequest, await Put($"{Api}/conditions", Json("""{ "conditions": [null] }""")));
        Assert.Equal(HttpStatusCode.NotFound, await Put($"{Api}/images/17", Json("{}")));

        var response = await host.Client.PutAsync(message, Json("""{ "triggerKind": "mond", "channels": [null], "conditions": [{ "parameter": "HFR" }] }"""));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(
            ["channels", "conditions[0].operator", "conditions[0].value", "sentAt", "title", "triggerKind"],
            errors.EnumerateObject().Select(e => e.Name).Order(StringComparer.Ordinal));
    }
}
