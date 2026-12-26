using System.Net;
using System.Text;
using Deneb.Plugins.Calendar.Model;
using Deneb.Plugins.Calendar.Source;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Calendar.Tests;

internal sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

internal static class Times
{
    /// <summary>Freitag, 25.12.2026, 13:15 in Berlin.</summary>
    public static readonly DateTimeOffset T0 = new(2026, 12, 25, 12, 15, 0, TimeSpan.Zero);

    public static readonly DateOnly Today = new(2026, 12, 25);
}

/// <summary>Feste Termine; filtert wie von <see cref="ICalendarSnapshot.GetEvents"/> verlangt.</summary>
internal sealed class ListSource(params CalendarEvent[] events) : ICalendarSource, ICalendarSnapshot
{
    public CalendarSourceKind Kind => CalendarSourceKind.Demo;

    public IReadOnlyList<CalendarInfo> Calendars { get; } = [new("a", "A")];

    public Task<ICalendarSnapshot?> LoadAsync(CancellationToken ct) => Task.FromResult<ICalendarSnapshot?>(this);

    public IEnumerable<CalendarEvent> GetEvents(DateOnly from, DateOnly to) =>
        events.Where(e => e.FirstDay <= to && e.LastDay >= from);
}

/// <summary>Optionen, die sich im Test ändern lassen (wie nach dem Speichern in den Einstellungen).</summary>
internal sealed class TestOptions(CalendarPluginOptions value) : IOptionsMonitor<CalendarPluginOptions>
{
    public CalendarPluginOptions CurrentValue { get; set; } = value;

    public CalendarPluginOptions Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<CalendarPluginOptions, string?> listener) => null;
}

internal sealed class StubHttp(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler, IHttpClientFactory
{
    public List<Uri> Requests { get; } = [];

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (Requests)
        {
            Requests.Add(request.RequestUri!);
        }
        return Task.FromResult(respond(request.RequestUri!));
    }
}

internal sealed class ListLogger<T> : ILogger<T>
{
    public List<string> Lines { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (Lines)
        {
            Lines.Add(formatter(state, exception) + exception);
        }
    }
}

internal static class Ics
{
    /// <summary>Kalender aus Zeilen; Einrückung und Zeilenenden sind egal.</summary>
    public static string Calendar(string events, string? name = null) =>
        Lines($"BEGIN:VCALENDAR\nVERSION:2.0\nPRODID:-//Test//DE\n{(name is null ? "" : $"X-WR-CALNAME:{name}\n")}{events}\nEND:VCALENDAR");

    public static string Event(string uid, string body) => $"BEGIN:VEVENT\nUID:{uid}\nDTSTAMP:20260101T000000Z\n{body}\nEND:VEVENT\n";

    public static HttpResponseMessage Ok(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "text/calendar") };

    private static string Lines(string text) =>
        string.Concat(text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(l => l + "\r\n"));
}
