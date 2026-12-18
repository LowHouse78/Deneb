import { DOCUMENT, DestroyRef, Injectable, computed, inject, signal } from '@angular/core';

/** Entwurfsgröße der Oberfläche (Kiosk-Display). Alle Seiten sind genau so groß. */
export const STAGE_WIDTH = 1920;
export const STAGE_HEIGHT = 1200;

export interface StageFit {
  /** Faktor, mit dem die 1920 × 1200 große Fläche ins Fenster passt (auf dem Display genau 1). */
  readonly scale: number;
  /** Abstand links/oben in Pixeln (ganzzahlig, damit Text scharf bleibt), Rand in der Hintergrundfarbe. */
  readonly x: number;
  readonly y: number;
}

/** Ganze Fläche sichtbar, Seitenverhältnis bleibt, mittig im Fenster. */
export function fitStage(viewportWidth: number, viewportHeight: number): StageFit {
  if (!(viewportWidth > 0) || !(viewportHeight > 0)) {
    return { scale: 1, x: 0, y: 0 };
  }
  const scale = Math.min(viewportWidth / STAGE_WIDTH, viewportHeight / STAGE_HEIGHT);
  return {
    scale,
    x: Math.round((viewportWidth - STAGE_WIDTH * scale) / 2),
    y: Math.round((viewportHeight - STAGE_HEIGHT * scale) / 2),
  };
}

/**
 * Passt die Oberfläche an das Browserfenster an: Auf dem Kiosk-Display (1920 × 1200) ändert sich nichts,
 * auf anderen Geräten im Heimnetz wird dieselbe Oberfläche verkleinert oder vergrößert.
 */
@Injectable({ providedIn: 'root' })
export class Stage {
  private readonly window = inject(DOCUMENT).defaultView;
  private readonly size = signal(this.measure());

  readonly fit = computed(() => fitStage(this.size().width, this.size().height));

  /** Wert für `transform` (Ursprung oben links). */
  readonly transform = computed(() => {
    const { scale, x, y } = this.fit();
    return scale === 1 && x === 0 && y === 0 ? 'none' : `translate(${x}px, ${y}px) scale(${scale})`;
  });

  constructor() {
    const update = () => this.size.set(this.measure());
    this.window?.addEventListener('resize', update);
    inject(DestroyRef).onDestroy(() => this.window?.removeEventListener('resize', update));
  }

  private measure() {
    return { width: this.window?.innerWidth ?? STAGE_WIDTH, height: this.window?.innerHeight ?? STAGE_HEIGHT };
  }
}
