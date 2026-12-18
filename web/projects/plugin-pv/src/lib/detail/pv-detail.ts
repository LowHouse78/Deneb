import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Clock, DetailHeader, PluginInfo, formatDayTime } from '@deneb/core';
import { StateText, energyText, gridState, percentText, powerText } from '../labels';
import { PvDetailData } from '../models';
import { BatteryCard } from './battery-card';
import { DayCard, recordedSpan } from './day-card';
import { CardLine, PowerCard } from './power-card';
import { SystemsCard } from './systems-card';

/** Detailansicht PV: Erzeugung | Haus | Netz | Akku, darunter Tagesverlauf | Anlagen. */
@Component({
  selector: 'dn-pv-detail',
  imports: [DetailHeader, PowerCard, BatteryCard, DayCard, SystemsCard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dn-detail-header [info]="info()">
      {{ subtitle() }}
      @if (problems(); as problems) {
        · <span class="warn">{{ problems }}</span>
      }
    </dn-detail-header>

    @if (data(); as d) {
      <div class="row top">
        <dn-pv-power-card heading="Erzeugung" icon="sun" tone="charge" [watts]="d.now.pvW" [lines]="pvLines()" />
        <dn-pv-power-card
          heading="Hausverbrauch"
          icon="house"
          tone="accent"
          [watts]="d.now.loadW"
          [chip]="homeChip()"
          [lines]="homeLines()"
        />
        <dn-pv-power-card heading="Netz" icon="pylon" [watts]="d.now.gridW" [chip]="gridChip()" [lines]="gridLines()" />
        <dn-pv-battery-card [battery]="d.battery" />
      </div>
      <div class="row bottom">
        <dn-pv-day-card [today]="d.today" />
        <dn-pv-systems-card [systems]="d.systems" [energy]="d.energy" />
      </div>
    } @else {
      <div class="empty">
        @if (info().lastError) {
          <span class="warn">Keine PV-Daten – {{ info().lastError }}</span>
        } @else {
          Warte auf die ersten Messwerte …
        }
      </div>
    }
  `,
  styles: `
    :host {
      flex: 1;
      min-height: 0;
      display: flex;
      flex-direction: column;
      gap: 32px;
    }
    .warn {
      color: var(--warn);
    }
    .row {
      display: grid;
      gap: var(--gap-panels);
    }
    .top {
      height: 400px;
      flex: none;
      grid-template-columns: repeat(4, minmax(0, 1fr));
    }
    .bottom {
      flex: 1;
      min-height: 0;
      grid-template-columns: minmax(0, 1.75fr) minmax(0, 1fr);
      grid-template-rows: minmax(0, 1fr);
    }
    .empty {
      flex: 1;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: var(--fs-title);
      color: var(--muted);
    }
  `,
})
export class PvDetail {
  private readonly clock = inject(Clock);

  readonly info = input.required<PluginInfo>();
  readonly data = input<PvDetailData | null>(null);

  protected readonly subtitle = computed(() => {
    const d = this.data();
    if (!d) {
      return 'Fronius Solar API';
    }
    const count = d.systems.length === 1 ? '1 Anlage' : `${d.systems.length} Anlagen`;
    const at = d.now.measuredAt;
    return at ? `${count} · Messwerte von ${formatDayTime(at, this.clock.now())}` : `${count} · keine aktuellen Messwerte`;
  });

  /** Nicht erreichbare Anlagen und fehlgeschlagene Abrufe (Werte dort fehlen oder sind veraltet). */
  protected readonly problems = computed(() => {
    const d = this.data();
    if (!d) {
      return null;
    }
    const offline = d.systems.filter((s) => !s.reachable).map((s) => s.name);
    if (offline.length) {
      return `${offline.join(', ')} nicht erreichbar`;
    }
    const failed = d.sources.filter((s) => s.lastError).length;
    if (failed) {
      return failed === 1 ? '1 Abruf fehlgeschlagen' : `${failed} Abrufe fehlgeschlagen`;
    }
    return null;
  });

  protected readonly pvLines = computed<CardLine[]>(() => {
    const d = this.data();
    if (!d) {
      return [];
    }
    const lines: CardLine[] = [{ label: 'Heute erzeugt', value: energyText(d.energy.todayWh) }];
    for (const s of d.systems) {
      lines.push(
        s.reachable
          ? { label: s.name, value: powerText(s.pvW) }
          : { label: s.name, value: 'nicht erreichbar', tone: 'warn' },
      );
    }
    return lines;
  });

  protected readonly homeLines = computed<CardLine[]>(() => {
    const now = this.data()?.now;
    if (!now) {
      return [];
    }
    return [
      { label: 'Autarkie jetzt', value: percentText(now.autarkyPercent) },
      { label: 'Eigenverbrauch jetzt', value: percentText(now.selfConsumptionPercent) },
    ];
  });

  protected readonly homeChip = computed<StateText | null>(() =>
    this.data()?.now.complete === false ? { label: 'Unvollständig', tone: 'warn' } : null,
  );

  protected readonly gridChip = computed(() => gridState(this.data()?.now.gridW ?? null));

  protected readonly gridLines = computed<CardLine[]>(() => {
    const today = this.data()?.today;
    if (!today) {
      return [];
    }
    return [
      { label: 'Bezug', value: energyText(today.importWh) },
      { label: 'Einspeisung', value: energyText(today.exportWh) },
      { label: 'Zeitraum', value: recordedSpan(today) ?? 'heute' },
    ];
  });
}
