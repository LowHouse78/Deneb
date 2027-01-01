import { Injectable, computed, inject } from '@angular/core';
import { GENERAL_PREFERENCES, PluginPreferences } from '@deneb/core';

/** Auswahl für „Abdunkeln“ und „Diashow starten“ in Minuten. */
export const IDLE_MINUTES = [1, 2, 3, 5, 10, 15, 30, 60] as const;
/** Auswahl für den Bildwechsel der Diashow in Sekunden. */
export const SLIDE_SECONDS = [5, 10, 15, 30, 60, 120, 300, 600, 1800, 3600] as const;

export interface GeneralPrefsState {
  /** Display am Pi nach so vielen Minuten ohne Berührung abdunkeln; `'off'` = nie. Gilt nur ohne Diashow. */
  readonly dimAfterMinutes: number | 'off';
  /** Diashow statt Abdunkeln. */
  readonly slideshow: boolean;
  /** Diashow nach so vielen Minuten ohne Berührung starten. */
  readonly slideshowAfterMinutes: number;
  /** So lange bleibt ein Bild stehen. */
  readonly slideshowSeconds: number;
}

export const DEFAULT_GENERAL_PREFS: GeneralPrefsState = {
  dimAfterMinutes: 5,
  slideshow: false,
  slideshowAfterMinutes: 5,
  slideshowSeconds: 30,
};

/** Nur gültige Werte übernehmen (der Host speichert ungeprüft), sonst gilt der Standard. */
export function sanitizeGeneral(stored: unknown): GeneralPrefsState {
  const values = (stored ?? {}) as Partial<Record<keyof GeneralPrefsState, unknown>>;
  const defaults = DEFAULT_GENERAL_PREFS;
  return {
    dimAfterMinutes: values.dimAfterMinutes === 'off' ? 'off' : oneOf(IDLE_MINUTES, values.dimAfterMinutes, defaults.dimAfterMinutes),
    slideshow: typeof values.slideshow === 'boolean' ? values.slideshow : defaults.slideshow,
    slideshowAfterMinutes: oneOf(IDLE_MINUTES, values.slideshowAfterMinutes, defaults.slideshowAfterMinutes),
    slideshowSeconds: oneOf(SLIDE_SECONDS, values.slideshowSeconds, defaults.slideshowSeconds),
  };
}

function oneOf<T>(allowed: readonly number[], value: unknown, fallback: T): number | T {
  return allowed.find((a) => a === value) ?? fallback;
}

/** Allgemeine Einstellungen, unabhängig von Plugins. Im Host gespeichert, gelten also auf allen Geräten. */
@Injectable({ providedIn: 'root' })
export class GeneralPreferences {
  private readonly host = inject(PluginPreferences);

  /** Stand vom Host ist geladen; vorher gelten die Standardwerte. */
  readonly ready = computed(() => this.host.value(GENERAL_PREFERENCES) !== undefined);
  readonly saveState = computed(() => this.host.state(GENERAL_PREFERENCES));
  readonly state = computed(() => sanitizeGeneral(this.host.value(GENERAL_PREFERENCES)));

  constructor() {
    this.host.watch(GENERAL_PREFERENCES);
  }

  update(patch: Partial<GeneralPrefsState>): void {
    this.host.save(GENERAL_PREFERENCES, { ...this.state(), ...patch });
  }
}
