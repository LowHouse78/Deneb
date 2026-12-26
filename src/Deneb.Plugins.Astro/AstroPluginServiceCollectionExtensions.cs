using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Astro.Demo;
using Deneb.Plugins.Astro.Source;
using Deneb.Plugins.Astro.StarMessenger;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Astro;

public static class AstroPluginServiceCollectionExtensions
{
    /// <summary>
    /// Registriert das Astro-Plugin samt Datenquelle. Konfiguration aus dem Abschnitt <c>Astro</c>
    /// (<see cref="AstroPluginOptions"/>); <c>Astro:Mode</c> wählt zwischen <see cref="StarMessengerAstroSource"/>
    /// (Live, Standard), <see cref="DemoAstroSource"/> (Demo) und <see cref="NoAstroSource"/> (Off). Für den Empfang dazu
    /// <see cref="StarMessengerEndpoints.MapStarMessengerApi"/> aufrufen.
    /// </summary>
    public static IServiceCollection AddAstroPlugin(this IServiceCollection services)
    {
        services.AddOptions<AstroPluginOptions>().BindConfiguration(AstroPluginOptions.SectionName);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<SqliteAstroStore>();
        services.TryAddSingleton<IAstroSource>(sp =>
            sp.GetRequiredService<IOptions<AstroPluginOptions>>().Value.Mode switch
            {
                AstroMode.Live => ActivatorUtilities.CreateInstance<StarMessengerAstroSource>(sp),
                AstroMode.Demo => new DemoAstroSource(sp.GetRequiredService<TimeProvider>()),
                _ => new NoAstroSource(),
            });

        services.AddDashboardPlugin<AstroPlugin>();
        return services;
    }
}
