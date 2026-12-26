import { berlinOffset, dur, durShort, epoch, filterLabel, hm, hms, median, nf, sessionDate, signed } from './format';
import { timeAxis } from './timeline';

describe('Astro-Formate', () => {
  it('formatiert Zahlen deutsch mit fester Stellenzahl', () => {
    expect(nf(0.523, 2)).toBe('0,52');
    expect(nf(65535, 0)).toBe('65.535');
    expect(nf(null, 2)).toBe('–');
    expect(nf(NaN, 1)).toBe('–');
    expect(signed(0.03, 2)).toBe('+0,03');
    expect(signed(-0.12, 2)).toBe('−0,12');
  });

  it('bildet den Median', () => {
    expect(median([3, 1, 2])).toBe(2);
    expect(median([4, 1, 2, 3])).toBe(2.5);
    expect(median([])).toBeNaN();
  });

  it('zeigt Zeiten in Berliner Ortszeit, auch im Sommer', () => {
    expect(hm(epoch('2026-12-17T22:30:00Z'))).toBe('23:30');
    expect(hms(epoch('2026-12-17T22:30:05Z'))).toBe('23:30:05');
    expect(hm(epoch('2026-07-01T20:00:00Z'))).toBe('22:00');
    expect(berlinOffset(epoch('2026-12-17T22:30:00Z'))).toBe(3600);
    expect(berlinOffset(epoch('2026-07-01T20:00:00Z'))).toBe(7200);
  });

  it('formatiert Dauern', () => {
    expect(dur(12000)).toBe('3 h 20 min');
    expect(dur(3600)).toBe('1 h 00 min');
    expect(dur(2700)).toBe('45 min');
    expect(durShort(12000)).toBe('3:20');
    expect(durShort(300)).toBe('0:05');
  });

  it('benennt Nächte nach Abend und Morgen', () => {
    const date = (firstExposureStart: string, lastExposureEnd: string, year = false) =>
      sessionDate({ firstExposureStart, lastExposureEnd }, year);
    // Ortszeit zählt: 23:30 UTC ist in Berlin schon der nächste Tag
    expect(date('2026-12-17T18:37:15Z', '2026-12-17T22:30:00Z')).toBe('17.12.');
    expect(date('2026-12-17T18:37:15Z', '2026-12-17T23:30:00Z')).toBe('17./18.12.');
    expect(date('2026-11-30T20:00:00Z', '2026-12-01T03:00:00Z')).toBe('30.11./01.12.');
    expect(date('2026-12-31T20:00:00Z', '2027-01-01T03:00:00Z', true)).toBe('31.12./01.01.2027');
    expect(date('2026-12-17T18:37:15Z', '2026-12-17T22:30:00Z', true)).toBe('17.12.2026');
  });

  it('schreibt H-Alpha als Hα', () => {
    expect(filterLabel('Ha')).toBe('Hα');
    expect(filterLabel('H-alpha')).toBe('Hα');
    expect(filterLabel('L')).toBe('L');
    expect(filterLabel(null)).toBe('–');
  });

  it('beschriftet die Zeitachse zu vollen Berliner Stunden', () => {
    const s0 = epoch('2026-12-17T18:37:15Z');
    const s1 = epoch('2026-12-17T22:30:00Z');
    const { x, ticks } = timeAxis(s0, s1, 3600);

    expect(x(s0)).toBe(0);
    expect(x(s1)).toBe(1000);
    expect(ticks.map((t) => t.label)).toEqual(['20:00', '21:00', '22:00', '23:00']);
  });
});
