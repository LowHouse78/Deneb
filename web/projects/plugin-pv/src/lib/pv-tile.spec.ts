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
      '6 W Ausgeglichen',
      '15 % Akku lädt',
    ]);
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
    const el = render({ ...sample, now: { ...sample.now, batteryW: null, batterySoc: null } });

    expect(el.querySelectorAll('.fact').length).toBe(2);
  });

  it('zeigt einen Hinweis, solange keine Daten da sind', () => {
    const el = render(null, { ...PV_INFO, lastRefresh: null, lastError: 'Keine Fronius-Anlage erreichbar.' });

    expect(text(el)).toContain('Noch nicht abgerufen · Abruf fehlgeschlagen');
    expect(text(el)).toContain('Keine PV-Daten – Keine Fronius-Anlage erreichbar.');
    expect(el.querySelector('dn-chip')).toBeNull();
  });
});
