/** Kachelgröße im 4 × 2-Raster des Startbildschirms (wie `TileSize` im Backend). */
export type TileSize = 'Small1x1' | 'Wide2x1' | 'Large2x2';

/** Eintrag aus `GET /api/plugins` (Zeiten als ISO-8601 in UTC). */
export interface PluginInfo {
  readonly id: string;
  readonly name: string;
  readonly tileSize: TileSize;
  readonly pollIntervalSeconds: number;
  /** Letzter erfolgreicher Abruf („Abgerufen HH:MM“). */
  readonly lastRefresh: string | null;
  /** Letzter Versuch, erfolgreich oder nicht. */
  readonly lastAttempt: string | null;
  /** Fehler des letzten Versuchs; `null`, wenn er geklappt hat. */
  readonly lastError: string | null;
}

/** Belegte Rasterzellen einer Kachel. */
export function tileCells(size: TileSize): number {
  switch (size) {
    case 'Large2x2':
      return 4;
    case 'Wide2x1':
      return 2;
    case 'Small1x1':
      return 1;
  }
}
