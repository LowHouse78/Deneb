import { DOCUMENT, DestroyRef, Injectable, computed, inject, signal } from '@angular/core';

/** Entwurfsgröße der Oberfläche (Kiosk-Display). Alle Seiten sind genau so groß, außer im kompakten Layout. */
export const STAGE_WIDTH = 1920;
export const STAGE_HEIGHT = 1200;

/** Darunter wäre die eingepasste Fläche nicht mehr lesbar (22-px-Schrift kleiner als 11 px) … */
const MIN_SCALE = 0.5;
/** … und bis zu dieser Fensterbreite gilt dann das kompakte Layout (Handy, Tablet hochkant). */
const COMPACT_MAX_VIEWPORT = 1000;
/** Kompakt: Handys hochkant sehen so viele Entwurfspixel in der Breite; 22 px sind dort gut 13 px. */
const COMPACT_WIDTH = 640;
/** Kompakt: Auf breiteren Fenstern wird nicht die Schrift größer, sondern die Fläche breiter. */
const COMPACT_MAX_SCALE = 0.62;

export interface StageFit {
  /** Kompaktes Layout: Fläche so groß wie das Fenster, Karten untereinander, die Seite scrollt. */
  readonly compact: boolean;
  /** Größe der Fläche in Entwurfspixeln. */
  readonly width: number;
  readonly height: number;
  /** Faktor, mit dem die Fläche ins Fenster passt (auf dem Display genau 1). */
  readonly scale: number;
  /** Abstand links/oben in Pixeln (ganzzahlig, damit Text scharf bleibt), Rand in der Hintergrundfarbe. */
  readonly x: number;
  readonly y: number;
}

/**
 * Ganze Fläche sichtbar, Seitenverhältnis bleibt, mittig im Fenster. Wird sie dabei zu klein (Handy, Tablet hochkant),
 * füllt stattdessen eine schmalere Fläche das Fenster; die Styles ordnen den Inhalt dann per `@container stage` neu an.
 */
export function fitStage(viewportWidth: number, viewportHeight: number): StageFit {
  const full = { compact: false, width: STAGE_WIDTH, height: STAGE_HEIGHT };
  if (!(viewportWidth > 0) || !(viewportHeight > 0)) {
    return { ...full, scale: 1, x: 0, y: 0 };
  }
  const scale = Math.min(viewportWidth / STAGE_WIDTH, viewportHeight / STAGE_HEIGHT);
  if (scale < MIN_SCALE && viewportWidth <= COMPACT_MAX_VIEWPORT) {
    const compactScale = Math.min(viewportWidth / COMPACT_WIDTH, COMPACT_MAX_SCALE);
    return {
      compact: true,
      width: viewportWidth / compactScale,
      height: viewportHeight / compactScale,
      scale: compactScale,
      x: 0,
      y: 0,
    };
  }
  return {
    ...full,
    scale,
    x: Math.round((viewportWidth - STAGE_WIDTH * scale) / 2),
    y: Math.round((viewportHeight - STAGE_HEIGHT * scale) / 2),
  };
}

/**
 * Passt die Oberfläche an das Browserfenster an: Auf dem Kiosk-Display (1920 × 1200) ändert sich nichts, auf anderen
 * großen Bildschirmen wird dieselbe Fläche verkleinert oder vergrößert, auf Handys gilt das kompakte Layout.
 */
@Injectable({ providedIn: 'root' })
export class Stage {
  private readonly window = inject(DOCUMENT).defaultView;
  private readonly size = signal(this.measure(), { equal: (a, b) => a.width === b.width && a.height === b.height });

  readonly fit = computed(() => fitStage(this.size().width, this.size().height));
  readonly compact = computed(() => this.fit().compact);

  /**
   * Kompakt verkleinert `zoom` statt `transform`: Chrome auf Android wendet die Skalierung beim Abschneiden scrollender
   * Bereiche sonst doppelt an, sichtbar bleiben dann nur 60 % der Breite und Höhe. Auf dem Pi-Display ändert sich nichts.
   */
  readonly zoom = computed(() => (this.compact() ? this.fit().scale : null));

  /** Wert für `transform` (Ursprung oben links), nur für die ganze Fläche. */
  readonly transform = computed(() => {
    const { compact, scale, x, y } = this.fit();
    return compact || (scale === 1 && x === 0 && y === 0) ? 'none' : `translate(${x}px, ${y}px) scale(${scale})`;
  });

  constructor() {
    const update = () => this.size.set(this.measure());
    // `load` und `pageshow`: Manche Handy-Browser kennen ihre Größe erst dann und melden kein `resize`.
    const events = ['resize', 'load', 'pageshow'];
    events.forEach((name) => this.window?.addEventListener(name, update));
    inject(DestroyRef).onDestroy(() => events.forEach((name) => this.window?.removeEventListener(name, update)));
  }

  /**
   * Die Breite kommt vom Dokument: `innerWidth` ist auf Handys zeitweise größer als der sichtbare Bereich, die Kacheln
   * ragten dann rechts hinaus. Die Höhe (sie folgt der Browserleiste) ist im selben Verhältnis zu groß.
   */
  private measure() {
    const innerWidth = this.window?.innerWidth ?? STAGE_WIDTH;
    const innerHeight = this.window?.innerHeight ?? STAGE_HEIGHT;
    const width = this.window?.document.documentElement.clientWidth || innerWidth;
    return innerWidth > width ? { width, height: (innerHeight * width) / innerWidth } : { width: innerWidth, height: innerHeight };
  }
}
