import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { DashboardApi } from './dashboard-api';
import { DashboardHub, HubState } from './dashboard-hub';
import { DashboardStore } from './dashboard-store';
import { PluginInfo } from './models';

function info(id: string, extra: Partial<PluginInfo> = {}): PluginInfo {
  return { id, name: id, tileSize: 'Wide2x1', pollIntervalSeconds: 60, lastRefresh: null, lastAttempt: null, lastError: null, ...extra };
}

class FakeHub {
  readonly state = signal<HubState>('disconnected');
  readonly updated$ = new Subject<string>();
  readonly failed$ = new Subject<string>();
  readonly connected$ = new Subject<void>();
  started = 0;
  start(): void {
    this.started++;
  }
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  const promise = new Promise<T>((r) => (resolve = r));
  return { promise, resolve };
}

const flush = () => new Promise((r) => setTimeout(r, 0));

describe('DashboardStore', () => {
  let hub: FakeHub;
  let api: {
    plugins: ReturnType<typeof vi.fn>;
    plugin: ReturnType<typeof vi.fn>;
    tile: ReturnType<typeof vi.fn>;
    detail: ReturnType<typeof vi.fn>;
    refresh: ReturnType<typeof vi.fn>;
  };
  let store: DashboardStore;

  beforeEach(() => {
    hub = new FakeHub();
    api = {
      plugins: vi.fn(async () => [info('auto', { tileSize: 'Large2x2' }), info('astro')]),
      plugin: vi.fn(async (id: string) => info(id, { lastRefresh: '2026-12-15T13:39:00Z' })),
      tile: vi.fn(async (id: string) => ({ tile: id })),
      detail: vi.fn(async (id: string) => ({ detail: id })),
      refresh: vi.fn(async () => undefined),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: DashboardHub, useValue: hub },
        { provide: DashboardApi, useValue: api },
      ],
    });
    store = TestBed.inject(DashboardStore);
  });

  it('lädt beim Start Plugins und Kacheln und verbindet den Hub', async () => {
    expect(store.loadState()).toBe('loading');

    store.start();
    store.start();
    await flush();

    expect(hub.started).toBe(1);
    expect(store.loadState()).toBe('ready');
    expect(store.plugins().map((p) => p.id)).toEqual(['auto', 'astro']);
    expect(store.tile('auto')).toEqual({ tile: 'auto' });
    expect(store.detail('auto')).toBeNull();
    expect(api.detail).not.toHaveBeenCalled();
  });

  it('meldet einen Fehler, wenn die Plugin-Liste nicht geladen werden kann', async () => {
    api.plugins.mockRejectedValueOnce(new Error('offline'));

    store.start();
    await flush();

    expect(store.loadState()).toBe('error');
  });

  it('lädt bei PluginUpdated Status und Kachel neu, Details nur wenn angesehen', async () => {
    store.start();
    await flush();
    api.tile.mockResolvedValueOnce({ tile: 'neu' });

    hub.updated$.next('auto');
    await flush();

    expect(store.info('auto')?.lastRefresh).toBe('2026-12-15T13:39:00Z');
    expect(store.tile('auto')).toEqual({ tile: 'neu' });
    expect(api.detail).not.toHaveBeenCalled();

    store.watchDetail('auto');
    await flush();
    api.detail.mockResolvedValueOnce({ detail: 'neu' });
    hub.updated$.next('auto');
    await flush();

    expect(store.detail('auto')).toEqual({ detail: 'neu' });
  });

  it('lädt nach (Wieder-)Verbindung alles neu', async () => {
    store.start();
    await flush();
    store.watchDetail('astro');
    await flush();
    api.tile.mockClear();
    api.detail.mockClear();

    hub.connected$.next();
    await flush();

    expect(api.tile).toHaveBeenCalledTimes(2);
    expect(api.detail).toHaveBeenCalledWith('astro');
  });

  it('zeigt den Abruf als laufend, bis der Hub Erfolg oder Fehler meldet', async () => {
    store.start();
    await flush();

    await store.refresh('auto');
    expect(api.refresh).toHaveBeenCalledWith('auto');
    expect(store.isRefreshing('auto')).toBe(true);

    hub.failed$.next('auto');
    await flush();
    expect(store.isRefreshing('auto')).toBe(false);
    expect(api.plugin).toHaveBeenCalledWith('auto');
    expect(api.tile).toHaveBeenCalledTimes(2); // nur beim Start, nicht nach dem Fehler

    await store.refresh('auto');
    hub.updated$.next('auto');
    await flush();
    expect(store.isRefreshing('auto')).toBe(false);
  });

  it('beendet die Anzeige, wenn der Abruf nicht angestoßen werden kann', async () => {
    api.refresh.mockRejectedValueOnce(new Error('503'));
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);

    await store.refresh('auto');

    expect(store.isRefreshing('auto')).toBe(false);
  });

  it('verwirft eine langsame ältere Antwort zugunsten der neueren', async () => {
    store.start();
    await flush();
    const slow = deferred<unknown>();
    const fast = deferred<unknown>();
    api.tile.mockReturnValueOnce(slow.promise).mockReturnValueOnce(fast.promise);

    hub.updated$.next('auto');
    hub.updated$.next('auto');
    fast.resolve({ tile: 'neu' });
    await flush();
    slow.resolve({ tile: 'alt' });
    await flush();

    expect(store.tile('auto')).toEqual({ tile: 'neu' });
  });
});
