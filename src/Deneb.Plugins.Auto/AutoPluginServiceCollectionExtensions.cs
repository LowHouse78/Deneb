using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Auto.History;
using Deneb.Plugins.Auto.Toyota;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Auto;

public static class AutoPluginServiceCollectionExtensions
{
    /// <summary>
    /// Registriert das Auto-Plugin samt Toyota-Client und Verlauf. Konfiguration aus den Abschnitten
    /// <c>Auto</c> (<see cref="AutoPluginOptions"/>) und <c>Toyota</c> (<see cref="ToyotaApiOptions"/>);
    /// <c>Toyota:Mode</c> wählt zwischen <see cref="ToyotaApiClient"/> (Live, Standard) und <see cref="FakeToyotaApiClient"/>.
    /// Ungültige Werte in <c>Auto:Mileage</c> und <c>Auto:VehicleRequest</c> lassen den Start scheitern.
    /// </summary>
    public static IServiceCollection AddAutoPlugin(this IServiceCollection services)
    {
        services.AddOptions<AutoPluginOptions>().BindConfiguration(AutoPluginOptions.SectionName).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AutoPluginOptions>, AutoPluginOptionsValidator>());
        services.AddOptions<ToyotaApiOptions>().BindConfiguration(ToyotaApiOptions.SectionName);

        // Cookies verwaltet die Sitzung selbst (je Anmeldung neu); den Redirect mit dem OAuth-Code liest sie selbst aus.
        services.AddHttpClient(ToyotaApiClient.HttpClientName, (sp, client) =>
                client.Timeout = sp.GetRequiredService<IOptions<ToyotaApiOptions>>().Value.Timeout)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                UseCookies = false,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
            });
        services.AddHttpClient(ToyotaSession.LoginClientName, (sp, client) =>
                client.Timeout = sp.GetRequiredService<IOptions<ToyotaApiOptions>>().Value.Timeout)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                UseCookies = false,
                AllowAutoRedirect = false,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
            });

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IToyotaSession, ToyotaSession>();
        services.TryAddSingleton<ToyotaApiClient>();
        services.TryAddSingleton<FakeToyotaApiClient>();
        services.TryAddSingleton<IToyotaApiClient>(sp =>
            sp.GetRequiredService<IOptions<ToyotaApiOptions>>().Value.Mode switch
            {
                ToyotaApiMode.Fake => sp.GetRequiredService<FakeToyotaApiClient>(),
                _ => sp.GetRequiredService<ToyotaApiClient>(),
            });
        services.TryAddSingleton<ITelemetrySnapshotStore, SqliteTelemetrySnapshotStore>();

        services.AddDashboardPlugin<AutoPlugin>();
        return services;
    }
}

internal sealed class AutoPluginOptionsValidator : IValidateOptions<AutoPluginOptions>
{
    private const string Key = $"{AutoPluginOptions.SectionName}:Mileage";
    private const string RequestKey = $"{AutoPluginOptions.SectionName}:VehicleRequest";

    public ValidateOptionsResult Validate(string? name, AutoPluginOptions options)
    {
        var m = options.Mileage;
        var errors = new List<string>();
        if (m.AnnualLimitKm < 12)
        {
            errors.Add($"{Key}:AnnualLimitKm muss mindestens 12 sein (km je Vertragsjahr, z. B. 15000).");
        }
        if (m.WarnAtPercent is < 1 or > 100)
        {
            errors.Add($"{Key}:WarnAtPercent muss zwischen 1 und 100 liegen (z. B. 80).");
        }
        if (m.StartOdometerKm is < 0)
        {
            errors.Add($"{Key}:StartOdometerKm darf nicht negativ sein.");
        }
        var r = options.VehicleRequest;
        if (r.MinInterval < TimeSpan.FromMinutes(1))
        {
            errors.Add($"{RequestKey}:MinInterval muss mindestens 1 min sein (z. B. 00:02:00), sonst leidet die 12-V-Batterie.");
        }
        if (r.AnswerTimeout < TimeSpan.FromSeconds(10) || r.AnswerTimeout > TimeSpan.FromSeconds(90))
        {
            errors.Add($"{RequestKey}:AnswerTimeout muss zwischen 10 und 90 s liegen (z. B. 00:01:00).");
        }
        if (r.AnswerCheckInterval < TimeSpan.FromSeconds(1) || r.AnswerCheckInterval > r.AnswerTimeout)
        {
            errors.Add($"{RequestKey}:AnswerCheckInterval muss zwischen 1 s und AnswerTimeout liegen (z. B. 00:00:05).");
        }
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
