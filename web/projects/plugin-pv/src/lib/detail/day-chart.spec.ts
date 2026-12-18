import { point } from '../test-support';
import { axisLabel, dayChart, nearestPoint, niceScale, percentX, percentY } from './day-chart';

const DAY = '2026-12-17T00:00:00+01:00';

describe('Tageskurve', () => {
  it('wählt runde Achsenwerte mit höchstens fünf Teilstrichen', () => {
    expect(niceScale(0)).toEqual({ max: 1000, step: 250 });
    expect(niceScale(1259)).toEqual({ max: 1500, step: 500 });
    expect(niceScale(4800)).toEqual({ max: 5000, step: 1000 });
    expect(niceScale(9300)).toEqual({ max: 10_000, step: 2000 });
    expect(niceScale(13_000)).toEqual({ max: 15_000, step: 5000 });
    expect([0, 500, 1000, 2500].map(axisLabel)).toEqual(['0', '500 W', '1 kW', '2,5 kW']);
  });

  it('legt den Tag von 0 bis 24 Uhr über die Breite', () => {
    const g = dayChart(DAY, 5, [point('12:00', { pvW: 2000, loadW: 500 })]);

    expect(g.xTicks.map((t) => t.label)).toEqual(['00:00', '03:00', '06:00', '09:00', '12:00', '15:00', '18:00', '21:00', '24:00']);
    expect(g.yTicks.map((t) => [t.label, t.pos])).toEqual([
      ['0', 100],
      ['500 W', 75],
      ['1 kW', 50],
      ['1,5 kW', 25],
      ['2 kW', 0],
    ]);
    // Mittelwert gilt für 12:00–12:05 → Mitte 12:02:30
    const p = point('12:00', { pvW: 2000 });
    expect(percentX(g, p, 5)).toBeCloseTo(50.17, 2);
    expect(percentY(g, 500)).toBe(75);
    expect(percentY(g, -300)).toBe(100);
  });

  it('unterbricht Linien bei fehlenden Werten und Aufzeichnungslücken', () => {
    const points = [
      point('10:00', { pvW: 1000, loadW: 400 }),
      point('10:05', { pvW: 1200, loadW: 400 }),
      point('10:10', { pvW: null, loadW: 400 }),
      point('10:15', { pvW: 900, loadW: 400 }),
      point('11:00', { pvW: 800, loadW: 400 }),
    ];

    const g = dayChart(DAY, 5, points);

    // Erzeugung: 10:00–10:05 als Linie, 10:15 und 11:00 stehen allein → Punkte
    expect(g.pv.line.match(/M/g)?.length).toBe(1);
    expect(g.pv.area.match(/Z/g)?.length).toBe(1);
    expect(g.pv.dots.length).toBe(2);
    // Verbrauch: 10:00–10:15 als Linie, 11:00 allein
    expect(g.load.line.match(/M/g)?.length).toBe(1);
    expect(g.load.dots.map((d) => d.y)).toEqual([68]); // 400 W bei 1,25 kW Höhe
  });

  it('zeichnet den ersten Wert nach dem Start als Punkt', () => {
    const g = dayChart(DAY, 5, [point('10:30', { pvW: 1259, loadW: 500 })]);

    expect(g.pv.line).toBe('');
    expect(g.pv.dots).toHaveLength(1);
    expect(g.pv.dots[0].y).toBeCloseTo(16.07, 2);
    expect(g.load.dots[0].y).toBeCloseTo(66.67, 2);
  });

  it('findet den nächsten Abschnitt nur in der Nähe von Messwerten', () => {
    const points = [point('10:00'), point('10:05'), point('12:00')];
    const at = (time: string) => Date.parse(`2026-12-17T${time}+01:00`);

    expect(nearestPoint(points, at('10:06:00'), 5)).toBe(1);
    expect(nearestPoint(points, at('10:01:00'), 5)).toBe(0);
    expect(nearestPoint(points, at('11:00:00'), 5)).toBe(-1);
    expect(nearestPoint([], at('11:00:00'), 5)).toBe(-1);
  });
});
