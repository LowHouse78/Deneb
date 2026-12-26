namespace Deneb.Plugins.Pv.History;

/// <summary>
/// Mittelwerte der Momentanwerte über einen Zeitabschnitt (<see cref="PowerHistory.BucketSize"/>).
/// Bezug/Einspeisung und Laden/Entladen getrennt, damit sich Tagesenergien richtig aufsummieren.
/// </summary>
/// <param name="Start">Beginn des Abschnitts (UTC, auf <see cref="PowerHistory.BucketSize"/> gerundet); eindeutig.</param>
/// <param name="Samples">Anzahl der Messungen im Abschnitt; 0 = aus dem Archiv der Datamanager (<see cref="FromArchive"/>).</param>
/// <param name="LoadW">Gesamtverbrauch (Haus und Fahrzeug).</param>
/// <param name="VehicleW">Ladeleistung der Wallbox; <c>null</c> ohne Wallbox-Werte im Abschnitt.</param>
public sealed record PowerSample(
    DateTimeOffset Start,
    int Samples,
    double? PvW,
    double? LoadW,
    double? GridImportW,
    double? GridExportW,
    double? BatteryChargeW,
    double? BatteryDischargeW,
    double? Soc,
    double? VehicleW = null)
{
    /// <summary>Nicht selbst gemessen, sondern aus dem Archiv der Datamanager berechnet (ohne Akkuleistung und Fahrzeug).</summary>
    public bool FromArchive => Samples == 0;
}

/// <summary>Merker: Das Archiv der Datamanager wurde für diesen Tag vollständig übernommen.</summary>
/// <param name="SystemsWithoutData">Ids der Anlagen, deren Archiv für den Tag nichts enthielt.</param>
public sealed record ArchivedDay(DateOnly Day, IReadOnlyList<string> SystemsWithoutData);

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

    /// <summary>
    /// Füllt Lücken mit Abschnitten aus dem Archiv. Eigene Messungen bleiben, außer ihnen fehlt der Verbrauch (die Anlage
    /// mit dem Zähler war nicht erreichbar); die Fahrzeugleistung bleibt immer.
    /// </summary>
    /// <param name="completed">Gesetzt, wenn der Tag damit abgeschlossen ist und nicht erneut geholt werden soll.</param>
    Task FillFromArchiveAsync(IReadOnlyList<PowerSample> samples, ArchivedDay? completed, CancellationToken ct);

    /// <summary>Der Merker eines Tages oder <c>null</c>, wenn sein Archiv noch nicht übernommen wurde.</summary>
    Task<ArchivedDay?> GetArchivedDayAsync(DateOnly day, CancellationToken ct);
}
