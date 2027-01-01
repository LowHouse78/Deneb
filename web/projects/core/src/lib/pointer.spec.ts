import { pointerFraction } from './pointer';

describe('pointerFraction', () => {
  /** Diagramm mit 400 Entwurfspixeln Breite; `rect` wie es der Browser liefert. */
  function plot(rect: { left: number; width: number }, zoom?: string): HTMLElement {
    const root = document.createElement('div');
    if (zoom) {
      root.setAttribute('style', `zoom: ${zoom}`);
      root.style.getPropertyValue = (name) => (name === 'zoom' ? zoom : '');
    }
    const element = root.appendChild(document.createElement('div'));
    Object.defineProperty(element, 'offsetWidth', { value: 400 });
    element.getBoundingClientRect = () => rect as DOMRect;
    return element;
  }
  const at = (clientX: number) => new MouseEvent('pointerdown', { clientX });

  it('ohne Skalierung und mit transform', () => {
    expect(pointerFraction(at(200), plot({ left: 100, width: 400 }))).toBe(0.25);
    expect(pointerFraction(at(100), plot({ left: 50, width: 200 }))).toBe(0.25);
  });

  it('mit zoom, Rechteck in Fensterpixeln (heutige Browser)', () => {
    expect(pointerFraction(at(100), plot({ left: 50, width: 200 }, '0.5'))).toBe(0.25);
  });

  it('mit zoom, Rechteck in Entwurfspixeln (ältere Browser)', () => {
    expect(pointerFraction(at(100), plot({ left: 100, width: 400 }, '0.5'))).toBe(0.25);
  });

  it('null, solange das Element keine Breite hat', () => {
    expect(pointerFraction(at(100), plot({ left: 0, width: 0 }))).toBeNull();
  });
});
