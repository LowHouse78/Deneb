import { monthGrid, weekNumber, weekStart } from './day-key';

describe('day-key', () => {
  it('findet den Montag der Woche, auch über den Jahreswechsel', () => {
    expect(weekStart('2026-12-25')).toBe('2026-12-21');
    expect(weekStart('2026-12-21')).toBe('2026-12-21');
    expect(weekStart('2026-12-27')).toBe('2026-12-21');
    expect(weekStart('2027-01-01')).toBe('2026-12-28');
  });

  it('zählt Kalenderwochen nach ISO 8601', () => {
    expect(weekNumber('2026-12-25')).toBe(52);
    expect(weekNumber('2027-01-01')).toBe(53);
    expect(weekNumber('2027-01-04')).toBe(1);
    expect(weekNumber('2025-12-29')).toBe(1);
  });

  it('beginnt das Monatsblatt am Montag', () => {
    const days = monthGrid('2026-12');
    expect([days[0], days[41]]).toEqual(['2026-11-30', '2027-01-10']);
  });
});
