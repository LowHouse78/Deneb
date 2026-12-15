namespace Deneb.Plugins.Auto.Toyota.Dtos;

/// <summary>
/// Türen, Fenster, Licht, Rücksitz-Erinnerung. Service "vehicle-status-service", Pfad noch unbekannt.
/// </summary>
/// <param name="OverallWarningCounts">
/// Achtung: war 0, obwohl <c>/v1/vehiclehealth/status</c> eine Warnung lieferte. Hinweise daher aus
/// <see cref="VehicleHealth.Warning"/> zählen.
/// </param>
public sealed record VehicleStatus(
    string? Vin,
    DateTimeOffset? LastUpdateTimestamp,
    string? OverallStatus,
    int? OverallWarningCounts,
    int? GroupedWarningCount,
    bool? LeftHandDrive,
    VehicleDoors? Doors,
    VehicleWindows? Windows,
    VehicleLights? Lights,
    RearSeatReminder? RearSeatReminder);

/// <param name="RearBack">Heckklappe.</param>
/// <param name="Hood">Motorhaube (nur <see cref="Door.OpenStatus"/>).</param>
public sealed record VehicleDoors(
    Door? Driver,
    Door? Passenger,
    Door? RearLeft,
    Door? RearRight,
    Door? RearBack,
    Door? Hood);

/// <param name="LockStatus">"locked" / "unlocked".</param>
/// <param name="OpenStatus">"close" / "open".</param>
public sealed record Door(StatusValue? LockStatus, StatusValue? OpenStatus);

/// <summary>Status je Fenster: "close" / "open".</summary>
public sealed record VehicleWindows(
    StatusValue? Driver,
    StatusValue? Passenger,
    StatusValue? RearLeft,
    StatusValue? RearRight);

/// <summary>Status je Licht: "off" / "on".</summary>
/// <param name="Hazard">Warnblinker.</param>
public sealed record VehicleLights(
    StatusValue? Hazard,
    StatusValue? Tail,
    StatusValue? Head);

/// <param name="Reason">z. B. "notDetected".</param>
public sealed record RearSeatReminder(
    DateTimeOffset? LastUpdateTimestamp,
    string? Reason,
    bool? Warning);
