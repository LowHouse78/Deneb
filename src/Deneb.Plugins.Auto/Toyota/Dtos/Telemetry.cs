namespace Deneb.Plugins.Auto.Toyota.Dtos;

/// <summary>Telemetrie, Grundlage für den Verlaufs-Snapshot. <c>GET /v3/telemetry</c></summary>
/// <param name="FuelType">"E" = elektrisch.</param>
/// <param name="Odometer">Kilometerstand.</param>
/// <param name="DistanceToEmpty">Restreichweite (entspricht der Reichweite mit Klimaanlage, gerundet).</param>
/// <param name="Timestamp">Zeitpunkt der Fahrzeugmeldung.</param>
public sealed record Telemetry(
    string? FuelType,
    Distance? Odometer,
    int? BatteryLevel,
    Distance? DistanceToEmpty,
    DateTimeOffset? Timestamp,
    string? ChargingStatus);
