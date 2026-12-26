using System.Globalization;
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

    /// <summary>
    /// Aufgezeichnete 5-Minuten-Werte eines Kalendertags aus dem Speicher des Datamanagers. Langsam (je nach Gerät
    /// 5–15 s) und empfindlich: je Gerät immer nur eine Anfrage gleichzeitig, nicht abbrechen.
    /// </summary>
    Task<FroniusResponse<FroniusArchive>> GetArchiveAsync(FroniusSystemOptions system, DateOnly day, CancellationToken ct);
}

/// <summary>Die abgefragten Endpunkte der Solar API.</summary>
public enum FroniusEndpoint
{
    PowerFlow,
    InverterInfo,
    Storage,
    Archive,
}

public static class FroniusEndpoints
{
    /// <summary>Pfad relativ zur Adresse des Datamanagers.</summary>
    /// <param name="day">Kalendertag, nur für <see cref="FroniusEndpoint.Archive"/>.</param>
    public static string PathFor(FroniusEndpoint endpoint, DateOnly? day = null) => endpoint switch
    {
        FroniusEndpoint.PowerFlow => "solar_api/v1/GetPowerFlowRealtimeData.fcgi",
        FroniusEndpoint.InverterInfo => "solar_api/v1/GetInverterInfo.cgi",
        FroniusEndpoint.Storage => "solar_api/v1/GetStorageRealtimeData.cgi?Scope=System",
        FroniusEndpoint.Archive => ArchivePath(day ?? throw new ArgumentNullException(nameof(day))),
        _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
    };

    /// <summary>Dateiname im Fake-Modus und in <c>samples/fronius/&lt;anlage&gt;/</c>.</summary>
    public static string FileNameFor(FroniusEndpoint endpoint) => endpoint switch
    {
        FroniusEndpoint.PowerFlow => "GetPowerFlowRealtimeData.json",
        FroniusEndpoint.InverterInfo => "GetInverterInfo.json",
        FroniusEndpoint.Storage => "GetStorageRealtimeData.json",
        FroniusEndpoint.Archive => "GetArchiveData.json",
        _ => throw new ArgumentOutOfRangeException(nameof(endpoint), endpoint, null),
    };

    /// <summary>Nur das Datum ohne Uhrzeit: Uhrzeiten legt der Datamanager als UTC aus, der Tag wäre verschoben.</summary>
    private static string ArchivePath(DateOnly day)
    {
        var date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return $"solar_api/v1/GetArchiveData.cgi?Scope=System&SeriesType=Detail&HumanReadable=False&StartDate={date}&EndDate={date}"
            + string.Concat(FroniusArchiveChannels.All.Select(c => $"&Channel={c}"));
    }
}
