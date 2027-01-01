import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RangeInfo } from '../models';

@Component({
  selector: 'dn-auto-range-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <h2>Restreichweite</h2>
    <div class="value">
      <span class="hero">{{ range()?.withAcKm ?? '–' }}</span>
      <span class="unit">km</span>
    </div>
    <div class="note">mit Klimaanlage</div>
    <div class="spacer"></div>
    <div class="rule"></div>
    <div class="without">
      <span class="label">ohne Klimaanlage</span>
      <span class="km">{{ range()?.withoutAcKm ?? '–' }} <span class="small">km</span></span>
    </div>
  `,
  styles: `
    :host {
      padding: 32px 36px;
      display: flex;
      flex-direction: column;
    }
    h2 {
      margin: 0;
      font-size: 26px;
      font-weight: 500;
      color: var(--muted);
      line-height: 48px;
    }
    .value {
      display: flex;
      align-items: baseline;
      gap: 12px;
      margin-top: 8px;
    }
    .hero {
      font-family: var(--font-display);
      font-size: var(--fs-hero);
      font-weight: 600;
      letter-spacing: -0.05em;
      line-height: 0.95;
    }
    .unit {
      font-family: var(--font-display);
      font-size: 56px;
      font-weight: 500;
      color: var(--muted);
    }
    .note,
    .label {
      font-size: 24px;
      color: var(--muted);
    }
    .note {
      margin-top: 10px;
    }
    .spacer {
      flex: 1;
    }
    .rule {
      height: 1px;
      background: var(--line);
    }
    .without {
      display: flex;
      align-items: baseline;
      justify-content: space-between;
      gap: 16px;
      margin-top: 18px;
    }
    .km {
      font-family: var(--font-display);
      font-size: 36px;
      font-weight: 600;
    }
    .small {
      font-size: 24px;
      font-weight: 500;
      color: var(--muted);
    }
    @container stage (max-width: 1700px) {
      :host {
        padding: 28px;
      }
      .spacer {
        min-height: 24px;
      }
    }
  `,
})
export class RangeCard {
  readonly range = input<RangeInfo | null>(null);
}
