import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { DashboardApi } from '@deneb/core';
import { CalendarMonthData } from '../models';

/** Lädt andere Monate als den aktuellen und merkt sie sich, solange die Detailansicht offen ist. */
@Injectable()
export class Months {
  private readonly api = inject(DashboardApi);
  private readonly loaded = signal<ReadonlyMap<string, CalendarMonthData>>(new Map());
  private readonly failedMonth = signal<string | null>(null);
  private request?: AbortController;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.request?.abort());
  }

  get(month: string): CalendarMonthData | null {
    return this.loaded().get(month) ?? null;
  }

  failed(month: string): boolean {
    return this.failedMonth() === month;
  }

  /**
   * Holt den Monat, falls er fehlt oder älter ist als `fetchedAt` (letzter Abruf des Hosts). Ein älterer Stand bleibt bis
   * dahin sichtbar. Nach einem Fehler versucht es der nächste Aufruf erneut.
   */
  async load(pluginId: string, month: string, fetchedAt: string): Promise<void> {
    this.request?.abort();
    this.failedMonth.set(null);
    const known = this.get(month);
    if (known && Date.parse(known.fetchedAt) >= Date.parse(fetchedAt)) {
      return;
    }
    const request = new AbortController();
    this.request = request;
    try {
      const data = await this.api.detailItem<CalendarMonthData>(pluginId, month, request.signal);
      if (!request.signal.aborted) {
        this.loaded.update((months) => new Map(months).set(month, data));
      }
    } catch (error) {
      if (!request.signal.aborted) {
        console.warn(`Kalendermonat ${month} konnte nicht geladen werden`, error);
        this.failedMonth.set(month);
      }
    }
  }
}
