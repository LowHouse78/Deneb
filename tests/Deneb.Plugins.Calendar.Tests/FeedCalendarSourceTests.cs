using System.Net;
using Deneb.Plugins.Abstractions;
using Deneb.Plugins.Calendar.Feeds;
using Deneb.Plugins.Calendar.Model;
using Deneb.Plugins.Calendar.Source;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Deneb.Plugins.Calendar.Tests;

public class FeedCalendarSourceTests
{
    private const string Secret = "private-0123abcd";
    private const string FirstUrl = $"https://calendar.example/ical/{Secret}/basic.ics";
    private const string SecondUrl = "https://calendar.example/ical/zwei.ics";

    private static readonly string First = Ics.Calendar(Ics.Event("a", "DTSTART;VALUE=DATE:20261226\nSUMMARY:Eins"), "Familie");
    private static readonly string Second = Ics.Calendar(Ics.Event("a", "DTSTART;VALUE=DATE:20261227\nSUMMARY:Zwei"), "max@example.com");

    private readonly ListLogger<FeedCalendarSource> _log = new();

    private static CalendarPluginOptions Slots(params (int Slot, string? Address, string? Name)[] slots) => new()
    {
        Calendars = slots.ToDictionary(s => $"{s.Slot}", s => new CalendarFeedOptions { Address = s.Address, Name = s.Name }),
    };

    private static HttpResponseMessage Both(Uri uri) => Ics.Ok(uri.AbsoluteUri == SecondUrl ? Second : First);

    private FeedCalendarSource Source(TestOptions options, StubHttp http) => new(http, options, _log);

    private static List<string> Titles(ICalendarSnapshot? snapshot) =>
        [.. snapshot!.GetEvents(Times.Today, Times.Today.AddDays(7)).Select(e => e.Title)];

    [Fact]
    public async Task Without_an_address_there_is_no_calendar()
    {
        var http = new StubHttp(Both);

        Assert.Null(await Source(new(new()), http).LoadAsync(default));
        Assert.Null(await Source(new(Slots((1, " ", "Nur ein Name"))), http).LoadAsync(default));
        Assert.Empty(http.Requests);
    }

    [Fact]
    public async Task Loads_all_calendars_and_never_shows_an_email_address_as_name()
    {
        var snapshot = await Source(new(Slots((1, FirstUrl, null), (3, SecondUrl, null))), new(Both)).LoadAsync(default);
        Assert.Equal([new("1", "Familie"), new CalendarInfo("3", "Kalender 3")], snapshot!.Calendars);
        Assert.Equal(["Eins", "Zwei"], Titles(snapshot));

        snapshot = await Source(new(Slots((1, FirstUrl, "Zuhause"))), new(Both)).LoadAsync(default);
        Assert.Equal("Zuhause", Assert.Single(snapshot!.Calendars).Name);
    }

    [Fact]
    public async Task A_failing_calendar_keeps_its_last_events_and_says_why()
    {
        var fail = false;
        var options = new TestOptions(Slots((1, FirstUrl, null), (2, SecondUrl, "Arbeit")));
        var source = Source(options, new(uri => fail && uri.AbsoluteUri == FirstUrl ? new(HttpStatusCode.NotFound) : Both(uri)));
        await source.LoadAsync(default);
        fail = true;

        for (var i = 0; i < 2; i++)
        {
            var snapshot = await source.LoadAsync(default);
            Assert.Equal(["Eins", "Zwei"], Titles(snapshot));
            Assert.Equal("Familie", snapshot!.Calendars[0].Name);
            Assert.Contains("404", snapshot.Calendars[0].Error);
            Assert.Null(snapshot.Calendars[1].Error);
        }

        // Neue Adresse: Die Termine der alten gelten nicht weiter.
        options.CurrentValue = Slots((1, FirstUrl + "?neu", null), (2, SecondUrl, "Arbeit"));
        fail = false;
        var broken = await Source(options, new(uri => uri.AbsoluteUri == SecondUrl ? Both(uri) : new(HttpStatusCode.Forbidden))).LoadAsync(default);
        Assert.Equal(["Zwei"], Titles(broken));
    }

    [Fact]
    public async Task Events_of_a_replaced_address_are_not_kept()
    {
        var options = new TestOptions(Slots((1, FirstUrl, null)));
        var source = Source(options, new(uri => uri.AbsoluteUri == FirstUrl ? Both(uri) : new(HttpStatusCode.Forbidden)));
        await source.LoadAsync(default);

        options.CurrentValue = Slots((1, SecondUrl, null));
        var snapshot = await source.LoadAsync(default);

        Assert.Empty(Titles(snapshot));
        Assert.Equal(("Kalender 1", "Der Anbieter antwortet mit HTTP 403."), (snapshot!.Calendars[0].Name, snapshot.Calendars[0].Error));
    }

    [Theory]
    [InlineData("unreachable")]
    [InlineData("timeout")]
    [InlineData("status")]
    [InlineData("html")]
    [InlineData("invalid")]
    public async Task Neither_errors_nor_the_log_contain_the_address(string failure)
    {
        var url = failure == "invalid" ? $"ftp://calendar.example/{Secret}" : FirstUrl;
        var http = new StubHttp(_ => failure switch
        {
            "unreachable" => throw new HttpRequestException(HttpRequestError.NameResolutionError),
            "timeout" => throw new TaskCanceledException(),
            "status" => new(HttpStatusCode.InternalServerError),
            _ => Ics.Ok($"<html>{Secret}</html>"),
        });

        var snapshot = await Source(new(Slots((1, url, null))), http).LoadAsync(default);

        Assert.False(string.IsNullOrWhiteSpace(snapshot!.Calendars[0].Error));
        Assert.DoesNotContain(Secret, snapshot.Calendars[0].Error);
        Assert.NotEmpty(_log.Lines);
        Assert.DoesNotContain(_log.Lines, l => l.Contains(Secret));
    }

    [Theory]
    [InlineData("https://calendar.example/a.ics", "https://calendar.example/a.ics")]
    [InlineData("webcal://calendar.example/a.ics?x=1", "https://calendar.example/a.ics?x=1")]
    [InlineData("http://localhost:8080/a.ics", "http://localhost:8080/a.ics")]
    [InlineData("http://calendar.example/a.ics", null)]
    [InlineData("calendar.example/a.ics", null)]
    public void Sends_the_secret_only_encrypted(string address, string? expected) =>
        Assert.Equal(expected, FeedCalendarSource.ToHttp(address)?.AbsoluteUri);

    /// <summary>Der HTTP-Client aus der DI protokolliert Adressen von sich aus; hier abgeschaltet.</summary>
    [Fact]
    public async Task The_registered_http_client_does_not_log_the_address()
    {
        var log = new ListLogger<object>();
        var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Calendar:Calendars:2:Address"] = FirstUrl,
            }).Build())
            .AddLogging(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(new Provider(log)))
            .AddCalendarPlugin();
        services.AddHttpClient(FeedCalendarSource.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new StubHttp(Both));
        await using var provider = services.BuildServiceProvider();

        var plugin = Assert.IsType<CalendarPlugin>(provider.GetRequiredService<IDashboardPlugin>());
        await plugin.RefreshAsync(default);

        var tile = Assert.IsType<CalendarTileData>(await plugin.GetTileDataAsync(default));
        Assert.Equal((CalendarSourceKind.ICal, "Familie"), (tile.Source, Assert.Single(tile.Calendars).Name));
        Assert.DoesNotContain(log.Lines, l => l.Contains(Secret));
    }

    [Fact]
    public void Settings_offer_every_used_slot_and_one_free_one()
    {
        static IEnumerable<string?> Groups(CalendarPluginOptions options) =>
            new CalendarPlugin(new NoCalendarSource(), new TestOptions(options), TimeProvider.System).CredentialFields.Select(f => f.Group).Distinct();

        Assert.Equal(["Kalender 1"], Groups(new()));
        Assert.Equal(["Kalender 1", "Kalender 2", "Kalender 3"], Groups(Slots((1, FirstUrl, null), (3, SecondUrl, null))));
        var full = Slots([.. Enumerable.Range(1, CalendarPluginOptions.MaxCalendars).Select(n => (n, (string?)FirstUrl, (string?)null))]);
        Assert.Equal(CalendarPluginOptions.MaxCalendars, Groups(full).Count());

        var fields = new CalendarPlugin(new NoCalendarSource(), new TestOptions(new()), TimeProvider.System).CredentialFields;
        Assert.Equal(
            [("Calendar:Calendars:1:Address", CredentialKind.SecretAddress), ("Calendar:Calendars:1:Name", CredentialKind.Text)],
            fields.Select(f => (f.Key, f.Kind)));
    }

    private sealed class Provider(ILogger logger) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => logger;

        public void Dispose()
        {
        }
    }
}
