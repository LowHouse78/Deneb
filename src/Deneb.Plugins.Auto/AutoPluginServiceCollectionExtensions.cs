using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto;

public static class AutoPluginServiceCollectionExtensions
{
    /// <summary>
    /// Registriert das Auto-Plugin samt Toyota-Client. Konfiguration aus Abschnitt <c>Toyota</c>;
    /// <c>Toyota:Mode</c> wählt zwischen <see cref="ToyotaApiClient"/> (Live, Standard) und <see cref="FakeToyotaApiClient"/>.
    /// </summary>
    public static IServiceCollection AddAutoPlugin(this IServiceCollection services)
    {
        services.AddOptions<ToyotaApiOptions>().BindConfiguration(ToyotaApiOptions.SectionName);

        services.AddHttpClient(ToyotaApiClient.HttpClientName, (sp, client) =>
            client.Timeout = sp.GetRequiredService<IOptions<ToyotaApiOptions>>().Value.Timeout);

        services.TryAddSingleton<ToyotaApiClient>();
        services.TryAddSingleton<FakeToyotaApiClient>();
        services.TryAddSingleton<IToyotaApiClient>(sp =>
            sp.GetRequiredService<IOptions<ToyotaApiOptions>>().Value.Mode switch
            {
                ToyotaApiMode.Fake => sp.GetRequiredService<FakeToyotaApiClient>(),
                _ => sp.GetRequiredService<ToyotaApiClient>(),
            });

        services.AddDashboardPlugin<AutoPlugin>();
        return services;
    }
}
