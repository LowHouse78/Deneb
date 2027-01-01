import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Clock, dayKey, formatDate } from '@deneb/core';
import { mileageRows, mileageSubtitle } from '../labels';
import { MileagePeriodView } from '../mileage-period';
import { MileageInfo } from '../models';

/** Laufleistung: gefahrene km im Vertragsjahr und -monat gegenüber dem Kontingent; ab `warnAtPercent` rot. */
@Component({
  selector: 'dn-auto-mileage-card',
  imports: [MileagePeriodView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <header>
      <h2>Laufleistung</h2>
      <div class="sub">{{ subtitle() }}</div>
    </header>
    @if (started()) {
      @for (row of rows(); track $index) {
        <dn-auto-mileage-period class="period" [row]="row" stacked />
      }
    } @else {
      <div class="empty">Beginnt am {{ start() }}</div>
    }
  `,
  styles: `
    :host {
      min-height: 0;
      overflow: hidden;
      padding: 32px 36px;
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      gap: 20px;
    }
    h2 {
      margin: 0;
      font-family: var(--font-display);
      font-size: var(--fs-title);
      font-weight: 600;
    }
    .sub {
      font-size: 22px;
      color: var(--muted);
      margin-top: 4px;
    }
    .empty {
      flex: 1;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: var(--fs-body);
      color: var(--muted);
    }
    @container stage (max-width: 1700px) {
      :host {
        padding: 28px;
        justify-content: flex-start;
        gap: 28px;
      }
    }
  `,
})
export class MileageCard {
  private readonly clock = inject(Clock);

  readonly mileage = input.required<MileageInfo>();

  protected readonly start = computed(() => formatDate(this.mileage().startDate));
  protected readonly subtitle = computed(() => mileageSubtitle(this.mileage()));

  /** Vor dem Starttag (Berlin) gibt es noch nichts zu zählen. */
  protected readonly started = computed(() => dayKey(this.clock.now()) >= this.mileage().startDate);

  protected readonly rows = computed(() => mileageRows(this.mileage()));
}
