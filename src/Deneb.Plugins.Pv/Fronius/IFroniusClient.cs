using Deneb.Plugins.Pv.Fronius.Dtos;

namespace Deneb.Plugins.Pv.Fronius;

/// <summary>
/// Zugang zur lokalen Fronius Solar API v1 eines Datamanagers (JSON über HTTP, ohne Anmeldung, nur lesend).
/// </summary>
/// <remarks>
/// Jede Methode ruft genau einen Endpunkt ab und wirft bei Fehlern <see cref="FroniusException"/>.
/// Umsetzungen: <see cref="FroniusHttpClient"/> (Heimnetz) und <see cref="FakeFroniusClient"/> (JSON-Dateien),
/// Auswahl über <c>Fronius:Mode</c>.
/// </remarks>
public interface IFroniusClient
{
    /// <summary>Leistungsfluss der Anlage: PV, Netz, Akku, Wechselrichter, Tageserträge.</summary>
    Task<FroniusResponse<PowerFlow>> GetPowerFlowAsync(FroniusSystemOptions system, CancellationToken ct);

    /// <summary>Wechselrichter der Anlage (Status, Fehlercode, Nennleistung), Schlüssel = Geräte-Nummer.</summary>
    Task<FroniusResponse<IReadOnlyDictionary<string, InverterInfo>>> GetInverterInfoAsync(FroniusSystemOptions system, CancellationToken ct);

    /// <summary>
    /// Batteriespeicher der Anlage, Schlüssel = Geräte-Nummer. Ältere Datamanager ohne Speicher kennen den Endpunkt
    /// nicht (HTTP 404); deshalb nur für Anlagen mit Akku abfragen.
    /// </summary>
    Task<FroniusResponse<IReadOnlyDictionary<string, StorageDevice>>> GetStorageAsync(FroniusSystemOptions system, CancellationToken ct);
}

/// <summary>Die abgefragten Endpunkte der Solar API.</summary>
public enum FroniusEndpoint
{
    PowerFlow,
    InverterInfo,
    Storage,
}

public static class FroniusEndpoints
{
    /// <summary>Pfad relativ zur Adresse des Datamanagers.</summary>
    public static string PathFor(FroniusEndpoint endpoint) => endpoint switch
    {
        FroniusEndpoint.PowerFlow => "solar_api/v1/GetPowerFlowRealtimeData.fcgi",
        FroniusEndpoint.InverterInfo => "solar_api/v1/GetInverterInfo.cgi",
        FroniusEndpoint.Storage => "solar_api/v1/GetStorageRealtimeData.cgi?Scope=System",
        _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
    };

    /// <summary>Dateiname im Fake-Modus und in <c>samples/fronius/&lt;anlage&gt;/</c>.</summary>
    public static string FileNameFor(FroniusEndpoint endpoint) => endpoint switch
    {
        FroniusEndpoint.PowerFlow => "GetPowerFlowRealtimeData.json",
        FroniusEndpoint.InverterInfo => "GetInverterInfo.json",
        FroniusEndpoint.Storage => "GetStorageRealtimeData.json",
        _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
    };
}
