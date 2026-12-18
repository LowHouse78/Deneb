import { TestBed } from '@angular/core/testing';
import { Stage, fitStage } from './stage';

describe('fitStage', () => {
  it('lässt das Kiosk-Display unverändert', () => {
    expect(fitStage(1920, 1200)).toEqual({ scale: 1, x: 0, y: 0 });
  });

  it.each([
    // Breite, Höhe → Faktor, Rand links, Rand oben
    [1280, 800, 2 / 3, 0, 0], // gleiches Seitenverhältnis
    [1920, 1080, 0.9, 96, 0], // Full HD: Ränder links und rechts
    [390, 844, 390 / 1920, 0, 300], // Handy hochkant: Ränder oben und unten
    [2560, 1600, 4 / 3, 0, 0], // größerer Bildschirm: vergrößert
  ])('%i × %i → Faktor %d, Rand %i/%i', (width, height, scale, x, y) => {
    const fit = fitStage(width, height);

    expect(fit.scale).toBeCloseTo(scale, 6);
    expect([fit.x, fit.y]).toEqual([x, y]);
  });

  it('Ränder sind ganze Pixel, damit Text scharf bleibt', () => {
    const fit = fitStage(1366, 768);

    expect(Number.isInteger(fit.x)).toBe(true);
    expect(Number.isInteger(fit.y)).toBe(true);
  });

  it('fällt bei fehlender Fenstergröße auf 1 zurück', () => {
    expect(fitStage(0, 0)).toEqual({ scale: 1, x: 0, y: 0 });
  });
});

describe('Stage', () => {
  function resize(width: number, height: number) {
    Object.defineProperty(window, 'innerWidth', { configurable: true, value: width });
    Object.defineProperty(window, 'innerHeight', { configurable: true, value: height });
    window.dispatchEvent(new Event('resize'));
  }

  afterEach(() => resize(1024, 768));

  it('folgt der Fenstergröße', () => {
    resize(1920, 1200);
    const stage = TestBed.inject(Stage);
    expect(stage.transform()).toBe('none');

    resize(960, 700);

    expect(stage.transform()).toBe('translate(0px, 50px) scale(0.5)');
  });
});
