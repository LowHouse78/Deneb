using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Deneb.Host.Tests;

/// <summary>Astro-Plugin im echten Host (Tests: Beispielnacht, <c>Astro:Mode = Demo</c>): JSON-Form für das Frontend.</summary>
public class AstroPluginApiTests
{
    private static async Task<JsonElement> GetAfterFirstRefresh(TestHost host, string url)
    {
        await Eventually.TrueAsync(async () =>
        {
            var info = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/astro");
            return info.GetProperty("lastRefresh").ValueKind == JsonValueKind.String;
        }, "erster Refresh des Astro-Plugins");
        return await host.Client.GetFromJsonAsync<JsonElement>(url);
    }

    [Fact]
    public async Task Tile_json_contains_session_thresholds_and_guiding()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var tile = await GetAfterFirstRefresh(host, "/api/plugins/astro/tile");

        Assert.Equal("Demo", tile.GetProperty("source").GetString());
        var session = tile.GetProperty("session");
        Assert.Equal("M 33", session.GetProperty("target").GetString());
        Assert.True(session.GetProperty("isLive").GetBoolean());
        Assert.Equal(1.0, tile.GetProperty("thresholds").GetProperty("rmsMax").GetDouble());
        var frame = tile.GetProperty("frames")[0];
        Assert.Equal(
            ["exposureStart", "exposureEnd", "filter", "hfr", "stars", "rmsTotal", "rmsRa", "rmsDec", "skyQuality"],
            frame.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Detail_json_contains_messages_with_conditions_and_preview()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var detail = await GetAfterFirstRefresh(host, "/api/plugins/astro/detail");

        var condition = detail.GetProperty("messages").EnumerateArray()
            .Single(m => m.GetProperty("triggerKind").GetString() == "condition")
            .GetProperty("conditions")[0];
        Assert.Equal("RMSTotal", condition.GetProperty("parameter").GetString());
        Assert.Equal(3, condition.GetProperty("consecutiveCount").GetInt32());
        Assert.StartsWith("data:image/svg+xml;base64,", detail.GetProperty("previewDataUrl").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sessions_are_listed_and_can_be_requested_one_by_one()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var detail = await GetAfterFirstRefresh(host, "/api/plugins/astro/detail");

        var sessions = detail.GetProperty("sessions").EnumerateArray().ToList();
        Assert.Equal(7, sessions.Count);
        Assert.Equal(sessions[^1].GetProperty("id").GetString(), detail.GetProperty("session").GetProperty("id").GetString());
        var id = sessions[0].GetProperty("id").GetString();
        var oldest = await host.Client.GetFromJsonAsync<JsonElement>($"/api/plugins/astro/detail/{id}");
        Assert.Equal(id, oldest.GetProperty("session").GetProperty("id").GetString());
        Assert.Equal(sessions[0].GetProperty("frameCount").GetInt32(), oldest.GetProperty("frames").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, oldest.GetProperty("compare").ValueKind);

        var missing = await host.Client.GetAsync("/api/plugins/astro/detail/20200101T000000Z");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
