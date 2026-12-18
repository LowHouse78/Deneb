import {
  dayKey,
  daysAgo,
  formatCoordinates,
  formatDate,
  formatDayHeading,
  formatDayTime,
  formatInterval,
  formatLongDate,
  formatTime,
  formatTimeOrDay,
} from './format';

// Dienstag, 15.12.2026, 14:39 in Berlin (Winterzeit = UTC+1)
const now = new Date('2026-12-15T13:39:00Z');

describe('format (Europe/Berlin)', () => {
  it('zeigt UTC-Zeiten in Berliner Zeit, auch in der Sommerzeit', () => {
    expect(formatTime('2026-12-14T17:18:04Z')).toBe('18:18');
    expect(formatTime('2026-07-01T12:00:00Z')).toBe('14:00');
  });

  it('zählt Kalendertage in Berlin, nicht in UTC', () => {
    expect(daysAgo('2026-12-14T23:30:00Z', now)).toBe(0); // 15.12. 00:30 Berlin
    expect(daysAgo('2026-12-14T22:59:00Z', now)).toBe(1); // 14.12. 23:59 Berlin
    expect(dayKey('2026-12-14T23:30:00Z')).toBe('2026-12-15');
  });

  it('beschreibt Zeitpunkte relativ zu heute', () => {
    expect(formatDayTime('2026-12-15T08:05:00Z', now)).toBe('heute 09:05');
    expect(formatDayTime('2026-12-14T17:18:04Z', now)).toBe('gestern 18:18');
    expect(formatDayTime('2026-12-13T13:51:54.619Z', now)).toBe('So 14:51');
    expect(formatDayTime('2026-12-07T17:01:00Z', now)).toBe('07.12. 18:01');
    expect(formatDayTime('2025-12-24T17:00:00Z', now)).toBe('24.12.2025 18:00');
  });

  it('lässt „heute“ bei der Abrufzeit weg', () => {
    expect(formatTimeOrDay('2026-12-15T13:39:00Z', now)).toBe('14:39');
    expect(formatTimeOrDay('2026-12-14T13:39:00Z', now)).toBe('gestern 14:39');
  });

  it('formatiert Überschriften und Datum', () => {
    expect(formatLongDate(now)).toBe('Dienstag, 15. Dezember');
    expect(formatDayHeading('2026-12-13T13:51:54Z', now)).toBe('Sonntag, 13.12.');
    expect(formatDate('2026-12-07')).toBe('07.12.2026');
  });

  it('formatiert Abrufintervalle', () => {
    expect(formatInterval(15)).toBe('15 s');
    expect(formatInterval(900)).toBe('15 min');
    expect(formatInterval(3600)).toBe('1 h');
    expect(formatInterval(5400)).toBe('1 h 30 min');
    expect(formatInterval(86_400)).toBe('1 Tag');
  });

  it('formatiert Koordinaten mit Himmelsrichtung', () => {
    expect(formatCoordinates(50, 8)).toBe('50,00000° N · 8,00000° O');
    expect(formatCoordinates(-33.8688, -70.123456)).toBe('33,86880° S · 70,12346° W');
  });
});
