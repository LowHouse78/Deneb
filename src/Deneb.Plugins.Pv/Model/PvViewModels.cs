using Deneb.Plugins.Pv.Fronius;

namespace Deneb.Plugins.Pv.Model;

// Antworten von GET /api/plugins/pv/tile und …/detail (JSON: camelCase, Enums als String, Zeiten UTC).
// Leistungen in W (gerundet), Energien in Wh. Vorzeichen: gridW + = Bezug, − = Einspeisung;
// batteryW + = Entladen, − = Laden. Formatierung (W/kW, Uhrzeiten in Europe/Berlin) macht Angular.
// Momentanwerte sind null, solange keine Anlage mit den nötigen Daten erreichbar ist.
// Fahrzeug (Wallbox) wie in Solar.web als eigener Verbraucher: loadW = Haus + Fahrzeug, homeW = ohne Fahrzeug.

/// <summary>Kachel auf dem Startbildschirm (2×1).</summary>
/// <param name="FetchedAt">Letzter erfolgreicher Abruf irgendeiner Anlage.</param>
/// <param name="EnergyTodayWh">Ertrag heute laut Wechselrichtern (Summe aller Anlagen).</param>
/// <param name="SystemCount">Konfigurierte Anlagen.</param>
/// <param name="SystemsReachable">Davon mit aktuellen Messwerten.</param>
/// <param name="Vehicle">Wallbox; <c>null</c>, wenn keine eingerichtet ist.</param>
public sealed record PvTileData(
    DateTimeOffset FetchedAt,
    PvPowerNow Now,
    long? EnergyTodayWh,
    int SystemCount,
    int SystemsReachable,
    PvVehicleSummary? Vehicle);

/// <summary>Detailansicht Photovoltaik.</summary>
/// <param name="Sources">Abrufstatus je Anlage und Endpunkt – zeigt, welche Teile veraltet sind oder fehlen.</param>
public sealed record PvDetailData(
    DateTimeOffset FetchedAt,
    PvPowerNow Now,
    PvEnergyTotals Energy,
    PvBatteryInfo? Battery,
    PvVehicleInfo? Vehicle,
    IReadOnlyList<PvSystemInfo> Systems,
    PvDayHistory Today,
    IReadOnlyList<PvSourceStatus> Sources);

/// <summary>Momentanwerte über alle Anlagen.</summary>
/// <param name="MeasuredAt">Abrufzeit der jüngsten berücksichtigten Messung.</param>
/// <param name="PvW">PV-Leistung aller erreichbaren Anlagen.</param>
/// <param name="LoadW">
/// Gesamtverbrauch = Netz am Zähler + Wechselstromleistung aller Wechselrichter (Haus und Fahrzeug).
/// <c>null</c> ohne Anlage mit Zähler.
/// </param>
/// <param name="HomeW">Hausverbrauch ohne Fahrzeug = <paramref name="LoadW"/> − <paramref name="VehicleW"/>, nie unter 0.</param>
/// <param name="VehicleW">Ladeleistung der Wallbox; <c>null</c> ohne Wallbox oder ohne aktuelle Werte.</param>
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
    int? HomeW,
    int? VehicleW,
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

/// <summary>Zustand an der Wallbox (Wattpilot, Wert <c>car</c>).</summary>
public enum VehicleChargeState
{
    /// <summary>1: kein Fahrzeug angesteckt.</summary>
    NoCar,

    /// <summary>2: lädt.</summary>
    Charging,

    /// <summary>3: angesteckt, lädt gerade nicht (wartet auf PV-Überschuss, Zeitplan oder das Fahrzeug).</summary>
    Waiting,

    /// <summary>4: fertig geladen, noch angesteckt.</summary>
    Complete,

    /// <summary>5: Fehler an der Wallbox.</summary>
    Error,

    /// <summary>Keine aktuelle Verbindung zur Wallbox.</summary>
    Offline,

    /// <summary>Anderer oder fehlender Wert; steht in <see cref="PvVehicleInfo.CarState"/>.</summary>
    Unknown,
}

/// <summary>Wallbox auf der Kachel.</summary>
/// <param name="PowerW">Ladeleistung; <c>null</c> ohne aktuelle Werte.</param>
/// <param name="SessionWh">Geladen seit dem Anstecken.</param>
public sealed record PvVehicleSummary(VehicleChargeState State, int? PowerW, long? SessionWh);

/// <summary>Wallbox in der Detailansicht.</summary>
/// <param name="Name">Anzeigename (<c>Wattpilot:Name</c>).</param>
/// <param name="Connected">Verbunden und angemeldet; sonst sind die Werte der letzte bekannte Stand.</param>
/// <param name="MeasuredAt">Letzte Meldung der Wallbox.</param>
/// <param name="CarState">Rohwert <c>car</c>.</param>
/// <param name="Phases">Phasen mit Strom (nur beim Laden).</param>
/// <param name="CurrentA">Höchster Strom der Phasen (nur beim Laden).</param>
/// <param name="AllowedCurrentA">Strom, mit dem gerade geladen werden darf.</param>
/// <param name="SessionWh">Geladen seit dem Anstecken (Zähler der Wallbox).</param>
/// <param name="TodayWh">Heute geladen, aus der eigenen Aufzeichnung.</param>
/// <param name="TotalWh">Zählerstand der Wallbox.</param>
/// <param name="Mode">Lademodus deutsch („Eco“, „Nächste Fahrt“, „Standard“).</param>
/// <param name="ErrorCode">0 = kein Fehler.</param>
/// <param name="Device">Gerät und Firmware, z. B. „Wattpilot Flex · Firmware 42.7“.</param>
/// <param name="LastError">Grund der Trennung, solange keine Verbindung besteht.</param>
public sealed record PvVehicleInfo(
    string Name,
    bool Connected,
    DateTimeOffset? MeasuredAt,
    VehicleChargeState State,
    int? CarState,
    int? PowerW,
    int? Phases,
    double? CurrentA,
    int? AllowedCurrentA,
    long? SessionWh,
    long? TodayWh,
    long? TotalWh,
    string? Mode,
    int? ErrorCode,
    string? Device,
    string? LastError);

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

/// <summary>Woher die Punkte eines Tagesverlaufs stammen.</summary>
public enum PvHistorySource
{
    /// <summary>Eigene Aufzeichnung.</summary>
    Recorded,

    /// <summary>Archiv der Datamanager.</summary>
    Archive,

    /// <summary>Eigene Aufzeichnung, Lücken aus dem Archiv.</summary>
    Mixed,
}

/// <summary>Ein vergangener Tag (<c>GET /api/plugins/pv/detail/{yyyy-MM-dd}</c>).</summary>
/// <param name="History">Tagesverlauf; ohne Punkte, wenn es für den Tag keine Daten gibt.</param>
/// <param name="SystemsWithoutData">Namen der Anlagen, deren Archiv für den Tag nichts enthält (Summen ohne sie).</param>
/// <param name="FailedSystems">Namen der Anlagen, deren Archiv gerade nicht abrufbar war; der Verlauf hat dann Lücken.</param>
public sealed record PvPastDay(
    PvDayHistory History,
    IReadOnlyList<string> SystemsWithoutData,
    IReadOnlyList<string> FailedSystems);

/// <summary>Tagesverlauf (Mittelwerte je <see cref="BucketMinutes"/> Minuten).</summary>
/// <param name="Day">Beginn des Tages in Europe/Berlin.</param>
/// <param name="DayEnd">Beginn des nächsten Tages (bei der Zeitumstellung nach 23 oder 25 Stunden).</param>
/// <param name="Source">Herkunft der Punkte; <c>null</c> ohne Punkte.</param>
/// <param name="RecordedFrom">Erster Messpunkt des Tages; später als <see cref="Day"/>, wenn die Aufzeichnung lückenhaft beginnt.</param>
/// <param name="PvWh">PV-Energie seit <see cref="RecordedFrom"/> (aus den Mittelwerten berechnet).</param>
/// <param name="LoadWh">Gesamtverbrauch (Haus und Fahrzeug).</param>
/// <param name="VehicleWh">Davon Fahrzeug; <c>null</c>, wenn an dem Tag keine Wallbox-Werte aufgezeichnet wurden.</param>
/// <param name="AutarkyPercent">Anteil des Verbrauchs, der nicht aus dem Netz kam.</param>
/// <param name="SelfConsumptionPercent">Anteil der PV-Energie, der nicht eingespeist wurde.</param>
/// <param name="Points">Aufsteigend; der letzte Punkt kann noch laufen.</param>
public sealed record PvDayHistory(
    DateTimeOffset Day,
    DateTimeOffset DayEnd,
    PvHistorySource? Source,
    int BucketMinutes,
    DateTimeOffset? RecordedFrom,
    long? PvWh,
    long? LoadWh,
    long? VehicleWh,
    long? ImportWh,
    long? ExportWh,
    int? AutarkyPercent,
    int? SelfConsumptionPercent,
    IReadOnlyList<PvHistoryPoint> Points);

/// <param name="At">Beginn des Zeitabschnitts.</param>
/// <param name="LoadW">Gesamtverbrauch.</param>
/// <param name="HomeW">Hausverbrauch ohne Fahrzeug.</param>
/// <param name="VehicleW">Fahrzeug; <c>null</c> ohne Wallbox-Werte in diesem Abschnitt.</param>
/// <param name="GridW">Mittel aus Bezug − Einspeisung.</param>
/// <param name="BatteryW">Mittel aus Entladen − Laden.</param>
public sealed record PvHistoryPoint(
    DateTimeOffset At, int? PvW, int? LoadW, int? HomeW, int? VehicleW, int? GridW, int? BatteryW, double? Soc);

/// <param name="LastSuccess">Letzter erfolgreicher Abruf; <c>null</c> = noch nie.</param>
/// <param name="LastError">Fehler des letzten Abrufs; <c>null</c> = erfolgreich.</param>
public sealed record PvSourceStatus(string SystemId, FroniusEndpoint Endpoint, DateTimeOffset? LastSuccess, string? LastError);
