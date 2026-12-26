import { TIME_ZONE } from '@deneb/core';

/*
 * Zahlen und Zeiten der Astro-Ansichten. Zeiten immer in Europe/Berlin (wie im ganzen Dashboard),
 * Zeitpunkte intern als Epoch-Sekunden.
 */

const numberCache = new Map<number, Intl.NumberFormat>();

/** „0,52“ mit fester Zahl an Nachkommastellen; fehlende Werte als „–“. */
export function nf(value: number | null | undefined, digits: number): string {
  if (value == null || !isFinite(value)) {
    return '–';
  }
  let fmt = numberCache.get(digits);
  if (!fmt) {
    fmt = new Intl.NumberFormat('de-DE', { minimumFractionDigits: digits, maximumFractionDigits: digits });
    numberCache.set(digits, fmt);
  }
  return fmt.format(value);
}

/** „+0,03“ / „−0,12“ */
export function signed(value: number, digits: number): string {
  return (value >= 0 ? '+' : '−') + nf(Math.abs(value), digits);
}

export function median(values: readonly number[]): number {
  if (!values.length) {
    return NaN;
  }
  const sorted = [...values].sort((a, b) => a - b);
  const i = Math.floor(sorted.length / 2);
  return sorted.length % 2 ? sorted[i] : (sorted[i - 1] + sorted[i]) / 2;
}

/** ISO-Zeit → Epoch-Sekunden */
export function epoch(iso: string): number {
  return Date.parse(iso) / 1000;
}

const hmFmt = new Intl.DateTimeFormat('de-DE', { timeZone: TIME_ZONE, hour: '2-digit', minute: '2-digit' });
const hmsFmt = new Intl.DateTimeFormat('de-DE', {
  timeZone: TIME_ZONE,
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
});
const partsFmt = new Intl.DateTimeFormat('en-US', {
  timeZone: TIME_ZONE,
  hourCycle: 'h23',
  year: 'numeric',
  month: 'numeric',
  day: 'numeric',
  hour: 'numeric',
  minute: 'numeric',
  second: 'numeric',
});

/** Epoch-Sekunden → „23:14“ */
export function hm(seconds: number): string {
  return hmFmt.format(new Date(seconds * 1000));
}

/** Epoch-Sekunden → „23:14:05“ */
export function hms(seconds: number): string {
  return hmsFmt.format(new Date(seconds * 1000));
}

/** Abstand der Berliner Ortszeit zu UTC in Sekunden (Winter 3600, Sommer 7200). */
export function berlinOffset(seconds: number): number {
  const date = new Date(Math.floor(seconds) * 1000);
  const p = Object.fromEntries(partsFmt.formatToParts(date).map((x) => [x.type, x.value]));
  const local = Date.UTC(+p['year'], +p['month'] - 1, +p['day'], +p['hour'], +p['minute'], +p['second']);
  return (local - date.getTime()) / 1000;
}

/** Sekunden → „3 h 20 min“ bzw. „45 min“ */
export function dur(seconds: number): string {
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  return h ? `${h} h ${String(m).padStart(2, '0')} min` : `${m} min`;
}

/** Sekunden → „3:20“ (Stunden:Minuten, für große Zahlen mit Einheit „h“) */
export function durShort(seconds: number): string {
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  return `${h}:${String(m).padStart(2, '0')}`;
}

const dayFmt = new Intl.DateTimeFormat('de-DE', {
  timeZone: TIME_ZONE,
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
});

/**
 * Datum einer Session nach ihrem ersten und letzten Bild: „17.12.“, über Mitternacht „17./18.12.“,
 * über den Monatswechsel „30.11./01.12.“; `withYear` hängt das Jahr an („31.12./01.01.2027“).
 */
export function sessionDate(
  session: { readonly firstExposureStart: string; readonly lastExposureEnd: string },
  withYear = false,
): string {
  const [d1, m1] = dayFmt.format(new Date(session.firstExposureStart)).split('.');
  const [d2, m2, year] = dayFmt.format(new Date(session.lastExposureEnd)).split('.');
  const from = m1 !== m2 ? `${d1}.${m1}./` : d1 !== d2 ? `${d1}./` : '';
  return `${from}${d2}.${m2}.${withYear ? year : ''}`;
}

/** Filtername für Texte: „Ha“ → „Hα“ */
export function filterLabel(filter: string | null): string {
  if (!filter) {
    return '–';
  }
  return /^h(a|alpha)$/i.test(filter.replace(/[^a-z]/gi, '')) ? 'Hα' : filter;
}
