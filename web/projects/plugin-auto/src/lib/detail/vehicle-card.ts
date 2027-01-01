import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Clock, Icon, IconName, Tone, formatDayTime, formatNumber } from '@deneb/core';
import { climateText, doorsText, hoodText, lightsText, rearSeatText, windowsText } from '../labels';
import { ClimateInfo, VehicleInfo, WarningItem } from '../models';

interface Field {
  readonly icon: IconName;
  readonly label: string;
  readonly value: string;
  readonly detail: string;
  readonly tone: Tone;
}

const NO_DATA = { value: 'Keine Daten', detail: '', tone: 'muted' as Tone };

/** Fahrzeug: Warnbanner (vehiclehealth) und sechs Zustandsfelder. */
@Component({
  selector: 'dn-auto-vehicle-card',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <header>
      <h2>Fahrzeug</h2>
      <div class="sub">{{ subtitle() }}</div>
    </header>
    @if (banner(); as b) {
      <div class="banner" role="alert">
        <dn-icon name="warning" [size]="34" />
        <div class="banner-text">
          <div class="banner-title">{{ b.title }}</div>
          <div class="banner-sub">{{ b.subtitle }}</div>
        </div>
      </div>
    }
    <div class="fields">
      @for (f of fields(); track f.label) {
        <div class="field" [class]="'tone-' + f.tone">
          <div class="label"><dn-icon [name]="f.icon" [size]="24" [stroke]="2" />{{ f.label }}</div>
          <div class="value">{{ f.value }}</div>
          <div class="detail">{{ f.detail }}</div>
        </div>
      }
    </div>
  `,
  styles: `
    :host {
      min-height: 0;
      overflow: hidden;
      padding: 32px 36px;
      display: flex;
      flex-direction: column;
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
    .banner {
      display: flex;
      align-items: center;
      gap: 18px;
      padding: 16px 22px;
      border-radius: var(--radius-field);
      border: 1px solid var(--warn);
      background: var(--panel2);
    }
    .banner dn-icon,
    .banner-title {
      color: var(--warn);
    }
    .banner-text {
      flex: 1;
      min-width: 0;
    }
    .banner-title {
      font-size: 26px;
      font-weight: 600;
    }
    .banner-sub {
      font-size: 22px;
      color: var(--muted);
      margin-top: 2px;
    }
    .fields {
      flex: 1;
      min-height: 0;
      display: grid;
      grid-template-columns: repeat(3, minmax(0, 1fr));
      grid-template-rows: repeat(2, minmax(0, 1fr));
      gap: 16px;
    }
    .field {
      box-sizing: border-box;
      min-width: 0;
      border-radius: var(--radius-field);
      background: var(--panel2);
      padding: 14px 20px;
      display: flex;
      flex-direction: column;
      justify-content: center;
      gap: 2px;
    }
    .label {
      display: flex;
      align-items: center;
      gap: 10px;
      font-size: 22px;
      color: var(--muted);
    }
    .value {
      font-size: 28px;
      font-weight: 600;
    }
    .detail {
      font-size: 22px;
      color: var(--muted);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .field dn-icon {
      color: var(--muted);
    }
    .tone-ok dn-icon {
      color: var(--ok);
    }
    .tone-accent dn-icon {
      color: var(--c1);
    }
    .tone-charge dn-icon {
      color: var(--c2);
    }
    .tone-warn dn-icon,
    .tone-warn .value {
      color: var(--warn);
    }
    @container stage (max-width: 1700px) {
      :host {
        padding: 28px;
      }
      .fields {
        grid-template: none / repeat(2, minmax(0, 1fr));
        gap: 14px;
      }
      .field {
        justify-content: flex-start;
      }
      .value {
        font-size: 26px;
      }
      .detail {
        white-space: normal;
      }
    }
  `,
})
export class VehicleCard {
  private readonly clock = inject(Clock);

  readonly vehicle = input<VehicleInfo | null>(null);
  readonly climate = input<ClimateInfo | null>(null);
  readonly odometerKm = input<number | null>(null);
  readonly warnings = input<readonly WarningItem[] | null>(null);

  protected readonly subtitle = computed(() => {
    const v = this.vehicle();
    if (!v) {
      return 'Kein Fahrzeugstatus verfügbar';
    }
    const parts = [v.statusAt ? `Stand ${formatDayTime(v.statusAt, this.clock.now())}` : null, rearSeatText(v.rearSeat)];
    return parts.filter((p) => !!p).join(' · ');
  });

  protected readonly banner = computed(() => {
    const warnings = this.warnings() ?? [];
    const first = warnings[0];
    if (!first) {
      return null;
    }
    const parts = [
      first.category,
      first.severity !== null ? `Schweregrad ${first.severity}` : null,
      first.since ? `seit ${formatDayTime(first.since, this.clock.now())}` : null,
      warnings.length > 1 ? `+${warnings.length - 1} weitere` : null,
    ];
    return { title: first.title, subtitle: parts.filter((p) => !!p).join(' · ') };
  });

  protected readonly fields = computed<Field[]>(() => {
    const v = this.vehicle();
    const c = this.climate();
    const climate = climateText(c);
    const km = this.odometerKm();
    return [
      { icon: v && !v.doors.allLocked ? 'unlock' : 'lock', label: 'Türen', ...(v ? doorsText(v.doors) : NO_DATA) },
      { icon: 'window', label: 'Fenster', ...(v ? windowsText(v.windows) : NO_DATA) },
      { icon: 'hood', label: 'Motorhaube', ...(v ? hoodText(v.hoodOpen) : NO_DATA) },
      { icon: 'bulb', label: 'Licht', ...(v ? lightsText(v.lights) : NO_DATA) },
      c
        ? { icon: 'fan', label: 'Klima', value: c.isOn ? 'An' : 'Aus', detail: climate.detail, tone: climate.tone }
        : { icon: 'fan', label: 'Klima', ...NO_DATA },
      km !== null
        ? { icon: 'gauge', label: 'Kilometer', value: `${formatNumber(km)} km`, detail: 'Gesamtstand', tone: 'muted' }
        : { icon: 'gauge', label: 'Kilometer', ...NO_DATA },
    ];
  });
}
