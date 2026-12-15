using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Deneb.Plugins.Auto.Tests;

public class AutoPluginRegistrationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> config)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(AppContext.BaseDirectory));
        services.AddLogging();
        services.AddAutoPlugin();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Fact]
    public void Live_is_the_default()
    {
        using var sp = Build([]);

        Assert.IsType<ToyotaApiClient>(sp.GetRequiredService<IToyotaApiClient>());
    }

    [Fact]
    public async Task Fake_mode_reads_from_configured_folder()
    {
        using var sp = Build(new()
        {
            ["Toyota:Mode"] = "Fake",
            ["Toyota:FakeDataPath"] = "Fixtures/toyota",
        });

        var client = Assert.IsType<FakeToyotaApiClient>(sp.GetRequiredService<IToyotaApiClient>());
        var status = await client.GetElectricStatusAsync(CancellationToken.None);

        Assert.Equal(69, status.BatteryLevel);
    }

    [Fact]
    public void Paths_and_headers_are_bound_from_configuration()
    {
        using var sp = Build(new()
        {
            ["Toyota:BaseUrl"] = "https://api.example.test",
            ["Toyota:Headers:x-api-key"] = "test-key",
            ["Toyota:Paths:VehicleStatus"] = "/v1/test/vehicle-status",
            ["Toyota:Timeout"] = "00:00:10",
        });

        var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ToyotaApiOptions>>().Value;

        Assert.Equal(new Uri("https://api.example.test"), options.BaseUrl);
        Assert.Equal("test-key", options.Headers["X-API-KEY"]);
        Assert.Equal("/v1/test/vehicle-status", options.Paths.VehicleStatus);
        Assert.Equal("/v3/telemetry", options.Paths.Telemetry);
        Assert.Equal(TimeSpan.FromSeconds(10), options.Timeout);
    }

    [Fact]
    public void Registers_the_auto_plugin()
    {
        using var sp = Build([]);

        var plugin = Assert.Single(sp.GetServices<IDashboardPlugin>());
        Assert.Equal("auto", plugin.Id);
    }
}
