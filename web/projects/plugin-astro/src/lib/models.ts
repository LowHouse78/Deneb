/*
 * Daten aus GET /api/plugins/astro/tile bzw. /detail (Typen im Backend: src/Deneb.Plugins.Astro/Model/AstroViewModels.cs,
 * Beispiele: docs/api/astro-*.json). Zeiten ISO-8601 in UTC.
 */

/** Woher die Daten kommen; `None` = Datenquelle ausgeschaltet. */
export type AstroSourceKind = 'None' | 'Demo' | 'StarMessenger';

/** Grenzwerte aus den StarMessenger-Bedingungen (`null` = keine Bedingung für diesen Wert). */
export interface AstroThresholds {
  readonly hfrMax: number | null;
  readonly rmsMax: number | null;
  readonly starsMin: number | null;
}

/** Bilder desselben Ziels ohne Lücke von mehr als 4 Stunden, auch über Mitternacht (die Grenzen setzt das Backend). */
export interface AstroSessionInfo {
  /** Kennung für `/api/plugins/astro/detail/{id}`. */
  readonly id: string;
  readonly target: string | null;
  /** Es kommen noch Bilder. */
  readonly isLive: boolean;
  readonly frameCount: number;
  readonly integrationSeconds: number;
  readonly filters: readonly string[];
  readonly firstExposureStart: string;
  readonly lastExposureEnd: string;
}

/** Kurzform eines Bildes (Kachel, Vergleich). RMS in ″, Himmelsqualität in mag/″². */
export interface AstroFrameSummary {
  readonly exposureStart: string;
  readonly exposureEnd: string;
  readonly filter: string | null;
  readonly hfr: number | null;
  readonly stars: number | null;
  readonly rmsTotal: number | null;
  readonly rmsRa: number | null;
  readonly rmsDec: number | null;
  readonly skyQuality: number | null;
}

/** Alle Werte eines gespeicherten Bildes – dieselben, aus denen die StarMessage gebaut wird. */
export interface AstroFrame extends AstroFrameSummary {
  readonly id: number;
  /** Belichtungszeit in s. */
  readonly duration: number | null;
  readonly mean: number | null;
  readonly median: number | null;
  readonly min: number | null;
  readonly max: number | null;
  readonly stdDev: number | null;
  readonly mad: number | null;
  /** °C */
  readonly temperature: number | null;
  readonly bortle: number | null;
  readonly focuserPosition: number | null;
  /** Grad */
  readonly rotatorPosition: number | null;
  readonly rotatorMechPosition: number | null;
}

export interface AstroMessageCondition {
  /** Name aus den StarMessenger-Einstellungen: `RMSTotal`, `HFR`, `Stars` … */
  readonly parameter: string;
  /** `<`, `>`, `=`, `≠` */
  readonly operator: string;
  /** Schwelle in invarianter Kultur (`"1.0"`). */
  readonly value: string;
  readonly actual: string | null;
  readonly consecutiveCount: number;
}

export interface AstroStarMessage {
  readonly sentAt: string;
  readonly frameId: number | null;
  /** `exposures`, `condition`, `instruction` */
  readonly triggerKind: string;
  readonly title: string;
  readonly detail: string | null;
  /** `pushover`, `ntfy`, `email` */
  readonly channels: readonly string[];
  readonly success: boolean;
  readonly conditions: readonly AstroMessageCondition[];
}

export interface AstroTileData {
  readonly source: AstroSourceKind;
  readonly fetchedAt: string | null;
  readonly session: AstroSessionInfo | null;
  /** Direkt vorige Session, auch mit anderem Ziel. */
  readonly compare: AstroSessionInfo | null;
  readonly thresholds: AstroThresholds;
  readonly frames: readonly AstroFrameSummary[];
}

export interface AstroDetailData {
  readonly source: AstroSourceKind;
  readonly fetchedAt: string | null;
  /** Alle Sessions zum Blättern, älteste zuerst. */
  readonly sessions: readonly AstroSessionInfo[];
  readonly session: AstroSessionInfo | null;
  /** Direkt vorige Session, auch mit anderem Ziel. */
  readonly compare: AstroSessionInfo | null;
  readonly thresholds: AstroThresholds;
  readonly frames: readonly AstroFrame[];
  readonly messages: readonly AstroStarMessage[];
  readonly compareFrames: readonly AstroFrameSummary[];
  /** Vorschau des letzten Bildes als `data:`-URL. */
  readonly previewDataUrl: string | null;
}

export type RangeKey = '1h' | '3h' | 'all';

export type PanelKey = 'guiding' | 'current' | 'quality' | 'focus' | 'sky' | 'filter' | 'stats' | 'rotator' | 'log';

export type ChannelKey = 'pushover' | 'ntfy' | 'email';

export const RANGES: readonly { readonly key: RangeKey; readonly label: string }[] = [
  { key: '1h', label: '1 h' },
  { key: '3h', label: '3 h' },
  { key: 'all', label: 'Ganze Session' },
];

export const CHANNELS: readonly { readonly key: ChannelKey; readonly label: string }[] = [
  { key: 'pushover', label: 'Pushover' },
  { key: 'ntfy', label: 'ntfy' },
  { key: 'email', label: 'E-Mail' },
];

/** Bereiche der Detailansicht (Einstellungen → Angezeigte Werte). */
export const PANELS: readonly { readonly key: PanelKey; readonly label: string; readonly values: string }[] = [
  { key: 'guiding', label: 'Guiding', values: 'RMS Total · RA · Dec' },
  { key: 'current', label: 'Aktuelle StarMessage', values: 'Vorschau · alle Werte des letzten Bildes' },
  { key: 'quality', label: 'Bildqualität', values: 'HFR · Sterne' },
  { key: 'focus', label: 'Fokus & Temperatur', values: 'Fokusposition · Temperatur' },
  { key: 'sky', label: 'Himmelsqualität', values: 'Himmelsqualität · Bortle' },
  { key: 'filter', label: 'Filter & Integration', values: 'Filter · Belichtungszeit' },
  { key: 'stats', label: 'Bildstatistik', values: 'Mittelwert · Median · Std.-Abw.' },
  { key: 'rotator', label: 'Rotator', values: 'Rotorposition · mech. Position' },
  { key: 'log', label: 'StarMessage-Verlauf', values: 'gesendete Nachrichten' },
];
