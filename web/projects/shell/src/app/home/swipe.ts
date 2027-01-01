import { DestroyRef, Directive, ElementRef, inject, input, output } from '@angular/core';

/** Ab diesem Weg (in Pixeln der 1920er-Fläche) ist es ein Wischen und kein Antippen mehr. */
const START_DISTANCE = 16;
/** So weit muss gewischt werden, damit die Seite wechselt … */
const PAGE_DISTANCE = 320;
/** … oder kürzer, aber mindestens so schnell (Pixel je ms, über die letzten {@link FLICK_WINDOW_MS}). */
const FLICK_SPEED = 0.6;
const FLICK_DISTANCE = 60;
const FLICK_WINDOW_MS = 100;

interface Gesture {
  readonly pointerId: number;
  readonly startX: number;
  readonly startY: number;
  /** Bildschirmpixel je Pixel der Bühne (`Stage` skaliert die Oberfläche). */
  readonly scale: number;
  readonly trail: { x: number; t: number }[];
  dragging: boolean;
}

/**
 * Waagerechtes Wischen: meldet während der Bewegung den Versatz und am Ende die Richtung.
 *
 * Bewusst mit Zeigerereignissen statt Scroll-Snap: Raspberry Pi OS gibt Touch als Maus an Chromium weiter, damit scrollt
 * ein Bereich nicht. So funktioniert es mit Finger, Pi-Display und gezogener Maus gleich. Nach einem Wischen wird der
 * Klick verschluckt, damit sich nicht die Kachel unter dem Finger öffnet.
 */
@Directive({
  selector: '[dnSwipe]',
  host: {
    '(pointerdown)': 'down($event)',
    '(pointermove)': 'move($event)',
    '(pointerup)': 'up($event)',
    '(pointercancel)': 'cancel($event)',
    // Kacheln sind Links: Ziehen mit der Maus würde sonst den Link mitnehmen und das Wischen abbrechen.
    '(dragstart)': '$event.preventDefault()',
    '[style.touch-action]': '"pan-y pinch-zoom"',
  },
})
export class Swipe {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private gesture: Gesture | null = null;
  private swallowClick = false;

  /** Nichts zu wischen (kompaktes Layout: alle Kacheln untereinander). */
  readonly disabled = input(false, { alias: 'dnSwipeDisabled' });
  /** Versatz während des Wischens in Pixeln der Bühne (negativ = nach links), `null` nach dem Loslassen. */
  readonly dragged = output<number | null>();
  /** 1 = nächste Seite (nach links gewischt), -1 = vorige. */
  readonly swiped = output<1 | -1>();

  constructor() {
    const onClick = (event: Event) => {
      // detail 0 = Tastatur, das ist nie das Ende eines Wischens
      if (this.swallowClick && (event as MouseEvent).detail !== 0) {
        this.swallowClick = false;
        event.preventDefault();
        event.stopPropagation();
      }
    };
    // In der Capture-Phase, also vor dem routerLink der Kachel
    this.host.addEventListener('click', onClick, { capture: true });
    inject(DestroyRef).onDestroy(() => this.host.removeEventListener('click', onClick, { capture: true }));
  }

  protected down(event: PointerEvent): void {
    this.swallowClick = false;
    if (this.disabled() || !event.isPrimary || event.button !== 0) {
      return;
    }
    this.gesture = {
      pointerId: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      scale: this.host.getBoundingClientRect().width / this.host.offsetWidth || 1,
      trail: [{ x: event.clientX, t: event.timeStamp }],
      dragging: false,
    };
  }

  protected move(event: PointerEvent): void {
    const gesture = this.current(event);
    if (!gesture) {
      return;
    }
    if (event.buttons === 0) {
      this.cancel(event); // außerhalb losgelassen, bevor daraus ein Wischen wurde
      return;
    }
    const dx = (event.clientX - gesture.startX) / gesture.scale;
    const dy = (event.clientY - gesture.startY) / gesture.scale;
    if (!gesture.dragging) {
      if (Math.abs(dx) < START_DISTANCE || Math.abs(dx) < Math.abs(dy)) {
        return;
      }
      gesture.dragging = true;
      this.swallowClick = true;
      this.host.setPointerCapture?.(event.pointerId);
    }
    gesture.trail.push({ x: event.clientX, t: event.timeStamp });
    while (gesture.trail.length > 2 && event.timeStamp - gesture.trail[0].t > FLICK_WINDOW_MS) {
      gesture.trail.shift();
    }
    this.dragged.emit(dx);
  }

  protected up(event: PointerEvent): void {
    const gesture = this.current(event);
    this.gesture = null;
    if (!gesture?.dragging) {
      return;
    }
    const dx = (event.clientX - gesture.startX) / gesture.scale;
    const from = gesture.trail[0];
    const elapsed = Math.max(1, event.timeStamp - from.t);
    const speed = (event.clientX - from.x) / gesture.scale / elapsed;
    const flick = Math.abs(speed) >= FLICK_SPEED && Math.abs(dx) >= FLICK_DISTANCE && Math.sign(speed) === Math.sign(dx);
    if (flick || Math.abs(dx) >= PAGE_DISTANCE) {
      this.swiped.emit(dx < 0 ? 1 : -1);
    }
    this.dragged.emit(null);
  }

  protected cancel(event: PointerEvent): void {
    if (this.current(event)?.dragging) {
      this.dragged.emit(null);
    }
    this.gesture = null;
  }

  private current(event: PointerEvent): Gesture | null {
    return this.gesture?.pointerId === event.pointerId ? this.gesture : null;
  }
}
