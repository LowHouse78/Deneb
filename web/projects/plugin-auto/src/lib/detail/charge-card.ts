import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Chip, Clock, Icon, ProgressBar, formatDayTime } from '@deneb/core';
import { chargingChip } from '../labels';
import { ChargingInfo } from '../models';

@Component({
  selector: 'dn-auto-charge-card',
  imports: [Chip, Icon, ProgressBar],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <div class="head">
      <h2>Ladestand</h2>
      <dn-chip size="sm" [tone]="chip().tone">{{ chip().label }}</dn-chip>
    </div>
    <div class="value">
      <span class="hero">{{ charging()?.batteryLevel ?? '–' }}</span>
      <span class="unit">%</span>
    </div>
    <div class="spacer"></div>
    <dn-progress-bar [value]="charging()?.batteryLevel ?? 0" label="Ladestand" />
    @if (fullAt(); as full) {
      <div class="last full">
        <dn-icon name="charge" [size]="22" />
        Voll voraussichtlich {{ full }}
      </div>
    }
    @if (lastEvent(); as last) {
      <div class="last">
        <dn-icon name="charge-filled" [size]="22" />
        {{ last }}
      </div>
    }
  `,
  styles: `
    :host {
      padding: 32px 36px;
      display: flex;
      flex-direction: column;
    }
    .head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
    }
    h2 {
      margin: 0;
      font-size: 26px;
      font-weight: 500;
      color: var(--muted);
    }
    .value {
      display: flex;
      align-items: baseline;
      gap: 8px;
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
      font-size: 68px;
      font-weight: 500;
      color: var(--muted);
    }
    .spacer {
      flex: 1;
    }
    .last {
      display: flex;
      align-items: center;
      gap: 10px;
      margin-top: 18px;
      font-size: 22px;
      color: var(--muted);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .last dn-icon {
      color: var(--c2);
    }
    .full {
      color: var(--text);
    }
    .full + .last {
      margin-top: 8px;
    }
    @container stage (max-width: 1700px) {
      :host {
        padding: 28px;
      }
      .spacer {
        min-height: 28px;
      }
      .last {
        white-space: normal;
      }
    }
  `,
})
export class ChargeCard {
  private readonly clock = inject(Clock);

  readonly charging = input<ChargingInfo | null>(null);

  protected readonly chip = computed(() => chargingChip(this.charging()));
  /** Nur beim Laden; Uhrzeit statt Restdauer, weil die Fahrzeugdaten älter sein können. */
  protected readonly fullAt = computed(() => {
    const c = this.charging();
    return c?.state === 'Charging' && c.estimatedFullAt ? formatDayTime(c.estimatedFullAt, this.clock.now()) : null;
  });

  protected readonly lastEvent = computed(() => {
    const event = this.charging()?.lastEvent;
    if (!event) {
      return null;
    }
    return event.at ? `${event.title} · ${formatDayTime(event.at, this.clock.now())}` : event.title;
  });
}
