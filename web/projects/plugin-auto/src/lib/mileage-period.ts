import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';
import { ProgressBar } from '@deneb/core';
import { MileageRow } from './labels';

/**
 * Ein Zeitraum der Laufleistung (Kachel und Detailansicht): Name und Prozent, Balken, gefahrene und verbleibende km.
 * Ab der Warnschwelle in `--warn`. `stacked`: km-Angaben untereinander (schmale Karte), sonst links und rechts.
 * Größe der Prozentzahl über `--mileage-percent-size` (Standard 40 px).
 */
@Component({
  selector: 'dn-auto-mileage-period',
  imports: [ProgressBar],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.warning]': 'row().warning', '[class.stacked]': 'stacked()' },
  template: `
    <div class="head">
      <span class="label">{{ row().label }}</span>
      <span class="percent">{{ row().percent ?? '–' }} <span class="unit">%</span></span>
    </div>
    <dn-progress-bar [value]="row().percent ?? 0" [warn]="row().warning" [label]="'Laufleistung ' + row().label" />
    <div class="foot">
      <span>{{ row().driven }}</span>
      <span class="rest">{{ row().rest }}</span>
    </div>
    @if (row().note) {
      <div class="note">{{ row().note }}</div>
    }
  `,
  styles: `
    :host {
      display: block;
      min-width: 0;
    }
    .head {
      display: flex;
      align-items: baseline;
      justify-content: space-between;
      gap: 12px;
      margin-bottom: 12px;
    }
    .label {
      font-size: 24px;
      color: var(--muted);
      font-weight: 500;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .percent {
      font-family: var(--font-display);
      font-size: var(--mileage-percent-size, 40px);
      font-weight: 600;
      line-height: 1;
      white-space: nowrap;
    }
    .unit {
      font-size: 0.65em;
      font-weight: 500;
      color: var(--muted);
    }
    .foot {
      display: flex;
      justify-content: space-between;
      gap: 16px;
      margin-top: 10px;
      font-size: 22px;
      line-height: 1.3;
      color: var(--muted);
      white-space: nowrap;
    }
    :host(.stacked) .foot {
      flex-direction: column;
      gap: 0;
    }
    .rest {
      color: var(--text);
    }
    .note {
      font-size: 22px;
      color: var(--muted);
    }
    :host(.warning) .percent,
    :host(.warning) .unit,
    :host(.warning) .rest {
      color: var(--warn);
    }
  `,
})
export class MileagePeriodView {
  readonly row = input.required<MileageRow>();
  readonly stacked = input(false, { transform: booleanAttribute });
}
