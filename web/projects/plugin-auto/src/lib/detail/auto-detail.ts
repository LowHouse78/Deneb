import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Clock, DetailHeader, PluginInfo, formatDayTime } from '@deneb/core';
import { AutoDetailData } from '../models';
import { ChargeCard } from './charge-card';
import { HistoryCard } from './history-card';
import { LocationCard } from './location-card';
import { MileageCard } from './mileage-card';
import { RangeCard } from './range-card';
import { VehicleCard } from './vehicle-card';

/** Detailansicht Auto: Ladestand | Reichweite | Standort, darunter Fahrzeug | Laufleistung (falls konfiguriert) | Verlauf. */
@Component({
  selector: 'dn-auto-detail',
  imports: [DetailHeader, ChargeCard, RangeCard, LocationCard, VehicleCard, MileageCard, HistoryCard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dn-detail-header [info]="info()">
      @if (data()?.vinSuffix; as vin) {
        VIN …{{ vin }} ·
      }
      <span class="age">{{ vehicleAge() }}</span>
      @if (sourceProblems(); as problems) {
        · <span class="warn">{{ problems }}</span>
      }
    </dn-detail-header>

    @if (data(); as d) {
      <div class="row top">
        <dn-auto-charge-card [charging]="d.charging" />
        <dn-auto-range-card [range]="d.range" />
        <dn-auto-location-card [location]="d.location" />
      </div>
      <div class="row bottom" [class.with-mileage]="d.mileage">
        <dn-auto-vehicle-card
          [vehicle]="d.vehicle"
          [climate]="d.climate"
          [odometerKm]="d.odometerKm"
          [warnings]="d.warnings"
        />
        @if (d.mileage; as mileage) {
          <dn-auto-mileage-card [mileage]="mileage" />
        }
        <dn-auto-history-card
          [notifications]="d.notifications"
          [summary]="d.notificationSummary"
          [service]="d.serviceHistory"
        />
      </div>
    } @else {
      <div class="empty">
        @if (info().lastError) {
          <span class="warn">Keine Fahrzeugdaten – {{ info().lastError }}</span>
        } @else {
          Warte auf die ersten Fahrzeugdaten …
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
    .age {
      color: var(--c2);
    }
    .warn {
      color: var(--warn);
    }
    .row {
      display: grid;
      gap: var(--gap-panels);
    }
    .top {
      height: 440px;
      flex: none;
      grid-template-columns: 1fr 1fr 1.3fr;
    }
    .bottom {
      flex: 1;
      min-height: 0;
      grid-template-columns: 1fr 1.1fr;
      grid-template-rows: minmax(0, 1fr);
    }
    .bottom.with-mileage {
      /* Fahrzeug: breit genug für die drei Felder je Zeile; der Verlauf nimmt den Rest */
      grid-template-columns: 810px 350px minmax(0, 1fr);
    }
    .empty {
      flex: 1;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: var(--fs-title);
      color: var(--muted);
    }
    /* Kompakt: Karten so hoch wie ihr Inhalt, zu zweit nebeneinander, auf dem Handy untereinander */
    @container stage (max-width: 1700px) {
      :host {
        flex: none;
        gap: 24px;
      }
      .top,
      .bottom,
      .bottom.with-mileage {
        height: auto;
        flex: none;
        grid-template: none / repeat(2, minmax(0, 1fr));
      }
      dn-auto-location-card,
      dn-auto-history-card {
        grid-column: 1 / -1;
      }
      .empty {
        padding: 80px 0;
        text-align: center;
      }
    }
    @container stage (max-width: 1200px) {
      .top,
      .bottom,
      .bottom.with-mileage {
        grid-template-columns: minmax(0, 1fr);
      }
    }
  `,
})
export class AutoDetail {
  private readonly clock = inject(Clock);

  readonly info = input.required<PluginInfo>();
  readonly data = input<AutoDetailData | null>(null);

  protected readonly vehicleAge = computed(() => {
    const at = this.data()?.vehicleReportedAt;
    return at ? `Fahrzeug meldete zuletzt ${formatDayTime(at, this.clock.now())}` : 'Noch keine Meldung vom Fahrzeug';
  });

  /** Endpunkte, deren letzter Abruf fehlschlug (Daten dort ggf. veraltet). */
  protected readonly sourceProblems = computed(() => {
    const failed = (this.data()?.sources ?? []).filter((s) => s.lastError).length;
    if (failed === 0) {
      return null;
    }
    return failed === 1 ? '1 Quelle nicht erreichbar' : `${failed} Quellen nicht erreichbar`;
  });
}
