using System.Text.RegularExpressions;
using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Pv.Fronius;
using Deneb.Plugins.Pv.History;
using Deneb.Plugins.Pv.Wattpilot;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Pv;

public static class PvPluginServiceCollectionExtensions
{
    /// <summary>
    /// Registriert das PV-Plugin samt Fronius-Client und Tagesverlauf. Konfiguration aus den Abschnitten
    /// <c>Pv</c> (<see cref="PvPluginOptions"/>) und <c>Fronius</c> (<see cref="FroniusOptions"/>);
    /// <c>Fronius:Mode</c> wählt zwischen <see cref="FroniusHttpClient"/> (Live, Standard) und <see cref="FakeFroniusClient"/>.
    /// Ungültige Anlagen (doppelte oder ungültige Id, fehlende Adresse im Live-Modus) lassen den Start scheitern.
    /// Wallbox: Abschnitt <c>Wattpilot</c> (<see cref="WattpilotOptions"/>); <c>Wattpilot:Mode</c> wählt zwischen
    /// <see cref="WattpilotConnection"/> (Live, läuft im Hintergrund, sobald Adresse und Passwort gesetzt sind) und
    /// <see cref="FakeWattpilotSource"/>.
    /// </summary>
    public static IServiceCollection AddPvPlugin(this IServiceCollection services)
    {
        services.AddOptions<PvPluginOptions>().BindConfiguration(PvPluginOptions.SectionName)
            .PostConfigure<IOptions<FroniusOptions>, IOptions<WattpilotOptions>>((pv, fronius, wattpilot) =>
            {
                if (fronius.Value.Mode == FroniusMode.Fake || wattpilot.Value.Mode == WattpilotMode.Fake)
                {
                    pv.DatabasePath = PvPluginOptions.FakeDatabasePath(pv.DatabasePath);
                }
            });
        services.AddOptions<FroniusOptions>().BindConfiguration(FroniusOptions.SectionName).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<FroniusOptions>, FroniusOptionsValidator>());

        services.AddHttpClient(FroniusHttpClient.HttpClientName, (sp, client) =>
            client.Timeout = sp.GetRequiredService<IOptions<FroniusOptions>>().Value.Timeout);
        services.AddHttpClient(FroniusHttpClient.ArchiveHttpClientName, (sp, client) =>
            client.Timeout = sp.GetRequiredService<IOptions<FroniusOptions>>().Value.ArchiveTimeout);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<FroniusHttpClient>();
        services.TryAddSingleton<FakeFroniusClient>();
        services.TryAddSingleton<IFroniusClient>(sp =>
            sp.GetRequiredService<IOptions<FroniusOptions>>().Value.Mode switch
            {
                FroniusMode.Fake => sp.GetRequiredService<FakeFroniusClient>(),
                _ => sp.GetRequiredService<FroniusHttpClient>(),
            });
        services.TryAddSingleton<IPowerHistoryStore, SqlitePowerHistoryStore>();

        services.AddOptions<WattpilotOptions>().BindConfiguration(WattpilotOptions.SectionName);
        services.TryAddSingleton(_ => new WattpilotSocketFactory(WattpilotConnection.ConnectAsync));
        services.TryAddSingleton<WattpilotConnection>();
        services.TryAddSingleton<FakeWattpilotSource>();
        services.TryAddSingleton<IWattpilotSource>(sp =>
            sp.GetRequiredService<IOptions<WattpilotOptions>>().Value.Mode switch
            {
                WattpilotMode.Fake => sp.GetRequiredService<FakeWattpilotSource>(),
                _ => sp.GetRequiredService<WattpilotConnection>(),
            });
        services.AddHostedService<WattpilotRunner>();
        services.AddSingleton<IVehicleChargingSignal, WattpilotChargingSignal>();

        services.AddDashboardPlugin<PvPlugin>();
        return services;
    }
}

internal sealed partial class FroniusOptionsValidator : IValidateOptions<FroniusOptions>
{
    public ValidateOptionsResult Validate(string? name, FroniusOptions options)
    {
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < options.Systems.Count; i++)
        {
            var system = options.Systems[i];
            var key = $"{FroniusOptions.SectionName}:Systems:{i}";
            if (!IdPattern().IsMatch(system.Id))
            {
                errors.Add($"{key}:Id '{system.Id}' ist ungültig. Erlaubt sind Kleinbuchstaben, Ziffern und '-', z. B. \"hybrid\".");
            }
            else if (!seen.Add(system.Id))
            {
                errors.Add($"{key}:Id '{system.Id}' kommt mehrfach vor.");
            }
            if (options.Mode == FroniusMode.Live && system.BaseUrl is null)
            {
                errors.Add($"{key}:BaseUrl fehlt (Adresse des Datamanagers, z. B. http://192.168.2.181).");
            }
        }
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]*$")]
    private static partial Regex IdPattern();
}
