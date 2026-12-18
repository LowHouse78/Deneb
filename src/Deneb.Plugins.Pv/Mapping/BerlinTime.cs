namespace Deneb.Plugins.Pv.Mapping;

/// <summary>Kalendertage in Europe/Berlin (Tageserträge und Tagesverlauf beginnen um Mitternacht Ortszeit).</summary>
internal static class BerlinTime
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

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
