/*
 * Kachel- und Detaildaten des PV-Plugins, wie sie das Backend liefert
 * (C#: src/Deneb.Plugins.Pv/Model/PvViewModels.cs, Beispiele: docs/api/pv-*.json).
 * Leistungen in W, Energien in Wh, Zeiten als ISO-8601-Strings.
 * Vorzeichen: gridW + = Bezug, − = Einspeisung; batteryW + = Entladen, − = Laden.
 */

export type InverterState = 'Startup' | 'Running' | 'Standby' | 'Bootloading' | 'Error' | 'Unknown';

export interface PvPowerNow {
  readonly measuredAt: string | null;
  readonly pvW: number | null;
  /** Hausverbrauch = Netz + Wechselstromleistung aller Wechselrichter; null ohne Anlage mit Zähler. */
  readonly loadW: number | null;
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
  readonly loadW: number | null;
  readonly gridW: number | null;
  readonly batteryW: number | null;
  readonly soc: number | null;
}

export interface PvDayHistory {
  /** Mitternacht in Berlin. */
  readonly day: string;
  readonly bucketMinutes: number;
  readonly recordedFrom: string | null;
  readonly pvWh: number | null;
  readonly loadWh: number | null;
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
  readonly systems: readonly PvSystemInfo[];
  readonly today: PvDayHistory;
  readonly sources: readonly PvSourceStatus[];
}
