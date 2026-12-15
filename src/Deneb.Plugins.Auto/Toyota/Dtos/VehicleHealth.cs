namespace Deneb.Plugins.Auto.Toyota.Dtos;

/// <summary>Aktive Fahrzeugwarnungen. <c>GET /v1/vehiclehealth/status</c></summary>
public sealed record VehicleHealth(
    string? Vin,
    DateTimeOffset? WngLastUpdTime,
    IReadOnlyList<VehicleWarning>? Warning);

/// <param name="WngCode">z. B. "TIRW" (Reifendruck-Warnsystem).</param>
/// <param name="WngDesc">Englische Beschreibung, z. B. "Tire Pressure Warning System".</param>
/// <param name="WngDcmTime">Seit wann die Warnung besteht.</param>
/// <param name="WngFilterType">z. B. "Maintenance".</param>
/// <param name="Cta">Vorgeschlagene Aktionen, z. B. "bookService".</param>
/// <param name="Severity">Schweregrad; kommt als String ("4") und wird als Zahl gelesen.</param>
public sealed record VehicleWarning(
    string? WngCode,
    string? WngType,
    string? WngDesc,
    DateTimeOffset? WngDcmTime,
    string? WngFilterType,
    IReadOnlyList<string>? Cta,
    int? Severity);
