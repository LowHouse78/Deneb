import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Chip, Clock, Icon, formatDayTime, formatNumber } from '@deneb/core';
import { carPresent, energyText, power, vehicleState } from '../labels';
import { PvVehicleInfo } from '../models';
import { CardLine } from './power-card';

/**
 * Fahrzeug an der Wallbox (Wattpilot): Ladeleistung groß, darunter seit dem Anstecken und heute geladen, Ladestrom
 * bzw. Lademodus. Ohne Verbindung steht der Grund in der Karte; die Werte sind dann der letzte bekannte Stand.
 */
@Component({
  selector: 'dn-pv-vehicle-card',
  imports: [Chip, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <div class="head">
      <h2 class="tone-vehicle"><dn-icon name="car" [size]="30" [stroke]="1.9" />Auto</h2>
      <dn-chip size="sm" [tone]="chip().tone">{{ chip().label }}</dn-chip>
    </div>
    <div class="value">
      <span class="hero">{{ quantity().value }}</span>
      <span class="unit">{{ quantity().unit }}</span>
    </div>
    @if (note(); as note) {
      <p class="note">{{ note }}</p>
    }
    <div class="spacer"></div>
    <dl>
      @for (line of lines(); track line.label) {
        <div class="line" [class.warn]="line.tone === 'warn'">
          <dt>{{ line.label }}</dt>
          <dd>{{ line.value }}</dd>
        </div>
      }
    </dl>
  `,
  styleUrl: './card.css',
  styles: `
    .note {
      margin: 14px 0 0;
      font-size: 22px;
      line-height: 1.3;
      color: var(--warn);
      display: -webkit-box;
      -webkit-line-clamp: 3;
      -webkit-box-orient: vertical;
      overflow: hidden;
    }
  `,
})
export class VehicleCard {
  private readonly clock = inject(Clock);

  readonly vehicle = input.required<PvVehicleInfo>();

  protected readonly chip = computed(() => vehicleState(this.vehicle().state));

  protected readonly quantity = computed(() => {
    const w = this.vehicle().powerW;
    return w === null ? { value: '–', unit: '' } : power(w);
  });

  /** Grund der Trennung bzw. Fehlercode der Wallbox. */
  protected readonly note = computed(() => {
    const v = this.vehicle();
    if (!v.connected) {
      return v.lastError ?? 'Keine Verbindung zur Wallbox.';
    }
    if (v.state === 'Error') {
      return v.errorCode ? `Wallbox meldet Fehler ${v.errorCode}.` : 'Wallbox meldet einen Fehler.';
    }
    return null;
  });

  protected readonly lines = computed<CardLine[]>(() => {
    const v = this.vehicle();
    const lines: CardLine[] = [];
    if (carPresent(v.state)) {
      lines.push({ label: 'Seit Anstecken', value: energyText(v.sessionWh) });
    }
    lines.push({ label: 'Heute geladen', value: energyText(v.todayWh) });
    if (v.state === 'Charging' && v.phases !== null && v.currentA !== null) {
      lines.push({ label: 'Ladestrom', value: `${v.phases} × ${formatNumber(Math.round(v.currentA))} A` });
    }
    if (!v.connected) {
      if (v.measuredAt) {
        lines.push({ label: 'Zuletzt', value: formatDayTime(v.measuredAt, this.clock.now()) });
      }
    } else if (v.mode) {
      lines.push({ label: 'Modus', value: v.mode });
    }
    return lines;
  });
}
