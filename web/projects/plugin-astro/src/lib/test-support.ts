import { signal } from '@angular/core';
import { Clock, DashboardApi, DashboardStore, PluginInfo, PluginPreferences, PreferencesSaveState, fixedClock } from '@deneb/core';
import { RANGE_STORAGE_KEY } from './prefs';

/** Donnerstag, 17.12.2026, 23:30 in Berlin – Zeitpunkt der Beispieldaten in docs/api/astro-*.json. */
export const NOW = '2026-12-17T22:30:00Z';

export const ASTRO_INFO: PluginInfo = {
  id: 'astro',
  name: 'Astrosession',
  tileSize: 'Wide2x1',
  pollIntervalSeconds: 60,
  lastRefresh: NOW,
  lastAttempt: NOW,
  lastError: null,
};

/**
 * Ersatz für die Einstellungen im Host: `stored` = was der Host liefert (`undefined` = noch nicht geladen),
 * `save` übernimmt sofort und merkt sich jede Speicherung.
 */
export class FakePreferences {
  readonly stored = signal<unknown>(null);
  readonly saveState = signal<PreferencesSaveState>('idle');
  readonly saved: unknown[] = [];
  readonly watch = vi.fn();

  value(): unknown {
    return this.stored();
  }

  state(): PreferencesSaveState {
    return this.saveState();
  }

  save(_id: string, value: unknown): void {
    this.saved.push(value);
    this.stored.set(value);
  }
}

/**
 * Store-Ersatz: Refresh-Status und -Aufruf (dn-detail-header) und Kacheldaten (Einstellungen), dazu die
 * Einstellungen im Host ({@link FakePreferences}). `detailItem` liefert einzelne Sessions. `tile` ist ein Signal, damit Tests die Daten nachträglich ändern können.
 */
export function fakeStoreProviders(tile: unknown = null, preferences = new FakePreferences(), detailItem = vi.fn()) {
  const refreshing = signal(false);
  const tileData = signal<unknown>(tile);
  const store = {
    isRefreshing: () => refreshing(),
    refresh: vi.fn(async () => undefined),
    tile: () => tileData(),
  };
  return [
    { provide: Clock, useValue: fixedClock(NOW) },
    { provide: DashboardApi, useValue: { detailItem, credentials: async () => ({ fields: [] }) } as unknown as DashboardApi },
    { provide: DashboardStore, useValue: store as unknown as DashboardStore },
    { provide: PluginPreferences, useValue: preferences as unknown as PluginPreferences },
  ];
}

/** Zeitraum aus früheren Tests entfernen (AstroPrefs liest ihn beim Anlegen aus dem localStorage). */
export function clearPrefs(): void {
  localStorage.removeItem(RANGE_STORAGE_KEY);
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
