import { Injectable, signal } from '@angular/core';
import { PluginInfo, TileSize } from '@deneb/core';

/** Raster einer Seite des Startbildschirms. */
export const GRID_COLUMNS = 4;
export const GRID_ROWS = 2;

const SPANS: Record<TileSize, readonly [columns: number, rows: number]> = {
  Small1x1: [1, 1],
  Wide2x1: [2, 1],
  Large2x2: [2, 2],
};

export interface HomePage {
  readonly plugins: readonly PluginInfo[];
  /** Platz für „Plugin hinzufügen“ (2 × 1); nur auf der letzten Seite. */
  readonly placeholder: boolean;
}

/** Belegung einer Seite; sucht wie `grid-auto-flow: dense` zeilenweise den ersten freien Platz. */
class Occupancy {
  private readonly cells = Array.from({ length: GRID_ROWS }, () => new Array<boolean>(GRID_COLUMNS).fill(false));

  place(size: TileSize): boolean {
    const [columns, rows] = SPANS[size];
    for (let row = 0; row + rows <= GRID_ROWS; row++) {
      for (let column = 0; column + columns <= GRID_COLUMNS; column++) {
        const area = this.cells.slice(row, row + rows);
        if (area.every((line) => line.slice(column, column + columns).every((used) => !used))) {
          area.forEach((line) => line.fill(true, column, column + columns));
          return true;
        }
      }
    }
    return false;
  }
}

/**
 * Verteilt die Kacheln in der Reihenfolge des Backends auf Seiten: Passt eine nicht mehr, beginnt mit ihr die nächste
 * Seite. Spätere Kacheln füllen keine Lücken früherer Seiten, die Reihenfolge bleibt also beim Wischen erhalten.
 */
export function layoutPages(plugins: readonly PluginInfo[]): HomePage[] {
  let page: PluginInfo[] = [];
  let occupancy = new Occupancy();
  const pages = [page];
  for (const plugin of plugins) {
    if (!occupancy.place(plugin.tileSize)) {
      page = [];
      pages.push(page);
      occupancy = new Occupancy();
      occupancy.place(plugin.tileSize);
    }
    page.push(plugin);
  }
  const placeholder = occupancy.place('Wide2x1');
  return pages.map((entries, i) => ({ plugins: entries, placeholder: placeholder && i === pages.length - 1 }));
}

/** Gewählte Seite; bleibt stehen, auch nach dem Rückweg aus einer Detailansicht (je Gerät, bis zum Neuladen). */
@Injectable({ providedIn: 'root' })
export class HomePager {
  readonly page = signal(0);
  /** Kompaktes Layout: Scrollposition der Übersicht. */
  scrollTop = 0;
}
