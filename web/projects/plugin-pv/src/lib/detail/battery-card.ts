import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Chip, Icon, ProgressBar, formatNumber } from '@deneb/core';
import { IDLE_W, batteryState, powerText } from '../labels';
import { PvBatteryInfo } from '../models';
import { CardLine } from './power-card';

/** Akku: Ladestand groß, Balken, Leistung (Richtung im Chip), Speicherdaten. */
@Component({
  selector: 'dn-pv-battery-card',
  imports: [Chip, Icon, ProgressBar],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <div class="head">
      <h2 class="tone-ok"><dn-icon name="battery" [size]="30" [stroke]="1.9" />Akku</h2>
      @if (battery()) {
        <dn-chip size="sm" [tone]="chip().tone">{{ chip().label }}</dn-chip>
      }
    </div>
    @if (battery(); as b) {
      <div class="value">
        <span class="hero">{{ b.soc === null ? '–' : soc() }}</span>
        <span class="unit">%</span>
      </div>
      <div class="spacer"></div>
      <dn-progress-bar [value]="b.soc ?? 0" [charging]="charging()" label="Ladestand Akku" />
      <dl>
        @for (line of lines(); track line.label) {
          <div class="line" [class.warn]="line.tone === 'warn'">
            <dt>{{ line.label }}</dt>
            <dd>{{ line.value }}</dd>
          </div>
        }
      </dl>
    } @else {
      <div class="none">Kein Speicher erkannt</div>
    }
  `,
  styleUrl: './card.css',
  styles: `
    dn-progress-bar {
      margin-bottom: 18px;
    }
    .none {
      flex: 1;
      display: flex;
      align-items: center;
      font-size: var(--fs-body);
      color: var(--muted);
    }
  `,
})
export class BatteryCard {
  readonly battery = input<PvBatteryInfo | null>(null);

  protected readonly chip = computed(() => batteryState(this.battery()?.powerW ?? null));
  protected readonly charging = computed(() => (this.battery()?.powerW ?? 0) <= -IDLE_W);
  protected readonly soc = computed(() => formatNumber(Math.round(this.battery()?.soc ?? 0)));

  protected readonly lines = computed<CardLine[]>(() => {
    const b = this.battery();
    if (!b) {
      return [];
    }
    // Die Richtung steht im Chip („Lädt“ / „Entlädt“); mit fünf Karten wäre „entlädt mit 1,20 kW“ zu breit.
    const lines: CardLine[] = [{ label: 'Leistung', value: powerText(b.powerW) }];
    if (b.capacityWh !== null) {
      const kwh = (b.capacityWh / 1000).toLocaleString('de-DE', { maximumFractionDigits: 1 });
      lines.push({ label: 'Kapazität', value: `${kwh} kWh` });
    }
    if (b.mode && b.rawMode !== 'normal') {
      lines.push({ label: 'Betrieb', value: b.mode, tone: 'warn' });
    } else if (b.cellTemperatureC !== null) {
      lines.push({ label: 'Zelltemperatur', value: `${b.cellTemperatureC.toLocaleString('de-DE')} °C` });
    }
    return lines;
  });
}
