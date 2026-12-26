import { TestBed } from '@angular/core/testing';
import { dateText, dayTitle, monthDays, monthText, shiftDay, shiftMonth } from '@deneb/core';
import detailJson from '../../../../../../docs/api/pv-detail.json';
import dayJson from '../../../../../../docs/api/pv-day.json';
import { PvDayHistory, PvDetailData, PvPastDay } from '../models';
import { fakeStoreProviders, point, text } from '../test-support';
import { DayCard } from './day-card';
import { RETRY_MS, SETTLE_MS } from './past-days';

/** „Heute“ ist Donnerstag, der 17.12.2026. */
const TODAY = (detailJson as unknown as PvDetailData).today;

function pastDay(day: string, changes: Partial<PvDayHistory> = {}, more: Partial<PvPastDay> = {}): PvPastDay {
  const start = `${day}T00:00:00+01:00`;
  return {
    history: {
      ...TODAY,
      day: start,
      dayEnd: `${shiftDay(day, 1)}T00:00:00+01:00`,
      source: 'Archive',
      recordedFrom: start,
      pvWh: 12_300,
      loadWh: 9000,
      vehicleWh: null,
      points: [{ ...point('00:00', { pvW: 0, loadW: 300 }), at: start }],
      ...changes,
    },
    systemsWithoutData: [],
    failedSystems: [],
    ...more,
  };
}

function render(detailItem = vi.fn(async (_id: string, day: string, _signal?: AbortSignal) => pastDay(day))) {
  TestBed.configureTestingModule({ providers: fakeStoreProviders(detailItem) });
  const fixture = TestBed.createComponent(DayCard);
  fixture.componentRef.setInput('pluginId', 'pv');
  fixture.componentRef.setInput('today', TODAY);
  fixture.detectChanges();
  const el = fixture.nativeElement as HTMLElement;
  const nav = el.querySelector('dn-pv-day-nav')!;
  return {
    el,
    fixture,
    detailItem,
    button: (label: string) =>
      [...nav.querySelectorAll('button')].find((b) => b.getAttribute('aria-label') === label || text(b) === label),
    click(label: string) {
      this.button(label)!.click();
      fixture.detectChanges();
    },
    async wait(ms: number) {
      await vi.advanceTimersByTimeAsync(ms);
      fixture.detectChanges();
    },
    label: () => text(nav.querySelector('.label')!),
    notice: () => {
      const n = el.querySelector('.notice');
      return n ? text(n) : null;
    },
    calendar: () => el.querySelector('dn-pv-day-calendar'),
    openCalendar() {
      nav.querySelector<HTMLElement>('.label')!.click();
      fixture.detectChanges();
    },
    month: () => text(el.querySelector('dn-pv-day-calendar .month')!),
    pending: () => el.querySelector('.chart')!.classList.contains('pending'),
  };
}

describe('DayCard: vergangene Tage', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('zeigt heute aus den laufenden Daten und lässt nicht in die Zukunft blättern', () => {
    const card = render();

    expect(card.label()).toBe('Heute 17.12.2026');
    expect(card.button('Späterer Tag')!.disabled).toBe(true);
    expect(card.button('Heute')).toBeUndefined();
    expect(card.detailItem).not.toHaveBeenCalled();
  });

  it('blättert zurück und mit „Heute“ wieder nach vorn', async () => {
    const card = render();

    card.click('Früherer Tag');
    expect(card.label()).toBe('Gestern 16.12.2026');
    expect(card.pending()).toBe(true);
    expect(card.notice()).toContain('Tag wird geladen …');

    await card.wait(SETTLE_MS);
    expect(card.detailItem.mock.calls.map((c) => c.slice(0, 2))).toEqual([['pv', '2026-12-16']]);
    expect([card.pending(), card.notice()]).toEqual([false, null]);
    expect(text(card.el.querySelector('.sub')!)).toBe('Archiv der Wechselrichter');
    expect(text(card.el.querySelector('.stats')!)).toContain('Erzeugt 12,3 kWh Verbraucht 9,00 kWh');
    expect(card.el.querySelector('.plot')!.getAttribute('aria-label')).toContain('Tagesverlauf 16.12.2026');

    card.click('Heute');
    expect(card.label()).toBe('Heute 17.12.2026');
    expect(text(card.el.querySelector('.stats')!)).not.toContain('12,3 kWh');
  });

  it('zeigt den Beispieltag aus docs/api', async () => {
    const card = render(vi.fn(async () => dayJson as unknown as PvPastDay));

    card.click('Früherer Tag');
    await card.wait(SETTLE_MS);

    const h = dayJson.history;
    expect(card.notice()).toBeNull();
    expect(text(card.el.querySelector('.stats')!)).toContain(`Autarkie ${h.autarkyPercent} %`);
    expect(card.el.querySelector('.pv-line')!.getAttribute('d')).toMatch(/^M\d/);
  });

  it('lädt beim schnellen Blättern nur den letzten Tag und jeden nur einmal', async () => {
    const card = render();

    card.click('Früherer Tag');
    card.click('Früherer Tag');
    card.click('Früherer Tag');
    await card.wait(SETTLE_MS);
    expect(card.label()).toBe('Montag 14.12.2026');
    expect(card.detailItem.mock.calls.map((c) => c[1])).toEqual(['2026-12-14']);

    card.click('Früherer Tag');
    await card.wait(SETTLE_MS);
    card.click('Späterer Tag');
    expect(card.pending()).toBe(false);
    await card.wait(SETTLE_MS);
    expect(card.detailItem).toHaveBeenCalledTimes(2);
  });

  it('bricht die Anfrage beim Weiterblättern ab und zeigt keine verspätete Antwort', async () => {
    const answers = new Map<string, (day: PvPastDay) => void>();
    const card = render(vi.fn((_id: string, day: string) => new Promise<PvPastDay>((ok) => answers.set(day, ok))));

    card.click('Früherer Tag');
    await card.wait(SETTLE_MS);
    card.click('Früherer Tag');
    await card.wait(SETTLE_MS);
    expect((card.detailItem.mock.calls[0] as unknown[])[2]).toMatchObject({ aborted: true });

    answers.get('2026-12-16')!(pastDay('2026-12-16'));
    await card.wait(0);
    expect(card.pending()).toBe(true);
    answers.get('2026-12-15')!(pastDay('2026-12-15'));
    await card.wait(0);
    expect([card.label(), card.pending()]).toEqual(['Dienstag 15.12.2026', false]);
  });

  it('versucht es nach einem Fehler von selbst erneut', async () => {
    const detailItem = vi
      .fn(async (_id: string, day: string, _signal?: AbortSignal) => pastDay(day))
      .mockRejectedValueOnce(new Error('500'))
      .mockResolvedValueOnce(pastDay('2026-12-16', { points: [], source: null, recordedFrom: null }, { failedSystems: ['Hybrid'] }));
    vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const card = render(detailItem);

    card.click('Früherer Tag');
    await card.wait(SETTLE_MS);
    expect(card.notice()).toBe('Tag konnte nicht geladen werden Neuer Versuch in Kürze');

    await card.wait(RETRY_MS);
    expect(card.notice()).toBe('Archiv nicht abrufbar: Hybrid Neuer Versuch in Kürze');

    await card.wait(RETRY_MS);
    expect(card.notice()).toBeNull();
    await card.wait(2 * RETRY_MS);
    expect(detailItem).toHaveBeenCalledTimes(3);
  });

  it('nennt fehlende Anlagen und Tage ohne Daten', async () => {
    const detailItem = vi
      .fn()
      .mockResolvedValueOnce(pastDay('2026-12-16', { source: 'Mixed' }, { systemsWithoutData: ['Hybrid'] }))
      .mockResolvedValueOnce(pastDay('2026-12-15', { points: [], source: null, recordedFrom: null }));
    const card = render(detailItem);

    card.click('Früherer Tag');
    await card.wait(SETTLE_MS);
    expect(text(card.el.querySelector('.sub')!)).toBe('ohne Hybrid');

    card.click('Früherer Tag');
    await card.wait(SETTLE_MS);
    expect(card.notice()).toBe('Keine Daten für diesen Tag');
  });

  it('öffnet beim Antippen des Datums einen Kalender und lädt den gewählten Tag', async () => {
    const card = render();
    expect(card.calendar()).toBeNull();

    card.openCalendar();
    expect(card.month()).toBe('Dezember 2026');
    expect(card.button('17.12.2026')!.getAttribute('aria-pressed')).toBe('true');
    expect([card.button('17.12.2026')!.disabled, card.button('18.12.2026')!.disabled]).toEqual([false, true]);
    expect([card.button('Nächster Monat')!.disabled, card.button('Nächstes Jahr')!.disabled]).toEqual([true, true]);

    card.click('Voriger Monat');
    expect(card.month()).toBe('November 2026');
    expect(card.button('30.11.2026')!.disabled).toBe(false);
    card.click('03.11.2026');

    expect(card.calendar()).toBeNull();
    expect(card.label()).toBe('Dienstag 03.11.2026');
    await card.wait(SETTLE_MS);
    expect(card.detailItem.mock.calls.map((c) => c[1])).toEqual(['2026-11-03']);

    card.openCalendar();
    expect(card.month()).toBe('November 2026');
    card.click('Nächstes Jahr'); // höchstens bis zum laufenden Monat
    expect(card.month()).toBe('Dezember 2026');
    card.click('17.12.2026');
    expect(card.label()).toBe('Heute 17.12.2026');
    expect(card.pending()).toBe(false);
  });

  it('schließt den Kalender ohne Auswahl und blättert höchstens 20 Jahre zurück', async () => {
    const card = render();

    card.openCalendar();
    for (let i = 0; i < 25 && !card.button('Voriges Jahr')!.disabled; i++) {
      card.click('Voriges Jahr');
    }
    expect(card.month()).toBe('Januar 2007');
    expect(card.button('Voriger Monat')!.disabled).toBe(true);
    card.el.querySelector<HTMLElement>('.panel')!.click();
    card.fixture.detectChanges();
    expect(card.calendar()).not.toBeNull();
    (card.calendar() as HTMLElement).click();
    card.fixture.detectChanges();
    expect(card.calendar()).toBeNull();

    card.openCalendar();
    expect(card.month()).toBe('Dezember 2026');
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    card.fixture.detectChanges();
    expect(card.calendar()).toBeNull();

    await card.wait(SETTLE_MS);
    expect(card.label()).toBe('Heute 17.12.2026');
    expect(card.detailItem).not.toHaveBeenCalled();
  });

  it('baut Kalenderblätter ab Montag', () => {
    const december = monthDays('2026-12'); // 1.12. ist ein Dienstag
    expect([december.length, december[0], december[1], december[31], december[32]]).toEqual([42, null, '2026-12-01', '2026-12-31', null]);
    expect(monthDays('2026-06')[0]).toBe('2026-06-01'); // beginnt montags
    expect(monthDays('2026-02').filter((d) => d !== null)).toHaveLength(28);
    expect(monthDays('2026-03').indexOf('2026-03-01')).toBe(6); // beginnt sonntags
    expect([shiftMonth('2026-01', -1), shiftMonth('2026-12', 1), monthText('2026-03')]).toEqual(['2025-12', '2027-01', 'März 2026']);
  });

  it('rechnet mit Kalendertagen über Monats- und Zeitumstellungsgrenzen', () => {
    expect([shiftDay('2026-01-01', -1), shiftDay('2026-03-28', 1), shiftDay('2026-10-25', 1)]).toEqual([
      '2025-12-31',
      '2026-03-29',
      '2026-10-26',
    ]);
    expect(dayTitle('2026-12-31', '2027-01-01')).toBe('Gestern');
    expect(dateText('2026-03-01')).toBe('01.03.2026');
  });
});
