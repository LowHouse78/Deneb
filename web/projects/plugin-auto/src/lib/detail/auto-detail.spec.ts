import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import detailJson from '../../../../../../docs/api/auto-detail.json';
import { AutoDetailData } from '../models';
import { AUTO_INFO, fakeStoreProviders, text } from '../test-support';
import { AutoDetail } from './auto-detail';

const sample = detailJson as unknown as AutoDetailData;

function render(data: AutoDetailData | null) {
  TestBed.configureTestingModule({ providers: [provideRouter([]), ...fakeStoreProviders()] });
  const fixture = TestBed.createComponent(AutoDetail);
  fixture.componentRef.setInput('info', AUTO_INFO);
  fixture.componentRef.setInput('data', data);
  fixture.detectChanges();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

describe('AutoDetail', () => {
  it('zeigt Kopfzeile und obere Karten (Beispiel aus docs/api)', () => {
    const { el } = render(sample);

    expect(text(el.querySelector('dn-detail-header')!)).toContain('VIN …000000 · Fahrzeug meldete zuletzt gestern 18:18');
    expect(text(el.querySelector('dn-detail-header')!)).toContain('Abgerufen 14:39');
    expect(text(el.querySelector('dn-auto-charge-card')!)).toBe('Ladestand Lädt nicht 69 % Ladevorgang unterbrochen · So 14:51');
    expect(text(el.querySelector('dn-auto-range-card')!)).toBe('Restreichweite 326 km mit Klimaanlage ohne Klimaanlage 351 km');
    expect(text(el.querySelector('dn-auto-location-card')!)).toContain('seit gestern 18:08 50,00000° N · 8,00000° O');
  });

  it('zeigt Warnbanner und Fahrzeugfelder', () => {
    const { el } = render(sample);
    const card = el.querySelector('dn-auto-vehicle-card')!;

    expect(text(card.querySelector('.banner')!)).toBe('Reifendruck-Warnsystem Wartung · Schweregrad 4 · seit Sa 13:41');
    expect([...card.querySelectorAll('.field')].map((f) => text(f as HTMLElement))).toEqual([
      'Türen Verriegelt 4 + Heckklappe zu',
      'Fenster Geschlossen alle 4',
      'Motorhaube Zu geschlossen',
      'Licht Aus inkl. Warnblinker',
      'Klima Aus gestoppt',
      'Kilometer 491 km Gesamtstand',
    ]);
  });

  it('gruppiert Meldungen nach Tag und wechselt zum Service', () => {
    const { fixture, el } = render(sample);
    const card = el.querySelector('dn-auto-history-card')!;

    expect([...card.querySelectorAll('.day')].map((d) => text(d as HTMLElement)).slice(0, 2)).toEqual([
      'Sonntag, 13.12.',
      'Samstag, 12.12.',
    ]);
    expect(card.querySelectorAll('li').length).toBe(13);
    expect(text(card.querySelector('li')!)).toBe('Ladevorgang unterbrochen Laden · Fernzugriff 14:51');

    const serviceTab = [...card.querySelectorAll('button')].find((b) => text(b) === 'Service')!;
    serviceTab.click();
    fixture.detectChanges();

    expect(serviceTab.getAttribute('aria-pressed')).toBe('true');
    expect([...card.querySelectorAll('li')].map((li) => text(li as HTMLElement))).toEqual([
      'Reparatur RPR Autohaus Muster GmbH 07.12.2026 bei 10 km',
      'Fahrzeugübergabe VDE Autohaus Muster GmbH 03.12.2026 bei 0 km',
    ]);
  });

  it('weist auf nicht erreichbare Quellen hin und zeigt fehlende Abschnitte als leer', () => {
    const { el } = render({
      ...sample,
      vehicle: null,
      location: null,
      sources: sample.sources.map((s) => (s.endpoint === 'VehicleStatus' ? { ...s, lastSuccess: null, lastError: 'Pfad fehlt' } : s)),
    });

    expect(text(el.querySelector('dn-detail-header')!)).toContain('1 Quelle nicht erreichbar');
    expect(text(el.querySelector('dn-auto-vehicle-card .sub')!)).toBe('Kein Fahrzeugstatus verfügbar');
    expect(text(el.querySelector('dn-auto-location-card')!)).toContain('Kein Standort bekannt');
  });
});
