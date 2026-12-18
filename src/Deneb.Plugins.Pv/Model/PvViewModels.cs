using Deneb.Plugins.Pv.Fronius;

namespace Deneb.Plugins.Pv.Model;

// Antworten von GET /api/plugins/pv/tile und …/detail (JSON: camelCase, Enums als String, Zeiten UTC).
// Leistungen in W (gerundet), Energien in Wh. Vorzeichen: gridW + = Bezug, − = Einspeisung;
// batteryW + = Entladen, − = Laden. Formatierung (W/kW, Uhrzeiten in Europe/Berlin) macht Angular.
// Momentanwerte sind null, solange keine Anlage mit den nötigen Daten erreichbar ist.

/// <summary>Kachel auf dem Startbildschirm (2×1).</summary>
/// <param name="FetchedAt">Letzter erfolgreicher Abruf irgendeiner Anlage.</param>
/// <param name="EnergyTodayWh">Ertrag heute laut Wechselrichtern (Summe aller Anlagen).</param>
/// <param name="SystemCount">Konfigurierte Anlagen.</param>
/// <param name="SystemsReachable">Davon mit aktuellen Messwerten.</param>
public sealed record PvTileData(
    DateTimeOffset FetchedAt,
    PvPowerNow Now,
    long? EnergyTodayWh,
    int SystemCount,
    int SystemsReachable);

/// <summary>Detailansicht Photovoltaik.</summary>
/// <param name="Sources">Abrufstatus je Anlage und Endpunkt – zeigt, welche Teile veraltet sind oder fehlen.</param>
public sealed record PvDetailData(
    DateTimeOffset FetchedAt,
    PvPowerNow Now,
    PvEnergyTotals Energy,
    PvBatteryInfo? Battery,
    IReadOnlyList<PvSystemInfo> Systems,
    PvDayHistory Today,
    IReadOnlyList<PvSourceStatus> Sources);

/// <summary>Momentanwerte über alle Anlagen.</summary>
/// <param name="MeasuredAt">Abrufzeit der jüngsten berücksichtigten Messung.</param>
/// <param name="PvW">PV-Leistung aller erreichbaren Anlagen.</param>
/// <param name="LoadW">
/// Hausverbrauch = Netz am Zähler + Wechselstromleistung aller Wechselrichter. <c>null</c> ohne Anlage mit Zähler.
/// </param>
/// <param name="GridW">Netz: + Bezug, − Einspeisung; <c>null</c> ohne Anlage mit Zähler.</param>
/// <param name="BatteryW">Akku: + Entladen, − Laden; <c>null</c> ohne Speicher.</param>
/// <param name="BatterySoc">Ladestand in %.</param>
/// <param name="AutarkyPercent">Anteil des Verbrauchs, der gerade nicht aus dem Netz kommt.</param>
/// <param name="SelfConsumptionPercent">Anteil der PV-Leistung, der gerade nicht eingespeist wird.</param>
/// <param name="Complete"><c>false</c>, wenn mindestens eine Anlage fehlt – Summen sind dann zu niedrig.</param>
public sealed record PvPowerNow(
    DateTimeOffset? MeasuredAt,
    int? PvW,
    int? LoadW,
    int? GridW,
    int? BatteryW,
    double? BatterySoc,
    int? AutarkyPercent,
    int? SelfConsumptionPercent,
    bool Complete);

/// <summary>Erträge laut Wechselrichtern (Wechselstrom), Summe aller Anlagen mit Daten.</summary>
public sealed record PvEnergyTotals(long? TodayWh, long? YearWh, long? TotalWh);

/// <param name="SystemId">Anlage, an der der Speicher hängt.</param>
/// <param name="PowerW">+ Entladen, − Laden.</param>
/// <param name="Mode">Betriebsart deutsch („Normalbetrieb“, „Fast leer“); bei unbekanntem Wert der API-Wert.</param>
/// <param name="RawMode">API-Wert, z. B. "nearly depleted".</param>
/// <param name="CapacityWh">Nutzbare Kapazität.</param>
/// <param name="Model">Hersteller und Modell, z. B. „LG-Chem Resu H“.</param>
public sealed record PvBatteryInfo(
    string SystemId,
    double? Soc,
    int? PowerW,
    string? Mode,
    string? RawMode,
    int? CapacityWh,
    double? CellTemperatureC,
    string? Model);

/// <summary>Eine Anlage (Datamanager).</summary>
/// <param name="Reachable">Momentanwerte sind aktuell (siehe <c>Pv:StaleAfter</c>).</param>
/// <param name="MeasuredAt">Letzter erfolgreicher Abruf des Leistungsflusses.</param>
/// <param name="Mode">API-Wert, z. B. "bidirectional", "produce-only".</param>
/// <param name="PvW">PV-Leistung (nur wenn erreichbar).</param>
/// <param name="AcPowerW">Wechselstromleistung der Wechselrichter, − = Aufnahme (nur wenn erreichbar).</param>
/// <param name="EnergyTodayWh">Ertrag heute; <c>null</c>, wenn der letzte Abruf nicht von heute ist.</param>
public sealed record PvSystemInfo(
    string Id,
    string Name,
    bool Reachable,
    DateTimeOffset? MeasuredAt,
    string? Mode,
    bool HasMeter,
    bool HasBattery,
    int? PvW,
    int? AcPowerW,
    long? EnergyTodayWh,
    long? EnergyTotalWh,
    IReadOnlyList<PvInverterInfo> Inverters);

public enum InverterState
{
    /// <summary>StatusCode 0–6.</summary>
    Startup,

    /// <summary>StatusCode 7.</summary>
    Running,

    /// <summary>StatusCode 8.</summary>
    Standby,

    /// <summary>StatusCode 9.</summary>
    Bootloading,

    /// <summary>StatusCode 10.</summary>
    Error,

    /// <summary>Anderer oder fehlender Code; steht in <see cref="PvInverterInfo.StatusCode"/>.</summary>
    Unknown,
}

/// <param name="Key">Geräte-Nummer im Datamanager ("1").</param>
/// <param name="PowerW">Wechselstromleistung (nur wenn die Anlage erreichbar ist).</param>
/// <param name="PeakPowerW">Installierte PV-Leistung laut Konfiguration.</param>
/// <param name="ErrorCode">0 = kein Fehler.</param>
public sealed record PvInverterInfo(
    string Key,
    int? PowerW,
    int? PeakPowerW,
    InverterState State,
    int? StatusCode,
    int? ErrorCode);

/// <summary>Tagesverlauf aus eigener Aufzeichnung (Mittelwerte je <see cref="BucketMinutes"/> Minuten).</summary>
/// <param name="Day">Beginn des Tages in Europe/Berlin.</param>
/// <param name="RecordedFrom">Erster Messpunkt des Tages; später als <see cref="Day"/>, wenn die Aufzeichnung lückenhaft beginnt.</param>
/// <param name="PvWh">PV-Energie seit <see cref="RecordedFrom"/> (aus den Mittelwerten berechnet).</param>
/// <param name="AutarkyPercent">Anteil des Verbrauchs, der nicht aus dem Netz kam.</param>
/// <param name="SelfConsumptionPercent">Anteil der PV-Energie, der nicht eingespeist wurde.</param>
/// <param name="Points">Aufsteigend; der letzte Punkt kann noch laufen.</param>
public sealed record PvDayHistory(
    DateTimeOffset Day,
    int BucketMinutes,
    DateTimeOffset? RecordedFrom,
    long? PvWh,
    long? LoadWh,
    long? ImportWh,
    long? ExportWh,
    int? AutarkyPercent,
    int? SelfConsumptionPercent,
    IReadOnlyList<PvHistoryPoint> Points);

/// <param name="At">Beginn des Zeitabschnitts.</param>
/// <param name="GridW">Mittel aus Bezug − Einspeisung.</param>
/// <param name="BatteryW">Mittel aus Entladen − Laden.</param>
public sealed record PvHistoryPoint(DateTimeOffset At, int? PvW, int? LoadW, int? GridW, int? BatteryW, double? Soc);

/// <param name="LastSuccess">Letzter erfolgreicher Abruf; <c>null</c> = noch nie.</param>
/// <param name="LastError">Fehler des letzten Abrufs; <c>null</c> = erfolgreich.</param>
public sealed record PvSourceStatus(string SystemId, FroniusEndpoint Endpoint, DateTimeOffset? LastSuccess, string? LastError);
