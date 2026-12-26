import { TestBed } from '@angular/core/testing';
import tileJson from '../../../../../docs/api/pv-tile.json';
import { PvTileData } from './models';
import { PvTile } from './pv-tile';
import { PV_INFO, fakeStoreProviders, text } from './test-support';

const sample = tileJson as unknown as PvTileData;

function render(data: PvTileData | null, info = PV_INFO) {
  TestBed.configureTestingModule({ providers: fakeStoreProviders() });
  const fixture = TestBed.createComponent(PvTile);
  fixture.componentRef.setInput('info', info);
  fixture.componentRef.setInput('data', data);
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

describe('PvTile', () => {
  it('zeigt die Werte des Startbildschirms (Beispiel aus docs/api)', () => {
    const el = render(sample);

    expect(text(el)).toContain('Abgerufen 10:11 · heute 0,63 kWh');
    expect(text(el.querySelector('dn-chip')!)).toBe('Ausgeglichen');
    expect(text(el.querySelector('.value')!)).toBe('1,26 kW');
    expect([...el.querySelectorAll('.fact')].map((f) => text(f))).toEqual([
      '500 W Hausverbrauch',
      '8,42 kWh Auto angesteckt',
      '6 W Ausgeglichen',
      '15 % Akku lädt',
    ]);
  });

  it('zeigt das ladende Auto und den Hausverbrauch ohne Auto', () => {
    const el = render({
      ...sample,
      now: { ...sample.now, loadW: 4180, homeW: 500, vehicleW: 3680 },
      vehicle: { state: 'Charging', powerW: 3680, sessionWh: 1200 },
    });

    const facts = [...el.querySelectorAll('.fact')];
    expect(facts.slice(0, 2).map((f) => text(f))).toEqual(['500 W Hausverbrauch', '3,68 kW Auto lädt']);
    expect(facts[1].classList).toContain('tone-charge');
  });

  it('zeigt kein Auto, wenn keins angesteckt oder die Wallbox getrennt ist', () => {
    for (const state of ['NoCar', 'Offline'] as const) {
      const el = render({ ...sample, vehicle: { state, powerW: null, sessionWh: null } });
      expect(text(el)).not.toContain('Auto');
      TestBed.resetTestingModule();
    }
    expect(text(render({ ...sample, vehicle: { state: 'Complete', powerW: 0, sessionWh: 30_500 } }))).toContain(
      '30,5 kWh Auto geladen',
    );
  });

  it('zeigt Einspeisung und fehlende Anlagen', () => {
    const el = render({
      ...sample,
      now: { ...sample.now, gridW: -2400, pvW: 800, complete: false },
      systemsReachable: 1,
    });

    expect(text(el.querySelector('dn-chip')!)).toBe('Speist ein');
    expect(text(el.querySelector('.value')!)).toBe('800 W');
    expect(text(el)).toContain('1 Anlage nicht erreichbar');
    expect(el.querySelector('.fact')!.classList).toContain('tone-warn');
    expect(text(el.querySelector('.fact')!)).toBe('500 W Hausverbrauch (unvollständig)');
  });

  it('lässt den Akku weg, wenn keine Anlage einen hat', () => {
    const el = render({ ...sample, vehicle: null, now: { ...sample.now, batteryW: null, batterySoc: null } });

    expect(el.querySelectorAll('.fact').length).toBe(2);
  });

  it('zeigt einen Hinweis, solange keine Daten da sind', () => {
    const el = render(null, { ...PV_INFO, lastRefresh: null, lastError: 'Keine Fronius-Anlage erreichbar.' });

    expect(text(el)).toContain('Noch nicht abgerufen · Abruf fehlgeschlagen');
    expect(text(el)).toContain('Keine PV-Daten – Keine Fronius-Anlage erreichbar.');
    expect(el.querySelector('dn-chip')).toBeNull();
  });
});
