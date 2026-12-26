namespace Deneb.Plugins.Astro.Demo;

/// <summary>
/// Aufnahmenacht der Demo-Daten: benannt nach dem Abend (Ortszeit Europe/Berlin), Wechsel um 12 Uhr mittags.
/// Ein Bild um 02:30 am 18.12. gehört zur Nacht des 17.12. Für die Grenzen einer Session zählt sie nicht.
/// </summary>
internal static class AstroNight
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public static DateOnly Of(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, Zone);
        var day = DateOnly.FromDateTime(local.DateTime);
        return local.Hour < 12 ? day.AddDays(-1) : day;
    }

    /// <summary>Zeitpunkt (UTC) einer Ortszeit an einem Kalendertag in Berlin.</summary>
    public static DateTimeOffset At(DateOnly day, TimeOnly time)
    {
        var local = day.ToDateTime(time);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
