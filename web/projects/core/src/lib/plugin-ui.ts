import { InjectionToken, Provider, Type } from '@angular/core';

/**
 * Oberfläche eines Plugins: Kachel und Detailansicht.
 *
 * Beide Komponenten bekommen dieselben Inputs:
 * - `info`: {@link PluginInfo} (Name, Abrufzeit, letzter Fehler)
 * - `data`: Kachel- bzw. Detaildaten aus dem Backend; `null`, solange noch keine Daten da sind
 *
 * Die Kachel steht in einem Link auf die Detailansicht und darf daher selbst keine Buttons oder Links enthalten.
 * Die Detailansicht füllt die ganze Seite (inklusive Kopfzeile, siehe `dn-detail-header`).
 */
export interface DashboardPluginUi {
  /** Muss zur `id` im Backend passen. */
  readonly id: string;
  readonly tile: Type<unknown>;
  readonly detail: Type<unknown>;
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
