import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import detailJson from '../../../../../../docs/api/calendar-detail.json';
import { CalendarMonthData } from '../models';
import { CALENDAR_INFO, NOW, providers, text, timed } from '../test-support';
import { CalendarDetail } from './calendar-detail';

const sample = detailJson as unknown as CalendarMonthData;

const january: CalendarMonthData = {
  ...sample,
  month: '2027-01',
  from: '2026-12-28',
  to: '2027-02-21',
  events: [timed('Januartermin', '2027-01-01 10:00', '2027-01-01 11:00')],
};

function render(data: CalendarMonthData | null = sample, detailItem = vi.fn(async (..._: unknown[]) => january)) {
  TestBed.configureTestingModule({ providers: [...providers(NOW, detailItem), provideRouter([])] });
  const fixture = TestBed.createComponent(CalendarDetail);
  fixture.componentRef.setInput('info', CALENDAR_INFO);
  fixture.componentRef.setInput('data', data);
  fixture.detectChanges();
  const el = fixture.nativeElement as HTMLElement;
  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };
  const click = async (button: HTMLElement) => {
    button.click();
    fixture.detectChanges();
    await settle();
  };
  const toggle = () => el.querySelector<HTMLButtonElement>('.view-button')!;
  return {
    el,
    fixture,
    detailItem,
    settle,
    month: () => text(el.querySelector('h2')!),
    day: (label: string) => el.querySelector<HTMLButtonElement>(`.day[aria-label*="${label}"]`)!,
    click,
    button: (label: string) => el.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!,
    toggle,
    showMonth: () => click(toggle()),
    sections: () => [...el.querySelectorAll('section')].map((s) => text(s)),
  };
}

describe('CalendarDetail', () => {
  it('zeigt zuerst die Woche mit heute (Beispiel aus docs/api)', () => {
    const { el, month, day, sections, toggle, detailItem } = render();

    expect(month()).toBe('21.12. – 27.12.2026');
    expect(text(el.querySelector('dn-calendar-head .title')!)).toContain('KW 52');
    expect([...el.querySelectorAll('.day')].map((d) => text(d))).toEqual(['Mo 21', 'Di 22', 'Mi 23', 'Do 24', 'Fr 25', 'Sa 26', 'So 27']);
    expect(day('25.12.2026').getAttribute('aria-pressed')).toBe('true');
    expect(day('25.12.2026').getAttribute('aria-label')).toBe('Heute, 25.12.2026, 4 Termine');
    expect([...el.querySelectorAll('.bar')].map((b) => text(b))).toContain('1. Weihnachtstag');
    expect([...el.querySelectorAll('.block')].map((b) => text(b))).toContain('Teambesprechung');
    expect(el.querySelector('.now')).not.toBeNull();
    expect(text(toggle().querySelector('.active')!)).toBe('Woche');
    expect(sections()[0]).toContain('Heute');
    expect(detailItem).not.toHaveBeenCalled();
  });

  it('schaltet zwischen den Pfeilen auf den Monat und zurück, der gewählte Tag bleibt', async () => {
    const { el, click, day, month, toggle, showMonth } = render();
    const buttons = [...el.querySelectorAll('dn-calendar-head button')];
    expect(buttons.map((b) => b.getAttribute('aria-label'))).toEqual(['Vorige Woche', 'Zur Monatsansicht', 'Nächste Woche']);

    await click(day('22.12.2026'));
    await showMonth();
    expect(month()).toBe('Dezember 2026');
    expect(toggle().getAttribute('aria-label')).toBe('Zur Wochenansicht');
    expect(day('22.12.2026').getAttribute('aria-pressed')).toBe('true');

    await click(toggle());
    expect(month()).toBe('21.12. – 27.12.2026');
    expect(day('22.12.2026').getAttribute('aria-pressed')).toBe('true');
  });

  it('blättert wochenweise und lädt nur, was fehlt', async () => {
    const { el, click, button, day, month, sections, detailItem } = render();

    await click(button('Nächste Woche'));
    expect(month()).toBe('28.12. – 03.01.2027');
    expect(day('28.12.2026').getAttribute('aria-pressed')).toBe('true');
    expect(detailItem).not.toHaveBeenCalled();

    await click(button('Nächste Woche'));
    expect(month()).toBe('04.01. – 10.01.2027');
    expect(detailItem.mock.calls.map((c) => c.slice(0, 2))).toEqual([['calendar', '2027-01']]);

    await click(button('Vorige Woche'));
    await click(button('Vorige Woche'));
    expect(sections()[0]).toContain('Heute');
    expect(el.querySelector('.today-button')).toBeNull();
  });

  it('lässt die Woche stehen, während der Monat des angetippten Tages lädt', async () => {
    const { el, click, button, day } = render(sample, vi.fn(() => new Promise<CalendarMonthData>(() => undefined)));
    await click(button('Nächste Woche'));
    const before = el.querySelectorAll('.bar, .block').length;
    expect(before).toBeGreaterThan(0);

    day('01.01.2027').click();
    await Promise.resolve();

    expect(el.querySelectorAll('.bar, .block')).toHaveLength(before);
    expect(el.querySelector('dn-calendar-week-view')!.classList).not.toContain('loading');
  });

  it('zeigt im Monat heute gewählt', async () => {
    const { el, month, day, sections, showMonth, detailItem } = render();
    await showMonth();

    expect(month()).toBe('Dezember 2026');
    expect(text(el.querySelector('dn-detail-header .sub')!)).toBe('Privat Familie Arbeit Müllabfuhr Feiertage Demo-Daten');
    expect(el.querySelectorAll('.day')).toHaveLength(42);
    expect(text(day('25.12.2026'))).toBe('25 1. Weihnachtstag +3 weitere');
    expect(day('25.12.2026').getAttribute('aria-pressed')).toBe('true');
    expect(day('25.12.2026').getAttribute('aria-label')).toBe('Heute, 25.12.2026, 4 Termine');
    expect(text(day('26.12.2026'))).toBe('26 2. Weihnachtstag Auto in die Werkstatt bringen');
    expect(sections()[0]).toContain('Heute Freitag, 25.12. Ganztägig 1. Weihnachtstag Feiertage 14:00 15:00 Teambesprechung Videokonferenz · Arbeit');
    expect(sections()[1]).toContain('Morgen Samstag, 26.12.');
    expect(sections().find((s) => s.startsWith('Mittwoch 30.12.'))).toContain('Tag 2 von 5 · Familie');
    expect(detailItem).not.toHaveBeenCalled();
  });

  it('zeigt den angetippten Tag, auch ohne Termine, und führt zurück zu heute', async () => {
    const { el, click, day, sections, showMonth } = render();
    await showMonth();

    await click(day('27.12.2026'));
    expect(sections()[0]).toBe('Sonntag 27.12. Keine Termine');
    expect(sections()[1]).toContain('Montag 28.12.');

    await click(el.querySelector('.today-button')!);
    expect(sections()[0]).toContain('Heute');
    expect(el.querySelector('.today-button')).toBeNull();
  });

  it('lädt beim Blättern den anderen Monat und hält ihn aktuell', async () => {
    const { fixture, click, button, month, sections, settle, detailItem, showMonth } = render();
    await showMonth();

    await click(button('Nächster Monat'));
    expect(month()).toBe('Januar 2027');
    expect(detailItem.mock.calls.map((c) => c.slice(0, 2))).toEqual([['calendar', '2027-01']]);
    expect(sections()).toEqual(['Freitag 01.01.2027 10:00 11:00 Januartermin Privat']);

    fixture.componentRef.setInput('data', { ...sample, fetchedAt: '2026-12-25T12:20:00+00:00' });
    fixture.detectChanges();
    await settle();
    expect(detailItem).toHaveBeenCalledTimes(2);

    await click(button('Voriger Monat'));
    expect(month()).toBe('Dezember 2026');
    expect(sections()[0]).toContain('Heute');
  });

  it('wechselt den Monat beim Antippen eines Randtages', async () => {
    const { click, day, month, showMonth } = render();
    await showMonth();

    await click(day('01.01.2027'));

    expect(month()).toBe('Januar 2027');
    expect(day('01.01.2027').getAttribute('aria-pressed')).toBe('true');
  });

  it('meldet einen Monat, der sich nicht laden lässt', async () => {
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const { el, fixture, click, button, showMonth } = render(sample, vi.fn(async () => Promise.reject(new Error('weg'))));
    await showMonth();

    await click(button('Nächster Monat'));

    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(text(el.querySelector('dn-calendar-head')!)).toContain('Konnte nicht geladen werden');
    });
    expect(text(el.querySelector('.none')!)).toBe('Termine nicht verfügbar');
  });

  it('zeigt einen Hinweis ohne Quelle und ohne Daten', () => {
    expect(text(render({ ...sample, source: 'None', calendars: [], events: [] }).el)).toContain('Noch kein Kalender eingerichtet');
    TestBed.resetTestingModule();
    expect(text(render(null).el)).toContain('Warte auf die ersten Termine …');
  });
});
