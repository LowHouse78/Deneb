import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { DashboardApi, DashboardHub, KioskMode } from '@deneb/core';
import { Subject } from 'rxjs';
import { IdleDisplay, UNCOVER_DELAY_MS, WAKE_RETRY_MS } from './idle-display';

const MINUTE = 60_000;

describe('IdleDisplay', () => {
  let hub: { preferencesChanged$: Subject<string>; connected$: Subject<void> };
  let stored: unknown;
  let setDisplay: ReturnType<typeof vi.fn>;
  let images: string[];

  beforeEach(() => {
    vi.useFakeTimers();
    stored = { dimAfterMinutes: 2 };
    hub = { preferencesChanged$: new Subject<string>(), connected$: new Subject<void>() };
    images = ['a.jpg'];
    setDisplay = vi.fn(async () => ({ available: true }));
  });

  afterEach(() => {
    TestBed.resetTestingModule(); // entfernt die Listener am Fenster
    vi.useRealTimers();
  });

  const slideshowImages = async () => images;

  async function start(active = true): Promise<IdleDisplay> {
    TestBed.configureTestingModule({
      providers: [
        { provide: KioskMode, useValue: { active } },
        { provide: DashboardHub, useValue: hub },
        { provide: DashboardApi, useValue: { preferences: async () => stored, setDisplay, slideshowImages } },
      ],
    });
    const idle = TestBed.inject(IdleDisplay);
    await settle();
    return idle;
  }

  /** Antworten und Effekte abarbeiten. */
  async function settle(ms = 0): Promise<void> {
    await vi.advanceTimersByTimeAsync(ms);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
  }

  const fire = (event: Event) => {
    window.dispatchEvent(event);
    return event;
  };
  const sent = () => setDisplay.mock.calls.map(([level]) => level);

  it('dunkelt nach der eingestellten Zeit ab; jede Berührung beginnt von vorn', async () => {
    const idle = await start();

    await settle(1.9 * MINUTE);
    fire(new Event('pointerdown'));
    await settle(1.9 * MINUTE);
    expect(sent()).toEqual([]);

    await settle(0.2 * MINUTE);
    expect(sent()).toEqual(['Dimmed']);
    expect(idle.covered()).toBe(true);
  });

  it('macht mit der ersten Berührung hell und fängt sie ab, bis der Klick vorbei ist', async () => {
    const idle = await start();
    await settle(2 * MINUTE);

    fire(new Event('pointerdown'));
    fire(new Event('pointerup'));
    await settle();
    expect(sent()).toEqual(['Dimmed', 'Normal']);
    expect(idle.covered()).toBe(true);

    await settle(UNCOVER_DELAY_MS);
    expect(idle.covered()).toBe(false);

    await settle(2 * MINUTE);
    expect(sent()).toEqual(['Dimmed', 'Normal', 'Dimmed']);
  });

  it('weckt auch per Taste, ohne dass die Taste etwas auslöst', async () => {
    const idle = await start();
    await settle(2 * MINUTE);

    expect(fire(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true })).defaultPrevented).toBe(true);
    expect(idle.covered()).toBe(false);
    expect(fire(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true })).defaultPrevented).toBe(false);
  });

  it('schickt „hell“ erst nach der Antwort auf „dunkel“, damit es nicht überholt wird', async () => {
    let answer!: (value: unknown) => void;
    setDisplay.mockReturnValueOnce(new Promise((resolve) => (answer = resolve)));
    await start();
    await settle(2 * MINUTE);

    fire(new Event('pointerdown'));
    await settle();
    expect(sent()).toEqual(['Dimmed']);

    answer({ available: true });
    await settle();
    expect(sent()).toEqual(['Dimmed', 'Normal']);
  });

  it('wiederholt das Aufhellen, solange der Dienst nicht antwortet', async () => {
    await start();
    await settle(2 * MINUTE);
    setDisplay.mockRejectedValueOnce(new HttpErrorResponse({ status: 0 }));

    fire(new Event('pointerdown'));
    await settle();
    expect(sent()).toEqual(['Dimmed', 'Normal']);
    await settle(WAKE_RETRY_MS);
    expect(sent()).toEqual(['Dimmed', 'Normal', 'Normal']);
    await settle(WAKE_RETRY_MS);
    expect(sent()).toEqual(['Dimmed', 'Normal', 'Normal']);
  });

  it('lässt ohne regelbares Display und an anderen Geräten (403) keine Abdeckung stehen', async () => {
    const idle = await start();
    setDisplay.mockResolvedValue({ available: false });
    await settle(2 * MINUTE);
    expect(idle.covered()).toBe(false);

    setDisplay.mockRejectedValue(new HttpErrorResponse({ status: 403 }));
    fire(new Event('pointerdown'));
    await settle(2 * MINUTE);
    const calls = sent().length;
    await settle(WAKE_RETRY_MS);
    expect(idle.covered()).toBe(false);
    expect(sent().length).toBe(calls);
  });

  it('meldet nach dem (Wieder-)Verbinden den aktuellen Zustand', async () => {
    await start();
    hub.connected$.next(); // nach dem Laden der Seite: hell, falls der Browser abgestürzt war
    await settle();
    await settle(2 * MINUTE);
    hub.connected$.next(); // der neu gestartete Dienst hat aufgehellt
    await settle();
    expect(sent()).toEqual(['Normal', 'Dimmed', 'Dimmed']);
  });

  it('übernimmt eine neue Zeit sofort und wird bei „Aus“ wieder hell', async () => {
    const idle = await start();
    await settle(2 * MINUTE);

    stored = { dimAfterMinutes: 'off' };
    hub.preferencesChanged$.next('$general');
    await settle();
    expect(sent()).toEqual(['Dimmed', 'Normal']);
    expect(idle.covered()).toBe(false);

    await settle(120 * MINUTE);
    expect(sent()).toEqual(['Dimmed', 'Normal']);
  });

  describe('mit Diashow', () => {
    beforeEach(() => (stored = { dimAfterMinutes: 2, slideshow: true, slideshowAfterMinutes: 3 }));

    it('zeigt sie nach ihrer eigenen Zeit mit voller Helligkeit und dunkelt nie ab', async () => {
      const idle = await start();
      await settle(2.9 * MINUTE);
      expect(idle.slideshow()).toBe(false);

      await settle(0.1 * MINUTE);
      expect(idle.slideshow()).toBe(true);
      expect(idle.covered()).toBe(true);
      await settle(600 * MINUTE);
      expect(sent()).toEqual(['Full']);
    });

    it('endet mit der ersten Berührung, die sonst nichts auslöst', async () => {
      const idle = await start();
      await settle(3 * MINUTE);

      fire(new Event('pointerdown'));
      expect(idle.slideshow()).toBe(false);
      expect(idle.covered()).toBe(true);
      fire(new Event('pointerup'));
      await settle(UNCOVER_DELAY_MS);
      expect(idle.covered()).toBe(false);
      expect(sent()).toEqual(['Full', 'Normal']);
    });

    it('startet ohne Bilder nicht und sieht später noch einmal nach', async () => {
      images = [];
      const idle = await start();
      await settle(3 * MINUTE);
      expect(idle.slideshow()).toBe(false);
      expect(idle.covered()).toBe(false);
      expect(sent()).toEqual([]);

      images = ['neu.jpg'];
      await settle(3 * MINUTE);
      expect(idle.slideshow()).toBe(true);
    });

    it('läuft auch, wenn sich die Helligkeit nicht regeln lässt', async () => {
      setDisplay.mockResolvedValue({ available: false });
      const idle = await start();
      await settle(4 * MINUTE);
      expect(idle.slideshow()).toBe(true);
    });

    it('endet, wenn sie am PC ausgeschaltet wird; danach gilt wieder das Abdunkeln', async () => {
      const idle = await start();
      await settle(3 * MINUTE);

      stored = { dimAfterMinutes: 2, slideshow: false };
      hub.preferencesChanged$.next('$general');
      await settle();
      expect(idle.slideshow()).toBe(false);
      await settle(2 * MINUTE);
      expect(sent()).toEqual(['Full', 'Normal', 'Dimmed']);
      expect(idle.slideshow()).toBe(false);
    });
  });

  it('tut außerhalb des Kiosks nichts', async () => {
    await start(false);
    hub.connected$.next();
    await settle(120 * MINUTE);
    expect(sent()).toEqual([]);
  });
});
