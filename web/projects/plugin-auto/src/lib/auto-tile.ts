import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import {
  Chip,
  Clock,
  Icon,
  IconName,
  PluginInfo,
  ProgressBar,
  TileHeader,
  TileMore,
  Tone,
  formatDayTime,
  formatNumber,
  formatTimeOrDay,
} from '@deneb/core';
import { chargingChip, climateText, lockText, notificationsText } from './labels';
import { AutoTileData } from './models';

interface Fact {
  readonly icon: IconName;
  readonly value: string;
  readonly detail: string;
  readonly tone: Tone;
}

/** Kachel 2 × 2 auf dem Startbildschirm: Ladestand, Reichweite, sechs Statusfelder. */
@Component({
  selector: 'dn-auto-tile',
  imports: [Chip, Icon, ProgressBar, TileHeader, TileMore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './auto-tile.html',
  styleUrl: './auto-tile.css',
})
export class AutoTile {
  private readonly clock = inject(Clock);

  readonly info = input.required<PluginInfo>();
  readonly data = input<AutoTileData | null>(null);

  protected readonly chip = computed(() => chargingChip(this.data()?.charging ?? null));

  protected readonly fetched = computed(() => {
    const at = this.info().lastRefresh ?? this.data()?.fetchedAt;
    return at ? `Abgerufen ${formatTimeOrDay(at, this.clock.now())}` : 'Noch nicht abgerufen';
  });

  protected readonly vehicle = computed(() => {
    const at = this.data()?.vehicleReportedAt;
    return at ? `Fahrzeug: ${formatDayTime(at, this.clock.now())}` : null;
  });

  protected readonly failed = computed(() => (this.info().lastError ? 'Abruf fehlgeschlagen' : null));

  protected readonly battery = computed(() => this.data()?.charging?.batteryLevel ?? null);

  protected readonly facts = computed<Fact[]>(() => {
    const d = this.data();
    if (!d) {
      return [];
    }
    const now = this.clock.now();
    const lock = lockText(d.locks);
    const climate = climateText(d.climate);
    const notes = notificationsText(d.notifications);
    return [
      { icon: d.locks?.allLocked === false ? 'unlock' : 'lock', ...lock },
      { icon: 'thermometer', ...climate },
      this.warningFact(d),
      d.parkedSince
        ? { icon: 'pin', value: 'Geparkt', detail: `seit ${formatDayTime(d.parkedSince, now)}`, tone: 'accent' }
        : { icon: 'pin', value: 'Standort', detail: 'keine Daten', tone: 'muted' },
      d.odometerKm !== null
        ? { icon: 'gauge', value: `${formatNumber(d.odometerKm)} km`, detail: 'Kilometerstand', tone: 'muted' }
        : { icon: 'gauge', value: 'Kilometer', detail: 'keine Daten', tone: 'muted' },
      { icon: 'bell', ...notes },
    ];
  });

  private warningFact(d: AutoTileData): Fact {
    const w = d.warnings;
    if (!w) {
      return { icon: 'warning', value: 'Hinweise', detail: 'keine Daten', tone: 'muted' };
    }
    if (w.count === 0) {
      return { icon: 'warning', value: 'Keine Hinweise', detail: 'alles in Ordnung', tone: 'ok' };
    }
    return {
      icon: 'warning',
      value: w.count === 1 ? '1 Hinweis' : `${w.count} Hinweise`,
      detail: w.firstShortTitle ?? '',
      tone: 'warn',
    };
  }
}
