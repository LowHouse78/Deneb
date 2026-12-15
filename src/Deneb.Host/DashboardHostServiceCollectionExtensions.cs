using System.Text.Json.Serialization;
using Deneb.Host.Plugins;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Deneb.Host;

public static class DashboardHostServiceCollectionExtensions
{
    /// <summary>Plugin-Registry, Polling und SignalR. Plugins selbst werden separat registriert.</summary>
    public static IServiceCollection AddDashboardHost(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PluginRegistry>();
        services.AddSingleton<PluginPollingService>();
        services.AddHostedService(sp => sp.GetRequiredService<PluginPollingService>());

        // Enums als Strings ("Large2x2"), Eigenschaften in camelCase (Web-Standard).
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddSignalR()
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        return services;
    }
}
