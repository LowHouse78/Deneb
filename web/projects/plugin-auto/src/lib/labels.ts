import { IconName, Tone, formatDate, formatNumber } from '@deneb/core';
import {
  ChargingInfo,
  ClimateInfo,
  DoorsInfo,
  LightsInfo,
  MileageInfo,
  MileagePeriod,
  NotificationItem,
  RearSeatInfo,
  WindowsInfo,
} from './models';

/*
 * Feste deutsche Texte für Zustände. Übersetzungen von API-Codes (Meldungen, Warnungen, Service)
 * kommen fertig vom Backend (AutoLabels.cs).
 */

export interface StatusText {
  readonly value: string;
  readonly detail: string;
  readonly tone: Tone;
}

const DOOR_NAMES: Record<string, string> = {
  driver: 'Fahrertür',
  passenger: 'Beifahrertür',
  rearLeft: 'Tür hinten links',
  rearRight: 'Tür hinten rechts',
  rearBack: 'Heckklappe',
};

const WINDOW_NAMES: Record<string, string> = {
  driver: 'Fahrer',
  passenger: 'Beifahrer',
  rearLeft: 'hinten links',
  rearRight: 'hinten rechts',
};

const LIGHT_NAMES: Record<string, string> = {
  hazard: 'Warnblinker',
  tail: 'Rücklicht',
  head: 'Scheinwerfer',
};

function names(keys: readonly string[], map: Record<string, string>): string {
  return keys.map((k) => map[k] ?? k).join(', ');
}

export function chargingChip(charging: ChargingInfo | null): { label: string; tone: Tone } {
  switch (charging?.state) {
    case 'Charging':
      return { label: 'Lädt', tone: 'charge' };
    case 'NotCharging':
      return { label: 'Lädt nicht', tone: 'muted' };
    default:
      return { label: charging?.rawStatus ? `Status: ${charging.rawStatus}` : 'Ladestatus unbekannt', tone: 'muted' };
  }
}

/** Detail: Feld „Türen“. */
export function doorsText(doors: DoorsInfo): StatusText {
  const tone: Tone = doors.allLocked && doors.allClosed ? 'ok' : 'warn';
  const value = doors.allLocked ? 'Verriegelt' : 'Nicht verriegelt';
  if (doors.open.length > 0) {
    return { value, detail: `offen: ${names(doors.open, DOOR_NAMES)}`, tone };
  }
  if (!doors.allLocked) {
    return { value, detail: `entriegelt: ${names(doors.unlocked, DOOR_NAMES)}`, tone };
  }
  const withTailgate = doors.count === 5;
  return { value, detail: withTailgate ? '4 + Heckklappe zu' : `alle ${doors.count} zu`, tone };
}

export function windowsText(windows: WindowsInfo): StatusText {
  if (windows.count === 0) {
    return { value: 'Keine Daten', detail: '', tone: 'muted' };
  }
  return windows.allClosed
    ? { value: 'Geschlossen', detail: `alle ${windows.count}`, tone: 'ok' }
    : { value: 'Offen', detail: names(windows.open, WINDOW_NAMES), tone: 'warn' };
}

export function hoodText(hoodOpen: boolean | null): StatusText {
  if (hoodOpen === null) {
    return { value: 'Keine Daten', detail: '', tone: 'muted' };
  }
  return hoodOpen
    ? { value: 'Offen', detail: 'Motorhaube offen', tone: 'warn' }
    : { value: 'Zu', detail: 'geschlossen', tone: 'ok' };
}

export function lightsText(lights: LightsInfo): StatusText {
  if (lights.count === 0) {
    return { value: 'Keine Daten', detail: '', tone: 'muted' };
  }
  return lights.allOff
    ? { value: 'Aus', detail: lights.count >= 3 ? 'inkl. Warnblinker' : 'alle aus', tone: 'muted' }
    : { value: 'An', detail: names(lights.on, LIGHT_NAMES), tone: 'warn' };
}

const CLIMATE_STATUS: Record<string, string> = {
  stopped: 'gestoppt',
  started: 'läuft',
};

export function climateText(climate: ClimateInfo | null): StatusText {
  if (!climate) {
    return { value: 'Klima', detail: 'keine Daten', tone: 'muted' };
  }
  const raw = climate.rawStatus ?? '';
  return {
    value: climate.isOn ? 'Klima an' : 'Klima aus',
    detail: CLIMATE_STATUS[raw] ?? (raw || 'unbekannt'),
    tone: climate.isOn ? 'charge' : 'accent',
  };
}

export function rearSeatText(rearSeat: RearSeatInfo | null): string | null {
  if (!rearSeat) {
    return null;
  }
  if (rearSeat.warning) {
    return 'Rücksitz-Erinnerung: bitte prüfen';
  }
  return rearSeat.reason === 'notDetected' || !rearSeat.reason
    ? 'Rücksitz-Erinnerung: nichts erkannt'
    : `Rücksitz-Erinnerung: ${rearSeat.reason}`;
}

export function notificationIcon(item: NotificationItem): IconName {
  switch (item.icon) {
    case 'charge':
      return 'charge';
    case 'unlock':
      return 'unlock';
    case 'rear':
    case 'driver':
      return 'door';
    case 'multi':
      return 'warning';
    default:
      return 'info';
  }
}

export function notificationTone(item: NotificationItem): Tone {
  switch (item.kind) {
    case 'Charging':
      return 'charge';
    case 'Warning':
      return 'warn';
    default:
      return 'accent';
  }
}

const PARKING_LABELS: Record<string, string> = {
  'Last Parked': 'Zuletzt geparkt',
};

export function parkingLabel(raw: string | null): string {
  return raw ? (PARKING_LABELS[raw] ?? raw) : 'Standort';
}

const MONTH_NAMES = [
  'Januar',
  'Februar',
  'März',
  'April',
  'Mai',
  'Juni',
  'Juli',
  'August',
  'September',
  'Oktober',
  'November',
  'Dezember',
];

/** Ein Abschnitt der Laufleistungs-Karte (Vertragsjahr oder -monat). */
export interface MileageRow {
  /** „Jahr“, „Dezember“ oder „15.01. – 14.02.“ */
  readonly label: string;
  readonly percent: number | null;
  readonly warning: boolean;
  /** „491 von 1.250 km“ */
  readonly driven: string;
  /** „noch 759 km“ oder „150 km zu viel“ */
  readonly rest: string;
  /** „gezählt ab 14.12.“, wenn der Kilometerstand zu Beginn fehlt (Wert dann zu niedrig). */
  readonly note: string | null;
}

/** „01.12.“ aus „2026-12-01“ */
function dayMonth(day: string): string {
  return formatDate(day).slice(0, 6);
}

/** Monatsname, wenn der Zeitraum genau ein Kalendermonat ist, sonst „15.01. – 14.02.“ */
function monthLabel(p: MileagePeriod): string {
  const [y, m, d] = p.start.split('-').map(Number);
  const lastDay = new Date(Date.UTC(y, m, 0)).getUTCDate();
  const endsWithMonth = p.end === `${p.start.slice(0, 8)}${lastDay.toString().padStart(2, '0')}`;
  return d === 1 && endsWithMonth ? MONTH_NAMES[m - 1] : `${dayMonth(p.start)} – ${dayMonth(p.end)}`;
}

export function mileageRow(kind: 'year' | 'month', period: MileagePeriod | null): MileageRow {
  if (!period) {
    return {
      label: kind === 'year' ? 'Jahr' : 'Monat',
      percent: null,
      warning: false,
      driven: 'Kilometerstand zu Beginn',
      rest: 'nicht bekannt',
      note: null,
    };
  }
  const left = period.limitKm - period.drivenKm;
  return {
    label: kind === 'year' ? 'Jahr' : monthLabel(period),
    percent: period.percent,
    warning: period.warning,
    driven: `${formatNumber(period.drivenKm)} von ${formatNumber(period.limitKm)} km`,
    rest: left >= 0 ? `noch ${formatNumber(left)} km` : `${formatNumber(-left)} km zu viel`,
    note: period.countedFrom !== period.start ? `gezählt ab ${dayMonth(period.countedFrom)}` : null,
  };
}

/** Vertragsjahr, dann Vertragsmonat. */
export function mileageRows(mileage: MileageInfo): MileageRow[] {
  return [mileageRow('year', mileage.year), mileageRow('month', mileage.month)];
}

/** Laufendes Vertragsjahr („01.12.2026 – 30.11.2027“), vor dem Start das Kontingent („15.000 km pro Jahr“). */
export function mileageSubtitle(mileage: MileageInfo): string {
  const year = mileage.year;
  return year ? `${formatDate(year.start)} – ${formatDate(year.end)}` : `${formatNumber(mileage.annualLimitKm)} km pro Jahr`;
}
