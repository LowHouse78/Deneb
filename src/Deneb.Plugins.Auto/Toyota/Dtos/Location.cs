namespace Deneb.Plugins.Auto.Toyota.Dtos;

/// <summary>Letzte bekannte Position. <c>GET /v1/location</c></summary>
public sealed record LocationInfo(
    string? Vin,
    DateTimeOffset? LastTimestamp,
    VehicleLocation? VehicleLocation);

/// <param name="DisplayName">z. B. "Last Parked".</param>
/// <param name="LocationAcquisitionDatetime">Zeitpunkt, zu dem die Position ermittelt wurde („geparkt seit“).</param>
public sealed record VehicleLocation(
    string? DisplayName,
    double? Latitude,
    double? Longitude,
    DateTimeOffset? LocationAcquisitionDatetime);
