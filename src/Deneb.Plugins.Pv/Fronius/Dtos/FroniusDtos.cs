using System.Text.Json.Serialization;

namespace Deneb.Plugins.Pv.Fronius.Dtos;

// Typen für die Antworten der lokalen Fronius Solar API v1, abgeleitet aus echten Antworten eines
// Hybrid-Datamanagers (Solar API 1.8-1) und einer Datamanager-Karte (1.5-16), anonymisiert unter
// tests/Deneb.Plugins.Pv.Tests/Fixtures/fronius/.
// Alle Felder sind nullable: Je nach Gerät und Tageszeit fehlen Werte oder sind null (z. B. P_Akku ohne Speicher).
// Leistungen in W, Energien in Wh. Vorzeichen wie in der API: P_Grid + = Bezug, − = Einspeisung;
// P_Akku + = Entladen, − = Laden; P (Wechselrichter) − = nimmt Wechselstrom auf (Hybrid lädt den Akku).
// Seriennummern, Gerätekennungen und der Anlagenname werden bewusst nicht gelesen.

/// <summary>Hülle jeder Antwort: <c>{ "Head": { "Status": …, "Timestamp": … }, "Body": { "Data": … } }</c>.</summary>
internal sealed record FroniusEnvelope<T>(FroniusHead? Head, FroniusBody<T>? Body);

internal sealed record FroniusHead(FroniusStatus? Status, DateTimeOffset? Timestamp);

/// <param name="Code">0 = OK; alles andere ist ein Fehler des Datamanagers.</param>
internal sealed record FroniusStatus(int? Code, string? Reason);

internal sealed record FroniusBody<T>(T? Data);

/// <summary>Nutzdaten einer Antwort plus Zeitstempel des Datamanagers (Ortszeit des Geräts mit Offset).</summary>
public sealed record FroniusResponse<T>(T Data, DateTimeOffset? Timestamp);

/// <summary><c>GetPowerFlowRealtimeData.fcgi</c>: Leistungsfluss der Anlage.</summary>
/// <param name="Inverters">Wechselrichter dieses Datamanagers, Schlüssel = Geräte-Nummer ("1").</param>
public sealed record PowerFlow(
    PowerFlowSite? Site,
    IReadOnlyDictionary<string, PowerFlowInverter>? Inverters,
    string? Version);

/// <param name="Mode">z. B. "bidirectional" (mit Zähler und Akku), "produce-only" (nur Erzeugung).</param>
/// <param name="PvPower">PV-Leistung (Gleichstrom) aller Wechselrichter dieses Datamanagers; nachts oft null.</param>
/// <param name="GridPower">Netz am Zähler: + Bezug, − Einspeisung; null ohne Zähler.</param>
/// <param name="BatteryPower">Akku: + Entladen, − Laden; null ohne Speicher.</param>
/// <param name="LoadPower">
/// Verbrauch aus Sicht dieses Datamanagers (− = Verbrauch). Erzeugung anderer Anlagen kennt er nicht;
/// deshalb wird der Hausverbrauch selbst berechnet.
/// </param>
/// <param name="EnergyDay">Ertrag heute (Wechselstrom) in Wh.</param>
/// <param name="MeterLocation">z. B. "grid" (Zähler am Netzanschluss), "load", "unknown".</param>
public sealed record PowerFlowSite(
    string? Mode,
    [property: JsonPropertyName("P_PV")] double? PvPower,
    [property: JsonPropertyName("P_Grid")] double? GridPower,
    [property: JsonPropertyName("P_Akku")] double? BatteryPower,
    [property: JsonPropertyName("P_Load")] double? LoadPower,
    [property: JsonPropertyName("E_Day")] double? EnergyDay,
    [property: JsonPropertyName("E_Year")] double? EnergyYear,
    [property: JsonPropertyName("E_Total")] double? EnergyTotal,
    [property: JsonPropertyName("Meter_Location")] string? MeterLocation,
    [property: JsonPropertyName("rel_Autonomy")] double? RelativeAutonomy,
    [property: JsonPropertyName("rel_SelfConsumption")] double? RelativeSelfConsumption,
    bool? BatteryStandby);

/// <param name="DeviceType">Fronius-Gerätetyp (DT), z. B. 99.</param>
/// <param name="Power">Wechselstromleistung: + Abgabe, − Aufnahme.</param>
/// <param name="StateOfCharge">Ladestand des angeschlossenen Akkus in %.</param>
/// <param name="BatteryMode">z. B. "normal", "nearly depleted".</param>
public sealed record PowerFlowInverter(
    [property: JsonPropertyName("DT")] int? DeviceType,
    [property: JsonPropertyName("P")] double? Power,
    [property: JsonPropertyName("SOC")] double? StateOfCharge,
    [property: JsonPropertyName("Battery_Mode")] string? BatteryMode,
    [property: JsonPropertyName("E_Day")] double? EnergyDay,
    [property: JsonPropertyName("E_Year")] double? EnergyYear,
    [property: JsonPropertyName("E_Total")] double? EnergyTotal);

/// <summary><c>GetInverterInfo.cgi</c>: ein Wechselrichter.</summary>
/// <param name="StatusCode">0–6 Start, 7 in Betrieb, 8 Standby, 9 Bootloader, 10 Fehler.</param>
/// <param name="ErrorCode">0 = kein Fehler.</param>
/// <param name="PeakPower">Installierte PV-Leistung laut Konfiguration in W.</param>
public sealed record InverterInfo(
    [property: JsonPropertyName("DT")] int? DeviceType,
    int? StatusCode,
    int? ErrorCode,
    [property: JsonPropertyName("PVPower")] double? PeakPower,
    int? Show);

/// <summary><c>GetStorageRealtimeData.cgi?Scope=System</c>: ein Batteriespeicher.</summary>
public sealed record StorageDevice(StorageController? Controller);

/// <param name="CapacityMaximum">Nutzbare Kapazität in Wh.</param>
/// <param name="DesignedCapacity">Nennkapazität in Wh.</param>
/// <param name="StateOfCharge">Ladestand in %.</param>
/// <param name="CellTemperature">Zelltemperatur in °C.</param>
public sealed record StorageController(
    [property: JsonPropertyName("Capacity_Maximum")] double? CapacityMaximum,
    double? DesignedCapacity,
    [property: JsonPropertyName("StateOfCharge_Relative")] double? StateOfCharge,
    [property: JsonPropertyName("Temperature_Cell")] double? CellTemperature,
    StorageDetails? Details);

/// <summary>Hersteller und Modell; die Seriennummer wird nicht gelesen.</summary>
public sealed record StorageDetails(string? Manufacturer, string? Model);
