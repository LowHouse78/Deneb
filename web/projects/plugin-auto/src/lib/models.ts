/*
 * Kachel- und Detaildaten des Auto-Plugins, wie sie das Backend liefert
 * (C#: src/Deneb.Plugins.Auto/Model/AutoViewModels.cs, Beispiele: docs/api/auto-*.json).
 * Zeiten sind ISO-8601-Strings in UTC. Ein Abschnitt ist null, solange seine Quelle nie geantwortet hat.
 */

export type ChargingState = 'NotCharging' | 'Charging' | 'Unknown';
export type NotificationKind = 'Charging' | 'Warning' | 'Info';
export type NotificationIcon = 'charge' | 'unlock' | 'rear' | 'driver' | 'multi' | 'info';

export interface NotificationItem {
  readonly id: string | null;
  readonly at: string | null;
  readonly title: string;
  readonly subtitle: string | null;
  readonly kind: NotificationKind;
  readonly icon: NotificationIcon | string;
  readonly isRead: boolean;
  readonly key: string | null;
}

export interface ChargingInfo {
  readonly batteryLevel: number | null;
  readonly state: ChargingState;
  readonly rawStatus: string | null;
  readonly lastEvent: NotificationItem | null;
  /** Voraussichtlich voll (Meldezeit des Fahrzeugs + Restladezeit); nur beim Laden. */
  readonly estimatedFullAt: string | null;
}

export interface RangeInfo {
  readonly withAcKm: number | null;
  readonly withoutAcKm: number | null;
}

export interface ClimateInfo {
  readonly isOn: boolean;
  readonly rawStatus: string | null;
}

export interface NotificationSummary {
  readonly count: number;
  readonly unreadCount: number;
}

export interface AutoTileData {
  readonly fetchedAt: string;
  readonly vehicleReportedAt: string | null;
  readonly charging: ChargingInfo | null;
  readonly range: RangeInfo | null;
  /** Wie in der Detailansicht; null = nicht konfiguriert. */
  readonly mileage: MileageInfo | null;
}

export interface ParkingLocation {
  readonly latitude: number;
  readonly longitude: number;
  readonly since: string | null;
  readonly rawLabel: string | null;
}

/** Namen: driver, passenger, rearLeft, rearRight, rearBack (Heckklappe). */
export interface DoorsInfo {
  readonly count: number;
  readonly unlocked: readonly string[];
  readonly open: readonly string[];
  readonly allLocked: boolean;
  readonly allClosed: boolean;
}

export interface WindowsInfo {
  readonly count: number;
  readonly open: readonly string[];
  readonly allClosed: boolean;
}

/** Namen: hazard, tail, head. */
export interface LightsInfo {
  readonly count: number;
  readonly on: readonly string[];
  readonly allOff: boolean;
}

export interface RearSeatInfo {
  readonly warning: boolean;
  readonly reason: string | null;
}

export interface VehicleInfo {
  readonly statusAt: string | null;
  readonly doors: DoorsInfo;
  readonly windows: WindowsInfo;
  readonly hoodOpen: boolean | null;
  readonly lights: LightsInfo;
  readonly rearSeat: RearSeatInfo | null;
}

export interface WarningItem {
  readonly code: string;
  readonly title: string;
  readonly shortTitle: string;
  readonly category: string | null;
  readonly severity: number | null;
  readonly since: string | null;
}

export interface ServiceItem {
  /** Kalendertag ohne Uhrzeit, z. B. "2026-12-07". */
  readonly date: string | null;
  readonly category: string | null;
  readonly title: string;
  readonly provider: string | null;
  readonly mileageKm: number | null;
}

/** Vertragsjahr oder -monat; Tage ohne Uhrzeit („2026-12-01“), `end` einschließlich. */
export interface MileagePeriod {
  readonly start: string;
  readonly end: string;
  readonly limitKm: number;
  readonly drivenKm: number;
  /** drivenKm / limitKm in %, abgerundet; kann über 100 liegen. */
  readonly percent: number;
  /** percent ≥ warnAtPercent → Balken rot. */
  readonly warning: boolean;
  /** = start, wenn der Kilometerstand zu Beginn bekannt ist; sonst später (Wert dann zu niedrig). */
  readonly countedFrom: string;
}

/** Laufleistung gegenüber dem Kontingent (Konfiguration Auto:Mileage). */
export interface MileageInfo {
  readonly startDate: string;
  readonly annualLimitKm: number;
  readonly warnAtPercent: number;
  /** null vor dem Starttag oder ohne Kilometerstand. */
  readonly year: MileagePeriod | null;
  readonly month: MileagePeriod | null;
}

export interface SourceStatus {
  readonly endpoint: string;
  readonly lastSuccess: string | null;
  readonly lastError: string | null;
}

export interface AutoDetailData {
  readonly fetchedAt: string;
  readonly vehicleReportedAt: string | null;
  readonly vinSuffix: string | null;
  readonly charging: ChargingInfo | null;
  readonly range: RangeInfo | null;
  readonly location: ParkingLocation | null;
  readonly vehicle: VehicleInfo | null;
  readonly climate: ClimateInfo | null;
  readonly odometerKm: number | null;
  /** null = nicht konfiguriert (Karte entfällt). */
  readonly mileage: MileageInfo | null;
  readonly warnings: readonly WarningItem[] | null;
  readonly notificationSummary: NotificationSummary | null;
  readonly notifications: readonly NotificationItem[] | null;
  readonly serviceHistory: readonly ServiceItem[] | null;
  readonly sources: readonly SourceStatus[];
}
