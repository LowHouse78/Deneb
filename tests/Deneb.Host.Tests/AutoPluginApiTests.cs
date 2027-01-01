using System.Net.Http.Json;
using System.Text.Json;

namespace Deneb.Host.Tests;

/// <summary>Auto-Plugin im echten Host (Entwicklung: Toyota-Fake): JSON-Form für das Frontend.</summary>
public class AutoPluginApiTests
{
    private static async Task<JsonElement> GetAfterFirstRefresh(TestHost host, string url)
    {
        await Eventually.TrueAsync(async () =>
        {
            var info = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/auto");
            return info.GetProperty("lastRefresh").ValueKind == JsonValueKind.String;
        }, "erster Refresh des Auto-Plugins");
        return await host.Client.GetFromJsonAsync<JsonElement>(url);
    }

    [Fact]
    public async Task Tile_json_uses_camel_case_and_enum_names()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var tile = await GetAfterFirstRefresh(host, "/api/plugins/auto/tile");

        Assert.Equal(69, tile.GetProperty("charging").GetProperty("batteryLevel").GetInt32());
        Assert.Equal("NotCharging", tile.GetProperty("charging").GetProperty("state").GetString());
        Assert.Equal(326, tile.GetProperty("range").GetProperty("withAcKm").GetInt32());
        // Der Wert hängt vom heutigen Datum ab (der Host läuft mit der echten Uhr); gerechnet wird in MileageBuilderTests.
        Assert.Equal(JsonValueKind.Number, tile.GetProperty("mileage").GetProperty("month").GetProperty("percent").ValueKind);
        Assert.Equal("2026-12-01", tile.GetProperty("mileage").GetProperty("startDate").GetString());
        Assert.Equal("2026-12-14T17:18:04+00:00", tile.GetProperty("vehicleReportedAt").GetString());
    }

    [Fact]
    public async Task Detail_json_contains_computed_flags_and_sources()
    {
        await using var host = TestHost.WithDefaultPlugins();

        var detail = await GetAfterFirstRefresh(host, "/api/plugins/auto/detail");

        var doors = detail.GetProperty("vehicle").GetProperty("doors");
        Assert.True(doors.GetProperty("allLocked").GetBoolean());
        Assert.Equal(0, doors.GetProperty("unlocked").GetArrayLength());
        Assert.Equal("Charging", detail.GetProperty("notifications")[0].GetProperty("kind").GetString());
        Assert.Equal("2026-12-07", detail.GetProperty("serviceHistory")[0].GetProperty("date").GetString());
        Assert.Equal(8, detail.GetProperty("sources").GetArrayLength());
        Assert.Equal("ElectricStatus", detail.GetProperty("sources")[0].GetProperty("endpoint").GetString());
    }
}
