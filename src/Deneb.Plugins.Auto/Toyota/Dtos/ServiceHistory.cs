namespace Deneb.Plugins.Auto.Toyota.Dtos;

/// <summary>Werkstattbesuche. <c>GET /v1/servicehistory/vehicle/summary</c></summary>
public sealed record ServiceHistorySummary(IReadOnlyList<ServiceHistoryEntry>? ServiceHistories);

/// <param name="ServiceCategory">"RPR" = Reparatur, "VDE" = vermutlich Fahrzeugübergabe (prüfen).</param>
/// <param name="Mileage">Kilometerstand; kommt als String ("10") und wird als Zahl gelesen.</param>
public sealed record ServiceHistoryEntry(
    string? ServiceHistoryId,
    DateOnly? ServiceDate,
    string? ServiceCategory,
    string? ServiceProvider,
    int? Mileage,
    string? Unit,
    string? Notes,
    bool? CustomerCreatedRecord);
