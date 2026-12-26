/* Kalendertage als „2026-12-17“ (Berlin, siehe `dayKey`); gerechnet wird ohne Uhrzeit in UTC. */

const weekdayFmt = new Intl.DateTimeFormat('de-DE', { timeZone: 'UTC', weekday: 'long' });
const monthFmt = new Intl.DateTimeFormat('de-DE', { timeZone: 'UTC', month: 'long', year: 'numeric' });

function utc(day: string): Date {
  return new Date(`${day}T00:00:00Z`);
}

export function shiftDay(day: string, days: number): string {
  const date = utc(day);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

/** „Heute“, „Gestern“, „Morgen“, sonst der Wochentag. */
export function dayTitle(day: string, today: string): string {
  if (day === today) {
    return 'Heute';
  }
  if (day === shiftDay(today, -1)) {
    return 'Gestern';
  }
  return day === shiftDay(today, 1) ? 'Morgen' : weekdayFmt.format(utc(day));
}

/** Monat „2026-12“ um `months` Monate verschoben. */
export function shiftMonth(month: string, months: number): string {
  const date = utc(`${month}-01`);
  date.setUTCMonth(date.getUTCMonth() + months);
  return date.toISOString().slice(0, 7);
}

/** „Dezember 2026“ */
export function monthText(month: string): string {
  return monthFmt.format(utc(`${month}-01`));
}

/** Montag der Woche, in der `day` liegt. */
export function weekStart(day: string): string {
  return shiftDay(day, -((utc(day).getUTCDay() + 6) % 7));
}

/** Kalenderwoche nach ISO 8601: Es zählt das Jahr, in dem der Donnerstag liegt. */
export function weekNumber(day: string): number {
  const thursday = shiftDay(weekStart(day), 3);
  const newYear = `${thursday.slice(0, 4)}-01-01`;
  return Math.floor((utc(thursday).getTime() - utc(newYear).getTime()) / (7 * 86_400_000)) + 1;
}

/** Kalenderblatt eines Monats: sechs Wochen ab Montag, mit den Tagen der Nachbarmonate. */
export function monthGrid(month: string): string[] {
  const first = weekStart(`${month}-01`);
  return Array.from({ length: 42 }, (_, i) => shiftDay(first, i));
}

/** Wie {@link monthGrid}, Felder außerhalb des Monats sind `null`. */
export function monthDays(month: string): (string | null)[] {
  return monthGrid(month).map((day) => (day.startsWith(month) ? day : null));
}

/** „17.12.2026“ */
export function dateText(day: string): string {
  const [y, m, d] = day.split('-');
  return `${d}.${m}.${y}`;
}
