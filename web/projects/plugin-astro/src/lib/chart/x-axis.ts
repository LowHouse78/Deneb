import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { XTick } from './chart';

/** Mindestabstand der Zeitbeschriftungen in px (22-px-Schrift, „23:00“). */
const MIN_LABEL_SPACING = 96;

/** Zeitachse; lässt Beschriftungen aus, wenn sie zu eng stehen würden. */
@Component({
  selector: 'dn-astro-x-axis',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true' },
  template: `
    @for (tick of visible(); track tick.left) {
      <span [style.left]="tick.left">{{ tick.label }}</span>
    }
  `,
  styles: `
    :host {
      display: block;
      position: relative;
      height: 30px;
      flex: none;
    }
    span {
      position: absolute;
      top: 0;
      transform: translateX(-50%);
      font-size: 22px;
      color: var(--muted);
      white-space: nowrap;
    }
  `,
})
export class XAxis {
  readonly ticks = input<readonly XTick[]>([]);
  private readonly width = signal(0);

  protected readonly visible = computed(() => {
    const ticks = this.ticks();
    const w = this.width();
    if (!w || ticks.length < 2) {
      return ticks;
    }
    const step = Math.ceil((ticks.length * MIN_LABEL_SPACING) / w);
    return step <= 1 ? ticks : ticks.filter((_, i) => i % step === 0);
  });

  constructor() {
    const host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      if (typeof ResizeObserver === 'undefined') {
        return;
      }
      // Layoutbreite, unabhängig von der Skalierung der Bühne (transform)
      const observer = new ResizeObserver((entries) => this.width.set(entries[0].contentRect.width));
      observer.observe(host);
      destroyRef.onDestroy(() => observer.disconnect());
    });
  }
}
