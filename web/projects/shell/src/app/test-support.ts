import { Component, input, signal } from '@angular/core';
import { DashboardPluginUi, DashboardStore, HubState, LoadState, PluginInfo } from '@deneb/core';

export function plugin(id: string, tileSize: PluginInfo['tileSize']): PluginInfo {
  return { id, name: `Plugin ${id}`, tileSize, pollIntervalSeconds: 60, lastRefresh: null, lastAttempt: null, lastError: null };
}

@Component({ selector: 'dn-test-tile', template: `Kachel {{ info().id }}: {{ data() }}` })
export class TestTile {
  readonly info = input.required<PluginInfo>();
  readonly data = input<unknown>(null);
}

@Component({ selector: 'dn-test-detail', template: `Detail {{ info().id }}: {{ data() }}` })
export class TestDetail {
  readonly info = input.required<PluginInfo>();
  readonly data = input<unknown>(null);
}

export const TEST_UI: DashboardPluginUi = { id: 'a', tile: TestTile, detail: TestDetail };

/** Store-Ersatz mit festen Daten. */
export function fakeStore(plugins: PluginInfo[], loadState: LoadState = 'ready') {
  const fake = {
    plugins: signal(plugins),
    loadState: signal(loadState),
    hubState: signal<HubState>('connected'),
    info: (id: string) => plugins.find((p) => p.id === id),
    tile: (id: string) => `tile-${id}`,
    detail: (id: string) => `detail-${id}`,
    isRefreshing: () => false,
    refresh: vi.fn(async () => undefined),
    watchDetail: vi.fn(),
  };
  return { fake, provider: { provide: DashboardStore, useValue: fake as unknown as DashboardStore } };
}
