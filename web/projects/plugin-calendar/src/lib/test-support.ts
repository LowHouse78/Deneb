import { signal } from '@angular/core';
import { Clock, DashboardApi, DashboardStore, PluginInfo, fixedClock } from '@deneb/core';
import { CalendarEvent } from './models';

/** Freitag, 25.12.2026, 13:15 in Berlin – Zeitpunkt der Beispieldaten in docs/api/calendar-*.json. */
export const NOW = '2026-12-25T12:15:00Z';

export const CALENDAR_INFO: PluginInfo = {
  id: 'calendar',
  name: 'Kalender',
  tileSize: 'Wide2x1',
  pollIntervalSeconds: 300,
  lastRefresh: NOW,
  lastAttempt: NOW,
  lastError: null,
};

/** Termin mit Uhrzeit, Zeiten in Berliner Winterzeit: `timed('A', '2026-12-25 14:00', '2026-12-25 15:00')`. */
export function timed(title: string, start: string, end: string): CalendarEvent {
  const utc = (local: string) => new Date(`${local.replace(' ', 'T')}:00+01:00`).toISOString();
  return {
    id: title, calendarId: 'privat', title, location: null, allDay: false,
    start: utc(start), end: utc(end), firstDay: start.slice(0, 10), lastDay: end.slice(0, 10),
  };
}

export function wholeDays(title: string, firstDay: string, lastDay = firstDay): CalendarEvent {
  return { id: title, calendarId: 'familie', title, location: null, allDay: true, start: null, end: null, firstDay, lastDay };
}

export function providers(now = NOW, detailItem = vi.fn()) {
  return [
    { provide: Clock, useValue: fixedClock(now) },
    { provide: DashboardApi, useValue: { detailItem } as unknown as DashboardApi },
    { provide: DashboardStore, useValue: { isRefreshing: signal(false), refresh: vi.fn() } as unknown as DashboardStore },
  ];
}

/** Sichtbarer Text, Textstücke getrennt durch ein Leerzeichen. */
export function text(element: Element): string {
  const walker = element.ownerDocument.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  const parts: string[] = [];
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const part = (node.textContent ?? '').replace(/\s+/g, ' ').trim();
    if (part) {
      parts.push(part);
    }
  }
  return parts.join(' ');
}
