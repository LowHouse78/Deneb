using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Calendar.Demo;
using Deneb.Plugins.Calendar.Feeds;
using Deneb.Plugins.Calendar.Source;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Calendar;

public static class CalendarPluginServiceCollectionExtensions
{
    /// <summary>
    /// Registriert das Kalender-Plugin samt Datenquelle. Konfiguration aus dem Abschnitt <c>Calendar</c>
    /// (<see cref="CalendarPluginOptions"/>); <c>Calendar:Mode</c> wählt zwischen <see cref="FeedCalendarSource"/>
    /// (Live, Standard), <see cref="NoCalendarSource"/> (Off) und <see cref="DemoCalendarSource"/> (Demo).
    /// </summary>
    public static IServiceCollection AddCalendarPlugin(this IServiceCollection services)
    {
        services.AddOptions<CalendarPluginOptions>().BindConfiguration(CalendarPluginOptions.SectionName);

        // Ohne Protokoll: Der HTTP-Client schreibt sonst jede Adresse mit, und die Adresse ist hier das Geheimnis.
        services.AddHttpClient(FeedCalendarSource.HttpClientName, (sp, client) =>
        {
            client.Timeout = sp.GetRequiredService<IOptions<CalendarPluginOptions>>().Value.Timeout;
            client.MaxResponseContentBufferSize = FeedCalendarSource.MaxBytes;
        }).RemoveAllLoggers();

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<FeedCalendarSource>();
        services.TryAddSingleton<ICalendarSource>(sp =>
            sp.GetRequiredService<IOptions<CalendarPluginOptions>>().Value.Mode switch
            {
                CalendarMode.Demo => new DemoCalendarSource(sp.GetRequiredService<TimeProvider>()),
                CalendarMode.Off => new NoCalendarSource(),
                _ => sp.GetRequiredService<FeedCalendarSource>(),
            });

        services.AddDashboardPlugin<CalendarPlugin>();
        return services;
    }
}
