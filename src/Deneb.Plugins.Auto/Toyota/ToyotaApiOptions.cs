namespace Deneb.Plugins.Auto.Toyota;

public enum ToyotaApiMode
{
    /// <summary>HTTP-Abruf über <see cref="ToyotaApiClient"/>.</summary>
    Live,

    /// <summary>Liest JSON-Dateien aus <see cref="ToyotaApiOptions.FakeDataPath"/> (<see cref="FakeToyotaApiClient"/>).</summary>
    Fake,
}

/// <summary>
/// Konfigurationsabschnitt <c>Toyota</c>: API der MyToyota-App (Toyota Connected Europe).
/// </summary>
/// <remarks>
/// Ablauf und Konstanten wie im Open-Source-Projekt pytoyoda. Zugangsdaten (<see cref="Username"/>,
/// <see cref="Password"/>, <see cref="ApiKey"/>) gehören nie in eine versionierte appsettings-Datei, sondern in
/// <c>dotnet user-secrets --project src/Deneb.Host</c> (Entwicklung) bzw. Umgebungsvariablen (<c>Toyota__Password</c>).
/// </remarks>
public sealed class ToyotaApiOptions
{
    public const string SectionName = "Toyota";

    public ToyotaApiMode Mode { get; set; } = ToyotaApiMode.Live;

    /// <summary>Ordner mit den Beispielantworten für <see cref="ToyotaApiMode.Fake"/>; relativ zum Content-Root des Hosts.</summary>
    public string? FakeDataPath { get; set; }

    /// <summary>E-Mail-Adresse des MyToyota-Kontos. Nur über Secrets setzen.</summary>
    public string? Username { get; set; }

    /// <summary>Passwort des MyToyota-Kontos. Nur über Secrets setzen.</summary>
    public string? Password { get; set; }

    /// <summary>API-Key der MyToyota-App (Header <c>x-api-key</c>). Nur über Secrets setzen.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Fahrzeug; leer = erstes Fahrzeug des Kontos (aus <see cref="ToyotaApiPaths.Vehicles"/>). Nur über Secrets setzen.</summary>
    public string? Vin { get; set; }

    /// <summary>Basisadresse der Fahrzeug-API. Pfade aus <see cref="Paths"/> werden angehängt.</summary>
    public Uri? BaseUrl { get; set; } = new("https://ctpa-oneapi.tceu-ctp-prd.toyotaconnectedeurope.io");

    /// <summary>Anmeldedienst (ForgeRock, Realm <c>tme</c>).</summary>
    public Uri LoginUrl { get; set; } = new("https://b2c-login.toyota-europe.com");

    /// <summary><c>T</c> = Toyota, <c>L</c> = Lexus.</summary>
    public string Brand { get; set; } = "T";

    /// <summary>
    /// Version der App, die die API erwartet (Header <c>x-appversion</c> und Schlüssel für <c>x-client-ref</c>).
    /// Toyota weist ältere Versionen ab („… is not allowed“, seit 16.12.2026 alles unter 2.26.1).
    /// </summary>
    public string AppVersion { get; set; } = "2.26.1";

    /// <summary>Betriebssystem der App (Header <c>x-osname</c>, Pflicht seit 16.12.2026) und dessen Version.</summary>
    public string OsName { get; set; } = "Android";

    public string OsVersion { get; set; } = "14";

    public string Region { get; set; } = "EU";

    /// <summary>Zusätzliche Header für jede API-Anfrage (überschreiben gleichnamige Standard-Header).</summary>
    public Dictionary<string, string> Headers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public ToyotaApiPaths Paths { get; set; } = new();

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Nach einer fehlgeschlagenen Anmeldung so lange nicht erneut versuchen (Schutz vor Kontosperre).</summary>
    public TimeSpan LoginRetryDelay { get; set; } = TimeSpan.FromMinutes(10);
}

/// <summary>Pfade relativ zu <see cref="ToyotaApiOptions.BaseUrl"/>; per Konfiguration überschreibbar (<c>Toyota:Paths:Telemetry</c> …).</summary>
public sealed class ToyotaApiPaths
{
    /// <summary>Fahrzeuge des Kontos (liefert die VIN).</summary>
    public string? Vehicles { get; set; } = "/v2/vehicle/guid";

    public string? ElectricStatus { get; set; } = "/v1/vehicle/electric/status";

    /// <summary>Auftrag an das Fahrzeug, seinen Ladestand zu melden (POST). Leer = nie fragen.</summary>
    public string? ElectricStatusRequest { get; set; } = "/v2/remote/electric/realtime-status";

    public string? Telemetry { get; set; } = "/v3/telemetry";

    public string? Location { get; set; } = "/v1/location";

    /// <summary>Türen, Fenster, Licht (Service <c>vehicle-status-service</c>).</summary>
    public string? VehicleStatus { get; set; } = "/v1/vehicle/status";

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
