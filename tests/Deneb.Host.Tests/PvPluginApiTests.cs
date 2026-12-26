using System.Net.Http.Json;
using System.Text.Json;

namespace Deneb.Host.Tests;

/// <summary>PV-Plugin im echten Host (Entwicklung: Fronius-Fake): JSON-Form für das Frontend.</summary>
public class PvPluginApiTests
{
    private static async Task<JsonElement> GetAfterFirstRefresh(TestHost host, string url)
    {
        await Eventually.TrueAsync(async () =>
        {
            var info = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/pv");
            return info.GetProperty("lastRefresh").ValueKind == JsonValueKind.String;
        }, "erster Refresh des PV-Plugins");
        return await host.Client.GetFromJsonAsync<JsonElement>(url);
    }

    [Fact]
    public async Task Tile_json_contains_combined_power_values()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var tile = await GetAfterFirstRefresh(host, "/api/plugins/pv/tile");

        var now = tile.GetProperty("now");
        Assert.Equal(1259, now.GetProperty("pvW").GetInt32());
        Assert.Equal(500, now.GetProperty("loadW").GetInt32());
        Assert.Equal(500, now.GetProperty("homeW").GetInt32()); // Fahrzeug angesteckt, lädt aber nicht
        Assert.Equal(0, now.GetProperty("vehicleW").GetInt32());
        Assert.Equal(-6, now.GetProperty("gridW").GetInt32());
        Assert.Equal(14.5, now.GetProperty("batterySoc").GetDouble());
        Assert.True(now.GetProperty("complete").GetBoolean());
        Assert.Equal(2, tile.GetProperty("systemCount").GetInt32());
        Assert.Equal("Waiting", tile.GetProperty("vehicle").GetProperty("state").GetString());
    }

    [Fact]
    public async Task Detail_json_uses_enum_names_and_lists_sources()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var detail = await GetAfterFirstRefresh(host, "/api/plugins/pv/detail");

        var systems = detail.GetProperty("systems");
        Assert.Equal(["hybrid", "wr2"], systems.EnumerateArray().Select(s => s.GetProperty("id").GetString()));
        Assert.Equal("Running", systems[0].GetProperty("inverters")[0].GetProperty("state").GetString());
        Assert.Equal("Normalbetrieb", detail.GetProperty("battery").GetProperty("mode").GetString());
        Assert.Equal(5, detail.GetProperty("today").GetProperty("bucketMinutes").GetInt32());
        Assert.Equal("PowerFlow", detail.GetProperty("sources")[0].GetProperty("endpoint").GetString());
        var vehicle = detail.GetProperty("vehicle");
        Assert.Equal(("Waiting", "Eco", 8421), (vehicle.GetProperty("state").GetString(), vehicle.GetProperty("mode").GetString(), vehicle.GetProperty("sessionWh").GetInt32()));
    }

    [Fact]
    public async Task Past_day_is_served_by_its_date()
    {
        await using var host = TestHost.WithDefaultPlugins();
        var date = DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var day = await host.Client.GetFromJsonAsync<JsonElement>($"/api/plugins/pv/detail/{date}");

        var history = day.GetProperty("history");
        Assert.Equal("Archive", history.GetProperty("source").GetString());
        Assert.InRange(history.GetProperty("points").GetArrayLength(), 270, 288);
        Assert.Equal(0, day.GetProperty("failedSystems").GetArrayLength());
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/plugins/pv/detail/heute")).StatusCode);
    }
}
