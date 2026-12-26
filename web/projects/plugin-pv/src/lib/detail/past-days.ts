import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { DashboardApi } from '@deneb/core';
import { PvPastDay } from '../models';

/** Erst laden, wenn kurz nicht weitergeblättert wurde: Ein Tag aus dem Archiv belegt die Geräte bis zu 20 s. */
export const SETTLE_MS = 300;

/** Nach einem Fehler von selbst erneut versuchen; der Host fragt die Geräte frühestens nach 30 s wieder. */
export const RETRY_MS = 35_000;

export type DayState = 'loading' | 'ready' | 'failed';

/**
 * Lädt vergangene Tage für den Tagesverlauf und merkt sie sich, solange die Ansicht offen ist. Was der Host nicht
 * gespeichert hat, holt er beim ersten Aufruf aus dem Archiv der Wechselrichter. Je Tagesverlauf-Karte eine Instanz.
 */
@Injectable()
export class PastDays {
  private readonly api = inject(DashboardApi);
  private readonly days = signal<ReadonlyMap<string, PvPastDay>>(new Map());
  private readonly failedDay = signal<string | null>(null);
  private readonly selected = signal<string | null>(null);
  private readonly lastShown = signal<PvPastDay | null>(null);
  private pluginId = '';
  private timer?: ReturnType<typeof setTimeout>;
  private request?: AbortController;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.cancel());
  }

  /** Der gewählte Tag, sobald er da ist; sonst `null`. */
  readonly current = computed(() => this.days().get(this.selected() ?? '') ?? null);

  /** Zuletzt gezeigter Tag: bleibt abgedunkelt stehen, während der nächste lädt. */
  readonly previous = this.lastShown.asReadonly();

  readonly state = computed<DayState>(() => {
    if (this.current()) {
      return 'ready';
    }
    return this.failedDay() === this.selected() ? 'failed' : 'loading';
  });

  /** Wählt einen vergangenen Tag; `null` = keiner (heute). */
  select(pluginId: string, day: string | null): void {
    this.cancel();
    this.lastShown.set(day === null ? null : (this.current() ?? this.lastShown()));
    this.pluginId = pluginId;
    this.failedDay.set(null);
    this.selected.set(day);
    if (day === null) {
      return;
    }
    const known = this.days().get(day);
    if (!known) {
      this.timer = setTimeout(() => void this.load(day), SETTLE_MS);
    } else if (known.failedSystems.length) {
      this.timer = setTimeout(() => void this.load(day), RETRY_MS);
    }
  }

  private async load(day: string): Promise<void> {
    const request = new AbortController();
    this.request = request;
    let again = true;
    try {
      const loaded = await this.api.detailItem<PvPastDay>(this.pluginId, day, request.signal);
      if (request.signal.aborted) {
        return;
      }
      this.days.update((days) => new Map(days).set(day, loaded));
      again = loaded.failedSystems.length > 0;
    } catch (error) {
      if (request.signal.aborted) {
        return;
      }
      console.warn(`PV-Tag ${day} konnte nicht geladen werden`, error);
      this.failedDay.set(day);
    }
    if (again) {
      this.timer = setTimeout(() => void this.load(day), RETRY_MS);
    }
  }

  private cancel(): void {
    clearTimeout(this.timer);
    this.request?.abort();
    this.request = undefined;
  }
}
