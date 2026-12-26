import { TestBed } from '@angular/core/testing';
import tileJson from '../../../../../../docs/api/astro-tile.json';
import { AstroTileData } from '../models';
import { AstroPrefs } from '../prefs';
import { ASTRO_INFO, clearPrefs, fakeStoreProviders, text } from '../test-support';
import { AstroTile } from './astro-tile';

const sample = tileJson as unknown as AstroTileData;

function render(data: AstroTileData | null, info = ASTRO_INFO, setup?: (prefs: AstroPrefs) => void) {
  TestBed.configureTestingModule({ providers: fakeStoreProviders() });
  setup?.(TestBed.inject(AstroPrefs));
  const fixture = TestBed.createComponent(AstroTile);
  fixture.componentRef.setInput('info', info);
  fixture.componentRef.setInput('data', data);
  fixture.detectChanges();
  return { el: fixture.nativeElement as HTMLElement, fixture };
}

describe('AstroTile', () => {
  beforeEach(() => clearPrefs());

  it('zeigt RMS, HFR und den Guiding-Verlauf mit Ausreißern (Beispiel aus docs/api)', () => {
    const { el } = render(sample);

    expect(text(el.querySelector('dn-tile-header')!)).toBe(
      'Astrosession Demo-Daten · Abgerufen 23:30 · M 33 · Bild #100 Läuft',
    );
    expect([...el.querySelectorAll('.value-block')].map((b) => text(b))).toEqual([
      'RMS Total 0,59 ″ RA 0,42″ · Dec 0,41″',
      'HFR 2,37 px +0,03 ggü. Median',
    ]);
    expect(el.querySelectorAll('dn-astro-time-chart .point').length).toBe(5);
    expect(text(el.querySelector('.legend')!)).toBe('Total RA Dec 5 Ausreißer über 1,00″');
  });

  it('nimmt die Grenze aus den Einstellungen', () => {
    const { el } = render(sample, ASTRO_INFO, (prefs) => prefs.update({ rmsMax: 'off' }));

    expect(text(el.querySelector('.legend')!)).toMatch(/^Total RA Dec \d+ Ausreißer$/);
  });

  it('zeigt eine beendete Session mit Datum und Ziel', () => {
    const { el } = render({ ...sample, source: 'Demo', session: { ...sample.session!, isLive: false } });

    expect(text(el.querySelector('dn-tile-header')!)).toBe(
      'Astrosession Demo-Daten · Abgerufen 23:30 · 17.12. · M 33 Beendet',
    );
  });

  it('zeigt Hinweise ohne Datenquelle, ohne Bilder und ohne Daten', () => {
    expect(text(render({ ...sample, source: 'None', session: null, frames: [] }).el)).toBe(
      'Astrosession StarMessenger · N.I.N.A. Nicht verbunden Datenquelle ausgeschaltet (Konfiguration Astro:Mode). Details',
    );
    TestBed.resetTestingModule();
    expect(text(render({ ...sample, session: null, frames: [] }).el)).toContain('Keine Session Noch keine Aufnahmen.');
    TestBed.resetTestingModule();
    expect(text(render(null, { ...ASTRO_INFO, lastRefresh: null, lastError: 'Zeitüberschreitung' }).el)).toContain(
      'Keine Astro-Daten – Zeitüberschreitung',
    );
  });
});
