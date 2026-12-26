import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { dateText, dayKey, formatTime } from '@deneb/core';
import { energyText, percentText, powerText, socText } from '../labels';
import { PvDayHistory, PvHistoryPoint } from '../models';
import { VIEW, dayChart, nearestPoint, percentX, percentY } from './day-chart';
import { DayNav } from './day-nav';
import { PastDays } from './past-days';

/** Wie lange ein per Touch gewählter Punkt sichtbar bleibt. */
const TOUCH_HOLD_MS = 8000;

interface Stat {
  readonly label: string;
  readonly value: string;
}

const SOURCES = {
  Recorded: 'Eigene Aufzeichnung',
  Archive: 'Archiv der Wechselrichter',
  Mixed: 'Aufzeichnung und Archiv',
} as const;

/** Beschreibt, ab wann die Aufzeichnung den Tag abdeckt: „heute“ oder „seit 10:10“. */
export function recordedSpan(today: Pick<PvDayHistory, 'day' | 'recordedFrom' | 'bucketMinutes'>): string | null {
  if (!today.recordedFrom) {
    return null;
  }
  const late = Date.parse(today.recordedFrom) - Date.parse(today.day) > today.bucketMinutes * 60_000;
  return late ? `seit ${formatTime(today.recordedFrom)}` : 'heute';
}

/**
 * Tagesverlauf: Erzeugung (Fläche), Hausverbrauch und – mit Wallbox – Fahrzeug (Linien) in 5-Minuten-Mitteln,
 * darüber die Tagessummen. ‹ › blättert durch vergangene Tage; „heute“ folgt den laufenden Daten. „Verbraucht“ ist der Gesamtverbrauch, „davon Auto“ der Anteil der Wallbox.
 */
@Component({
  selector: 'dn-pv-day-card',
  imports: [DayNav],
  providers: [PastDays],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  templateUrl: './day-card.html',
  styleUrl: './day-card.css',
})
export class DayCard {
  readonly pluginId = input.required<string>();
  readonly today = input.required<PvDayHistory>();

  protected readonly VIEW = VIEW;
  private readonly past = inject(PastDays);
  /** Gewählter vergangener Tag; `null` = heute. */
  private readonly picked = signal<string | null>(null);
  private readonly selectedMs = signal<number | null>(null);
  private holdTimer?: ReturnType<typeof setTimeout>;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.holdTimer));
  }

  protected readonly todayKey = computed(() => dayKey(this.today().day));
  protected readonly day = computed(() => this.picked() ?? this.todayKey());

  /** Der gewählte Tag; solange er lädt, der zuletzt gezeigte (abgedunkelt, siehe `pending`). */
  protected readonly shown = computed<PvDayHistory>(() =>
    this.picked() === null ? this.today() : ((this.past.current() ?? this.past.previous())?.history ?? this.today()),
  );

  /** Der gezeigte Verlauf gehört (noch) nicht zum gewählten Tag. */
  protected readonly pending = computed(() => this.picked() !== null && this.past.state() !== 'ready');

  /** Hinweis über dem Diagramm: lädt, fehlgeschlagen oder keine Daten. */
  protected readonly notice = computed<{ text: string; hint?: string; warn?: boolean } | null>(() => {
    if (this.picked() === null) {
      return null;
    }
    switch (this.past.state()) {
      case 'loading':
        return { text: 'Tag wird geladen …', hint: 'Aus dem Archiv der Wechselrichter dauert es bis zu 20 Sekunden.' };
      case 'failed':
        return { text: 'Tag konnte nicht geladen werden', hint: 'Neuer Versuch in Kürze', warn: true };
    }
    const day = this.past.current()!;
    if (day.history.points.length) {
      return null;
    }
    return day.failedSystems.length
      ? { text: `Archiv nicht abrufbar: ${day.failedSystems.join(', ')}`, hint: 'Neuer Versuch in Kürze', warn: true }
      : { text: 'Keine Daten für diesen Tag' };
  });

  protected readonly geometry = computed(() => {
    const t = this.shown();
    return dayChart(t.day, t.dayEnd, t.bucketMinutes, t.points);
  });

  protected readonly subtitle = computed(() => {
    if (this.pending()) {
      return '';
    }
    const t = this.shown();
    const span = recordedSpan(t);
    if (!span || !t.source) {
      return this.picked() === null ? 'Noch keine Aufzeichnung' : '';
    }
    return span === 'heute' ? SOURCES[t.source] : `${SOURCES[t.source]} ${span}`;
  });

  /** Anlagen, die am vergangenen Tag fehlen (steht statt der Herkunft da, für beides ist kein Platz). */
  protected readonly missing = computed(() => {
    const day = this.picked() === null ? null : this.past.current();
    if (!day?.history.points.length) {
      return null;
    }
    if (day.failedSystems.length) {
      return `${day.failedSystems.join(', ')} nicht abrufbar`;
    }
    return day.systemsWithoutData.length ? `ohne ${day.systemsWithoutData.join(', ')}` : null;
  });

  /** Fahrzeug-Linie, Legende und Kennzahl nur, wenn an dem Tag Wallbox-Werte aufgezeichnet wurden. */
  protected readonly hasVehicle = computed(() => this.geometry().vehicle !== null);

  protected readonly stats = computed<Stat[]>(() => {
    const t = this.shown();
    const stats: Stat[] = [
      { label: 'Erzeugt', value: energyText(t.pvWh) },
      { label: 'Verbraucht', value: energyText(t.loadWh) },
    ];
    if (this.hasVehicle()) {
      stats.push({ label: 'davon Auto', value: energyText(t.vehicleWh) });
    }
    stats.push(
      { label: 'Autarkie', value: percentText(t.autarkyPercent) },
      { label: 'Eigenverbrauch', value: percentText(t.selfConsumptionPercent) },
    );
    return stats;
  });

  protected readonly summary = computed(() => {
    const t = this.shown();
    const peak = t.points.reduce<PvHistoryPoint | null>((best, p) => ((p.pvW ?? -1) > (best?.pvW ?? -1) ? p : best), null);
    const parts = [`Tagesverlauf ${dateText(dayKey(t.day))}`, `erzeugt ${energyText(t.pvWh)}`, `verbraucht ${energyText(t.loadWh)}`];
    if (this.hasVehicle()) {
      parts.push(`davon Auto ${energyText(t.vehicleWh)}`);
    }
    if (peak?.pvW) {
      parts.push(`höchste Erzeugung ${powerText(peak.pvW)} um ${formatTime(peak.at)}`);
    }
    return parts.join(', ');
  });

  protected readonly selected = computed(() => {
    const ms = this.selectedMs();
    const t = this.shown();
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
    const rows = [
      { key: 'pv', label: 'Erzeugung', value: powerText(p.pvW) },
      { key: 'home', label: 'Hausverbrauch', value: powerText(p.homeW) },
    ];
    if (g.vehicle) {
      rows.push({ key: 'vehicle', label: 'Auto', value: powerText(p.vehicleW) });
    }
    rows.push(
      { key: 'grid', label: p.gridW !== null && p.gridW < 0 ? 'Einspeisung' : 'Netzbezug', value: powerText(p.gridW) },
      { key: 'soc', label: 'Akku', value: socText(p.soc) },
    );
    return {
      x,
      flip: x > 62,
      pvY: p.pvW === null ? null : percentY(g, p.pvW),
      homeY: p.homeW === null ? null : percentY(g, p.homeW),
      vehicleY: g.vehicle && p.vehicleW !== null ? percentY(g, p.vehicleW) : null,
      time: `${formatTime(p.at)}–${formatTime(end)}`,
      rows,
    };
  });

  protected select(day: string): void {
    const picked = day >= this.todayKey() ? null : day;
    this.past.select(this.pluginId(), picked);
    this.picked.set(picked);
    this.selectedMs.set(null);
  }

  protected point(event: PointerEvent): void {
    const plot = event.currentTarget as HTMLElement;
    const rect = plot.getBoundingClientRect();
    if (rect.width <= 0 || this.pending()) {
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
