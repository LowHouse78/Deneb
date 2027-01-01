using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;

namespace Deneb.Host.Tests;

/// <summary><c>/api/plugins/{id}/preferences</c>: Anzeige-Einstellungen je Plugin, für alle Geräte gleich.</summary>
public class PreferencesApiTests
{
    private const string Url = "/api/plugins/astro/preferences";

    private static StringContent JsonBody(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task Stores_an_object_per_plugin_and_returns_it_unchanged()
    {
        await using var host = TestHost.WithDefaultPlugins();

        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.GetAsync(Url)).StatusCode);

        const string Value = """{"compare":true,"rmsMax":0.8,"hfrMax":"off","panels":{"rotator":false}}""";
        var put = await host.Client.PutAsync(Url, JsonBody(Value));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(Value, await put.Content.ReadAsStringAsync());

        var get = await host.Client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(Value, JsonSerializer.Serialize(await get.Content.ReadFromJsonAsync<JsonElement>()));
        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.GetAsync("/api/plugins/pv/preferences")).StatusCode);
        Assert.True(File.Exists(Path.Combine(host.DataDir, "preferences.json")));
    }

    [Fact]
    public async Task Unknown_plugins_are_404()
    {
        await using var host = TestHost.WithDefaultPlugins();

        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/plugins/gibtsnicht/preferences")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await host.Client.PutAsync("/api/plugins/gibtsnicht/preferences", JsonBody("{}"))).StatusCode);
    }

    [Theory]
    [InlineData("[1, 2]", HttpStatusCode.BadRequest)]
    [InlineData("\"text\"", HttpStatusCode.BadRequest)]
    [InlineData("null", HttpStatusCode.BadRequest)]
    public async Task Rejects_anything_but_an_object(string json, HttpStatusCode expected)
    {
        await using var host = TestHost.WithDefaultPlugins();

        Assert.Equal(expected, (await host.Client.PutAsync(Url, JsonBody(json))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Rejects_large_objects()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var big = JsonSerializer.Serialize(new { text = new string('x', 17 * 1024) });
        var response = await host.Client.PutAsync(Url, JsonBody(big));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Accepts_only_json_so_foreign_pages_cannot_post_forms()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["compare"] = "true" });
        var response = await host.Client.PutAsync(Url, form);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task Saving_tells_all_clients_to_reload()
    {
        await using var host = TestHost.WithDefaultPlugins();
        await using var hub = await host.ConnectHubAsync();
        var changes = Channel.CreateUnbounded<string>();
        hub.On<string>("PluginPreferencesChanged", id => changes.Writer.TryWrite(id));

        await host.Client.PutAsync(Url, JsonBody("""{"markers":false}"""));

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Assert.Equal("astro", await changes.Reader.ReadAsync(timeout.Token));
    }

    [Fact]
    public async Task General_preferences_are_independent_of_plugins()
    {
        const string General = "/api/preferences";
        await using var host = TestHost.WithDefaultPlugins();
        await using var hub = await host.ConnectHubAsync();
        var changes = Channel.CreateUnbounded<string>();
        hub.On<string>("PluginPreferencesChanged", id => changes.Writer.TryWrite(id));

        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.GetAsync(General)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await host.Client.PutAsync(General, JsonBody("[1]"))).StatusCode);

        const string Value = """{"dimAfterMinutes":10}""";
        Assert.Equal(HttpStatusCode.OK, (await host.Client.PutAsync(General, JsonBody(Value))).StatusCode);

        Assert.Equal(Value, JsonSerializer.Serialize(await host.Client.GetFromJsonAsync<JsonElement>(General)));
        Assert.Equal(HttpStatusCode.NoContent, (await host.Client.GetAsync(Url)).StatusCode);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Assert.Equal("$general", await changes.Reader.ReadAsync(timeout.Token));
    }
}
