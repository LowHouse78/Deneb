import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Chip, DashboardPluginUi, DetailHeader, PluginInfo, TileHeader, TileMore } from '@deneb/core';

/*
 * Gerüst: Das Backend liefert noch keine Daten (Datenquelle N.I.N.A./StarMessenger ist offen).
 * Sobald es Daten gibt, Kachel nach docs/design/mockups/Main.dc.html und Detail im StarMessenger-Design umsetzen.
 */

@Component({
  selector: 'dn-astro-tile',
  imports: [Chip, TileHeader, TileMore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dn-tile-header icon="star" [title]="info().name">
      StarMessenger · N.I.N.A.
      <dn-chip tone="muted">Nicht verbunden</dn-chip>
    </dn-tile-header>
    <div class="body">Die Datenquelle für Astrosessions wird noch angebunden.</div>
    <dn-tile-more />
  `,
  styles: `
    :host {
      flex: 1;
      min-height: 0;
      display: flex;
      flex-direction: column;
      gap: 28px;
    }
    .body {
      flex: 1;
      font-size: 24px;
      color: var(--muted);
    }
  `,
})
export class AstroTile {
  readonly info = input.required<PluginInfo>();
  readonly data = input<unknown>(null);
}

@Component({
  selector: 'dn-astro-detail',
  imports: [DetailHeader],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dn-detail-header [info]="info()">StarMessenger · N.I.N.A.</dn-detail-header>
    <div class="card empty">Noch keine Daten – die Anbindung an N.I.N.A. bzw. StarMessenger folgt.</div>
  `,
  styles: `
    :host {
      flex: 1;
      min-height: 0;
      display: flex;
      flex-direction: column;
      gap: 32px;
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
export class AstroDetail {
  readonly info = input.required<PluginInfo>();
  readonly data = input<unknown>(null);
}

/** Oberfläche des Backend-Plugins „astro“. */
export const ASTRO_PLUGIN: DashboardPluginUi = {
  id: 'astro',
  icon: 'star',
  tile: AstroTile,
  detail: AstroDetail,
};
