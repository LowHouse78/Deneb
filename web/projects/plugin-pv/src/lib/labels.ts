import { Tone } from '@deneb/core';
import { InverterState, VehicleChargeState } from './models';

/*
 * Zahlenformate und feste deutsche Texte des PV-Plugins.
 * Übersetzungen offener API-Werte (Batterie-Betriebsart) kommen fertig vom Backend.
 */

/** Unterhalb dieser Leistung gilt Netz bzw. Akku als ausgeglichen / ruhend (Messrauschen). */
export const IDLE_W = 30;

const fmt = (digits: number) =>
  new Intl.NumberFormat('de-DE', { minimumFractionDigits: digits, maximumFractionDigits: digits });
const fmt0 = fmt(0);
const fmt1 = fmt(1);
const fmt2 = fmt(2);

export interface Quantity {
  readonly value: string;
  readonly unit: string;
}

/** Leistung ohne Vorzeichen: „500 W“, „1,26 kW“, „12,4 kW“. */
export function power(watts: number): Quantity {
  const w = Math.abs(watts);
  if (Math.round(w) < 1000) {
    return { value: fmt0.format(w), unit: 'W' };
  }
  const kw = w / 1000;
  return { value: (kw < 10 ? fmt2 : fmt1).format(kw), unit: 'kW' };
}

export function powerText(watts: number | null): string {
  if (watts === null) {
    return '–';
  }
  const q = power(watts);
  return `${q.value} ${q.unit}`;
}

/** Energie ohne Vorzeichen: „0,63 kWh“, „12,3 kWh“, „475 kWh“, ab 1 MWh „73,5 MWh“. */
export function energy(wh: number): Quantity {
  const abs = Math.abs(wh);
  if (abs >= 1_000_000) {
    return { value: fmt1.format(abs / 1_000_000), unit: 'MWh' };
  }
  if (abs >= 100_000) {
    return { value: fmt0.format(abs / 1000), unit: 'kWh' };
  }
  if (abs >= 10_000) {
    return { value: fmt1.format(abs / 1000), unit: 'kWh' };
  }
  return { value: fmt2.format(abs / 1000), unit: 'kWh' };
}

export function energyText(wh: number | null): string {
  if (wh === null) {
    return '–';
  }
  const q = energy(wh);
  return `${q.value} ${q.unit}`;
}

/** Ladestand ohne Nachkommastelle: „15 %“. */
export function socText(soc: number | null): string {
  return soc === null ? '–' : `${fmt0.format(soc)} %`;
}

export function percentText(percent: number | null): string {
  return percent === null ? '–' : `${fmt0.format(percent)} %`;
}

export interface StateText {
  readonly label: string;
  readonly tone: Tone;
}

/** Netz: „Speist ein“ / „Netzbezug“ / „Ausgeglichen“. */
export function gridState(gridW: number | null): StateText {
  if (gridW === null) {
    return { label: 'Netz unbekannt', tone: 'muted' };
  }
  if (gridW <= -IDLE_W) {
    return { label: 'Speist ein', tone: 'ok' };
  }
  if (gridW >= IDLE_W) {
    return { label: 'Netzbezug', tone: 'charge' };
  }
  return { label: 'Ausgeglichen', tone: 'muted' };
}

/** Akku: „Lädt“ / „Entlädt“ / „Ruht“. */
export function batteryState(batteryW: number | null): StateText {
  if (batteryW === null) {
    return { label: 'Akku unbekannt', tone: 'muted' };
  }
  if (batteryW <= -IDLE_W) {
    return { label: 'Lädt', tone: 'ok' };
  }
  if (batteryW >= IDLE_W) {
    return { label: 'Entlädt', tone: 'charge' };
  }
  return { label: 'Ruht', tone: 'muted' };
}

/** Chip an der Wallbox – kurz, die Karte ist schmal. */
const VEHICLE_STATES: Record<VehicleChargeState, StateText> = {
  NoCar: { label: 'Kein Auto', tone: 'muted' },
  Charging: { label: 'Lädt', tone: 'charge' },
  Waiting: { label: 'Angesteckt', tone: 'accent' },
  Complete: { label: 'Geladen', tone: 'ok' },
  Error: { label: 'Fehler', tone: 'warn' },
  Offline: { label: 'Getrennt', tone: 'warn' },
  Unknown: { label: 'Unbekannt', tone: 'muted' },
};

export function vehicleState(state: VehicleChargeState): StateText {
  return VEHICLE_STATES[state] ?? VEHICLE_STATES.Unknown;
}

/** Ein Fahrzeug steckt an der Wallbox. */
export function carPresent(state: VehicleChargeState): boolean {
  return state === 'Charging' || state === 'Waiting' || state === 'Complete' || state === 'Error';
}

const INVERTER_STATES: Record<InverterState, StateText> = {
  Startup: { label: 'Startet', tone: 'accent' },
  Running: { label: 'In Betrieb', tone: 'ok' },
  Standby: { label: 'Standby', tone: 'muted' },
  Bootloading: { label: 'Update', tone: 'accent' },
  Error: { label: 'Fehler', tone: 'warn' },
  Unknown: { label: 'Status unbekannt', tone: 'muted' },
};

export function inverterState(state: InverterState, statusCode: number | null, errorCode: number | null): StateText {
  if (errorCode) {
    return { label: `Fehler ${errorCode}`, tone: 'warn' };
  }
  const known = INVERTER_STATES[state] ?? INVERTER_STATES.Unknown;
  return state === 'Unknown' && statusCode !== null ? { label: `Status ${statusCode}`, tone: 'muted' } : known;
}
