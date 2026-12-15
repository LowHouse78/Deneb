import { DOCUMENT, Injectable, effect, inject, signal } from '@angular/core';

const STORAGE_KEY = 'deneb.night';

/** Nachtmodus (nur Rottöne): Klasse `.night` am `<html>`-Element, bleibt über Neustarts erhalten. */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  private readonly storage = this.document.defaultView?.localStorage;

  readonly night = signal(this.storage?.getItem(STORAGE_KEY) === '1');

  constructor() {
    effect(() => {
      const night = this.night();
      this.document.documentElement.classList.toggle('night', night);
      this.storage?.setItem(STORAGE_KEY, night ? '1' : '0');
    });
  }

  toggle(): void {
    this.night.update((n) => !n);
  }
}
