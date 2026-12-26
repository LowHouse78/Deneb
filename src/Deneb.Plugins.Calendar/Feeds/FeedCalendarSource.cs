using System.Globalization;
using System.Net;
using System.Text;
using Deneb.Plugins.Calendar.Model;
using Deneb.Plugins.Calendar.Source;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deneb.Plugins.Calendar.Feeds;

/// <summary>
/// Kalender über ihre geheime iCal-Adresse, z. B. Google Kalender (<c>Calendar:Mode = Live</c>). Nur lesend.
/// </summary>
/// <remarks>
/// Fällt ein Kalender aus, bleibt sein letzter Stand mit <see cref="CalendarInfo.Error"/>. Der Abruf selbst scheitert nie,
/// auch nicht, wenn alle ausfallen: Sonst zeigte die Oberfläche nach einer Änderung in den Einstellungen weiter den Stand
/// davor („Noch kein Kalender eingerichtet“ oder einen entfernten Kalender). Der Stand liegt nur im Speicher.
/// </remarks>
public sealed class FeedCalendarSource(
    IHttpClientFactory httpClientFactory, IOptionsMonitor<CalendarPluginOptions> options, ILogger<FeedCalendarSource> logger) : ICalendarSource
{
    public const string HttpClientName = "Calendar";

    /// <summary>Größter Kalender; viele Jahre Google Kalender liegen bei wenigen MB.</summary>
    public const long MaxBytes = 32 * 1024 * 1024;

    /// <summary>Letzter Stand je Platz, mit der Adresse, von der er stammt.</summary>
    private Dictionary<string, Loaded> _last = [];

    public CalendarSourceKind Kind => CalendarSourceKind.ICal;

    public async Task<ICalendarSnapshot?> LoadAsync(CancellationToken ct)
    {
        var configured = Configured(options.CurrentValue);
        if (configured.Count == 0)
        {
            _last = [];
            return null;
        }

        var results = await Task.WhenAll(configured.Select(c => LoadAsync(c, ct))).ConfigureAwait(false);
        _last = results.Where(r => r.Feed is not null).ToDictionary(r => r.Info.Id, r => new Loaded(r.Address, r.Feed!));
        return new Snapshot([.. results.Select(r => r.Info)], [.. results.Select(r => r.Feed).OfType<CalendarFeed>()]);
    }

    /// <summary>Kalender mit Adresse, nach Platz.</summary>
    private static List<Feed> Configured(CalendarPluginOptions options) =>
    [
        .. Enumerable.Range(1, CalendarPluginOptions.MaxCalendars)
            .Select(slot => slot.ToString(CultureInfo.InvariantCulture))
            .Where(options.Calendars.ContainsKey)
            .Select(slot => new Feed(slot, options.Calendars[slot].Address?.Trim() ?? "", options.Calendars[slot].Name?.Trim() ?? ""))
            .Where(f => f.Address.Length > 0),
    ];

    private async Task<Result> LoadAsync(Feed configured, CancellationToken ct)
    {
        CalendarFeed? feed = null;
        string? error = null;
        try
        {
            feed = CalendarFeed.Parse(configured.Slot, await DownloadAsync(configured.Address, ct).ConfigureAwait(false));
            if (feed.Skipped > 0)
            {
                logger.LogWarning("Kalender {Slot}: {Count} Termine nicht lesbar, sie fehlen in der Anzeige", configured.Slot, feed.Skipped);
            }
        }
        catch (CalendarFeedException ex)
        {
            error = ex.Message;
            logger.LogWarning("Kalender {Slot} nicht abgerufen: {Error}", configured.Slot, error);
            if (_last.TryGetValue(configured.Slot, out var last) && last.Address == configured.Address)
            {
                feed = last.Feed;
            }
        }
        return new(new CalendarInfo(configured.Slot, DisplayName(configured, feed), error), configured.Address, feed);
    }

    private async Task<string> DownloadAsync(string address, CancellationToken ct)
    {
        if (ToHttp(address) is not { } uri)
        {
            throw new CalendarFeedException("Die Adresse ist keine gültige https-Adresse.");
        }
        using var client = httpClientFactory.CreateClient(HttpClientName);
        try
        {
            using var response = await client.GetAsync(uri, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new CalendarFeedException(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone
                    ? "Unter der Adresse gibt es keinen Kalender (HTTP 404). Wurde sie zurückgesetzt?"
                    : $"Der Anbieter antwortet mit HTTP {(int)response.StatusCode}.");
            }
            return Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new CalendarFeedException($"Der Kalender ist größer als {MaxBytes / 1024 / 1024} MB.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new CalendarFeedException($"Der Anbieter ist nicht erreichbar ({ex.HttpRequestError}).", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new CalendarFeedException($"Keine Antwort innerhalb von {client.Timeout.TotalSeconds:0} s.", ex);
        }
    }

    /// <summary>
    /// Kalender-Apps schreiben <c>webcal://</c> für https. Unverschlüsseltes http nur auf demselben Gerät, weil die
    /// Adresse selbst das Geheimnis ist.
    /// </summary>
    internal static Uri? ToHttp(string address)
    {
        if (address.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
        {
            address = "https" + address["webcal".Length..];
        }
        return Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) ? uri : null;
    }

    /// <summary>
    /// Google nennt den Hauptkalender nach der E-Mail-Adresse des Kontos; die gehört nicht auf den Bildschirm.
    /// </summary>
    private static string DisplayName(Feed configured, CalendarFeed? feed) =>
        configured.Name.Length > 0 ? configured.Name
        : feed?.Name is { } name && !name.Contains('@') ? name
        : $"Kalender {configured.Slot}";

    private sealed record Feed(string Slot, string Address, string Name);

    private sealed record Loaded(string Address, CalendarFeed Feed);

    private sealed record Result(CalendarInfo Info, string Address, CalendarFeed? Feed);

    private sealed class Snapshot(IReadOnlyList<CalendarInfo> calendars, IReadOnlyList<CalendarFeed> feeds) : ICalendarSnapshot
    {
        public IReadOnlyList<CalendarInfo> Calendars => calendars;

        public IEnumerable<CalendarEvent> GetEvents(DateOnly from, DateOnly to) => feeds.SelectMany(f => f.GetEvents(from, to));
    }
}
