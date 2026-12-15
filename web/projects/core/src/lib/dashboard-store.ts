import { DestroyRef, Injectable, Signal, WritableSignal, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DashboardApi } from './dashboard-api';
import { DashboardHub } from './dashboard-hub';
import { PluginInfo } from './models';

export type LoadState = 'loading' | 'ready' | 'error';

/** Längstens so lange gilt ein angestoßener Abruf als laufend (Host bricht nach 2 min ab). */
export const REFRESH_TIMEOUT_MS = 150_000;

/**
 * Hält Plugin-Liste, Kachel- und Detaildaten und lädt sie neu, sobald der Hub meldet,
 * dass ein Plugin neue Daten hat. Detaildaten werden erst geladen, wenn die Detailansicht sie anfordert.
 */
@Injectable({ providedIn: 'root' })
export class DashboardStore {
  private readonly api = inject(DashboardApi);
  private readonly hub = inject(DashboardHub);
  private readonly destroyRef = inject(DestroyRef);

  private readonly pluginList = signal<readonly PluginInfo[]>([]);
  private readonly tileData = signal<ReadonlyMap<string, unknown>>(new Map());
  private readonly detailData = signal<ReadonlyMap<string, unknown>>(new Map());
  private readonly refreshingIds = signal<ReadonlySet<string>>(new Set());
  private readonly loadStateSignal = signal<LoadState>('loading');

  /** Detailansichten, die schon einmal geöffnet wurden: deren Daten werden bei Updates mitgeladen. */
  private readonly watchedDetails = new Set<string>();
  /** Laufende Nummer je Anfrage, damit eine langsame ältere Antwort keine neuere überschreibt. */
  private readonly requestSeq = new Map<string, number>();
  private readonly refreshTimers = new Map<string, ReturnType<typeof setTimeout>>();
  private started = false;

  readonly plugins: Signal<readonly PluginInfo[]> = this.pluginList.asReadonly();
  readonly loadState: Signal<LoadState> = this.loadStateSignal.asReadonly();
  readonly hubState = this.hub.state;

  constructor() {
    this.hub.updated$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((id) => void this.onUpdated(id));
    this.hub.failed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((id) => void this.onFailed(id));
    this.hub.connected$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => void this.loadAll());
    this.destroyRef.onDestroy(() => this.refreshTimers.forEach((t) => clearTimeout(t)));
  }

  /** Verbindet den Hub; nach jeder (Wieder-)Verbindung wird alles neu geladen. */
  start(): void {
    if (this.started) {
      return;
    }
    this.started = true;
    this.hub.start();
    void this.loadAll();
  }

  // Die folgenden Abfragen lesen Signale: in Templates, computed() und effect() aktualisieren sie sich selbst.

  info(id: string): PluginInfo | undefined {
    return this.pluginList().find((p) => p.id === id);
  }

  tile(id: string): unknown | null {
    return this.tileData().get(id) ?? null;
  }

  detail(id: string): unknown | null {
    return this.detailData().get(id) ?? null;
  }

  isRefreshing(id: string): boolean {
    return this.refreshingIds().has(id);
  }

  /** Lädt die Detaildaten und hält sie ab jetzt aktuell. */
  watchDetail(id: string): void {
    this.watchedDetails.add(id);
    void this.loadDetail(id);
  }

  /** Abruf beim Backend anstoßen; die Anzeige „läuft“ endet mit der Hub-Meldung (Erfolg oder Fehler). */
  async refresh(id: string): Promise<void> {
    this.setRefreshing(id, true);
    clearTimeout(this.refreshTimers.get(id));
    this.refreshTimers.set(id, setTimeout(() => void this.onFailed(id), REFRESH_TIMEOUT_MS));
    try {
      await this.api.refresh(id);
    } catch (error) {
      console.warn(`Abruf von ${id} konnte nicht angestoßen werden`, error);
      this.endRefresh(id);
    }
  }

  async loadAll(): Promise<void> {
    try {
      const plugins = await this.latest('plugins', () => this.api.plugins());
      if (plugins === undefined) {
        return;
      }
      this.pluginList.set(plugins);
      this.loadStateSignal.set('ready');
      await Promise.all([
        ...plugins.map((p) => this.loadTile(p.id)),
        ...[...this.watchedDetails].map((id) => this.loadDetail(id)),
      ]);
    } catch (error) {
      console.warn('Plugin-Liste konnte nicht geladen werden', error);
      if (this.loadStateSignal() === 'loading') {
        this.loadStateSignal.set('error');
      }
    }
  }

  private async onUpdated(id: string): Promise<void> {
    this.endRefresh(id);
    await Promise.all([
      this.loadInfo(id),
      this.loadTile(id),
      this.watchedDetails.has(id) ? this.loadDetail(id) : Promise.resolve(),
    ]);
  }

  private async onFailed(id: string): Promise<void> {
    this.endRefresh(id);
    await this.loadInfo(id);
  }

  private endRefresh(id: string): void {
    clearTimeout(this.refreshTimers.get(id));
    this.refreshTimers.delete(id);
    this.setRefreshing(id, false);
  }

  private async loadInfo(id: string): Promise<void> {
    try {
      const info = await this.latest(`info:${id}`, () => this.api.plugin(id));
      if (info !== undefined) {
        this.pluginList.update((list) => list.map((p) => (p.id === id ? info : p)));
      }
    } catch (error) {
      console.warn(`Status von ${id} konnte nicht geladen werden`, error);
    }
  }

  private async loadTile(id: string): Promise<void> {
    await this.loadInto(this.tileData, `tile:${id}`, id, () => this.api.tile(id));
  }

  private async loadDetail(id: string): Promise<void> {
    await this.loadInto(this.detailData, `detail:${id}`, id, () => this.api.detail(id));
  }

  private async loadInto(
    target: WritableSignal<ReadonlyMap<string, unknown>>,
    key: string,
    id: string,
    load: () => Promise<unknown>,
  ): Promise<void> {
    try {
      const data = await this.latest(key, load);
      if (data !== undefined) {
        target.update((map) => new Map(map).set(id, data));
      }
    } catch (error) {
      // Alte Daten bleiben stehen; der nächste Hub-Ping lädt erneut.
      console.warn(`${key} konnte nicht geladen werden`, error);
    }
  }

  /** Führt `load` aus; liefert `undefined`, wenn inzwischen eine neuere Anfrage derselben Art gestartet wurde. */
  private async latest<T>(key: string, load: () => Promise<T>): Promise<T | undefined> {
    const seq = (this.requestSeq.get(key) ?? 0) + 1;
    this.requestSeq.set(key, seq);
    const result = await load();
    return this.requestSeq.get(key) === seq ? result : undefined;
  }

  private setRefreshing(id: string, on: boolean): void {
    this.refreshingIds.update((set) => {
      const next = new Set(set);
      if (on) {
        next.add(id);
      } else {
        next.delete(id);
      }
      return next;
    });
  }
}
