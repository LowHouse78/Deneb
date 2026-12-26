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
    public void Mileage_is_bound_from_configuration()
    {
        using var sp = Build(new()
        {
            ["Auto:Mileage:StartDate"] = "2026-12-01",
            ["Auto:Mileage:AnnualLimitKm"] = "15000",
            ["Auto:Mileage:WarnAtPercent"] = "75",
            ["Auto:Mileage:StartOdometerKm"] = "0",
        });

        var m = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AutoPluginOptions>>().Value.Mileage;

        Assert.Equal((new DateOnly(2026, 12, 1), 15_000, 75, (int?)0), (m.StartDate, m.AnnualLimitKm, m.WarnAtPercent, m.StartOdometerKm));
    }

    [Fact]
    public void Mileage_is_off_by_default()
    {
        using var sp = Build([]);

        var m = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AutoPluginOptions>>().Value.Mileage;

        Assert.Equal((null, 15_000, 80, null), (m.StartDate, m.AnnualLimitKm, m.WarnAtPercent, m.StartOdometerKm));
    }

    [Theory]
    [InlineData("AnnualLimitKm", "0")]
    [InlineData("WarnAtPercent", "0")]
    [InlineData("WarnAtPercent", "101")]
    [InlineData("StartOdometerKm", "-1")]
    public void Invalid_mileage_settings_are_rejected(string key, string value)
    {
        using var sp = Build(new() { [$"Auto:Mileage:{key}"] = value });

        var ex = Assert.Throws<Microsoft.Extensions.Options.OptionsValidationException>(
            () => sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AutoPluginOptions>>().Value);

        Assert.Contains($"Auto:Mileage:{key}", ex.Message);
    }

    [Theory]
    [InlineData("MinInterval", "00:00:30")]
    [InlineData("AnswerTimeout", "00:00:05")]
    [InlineData("AnswerTimeout", "00:02:00")]
    [InlineData("AnswerCheckInterval", "00:00:00")]
    public void Invalid_vehicle_request_settings_are_rejected(string key, string value)
    {
        using var sp = Build(new() { [$"Auto:VehicleRequest:{key}"] = value });

        var ex = Assert.Throws<Microsoft.Extensions.Options.OptionsValidationException>(
            () => sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AutoPluginOptions>>().Value);

        Assert.Contains($"Auto:VehicleRequest:{key}", ex.Message);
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
    public void Defaults_point_to_the_app_api_and_credentials_come_from_configuration()
    {
        using var sp = Build(new()
        {
            ["Toyota:Username"] = "user@example.test",
            ["Toyota:Password"] = "secret",
            ["Toyota:ApiKey"] = "key",
        });

        var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ToyotaApiOptions>>().Value;

        Assert.Equal(new Uri("https://ctpa-oneapi.tceu-ctp-prd.toyotaconnectedeurope.io"), options.BaseUrl);
        Assert.Equal(new Uri("https://b2c-login.toyota-europe.com"), options.LoginUrl);
        Assert.Equal(("/v2/vehicle/guid", "/v1/vehicle/status"), (options.Paths.Vehicles, options.Paths.VehicleStatus));
        Assert.Equal(("user@example.test", "secret", "key"), (options.Username, options.Password, options.ApiKey));
        Assert.Null(options.Vin);
        Assert.IsType<ToyotaSession>(sp.GetRequiredService<IToyotaSession>());
    }

    [Fact]
    public void Registers_the_auto_plugin()
    {
        using var sp = Build([]);

        var plugin = Assert.Single(sp.GetServices<IDashboardPlugin>());
        Assert.Equal("auto", plugin.Id);
    }
}
