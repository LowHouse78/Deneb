using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Wattpilot;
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
    [InlineData("Live", "Live", "pv.db")]
    [InlineData("Fake", "Live", "pv.fake.db")]
    [InlineData("Live", "Fake", "pv.fake.db")]
    public void Test_data_never_goes_into_the_real_history(string fronius, string wattpilot, string file)
    {
        var config = TwoSystems(fronius);
        config["Wattpilot:Mode"] = wattpilot;
        config["Pv:DatabasePath"] = "somewhere/pv.db";
        using var sp = Build(config);

        var store = Assert.IsType<SqlitePowerHistoryStore>(sp.GetRequiredService<IPowerHistoryStore>());

        Assert.Equal(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "somewhere", file)), store.DatabaseFile);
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
    public void Wallbox_is_live_by_default_and_not_configured_without_address()
    {
        using var sp = Build(TwoSystems());

        var source = Assert.IsType<WattpilotConnection>(sp.GetRequiredService<IWattpilotSource>());
        var options = sp.GetRequiredService<IOptions<WattpilotOptions>>().Value;

        Assert.False(options.IsConfigured);
        Assert.Equal(WattpilotLink.NotConfigured, source.Current.Link);
        Assert.Contains(sp.GetServices<IHostedService>(), s => s is WattpilotRunner);
    }

    [Fact]
    public void Wallbox_options_are_bound_and_fake_mode_reads_the_fixtures()
    {
        var config = TwoSystems();
        config["Wattpilot:Mode"] = "Fake";
        config["Wattpilot:FakeDataPath"] = "Fixtures/wattpilot";
        config["Wattpilot:Name"] = "Garage";
        config["Wattpilot:Address"] = "http://192.0.2.30";
        config["Wattpilot:Password"] = "x";
        using var sp = Build(config);

        var options = sp.GetRequiredService<IOptions<WattpilotOptions>>().Value;
        var source = Assert.IsType<FakeWattpilotSource>(sp.GetRequiredService<IWattpilotSource>());

        Assert.Equal(("Garage", true), (options.Name, options.IsConfigured));
        Assert.True(source.Current.IsCurrent);
        Assert.IsType<WattpilotChargingSignal>(sp.GetRequiredService<IVehicleChargingSignal>());
    }

    [Theory]
    [InlineData(2, WattpilotLink.Connected, true)]
    [InlineData(3, WattpilotLink.Connected, false)]
    [InlineData(4, WattpilotLink.Connected, false)]
    [InlineData(2, WattpilotLink.Disconnected, false)]
    public void Wallbox_signals_charging_to_other_plugins_only_while_connected(int car, WattpilotLink link, bool expected)
    {
        var source = new StubWattpilot(Wallbox.Connected(car, 11_000) with { Link = link });

        Assert.Equal(expected, new WattpilotChargingSignal(source).IsCharging);
    }

    [Fact]
    public void Registers_the_pv_plugin()
    {
        using var sp = Build(TwoSystems());

        var plugin = Assert.Single(sp.GetServices<IDashboardPlugin>());
        Assert.Equal("pv", plugin.Id);
    }
}
