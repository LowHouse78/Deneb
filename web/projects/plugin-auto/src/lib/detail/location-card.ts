import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Chip, Clock, Icon, formatCoordinates, formatDayTime } from '@deneb/core';
import { parkingLabel } from '../labels';
import { ParkingLocation } from '../models';

/**
 * Standort mit schematischer Karte (keine echten Kartendaten; offener Punkt: Offline-Kacheln/OSM).
 */
@Component({
  selector: 'dn-auto-location-card',
  imports: [Chip, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <div class="head">
      <h2>Standort</h2>
      @if (location()) {
        <dn-chip size="sm" tone="accent" [dot]="false">
          <dn-icon name="parking" [size]="20" [stroke]="2" />
          {{ label() }}
        </dn-chip>
      }
    </div>
    <div class="map">
      <svg viewBox="0 0 620 230" preserveAspectRatio="xMidYMid slice" role="img" aria-label="Schematischer Kartenausschnitt">
        <rect x="30" y="20" width="160" height="70" rx="6" class="block" />
        <rect x="400" y="140" width="190" height="80" rx="6" class="block" />
        <rect x="30" y="145" width="150" height="70" rx="6" class="block" />
        <rect x="400" y="15" width="180" height="80" rx="6" class="block" />
        <path d="M-10 118 C 160 110, 260 128, 640 112" class="road" stroke-width="22" />
        <path d="M318 -10 C 312 70, 326 160, 308 250" class="road" stroke-width="14" />
        <path d="M240 118 L 258 160 L 280 160" class="road" stroke-width="8" />
      </svg>
      @if (location()) {
        <div class="pin-anchor">
          <svg width="56" height="68" viewBox="0 0 28 34" aria-hidden="true" class="pin">
            <path d="M14 1C7 1 2 6 2 12.5 2 21 14 33 14 33s12-12 12-20.5C26 6 21 1 14 1z" />
            <circle cx="14" cy="12.5" r="4.5" class="hole" />
          </svg>
        </div>
      } @else {
        <div class="none">Kein Standort bekannt</div>
      }
    </div>
    @if (location()) {
      <div class="foot">
        <span class="since">{{ since() }}</span>
        <span class="coords">{{ coordinates() }}</span>
      </div>
    }
  `,
  styles: `
    :host {
      padding: 32px 36px;
      display: flex;
      flex-direction: column;
      gap: 18px;
    }
    .head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
      min-height: 48px;
    }
    h2 {
      margin: 0;
      font-size: 26px;
      font-weight: 500;
      color: var(--muted);
    }
    dn-chip dn-icon {
      color: var(--c1);
    }
    .map {
      position: relative;
      flex: 1;
      min-height: 0;
      border-radius: var(--radius-field);
      overflow: hidden;
      background: var(--panel2);
      border: 1px solid var(--line);
    }
    .map > svg {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
    }
    .block {
      fill: var(--grid);
    }
    .road {
      fill: none;
      stroke: var(--line);
    }
    .pin-anchor {
      position: absolute;
      left: 50%;
      top: 52%;
      width: 0;
      height: 0;
    }
    .pin {
      position: absolute;
      left: -28px;
      top: -64px;
      fill: var(--c1);
    }
    .pin .hole {
      fill: var(--panel2);
    }
    .none {
      position: absolute;
      inset: 0;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: 24px;
      color: var(--muted);
    }
    .foot {
      display: flex;
      align-items: baseline;
      justify-content: space-between;
      gap: 16px;
    }
    .since {
      font-size: 26px;
      font-weight: 600;
    }
    .coords {
      font-size: 22px;
      color: var(--muted);
    }
    @container stage (max-width: 1700px) {
      :host {
        padding: 28px;
      }
      .map {
        flex: none;
        height: 260px;
      }
      .foot {
        flex-wrap: wrap;
        gap: 4px 16px;
      }
    }
  `,
})
export class LocationCard {
  private readonly clock = inject(Clock);

  readonly location = input<ParkingLocation | null>(null);

  protected readonly label = computed(() => parkingLabel(this.location()?.rawLabel ?? null));
  protected readonly since = computed(() => {
    const since = this.location()?.since;
    return since ? `seit ${formatDayTime(since, this.clock.now())}` : 'Zeitpunkt unbekannt';
  });
  protected readonly coordinates = computed(() => {
    const loc = this.location();
    return loc ? formatCoordinates(loc.latitude, loc.longitude) : '';
  });
}
