/*
 * Kachel- und Detaildaten des PV-Plugins, wie sie das Backend liefert
 * (C#: src/Deneb.Plugins.Pv/Model/PvViewModels.cs, Beispiele: docs/api/pv-*.json).
 * Leistungen in W, Energien in Wh, Zeiten als ISO-8601-Strings.
 * Vorzeichen: gridW + = Bezug, − = Einspeisung; batteryW + = Entladen, − = Laden.
 * Fahrzeug (Wallbox) wie in Solar.web als eigener Verbraucher: loadW = Haus + Fahrzeug, homeW = ohne Fahrzeug.
 */

export type InverterState = 'Startup' | 'Running' | 'Standby' | 'Bootloading' | 'Error' | 'Unknown';

/** Zustand an der Wallbox; Offline = keine aktuelle Verbindung. */
export type VehicleChargeState = 'NoCar' | 'Charging' | 'Waiting' | 'Complete' | 'Error' | 'Offline' | 'Unknown';

export interface PvPowerNow {
  readonly measuredAt: string | null;
  readonly pvW: number | null;
  /** Gesamtverbrauch = Netz + Wechselstromleistung aller Wechselrichter (Haus und Fahrzeug); null ohne Zähler. */
  readonly loadW: number | null;
  /** Hausverbrauch ohne Fahrzeug (= loadW ohne Wallbox-Werte). */
  readonly homeW: number | null;
  /** Ladeleistung der Wallbox; null ohne Wallbox oder ohne aktuelle Werte. */
  readonly vehicleW: number | null;
  readonly gridW: number | null;
  readonly batteryW: number | null;
  readonly batterySoc: number | null;
  readonly autarkyPercent: number | null;
  readonly selfConsumptionPercent: number | null;
  /** false, wenn mindestens eine Anlage fehlt (Summen zu niedrig). */
  readonly complete: boolean;
}

export interface PvTileData {
  readonly fetchedAt: string;
  readonly now: PvPowerNow;
  readonly energyTodayWh: number | null;
  readonly systemCount: number;
  readonly systemsReachable: number;
  /** Wallbox; null, wenn keine eingerichtet ist. */
  readonly vehicle: PvVehicleSummary | null;
}

export interface PvVehicleSummary {
  readonly state: VehicleChargeState;
  readonly powerW: number | null;
  /** Geladen seit dem Anstecken. */
  readonly sessionWh: number | null;
}

export interface PvVehicleInfo {
  readonly name: string;
  /** Verbunden und angemeldet; sonst ist der Rest der letzte bekannte Stand. */
  readonly connected: boolean;
  readonly measuredAt: string | null;
  readonly state: VehicleChargeState;
  readonly carState: number | null;
  readonly powerW: number | null;
  /** Phasen mit Strom, nur beim Laden. */
  readonly phases: number | null;
  /** Höchster Strom der Phasen, nur beim Laden. */
  readonly currentA: number | null;
  readonly allowedCurrentA: number | null;
  readonly sessionWh: number | null;
  /** Heute geladen, aus der eigenen Aufzeichnung. */
  readonly todayWh: number | null;
  readonly totalWh: number | null;
  /** Lademodus deutsch („Eco“, „Nächste Fahrt“, „Standard“). */
  readonly mode: string | null;
  readonly errorCode: number | null;
  /** „Wattpilot Flex · Firmware 42.7“ */
  readonly device: string | null;
  /** Grund der Trennung, solange keine Verbindung besteht. */
  readonly lastError: string | null;
}

export interface PvEnergyTotals {
  readonly todayWh: number | null;
  readonly yearWh: number | null;
  readonly totalWh: number | null;
}

export interface PvBatteryInfo {
  readonly systemId: string;
  readonly soc: number | null;
  readonly powerW: number | null;
  /** Deutsch („Normalbetrieb“), bei unbekanntem Wert der API-Wert. */
  readonly mode: string | null;
  readonly rawMode: string | null;
  readonly capacityWh: number | null;
  readonly cellTemperatureC: number | null;
  readonly model: string | null;
}

export interface PvInverterInfo {
  readonly key: string;
  readonly powerW: number | null;
  readonly peakPowerW: number | null;
  readonly state: InverterState;
  readonly statusCode: number | null;
  readonly errorCode: number | null;
}

export interface PvSystemInfo {
  readonly id: string;
  readonly name: string;
  readonly reachable: boolean;
  readonly measuredAt: string | null;
  readonly mode: string | null;
  readonly hasMeter: boolean;
  readonly hasBattery: boolean;
  readonly pvW: number | null;
  readonly acPowerW: number | null;
  readonly energyTodayWh: number | null;
  readonly energyTotalWh: number | null;
  readonly inverters: readonly PvInverterInfo[];
}

export interface PvHistoryPoint {
  /** Beginn des Zeitabschnitts. */
  readonly at: string;
  readonly pvW: number | null;
  /** Gesamtverbrauch. */
  readonly loadW: number | null;
  /** Hausverbrauch ohne Fahrzeug. */
  readonly homeW: number | null;
  /** Fahrzeug; null ohne Wallbox-Werte im Abschnitt. */
  readonly vehicleW: number | null;
  readonly gridW: number | null;
  readonly batteryW: number | null;
  readonly soc: number | null;
}

/** Herkunft der Punkte: eigene Aufzeichnung, Archiv der Wechselrichter oder beides (Lücken aus dem Archiv). */
export type PvHistorySource = 'Recorded' | 'Archive' | 'Mixed';

/** Ein vergangener Tag (`/api/plugins/pv/detail/2026-12-16`). */
export interface PvPastDay {
  readonly history: PvDayHistory;
  /** Namen der Anlagen, deren Archiv für den Tag nichts enthält (Summen ohne sie). */
  readonly systemsWithoutData: readonly string[];
  /** Namen der Anlagen, deren Archiv gerade nicht abrufbar war. */
  readonly failedSystems: readonly string[];
}

export interface PvDayHistory {
  /** Mitternacht in Berlin. */
  readonly day: string;
  /** Mitternacht am Tagesende (bei der Zeitumstellung nach 23 oder 25 Stunden). */
  readonly dayEnd: string;
  /** null ohne Punkte. */
  readonly source: PvHistorySource | null;
  readonly bucketMinutes: number;
  readonly recordedFrom: string | null;
  readonly pvWh: number | null;
  /** Gesamtverbrauch (Haus und Fahrzeug). */
  readonly loadWh: number | null;
  /** Davon Fahrzeug; null, wenn an dem Tag keine Wallbox-Werte aufgezeichnet wurden. */
  readonly vehicleWh: number | null;
  readonly importWh: number | null;
  readonly exportWh: number | null;
  readonly autarkyPercent: number | null;
  readonly selfConsumptionPercent: number | null;
  readonly points: readonly PvHistoryPoint[];
}

export interface PvSourceStatus {
  readonly systemId: string;
  readonly endpoint: string;
  readonly lastSuccess: string | null;
  readonly lastError: string | null;
}

export interface PvDetailData {
  readonly fetchedAt: string;
  readonly now: PvPowerNow;
  readonly energy: PvEnergyTotals;
  readonly battery: PvBatteryInfo | null;
  /** Wallbox; null, wenn keine eingerichtet ist. */
  readonly vehicle: PvVehicleInfo | null;
  readonly systems: readonly PvSystemInfo[];
  readonly today: PvDayHistory;
  readonly sources: readonly PvSourceStatus[];
}
