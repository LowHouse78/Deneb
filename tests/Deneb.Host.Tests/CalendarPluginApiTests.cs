using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Deneb.Plugins.Calendar;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Deneb.Host.Tests;

/// <summary>Kalender-Plugin im echten Host (<c>Calendar:Mode = Demo</c>): JSON-Form für das Frontend.</summary>
public class CalendarPluginApiTests
{
    private static async Task<TestHost> RefreshedHost()
    {
        var host = TestHost.WithDefaultPlugins();
        await Eventually.TrueAsync(async () =>
            (await host.Client.GetAsync("/api/plugins/calendar/tile")).StatusCode == HttpStatusCode.OK, "erster Refresh des Kalenders");
        return host;
    }

    [Fact]
    public async Task Tile_json_has_days_without_time_and_times_in_utc()
    {
        await using var host = await RefreshedHost();

        var tile = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/calendar/tile");

        Assert.Equal("Demo", tile.GetProperty("source").GetString());
        var meeting = tile.GetProperty("events").EnumerateArray().First(e => e.GetProperty("title").GetString() == "Teambesprechung");
        Assert.Equal(
            ["id", "calendarId", "title", "location", "allDay", "start", "end", "firstDay", "lastDay"],
            meeting.EnumerateObject().Select(p => p.Name));
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", meeting.GetProperty("firstDay").GetString());
        Assert.Equal(TimeSpan.Zero, meeting.GetProperty("start").GetDateTimeOffset().Offset);
    }

    [Fact]
    public async Task Months_can_be_requested_one_by_one()
    {
        await using var host = await RefreshedHost();

        var current = await host.Client.GetFromJsonAsync<JsonElement>("/api/plugins/calendar/detail");
        var key = current.GetProperty("month").GetString()!;
        var next = DateOnly.Parse($"{key}-01").AddMonths(1).ToString("yyyy-MM");

        var other = await host.Client.GetFromJsonAsync<JsonElement>($"/api/plugins/calendar/detail/{next}");
        Assert.Equal(next, other.GetProperty("month").GetString());
        Assert.NotEmpty(other.GetProperty("events").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync("/api/plugins/calendar/detail/2026-13")).StatusCode);
    }

    [Fact]
    public async Task Addresses_are_stored_per_calendar_checked_and_never_returned()
    {
        await using var host = await RefreshedHost();
        const string Url = "/api/plugins/calendar/credentials";
        const string First = "Calendar:Calendars:1:Address";
        const string Secret = "https://calendar.example/ical/private-0123abcd/basic.ics";
        Task<HttpResponseMessage> Put(Dictionary<string, string> values) => host.Client.PutAsJsonAsync(Url, new { values });

        foreach (var invalid in new[] { "http://calendar.example/a.ics", "calendar.example/a.ics", "ftp://calendar.example/a.ics" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Put(new() { [First] = invalid })).StatusCode);
        }

        var response = await Put(new() { [First] = $"  {Secret} ", ["Calendar:Calendars:1:Name"] = "Familie" });
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private-0123abcd", body);
        var fields = JsonDocument.Parse(body).RootElement.GetProperty("fields").EnumerateArray().ToList();
        Assert.Equal(["Kalender 1", "Kalender 1", "Kalender 2", "Kalender 2"], fields.Select(f => f.GetProperty("group").GetString()));
        Assert.Equal(("Stored", JsonValueKind.Null), (fields[0].GetProperty("source").GetString(), fields[0].GetProperty("display").ValueKind));
        Assert.Equal("Familie", fields[1].GetProperty("display").GetString());
        Assert.Equal(Secret, host.Factory.Services.GetRequiredService<IOptionsMonitor<CalendarPluginOptions>>().CurrentValue.Calendars["1"].Address);

        // Zweiter Kalender dazu, erster weg: Der zweite behält seinen Platz.
        await Put(new() { ["Calendar:Calendars:2:Address"] = Secret });
        await Put(new() { [First] = "", ["Calendar:Calendars:1:Name"] = "" });
        var calendars = host.Factory.Services.GetRequiredService<IOptionsMonitor<CalendarPluginOptions>>().CurrentValue.Calendars;
        Assert.Equal(["2"], calendars.Where(c => c.Value.Address is not null).Select(c => c.Key));
    }
}
