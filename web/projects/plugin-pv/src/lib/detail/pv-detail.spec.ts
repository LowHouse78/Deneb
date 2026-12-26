import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import detailJson from '../../../../../../docs/api/pv-detail.json';
import { PvDetailData } from '../models';
import { PV_INFO, fakeStoreProviders, point, text } from '../test-support';
import { PvDetail } from './pv-detail';

const sample = detailJson as unknown as PvDetailData;

function render(data: PvDetailData | null, info = PV_INFO) {
  TestBed.configureTestingModule({ providers: [...fakeStoreProviders(), provideRouter([])] });
  const fixture = TestBed.createComponent(PvDetail);
  fixture.componentRef.setInput('info', info);
  fixture.componentRef.setInput('data', data);
  fixture.detectChanges();
  return { el: fixture.nativeElement as HTMLElement, fixture };
}

const cards = (el: HTMLElement) => [...el.querySelectorAll('.top > *')].map((c) => text(c));

describe('PvDetail', () => {
  it('zeigt die Leistungskarten mit Auto (Beispiel aus docs/api)', () => {
    const { el } = render(sample);

    expect(text(el.querySelector('dn-detail-header')!)).toContain('2 Anlagen · Messwerte von heute 10:10');
    expect(el.querySelector('.top')!.classList).toContain('five');
    expect(cards(el)).toEqual([
      'Erzeugung 1,26 kW Heute erzeugt 0,63 kWh Hybrid 375 W Wechselrichter 2 884 W',
      'Hausverbrauch 500 W davon Fahrzeug laden 0 W Autarkie jetzt 100 % Eigenverbrauch jetzt 100 %',
      'Auto Angesteckt 0 W Seit Anstecken 8,42 kWh Heute geladen 0,00 kWh Modus Eco',
      'Netz Ausgeglichen 6 W Bezug 0,00 kWh Einspeisung 0,00 kWh Zeitraum seit 10:10',
      'Akku Lädt 15 % Leistung 703 W Kapazität 9,8 kWh Zelltemperatur 18,7 °C',
    ]);
  });

  it('ohne Wallbox bleiben es vier Karten, der Anteil des Autos ist unbekannt', () => {
    const { el } = render({ ...sample, vehicle: null, now: { ...sample.now, vehicleW: null } });

    expect(el.querySelector('.top')!.classList).not.toContain('five');
    expect(cards(el).map((c) => c.split(' ')[0])).toEqual(['Erzeugung', 'Hausverbrauch', 'Netz', 'Akku']);
    expect(cards(el)[1]).toContain('Hausverbrauch 500 W davon Fahrzeug laden – Autarkie jetzt');
  });

  it('zeigt beim Laden den Gesamtverbrauch und davon das Auto', () => {
    const vehicle = { ...sample.vehicle!, state: 'Charging' as const, powerW: 11_040, phases: 3, currentA: 16, sessionWh: 2500 };
    const now = { ...sample.now, loadW: 11_540, homeW: 500, vehicleW: 11_040, autarkyPercent: 11 };
    const { el } = render({ ...sample, now, vehicle });

    expect(cards(el)[1]).toBe(
      'Hausverbrauch 11,5 kW davon Fahrzeug laden 11,0 kW Autarkie jetzt 11 % Eigenverbrauch jetzt 100 %',
    );
    expect(cards(el)[2]).toBe('Auto Lädt 11,0 kW Seit Anstecken 2,50 kWh Heute geladen 0,00 kWh Ladestrom 3 × 16 A Modus Eco');
  });

  it('zeigt eine getrennte Wallbox mit Grund und letztem Stand', () => {
    const vehicle = {
      ...sample.vehicle!,
      connected: false,
      state: 'Offline' as const,
      powerW: null,
      sessionWh: null,
      todayWh: 4200,
      lastError: 'Anmeldung an der Wallbox abgelehnt – Passwort prüfen.',
    };
    const { el } = render({ ...sample, vehicle });

    expect(text(el.querySelector('dn-detail-header')!)).toContain('Wallbox nicht verbunden');
    expect(cards(el)[2]).toBe(
      'Auto Getrennt – Anmeldung an der Wallbox abgelehnt – Passwort prüfen. Heute geladen 4,20 kWh Zuletzt heute 10:10',
    );
  });

  it('zeigt Anlagen mit Zustand und Erträgen', () => {
    const { el } = render(sample);

    const systems = el.querySelector('dn-pv-systems-card')!;
    expect(text(systems)).toContain('Gesamt erzeugt 73,5 MWh · dieses Jahr 9,5 MWh');
    expect([...systems.querySelectorAll('.system')].map((s) => text(s))).toEqual([
      'Hybrid 9,92 kWp · Akku · Netzzähler In Betrieb PV jetzt 375 W Heute 0,07 kWh Gesamt 34,8 MWh',
      'Wechselrichter 2 4,96 kWp In Betrieb PV jetzt 884 W Heute 0,55 kWh Gesamt 38,8 MWh',
    ]);
  });

  it('markiert nicht erreichbare Anlagen und unvollständige Summen', () => {
    const wr2 = { ...sample.systems[1], reachable: false, pvW: null, acPowerW: null };
    const { el } = render({ ...sample, systems: [sample.systems[0], wr2], now: { ...sample.now, complete: false } });

    expect(text(el.querySelector('dn-detail-header')!)).toContain('Wechselrichter 2 nicht erreichbar');
    expect(cards(el)[0]).toContain('Wechselrichter 2 nicht erreichbar');
    expect(cards(el)[1]).toContain('Unvollständig');
    expect(text(el.querySelectorAll('.system')[1])).toContain('Nicht erreichbar seit heute 10:10');
  });

  it('zeigt einen Akku-Hinweis ohne Speicher und eine abweichende Betriebsart', () => {
    expect(cards(render({ ...sample, battery: null }).el).at(-1)).toBe('Akku Kein Speicher erkannt');
    TestBed.resetTestingModule();

    const battery = { ...sample.battery!, mode: 'Servicemodus', rawMode: 'service' };
    expect(cards(render({ ...sample, battery }).el).at(-1)).toContain('Betrieb Servicemodus');
  });

  it('zeichnet den Tagesverlauf und zeigt Werte bei Berührung', () => {
    const today = {
      ...sample.today,
      recordedFrom: '2026-12-16T23:00:00Z',
      points: [
        point('09:00', { pvW: 900, loadW: 400, gridW: -100, soc: 12 }),
        point('09:05', { pvW: 1300, loadW: 450, gridW: 50, soc: 13 }),
      ],
    };
    const { el, fixture } = render({ ...sample, today });
    const day = el.querySelector('dn-pv-day-card')!;

    expect(text(day)).toContain('Tagesverlauf Eigene Aufzeichnung Erzeugung Hausverbrauch Heute 17.12.2026');
    expect(text(day)).toContain('Erzeugt 0,02 kWh Verbraucht 0,01 kWh Autarkie 100 % Eigenverbrauch 100 %');
    expect(day.querySelector('.pv-line')!.getAttribute('d')).toMatch(/^M\d/);
    expect(day.querySelector('.plot')!.getAttribute('aria-label')).toContain('höchste Erzeugung 1,30 kW um 09:05');

    const plot = day.querySelector('.plot') as HTMLElement;
    plot.getBoundingClientRect = () => ({ left: 0, width: 2400, top: 0, height: 300 }) as DOMRect;
    // 09:07 → x = 9,1167 / 24 × 2400
    plot.dispatchEvent(Object.assign(new MouseEvent('pointerdown', { clientX: 911.7 }), { pointerType: 'touch' }));
    fixture.detectChanges();

    expect(text(day.querySelector('.tooltip')!)).toBe(
      '09:05–09:10 Erzeugung 1,30 kW Hausverbrauch 450 W Netzbezug 50 W Akku 13 %',
    );
    expect(day.querySelectorAll('.dot').length).toBe(2);
    expect(day.querySelector('.vehicle-line')).toBeNull();
    expect(text(day.querySelector('.legend')!)).toBe('Erzeugung Hausverbrauch');
  });

  it('zeigt das Auto im Tagesverlauf, wenn die Wallbox Werte geliefert hat', () => {
    const today = {
      ...sample.today,
      loadWh: 9000,
      vehicleWh: 7400,
      recordedFrom: '2026-12-16T23:00:00Z',
      points: [
        point('09:00', { pvW: 900, loadW: 4100, vehicleW: 3700, gridW: 3200, soc: 12 }),
        point('09:05', { pvW: 1300, loadW: 4100, vehicleW: 3700, gridW: 2800, soc: 13 }),
      ],
    };
    const { el, fixture } = render({ ...sample, today });
    const day = el.querySelector('dn-pv-day-card')!;

    expect(text(day.querySelector('.legend')!)).toBe('Erzeugung Hausverbrauch Auto');
    expect(text(day.querySelector('.stats')!)).toContain('Verbraucht 9,00 kWh davon Auto 7,40 kWh Autarkie');
    expect(day.querySelector('.vehicle-line')!.getAttribute('d')).toMatch(/^M\d/);

    const plot = day.querySelector('.plot') as HTMLElement;
    plot.getBoundingClientRect = () => ({ left: 0, width: 2400, top: 0, height: 300 }) as DOMRect;
    plot.dispatchEvent(Object.assign(new MouseEvent('pointerdown', { clientX: 911.7 }), { pointerType: 'touch' }));
    fixture.detectChanges();

    expect(text(day.querySelector('.tooltip')!)).toBe(
      '09:05–09:10 Erzeugung 1,30 kW Hausverbrauch 400 W Auto 3,70 kW Netzbezug 2,80 kW Akku 13 %',
    );
    expect(day.querySelectorAll('.dot').length).toBe(3);
  });

  it('zeigt einen Hinweis, solange keine Daten da sind', () => {
    const { el } = render(null, { ...PV_INFO, lastError: 'Keine Fronius-Anlage erreichbar.' });

    expect(text(el)).toContain('Keine PV-Daten – Keine Fronius-Anlage erreichbar.');
  });
});
