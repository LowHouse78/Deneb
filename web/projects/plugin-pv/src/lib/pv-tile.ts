import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Chip, Clock, Icon, IconName, PluginInfo, TileHeader, TileMore, Tone, formatTimeOrDay } from '@deneb/core';
import { batteryState, carPresent, energyText, gridState, power, powerText, socText, vehicleState } from './labels';
import { PvTileData, PvVehicleSummary } from './models';

interface Fact {
  readonly icon: IconName;
  readonly value: string;
  readonly detail: string;
  readonly tone: Tone;
}

/** Kachel 2 × 1 auf dem Startbildschirm: PV-Leistung groß, daneben Haus, Auto (nur angesteckt), Netz und Akku. */
@Component({
  selector: 'dn-pv-tile',
  imports: [Chip, Icon, TileHeader, TileMore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './pv-tile.html',
  styleUrl: './pv-tile.css',
})
export class PvTile {
  private readonly clock = inject(Clock);

  readonly info = input.required<PluginInfo>();
  readonly data = input<PvTileData | null>(null);

  protected readonly subtitle = computed(() => {
    const at = this.info().lastRefresh ?? this.data()?.fetchedAt;
    const parts = [at ? `Abgerufen ${formatTimeOrDay(at, this.clock.now())}` : 'Noch nicht abgerufen'];
    const today = this.data()?.energyTodayWh ?? null;
    if (today !== null) {
      parts.push(`heute ${energyText(today)}`);
    }
    return parts.join(' · ');
  });

  protected readonly problem = computed(() => {
    const d = this.data();
    if (this.info().lastError) {
      return 'Abruf fehlgeschlagen';
    }
    if (d && d.systemsReachable < d.systemCount) {
      const missing = d.systemCount - d.systemsReachable;
      return missing === 1 ? '1 Anlage nicht erreichbar' : `${missing} Anlagen nicht erreichbar`;
    }
    return null;
  });

  protected readonly chip = computed(() => gridState(this.data()?.now.gridW ?? null));

  protected readonly pv = computed(() => {
    const w = this.data()?.now.pvW ?? null;
    return w === null ? { value: '–', unit: '' } : power(w);
  });

  protected readonly facts = computed<Fact[]>(() => {
    const now = this.data()?.now;
    if (!now) {
      return [];
    }
    const grid = gridState(now.gridW);
    const battery = batteryState(now.batteryW);
    const facts: Fact[] = [
      {
        icon: 'house',
        value: powerText(now.homeW),
        detail: now.complete ? 'Hausverbrauch' : 'Hausverbrauch (unvollständig)',
        tone: now.complete ? 'accent' : 'warn',
      },
    ];
    const car = vehicleFact(this.data()?.vehicle ?? null);
    if (car) {
      facts.push(car);
    }
    facts.push(
      {
        icon: 'pylon',
        value: powerText(now.gridW),
        detail: grid.label === 'Netz unbekannt' ? 'Netz' : grid.label,
        tone: grid.tone,
      },
    );
    if (now.batterySoc !== null || now.batteryW !== null) {
      facts.push({
        icon: 'battery',
        value: socText(now.batterySoc),
        detail: battery.label === 'Akku unbekannt' ? 'Akku' : `Akku ${battery.label.toLowerCase()}`,
        tone: battery.tone,
      });
    }
    return facts;
  });
}

/** Auto an der Wallbox: beim Laden die Leistung, sonst das seit dem Anstecken Geladene. Ohne Auto keine Zeile. */
function vehicleFact(vehicle: PvVehicleSummary | null): Fact | null {
  if (!vehicle || !carPresent(vehicle.state)) {
    return null;
  }
  const tone = vehicleState(vehicle.state).tone;
  switch (vehicle.state) {
    case 'Charging':
      return { icon: 'car', value: powerText(vehicle.powerW), detail: 'Auto lädt', tone };
    case 'Error':
      return { icon: 'car', value: 'Fehler', detail: 'Wallbox', tone };
    default:
      return {
        icon: 'car',
        value: energyText(vehicle.sessionWh),
        detail: vehicle.state === 'Complete' ? 'Auto geladen' : 'Auto angesteckt',
        tone,
      };
  }
}
