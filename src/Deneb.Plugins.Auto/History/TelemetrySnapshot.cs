namespace Deneb.Plugins.Auto.History;

/// <summary>
/// Ein Eintrag im Verlauf (Grundlage für eine spätere Ladestand-Kurve). Die API liefert keinen Verlauf,
/// deshalb zeichnet das Plugin selbst auf: je Fahrzeugmeldung (<see cref="VehicleTimestamp"/>) ein Eintrag.
/// </summary>
/// <param name="VehicleTimestamp">Zeitpunkt der Fahrzeugmeldung (UTC); eindeutig, Duplikate werden ignoriert.</param>
/// <param name="FetchedAt">Zeitpunkt des Abrufs, bei dem die Meldung zuerst gesehen wurde (UTC).</param>
public sealed record TelemetrySnapshot(
    DateTimeOffset VehicleTimestamp,
    DateTimeOffset FetchedAt,
    int? BatteryLevel,
    double? RangeWithAcKm,
    double? RangeWithoutAcKm,
    double? OdometerKm,
    string? ChargingStatus);

public interface ITelemetrySnapshotStore
{
    /// <returns><c>true</c>, wenn der Eintrag neu war; <c>false</c>, wenn es die Fahrzeugmeldung schon gab.</returns>
    Task<bool> AddAsync(TelemetrySnapshot snapshot, CancellationToken ct);

    /// <summary>Einträge ab <paramref name="since"/> (Fahrzeugzeit), aufsteigend sortiert.</summary>
    Task<IReadOnlyList<TelemetrySnapshot>> GetSinceAsync(DateTimeOffset since, CancellationToken ct);

    /// <summary>
    /// Eintrag mit Kilometerstand für den Zeitpunkt <paramref name="at"/>: die letzte Fahrzeugmeldung davor
    /// (das Fahrzeug stand seitdem); gibt es keine, die erste danach. <c>null</c>, wenn es keine gibt.
    /// </summary>
    Task<TelemetrySnapshot?> FindOdometerAsync(DateTimeOffset at, CancellationToken ct);
}
