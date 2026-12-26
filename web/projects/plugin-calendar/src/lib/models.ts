/* Typen zu `src/Deneb.Plugins.Calendar/Model/CalendarViewModels.cs`; Beispiele in docs/api/calendar-*.json. */

export type CalendarSourceKind = 'None' | 'Demo' | 'ICal';

export interface CalendarInfo {
  readonly id: string;
  readonly name: string;
  /** Warum der letzte Abruf dieses Kalenders scheiterte, sonst `null`; seine Termine sind dann von früher. */
  readonly error: string | null;
}

export interface CalendarEvent {
  /** Eindeutig je Vorkommen (Serientermine erscheinen einzeln). */
  readonly id: string;
  readonly calendarId: string;
  readonly title: string;
  readonly location: string | null;
  readonly allDay: boolean;
  /** UTC; `null` bei ganztägigen Terminen. */
  readonly start: string | null;
  readonly end: string | null;
  /** Kalendertage in Berlin („2026-12-25“), `lastDay` einschließlich. */
  readonly firstDay: string;
  readonly lastDay: string;
}

/** Termine von heute (auch beendete) und den nächsten 30 Tagen, sortiert. */
export interface CalendarTileData {
  readonly source: CalendarSourceKind;
  readonly fetchedAt: string;
  readonly calendars: readonly CalendarInfo[];
  readonly events: readonly CalendarEvent[];
}

/** Ein Monat; `events` ist vollständig für `from` (Montag der ersten Woche) bis `to` (gut zwei Wochen nach Monatsende). */
export interface CalendarMonthData {
  readonly source: CalendarSourceKind;
  readonly fetchedAt: string;
  /** „2026-12“, zugleich Schlüssel für `/detail/{key}`. */
  readonly month: string;
  readonly from: string;
  readonly to: string;
  readonly calendars: readonly CalendarInfo[];
  readonly events: readonly CalendarEvent[];
}
