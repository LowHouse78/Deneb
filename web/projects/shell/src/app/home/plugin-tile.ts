import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DASHBOARD_PLUGINS, DashboardStore, PluginInfo, TileHeader, TileMore } from '@deneb/core';

/** Eine Kachel im Raster: Link auf die Detailansicht, darin die Kachel-Komponente des Plugins. */
@Component({
  selector: 'dn-plugin-tile',
  imports: [NgComponentOutlet, RouterLink, TileHeader, TileMore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': '"size-" + info().tileSize',
  },
  template: `
    <a class="tile" [routerLink]="['/plugin', info().id]" [attr.aria-label]="info().name + ' – Details öffnen'">
      @if (ui(); as ui) {
        <ng-container *ngComponentOutlet="ui.tile; inputs: inputs()" />
      } @else {
        <dn-tile-header icon="plug" [title]="info().name">Keine Kachel für dieses Plugin installiert</dn-tile-header>
        <div class="spacer"></div>
        <dn-tile-more />
      }
    </a>
  `,
  styles: `
    :host {
      display: block;
      min-width: 0;
      min-height: 0;
    }
    :host(.size-Large2x2) {
      grid-column: span 2;
      grid-row: span 2;
    }
    :host(.size-Wide2x1) {
      grid-column: span 2;
    }
    .tile {
      box-sizing: border-box;
      height: 100%;
      background: var(--panel);
      border: 1px solid var(--line);
      border-radius: var(--radius-card);
      padding: 40px 44px;
      display: flex;
      flex-direction: column;
      gap: 28px;
      color: var(--text);
      text-decoration: none;
      overflow: hidden;
    }
    .tile:active {
      border-color: var(--c1);
    }
    .spacer {
      flex: 1;
    }
    /* Kompakt: jede Kachel gleich breit und so hoch wie ihr Inhalt */
    @container stage (max-width: 1700px) {
      :host(.size-Large2x2),
      :host(.size-Wide2x1) {
        grid-column: auto;
        grid-row: auto;
      }
      .tile {
        padding: 28px;
      }
    }
  `,
})
export class PluginTile {
  private readonly store = inject(DashboardStore);
  private readonly plugins = inject(DASHBOARD_PLUGINS);

  readonly info = input.required<PluginInfo>();

  protected readonly ui = computed(() => this.plugins.find((p) => p.id === this.info().id));
  protected readonly inputs = computed(() => ({ info: this.info(), data: this.store.tile(this.info().id) }));
}
