import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, Type, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  Clock,
  DASHBOARD_PLUGINS,
  DashboardStore,
  Icon,
  IconName,
  NightToggle,
  PluginInfo,
  TileSize,
  formatInterval,
  formatTimeOrDay,
} from '@deneb/core';
import { GeneralSettings } from './general-settings';

/** `/settings/general`; als Plugin-Id daher nicht verwenden. */
const GENERAL_ID = 'general';

interface Entry {
  readonly info: PluginInfo;
  readonly icon: IconName;
  /** Einstellungen-Komponente des Plugins; `undefined` = noch keine. */
  readonly settings: Type<unknown> | undefined;
}

const TILE_SIZES: Record<TileSize, string> = { Large2x2: '2 × 2', Wide2x1: '2 × 1', Small1x1: '1 × 1' };

/**
 * `/settings` und `/settings/:id`: links „Allgemein“ und die aktiven Plugins (Reihenfolge des Backends), rechts die
 * Konfiguration dazu – bei Plugins der Status aus `/api/plugins` und darunter die Einstellungen-Komponente, die das Plugin
 * registriert (`DashboardPluginUi.settings`). Ohne `id` ist „Allgemein“ gewählt.
 */
@Component({
  selector: 'dn-settings-page',
  imports: [GeneralSettings, NgComponentOutlet, RouterLink, Icon, NightToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './settings-page.html',
  styleUrl: './settings-page.css',
})
export class SettingsPage {
  private readonly plugins = inject(DASHBOARD_PLUGINS);
  private readonly clock = inject(Clock);
  protected readonly store = inject(DashboardStore);

  /** Aus der Route (`withComponentInputBinding`); fehlt bei `/settings`. */
  readonly id = input<string>();

  protected readonly entries = computed<Entry[]>(() =>
    this.store.plugins().map((info) => {
      const ui = this.plugins.find((p) => p.id === info.id);
      return { info, icon: ui?.icon ?? 'plug', settings: ui?.settings };
    }),
  );

  protected readonly generalId = GENERAL_ID;
  protected readonly isGeneral = computed(() => (this.id() ?? GENERAL_ID) === GENERAL_ID);
  protected readonly selected = computed(() => this.entries().find((e) => e.info.id === this.id()));
  protected readonly selectedId = computed(() => this.selected()?.info.id);

  /** Status des gewählten Plugins (aus dem Host, für alle Plugins gleich). */
  protected readonly facts = computed(() => {
    const info = this.selected()?.info;
    if (!info) {
      return [];
    }
    const now = this.clock.now();
    return [
      { label: 'Kachel', value: TILE_SIZES[info.tileSize] ?? info.tileSize, warn: false },
      { label: 'Abruf', value: `alle ${formatInterval(info.pollIntervalSeconds)}`, warn: false },
      info.lastError
        ? {
            label: 'Letzter Abruf',
            value: info.lastAttempt ? `fehlgeschlagen ${formatTimeOrDay(info.lastAttempt, now)}` : 'fehlgeschlagen',
            warn: true,
          }
        : {
            label: 'Letzter Abruf',
            value: info.lastRefresh ? formatTimeOrDay(info.lastRefresh, now) : 'noch keiner',
            warn: false,
          },
    ];
  });
}
