import { dayOfSpan, eventsByDay, isOver, timesOn, untilText, upcoming, whenLabel } from './events';
import { timed, wholeDays } from './test-support';

/** 25.12.2026 in Berlin */
const at = (time: string) => new Date(`2026-12-25T${time}:00+01:00`);

describe('upcoming', () => {
  const holiday = wholeDays('Feiertag', '2026-12-25');
  const meeting = timed('Besprechung', '2026-12-25 14:00', '2026-12-25 15:00');
  const dentist = timed('Zahnarzt', '2026-12-25 16:30', '2026-12-25 17:00');
  const tomorrow = wholeDays('Morgen', '2026-12-26');
  const events = [holiday, meeting, dentist, tomorrow];

  it('nimmt heute den ersten offenen Termin mit Uhrzeit, ganztägige rücken in die Liste', () => {
    expect(upcoming(events, at('13:15'), 3)).toEqual({ next: meeting, following: [holiday, dentist, tomorrow], today: 3 });
  });

  it('zeigt laufende Termine bis zum Ende und lässt beendete weg', () => {
    expect(upcoming(events, at('14:59'), 1)).toEqual({ next: meeting, following: [holiday], today: 3 });
    expect(upcoming(events, at('15:00'), 1).next).toBe(dentist);
  });

  it('nimmt ohne weitere Uhrzeit heute den ganztägigen, danach morgen', () => {
    expect(upcoming(events, at('18:00'), 3)).toEqual({ next: holiday, following: [tomorrow], today: 1 });
    expect(upcoming(events, new Date('2026-12-26T09:00:00+01:00'), 3)).toEqual({ next: tomorrow, following: [], today: 1 });
    expect(upcoming([], at('18:00'), 3)).toEqual({ next: null, following: [], today: 0 });
  });
});

describe('Beschriftung', () => {
  it('sagt, wann der Termin beginnt', () => {
    const meeting = timed('A', '2026-12-25 14:00', '2026-12-25 15:00');
    expect(whenLabel(meeting, at('13:15'))).toBe('in 45 min');
    expect(whenLabel(meeting, at('08:00'))).toBe('in 6 h');
    expect(whenLabel(meeting, at('14:00'))).toBe('Jetzt');
    // über Mitternacht zählt es nur kurz vorher herunter
    expect(whenLabel(timed('B', '2026-12-26 00:30', '2026-12-26 01:00'), at('23:30'))).toBe('in 1 h');
    expect(whenLabel(timed('C', '2026-12-26 09:00', '2026-12-26 10:00'), at('22:00'))).toBe('Morgen');
    expect(whenLabel(wholeDays('D', '2026-12-29'), at('12:00'))).toBe('Dienstag, 29.12.');
    expect(whenLabel(wholeDays('E', '2026-12-23', '2026-12-26'), at('12:00'))).toBe('Heute');
  });

  it('sagt, bis wann er geht', () => {
    expect(untilText(timed('A', '2026-12-25 14:00', '2026-12-25 15:00'), at('12:00'))).toBe('bis 15:00');
    expect(untilText(timed('B', '2026-12-25 21:00', '2026-12-26 01:30'), at('12:00'))).toBe('bis Morgen 01:30');
    expect(untilText(timed('C', '2026-12-25 14:00', '2026-12-25 14:00'), at('12:00'))).toBeNull();
    expect(untilText(wholeDays('D', '2026-12-29', '2027-01-02'), at('12:00'))).toBe('bis Samstag, 02.01.2027');
    expect(untilText(wholeDays('E', '2026-12-29'), at('12:00'))).toBeNull();
  });

  it('teilt Termine über Mitternacht und mehrere Tage auf', () => {
    const night = timed('A', '2026-12-25 21:00', '2026-12-27 01:30');
    expect(timesOn(night, '2026-12-25')).toEqual({ from: '21:00', to: '01:30' });
    expect(timesOn(night, '2026-12-26')).toEqual({ from: 'Ganztägig', to: null });
    expect(timesOn(night, '2026-12-27')).toEqual({ from: 'bis', to: '01:30' });
    expect(dayOfSpan(wholeDays('B', '2026-12-29', '2027-01-02'), '2026-12-31')).toBe('Tag 3 von 5');
    expect(dayOfSpan(wholeDays('C', '2026-12-29'), '2026-12-29')).toBeNull();
  });

  it('hält ganztägige Termine bis zum Ende des Tages offen', () => {
    expect(isOver(wholeDays('A', '2026-12-25'), at('23:59'))).toBe(false);
    expect(isOver(wholeDays('A', '2026-12-24'), at('00:00'))).toBe(true);
  });
});

it('eventsByDay verteilt mehrtägige Termine nur auf Tage im Zeitraum', () => {
  const trip = wholeDays('Reise', '2026-12-24', '2026-12-28');
  const early = timed('Früh', '2026-12-26 08:00', '2026-12-26 09:00');
  const days = eventsByDay([early, trip], '2026-12-25', '2026-12-26');

  expect([...days.keys()].sort()).toEqual(['2026-12-25', '2026-12-26']);
  expect(days.get('2026-12-26')).toEqual([trip, early]);
});
