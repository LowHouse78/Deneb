using Deneb.Plugins.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Deneb.Plugins.Astro;

public static class AstroPluginServiceCollectionExtensions
{
    /// <summary>Registriert das Astro-Plugin samt seiner Dienste.</summary>
    public static IServiceCollection AddAstroPlugin(this IServiceCollection services)
    {
        services.AddDashboardPlugin<AstroPlugin>();
        return services;
    }
}
