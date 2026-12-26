import tileJson from '../../../../../../docs/api/astro-tile.json';
import { AstroTileData } from '../models';
import { buildTileView, robustUpper } from './tile-view';

const sample = tileJson as unknown as AstroTileData;
const LIMITS = { hfrMax: 3.0, rmsMax: 1.0, starsMin: 600 };

describe('buildTileView', () => {
  it('zeigt den aktuellen RMS und HFR mit Ausreißern über der Grenze (Beispiel aus docs/api)', () => {
    const v = buildTileView(sample.frames, LIMITS)!;

    expect(v.last).toBe('Bild #100 um 23:30 · G');
    expect(v.rms).toEqual({ value: '0,59', warn: false, detail: 'RA 0,42″ · Dec 0,41″' });
    expect(v.hfr).toEqual({ value: '2,37', warn: false, note: '+0,03 ggü. Median' });
    expect(v.outliers).toBe(5);
    expect(v.outlierText).toBe('5 Ausreißer über 1,00″');
    expect(v.chart.points.length).toBe(5);
    expect(v.chart.threshold?.label).toBe('1,00″');
    expect(v.chart.series.map((s) => s.color)).toEqual(['var(--c1)', 'var(--c2)', 'var(--c3)']);
    expect(v.xTicks.map((t) => t.label)).toEqual(['20:00', '21:00', '22:00', '23:00']);
  });

  it('markiert Werte über der Grenze', () => {
    const frames = sample.frames.map((f, i) =>
      i === sample.frames.length - 1 ? { ...f, rmsTotal: 1.4, hfr: 3.2 } : f,
    );
    const v = buildTileView(frames, LIMITS)!;

    expect(v.rms.warn).toBe(true);
    expect(v.hfr.warn).toBe(true);
    expect(v.hfr.note).toBe('+0,86 ggü. Median · 1× über 3,00');
    expect(v.outliers).toBe(6);
  });

  it('findet Ausreißer ohne Grenze statistisch', () => {
    const v = buildTileView(sample.frames, { ...LIMITS, rmsMax: null })!;

    expect(v.chart.threshold).toBeNull();
    expect(v.outliers).toBeGreaterThan(0);
    expect(v.outlierText).toBe(`${v.outliers} Ausreißer`);
  });

  it('robuste Obergrenze: Median + 3 × 1,4826 × MAD, erst ab fünf Werten', () => {
    expect(robustUpper([1, 1, 1, 1])).toBeNull();
    expect(robustUpper([0.5, 0.6, 0.7, 0.8, 0.9])).toBeCloseTo(0.7 + 3 * 1.4826 * 0.1, 6);
  });

  it('kommt ohne Guiding aus', () => {
    const frames = sample.frames.map((f) => ({ ...f, rmsTotal: null, rmsRa: null, rmsDec: null }));
    const v = buildTileView(frames, LIMITS)!;

    expect(v.rms).toEqual({ value: '–', warn: false, detail: 'kein Guiding' });
    expect(v.chart.empty).toBe(true);
    expect(v.outlierText).toBeNull();
    expect(buildTileView([], LIMITS)).toBeNull();
  });
});
