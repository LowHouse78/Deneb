import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Clock, DetailHeader, PluginInfo, dateText, dayKey, monthText, shiftDay, shiftMonth, weekNumber, weekStart } from '@deneb/core';
import { calendarColor } from '../events';
import { CalendarMonthData } from '../models';
import { AgendaCard } from './agenda-card';
import { CalendarHead, CalendarViewKind } from './calendar-head';
import { MonthView } from './month-view';
import { Months } from './months';
import { WeekView } from './week-view';

/** So weit liefert der Host Monate (`CalendarViews.MaxYears`). */
const MAX_MONTHS = 10 * 12;

/** Detailansicht: links Woche (Standard) oder Monat zum Blättern, rechts die Termine des gewählten Tages und der Tage danach. */
@Component({
  selector: 'dn-calendar-detail',
  imports: [DetailHeader, CalendarHead, WeekView, MonthView, AgendaCard],
  providers: [Months],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dn-detail-header [info]="info()">
      @for (entry of legend(); track entry.id) {
        <span class="calendar"><span class="dot" [style.background]="entry.color"></span>{{ entry.name }}@if (entry.error) {&ngsp;<span class="warn">nicht abrufbar</span>}</span>
      } @empty {
        Termine
      }
      @if (data()?.source === 'Demo') {
        <span class="demo">Demo-Daten</span>
      }
    </dn-detail-header>

    @if (data(); as d) {
      @if (d.source === 'None') {
        <div class="empty">Noch kein Kalender eingerichtet</div>
      } @else {
        <div class="body">
          <div class="card range">
            <dn-calendar-head
              [view]="view()"
              [title]="title()"
              [subtitle]="view() === 'week' ? 'KW ' + week() : null"
              [failed]="view() === 'week' ? !weekEvents() && failed() : failed()"
              [showToday]="day() !== today()"
              [canGoBack]="previous().slice(0, 7) >= minMonth()"
              [canGoForward]="next().slice(0, 7) <= maxMonth()"
              (turn)="turn($event)"
              (switchView)="view.set(view() === 'week' ? 'month' : 'week')"
              (goToday)="chosen.set(null)"
            />
            @if (view() === 'week') {
              <dn-calendar-week-view
                [monday]="monday()"
                [day]="day()"
                [calendars]="d.calendars"
                [events]="weekEvents()"
                [failed]="failed()"
                (selectDay)="chosen.set($event)"
              />
            } @else {
              <dn-calendar-month-view
                [month]="month()"
                [day]="day()"
                [calendars]="d.calendars"
                [events]="events()"
                [failed]="failed()"
                (selectDay)="chosen.set($event)"
              />
            }
          </div>
          <dn-calendar-agenda-card [day]="day()" [calendars]="d.calendars" [events]="events()" [failed]="failed()" />
        </div>
      }
    } @else {
      <div class="empty">
        @if (info().lastError) {
          <span class="warn">Keine Termine – {{ info().lastError }}</span>
        } @else {
          Warte auf die ersten Termine …
        }
      </div>
    }
  `,
  styles: `
    :host {
      flex: 1;
      min-height: 0;
      display: flex;
      flex-direction: column;
      gap: 32px;
    }
    .warn {
      color: var(--warn);
    }
    .demo {
      color: var(--c2);
    }
    .calendar {
      margin-right: 24px;
    }
    .dot {
      display: inline-block;
      width: 14px;
      height: 14px;
      margin-right: 10px;
      border-radius: 7px;
    }
    .body {
      flex: 1;
      min-height: 0;
      display: grid;
      grid-template: minmax(0, 1fr) / minmax(0, 1fr) 560px;
      gap: var(--gap-panels);
    }
    .range {
      min-width: 0;
      min-height: 0;
      padding: 24px 28px 28px;
      display: flex;
      flex-direction: column;
    }
    .empty {
      flex: 1;
      display: flex;
      align-items: center;
      justify-content: center;
      font-size: var(--fs-title);
      color: var(--muted);
    }
    /* Kompakt: Karten so hoch wie ihr Inhalt, zu zweit nebeneinander, auf dem Handy untereinander */
    @container stage (max-width: 1700px) {
      :host {
        flex: none;
        gap: 24px;
      }
      .body {
        flex: none;
        grid-template: none / minmax(0, 1fr);
      }
      .empty {
        padding: 80px 0;
        text-align: center;
      }
    }
    @container stage (max-width: 1200px) {
      .range {
        padding: 20px;
      }
      .calendar {
        display: inline-block;
      }
    }
  `,
})
export class CalendarDetail {
  private readonly clock = inject(Clock);
  private readonly months = inject(Months);

  readonly info = input.required<PluginInfo>();
  readonly data = input<CalendarMonthData | null>(null);

  /** Beim Öffnen immer die Woche. */
  protected readonly view = signal<CalendarViewKind>('week');

  /** Angetippter Tag; `null` = heute, auch wenn der Tag wechselt. Gezeigt wird immer seine Woche bzw. sein Monat. */
  protected readonly chosen = signal<string | null>(null);

  protected readonly today = computed(() => dayKey(this.clock.now()));
  protected readonly day = computed(() => this.chosen() ?? this.today());
  protected readonly month = computed(() => this.day().slice(0, 7));
  protected readonly monday = computed(() => weekStart(this.day()));
  protected readonly week = computed(() => weekNumber(this.day()));
  protected readonly minMonth = computed(() => shiftMonth(this.today().slice(0, 7), -MAX_MONTHS));
  protected readonly maxMonth = computed(() => shiftMonth(this.today().slice(0, 7), MAX_MONTHS));

  protected readonly title = computed(() =>
    this.view() === 'week'
      ? `${dateText(this.monday()).slice(0, 6)} – ${dateText(shiftDay(this.monday(), 6))}`
      : monthText(this.month()),
  );

  /** Ziel der Pfeile: der erste Tag der vorigen bzw. nächsten Woche oder des Monats. */
  protected readonly previous = computed(() => this.target(-1));
  protected readonly next = computed(() => this.target(1));

  protected readonly events = computed(() => this.eventsOf(this.month()));
  /**
   * Jeder Monat enthält alle Wochen, die ihn berühren. Reicht die Woche in einen Monat, der noch lädt, bleibt sie dank des
   * anderen stehen.
   */
  protected readonly weekEvents = computed(
    () => this.events() ?? this.eventsOf(this.monday().slice(0, 7)) ?? this.eventsOf(shiftDay(this.monday(), 6).slice(0, 7)),
  );
  protected readonly failed = computed(() => !this.events() && this.months.failed(this.month()));

  protected readonly legend = computed(() => {
    const calendars = this.data()?.calendars ?? [];
    return calendars.map((c) => ({ ...c, color: calendarColor(calendars, c.id) }));
  });

  constructor() {
    effect(() => {
      const month = this.month();
      const data = this.data();
      const id = this.info().id;
      if (data && data.source !== 'None' && data.month !== month) {
        untracked(() => void this.months.load(id, month, data.fetchedAt));
      }
    });
  }

  /** Blättert um eine Woche oder einen Monat und wählt dort den ersten Tag, in der aktuellen Woche bzw. im Monat heute. */
  protected turn(direction: 1 | -1): void {
    const day = direction < 0 ? this.previous() : this.next();
    const current = this.view() === 'week' ? weekStart(this.today()) : `${this.today().slice(0, 7)}-01`;
    this.chosen.set(day === current ? null : day);
  }

  private target(direction: 1 | -1): string {
    return this.view() === 'week' ? shiftDay(this.monday(), 7 * direction) : `${shiftMonth(this.month(), direction)}-01`;
  }

  /** Der aktuelle Monat kommt mit den Detaildaten, andere lädt {@link Months}. */
  private eventsOf(month: string) {
    const data = this.data();
    return (data?.month === month ? data : this.months.get(month))?.events ?? null;
  }
}
