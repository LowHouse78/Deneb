import { TestBed } from '@angular/core/testing';
import { DashboardApi, DashboardHub } from '@deneb/core';
import { Subject } from 'rxjs';
import { DEFAULT_GENERAL_PREFS, sanitizeGeneral } from './general-preferences';
import { GeneralSettings } from './general-settings';

async function render(stored: unknown, available = true, count = 12) {
  const api = {
    preferences: vi.fn(async () => stored),
    savePreferences: vi.fn(async (_id: string, value: unknown) => value),
    display: vi.fn(async () => ({ available })),
    power: vi.fn(async () => ({ enabled: false, local: false })),
    slideshow: vi.fn(async () => ({ path: '/srv/deneb/bilder', count })),
  };
  TestBed.configureTestingModule({
    providers: [
      { provide: DashboardApi, useValue: api },
      { provide: DashboardHub, useValue: { preferencesChanged$: new Subject<string>(), connected$: new Subject<void>() } },
    ],
  });
  const fixture = TestBed.createComponent(GeneralSettings);
  fixture.detectChanges();
  await vi.advanceTimersByTimeAsync(0);
  fixture.detectChanges();
  const el = fixture.nativeElement as HTMLElement;
  const value = () => el.querySelector('output')!.textContent!.trim();
  const click = (selector: string) => {
    el.querySelector<HTMLButtonElement>(selector)!.click();
    fixture.detectChanges();
  };
  return { api, el, value, click };
}

const SHORTER = '[aria-label="Abdunkeln: Zeit verkürzen"]';
const LONGER = '[aria-label="Abdunkeln: Zeit verlängern"]';

describe('GeneralSettings', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('beginnt mit 5 Minuten und speichert die neue Stufe unter den allgemeinen Einstellungen', async () => {
    const { api, el, value, click } = await render(null);
    expect(value()).toBe('5 min');
    expect(el.querySelector('.status')).toBeNull();

    click(LONGER);
    expect(value()).toBe('10 min');
    await vi.advanceTimersByTimeAsync(1000);

    expect(api.savePreferences).toHaveBeenCalledExactlyOnceWith('$general', { ...DEFAULT_GENERAL_PREFS, dimAfterMinutes: 10 });
  });

  it('schaltet aus und wieder auf den Standard', async () => {
    const { value, click } = await render({ dimAfterMinutes: 30 });
    click('.pill');
    expect(value()).toBe('Aus');
    click('.pill');
    expect(value()).toBe('5 min');
  });

  it('endet bei der kleinsten und größten Stufe', async () => {
    const { el, value, click } = await render({ dimAfterMinutes: 2 });
    click(SHORTER);
    expect(value()).toBe('1 min');
    expect(el.querySelector<HTMLButtonElement>(SHORTER)!.disabled).toBe(true);
    expect(el.querySelector<HTMLButtonElement>(LONGER)!.disabled).toBe(false);
  });

  it('sagt es, wenn sich die Helligkeit nicht regeln lässt', async () => {
    const { el } = await render(null, false);
    expect(el.querySelector('.status.warn')?.textContent).toContain('Ohne Wirkung');
  });

  it('zeigt mit Diashow deren Zeiten statt des Abdunkelns und speichert den Bildwechsel', async () => {
    const { api, el, click } = await render({ dimAfterMinutes: 10 });
    const labels = () => [...el.querySelectorAll('.row b')].map((b) => b.textContent);
    const values = () => [...el.querySelectorAll('output')].map((o) => o.textContent!.trim());
    expect(labels()).toEqual(['Abdunkeln']);

    click('[role="switch"]');
    expect(labels()).toEqual(['Diashow starten', 'Bildwechsel']);
    expect(values()).toEqual(['5 min', '30 s']);
    expect(el.querySelector('.pill')).toBeNull();

    click('[aria-label="Bildwechsel: Zeit verlängern"]');
    expect(values()).toEqual(['5 min', '1 min']);
    await vi.advanceTimersByTimeAsync(1000);
    expect(api.savePreferences).toHaveBeenLastCalledWith('$general', {
      dimAfterMinutes: 10,
      slideshow: true,
      slideshowAfterMinutes: 5,
      slideshowSeconds: 60,
    });

    click('[role="switch"]');
    expect(values()).toEqual(['10 min']); // die Abdunkel-Zeit bleibt erhalten
  });

  it('nennt Ordner und Anzahl der Bilder und warnt, wenn keine da sind', async () => {
    const some = await render({ slideshow: true }, false);
    expect(some.el.querySelector('.images')?.textContent).toContain('12 Bilder in');
    expect(some.el.querySelector('.images')?.textContent).toContain('/srv/deneb/bilder');
    expect(some.el.querySelector('.warn')).toBeNull(); // regelbare Helligkeit ist für die Diashow nicht nötig

    TestBed.resetTestingModule();
    const none = await render({ slideshow: true }, true, 0);
    expect(none.el.querySelector('.images.warn')?.textContent).toContain('Noch keine Bilder');
  });

  it('übernimmt nur gültige gespeicherte Werte', () => {
    expect(sanitizeGeneral({ dimAfterMinutes: 'off' }).dimAfterMinutes).toBe('off');
    for (const wrong of [null, {}, 'x', { dimAfterMinutes: 0 }, { dimAfterMinutes: '10' }, { dimAfterMinutes: 7 }]) {
      expect(sanitizeGeneral(wrong).dimAfterMinutes).toBe(5);
    }
    expect(sanitizeGeneral({ slideshow: 'ja', slideshowAfterMinutes: 'off', slideshowSeconds: 1 })).toEqual(DEFAULT_GENERAL_PREFS);
    const valid = { dimAfterMinutes: 1, slideshow: true, slideshowAfterMinutes: 60, slideshowSeconds: 3600 };
    expect(sanitizeGeneral(valid)).toEqual(valid);
  });
});
