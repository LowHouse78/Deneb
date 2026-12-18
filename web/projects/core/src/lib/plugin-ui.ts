import { InjectionToken, Provider, Type } from '@angular/core';
import { IconName } from './ui/icon';

/**
 * Oberfläche eines Plugins: Kachel, Detailansicht und (optional) Einstellungen.
 *
 * Kachel und Detailansicht bekommen dieselben Inputs:
 * - `info`: {@link PluginInfo} (Name, Abrufzeit, letzter Fehler)
 * - `data`: Kachel- bzw. Detaildaten aus dem Backend; `null`, solange noch keine Daten da sind
 *
 * Die Kachel steht in einem Link auf die Detailansicht und darf daher selbst keine Buttons oder Links enthalten.
 * Die Detailansicht füllt die ganze Seite (inklusive Kopfzeile, siehe `dn-detail-header`).
 * Die Einstellungen bekommen nur `info` und stehen in der Einstellungen-Ansicht (`/settings/<id>`) im Bereich
 * „Plugin-Einstellungen“ – Kopfzeile, Plugin-Auswahl und allgemeine Angaben liefert die Shell.
 */
export interface DashboardPluginUi {
  /** Muss zur `id` im Backend passen. */
  readonly id: string;
  /** Symbol in der Einstellungen-Ansicht (wie in der Kachel); Standard `plug`. */
  readonly icon?: IconName;
  readonly tile: Type<unknown>;
  readonly detail: Type<unknown>;
  /** Einstellungen des Plugins; fehlt sie, zeigt die Einstellungen-Ansicht „Noch keine Einstellungen“. */
  readonly settings?: Type<unknown>;
}

export const DASHBOARD_PLUGINS = new InjectionToken<readonly DashboardPluginUi[]>('DASHBOARD_PLUGINS', {
  factory: () => [],
});

/** Registriert die Oberflächen der Plugins. Die Reihenfolge der Kacheln bestimmt das Backend. */
export function provideDashboardPlugins(...plugins: DashboardPluginUi[]): Provider {
  const ids = new Set<string>();
  for (const plugin of plugins) {
    if (ids.has(plugin.id)) {
      throw new Error(`Plugin-Oberfläche „${plugin.id}“ ist doppelt registriert.`);
    }
    ids.add(plugin.id);
  }
  return { provide: DASHBOARD_PLUGINS, useValue: plugins };
}
