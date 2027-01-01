import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  inject,
  signal,
  viewChildren,
} from '@angular/core';
import { DashboardApi } from '@deneb/core';
import { GeneralPreferences } from '../settings/general-preferences';
import { SlideshowQueue } from './slideshow-queue';

/** Dauer der Überblendung (wie im CSS) mit etwas Luft; erst danach lädt das verdeckte Bild den Nachfolger. */
export const FADE_MS = 1_000;
/** Keine Bilder, keines lesbar oder Dienst nicht erreichbar: So bald wieder versuchen. Das letzte Bild bleibt solange stehen. */
export const RETRY_MS = 10_000;

/**
 * Diashow über die ganze Fläche: Jedes Bild ganz sichtbar, im eigenen Seitenverhältnis, der Rest schwarz. Zwei Bilder liegen
 * übereinander; das verdeckte lädt schon das nächste, beim Wechsel wird übergeblendet.
 */
@Component({
  selector: 'dn-slideshow',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <img #image alt="" [class.shown]="front() === 0" />
    <img #image alt="" [class.shown]="front() === 1" />
    @if (unreadable()) {
      <p>Die Bilder der Diashow lassen sich nicht anzeigen.</p>
    }
  `,
  styles: `
    :host {
      position: absolute;
      inset: 0;
      z-index: 900;
      background: #000;
    }

    img {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      object-fit: contain;
      opacity: 0;
      transition: opacity 0.9s ease-in-out;
      will-change: opacity;
    }

    img.shown {
      opacity: 1;
    }

    p {
      position: absolute;
      inset: 50% 0 auto;
      margin: 0;
      text-align: center;
      font-size: 26px;
      color: var(--muted);
    }
  `,
})
export class Slideshow {
  private readonly api = inject(DashboardApi);
  private readonly prefs = inject(GeneralPreferences);
  private readonly images = viewChildren<ElementRef<HTMLImageElement>>('image');

  /** Sichtbares der beiden Bilder; `undefined` vor dem ersten. */
  protected readonly front = signal<0 | 1 | undefined>(undefined);
  protected readonly unreadable = signal(false);

  private stopped = false;
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    afterNextRender(() => void this.run());
    inject(DestroyRef).onDestroy(() => {
      this.stopped = true;
      clearTimeout(this.timer);
    });
  }

  private async run(): Promise<void> {
    const queue = new SlideshowQueue(() => this.api.slideshowImages());
    let shown: string | undefined;
    let shownAt = 0;
    let failures = 0;

    while (!this.stopped) {
      const name = await queue.next();
      if (name === undefined) {
        await this.pause(RETRY_MS);
        continue;
      }
      const back = this.front() === 0 ? 1 : 0;
      // Dasselbe Bild noch einmal gibt es nur, wenn es das einzige ist: stehen lassen.
      if (name !== shown && !(await this.load(back, name))) {
        if (++failures >= queue.size) {
          failures = 0;
          this.unreadable.set(shown === undefined);
          await this.pause(RETRY_MS);
        }
        continue;
      }
      failures = 0;
      if (shown !== undefined) {
        await this.until(shownAt);
      }
      if (this.stopped) {
        return;
      }
      shownAt = Date.now();
      if (name !== shown) {
        shown = name;
        this.unreadable.set(false);
        this.front.set(back);
        await this.pause(FADE_MS);
      }
    }
  }

  /** Lädt und dekodiert vorab, damit die Überblendung auf dem Pi nicht ruckelt. `false`: nicht lesbar. */
  private async load(index: 0 | 1, name: string): Promise<boolean> {
    const image = this.images()[index]?.nativeElement;
    if (!image) {
      return false;
    }
    image.src = this.api.slideshowImageUrl(name);
    try {
      await image.decode();
      return true;
    } catch {
      return false;
    }
  }

  /** Wartet, bis das Bild lange genug steht; eine geänderte Einstellung wirkt sofort. */
  private async until(shownAt: number): Promise<void> {
    let left: number;
    while (!this.stopped && (left = shownAt + this.prefs.state().slideshowSeconds * 1000 - Date.now()) > 0) {
      await this.pause(Math.min(left, 1000));
    }
  }

  private pause(ms: number): Promise<void> {
    return new Promise((resolve) => (this.timer = setTimeout(resolve, ms)));
  }
}
