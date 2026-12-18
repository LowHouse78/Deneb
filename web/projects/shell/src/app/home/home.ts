import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Chip, Clock, DashboardStore, Icon, NightToggle, formatLongDate, formatTime, tileCells } from '@deneb/core';
import { ConnectionStatus } from '../connection-status';
import { PluginTile } from './plugin-tile';

/** Rasterzellen des Startbildschirms (4 × 2). */
const GRID_CELLS = 8;

@Component({
  selector: 'dn-home',
  imports: [Chip, Icon, NightToggle, PluginTile, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './home.html',
  styleUrl: './home.css',
})
export class Home {
  private readonly clock = inject(Clock);
  protected readonly store = inject(DashboardStore);
  protected readonly connection = inject(ConnectionStatus);

  protected readonly time = computed(() => formatTime(this.clock.now()));
  protected readonly date = computed(() => formatLongDate(this.clock.now()));
  protected readonly activeLabel = computed(() => {
    const n = this.store.plugins().length;
    return n === 1 ? '1 Plugin aktiv' : `${n} Plugins aktiv`;
  });
  /** Freie Zellen nach allen Kacheln; ab 2 erscheint der Platzhalter „Plugin hinzufügen“. */
  protected readonly freeCells = computed(
    () => GRID_CELLS - this.store.plugins().reduce((sum, p) => sum + tileCells(p.tileSize), 0),
  );
}
