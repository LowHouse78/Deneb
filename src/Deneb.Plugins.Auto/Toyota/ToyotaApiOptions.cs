namespace Deneb.Plugins.Auto.Toyota;

public enum ToyotaApiMode
{
    /// <summary>HTTP-Abruf über <see cref="ToyotaApiClient"/>.</summary>
    Live,

    /// <summary>Liest JSON-Dateien aus <see cref="ToyotaApiOptions.FakeDataPath"/> (<see cref="FakeToyotaApiClient"/>).</summary>
    Fake,
}

/// <summary>
/// Konfigurationsabschnitt <c>Toyota</c>.
/// Zugangsdaten (<see cref="Headers"/>) gehören nie in eine versionierte appsettings-Datei, sondern in
/// <c>dotnet user-secrets</c> (Entwicklung) bzw. Umgebungsvariablen (<c>Toyota__Headers__Authorization</c>).
/// </summary>
public sealed class ToyotaApiOptions
{
    public const string SectionName = "Toyota";

    public ToyotaApiMode Mode { get; set; } = ToyotaApiMode.Live;

    /// <summary>Ordner mit den Beispielantworten für <see cref="ToyotaApiMode.Fake"/>; relativ zum Content-Root des Hosts.</summary>
    public string? FakeDataPath { get; set; }

    /// <summary>Basisadresse der API (noch zu dokumentieren). Pfade aus <see cref="Paths"/> werden angehängt.</summary>
    public Uri? BaseUrl { get; set; }

    /// <summary>Header für jede Anfrage, z. B. Authorization oder API-Key. Nur über Secrets setzen.</summary>
    public Dictionary<string, string> Headers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public ToyotaApiPaths Paths { get; set; } = new();

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}

/// <summary>Pfade relativ zu <see cref="ToyotaApiOptions.BaseUrl"/>; per Konfiguration überschreibbar (<c>Toyota:Paths:Telemetry</c> …).</summary>
public sealed class ToyotaApiPaths
{
    public string? ElectricStatus { get; set; } = "/v1/vehicle/electric/status";

    public string? Telemetry { get; set; } = "/v3/telemetry";

    public string? Location { get; set; } = "/v1/location";

    /// <summary>Noch unbekannt (Service "vehicle-status-service"); muss konfiguriert werden.</summary>
    public string? VehicleStatus { get; set; }

    public string? VehicleHealth { get; set; } = "/v1/vehiclehealth/status";

    public string? ClimateStatus { get; set; } = "/v1/vehicle/climate-status";

    public string? ServiceHistory { get; set; } = "/v1/servicehistory/vehicle/summary";

    public string? NotificationHistory { get; set; } = "/v2/notification/history";

    public string? For(ToyotaEndpoint endpoint) => endpoint switch
    {
        ToyotaEndpoint.ElectricStatus => ElectricStatus,
        ToyotaEndpoint.Telemetry => Telemetry,
        ToyotaEndpoint.Location => Location,
        ToyotaEndpoint.VehicleStatus => VehicleStatus,
        ToyotaEndpoint.VehicleHealth => VehicleHealth,
        ToyotaEndpoint.ClimateStatus => ClimateStatus,
        ToyotaEndpoint.ServiceHistory => ServiceHistory,
        ToyotaEndpoint.NotificationHistory => NotificationHistory,
        _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
    };
}
