using Microsoft.Extensions.DependencyInjection;

namespace Deneb.Plugins.Abstractions;

public static class DashboardPluginServiceCollectionExtensions
{
    /// <summary>
    /// Registriert ein Plugin als Singleton. Die Reihenfolge der Registrierung ist die
    /// Reihenfolge der Kacheln auf dem Startbildschirm.
    /// </summary>
    public static IServiceCollection AddDashboardPlugin<TPlugin>(this IServiceCollection services)
        where TPlugin : class, IDashboardPlugin
    {
        services.AddSingleton<TPlugin>();
        services.AddSingleton<IDashboardPlugin>(sp => sp.GetRequiredService<TPlugin>());
        return services;
    }
}
