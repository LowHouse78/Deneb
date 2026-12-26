import { dayKey, formatTime, shiftDay } from '@deneb/core';
import { CalendarEvent } from '../models';

/** Diese Stunden zeigt das Raster immer; frühere und spätere Termine erweitern es. */
const FIRST_HOUR = 7;
const LAST_HOUR = 21;

/** So viele Zeilen passen in den ganztägigen Bereich; sind es mehr, zählt die letzte nur („+2“). */
const MAX_LANES = 3;

const DAY_MINUTES = 24 * 60;

/** So viele Textzeilen ist das Raster hoch. Kürzere Termine werden auf eine Zeile gestreckt, damit ihr Titel lesbar bleibt. */
export const GRID_LINES = 21;

/** Ganztägiger oder mindestens 24 Stunden langer Termin als Balken über `from` bis `to` (0 = Montag). */
export interface WeekBar {
  readonly event: CalendarEvent;
  readonly from: number;
  readonly to: number;
  readonly lane: number;
}

/** Termin mit Uhrzeit an einem Tag, Lage in Prozent des Rasters bzw. der Tagesspalte. */
export interface WeekBlock {
  readonly event: CalendarEvent;
  readonly day: number;
  readonly top: number;
  readonly height: number;
  readonly left: number;
  readonly width: number;
}

export interface WeekLayout {
  readonly bars: readonly WeekBar[];
  /** Je Tag, wie viele Balken keinen Platz haben. */
  readonly hidden: readonly number[];
  /** Zeilen des ganztägigen Bereichs, 0 = keiner. */
  readonly lanes: number;
  readonly blocks: readonly WeekBlock[];
  readonly firstHour: number;
  readonly lastHour: number;
}

interface Segment {
  readonly event: CalendarEvent;
  readonly day: number;
  readonly start: number;
  readonly end: number;
}

/** Minuten seit Mitternacht nach der Uhr in Berlin. */
export function minuteOfDay(value: string | Date): number {
  const [hours, minutes] = formatTime(value).split(':').map(Number);
  return hours * 60 + minutes;
}

/** Ordnet die Termine der Woche ab `monday` an: Balken oben, Termine mit Uhrzeit im Raster, gleichzeitige nebeneinander. */
export function layoutWeek(events: readonly CalendarEvent[], monday: string): WeekLayout {
  const days = Array.from({ length: 7 }, (_, i) => shiftDay(monday, i));
  const inWeek = events.filter((e) => e.firstDay <= days[6] && e.lastDay >= days[0]);

  const segments = inWeek.filter((e) => !isBar(e)).flatMap((event) => segmentsOf(event, days));
  const firstHour = Math.min(FIRST_HOUR, ...segments.map((s) => Math.floor(s.start / 60)));
  const lastHour = Math.max(LAST_HOUR, ...segments.map((s) => Math.ceil(s.end / 60)));

  return { ...layoutBars(inWeek.filter(isBar), days), blocks: layoutBlocks(segments, firstHour, lastHour), firstHour, lastHour };
}

function isBar(event: CalendarEvent): boolean {
  return !event.start || !event.end || Date.parse(event.end) - Date.parse(event.start) >= DAY_MINUTES * 60_000;
}

function layoutBars(events: readonly CalendarEvent[], days: readonly string[]) {
  const spans = events
    .map((event) => ({
      event,
      from: event.firstDay <= days[0] ? 0 : days.indexOf(event.firstDay),
      to: event.lastDay >= days[6] ? 6 : days.indexOf(event.lastDay),
    }))
    .sort((a, b) => a.from - b.from || b.to - a.to);
  /** Je Zeile der letzte belegte Tag. */
  const ends: number[] = [];
  const placed = spans.map((span) => {
    const free = ends.findIndex((end) => end < span.from);
    const lane = free < 0 ? ends.length : free;
    ends[lane] = span.to;
    return { ...span, lane };
  });
  const shown = ends.length > MAX_LANES ? MAX_LANES - 1 : ends.length;
  return {
    bars: placed.filter((b) => b.lane < shown),
    hidden: days.map((_, i) => placed.filter((b) => b.lane >= shown && b.from <= i && b.to >= i).length),
    lanes: Math.min(ends.length, MAX_LANES),
  };
}

function segmentsOf(event: CalendarEvent, days: readonly string[]): Segment[] {
  const endsNextMidnight = dayKey(event.end!) > event.lastDay;
  return days.flatMap((day, i) =>
    day < event.firstDay || day > event.lastDay
      ? []
      : [
          {
            event,
            day: i,
            start: day === event.firstDay ? minuteOfDay(event.start!) : 0,
            end: day < event.lastDay || endsNextMidnight ? DAY_MINUTES : minuteOfDay(event.end!),
          },
        ],
  );
}

function layoutBlocks(segments: readonly Segment[], firstHour: number, lastHour: number): WeekBlock[] {
  const from = firstHour * 60;
  const range = lastHour * 60 - from;
  const minLength = range / GRID_LINES;
  const blocks: WeekBlock[] = [];

  for (let day = 0; day < 7; day++) {
    const items = segments
      .filter((s) => s.day === day)
      .map((s) => {
        // Kurze Termine brauchen Platz für den Titel, am unteren Rand nach oben
        const length = Math.max(s.end - s.start, minLength);
        const start = Math.min(s.start, lastHour * 60 - length);
        return { event: s.event, start, end: start + length, column: 0 };
      })
      .sort((a, b) => a.start - b.start || b.end - a.end);

    // Eine Gruppe reicht, solange sich Termine überschneiden; alle darin sind gleich breit
    let group: typeof items = [];
    let groupEnd = 0;
    const flush = () => {
      const columns = Math.max(0, ...group.map((i) => i.column)) + 1;
      for (const item of group) {
        blocks.push({
          event: item.event,
          day,
          top: ((item.start - from) / range) * 100,
          height: ((item.end - item.start) / range) * 100,
          left: (item.column / columns) * 100,
          width: 100 / columns,
        });
      }
      group = [];
    };
    for (const item of items) {
      if (item.start >= groupEnd) {
        flush();
        groupEnd = 0;
      }
      while (group.some((other) => other.column === item.column && other.end > item.start)) {
        item.column++;
      }
      group.push(item);
      groupEnd = Math.max(groupEnd, item.end);
    }
    flush();
  }
  return blocks;
}
