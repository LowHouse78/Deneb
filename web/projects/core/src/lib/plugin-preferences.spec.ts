import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { DashboardApi } from './dashboard-api';
import { DashboardHub } from './dashboard-hub';
import { PREFERENCES_SAVE_DELAY_MS, PluginPreferences } from './plugin-preferences';

class FakeHub {
  readonly preferencesChanged$ = new Subject<string>();
  readonly connected$ = new Subject<void>();
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (error: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

describe('PluginPreferences', () => {
  let hub: FakeHub;
  let api: { preferences: ReturnType<typeof vi.fn>; savePreferences: ReturnType<typeof vi.fn> };
  let prefs: PluginPreferences;
  let stored: unknown;

  beforeEach(() => {
    vi.useFakeTimers();
    stored = { compare: true };
    hub = new FakeHub();
    api = {
      preferences: vi.fn(async () => stored),
      savePreferences: vi.fn(async (_id: string, value: unknown) => {
        stored = value;
        return value;
      }),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: DashboardHub, useValue: hub },
        { provide: DashboardApi, useValue: api },
      ],
    });
    prefs = TestBed.inject(PluginPreferences);
  });

  afterEach(() => vi.useRealTimers());

  it('lädt erst auf Anforderung und unterscheidet „nicht geladen“ von „nichts gespeichert“', async () => {
    expect(prefs.value('astro')).toBeUndefined();

    prefs.watch('astro');
    prefs.watch('astro');
    await vi.advanceTimersByTimeAsync(0);

    expect(api.preferences).toHaveBeenCalledTimes(1);
    expect(prefs.value('astro')).toEqual({ compare: true });

    stored = null;
    hub.preferencesChanged$.next('astro');
    await vi.advanceTimersByTimeAsync(0);
    expect(prefs.value('astro')).toBeNull();
  });

  it('zeigt Änderungen sofort und schickt mehrere kurz hintereinander als eine Anfrage', async () => {
    prefs.watch('astro');
    await vi.advanceTimersByTimeAsync(0);

    prefs.save('astro', { compare: false });
    prefs.save('astro', { compare: false, markers: false });

    expect(prefs.value('astro')).toEqual({ compare: false, markers: false });
    expect(prefs.state('astro')).toBe('saving');
    expect(api.savePreferences).not.toHaveBeenCalled();

    await vi.advanceTimersByTimeAsync(PREFERENCES_SAVE_DELAY_MS);

    expect(api.savePreferences).toHaveBeenCalledTimes(1);
    expect(api.savePreferences).toHaveBeenCalledWith('astro', { compare: false, markers: false });
    expect(prefs.state('astro')).toBe('saved');
  });

  it('lädt neu, wenn ein anderes Gerät speichert, aber nicht über eine eigene ungespeicherte Änderung', async () => {
    prefs.watch('astro');
    await vi.advanceTimersByTimeAsync(0);

    stored = { compare: false, fromOtherDevice: true };
    hub.preferencesChanged$.next('astro');
    await vi.advanceTimersByTimeAsync(0);
    expect(prefs.value('astro')).toEqual({ compare: false, fromOtherDevice: true });

    prefs.save('astro', { mine: true });
    hub.preferencesChanged$.next('astro');
    await vi.advanceTimersByTimeAsync(0);
    expect(prefs.value('astro')).toEqual({ mine: true });
  });

  it('verwirft eine Ladeantwort, wenn inzwischen hier geändert wurde', async () => {
    const slow = deferred<unknown>();
    api.preferences.mockReturnValueOnce(slow.promise);
    prefs.watch('astro');

    prefs.save('astro', { mine: true });
    slow.resolve({ old: true });
    await vi.advanceTimersByTimeAsync(0);

    expect(prefs.value('astro')).toEqual({ mine: true });
  });

  it('meldet Fehler beim Speichern und versucht es nach dem Wiederverbinden erneut', async () => {
    prefs.watch('astro');
    await vi.advanceTimersByTimeAsync(0);
    api.savePreferences.mockRejectedValueOnce(new Error('offline'));
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);

    prefs.save('astro', { compare: false });
    await vi.advanceTimersByTimeAsync(PREFERENCES_SAVE_DELAY_MS);
    expect(prefs.state('astro')).toBe('error');
    expect(prefs.value('astro')).toEqual({ compare: false });

    hub.connected$.next();
    await vi.advanceTimersByTimeAsync(0);

    expect(api.savePreferences).toHaveBeenCalledTimes(2);
    expect(prefs.state('astro')).toBe('saved');
    expect(stored).toEqual({ compare: false });
    warn.mockRestore();
  });

  it('lädt nach dem Wiederverbinden neu (Meldungen könnten verpasst sein)', async () => {
    prefs.watch('astro');
    await vi.advanceTimersByTimeAsync(0);

    stored = { compare: false };
    hub.connected$.next();
    await vi.advanceTimersByTimeAsync(0);

    expect(api.preferences).toHaveBeenCalledTimes(2);
    expect(prefs.value('astro')).toEqual({ compare: false });
  });
});
