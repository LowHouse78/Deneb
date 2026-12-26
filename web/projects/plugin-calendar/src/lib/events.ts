import { dateText, dayKey, dayTitle, formatInterval, formatShortDate, formatTime, shiftDay } from '@deneb/core';
import { CalendarEvent, CalendarInfo } from './models';

/** Farben `--k1` … `--k6` (deneb.css), danach von vorn. */
const COLORS = 6;

/** Farbe eines Kalenders nach seiner Position in der Liste. */
export function calendarColor(calendars: readonly CalendarInfo[], id: string): string {
  const index = calendars.findIndex((c) => c.id === id);
  return index < 0 ? 'var(--muted)' : `var(--k${(index % COLORS) + 1})`;
}

export function calendarName(calendars: readonly CalendarInfo[], id: string): string | null {
  return calendars.find((c) => c.id === id)?.name ?? null;
}

/** Kurze Meldung, wenn Kalender beim letzten Abruf ausfielen, sonst `null`. */
export function failureText(calendars: readonly CalendarInfo[]): string | null {
  const failed = calendars.filter((c) => c.error);
  if (failed.length === 0) {
    return null;
  }
  return failed.length === 1 ? `${failed[0].name} nicht abrufbar` : `${failed.length} Kalender nicht abrufbar`;
}

/** Vorbei? Ganztägige erst am Tag danach. */
export function isOver(event: CalendarEvent, now: Date): boolean {
  if (event.allDay || !event.start || !event.end) {
    return event.lastDay < dayKey(now);
  }
  return new Date(event.end) <= now;
}

export function isRunning(event: CalendarEvent, now: Date): boolean {
  return !!event.start && !!event.end && new Date(event.start) <= now && now < new Date(event.end);
}

/**
 * Nächster Termin und die folgenden. Ein laufender oder heute noch kommender Termin mit Uhrzeit geht vor ganztägigen,
 * sonst stünde an einem Feiertag den ganzen Tag nur dieser groß da.
 */
export function upcoming(events: readonly CalendarEvent[], now: Date, count: number) {
  const today = dayKey(now);
  const open = events.filter((e) => !isOver(e, now));
  const next = open.find((e) => !e.allDay && e.firstDay <= today) ?? open[0] ?? null;
  return { next, following: open.filter((e) => e !== next).slice(0, count), today: open.filter((e) => e.firstDay <= today).length };
}

/** Beschriftung eines Tagesfelds: „Heute, 25.12.2026, 4 Termine“ */
export function dayAria(day: string, today: string, count: number): string {
  const events = count === 1 ? '1 Termin' : `${count || 'keine'} Termine`;
  return `${dayTitle(day, today)}, ${dateText(day)}, ${events}`;
}

/** Zeitpunkt mitten am Tag, für Formate, die ein Datum erwarten. */
function noon(day: string): string {
  return `${day}T12:00:00Z`;
}

/** „Heute“, „Morgen“, sonst „Dienstag, 29.12.“ */
export function dayLabel(day: string, now: Date): string {
  const today = dayKey(now);
  const title = dayTitle(day, today);
  return day === today || day === shiftDay(today, 1) ? title : `${title}, ${formatShortDate(noon(day), now)}`;
}

/** Datum neben dem Wochentag: „29.12.“ */
export function shortDay(day: string, now: Date): string {
  return formatShortDate(noon(day), now);
}

/** Unter 3 h zählt die Zeit bis zum Beginn auch über Mitternacht hinweg herunter. */
const COUNTDOWN_MS = 3 * 3_600_000;

/** „Jetzt“, „in 45 min“, „Morgen“, „Dienstag, 29.12.“ */
export function whenLabel(event: CalendarEvent, now: Date): string {
  const today = dayKey(now);
  if (event.start) {
    const start = new Date(event.start);
    if (start <= now) {
      return 'Jetzt';
    }
    const wait = start.getTime() - now.getTime();
    if (event.firstDay === today || wait < COUNTDOWN_MS) {
      return `in ${formatInterval(Math.ceil(wait / 60_000) * 60)}`;
    }
  }
  return dayLabel(event.firstDay < today ? today : event.firstDay, now);
}

/** Ende eines Termins, gesehen von Tag `day`: „bis 15:00“, „bis Sonntag 01:30“, ganztägig „bis 02.01.“; sonst `null`. */
export function untilText(event: CalendarEvent, now: Date): string | null {
  if (event.end) {
    if (event.end === event.start) {
      return null;
    }
    return event.lastDay === event.firstDay
      ? `bis ${formatTime(event.end)}`
      : `bis ${dayTitle(event.lastDay, dayKey(now))} ${formatTime(event.end)}`;
  }
  return event.lastDay > event.firstDay ? `bis ${dayLabel(event.lastDay, now)}` : null;
}

/** Uhrzeiten für eine Zeile der Tagesliste am Tag `day` (mehrtägige Termine stehen an jedem ihrer Tage). */
export function timesOn(event: CalendarEvent, day: string): { from: string; to: string | null } {
  if (event.start && event.end) {
    if (event.firstDay === day) {
      const to = event.end === event.start ? null : formatTime(event.end);
      return { from: formatTime(event.start), to };
    }
    if (event.lastDay === day) {
      return { from: 'bis', to: formatTime(event.end) };
    }
  }
  return { from: 'Ganztägig', to: null };
}

/** „Tag 2 von 5“ bei mehrtägigen ganztägigen Terminen. */
export function dayOfSpan(event: CalendarEvent, day: string): string | null {
  if (!event.allDay || event.firstDay === event.lastDay) {
    return null;
  }
  const days = (a: string, b: string) => Math.round((Date.parse(b) - Date.parse(a)) / 86_400_000) + 1;
  return `Tag ${days(event.firstDay, day)} von ${days(event.firstDay, event.lastDay)}`;
}

/** Termine je Kalendertag von `from` bis `to`: ganztägige und von gestern hineinreichende zuerst, dann nach Beginn. */
export function eventsByDay(events: readonly CalendarEvent[], from: string, to: string): Map<string, CalendarEvent[]> {
  const days = new Map<string, CalendarEvent[]>();
  for (const event of events) {
    const last = event.lastDay < to ? event.lastDay : to;
    for (let day = event.firstDay > from ? event.firstDay : from; day <= last; day = shiftDay(day, 1)) {
      const list = days.get(day);
      if (list) {
        list.push(event);
      } else {
        days.set(day, [event]);
      }
    }
  }
  for (const list of days.values()) {
    list.sort((a, b) => Number(b.allDay) - Number(a.allDay) || (a.start ?? '').localeCompare(b.start ?? ''));
  }
  return days;
}
