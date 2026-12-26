import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DashboardApi } from './dashboard-api';
import { DashboardHub } from './dashboard-hub';

/**
 * `idle` = in dieser Sitzung nichts geändert, `saving` = Änderung wartet oder ist unterwegs, `saved` = beim Host
 * angekommen, `error` = nicht gespeichert (neuer Versuch bei der nächsten Änderung oder nach dem Wiederverbinden).
 */
export type PreferencesSaveState = 'idle' | 'saving' | 'saved' | 'error';

/** Änderungen so lange sammeln, bevor sie an den Host gehen (mehrmals „+“ antippen = eine Anfrage). */
export const PREFERENCES_SAVE_DELAY_MS = 400;

/**
 * Anzeige-Einstellungen der Plugin-Oberflächen, gespeichert im Host (`/api/plugins/{id}/preferences`): gelten auf
 * allen Geräten. Ein Plugin ruft {@link watch} auf und liest dann {@link value}; {@link save} zeigt die Änderung sofort
 * an und schickt sie kurz danach an den Host. Speichert ein anderes Gerät, meldet der Hub das und der Stand wird neu
 * geladen – außer es liegt hier eine eigene, noch nicht gespeicherte Änderung vor (die geht vor).
 */
@Injectable({ providedIn: 'root' })
export class PluginPreferences {
  private readonly api = inject(DashboardApi);
  private readonly hub = inject(DashboardHub);
  private readonly destroyRef = inject(DestroyRef);

  /** Geladener bzw. lokal geänderter Stand; fehlt die Id, ist noch nichts geladen. `null` = nichts gespeichert. */
  private readonly values = signal<ReadonlyMap<string, unknown>>(new Map());
  private readonly states = signal<ReadonlyMap<string, PreferencesSaveState>>(new Map());
  private readonly watched = new Set<string>();
  private readonly timers = new Map<string, ReturnType<typeof setTimeout>>();
  /** Zähler je Id: jede lokale Änderung und jedes Laden bekommt eine Nummer, ältere Antworten werden verworfen. */
  private readonly changes = new Map<string, number>();
  private readonly loads = new Map<string, number>();

  constructor() {
    this.hub.preferencesChanged$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((id) => {
      if (this.watched.has(id)) {
        void this.load(id);
      }
    });
    // Nach einem Verbindungsabbruch: fehlgeschlagene Änderungen erneut senden, sonst neu laden (Meldungen verpasst).
    this.hub.connected$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      for (const id of this.watched) {
        if (this.state(id) === 'error') {
          void this.flush(id);
        } else {
          void this.load(id);
        }
      }
    });
    this.destroyRef.onDestroy(() => this.timers.forEach((t) => clearTimeout(t)));
  }

  /** Lädt die Einstellungen des Plugins und hält sie ab jetzt aktuell. Mehrfacher Aufruf schadet nicht. */
  watch(id: string): void {
    if (!this.watched.has(id)) {
      this.watched.add(id);
      void this.load(id);
    }
  }

  /** Signal-basiert: `undefined` solange nicht geladen, `null` = auf dem Host nichts gespeichert. */
  value<T = unknown>(id: string): T | null | undefined {
    const map = this.values();
    return map.has(id) ? (map.get(id) as T | null) : undefined;
  }

  /** Signal-basiert: Stand des Speicherns. */
  state(id: string): PreferencesSaveState {
    return this.states().get(id) ?? 'idle';
  }

  /** Ersetzt die Einstellungen: sofort sichtbar, beim Host nach {@link PREFERENCES_SAVE_DELAY_MS}. */
  save<T extends object>(id: string, value: T): void {
    this.values.update((map) => new Map(map).set(id, value));
    this.changes.set(id, (this.changes.get(id) ?? 0) + 1);
    this.setState(id, 'saving');
    clearTimeout(this.timers.get(id));
    this.timers.set(
      id,
      setTimeout(() => void this.flush(id), PREFERENCES_SAVE_DELAY_MS),
    );
  }

  private async flush(id: string): Promise<void> {
    clearTimeout(this.timers.get(id));
    this.timers.delete(id);
    const change = this.changes.get(id);
    const value = this.values().get(id);
    if (value == null) {
      return;
    }
    this.setState(id, 'saving');
    try {
      await this.api.savePreferences(id, value as object);
      if (this.changes.get(id) === change) {
        this.setState(id, 'saved');
      }
    } catch (error) {
      console.warn(`Einstellungen von ${id} konnten nicht gespeichert werden`, error);
      if (this.changes.get(id) === change) {
        this.setState(id, 'error');
      }
    }
  }

  private async load(id: string): Promise<void> {
    if (this.hasUnsaved(id)) {
      return; // die eigene Änderung geht vor; nach dem Speichern ist der Host ohnehin auf diesem Stand
    }
    const change = this.changes.get(id);
    const seq = (this.loads.get(id) ?? 0) + 1;
    this.loads.set(id, seq);
    try {
      const value = await this.api.preferences(id);
      // verwerfen, wenn inzwischen neuer geladen oder hier etwas geändert wurde
      if (this.loads.get(id) === seq && this.changes.get(id) === change && !this.hasUnsaved(id)) {
        this.values.update((map) => new Map(map).set(id, value));
      }
    } catch (error) {
      // Bisheriger Stand bleibt; die nächste Hub-Meldung oder das Wiederverbinden lädt erneut.
      console.warn(`Einstellungen von ${id} konnten nicht geladen werden`, error);
    }
  }

  private hasUnsaved(id: string): boolean {
    const state = this.state(id);
    return state === 'saving' || state === 'error';
  }

  private setState(id: string, state: PreferencesSaveState): void {
    this.states.update((map) => new Map(map).set(id, state));
  }
}
