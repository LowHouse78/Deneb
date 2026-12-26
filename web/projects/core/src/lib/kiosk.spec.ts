import { TestBed } from '@angular/core/testing';
import { KioskMode } from './kiosk';

describe('KioskMode', () => {
  const html = document.documentElement;

  function start(search: string): KioskMode {
    window.history.replaceState(null, '', `/${search}`);
    TestBed.resetTestingModule();
    return TestBed.inject(KioskMode);
  }

  function menuOpens(target: Element): boolean {
    const event = new MouseEvent('contextmenu', { bubbles: true, cancelable: true });
    target.dispatchEvent(event);
    return !event.defaultPrevented;
  }

  afterEach(() => {
    localStorage.clear();
    html.classList.remove('kiosk');
    window.history.replaceState(null, '', '/');
  });

  it('ist ohne ?kiosk aus', () => {
    expect(start('').active).toBe(false);
    expect(html.classList.contains('kiosk')).toBe(false);
  });

  it('schaltet sich mit ?kiosk ein und bleibt an, bis ?kiosk=0 kommt', () => {
    expect(start('?kiosk').active).toBe(true);
    expect(html.classList.contains('kiosk')).toBe(true);

    expect(start('').active).toBe(true); // nach dem Wechsel auf eine andere Seite

    expect(start('?kiosk=0').active).toBe(false);
    expect(html.classList.contains('kiosk')).toBe(false);
  });

  it('unterdrückt das Kontextmenü, außer in Eingabefeldern', () => {
    start('?kiosk');
    const div = document.body.appendChild(document.createElement('div'));
    const input = document.body.appendChild(document.createElement('input'));

    expect(menuOpens(div)).toBe(false);
    expect(menuOpens(input)).toBe(true);

    div.remove();
    input.remove();
  });
});
