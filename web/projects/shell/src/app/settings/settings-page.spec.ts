import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Clock, DashboardApi, DashboardHub, PluginInfo, fixedClock, provideDashboardPlugins } from '@deneb/core';
import { Subject } from 'rxjs';
import { TEST_UI, fakeStore, plugin } from '../test-support';
import { SettingsPage } from './settings-page';

@Component({ selector: 'dn-test-settings', template: `Einstellungen von {{ info().id }}` })
class TestSettings {
  readonly info = input.required<PluginInfo>();
}

function render(id?: string, plugins = [plugin('a', 'Large2x2'), plugin('b', 'Wide2x1')], loadState: 'ready' | 'error' = 'ready') {
  const { provider } = fakeStore(plugins, loadState);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideDashboardPlugins({ ...TEST_UI, icon: 'car', settings: TestSettings }),
      provider,
      { provide: DashboardApi, useValue: { preferences: async () => null, display: async () => ({ available: true }), power: async () => ({ enabled: false, local: false }), slideshow: async () => ({ path: '/srv/deneb/bilder', count: 0 }) } },
      { provide: DashboardHub, useValue: { preferencesChanged$: new Subject<string>(), connected$: new Subject<void>() } },
      { provide: Clock, useValue: fixedClock('2026-12-15T13:48:00Z') },
    ],
  });
  const fixture = TestBed.createComponent(SettingsPage);
  if (id) {
    fixture.componentRef.setInput('id', id);
  }
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

const text = (el: Element | null) => (el?.textContent ?? '').replace(/\s+/g, ' ').trim();
/** Feld „Bezeichnung: Wert“ */
const field = (el: Element) => `${text(el.querySelector('dt'))}: ${text(el.querySelector('dd'))}`;

describe('SettingsPage', () => {
  it('zeigt „Allgemein“ zuerst und ohne Id gewählt, danach die Plugins in der Reihenfolge des Backends', () => {
    const el = render();
    const links = [...el.querySelectorAll('nav a')];

    expect(links.map((a) => text(a))).toEqual(['Allgemein', 'Plugin a', 'Plugin b']);
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/settings/general', '/settings/a', '/settings/b']);
    expect(links.map((a) => a.getAttribute('aria-current'))).toEqual(['page', null, null]);
    expect(text(el.querySelector('h2'))).toBe('Allgemein');
    expect(el.querySelector('dn-general-settings')).not.toBeNull();
    expect(el.querySelector('header a')?.getAttribute('href')).toBe('/');
  });

  it('zeigt den Status und die Einstellungen, die das Plugin registriert', () => {
    const el = render('a', [{ ...plugin('a', 'Large2x2'), pollIntervalSeconds: 900, lastRefresh: '2026-12-15T13:39:00Z' }]);

    expect([...el.querySelectorAll('.facts .field')].map(field)).toEqual([
      'Kachel: 2 × 2',
      'Abruf: alle 15 min',
      'Letzter Abruf: 14:39',
    ]);
    expect(text(el.querySelector('dn-test-settings'))).toBe('Einstellungen von a');
    expect(el.querySelector('.empty')).toBeNull();
  });

  it('zeigt einen Hinweis, solange ein Plugin keine eigenen Einstellungen hat', () => {
    const el = render('b');

    expect(el.querySelectorAll('nav a')[2].getAttribute('aria-current')).toBe('page');
    expect(el.querySelector('dn-test-settings')).toBeNull();
    expect(text(el.querySelector('.empty'))).toBe('Für Plugin b gibt es noch keine Einstellungen.');
  });

  it('hebt einen fehlgeschlagenen Abruf hervor', () => {
    const failed = { ...plugin('a', 'Large2x2'), lastAttempt: '2026-12-15T13:40:00Z', lastError: 'Timeout' };
    const last = render('a', [failed]).querySelectorAll('.facts .field')[2];

    expect(last.classList).toContain('warn');
    expect(field(last)).toBe('Letzter Abruf: fehlgeschlagen 14:40');
  });

  it('meldet unbekannte Plugins und einen nicht erreichbaren Dienst', () => {
    expect(text(render('gibts-nicht').querySelector('.panel'))).toBe('Plugin „gibts-nicht“ gibt es nicht.');

    TestBed.resetTestingModule();
    const offline = render(undefined, [], 'error');
    expect(text(offline.querySelector('.notice'))).toBe('Dienst nicht erreichbar – neuer Versuch läuft');
    expect(offline.querySelector('nav')).toBeNull();
  });
});
