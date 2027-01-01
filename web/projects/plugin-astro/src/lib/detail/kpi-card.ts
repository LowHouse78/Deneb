import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Kpi } from './view-model';

/** Kennzahl-Karte: Wert des letzten Bildes, Verlauf im Zeitraum, Abstand zum Median, ausgelöste StarMessage. */
@Component({
  selector: 'dn-astro-kpi',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <div class="head">
      <span class="label">{{ kpi().label }}</span>
      <span class="status" [style.color]="kpi().dot"><span class="dot" [style.background]="kpi().dot"></span>{{ kpi().status }}</span>
    </div>
    <div class="value">
      <span class="num">{{ kpi().value }}</span>
      @if (kpi().unit) {
        <span class="unit">{{ kpi().unit }}</span>
      }
    </div>
    <div class="spark">
      <svg viewBox="0 0 120 28" preserveAspectRatio="none" aria-hidden="true">
        <polyline [attr.points]="kpi().pts" [style.stroke]="kpi().stroke" vector-effect="non-scaling-stroke" />
      </svg>
      @for (p of kpi().marks; track $index) {
        <span class="mark" [class.primary]="p.primary" [style.left]="p.left" [style.top]="p.top"></span>
      }
    </div>
    <div class="note">{{ kpi().note }}</div>
    @if (kpi().hit; as hit) {
      <div class="hit">
        <svg class="ico" viewBox="0 0 24 24" aria-hidden="true">
          <path d="M12 3.5 22 20.5H2z" />
          <path d="M12 10v4.5M12 17.5v.5" />
        </svg>
        <span>{{ hit }}</span>
      </div>
    }
  `,
  styles: `
    :host {
      min-width: 0;
      padding: 22px 24px 20px;
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
    .head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 10px;
    }
    .label {
      font-size: 22px;
      font-weight: 500;
      color: var(--muted);
      white-space: nowrap;
    }
    .status {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      font-size: 22px;
      white-space: nowrap;
    }
    .dot {
      width: 12px;
      height: 12px;
      border-radius: 50%;
    }
    .value {
      display: flex;
      align-items: baseline;
      gap: 8px;
      min-width: 0;
      white-space: nowrap;
    }
    .num {
      font-family: var(--font-display);
      font-size: 52px;
      font-weight: 600;
      letter-spacing: -0.02em;
      line-height: 1.05;
    }
    .unit {
      font-size: 24px;
      color: var(--muted);
    }
    .spark {
      position: relative;
      height: 44px;
    }
    svg {
      width: 100%;
      height: 100%;
      display: block;
      overflow: visible;
    }
    polyline {
      fill: none;
      stroke-width: 2.5;
      stroke-linejoin: round;
    }
    .mark {
      position: absolute;
      width: 9px;
      height: 9px;
      border-radius: 50%;
      background: var(--warn);
      box-shadow: 0 0 0 2px var(--panel);
      transform: translate(-50%, -50%);
    }
    .mark.primary {
      box-sizing: border-box;
      width: 16px;
      height: 16px;
      background: var(--panel);
      border: 3px solid var(--warn);
      box-shadow: none;
    }
    .note {
      font-size: 22px;
      color: var(--muted);
      line-height: 1.3;
    }
    .hit {
      display: flex;
      gap: 8px;
      align-items: flex-start;
      font-size: 22px;
      line-height: 1.3;
      font-weight: 500;
      color: var(--warn);
    }
    .hit span {
      display: -webkit-box;
      -webkit-line-clamp: 2;
      -webkit-box-orient: vertical;
      overflow: hidden;
    }
    .ico {
      width: 22px;
      height: 22px;
      flex: none;
      margin-top: 3px;
      fill: none;
      stroke: currentColor;
      stroke-width: 2;
      stroke-linecap: round;
      stroke-linejoin: round;
    }
    @container stage (max-width: 1200px) {
      :host {
        padding: 20px;
      }
      .head {
        flex-wrap: wrap;
        gap: 2px 10px;
      }
    }
  `,
})
export class KpiCard {
  readonly kpi = input.required<Kpi>();
}
