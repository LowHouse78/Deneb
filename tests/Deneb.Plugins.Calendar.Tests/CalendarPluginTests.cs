using Deneb.Plugins.Calendar.Mapping;
using Deneb.Plugins.Calendar.Model;
using Deneb.Plugins.Calendar.Source;

namespace Deneb.Plugins.Calendar.Tests;

public class CalendarPluginTests
{
    private static CalendarEvent Timed(string title, DateTimeOffset start, int minutes = 60) =>
        CalendarEvent.Timed(title, "a", title, null, start, start.AddMinutes(minutes));

    private static CalendarEvent WholeDays(string title, DateOnly first, int days = 1) =>
        CalendarEvent.WholeDays(title, "a", title, null, first, first.AddDays(days - 1));

    private static async Task<CalendarPlugin> Refreshed(ICalendarSource source, DateTimeOffset? now = null)
    {
        var plugin = new CalendarPlugin(source, new TestOptions(new()), new ManualTimeProvider(now ?? Times.T0));
        await plugin.RefreshAsync(CancellationToken.None);
        return plugin;
    }

    private static async Task<CalendarTileData> Tile(CalendarPlugin plugin) =>
        Assert.IsType<CalendarTileData>(await plugin.GetTileDataAsync(CancellationToken.None));

    private static async Task<CalendarMonthData?> Month(CalendarPlugin plugin, string key) =>
        (CalendarMonthData?)await plugin.GetDetailItemAsync(key, CancellationToken.None);

    [Fact]
    public async Task No_data_before_the_first_refresh()
    {
        var plugin = new CalendarPlugin(new ListSource(), new TestOptions(new()), new ManualTimeProvider(Times.T0));

        Assert.Null(await plugin.GetTileDataAsync(CancellationToken.None));
        Assert.Null(await plugin.GetDetailDataAsync(CancellationToken.None));
        Assert.Null(await plugin.GetDetailItemAsync("2026-12", CancellationToken.None));
    }

    [Fact]
    public async Task Without_source_the_views_say_so_and_are_empty()
    {
        var plugin = await Refreshed(new NoCalendarSource());

        var tile = await Tile(plugin);
        Assert.Equal(CalendarSourceKind.None, tile.Source);
        Assert.Empty(tile.Calendars);
        Assert.Empty(tile.Events);
        Assert.Empty((await Month(plugin, "2026-12"))!.Events);
    }

    [Fact]
    public void Days_follow_berlin_time_and_midnight_belongs_to_the_day_before()
    {
        // 23:00–00:00 Berliner Zeit
        var untilMidnight = Timed("a", new(2026, 12, 25, 22, 0, 0, TimeSpan.Zero));
        Assert.Equal((Times.Today, Times.Today), (untilMidnight.FirstDay, untilMidnight.LastDay));

        // 23:30–00:30, in UTC noch am selben Tag
        var overMidnight = Timed("b", new(2026, 12, 25, 22, 30, 0, TimeSpan.Zero));
        Assert.Equal((Times.Today, Times.Today.AddDays(1)), (overMidnight.FirstDay, overMidnight.LastDay));

        var noDuration = Timed("c", new(2026, 12, 25, 23, 0, 0, TimeSpan.Zero), minutes: 0);
        Assert.Equal((Times.Today.AddDays(1), Times.Today.AddDays(1)), (noDuration.FirstDay, noDuration.LastDay));
    }

    [Fact]
    public async Task Tile_has_running_and_todays_events_first_and_whole_days_before_times()
    {
        var plugin = await Refreshed(new ListSource(
            Timed("morgen", Times.T0.AddDays(1)),
            Timed("heute früh", Times.T0.AddHours(-5)),
            WholeDays("heute ganztägig", Times.Today),
            WholeDays("seit gestern", Times.Today.AddDays(-1), days: 3),
            WholeDays("gestern", Times.Today.AddDays(-1)),
            WholeDays("zu weit weg", Times.Today.AddDays(CalendarViews.TileDaysAhead + 1))));

        var tile = await Tile(plugin);

        Assert.Equal(["seit gestern", "heute ganztägig", "heute früh", "morgen"], tile.Events.Select(e => e.Title));
        Assert.Equal(Times.T0, tile.FetchedAt);
    }

    [Fact]
    public async Task Tile_limits_coming_events_but_never_todays()
    {
        var today = Enumerable.Range(0, 15).Select(i => Timed($"heute {i}", Times.T0.AddMinutes(i)));
        var later = Enumerable.Range(1, 20).Select(i => WholeDays($"später {i}", Times.Today.AddDays(i)));
        var plugin = await Refreshed(new ListSource([.. today, .. later]));

        var events = (await Tile(plugin)).Events;

        Assert.Equal(15, events.Count(e => e.FirstDay == Times.Today));
        Assert.Equal(CalendarViews.TileEventsAhead, events.Count(e => e.FirstDay > Times.Today));
    }

    [Fact]
    public async Task Detail_is_the_current_berlin_month()
    {
        // 31.12. 23:30 UTC ist in Berlin schon Januar
        var plugin = await Refreshed(new ListSource(), new(2026, 12, 31, 23, 30, 0, TimeSpan.Zero));

        var detail = Assert.IsType<CalendarMonthData>(await plugin.GetDetailDataAsync(CancellationToken.None));

        Assert.Equal("2027-01", detail.Month);
        Assert.Equal(new DateOnly(2026, 12, 28), detail.From);
    }

    [Fact]
    public async Task Month_covers_six_weeks_from_monday_and_two_more()
    {
        var plugin = await Refreshed(new ListSource(
            WholeDays("davor", new(2026, 11, 29)),
            WholeDays("Rand", new(2026, 11, 30)),
            WholeDays("reicht hinein", new(2026, 11, 28), days: 4),
            WholeDays("letzter", new(2027, 1, 24)),
            WholeDays("danach", new(2027, 1, 25))));

        var month = (await Month(plugin, "2026-12"))!;

        Assert.Equal((new DateOnly(2026, 11, 30), new DateOnly(2027, 1, 24)), (month.From, month.To));
        Assert.Equal(["reicht hinein", "Rand", "letzter"], month.Events.Select(e => e.Title));
    }

    [Theory]
    [InlineData("2026-13")]
    [InlineData("2026-1")]
    [InlineData("2026-12-01")]
    [InlineData("heute")]
    [InlineData("2016-11")]
    [InlineData("2037-01")]
    [InlineData("0001-01")]
    [InlineData("9999-12")]
    public async Task Unknown_or_distant_months_do_not_exist(string key)
    {
        Assert.Null(await Month(await Refreshed(new ListSource()), key));
    }
}
