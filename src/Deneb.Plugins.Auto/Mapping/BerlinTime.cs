namespace Deneb.Plugins.Auto.Mapping;

/// <summary>Kalendertage in Europe/Berlin (Vertragsjahre und -monate beginnen um Mitternacht Ortszeit).</summary>
internal static class BerlinTime
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// <summary>Berliner Kalendertag, in dem <paramref name="instant"/> liegt.</summary>
    public static DateOnly Date(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

    /// <summary>Mitternacht (Europe/Berlin) zu Beginn von <paramref name="day"/>.</summary>
    public static DateTimeOffset StartOf(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, Zone.GetUtcOffset(midnight));
    }
}
