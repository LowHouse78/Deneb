using System.Net;
using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.Fronius.Dtos;

namespace Deneb.Plugins.Pv.Tests;

/// <summary>Lesen der Solar-API-Antworten (Fake-Client mit Fixtures) und HTTP-Client gegen einen Stub.</summary>
public class FroniusClientTests
{
    private readonly CancellationToken _ct = CancellationToken.None;

    [Fact]
    public async Task Reads_power_flow_of_the_hybrid_system()
    {
        var response = await Fixtures.FakeClient().GetPowerFlowAsync(Fixtures.Hybrid, _ct);

        var site = response.Data.Site!;
        Assert.Equal(Fixtures.Utc("2026-12-17T10:01:33+01:00"), response.Timestamp);
        Assert.Equal(("bidirectional", "grid"), (site.Mode, site.MeterLocation));
        Assert.Equal((375, -6.12, -703.1, 384.12), (site.PvPower, site.GridPower, site.BatteryPower, site.LoadPower));
        Assert.Equal((73.5, 4431605.4), (site.EnergyDay, site.EnergyYear));
        var inverter = Assert.Single(response.Data.Inverters!);
        Assert.Equal("1", inverter.Key);
        Assert.Equal((99, -378, 14.5, "normal"), (inverter.Value.DeviceType, inverter.Value.Power, inverter.Value.StateOfCharge, inverter.Value.BatteryMode));
    }

    [Fact]
    public async Task Reads_power_flow_of_a_produce_only_system_with_nulls()
    {
        var response = await Fixtures.FakeClient().GetPowerFlowAsync(Fixtures.Wr2, _ct);

        var site = response.Data.Site!;
        Assert.Equal("produce-only", site.Mode);
        Assert.Equal(884, site.PvPower);
        Assert.Null(site.GridPower);
        Assert.Null(site.BatteryPower);
        Assert.Null(site.LoadPower);
        Assert.Null(Assert.Single(response.Data.Inverters!).Value.StateOfCharge);
    }

    [Fact]
    public async Task Reads_inverter_info_and_storage()
    {
        var client = Fixtures.FakeClient();

        var info = Assert.Single((await client.GetInverterInfoAsync(Fixtures.Wr2, _ct)).Data);
        var storage = Assert.Single((await client.GetStorageAsync(Fixtures.Hybrid, _ct)).Data);

        Assert.Equal((126, 7, 0, 4960.0), (info.Value.DeviceType, info.Value.StatusCode, info.Value.ErrorCode, info.Value.PeakPower));
        var c = storage.Value.Controller!;
        Assert.Equal((9800.0, 9800.0, 14.5, "LG-Chem", "Resu H"), (c.CapacityMaximum, c.DesignedCapacity, c.StateOfCharge, c.Details!.Manufacturer, c.Details.Model));
        Assert.Equal(18.7, c.CellTemperature!.Value, precision: 3);
    }

    [Fact]
    public async Task Fake_client_reports_missing_files_per_system()
    {
        var ex = await Assert.ThrowsAsync<FroniusException>(() => Fixtures.FakeClient().GetStorageAsync(Fixtures.Wr2, _ct));

        Assert.Equal(("wr2", FroniusEndpoint.Storage), (ex.SystemId, ex.Endpoint));
        Assert.Contains("Fake-Datei nicht gefunden", ex.Message);
    }

    [Theory]
    [InlineData("http://192.0.2.10", "http://192.0.2.10/solar_api/v1/GetPowerFlowRealtimeData.fcgi")]
    [InlineData("http://192.0.2.10/", "http://192.0.2.10/solar_api/v1/GetPowerFlowRealtimeData.fcgi")]
    [InlineData("http://192.0.2.10/fronius", "http://192.0.2.10/fronius/solar_api/v1/GetPowerFlowRealtimeData.fcgi")]
    public async Task Http_client_combines_base_url_and_path(string baseUrl, string expected)
    {
        var http = StubHttp.Json(Fixtures.Read("hybrid", FroniusEndpoint.PowerFlow));
        var system = new FroniusSystemOptions { Id = "hybrid", BaseUrl = new Uri(baseUrl) };

        await new FroniusHttpClient(http).GetPowerFlowAsync(system, _ct);

        Assert.Equal(expected, Assert.Single(http.Requests).ToString());
    }

    [Fact]
    public async Task Http_client_queries_storage_for_the_whole_system()
    {
        var http = StubHttp.Json(Fixtures.Read("hybrid", FroniusEndpoint.Storage));

        await new FroniusHttpClient(http).GetStorageAsync(Fixtures.Hybrid, _ct);

        Assert.Equal("http://192.0.2.10/solar_api/v1/GetStorageRealtimeData.cgi?Scope=System", Assert.Single(http.Requests).ToString());
    }

    [Fact]
    public async Task Http_client_queries_one_archive_day_without_times()
    {
        var http = StubHttp.Json(Fixtures.Read("wr2", FroniusEndpoint.Archive));

        var archive = (await new FroniusHttpClient(http).GetArchiveAsync(Fixtures.Wr2, new DateOnly(2026, 12, 3), _ct)).Data;

        var url = Assert.Single(http.Requests).ToString();
        Assert.StartsWith(
            "http://192.0.2.11/solar_api/v1/GetArchiveData.cgi?Scope=System&SeriesType=Detail&HumanReadable=False&StartDate=2026-12-03&EndDate=2026-12-03&Channel=",
            url);
        Assert.Contains("&Channel=EnergyReal_WAC_Sum_Produced", url);
        Assert.Equal(["FroniusArchive"], http.ClientNames); // eigener Client mit langer Wartezeit
        Assert.Equal(288, Assert.Single(archive.Nodes).Channels[FroniusArchiveChannels.Produced].Count);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{ "inverter/1": { "Data": { "EnergyReal_WAC_Sum_Produced": { "Values": { "0": null } } } } }""")]
    public async Task Archive_without_values_is_empty(string data)
    {
        var http = StubHttp.Json($$"""{ "Head": { "Status": { "Code": 0 } }, "Body": { "Data": {{data}} } }""");

        Assert.Empty((await new FroniusHttpClient(http).GetArchiveAsync(Fixtures.Wr2, new DateOnly(2018, 6, 15), _ct)).Data.Nodes);
    }

    [Fact]
    public async Task Archive_format_error_does_not_leak_serial_numbers()
    {
        var http = StubHttp.Json("""{ "Body": { "Data": { "meter:123456": { "Data": { "X" 1 } } } } }""");

        var ex = await Assert.ThrowsAsync<FroniusException>(() =>
            new FroniusHttpClient(http).GetArchiveAsync(Fixtures.Hybrid, new DateOnly(2026, 12, 3), _ct));

        Assert.DoesNotContain("123456", ex.ToString());
    }

    [Fact]
    public async Task Http_404_becomes_FroniusException_with_status_code()
    {
        var http = StubHttp.Json("<html>404 Not Found</html>", HttpStatusCode.NotFound);

        var ex = await Assert.ThrowsAsync<FroniusException>(() => new FroniusHttpClient(http).GetStorageAsync(Fixtures.Wr2, _ct));

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        Assert.StartsWith("Fronius wr2 Storage: HTTP 404", ex.Message);
    }

    [Fact]
    public async Task Network_error_becomes_FroniusException()
    {
        var http = new StubHttp(_ => throw new HttpRequestException("Host nicht erreichbar"));

        var ex = await Assert.ThrowsAsync<FroniusException>(() => new FroniusHttpClient(http).GetPowerFlowAsync(Fixtures.Hybrid, _ct));

        Assert.IsType<HttpRequestException>(ex.InnerException);
        Assert.Contains("nicht erreichbar", ex.Message);
    }

    [Fact]
    public async Task Missing_base_url_fails_without_request()
    {
        var http = StubHttp.Json("{}");

        var ex = await Assert.ThrowsAsync<FroniusException>(() =>
            new FroniusHttpClient(http).GetPowerFlowAsync(new FroniusSystemOptions { Id = "x" }, _ct));

        Assert.Contains("BaseUrl", ex.Message);
        Assert.Empty(http.Requests);
    }

    [Fact]
    public async Task Error_code_of_the_datamanager_is_an_error()
    {
        var http = StubHttp.Json("""{ "Head": { "Status": { "Code": 255, "Reason": "Function not implemented" } }, "Body": { "Data": {} } }""");

        var ex = await Assert.ThrowsAsync<FroniusException>(() => new FroniusHttpClient(http).GetInverterInfoAsync(Fixtures.Hybrid, _ct));

        Assert.Contains("Fehler 255 (Function not implemented)", ex.Message);
    }

    [Theory]
    [InlineData("""{ "Head": { "Status": { "Code": 0 } } }""")]
    [InlineData("""{ "Head": { "Status": { "Code": 0 } }, "Body": { "Data": null } }""")]
    public async Task Response_without_data_is_an_error(string body)
    {
        var ex = await Assert.ThrowsAsync<FroniusException>(() => new FroniusHttpClient(StubHttp.Json(body)).GetPowerFlowAsync(Fixtures.Hybrid, _ct));

        Assert.Contains("Body.Data", ex.Message);
    }

    [Fact]
    public async Task Format_error_does_not_leak_response_content()
    {
        var http = StubHttp.Json("""{ "Body": { "Data": { "Site": { "P_PV": "Seriennummer 123456" } } } }""");

        var ex = await Assert.ThrowsAsync<FroniusException>(() => new FroniusHttpClient(http).GetPowerFlowAsync(Fixtures.Hybrid, _ct));

        Assert.Contains("$.Body.Data.Site.P_PV", ex.Message);
        Assert.DoesNotContain("123456", ex.ToString());
    }
}
