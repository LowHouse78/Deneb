import { IconName, Tone, formatNumber } from '@deneb/core';
import {
  ChargingInfo,
  ClimateInfo,
  DoorsInfo,
  LightsInfo,
  NotificationItem,
  NotificationSummary,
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

/** Kachel: „Verriegelt / alles zu“. */
export function lockText(locks: { allLocked: boolean; allClosed: boolean } | null): StatusText {
  if (!locks) {
    return { value: 'Türen', detail: 'keine Daten', tone: 'muted' };
  }
  return {
    value: locks.allLocked ? 'Verriegelt' : 'Nicht verriegelt',
    detail: locks.allClosed ? 'alles zu' : 'etwas ist offen',
    tone: locks.allLocked && locks.allClosed ? 'ok' : 'warn',
  };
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

export function notificationsText(summary: NotificationSummary | null): StatusText {
  if (!summary) {
    return { value: 'Meldungen', detail: 'keine Daten', tone: 'muted' };
  }
  const value = summary.count === 1 ? '1 Meldung' : `${formatNumber(summary.count)} Meldungen`;
  return summary.unreadCount === 0
    ? { value, detail: summary.count === 0 ? 'keine' : 'alle gelesen', tone: 'muted' }
    : { value, detail: `${summary.unreadCount} ungelesen`, tone: 'accent' };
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
