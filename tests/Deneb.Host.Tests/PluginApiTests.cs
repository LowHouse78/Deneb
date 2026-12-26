using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Deneb.Plugins.Abstractions;

namespace Deneb.Host.Tests;

public class PluginApiTests
{
    [Fact]
    public async Task Program_registers_plugins_in_tile_order()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var plugins = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins");

        Assert.Equal(["auto", "pv", "calendar", "astro"], plugins.EnumerateArray().Select(p => p.GetProperty("id").GetString()));
        Assert.Equal(["Large2x2", "Wide2x1", "Wide2x1", "Wide2x1"], plugins.EnumerateArray().Select(p => p.GetProperty("tileSize").GetString()));
    }

    [Fact]
    public async Task Plugin_list_contains_metadata_and_status_in_camel_case()
    {
        var plugin = new TestPlugin("a", TileSize.Wide2x1, TimeSpan.FromMinutes(15), name: "Plugin A");
        await using var host = TestHost.WithPlugins(plugin);
        await Eventually.TrueAsync(() => plugin.RefreshCount >= 1, "erster Refresh beim Start");

        JsonElement a = default;
        await Eventually.TrueAsync(async () =>
        {
            a = (await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins"))[0];
            return a.GetProperty("lastRefresh").ValueKind != JsonValueKind.Null;
        }, "lastRefresh ist gesetzt");

        Assert.Equal("a", a.GetProperty("id").GetString());
        Assert.Equal("Plugin A", a.GetProperty("name").GetString());
        Assert.Equal("Wide2x1", a.GetProperty("tileSize").GetString());
        Assert.Equal(900, a.GetProperty("pollIntervalSeconds").GetInt32());
        Assert.Equal(JsonValueKind.Null, a.GetProperty("lastError").ValueKind);
        Assert.Equal(TimeSpan.Zero, a.GetProperty("lastRefresh").GetDateTimeOffset().Offset);
    }

    [Fact]
    public async Task Single_plugin_endpoint_returns_info_or_404()
    {
        await using var host = TestHost.WithPlugins(new TestPlugin("a"));

        var a = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/a");
        var missing = await host.Client.GetAsync("/api/plugins/nope");

        Assert.Equal("a", a.GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Theory]
    [InlineData("tile")]
    [InlineData("detail")]
    public async Task Data_is_204_until_first_refresh_then_200(string view)
    {
        var gate = new TaskCompletionSource();
        var plugin = new TestPlugin("a") { Gate = gate.Task };
        await using var host = TestHost.WithPlugins(plugin);

        var before = await host.Client.GetAsync($"/api/plugins/a/{view}");
        gate.SetResult();
        await Eventually.TrueAsync(() => plugin.RefreshCount >= 1, "Refresh nach Freigabe");
        var after = await host.Client.GetFromJsonAsync<JsonElement>($"/api/plugins/a/{view}");

        Assert.Equal(HttpStatusCode.NoContent, before.StatusCode);
        Assert.Equal(view, after.GetProperty("kind").GetString());
        Assert.Equal(1, after.GetProperty("data").GetProperty("refresh").GetInt32());
    }

    [Theory]
    [InlineData("GET", "/api/plugins/nope/tile")]
    [InlineData("GET", "/api/plugins/nope/detail")]
    [InlineData("GET", "/api/plugins/nope/detail/x")]
    [InlineData("GET", "/api/plugins/a/detail/x")] // Plugin ohne einzelne Einträge
    [InlineData("POST", "/api/plugins/nope/refresh")]
    [InlineData("GET", "/api/gibtsnicht")]
    public async Task Unknown_plugin_or_api_path_is_404(string method, string url)
    {
        await using var host = TestHost.WithPlugins(new TestPlugin("a"));

        var response = await host.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Failed_refresh_is_reported_and_next_refresh_recovers()
    {
        var plugin = new TestPlugin("a") { FailWith = "Toyota-Cloud nicht erreichbar" };
        await using var host = TestHost.WithPlugins(plugin);

        JsonElement status = default;
        await Eventually.TrueAsync(async () =>
        {
            status = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/a");
            return status.GetProperty("lastError").ValueKind == JsonValueKind.String;
        }, "lastError ist gesetzt");
        Assert.Equal("Toyota-Cloud nicht erreichbar", status.GetProperty("lastError").GetString());
        Assert.Equal(JsonValueKind.Null, status.GetProperty("lastRefresh").ValueKind);

        plugin.FailWith = null;
        var refresh = await host.Client.PostAsync("/api/plugins/a/refresh", null);

        Assert.Equal(HttpStatusCode.Accepted, refresh.StatusCode);
        await Eventually.TrueAsync(async () =>
        {
            status = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/a");
            return status.GetProperty("lastError").ValueKind == JsonValueKind.Null
                && status.GetProperty("lastRefresh").ValueKind == JsonValueKind.String;
        }, "Fehler nach erfolgreichem Refresh zurückgesetzt");
    }

    [Fact]
    public async Task Plugin_is_polled_again_after_its_interval()
    {
        var plugin = new TestPlugin("a", pollInterval: TimeSpan.FromMilliseconds(100));
        await using var host = TestHost.WithPlugins(plugin);

        await Eventually.TrueAsync(() => plugin.RefreshCount >= 3, "mindestens drei Refreshes");
    }

    [Fact]
    public async Task Each_plugin_is_polled_independently()
    {
        var slow = new TestPlugin("slow") { Gate = new TaskCompletionSource().Task };
        var fast = new TestPlugin("fast");
        await using var host = TestHost.WithPlugins(slow, fast);

        await Eventually.TrueAsync(() => fast.RefreshCount >= 1, "das zweite Plugin wartet nicht auf das erste");
        Assert.Equal(0, slow.RefreshCount);
    }
}
