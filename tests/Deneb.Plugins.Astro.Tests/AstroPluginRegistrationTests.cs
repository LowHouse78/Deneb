using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Astro.Demo;
using Deneb.Plugins.Astro.Source;
using Deneb.Plugins.Astro.StarMessenger;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Deneb.Plugins.Astro.Tests;

public class AstroPluginRegistrationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> config)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
        services.AddSingleton<IHostEnvironment>(new TestEnvironment(Path.GetTempPath()));
        services.AddAstroPlugin();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Fact]
    public void Receiving_from_starmessenger_is_the_default()
    {
        using var sp = Build([]);

        Assert.IsType<StarMessengerAstroSource>(sp.GetRequiredService<IAstroSource>());
        var plugin = Assert.IsType<AstroPlugin>(Assert.Single(sp.GetServices<IDashboardPlugin>()));
        Assert.Equal(TimeSpan.FromMinutes(1), plugin.PollInterval);
    }

    [Fact]
    public void Off_mode_has_no_source()
    {
        using var sp = Build(new() { ["Astro:Mode"] = "Off" });

        Assert.IsType<NoAstroSource>(sp.GetRequiredService<IAstroSource>());
    }

    [Fact]
    public void Demo_mode_and_poll_interval_are_bound()
    {
        using var sp = Build(new() { ["Astro:Mode"] = "Demo", ["Astro:PollInterval"] = "00:00:30" });

        Assert.IsType<DemoAstroSource>(sp.GetRequiredService<IAstroSource>());
        Assert.Equal(TimeSpan.FromSeconds(30), sp.GetServices<IDashboardPlugin>().Single().PollInterval);
    }
}
