import { signal } from '@angular/core';
import { Clock, DashboardStore, PluginInfo, fixedClock } from '@deneb/core';

/** Dienstag, 15.12.2026, 14:39 in Berlin – passend zu den Beispieldaten in docs/api/. */
export const NOW = '2026-12-15T13:39:00Z';

export const AUTO_INFO: PluginInfo = {
  id: 'auto',
  name: 'Toyota C-HR+',
  tileSize: 'Large2x2',
  pollIntervalSeconds: 900,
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
