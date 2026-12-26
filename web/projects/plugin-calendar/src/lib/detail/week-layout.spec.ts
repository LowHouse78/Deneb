import { timed, wholeDays } from '../test-support';
import { layoutWeek } from './week-layout';

const MONDAY = '2026-12-21';

describe('layoutWeek', () => {
  it('zeigt ohne Termine 7 bis 21 Uhr und keinen ganztägigen Bereich', () => {
    expect(layoutWeek([], MONDAY)).toEqual({ bars: [], hidden: [0, 0, 0, 0, 0, 0, 0], lanes: 0, blocks: [], firstHour: 7, lastHour: 21 });
  });

  it('legt Termine nach der Uhrzeit ins Raster und lässt andere Wochen weg', () => {
    const { blocks } = layoutWeek(
      [timed('A', '2026-12-25 14:00', '2026-12-25 17:30'), timed('B', '2026-12-28 10:00', '2026-12-28 11:00')],
      MONDAY,
    );

    expect(blocks).toHaveLength(1);
    expect(blocks[0]).toMatchObject({ day: 4, top: 50, height: 25, left: 0, width: 100 });
  });

  it('erweitert das Raster für frühe und späte Termine auf ganze Stunden', () => {
    const layout = layoutWeek([timed('Früh', '2026-12-22 05:30', '2026-12-22 06:00'), timed('Spät', '2026-12-23 20:00', '2026-12-23 22:15')], MONDAY);

    expect([layout.firstHour, layout.lastHour]).toEqual([5, 23]);
  });

  it('stellt gleichzeitige Termine nebeneinander, spätere wieder in voller Breite', () => {
    const { blocks } = layoutWeek(
      [
        timed('A', '2026-12-21 09:00', '2026-12-21 12:00'),
        timed('B', '2026-12-21 09:00', '2026-12-21 10:00'),
        timed('C', '2026-12-21 10:00', '2026-12-21 11:00'),
        timed('D', '2026-12-21 12:00', '2026-12-21 13:00'),
      ],
      MONDAY,
    );

    expect(blocks.map((b) => [b.event.title, b.left, b.width])).toEqual([
      ['A', 0, 50],
      ['B', 50, 50],
      ['C', 50, 50],
      ['D', 0, 100],
    ]);
  });

  it('streckt kurze Termine auf eine Zeile, am Ende des Tages nach oben', () => {
    const { blocks, lastHour } = layoutWeek([timed('Kurz', '2026-12-21 23:55', '2026-12-21 23:55')], MONDAY);

    expect(lastHour).toBe(24);
    expect(blocks[0].height).toBeCloseTo(100 / 21);
    expect(blocks[0].top + blocks[0].height).toBeCloseTo(100);
  });

  it('teilt Termine über Mitternacht auf beide Tage auf', () => {
    const layout = layoutWeek([timed('Feier', '2026-12-26 20:00', '2026-12-27 01:30')], MONDAY);

    expect([layout.firstHour, layout.lastHour]).toEqual([0, 24]);
    expect(layout.blocks.map((b) => b.day)).toEqual([5, 6]);
    expect(layout.blocks[1].top).toBe(0);
  });

  it('füllt bei einem Ende um Mitternacht nur den Vortag', () => {
    const event = { ...timed('Abend', '2026-12-26 20:00', '2026-12-27 00:00'), lastDay: '2026-12-26' };
    const layout = layoutWeek([event], MONDAY);

    expect(layout.lastHour).toBe(24);
    expect(layout.blocks).toHaveLength(1);
    expect(layout.blocks[0].top + layout.blocks[0].height).toBeCloseTo(100);
  });

  it('spannt ganztägige und tagelange Termine als Balken, an der Woche abgeschnitten', () => {
    const { bars, blocks, lanes } = layoutWeek(
      [wholeDays('Reise', '2026-12-24', '2026-12-30'), wholeDays('Ferien', '2026-12-18', '2026-12-22'), timed('Dienst', '2026-12-23 08:00', '2026-12-24 08:00')],
      MONDAY,
    );

    expect(blocks).toHaveLength(0);
    expect(lanes).toBe(2);
    expect(bars.map((b) => [b.event.title, b.from, b.to, b.lane])).toEqual([
      ['Ferien', 0, 1, 0],
      ['Dienst', 2, 3, 0],
      ['Reise', 3, 6, 1],
    ]);
  });

  it('zählt Balken, für die kein Platz ist', () => {
    const { bars, hidden, lanes } = layoutWeek(
      [wholeDays('A', '2026-12-21', '2026-12-27'), ...['B', 'C', 'D'].map((t) => wholeDays(t, '2026-12-25'))],
      MONDAY,
    );

    expect(lanes).toBe(3);
    expect(bars.map((b) => b.event.title)).toEqual(['A', 'B']);
    expect(hidden).toEqual([0, 0, 0, 0, 2, 0, 0]);
  });
});
