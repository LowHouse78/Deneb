import { TestBed } from '@angular/core/testing';
import { Stage, fitStage } from './stage';

describe('fitStage', () => {
  it('lässt das Kiosk-Display unverändert', () => {
    expect(fitStage(1920, 1200)).toEqual({ compact: false, width: 1920, height: 1200, scale: 1, x: 0, y: 0 });
  });

  it.each([
    // Breite, Höhe → Faktor, Rand links, Rand oben
    [1280, 800, 2 / 3, 0, 0], // gleiches Seitenverhältnis
    [1920, 1080, 0.9, 96, 0], // Full HD: Ränder links und rechts
    [1080, 1920, 0.5625, 0, 623], // Monitor hochkant: Ränder oben und unten
    [2560, 1600, 4 / 3, 0, 0], // größerer Bildschirm: vergrößert
  ])('%i × %i → Faktor %d, Rand %i/%i', (width, height, scale, x, y) => {
    const fit = fitStage(width, height);

    expect(fit.compact).toBe(false);
    expect([fit.width, fit.height]).toEqual([1920, 1200]);
    expect(fit.scale).toBeCloseTo(scale, 6);
    expect([fit.x, fit.y]).toEqual([x, y]);
  });

  it('Ränder sind ganze Pixel, damit Text scharf bleibt', () => {
    const fit = fitStage(1366, 768);

    expect(Number.isInteger(fit.x)).toBe(true);
    expect(Number.isInteger(fit.y)).toBe(true);
  });

  it('fällt bei fehlender Fenstergröße auf 1 zurück', () => {
    expect(fitStage(0, 0)).toEqual({ compact: false, width: 1920, height: 1200, scale: 1, x: 0, y: 0 });
  });

  it.each([
    // Breite, Höhe → Breite der Fläche in Entwurfspixeln
    [390, 844, 640], // Handy hochkant
    [320, 568, 640], // kleines Handy: alles etwas kleiner statt schmaler
    [844, 390, 844 / 0.62], // Handy quer: breitere Fläche statt größerer Schrift
    [768, 1024, 768 / 0.62], // Tablet hochkant
  ])('%i × %i → kompaktes Layout, %d breit, füllt das Fenster', (width, height, stageWidth) => {
    const fit = fitStage(width, height);

    expect(fit.compact).toBe(true);
    expect(fit.width).toBeCloseTo(stageWidth, 6);
    expect(fit.width * fit.scale).toBeCloseTo(width, 6);
    expect(fit.height * fit.scale).toBeCloseTo(height, 6);
    expect([fit.x, fit.y]).toEqual([0, 0]);
  });

  it('verkleinert auf breiten Fenstern weiter die ganze Fläche', () => {
    expect(fitStage(1400, 500).compact).toBe(false);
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
    expect(stage.zoom()).toBeNull();

    resize(960, 700);

    expect(stage.transform()).toBe('translate(0px, 50px) scale(0.5)');
    expect(stage.compact()).toBe(false);

    resize(390, 844);

    expect(stage.compact()).toBe(true);
    expect(stage.zoom()).toBe(0.609375);
    expect(stage.transform()).toBe('none'); // Android-Chrome schneidet scrollende Bereiche in einer skalierten Fläche falsch ab
  });

  it('nimmt die Breite des Dokuments, wenn der Handy-Browser ein zu großes Fenster meldet', () => {
    const clientWidth = vi.spyOn(document.documentElement, 'clientWidth', 'get').mockReturnValue(400);
    resize(500, 1000);

    const { width, height, scale } = TestBed.inject(Stage).fit();

    expect(width * scale).toBeCloseTo(400, 6);
    expect(height * scale).toBeCloseTo(800, 6);
    clientWidth.mockRestore();
  });
});
