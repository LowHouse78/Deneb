using System.Text.Json.Serialization;
using Deneb.Host.Display;
using Deneb.Host.Plugins;
using Deneb.Host.Power;
using Deneb.Host.Settings;
using Deneb.Plugins.Abstractions;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Deneb.Host;

public static class DashboardHostServiceCollectionExtensions
{
    /// <summary>Plugin-Registry, Polling, Anzeige-Einstellungen, Display-Helligkeit, Diashow, Herunterfahren und SignalR. Plugins selbst werden separat registriert.</summary>
    public static IServiceCollection AddDashboardHost(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PluginRegistry>();
        services.AddSingleton<PluginPollingService>();
        services.AddHostedService(sp => sp.GetRequiredService<PluginPollingService>());
        services.AddSingleton<IPluginRefresher>(sp => sp.GetRequiredService<PluginPollingService>());
        services.AddSingleton<PluginPreferencesStore>();
        services.AddSingleton<DisplayBacklight>();
        services.AddHostedService(sp => sp.GetRequiredService<DisplayBacklight>());
        services.AddSingleton<SlideshowFolder>();
        services.AddSingleton<IPowerOff, SystemdPowerOff>();

        // Enums als Strings ("Large2x2"), Eigenschaften in camelCase (Web-Standard).
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddSignalR()
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        return services;
    }
}
