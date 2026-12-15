using Deneb.Plugins.Auto.Toyota;

namespace Deneb.Plugins.Auto.Tests;

public class FakeToyotaApiClientTests
{
    private readonly CancellationToken _ct = CancellationToken.None;

    [Fact]
    public async Task Relative_path_is_resolved_against_content_root()
    {
        var client = Fixtures.FakeClient(fakeDataPath: Path.Combine("Fixtures", "toyota"), contentRoot: AppContext.BaseDirectory);

        var status = await client.GetClimateStatusAsync(_ct);

        Assert.Equal(Fixtures.ToyotaDirectory, client.DataDirectory);
        Assert.Equal("stopped", status.Status);
    }

    [Fact]
    public async Task Missing_FakeDataPath_is_reported()
    {
        var client = Fixtures.FakeClient(fakeDataPath: " ");

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => client.GetTelemetryAsync(_ct));

        Assert.Contains("Toyota:FakeDataPath", ex.Message);
    }

    [Fact]
    public async Task Missing_file_is_reported_with_its_path()
    {
        var missing = Path.Combine(AppContext.BaseDirectory, "gibt-es-nicht");
        var client = Fixtures.FakeClient(fakeDataPath: missing);

        var ex = await Assert.ThrowsAsync<ToyotaApiException>(() => client.GetLocationAsync(_ct));

        Assert.Equal(ToyotaEndpoint.Location, ex.Endpoint);
        Assert.Contains(Path.Combine(missing, "v1_location.json"), ex.Message);
    }
}
