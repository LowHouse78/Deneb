using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Pv.Fronius;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv.Tests;

public class PvPluginRegistrationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> config)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(AppContext.BaseDirectory));
        services.AddLogging();
        services.AddPvPlugin();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static Dictionary<string, string?> TwoSystems(string mode = "Live") => new()
    {
        ["Fronius:Mode"] = mode,
        ["Fronius:Systems:0:Id"] = "hybrid",
        ["Fronius:Systems:0:Name"] = "Hybrid",
        ["Fronius:Systems:0:BaseUrl"] = "http://192.0.2.10",
        ["Fronius:Systems:1:Id"] = "wr2",
        ["Fronius:Systems:1:BaseUrl"] = "http://192.0.2.11",
    };

    [Fact]
    public void Live_is_the_default_and_systems_are_bound()
    {
        using var sp = Build(TwoSystems());

        var options = sp.GetRequiredService<IOptions<FroniusOptions>>().Value;

        Assert.IsType<FroniusHttpClient>(sp.GetRequiredService<IFroniusClient>());
        Assert.Equal(["hybrid", "wr2"], options.Systems.Select(s => s.Id));
        Assert.Equal(["Hybrid", "wr2"], options.Systems.Select(s => s.DisplayName));
        Assert.Equal(new Uri("http://192.0.2.11"), options.Systems[1].BaseUrl);
        Assert.Equal(TimeSpan.FromSeconds(10), options.Timeout);
    }

    [Fact]
    public async Task Fake_mode_reads_from_configured_folder()
    {
        var config = TwoSystems("Fake");
        config["Fronius:FakeDataPath"] = "Fixtures/fronius";
        using var sp = Build(config);

        var client = Assert.IsType<FakeFroniusClient>(sp.GetRequiredService<IFroniusClient>());
        var flow = await client.GetPowerFlowAsync(Fixtures.Wr2, CancellationToken.None);

        Assert.Equal(884, flow.Data.Site!.PvPower);
    }

    [Fact]
    public void Plugin_options_are_bound()
    {
        var config = TwoSystems();
        config["Pv:PollInterval"] = "00:00:30";
        config["Pv:StaleAfter"] = "00:05:00";
        using var sp = Build(config);

        var options = sp.GetRequiredService<IOptions<PvPluginOptions>>().Value;

        Assert.Equal((TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5)), (options.PollInterval, options.StaleAfter, options.DeviceInfoInterval));
    }

    [Theory]
    [InlineData("Fronius:Systems:1:Id", "hybrid", "kommt mehrfach vor")]
    [InlineData("Fronius:Systems:1:Id", "WR 2", "ist ungültig")]
    [InlineData("Fronius:Systems:1:BaseUrl", "", "BaseUrl fehlt")]
    public void Invalid_systems_are_rejected(string key, string value, string message)
    {
        var config = TwoSystems();
        config[key] = value;
        using var sp = Build(config);

        var ex = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<FroniusOptions>>().Value);

        Assert.Contains(message, ex.Message);
    }

    [Fact]
    public void Base_url_is_not_needed_in_fake_mode()
    {
        var config = TwoSystems("Fake");
        config["Fronius:Systems:1:BaseUrl"] = "";
        using var sp = Build(config);

        Assert.Equal(2, sp.GetRequiredService<IOptions<FroniusOptions>>().Value.Systems.Count);
    }

    [Fact]
    public void Registers_the_pv_plugin()
    {
        using var sp = Build(TwoSystems());

        var plugin = Assert.Single(sp.GetServices<IDashboardPlugin>());
        Assert.Equal("pv", plugin.Id);
    }
}
