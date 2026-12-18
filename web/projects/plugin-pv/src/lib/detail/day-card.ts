import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { formatTime } from '@deneb/core';
import { energyText, percentText, powerText, socText } from '../labels';
import { PvDayHistory, PvHistoryPoint } from '../models';
import { VIEW, dayChart, nearestPoint, percentX, percentY } from './day-chart';

/** Wie lange ein per Touch gewählter Punkt sichtbar bleibt. */
const TOUCH_HOLD_MS = 8000;

interface Stat {
  readonly label: string;
  readonly value: string;
}

/** Beschreibt, ab wann die eigene Aufzeichnung den Tag abdeckt: „heute“ oder „seit 10:10“. */
export function recordedSpan(today: Pick<PvDayHistory, 'day' | 'recordedFrom' | 'bucketMinutes'>): string | null {
  if (!today.recordedFrom) {
    return null;
  }
  const late = Date.parse(today.recordedFrom) - Date.parse(today.day) > today.bucketMinutes * 60_000;
  return late ? `seit ${formatTime(today.recordedFrom)}` : 'heute';
}

/** Tagesverlauf: Erzeugung (Fläche) und Hausverbrauch (Linie) in 5-Minuten-Mitteln, darüber die Tagessummen. */
@Component({
  selector: 'dn-pv-day-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  templateUrl: './day-card.html',
  styleUrl: './day-card.css',
})
export class DayCard {
  readonly today = input.required<PvDayHistory>();

  protected readonly VIEW = VIEW;
  private readonly selectedMs = signal<number | null>(null);
  private holdTimer?: ReturnType<typeof setTimeout>;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.holdTimer));
  }

  protected readonly geometry = computed(() => {
    const t = this.today();
    return dayChart(t.day, t.bucketMinutes, t.points);
  });

  protected readonly subtitle = computed(() => {
    const t = this.today();
    const span = recordedSpan(t);
    return span
      ? `Eigene Aufzeichnung ${span} · Mittelwerte je ${t.bucketMinutes} min`
      : 'Noch keine Aufzeichnung für heute';
  });

  protected readonly stats = computed<Stat[]>(() => {
    const t = this.today();
    return [
      { label: 'Erzeugt', value: energyText(t.pvWh) },
      { label: 'Verbraucht', value: energyText(t.loadWh) },
      { label: 'Autarkie', value: percentText(t.autarkyPercent) },
      { label: 'Eigenverbrauch', value: percentText(t.selfConsumptionPercent) },
    ];
  });

  protected readonly summary = computed(() => {
    const t = this.today();
    const peak = t.points.reduce<PvHistoryPoint | null>((best, p) => ((p.pvW ?? -1) > (best?.pvW ?? -1) ? p : best), null);
    const parts = [`Tagesverlauf ${this.subtitle()}`, `erzeugt ${energyText(t.pvWh)}`, `verbraucht ${energyText(t.loadWh)}`];
    if (peak?.pvW) {
      parts.push(`höchste Erzeugung ${powerText(peak.pvW)} um ${formatTime(peak.at)}`);
    }
    return parts.join(', ');
  });

  protected readonly selected = computed(() => {
    const ms = this.selectedMs();
    const t = this.today();
    if (ms === null) {
      return null;
    }
    const index = nearestPoint(t.points, ms, t.bucketMinutes);
    if (index < 0) {
      return null;
    }
    const p = t.points[index];
    const g = this.geometry();
    const x = percentX(g, p, t.bucketMinutes);
    const end = new Date(Date.parse(p.at) + t.bucketMinutes * 60_000);
    return {
      x,
      flip: x > 62,
      pvY: p.pvW === null ? null : percentY(g, p.pvW),
      loadY: p.loadW === null ? null : percentY(g, p.loadW),
      time: `${formatTime(p.at)}–${formatTime(end)}`,
      rows: [
        { key: 'pv', label: 'Erzeugung', value: powerText(p.pvW) },
        { key: 'load', label: 'Hausverbrauch', value: powerText(p.loadW) },
        { key: 'grid', label: p.gridW !== null && p.gridW < 0 ? 'Einspeisung' : 'Netzbezug', value: powerText(p.gridW) },
        { key: 'soc', label: 'Akku', value: socText(p.soc) },
      ],
    };
  });

  protected point(event: PointerEvent): void {
    const plot = event.currentTarget as HTMLElement;
    const rect = plot.getBoundingClientRect();
    if (rect.width <= 0) {
      return;
    }
    const fraction = Math.min(1, Math.max(0, (event.clientX - rect.left) / rect.width));
    const g = this.geometry();
    this.selectedMs.set(g.start + fraction * (g.end - g.start));
    clearTimeout(this.holdTimer);
    if (event.pointerType !== 'mouse') {
      this.holdTimer = setTimeout(() => this.selectedMs.set(null), TOUCH_HOLD_MS);
    }
  }

  protected leave(event: PointerEvent): void {
    if (event.pointerType === 'mouse') {
      this.selectedMs.set(null);
    }
  }
}
