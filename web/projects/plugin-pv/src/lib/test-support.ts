import { signal } from '@angular/core';
import { Clock, DashboardStore, PluginInfo, fixedClock } from '@deneb/core';
import { PvHistoryPoint } from './models';

/** Donnerstag, 17.12.2026, 10:11 in Berlin – passend zu den Beispieldaten in docs/api/pv-*.json. */
export const NOW = '2026-12-17T09:11:00Z';

export const PV_INFO: PluginInfo = {
  id: 'pv',
  name: 'Photovoltaik',
  tileSize: 'Wide2x1',
  pollIntervalSeconds: 15,
  lastRefresh: NOW,
  lastAttempt: NOW,
  lastError: null,
};

/** Store-Ersatz für Komponenten, die nur Refresh-Status und -Aufruf brauchen (dn-detail-header). */
export function fakeStoreProviders() {
  const refreshing = signal(false);
  const store = { isRefreshing: () => refreshing(), refresh: vi.fn(async () => undefined) };
  return [
    { provide: Clock, useValue: fixedClock(NOW) },
    { provide: DashboardStore, useValue: store as unknown as DashboardStore },
  ];
}

/** Tagesverlaufspunkt mit Vorgaben; `at` als Berliner Uhrzeit „HH:MM“ am 17.12.2026. */
export function point(time: string, values: Partial<Omit<PvHistoryPoint, 'at'>> = {}): PvHistoryPoint {
  return {
    at: new Date(`2026-12-17T${time}:00+01:00`).toISOString(),
    pvW: null,
    loadW: null,
    gridW: null,
    batteryW: null,
    soc: null,
    ...values,
  };
}

/** Sichtbarer Text wie gelesen: Textstücke getrennt durch ein Leerzeichen (Angular entfernt Leerraum zwischen Elementen). */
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
