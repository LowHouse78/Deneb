import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Clock, fixedClock, provideDashboardPlugins } from '@deneb/core';
import { TEST_UI, fakeStore, plugin } from '../test-support';
import { Home } from './home';

function render(plugins = [plugin('a', 'Large2x2'), plugin('b', 'Wide2x1')], loadState: 'ready' | 'loading' | 'error' = 'ready') {
  const { provider } = fakeStore(plugins, loadState);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideDashboardPlugins(TEST_UI),
      provider,
      { provide: Clock, useValue: fixedClock('2026-12-15T13:48:00Z') },
    ],
  });
  const fixture = TestBed.createComponent(Home);
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

describe('Home', () => {
  it('zeigt Uhrzeit, Datum und Anzahl der Plugins', () => {
    const el = render();

    expect(el.querySelector('.clock')?.textContent).toBe('14:48');
    expect(el.querySelector('h1')?.textContent).toBe('Dienstag, 15. Dezember');
    expect(el.querySelector('.active')?.textContent).toBe('2 Plugins aktiv');
  });

  it('zeigt je Plugin eine Kachel als Link auf die Detailansicht, in der Reihenfolge des Backends', () => {
    const el = render();
    const tiles = [...el.querySelectorAll('dn-plugin-tile')];

    expect(tiles.map((t) => t.className)).toEqual(['size-Large2x2', 'size-Wide2x1']);
    expect(tiles.map((t) => t.querySelector('a')?.getAttribute('href'))).toEqual(['/plugin/a', '/plugin/b']);
    expect(tiles[0].textContent).toContain('Kachel a: tile-a');
    expect(tiles[1].textContent).toContain('Keine Kachel für dieses Plugin installiert');
  });

  it('führt über den Button im Header zu den Einstellungen', () => {
    const actions = render().querySelector('header .actions')!;
    const settings = actions.querySelector('a[aria-label="Einstellungen"]');

    expect(settings?.getAttribute('href')).toBe('/settings');
    expect(actions.lastElementChild).toBe(settings);
  });

  it('füllt freie Rasterzellen mit dem Platzhalter', () => {
    expect(render().querySelector('.placeholder')).not.toBeNull();
  });

  it('zeigt keinen Platzhalter, wenn das Raster voll ist', () => {
    const full = [plugin('a', 'Large2x2'), plugin('b', 'Wide2x1'), plugin('c', 'Wide2x1')];
    expect(render(full).querySelector('.placeholder')).toBeNull();
  });

  it('zeigt, wenn der Dienst nicht erreichbar ist', () => {
    const el = render([], 'error');

    expect(el.querySelector('.notice')?.textContent).toContain('Dienst nicht erreichbar');
    expect(el.querySelector('dn-plugin-tile')).toBeNull();
  });
});
