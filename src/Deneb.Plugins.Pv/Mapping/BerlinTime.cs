namespace Deneb.Plugins.Pv.Mapping;

/// <summary>Kalendertage in Europe/Berlin (Tageserträge und Tagesverlauf beginnen um Mitternacht Ortszeit).</summary>
internal static class BerlinTime
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// <summary>Berliner Kalendertag, in dem <paramref name="instant"/> liegt.</summary>
    public static DateOnly DayOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

    /// <summary>Mitternacht zu Beginn eines Berliner Kalendertags.</summary>
    public static DateTimeOffset StartOfDay(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, Zone.GetUtcOffset(midnight));
    }

    /// <summary>
    /// Zeitpunkt zu einer Uhrzeit in Sekunden seit Mitternacht (86400 = Mitternacht am Ende); <c>null</c> in der Stunde,
    /// die bei der Umstellung auf Sommerzeit ausfällt. Die doppelte Stunde im Herbst gilt als Winterzeit.
    /// </summary>
    public static DateTimeOffset? AtClockTime(DateOnly day, int seconds)
    {
        var local = day.ToDateTime(TimeOnly.MinValue).AddSeconds(seconds);
        return Zone.IsInvalidTime(local) ? null : new DateTimeOffset(local, Zone.GetUtcOffset(local));
    }

    /// <summary>Mitternacht des Berliner Kalendertags, in dem <paramref name="instant"/> liegt.</summary>
    public static DateTimeOffset StartOfDay(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, Zone);
        var midnight = local.Date;
        return new DateTimeOffset(midnight, Zone.GetUtcOffset(midnight));
    }

    public static bool SameDay(DateTimeOffset a, DateTimeOffset b) => StartOfDay(a) == StartOfDay(b);

    public static bool SameYear(DateTimeOffset a, DateTimeOffset b) =>
        TimeZoneInfo.ConvertTime(a, Zone).Year == TimeZoneInfo.ConvertTime(b, Zone).Year;
}
