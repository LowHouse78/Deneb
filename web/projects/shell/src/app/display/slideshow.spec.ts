import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DashboardApi } from '@deneb/core';
import { GeneralPreferences } from '../settings/general-preferences';
import { FADE_MS, RETRY_MS, Slideshow } from './slideshow';

describe('Slideshow', () => {
  const state = signal({ slideshowSeconds: 30 });
  let images: string[];
  let broken: string[];
  let fixture: ComponentFixture<Slideshow>;

  beforeEach(() => {
    vi.useFakeTimers();
    state.set({ slideshowSeconds: 30 });
    images = ['a', 'b'];
    broken = [];
    // jsdom lädt keine Bilder und kennt decode() nicht.
    HTMLImageElement.prototype.decode = function (this: HTMLImageElement) {
      return broken.some((name) => this.src.endsWith(name)) ? Promise.reject(new Error('kaputt')) : Promise.resolve();
    };
  });

  afterEach(() => {
    fixture.destroy();
    vi.useRealTimers();
    delete (HTMLImageElement.prototype as Partial<HTMLImageElement>).decode;
  });

  async function start(): Promise<void> {
    const api = { slideshowImages: async () => images, slideshowImageUrl: (name: string) => `/bild/${name}` };
    TestBed.configureTestingModule({
      providers: [
        { provide: DashboardApi, useValue: api },
        { provide: GeneralPreferences, useValue: { state } },
      ],
    });
    fixture = TestBed.createComponent(Slideshow);
    await settle();
  }

  async function settle(ms = 0): Promise<void> {
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(ms);
    fixture.detectChanges();
  }

  const shown = () => fixture.nativeElement.querySelector('img.shown')?.getAttribute('src')?.replace('/bild/', '');

  it('wechselt nach der eingestellten Zeit und lädt das nächste Bild vorher', async () => {
    await start();
    const first = shown();
    expect(images).toContain(first);

    await settle(FADE_MS);
    const sources = [...fixture.nativeElement.querySelectorAll('img')].map((img) => img.getAttribute('src')).sort();
    expect(sources).toEqual(['/bild/a', '/bild/b']);

    await settle(28_000);
    expect(shown()).toBe(first);
    await settle(1_000);
    expect(shown()).not.toBe(first);
  });

  it('übernimmt eine kürzere Zeit sofort', async () => {
    await start();
    const first = shown();
    await settle(6_000);
    expect(shown()).toBe(first);

    state.set({ slideshowSeconds: 5 });
    await settle(1_000);
    expect(shown()).not.toBe(first);
  });

  it('überspringt Bilder, die sich nicht lesen lassen', async () => {
    broken = ['b'];
    await start();
    await settle(120_000);
    expect(shown()).toBe('a');
    expect(fixture.nativeElement.querySelector('p')).toBeNull();
  });

  it('sagt es, wenn kein Bild lesbar ist, und versucht es weiter', async () => {
    broken = ['a', 'b'];
    await start();
    expect(fixture.nativeElement.querySelector('p')).not.toBeNull();

    broken = [];
    await settle(RETRY_MS);
    expect(images).toContain(shown());
    expect(fixture.nativeElement.querySelector('p')).toBeNull();
  });

  it('lässt das letzte Bild stehen, wenn der Ordner leer wird', async () => {
    images = ['a'];
    await start();
    images = [];
    await settle(120_000);
    expect(shown()).toBe('a');
  });
});
