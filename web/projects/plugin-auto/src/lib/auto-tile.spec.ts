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
    expect(el.querySelector('dn-progress-bar')?.getAttribute('aria-valuenow')).toBe('69');
  });

  it('zeigt beim Laden Status und Balken in Grün', () => {
    const el = render({ ...sample, charging: { ...sample.charging!, state: 'Charging', rawStatus: 'charging' } });

    const chip = el.querySelector('dn-chip')!;
    expect(text(chip as HTMLElement)).toBe('Lädt');
    expect(chip.classList).toContain('tone-ok');
    expect(el.querySelector('dn-progress-bar .fill')!.classList).not.toContain('charging');
  });

  it('zeigt statt der Statusfelder die Laufleistung', () => {
    const el = render(sample);

    expect(el.querySelector('.fact')).toBeNull();
    expect(text(el.querySelector('.mileage-head')!)).toBe('Laufleistung 01.12.2026 – 30.11.2027');
    expect([...el.querySelectorAll('dn-auto-mileage-period')].map((p) => text(p as HTMLElement))).toEqual([
      'Jahr 3 % 491 von 15.000 km noch 14.509 km',
      'Dezember 39 % 491 von 1.250 km noch 759 km',
    ]);
  });

  it('färbt die Laufleistung ab der Warnschwelle rot', () => {
    const month = { ...sample.mileage!.month!, drivenKm: 1400, percent: 112, warning: true };
    const el = render({ ...sample, mileage: { ...sample.mileage!, month } });
    const periods = el.querySelectorAll('dn-auto-mileage-period');

    expect(periods[0].classList).not.toContain('warning');
    expect(periods[1].classList).toContain('warning');
    expect(periods[1].querySelector('.fill')!.classList).toContain('warn');
    expect(text(periods[1] as HTMLElement)).toBe('Dezember 112 % 1.400 von 1.250 km 150 km zu viel');
  });

  it('zeigt vor dem Vertragsbeginn nur das Startdatum und ohne Konfiguration nichts', () => {
    const before = render({ ...sample, mileage: { ...sample.mileage!, startDate: '2027-01-01', year: null, month: null } });
    expect(text(before.querySelector('.mileage')!)).toBe('Laufleistung 15.000 km pro Jahr Beginnt am 01.01.2027');

    TestBed.resetTestingModule();
    const without = render({ ...sample, mileage: null });
    expect(without.querySelector('.mileage')).toBeNull();
    expect(without.querySelector('.rule')).toBeNull();
  });

  it('zeigt einen Hinweis, solange keine Daten da sind', () => {
    const el = render(null, { ...AUTO_INFO, lastRefresh: null, lastError: 'Toyota-API Location: 401' });

    expect(text(el)).toContain('Noch nicht abgerufen · Abruf fehlgeschlagen');
    expect(text(el)).toContain('Keine Fahrzeugdaten – Toyota-API Location: 401');
    expect(el.querySelector('dn-chip')).toBeNull();
  });
});
