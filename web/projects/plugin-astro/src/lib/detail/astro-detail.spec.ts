import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import detailJson from '../../../../../../docs/api/astro-detail.json';
import { AstroDetailData, AstroSessionInfo, PANELS, PanelKey } from '../models';
import { AstroPrefs } from '../prefs';
import { ASTRO_INFO, clearPrefs, fakeStoreProviders, text } from '../test-support';
import { AstroDetail } from './astro-detail';

const sample = detailJson as unknown as AstroDetailData;

function render(
  data: AstroDetailData | null,
  info = ASTRO_INFO,
  setup?: (prefs: AstroPrefs) => void,
  detailItem = vi.fn(),
) {
  TestBed.configureTestingModule({
    providers: [...fakeStoreProviders(null, undefined, detailItem), provideRouter([])],
  });
  setup?.(TestBed.inject(AstroPrefs));
  const fixture = TestBed.createComponent(AstroDetail);
  fixture.componentRef.setInput('info', info);
  fixture.componentRef.setInput('data', data);
  fixture.detectChanges();
  return { el: fixture.nativeElement as HTMLElement, fixture };
}

const headings = (el: HTMLElement) => [...el.querySelectorAll('.content h3')].map((h) => text(h));

/** Frühere Session, wie der Host sie einzeln liefert (die ersten Bilder des Beispiels). */
function older(info: AstroSessionInfo): AstroDetailData {
  return { ...sample, session: info, compare: null, compareFrames: [], frames: sample.frames.slice(0, 5), messages: [] };
}

function navigation(el: HTMLElement) {
  const [prev, next] = el.querySelectorAll<HTMLButtonElement>('dn-astro-session-nav button');
  return {
    prev,
    next,
    label: () => text(el.querySelector('dn-astro-session-nav')!),
    title: () => text(el.querySelector('.session')!),
    pending: () => el.querySelector('.content')!.classList.contains('pending'),
  };
}

describe('AstroDetail', () => {
  beforeEach(() => clearPrefs());

  it('zeigt Session, Kennzahlen und alle Bereiche (Beispiel aus docs/api)', () => {
    const { el } = render(sample);

    expect(text(el.querySelector('dn-detail-header')!)).toContain(
      'Demo-Daten · StarMessenger · 100 Bilder · 3 h 20 min Integration',
    );
    expect(text(el.querySelector('.session')!)).toBe('Live M 33 Bild #100 um 23:30 · Filter G');
    expect(text(el.querySelector('dn-astro-session-nav')!)).toBe('17.12.2026 19:37 – 23:30 · 7 von 7');
    expect(el.querySelectorAll('dn-astro-kpi').length).toBe(6);
    expect(headings(el)).toEqual([
      'Guiding',
      'Aktuelle StarMessage',
      'Bildqualität',
      'Fokus & Temperatur',
      'Himmelsqualität',
      'Filter & Integration',
      'Bildstatistik',
      'Rotator',
      'StarMessage-Verlauf',
    ]);
    expect(el.querySelectorAll('dn-astro-log-card li').length).toBe(3);
    expect(el.querySelector('dn-astro-current-card img')?.getAttribute('src')).toMatch(/^data:image\/svg\+xml;base64,/);
  });

  it('wechselt den Zeitraum und merkt ihn sich', () => {
    const { el, fixture } = render(sample);
    const buttons = [...el.querySelectorAll<HTMLButtonElement>('.segmented button')];
    expect(buttons.map((b) => `${text(b)}=${b.getAttribute('aria-pressed')}`)).toEqual([
      '1 h=false',
      '3 h=false',
      'Ganze Session=true',
    ]);

    buttons[0].click();
    fixture.detectChanges();

    expect(TestBed.inject(AstroPrefs).state().range).toBe('1h');
    expect(buttons[0].getAttribute('aria-pressed')).toBe('true');
    expect(text(el.querySelectorAll('dn-astro-kpi')[5])).toMatch(/\d+ Bilder im Zeitraum$/);
    expect(text(el.querySelectorAll('dn-astro-kpi')[5])).not.toContain('100 Bilder');
  });

  it('blendet Bereiche nach den Einstellungen aus', () => {
    const { el, fixture } = render(sample, ASTRO_INFO, (prefs) => {
      for (const p of PANELS.filter((p) => p.key !== 'guiding')) {
        prefs.togglePanel(p.key as PanelKey);
      }
    });
    expect(headings(el)).toEqual(['Guiding']);

    TestBed.inject(AstroPrefs).togglePanel('guiding');
    fixture.detectChanges();
    expect(headings(el)).toEqual([]);
    expect(text(el)).toContain('Alle Bereiche sind ausgeblendet');
  });

  it('vergleicht mit der vorigen Session, wenn eingeschaltet', () => {
    const { el } = render(sample, ASTRO_INFO, (prefs) => prefs.update({ compare: true }));

    expect(text(el.querySelector('dn-detail-header')!)).toContain('Vergleich: M 33 vom 16./17.12.');
    expect(text(el.querySelector('.content .panel')!)).toContain('Vorige Session');
  });

  it('blättert zu früheren Sessions und zurück', async () => {
    const detailItem = vi.fn(async (_id: string, key: string) => older(sample.sessions.find((s) => s.id === key)!));
    const { el, fixture } = render(sample, ASTRO_INFO, undefined, detailItem);
    const nav = navigation(el);
    expect([nav.prev.disabled, nav.next.disabled]).toEqual([false, true]);

    nav.prev.click();
    fixture.detectChanges();
    // Datum sofort, die Karten zeigen bis zur Antwort noch die vorherige Session
    expect(nav.label()).toBe('16./17.12.2026 21:34 – 05:33 · 6 von 7');
    expect(nav.pending()).toBe(true);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(nav.pending()).toBe(false);
    expect(nav.title()).toMatch(/^Archiv M 33 Bild #5 /);

    for (let i = 0; i < 5; i++) {
      nav.prev.click();
      fixture.detectChanges();
    }
    await fixture.whenStable();
    fixture.detectChanges();
    expect(nav.label()).toBe('08.12.2026 19:14 – 20:59 · 1 von 7');
    expect(nav.title()).toMatch(/^Archiv M 45 /);
    expect(nav.prev.disabled).toBe(true);

    for (let i = 0; i < 6; i++) {
      nav.next.click();
      fixture.detectChanges();
    }
    await fixture.whenStable();
    fixture.detectChanges();
    expect(nav.title()).toMatch(/^Live M 33 Bild #100 /);
    expect(nav.pending()).toBe(false);
  });

  it('eine langsame ältere Antwort überschreibt die gewählte Session nicht', async () => {
    const answers = new Map<string, (d: AstroDetailData) => void>();
    const detailItem = vi.fn((_id: string, key: string) => new Promise<AstroDetailData>((ok) => answers.set(key, ok)));
    const { el, fixture } = render(sample, ASTRO_INFO, undefined, detailItem);
    const nav = navigation(el);
    nav.prev.click();
    fixture.detectChanges();
    nav.prev.click();
    fixture.detectChanges();

    answers.get(sample.sessions[4].id)!(older(sample.sessions[4]));
    await fixture.whenStable();
    answers.get(sample.sessions[5].id)!(older(sample.sessions[5]));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(nav.title()).toMatch(/^Archiv M 42 /);
  });

  it('bleibt bei neuen Daten auf der gewählten Session, sonst folgt sie der neuesten', async () => {
    const detailItem = vi.fn(async (_id: string, key: string) => older(sample.sessions.find((s) => s.id === key)!));
    const { el, fixture } = render(sample, ASTRO_INFO, undefined, detailItem);
    const nav = navigation(el);
    const started: AstroSessionInfo = { ...sample.session!, id: 'neu', target: 'M 1' };
    const next = { ...sample, sessions: [...sample.sessions, started], session: started };

    fixture.componentRef.setInput('data', next);
    fixture.detectChanges();
    expect(nav.title()).toMatch(/^Live M 1 /);

    nav.prev.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.componentRef.setInput('data', { ...next });
    fixture.detectChanges();
    expect(nav.label()).toContain('7 von 8');
    expect(detailItem).toHaveBeenCalledTimes(1);

    // Host kennt die Session nicht mehr → neueste
    fixture.componentRef.setInput('data', { ...next, sessions: [started] });
    fixture.detectChanges();
    expect(nav.label()).toContain('1 von 1');
    expect(nav.title()).toMatch(/^Live M 1 /);
  });

  it('meldet einen Ladefehler und versucht es mit den nächsten Daten erneut', async () => {
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const detailItem = vi
      .fn()
      .mockRejectedValueOnce(new Error('offline'))
      .mockResolvedValueOnce(older(sample.sessions[5]));
    const { el, fixture } = render(sample, ASTRO_INFO, undefined, detailItem);
    const nav = navigation(el);

    nav.prev.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(nav.title()).toContain('Session nicht geladen');

    fixture.componentRef.setInput('data', { ...sample });
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(nav.title()).toMatch(/^Archiv M 33 Bild #5 /);
    warn.mockRestore();
  });

  it('zeigt Hinweise ohne Daten, ohne Datenquelle und ohne Bilder', () => {
    expect(text(render(null).el.querySelector('.empty')!)).toBe('Warte auf die ersten Daten …');
    TestBed.resetTestingModule();
    expect(text(render({ ...sample, source: 'None', session: null, frames: [] }).el.querySelector('.empty')!)).toContain(
      'Datenquelle ausgeschaltet',
    );
    TestBed.resetTestingModule();
    expect(text(render({ ...sample, session: null, frames: [] }).el.querySelector('.empty')!)).toContain(
      'Noch keine Bilder',
    );
  });
});
