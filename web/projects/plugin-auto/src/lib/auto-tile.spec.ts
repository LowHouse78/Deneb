import { TestBed } from '@angular/core/testing';
import tileJson from '../../../../../docs/api/auto-tile.json';
import { AutoTile } from './auto-tile';
import { AutoTileData } from './models';
import { AUTO_INFO, fakeStoreProviders, text } from './test-support';

const sample = tileJson as unknown as AutoTileData;

function render(data: AutoTileData | null, info = AUTO_INFO) {
  TestBed.configureTestingModule({ providers: fakeStoreProviders() });
  const fixture = TestBed.createComponent(AutoTile);
  fixture.componentRef.setInput('info', info);
  fixture.componentRef.setInput('data', data);
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

describe('AutoTile', () => {
  it('zeigt die Werte des Startbildschirms (Beispiel aus docs/api)', () => {
    const el = render(sample);
    const all = text(el);

    expect(all).toContain('Abgerufen 14:39 · Fahrzeug: gestern 18:18');
    expect(all).toContain('Lädt nicht');
    expect(text(el.querySelector('.num.big')!)).toBe('69');
    expect(text(el.querySelector('.num.mid')!)).toBe('326');
    expect(all).toContain('ohne: 351 km');
    expect([...el.querySelectorAll('.fact')].map((f) => text(f as HTMLElement))).toEqual([
      'Verriegelt alles zu',
      'Klima aus gestoppt',
      '1 Hinweis Reifendruck',
      'Geparkt seit gestern 18:08',
      '491 km Kilometerstand',
      '13 Meldungen alle gelesen',
    ]);
    expect(el.querySelector('dn-progress-bar')?.getAttribute('aria-valuenow')).toBe('69');
  });

  it('hebt Warnungen hervor', () => {
    const el = render({ ...sample, locks: { allLocked: false, allClosed: true } });

    const lock = el.querySelectorAll('.fact')[0];
    expect(lock.classList).toContain('tone-warn');
    expect(text(lock as HTMLElement)).toBe('Nicht verriegelt alles zu');
  });

  it('zeigt einen Hinweis, solange keine Daten da sind', () => {
    const el = render(null, { ...AUTO_INFO, lastRefresh: null, lastError: 'Toyota-API Location: 401' });

    expect(text(el)).toContain('Noch nicht abgerufen · Abruf fehlgeschlagen');
    expect(text(el)).toContain('Keine Fahrzeugdaten – Toyota-API Location: 401');
    expect(el.querySelector('dn-chip')).toBeNull();
  });
});
