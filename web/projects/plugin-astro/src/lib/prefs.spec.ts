import { TestBed } from '@angular/core/testing';
import { PluginPreferences } from '@deneb/core';
import { AstroPrefs, DEFAULT_PREFS, RANGE_STORAGE_KEY, effectiveLimits, sanitize } from './prefs';
import { FakePreferences, clearPrefs } from './test-support';

function setup(stored: unknown = null) {
  const host = new FakePreferences();
  host.stored.set(stored);
  TestBed.configureTestingModule({ providers: [{ provide: PluginPreferences, useValue: host }] });
  return { host, prefs: TestBed.inject(AstroPrefs) };
}

const { range: _range, ...DEFAULT_SETTINGS } = DEFAULT_PREFS;

describe('Astro-Einstellungen', () => {
  beforeEach(() => clearPrefs());

  it('nimmt Grenzwerte aus StarMessenger, sonst den Standard', () => {
    expect(effectiveLimits(DEFAULT_PREFS, { hfrMax: 2.5, rmsMax: null, starsMin: 400 })).toEqual({
      hfrMax: 2.5,
      rmsMax: 1.0,
      starsMin: 400,
    });
    expect(effectiveLimits(DEFAULT_PREFS, null)).toEqual({ hfrMax: 3.0, rmsMax: 1.0, starsMin: 600 });
  });

  it('eigene Werte gehen vor, „Aus“ blendet die Grenze aus', () => {
    const prefs = { ...DEFAULT_PREFS, rmsMax: 0.8, hfrMax: 'off' as const };

    expect(effectiveLimits(prefs, { hfrMax: 2.5, rmsMax: 1.2, starsMin: 400 })).toEqual({
      hfrMax: null,
      rmsMax: 0.8,
      starsMin: 400,
    });
  });

  it('lädt die Einstellungen aus dem Host und gilt erst danach als bereit', () => {
    const { host, prefs } = setup();
    host.stored.set(undefined); // Host hat noch nicht geantwortet

    expect(host.watch).toHaveBeenCalledWith('astro');
    expect(prefs.ready()).toBe(false);
    expect(prefs.state()).toEqual(DEFAULT_PREFS);

    host.stored.set({ compare: true, rmsMax: 0.8 });

    expect(prefs.ready()).toBe(true);
    expect(prefs.state()).toMatchObject({ compare: true, rmsMax: 0.8, range: 'all' });
  });

  it('speichert Änderungen im Host, den Zeitraum aber nur im Browser', () => {
    const { host, prefs } = setup();

    prefs.update({ range: '1h' });
    TestBed.tick();
    expect(host.saved).toEqual([]);
    expect(localStorage.getItem(RANGE_STORAGE_KEY)).toBe('1h');

    prefs.update({ compare: true });
    prefs.togglePanel('rotator');
    prefs.toggleChannel('ntfy');
    prefs.update({ rmsMax: 0.8, starsMin: 'off' });

    expect(host.saved.length).toBe(4);
    expect(host.saved.at(-1)).toEqual({
      ...DEFAULT_SETTINGS,
      compare: true,
      panels: { ...DEFAULT_SETTINGS.panels, rotator: false },
      channels: { pushover: true, ntfy: false, email: true },
      rmsMax: 0.8,
      starsMin: 'off',
    });
    expect(prefs.state()).toMatchObject({ range: '1h', compare: true, rmsMax: 0.8 });

    prefs.resetLimits();
    expect(host.saved.at(-1)).toMatchObject({ hfrMax: null, rmsMax: null, starsMin: null });
  });

  it('merkt sich den Zeitraum je Gerät', () => {
    localStorage.setItem(RANGE_STORAGE_KEY, '3h');

    expect(setup().prefs.state().range).toBe('3h');
  });

  it('übernimmt vom Host nur gültige Werte', () => {
    expect(
      sanitize({
        compare: true,
        markers: 'ja',
        panels: { guiding: false, unbekannt: true },
        channels: { ntfy: false },
        hfrMax: 'off',
        rmsMax: -1,
        starsMin: 450,
        range: '1h',
      }),
    ).toEqual({
      ...DEFAULT_SETTINGS,
      compare: true,
      panels: { ...DEFAULT_SETTINGS.panels, guiding: false },
      channels: { pushover: true, ntfy: false, email: true },
      hfrMax: 'off',
      starsMin: 450,
    });
    expect(sanitize(null)).toEqual(DEFAULT_SETTINGS);
    expect(sanitize('kaputt')).toEqual(DEFAULT_SETTINGS);
    expect(sanitize({ panels: 'nein' }).panels).toEqual(DEFAULT_SETTINGS.panels);
  });
});
