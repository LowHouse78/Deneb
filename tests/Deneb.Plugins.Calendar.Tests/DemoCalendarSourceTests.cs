using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Calendar.Demo;
using Deneb.Plugins.Calendar.Feeds;
using Deneb.Plugins.Calendar.Model;
using Deneb.Plugins.Calendar.Source;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Deneb.Plugins.Calendar.Tests;

public class DemoCalendarSourceTests
{
    private static async Task<ICalendarSnapshot> Load() =>
        (await new DemoCalendarSource(new ManualTimeProvider(Times.T0)).LoadAsync(CancellationToken.None))!;

    [Fact]
    public async Task Today_always_has_whole_day_or_timed_events()
    {
        var titles = (await Load()).GetEvents(Times.Today, Times.Today).Select(e => e.Title);

        Assert.Equal(["1. Weihnachtstag", "Teambesprechung", "Zahnarzt", "Abendessen mit Freunden"], titles);
    }

    [Fact]
    public async Task Events_touch_the_range_belong_to_a_calendar_and_have_unique_ids()
    {
        var snapshot = await Load();
        // beginnt mitten im mehrtägigen Kurzurlaub (29.12.–02.01.)
        var (from, to) = (new DateOnly(2026, 12, 31), new DateOnly(2027, 12, 31));

        var events = snapshot.GetEvents(from, to).ToList();

        Assert.Contains(events, e => e.Title.StartsWith("Kurzurlaub", StringComparison.Ordinal) && e.FirstDay < from);
        Assert.All(events, e => Assert.True(e.FirstDay <= to && e.LastDay >= from));
        Assert.All(events, e => Assert.Contains(snapshot.Calendars, c => c.Id == e.CalendarId));
        Assert.All(events, e => Assert.Equal(e.AllDay, e.Start is null));
        Assert.Equal(events.Count, events.Select(e => e.Id).Distinct().Count());
        Assert.Contains(events, e => !e.AllDay && e.LastDay == e.FirstDay.AddDays(1));
    }

    private static ServiceProvider Build(Dictionary<string, string?> config)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(config).Build());
        services.AddCalendarPlugin();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Fact]
    public void Live_is_the_default()
    {
        using var sp = Build([]);

        Assert.IsType<FeedCalendarSource>(sp.GetRequiredService<ICalendarSource>());
        Assert.Equal(TimeSpan.FromMinutes(5), Assert.IsType<CalendarPlugin>(Assert.Single(sp.GetServices<IDashboardPlugin>())).PollInterval);
    }

    [Fact]
    public void Off_mode_never_loads_anything()
    {
        using var sp = Build(new() { ["Calendar:Mode"] = "Off", ["Calendar:Calendars:1:Address"] = "https://calendar.example/a.ics" });

        Assert.IsType<NoCalendarSource>(sp.GetRequiredService<ICalendarSource>());
    }

    [Fact]
    public void Demo_mode_is_bound()
    {
        using var sp = Build(new() { ["Calendar:Mode"] = "Demo" });

        Assert.IsType<DemoCalendarSource>(sp.GetRequiredService<ICalendarSource>());
    }
}
