/**
 * Datums- und Zahlenformate für die Anzeige. Alle Zeiten werden in Europe/Berlin dargestellt,
 * unabhängig von der Zeitzone des Geräts (die API liefert UTC).
 */
export const TIME_ZONE = 'Europe/Berlin';

const timeFmt = new Intl.DateTimeFormat('de-DE', { timeZone: TIME_ZONE, hour: '2-digit', minute: '2-digit' });
const weekdayShortFmt = new Intl.DateTimeFormat('de-DE', { timeZone: TIME_ZONE, weekday: 'short' });
const weekdayLongFmt = new Intl.DateTimeFormat('de-DE', { timeZone: TIME_ZONE, weekday: 'long' });
const longDateFmt = new Intl.DateTimeFormat('de-DE', { timeZone: TIME_ZONE, weekday: 'long', day: 'numeric', month: 'long' });
const partsFmt = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' });

export type DateInput = Date | string;

function toDate(value: DateInput): Date {
  return typeof value === 'string' ? new Date(value) : value;
}

/** Kalendertag in Berlin als [Jahr, Monat, Tag]. */
function berlinDay(value: Date): [number, number, number] {
  const [y, m, d] = partsFmt.format(value).split('-').map(Number);
  return [y, m, d];
}

function pad(n: number): string {
  return n.toString().padStart(2, '0');
}

/** Wie viele Kalendertage (Berlin) `value` vor `now` liegt: 0 = heute, 1 = gestern, -1 = morgen. */
export function daysAgo(value: DateInput, now: Date): number {
  const [y1, m1, d1] = berlinDay(toDate(value));
  const [y2, m2, d2] = berlinDay(now);
  return Math.round((Date.UTC(y2, m2 - 1, d2) - Date.UTC(y1, m1 - 1, d1)) / 86_400_000);
}

/** „14:39“ */
export function formatTime(value: DateInput): string {
  return timeFmt.format(toDate(value));
}

/** „12.12.“ oder, wenn nicht im Jahr von `now`, „12.12.2025“ */
export function formatShortDate(value: DateInput, now: Date): string {
  const [y, m, d] = berlinDay(toDate(value));
  return y === berlinDay(now)[0] ? `${pad(d)}.${pad(m)}.` : `${pad(d)}.${pad(m)}.${y}`;
}

/** „07.12.2026“ – für Tage ohne Uhrzeit, z. B. `2026-12-07` aus der Service-Historie. */
export function formatDate(value: string): string {
  const [y, m, d] = value.slice(0, 10).split('-').map(Number);
  return `${pad(d)}.${pad(m)}.${y}`;
}

/** Tag relativ zu `now`: „heute“, „gestern“, „So“ (bis 6 Tage), sonst „12.12.“ */
export function formatRelativeDay(value: DateInput, now: Date): string {
  const date = toDate(value);
  const ago = daysAgo(date, now);
  if (ago === 0) {
    return 'heute';
  }
  if (ago === 1) {
    return 'gestern';
  }
  if (ago > 1 && ago < 7) {
    return weekdayShortFmt.format(date).replace('.', '');
  }
  return formatShortDate(date, now);
}

/** „heute 14:39“, „gestern 18:18“, „So 14:51“, „12.12. 13:41“ */
export function formatDayTime(value: DateInput, now: Date): string {
  return `${formatRelativeDay(value, now)} ${formatTime(value)}`;
}

/** Wie {@link formatDayTime}, aber heute nur die Uhrzeit: „14:39“, „gestern 18:18“ */
export function formatTimeOrDay(value: DateInput, now: Date): string {
  return daysAgo(value, now) === 0 ? formatTime(value) : formatDayTime(value, now);
}

/** „Dienstag, 15. Dezember“ */
export function formatLongDate(value: DateInput): string {
  return longDateFmt.format(toDate(value));
}

/** Überschrift einer Tagesgruppe: „Sonntag, 13.12.“ */
export function formatDayHeading(value: DateInput, now: Date): string {
  const date = toDate(value);
  return `${weekdayLongFmt.format(date)}, ${formatShortDate(date, now)}`;
}

/** Schlüssel des Kalendertags in Berlin („2026-12-13“), z. B. zum Gruppieren. */
export function dayKey(value: DateInput): string {
  return partsFmt.format(toDate(value));
}

/** Abrufintervall: „15 s“, „15 min“, „1 h 30 min“, „1 Tag“ */
export function formatInterval(seconds: number): string {
  if (seconds < 60) {
    return `${seconds} s`;
  }
  if (seconds >= 86_400 && seconds % 86_400 === 0) {
    const days = seconds / 86_400;
    return days === 1 ? '1 Tag' : `${days} Tage`;
  }
  const minutes = Math.round(seconds / 60);
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  if (h === 0) {
    return `${m} min`;
  }
  return m === 0 ? `${h} h` : `${h} h ${m} min`;
}

const numberFmt = new Intl.NumberFormat('de-DE', { maximumFractionDigits: 0 });

/** „12.345“ */
export function formatNumber(value: number): string {
  return numberFmt.format(value);
}

const coordFmt = new Intl.NumberFormat('de-DE', { minimumFractionDigits: 5, maximumFractionDigits: 5 });

/** „50,00000° N · 8,00000° O“ */
export function formatCoordinates(latitude: number, longitude: number): string {
  const lat = `${coordFmt.format(Math.abs(latitude))}° ${latitude < 0 ? 'S' : 'N'}`;
  const lon = `${coordFmt.format(Math.abs(longitude))}° ${longitude < 0 ? 'W' : 'O'}`;
  return `${lat} · ${lon}`;
}
