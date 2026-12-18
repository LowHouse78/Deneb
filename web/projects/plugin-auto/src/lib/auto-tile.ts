import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import {
  Chip,
  Clock,
  PluginInfo,
  ProgressBar,
  TileHeader,
  TileMore,
  dayKey,
  formatDate,
  formatDayTime,
  formatTimeOrDay,
} from '@deneb/core';
import { chargingChip, mileageRows, mileageSubtitle } from './labels';
import { MileagePeriodView } from './mileage-period';
import { AutoTileData } from './models';

/** Kachel 2 × 2 auf dem Startbildschirm: Ladestand, Reichweite und Laufleistung (Vertragsjahr und -monat). */
@Component({
  selector: 'dn-auto-tile',
  imports: [Chip, MileagePeriodView, ProgressBar, TileHeader, TileMore],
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

  /** Laufleistung; null = nicht konfiguriert (Abschnitt entfällt). */
  protected readonly mileage = computed(() => {
    const m = this.data()?.mileage;
    if (!m) {
      return null;
    }
    return {
      subtitle: mileageSubtitle(m),
      startsOn: dayKey(this.clock.now()) < m.startDate ? formatDate(m.startDate) : null,
      rows: mileageRows(m),
    };
  });
}
