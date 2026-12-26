import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { PluginPreferences } from '@deneb/core';
import { AstroThresholds, ChannelKey, CHANNELS, PanelKey, PANELS, RangeKey, RANGES } from './models';

/**
 * Grenzwert in den Einstellungen: `null` = aus den StarMessenger-Bedingungen übernehmen, `'off'` = keine Grenzlinie,
 * Zahl = eigener Wert.
 */
export type LimitPref = number | 'off' | null;

export type LimitKey = 'hfrMax' | 'rmsMax' | 'starsMin';

/** Anzeige-Einstellungen des Astro-Plugins (wie die Seitenleiste von StarBoard). */
export interface AstroPrefsState {
  readonly range: RangeKey;
  /** Vorige Session gestrichelt einblenden. */
  readonly compare: boolean;
  /** Gesendete StarMessages in den Diagrammen markieren. */
  readonly markers: boolean;
  readonly panels: Readonly<Record<PanelKey, boolean>>;
  readonly channels: Readonly<Record<ChannelKey, boolean>>;
  readonly hfrMax: LimitPref;
  readonly rmsMax: LimitPref;
  readonly starsMin: LimitPref;
}

/** Wirksame Grenzwerte; `null` = keine Grenzlinie. */
export interface Limits {
  readonly hfrMax: number | null;
  readonly rmsMax: number | null;
  readonly starsMin: number | null;
}

/** Ersatz, wenn StarMessenger keine Bedingung für den Wert hat (wie StarBoard). */
export const DEFAULT_LIMITS: Readonly<Record<LimitKey, number>> = { hfrMax: 3.0, rmsMax: 1.0, starsMin: 600 };

export const DEFAULT_PREFS: AstroPrefsState = {
  range: 'all',
  compare: false,
  markers: true,
  panels: Object.fromEntries(PANELS.map((p) => [p.key, true])) as Record<PanelKey, boolean>,
  channels: { pushover: true, ntfy: true, email: true },
  hfrMax: null,
  rmsMax: null,
  starsMin: null,
};

/** Zeitraum der Detailansicht: je Gerät im Browser gemerkt (Ansicht, keine Einstellung). */
export const RANGE_STORAGE_KEY = 'deneb.astro.range';

/** Plugin-Id im Host (`/api/plugins/astro/preferences`). */
const PLUGIN_ID = 'astro';

/** Was im Host gespeichert wird: alles außer dem Zeitraum. */
export type AstroSettingsState = Omit<AstroPrefsState, 'range'>;

/** Grenzwerte aus Einstellungen und StarMessenger-Bedingungen. */
export function effectiveLimits(prefs: AstroPrefsState, conditions: AstroThresholds | null | undefined): Limits {
  const pick = (key: LimitKey): number | null => {
    const own = prefs[key];
    if (own === 'off') {
      return null;
    }
    return own ?? conditions?.[key] ?? DEFAULT_LIMITS[key];
  };
  return { hfrMax: pick('hfrMax'), rmsMax: pick('rmsMax'), starsMin: pick('starsMin') };
}

/**
 * Anzeige-Einstellungen des Astro-Plugins. Gespeichert im Host ({@link PluginPreferences}), gelten also auf allen
 * Geräten; ändert ein anderes Gerät etwas, kommt es per Hub. Nur der Zeitraum (1 h / 3 h / Ganze Session) bleibt je Gerät
 * im Browser. Kachel, Detailansicht und Einstellungen teilen sich diesen Stand.
 */
@Injectable({ providedIn: 'root' })
export class AstroPrefs {
  private readonly host = inject(PluginPreferences);
  private readonly range = signal<RangeKey>(loadRange());

  /** Stand vom Host ist geladen; vorher gelten die Standardwerte. */
  readonly ready = computed(() => this.host.value(PLUGIN_ID) !== undefined);

  /** Stand des Speicherns im Host. */
  readonly saveState = computed(() => this.host.state(PLUGIN_ID));

  private readonly settings = computed(() => sanitize(this.host.value(PLUGIN_ID)));

  readonly state = computed<AstroPrefsState>(() => ({ ...this.settings(), range: this.range() }));

  constructor() {
    this.host.watch(PLUGIN_ID);
    effect(() => {
      const range = this.range();
      try {
        localStorage.setItem(RANGE_STORAGE_KEY, range);
      } catch {
        // Speicher gesperrt (privates Fenster): Zeitraum gilt dann nur bis zum Neuladen.
      }
    });
  }

  update(patch: Partial<AstroPrefsState>): void {
    const { range, ...settings } = patch;
    if (range) {
      this.range.set(range);
    }
    if (Object.keys(settings).length) {
      this.save({ ...this.settings(), ...settings });
    }
  }

  togglePanel(key: PanelKey): void {
    const current = this.settings();
    this.save({ ...current, panels: { ...current.panels, [key]: !current.panels[key] } });
  }

  toggleChannel(key: ChannelKey): void {
    const current = this.settings();
    this.save({ ...current, channels: { ...current.channels, [key]: !current.channels[key] } });
  }

  /** Alle drei Grenzwerte wieder aus den StarMessenger-Bedingungen nehmen. */
  resetLimits(): void {
    this.update({ hfrMax: null, rmsMax: null, starsMin: null });
  }

  private save(settings: AstroSettingsState): void {
    this.host.save(PLUGIN_ID, sanitize(settings));
  }
}

function loadRange(): RangeKey {
  try {
    const stored = localStorage.getItem(RANGE_STORAGE_KEY);
    return RANGES.find((r) => r.key === stored)?.key ?? DEFAULT_PREFS.range;
  } catch {
    return DEFAULT_PREFS.range;
  }
}

/**
 * Übernimmt nur gültige Werte; Unbekanntes (ältere Fassungen, Handarbeit, nichts gespeichert) fällt auf den
 * Standard zurück. Der Host speichert das Objekt ungeprüft, daher hier.
 */
export function sanitize(stored: unknown): AstroSettingsState {
  const s = (stored && typeof stored === 'object' ? stored : {}) as Partial<Record<keyof AstroSettingsState, unknown>>;
  const record = (v: unknown) => (v && typeof v === 'object' ? (v as Record<string, unknown>) : {});
  const bool = (v: unknown, fallback: boolean) => (typeof v === 'boolean' ? v : fallback);
  const limit = (v: unknown): LimitPref => (v === 'off' || (typeof v === 'number' && isFinite(v) && v > 0) ? v : null);
  const panels = { ...DEFAULT_PREFS.panels };
  for (const p of PANELS) {
    panels[p.key] = bool(record(s.panels)[p.key], true);
  }
  const channels = { ...DEFAULT_PREFS.channels };
  for (const c of CHANNELS) {
    channels[c.key] = bool(record(s.channels)[c.key], true);
  }
  return {
    compare: bool(s.compare, DEFAULT_PREFS.compare),
    markers: bool(s.markers, DEFAULT_PREFS.markers),
    panels,
    channels,
    hfrMax: limit(s.hfrMax),
    rmsMax: limit(s.rmsMax),
    starsMin: limit(s.starsMin),
  };
}
