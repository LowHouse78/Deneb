namespace Deneb.Plugins.Auto.Toyota.Dtos;

/// <summary>Klimatisierung, nur Anzeige. <c>GET /v1/vehicle/climate-status</c></summary>
/// <param name="Status">z. B. "stopped".</param>
public sealed record ClimateStatus(string? Status);
