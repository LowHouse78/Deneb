using Deneb.Plugins.Auto.Model;

namespace Deneb.Plugins.Auto.Mapping;

/// <summary>Zeitraum aus ganzen Kalendertagen; <see cref="End"/> gehört dazu.</summary>
internal readonly record struct DateRange(DateOnly Start, DateOnly End);

/// <summary>Kilometerstand, ab dem in einem Zeitraum gezählt wird.</summary>
/// <param name="CountedFrom">Zeitraumbeginn, wenn der Stand dort bekannt ist; sonst der Tag der ersten Meldung danach.</param>
internal sealed record OdometerReference(DateOnly CountedFrom, double Km);

/// <summary>Vertragsjahr und -monat bestimmen und die Laufleistung darin berechnen (reine Funktionen).</summary>
internal static class MileageBuilder
{
    /// <summary>Kontingent je Vertragsmonat: ein Zwölftel des Jahres, kaufmännisch gerundet.</summary>
    public static int MonthLimitKm(int annualLimitKm) => (int)Math.Round(annualLimitKm / 12.0, MidpointRounding.AwayFromZero);

    /// <summary>Vertragsjahr, in dem <paramref name="today"/> liegt; <c>null</c> vor dem Start.</summary>
    public static DateRange? ContractYear(DateOnly start, DateOnly today)
    {
        if (today < start)
        {
            return null;
        }
        var years = today.Year - start.Year;
        if (start.AddYears(years) > today)
        {
            years--;
        }
        return new DateRange(start.AddYears(years), start.AddYears(years + 1).AddDays(-1));
    }

    /// <summary>
    /// Vertragsmonat, in dem <paramref name="today"/> liegt; <c>null</c> vor dem Start. Beginnt der Vertrag am 1.,
    /// ist das der Kalendermonat. Monatsgrenzen werden immer vom Starttag aus gerechnet (31.01. → 28.02. → 31.03.).
    /// </summary>
    public static DateRange? ContractMonth(DateOnly start, DateOnly today)
    {
        if (today < start)
        {
            return null;
        }
        var months = (today.Year - start.Year) * 12 + today.Month - start.Month;
        if (start.AddMonths(months) > today)
        {
            months--;
        }
        return new DateRange(start.AddMonths(months), start.AddMonths(months + 1).AddDays(-1));
    }

    /// <summary>Gefahrene km seit <paramref name="reference"/>, Anteil am Kontingent (abgerundet) und Warnung.</summary>
    public static MileagePeriod Period(DateRange range, int limitKm, int warnAtPercent, double odometerKm, OdometerReference reference)
    {
        var driven = Math.Max(0, (int)Math.Round(odometerKm - reference.Km, MidpointRounding.AwayFromZero));
        var percent = (int)(driven * 100L / limitKm);
        return new MileagePeriod(
            range.Start,
            range.End,
            limitKm,
            driven,
            percent,
            Warning: percent >= warnAtPercent,
            reference.CountedFrom);
    }
}
