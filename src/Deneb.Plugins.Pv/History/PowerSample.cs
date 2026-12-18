namespace Deneb.Plugins.Pv.History;

/// <summary>
/// Mittelwerte der Momentanwerte über einen Zeitabschnitt (<see cref="PowerHistory.BucketSize"/>).
/// Bezug/Einspeisung und Laden/Entladen getrennt, damit sich Tagesenergien richtig aufsummieren.
/// </summary>
/// <param name="Start">Beginn des Abschnitts (UTC, auf <see cref="PowerHistory.BucketSize"/> gerundet); eindeutig.</param>
/// <param name="Samples">Anzahl der Messungen im Abschnitt.</param>
public sealed record PowerSample(
    DateTimeOffset Start,
    int Samples,
    double? PvW,
    double? LoadW,
    double? GridImportW,
    double? GridExportW,
    double? BatteryChargeW,
    double? BatteryDischargeW,
    double? Soc);

public static class PowerHistory
{
    /// <summary>Länge eines Abschnitts im Verlauf (288 Punkte je Tag).</summary>
    public static readonly TimeSpan BucketSize = TimeSpan.FromMinutes(5);
}

public interface IPowerHistoryStore
{
    /// <summary>Speichert einen abgeschlossenen Abschnitt; ein vorhandener mit gleichem Beginn wird ersetzt.</summary>
    Task SaveAsync(PowerSample sample, CancellationToken ct);

    /// <summary>Abschnitte mit Beginn in [<paramref name="from"/>, <paramref name="to"/>), aufsteigend sortiert.</summary>
    Task<IReadOnlyList<PowerSample>> GetRangeAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
}
