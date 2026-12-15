using Deneb.Plugins.Auto.Toyota.Dtos;

namespace Deneb.Plugins.Auto.Toyota;

/// <summary>
/// Einziger Zugang zur Toyota-API. Die Endpunkte sind nicht offiziell dokumentiert; Änderungen
/// sollen nur hier und in den DTOs Arbeit machen.
/// </summary>
/// <remarks>
/// Jede Methode ruft genau einen Endpunkt ab und wirft bei Fehlern <see cref="ToyotaApiException"/>.
/// Umsetzungen: <see cref="ToyotaApiClient"/> (HTTP) und <see cref="FakeToyotaApiClient"/> (JSON-Dateien),
/// Auswahl über <c>Toyota:Mode</c>.
/// </remarks>
public interface IToyotaApiClient
{
    Task<ElectricStatus> GetElectricStatusAsync(CancellationToken ct);

    Task<Telemetry> GetTelemetryAsync(CancellationToken ct);

    Task<LocationInfo> GetLocationAsync(CancellationToken ct);

    Task<VehicleStatus> GetVehicleStatusAsync(CancellationToken ct);

    Task<VehicleHealth> GetVehicleHealthAsync(CancellationToken ct);

    Task<ClimateStatus> GetClimateStatusAsync(CancellationToken ct);

    Task<ServiceHistorySummary> GetServiceHistoryAsync(CancellationToken ct);

    /// <summary>Alle Benachrichtigungen, über die Gruppen der Antwort hinweg in Originalreihenfolge (neueste zuerst).</summary>
    Task<IReadOnlyList<Notification>> GetNotificationsAsync(CancellationToken ct);
}

/// <summary>Die abgefragten Endpunkte; Pfade stehen in <see cref="ToyotaApiPaths"/>.</summary>
public enum ToyotaEndpoint
{
    ElectricStatus,
    Telemetry,
    Location,
    VehicleStatus,
    VehicleHealth,
    ClimateStatus,
    ServiceHistory,
    NotificationHistory,
}
