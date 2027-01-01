import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { pointerFraction } from '@deneb/core';
import { ChartModel, Marker, XTick } from './chart';
import { XAxis } from './x-axis';

/** Wie lange ein per Touch gewählter Punkt sichtbar bleibt (wie im PV-Tagesverlauf). */
const TOUCH_HOLD_MS = 8000;

/**
 * Zeitreihen-Diagramm im StarMessenger-Stil: y-Beschriftung links, Gitter, Linien, optional Grenzlinie,
 * Bortle-Bänder, StarMessage-Markierungen und – wenn `interactive` – die Werte des nächsten Bildes beim Antippen.
 * Höhe über `height` (CSS-Länge) oder `height="auto"`: füllt den Platz im Flex-Container.
 */
@Component({
  selector: 'dn-astro-time-chart',
  imports: [XAxis],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.fill]': 'height() === "auto"' },
  template: `
    @if (markerRow() && markers().length) {
      <div class="markers" [style.margin-left.px]="axisWidth() + 12" aria-hidden="true">
        @for (m of markers(); track m.n) {
          <span class="badge" [style.left]="m.left" [style.background]="m.color">{{ m.n }}</span>
        }
      </div>
    }
    <div class="row" [style.height]="height() === 'auto' ? null : height()">
      <div class="y-axis" [style.width.px]="axisWidth()" aria-hidden="true">
        @for (t of model().ticks; track t.top) {
          <span [style.top]="t.top">{{ t.label }}</span>
        }
      </div>
      <div
        class="plot"
        [class.interactive]="interactive()"
        role="img"
        [attr.aria-label]="ariaLabel()"
        (pointermove)="point($event)"
        (pointerdown)="point($event)"
        (pointerleave)="leave($event)"
      >
        @if (model().empty) {
          <div class="empty">{{ emptyText() }}</div>
        } @else {
          @for (b of model().bands; track b.label) {
            <div class="band" [style.top]="b.top" [style.height]="b.height" [style.background]="b.bg">
              <span>{{ b.label }}</span>
            </div>
          }
          @for (t of model().ticks; track t.top) {
            <div class="grid" [style.top]="t.top"></div>
          }
          @for (m of markers(); track m.n) {
            <div class="marker-line" [style.left]="m.left" [style.border-left-color]="m.color"></div>
          }
          <svg viewBox="0 0 1000 100" preserveAspectRatio="none" aria-hidden="true">
            @if (model().area; as a) {
              <svg:path [attr.d]="a.d" [style.fill]="a.color" [style.fill-opacity]="a.opacity" style="stroke: none" />
            }
            @for (s of model().series; track $index) {
              <svg:path
                [attr.d]="s.d"
                [style.stroke]="s.color"
                [style.stroke-width]="s.width"
                [style.stroke-dasharray]="s.dashed ? '7 6' : null"
                [style.opacity]="s.opacity ?? 1"
                vector-effect="non-scaling-stroke"
              />
            }
          </svg>
          @if (model().threshold; as thr) {
            <div class="threshold" [style.top]="thr.top"><span>{{ thr.label }}</span></div>
          }
          @for (p of model().points; track $index) {
            <span class="point" [class.primary]="p.primary" [style.left]="p.left" [style.top]="p.top"></span>
          }
          @if (hover(); as h) {
            <div class="cursor" [style.left]="h.left"></div>
            <div class="tip" [class.flip]="h.flip" [style.left]="h.left" role="status">{{ h.text }}</div>
          }
        }
      </div>
    </div>
    @if (showXAxis()) {
      <dn-astro-x-axis [ticks]="xTicks()" [style.margin-left.px]="axisWidth() + 12" />
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 8px;
      min-width: 0;
    }
    :host(.fill) {
      flex: 1;
      min-height: 0;
    }
    :host(.fill) .row {
      flex: 1;
      min-height: 0;
    }
    .markers {
      position: relative;
      height: 34px;
      flex: none;
    }
    .badge {
      position: absolute;
      top: 0;
      transform: translateX(-50%);
      box-sizing: border-box;
      min-width: 34px;
      height: 34px;
      padding: 0 9px;
      border-radius: 17px;
      color: var(--bg);
      font-size: 22px;
      font-weight: 600;
      display: flex;
      align-items: center;
      justify-content: center;
    }
    .row {
      display: flex;
      gap: 12px;
    }
    .y-axis {
      position: relative;
      flex: none;
    }
    .y-axis span {
      position: absolute;
      right: 0;
      transform: translateY(-50%);
      font-size: 22px;
      color: var(--muted);
      white-space: nowrap;
    }
    .plot {
      position: relative;
      flex: 1;
      min-width: 0;
    }
    .plot.interactive {
      touch-action: pan-y;
      cursor: crosshair;
    }
    svg {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      overflow: visible;
    }
    path {
      fill: none;
      stroke-linejoin: round;
      stroke-linecap: round;
    }
    .grid {
      position: absolute;
      left: 0;
      right: 0;
      border-top: 1px solid var(--grid);
    }
    .band {
      position: absolute;
      left: 0;
      right: 0;
      border-top: 1px dashed var(--line);
    }
    .band span {
      position: absolute;
      right: 8px;
      top: 4px;
      font-size: 22px;
      color: var(--muted);
    }
    .marker-line {
      position: absolute;
      top: 0;
      bottom: 0;
      border-left: 2px dashed;
      opacity: 0.5;
    }
    .threshold {
      position: absolute;
      left: 0;
      right: 0;
      border-top: 2px dashed var(--warn);
      pointer-events: none;
    }
    .threshold span {
      position: absolute;
      right: 0;
      top: -32px;
      padding: 0 6px;
      font-size: 22px;
      color: var(--warn);
      text-shadow:
        0 0 4px var(--panel),
        0 0 4px var(--panel),
        0 0 3px var(--panel);
    }
    .point {
      position: absolute;
      width: 12px;
      height: 12px;
      border-radius: 50%;
      background: var(--warn);
      box-shadow: 0 0 0 3px var(--panel);
      transform: translate(-50%, -50%);
      pointer-events: none;
      z-index: 1;
    }
    .point.primary {
      box-sizing: border-box;
      width: 22px;
      height: 22px;
      background: var(--panel);
      border: 4px solid var(--warn);
      box-shadow: none;
    }
    .cursor {
      position: absolute;
      top: 0;
      bottom: 0;
      border-left: 1px solid var(--muted);
      pointer-events: none;
    }
    .tip {
      position: absolute;
      top: 6px;
      margin-left: 16px;
      padding: 12px 16px;
      border-radius: var(--radius-field);
      background: var(--panel2);
      border: 1px solid var(--line);
      font-size: 22px;
      line-height: 1.4;
      white-space: pre;
      pointer-events: none;
      z-index: 2;
    }
    .tip.flip {
      transform: translateX(-100%);
      margin-left: -16px;
    }
    .empty {
      position: absolute;
      inset: 0;
      display: flex;
      align-items: center;
      justify-content: center;
      text-align: center;
      color: var(--muted);
      font-size: 22px;
      border: 2px dashed var(--grid);
      border-radius: var(--radius-field);
    }
    /* Handy: Werte über dem Diagramm statt daneben, dort ist kein Platz */
    @container stage (max-width: 1200px) {
      .tip,
      .tip.flip {
        top: auto;
        bottom: calc(100% + 6px);
        left: 0 !important;
        margin: 0;
        transform: none;
      }
    }
  `,
})
export class TimeChart {
  readonly model = input.required<ChartModel>();
  readonly markers = input<readonly Marker[]>([]);
  readonly xTicks = input<readonly XTick[]>([]);
  /** CSS-Höhe des Diagramms (ohne Zeitachse) oder `auto` = Rest des Containers. */
  readonly height = input('160px');
  readonly axisWidth = input(64);
  readonly showXAxis = input(true);
  /** Nummern der StarMessages über dem Diagramm. */
  readonly markerRow = input(false);
  /** Werte beim Antippen anzeigen (nicht in der Kachel: die ist ein Link). */
  readonly interactive = input(true);
  readonly ariaLabel = input('Zeitverlauf');
  readonly emptyText = input('Keine Werte in diesem Zeitraum');

  protected readonly hoverIndex = signal(-1);
  private holdTimer?: ReturnType<typeof setTimeout>;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.holdTimer));
  }

  protected readonly hover = computed(() => {
    const i = this.hoverIndex();
    const m = this.model();
    if (i < 0 || i >= m.xs.length) {
      return null;
    }
    const x = m.xs[i] / 10;
    return { left: x.toFixed(2) + '%', text: m.tips[i], flip: x > 60 };
  });

  protected point(event: PointerEvent): void {
    const m = this.model();
    if (!this.interactive() || m.empty || !m.xs.length) {
      return;
    }
    const at = pointerFraction(event, event.currentTarget as HTMLElement);
    if (at === null) {
      return;
    }
    const x = at * 1000;
    // binäre Suche nach dem nächsten Bild
    let lo = 0;
    let hi = m.xs.length - 1;
    while (hi - lo > 1) {
      const mid = (lo + hi) >> 1;
      if (m.xs[mid] < x) {
        lo = mid;
      } else {
        hi = mid;
      }
    }
    this.hoverIndex.set(Math.abs(m.xs[lo] - x) <= Math.abs(m.xs[hi] - x) ? lo : hi);
    clearTimeout(this.holdTimer);
    if (event.pointerType !== 'mouse') {
      this.holdTimer = setTimeout(() => this.hoverIndex.set(-1), TOUCH_HOLD_MS);
    }
  }

  protected leave(event: PointerEvent): void {
    if (event.pointerType === 'mouse') {
      this.hoverIndex.set(-1);
    }
  }
}
