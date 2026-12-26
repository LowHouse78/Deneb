namespace Deneb.Plugins.Auto.Toyota.Dtos;

/// <summary>Lade- und Akkustatus. <c>GET /v1/vehicle/electric/status</c></summary>
/// <param name="BatteryLevel">Ladestand in %.</param>
/// <param name="ChargingStatus">z. B. "none" (lädt nicht).</param>
/// <param name="EvRange">Reichweite ohne Klimaanlage.</param>
/// <param name="EvRangeWithAc">Reichweite mit Klimaanlage.</param>
/// <param name="LastUpdateTimestamp">Zeitpunkt, zu dem die Cloud den Stand zuletzt aktualisiert hat.</param>
/// <param name="DcmTimestamp">Zeitpunkt, zu dem das Fahrzeug (DCM-Modul) zuletzt gemeldet hat.</param>
/// <param name="RemainingChargeTime">
/// Restladezeit in Minuten, nur beim Laden (laut pytoyoda; außerhalb des Ladens fehlt das Feld oder steht auf 65535).
/// </param>
public sealed record ElectricStatus(
    int? BatteryLevel,
    string? ChargingStatus,
    Distance? EvRange,
    Distance? EvRangeWithAc,
    Distance? TotalRangeWithAc,
    DateTimeOffset? LastUpdateTimestamp,
    DateTimeOffset? DcmTimestamp,
    int? RemainingChargeTime = null);
