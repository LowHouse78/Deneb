using Deneb.Plugins.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Deneb.Plugins.Auto;

public static class AutoPluginServiceCollectionExtensions
{
    /// <summary>Registriert das Auto-Plugin samt seiner Dienste.</summary>
    public static IServiceCollection AddAutoPlugin(this IServiceCollection services)
    {
        services.AddDashboardPlugin<AutoPlugin>();
        return services;
    }
}
