import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Clock, fixedClock, provideDashboardPlugins } from '@deneb/core';
import { TEST_UI, fakeStore, plugin } from '../test-support';
import { Home } from './home';

function render(plugins = [plugin('a', 'Large2x2'), plugin('b', 'Wide2x1')], loadState: 'ready' | 'loading' | 'error' = 'ready') {
  const { provider } = fakeStore(plugins, loadState);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([{ path: '**', children: [] }]),
      provideDashboardPlugins(TEST_UI),
      provider,
      { provide: Clock, useValue: fixedClock('2026-12-15T13:48:00Z') },
    ],
  });
  const fixture = TestBed.createComponent(Home);
  fixture.autoDetectChanges();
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

  describe('mit mehreren Seiten', () => {
    const plugins = [plugin('a', 'Large2x2'), plugin('b', 'Wide2x1'), plugin('c', 'Wide2x1'), plugin('d', 'Wide2x1')];

    function setup() {
      const el = render(plugins);
      const fixture = TestBed.inject(ApplicationRef);
      const viewport = el.querySelector<HTMLElement>('.viewport')!;
      let time = 0;
      const pointer = (type: string, x: number, y = 0, buttons = 1) =>
        viewport.querySelector('a')!.dispatchEvent(
          Object.defineProperty(
            new PointerEvent(type, { bubbles: true, cancelable: true, isPrimary: true, pointerId: 1, clientX: x, clientY: y, buttons }),
            'timeStamp',
            { value: (time += 200) },
          ),
        );
      return {
        el,
        pointer,
        visible: () => [...el.querySelectorAll('.page')].findIndex((p) => !p.hasAttribute('inert')),
        swipe(from: number, to: number) {
          pointer('pointerdown', from);
          pointer('pointermove', (from + to) / 2);
          pointer('pointermove', to);
          pointer('pointerup', to, 0, 0);
          fixture.tick();
        },
        click() {
          const event = new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 });
          const reached = vi.fn((e: Event) => e.preventDefault());
          const link = viewport.querySelector('a')!;
          link.addEventListener('click', reached);
          link.dispatchEvent(event);
          link.removeEventListener('click', reached);
          return reached.mock.calls.length === 1;
        },
        tick: () => fixture.tick(),
      };
    }

    it('verteilt die Kacheln auf Seiten und zeigt die erste', () => {
      const { el, visible } = setup();

      expect([...el.querySelectorAll('.page')].map((p) => p.querySelectorAll('dn-plugin-tile').length)).toEqual([3, 1]);
      expect(el.querySelectorAll('.pager button')).toHaveLength(2);
      expect(visible()).toBe(0);
    });

    it('wechselt per Wischen und öffnet dabei keine Kachel', () => {
      const { swipe, visible, click } = setup();

      swipe(1500, 900);
      expect(visible()).toBe(1);
      expect(click()).toBe(false);
      expect(click()).toBe(true); // danach wieder normal antippbar

      swipe(1500, 900); // keine dritte Seite
      expect(visible()).toBe(1);
      swipe(400, 1000);
      expect(visible()).toBe(0);
    });

    it('zeigt auf dem Handy alle Kacheln auf einer Seite, ohne Wischen und Platzhalter', () => {
      const size = [window.innerWidth, window.innerHeight];
      Object.assign(window, { innerWidth: 390, innerHeight: 844 });
      try {
        const { el, swipe, visible, click } = setup();

        expect(el.querySelectorAll('.page')).toHaveLength(1);
        expect(el.querySelectorAll('dn-plugin-tile')).toHaveLength(4);
        expect(el.querySelector('.pager')).toBeNull();
        expect(el.querySelector('.placeholder')).toBeNull();

        swipe(300, 40);
        expect(visible()).toBe(0);
        expect(click()).toBe(true);
      } finally {
        Object.assign(window, { innerWidth: size[0], innerHeight: size[1] });
      }
    });

    it('bleibt bei kurzem oder senkrechtem Ziehen auf der Seite', () => {
      const { swipe, pointer, visible, click, tick } = setup();

      swipe(1000, 995);
      expect(click()).toBe(true); // leichtes Zittern ist noch ein Antippen
      swipe(1000, 800);
      expect(visible()).toBe(0);

      pointer('pointerdown', 1000, 100);
      pointer('pointermove', 980, 600);
      pointer('pointerup', 980, 600, 0);
      tick();
      expect(visible()).toBe(0);
    });

    it('verfolgt einen außerhalb losgelassenen Zeiger nicht weiter', () => {
      const { pointer, visible, tick, el } = setup();

      pointer('pointerdown', 1000);
      pointer('pointermove', 300, 0, 0);
      tick();

      expect(el.querySelector('.track')!.classList).not.toContain('dragging');
      expect(visible()).toBe(0);
    });

    it('wechselt per Seitenpunkt und Pfeiltasten und merkt sich die Seite', () => {
      const { el, visible, tick } = setup();

      el.querySelectorAll<HTMLButtonElement>('.pager button')[1].click();
      tick();
      expect(visible()).toBe(1);
      expect(el.querySelector('.pager [aria-current]')!.getAttribute('aria-label')).toBe('Seite 2 von 2');

      const again = TestBed.createComponent(Home); // zurück aus einer Detailansicht
      again.detectChanges();
      expect(again.nativeElement.querySelectorAll('.page')[1].hasAttribute('inert')).toBe(false);

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft' }));
      tick();
      expect(visible()).toBe(0);
    });
  });
});
