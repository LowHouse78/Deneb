import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { Clock, dayKey, shiftDay } from '@deneb/core';
import { calendarColor, dayAria, eventsByDay, isOver } from '../events';
import { CalendarEvent, CalendarInfo } from '../models';
import { GRID_LINES, layoutWeek, minuteOfDay } from './week-layout';

const WEEKDAYS = ['Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa', 'So'];

/** Mehr Stunden als das: Nur jede zweite wird beschriftet. */
const MAX_LABELS = 17;

/**
 * Woche als Stundenraster, ganztägige Termine darüber. Das Raster passt immer ganz auf die Karte und wird bei frühen oder
 * späten Terminen feiner. Antippen einer Spalte wählt den Tag für die Tagesliste, dort stehen Zeiten und Orte.
 */
@Component({
  selector: 'dn-calendar-week-view',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.loading]': '!events() && !failed()', '[style.--lanes]': 'layout().lanes' },
  template: `
    @for (column of columns(); track column.day; let i = $index) {
      <button
        type="button"
        class="day"
        [style.grid-column]="i + 2"
        [attr.aria-label]="column.label"
        [attr.aria-pressed]="column.day === day()"
        [attr.aria-current]="column.day === today() ? 'date' : null"
        (click)="selectDay.emit(column.day)"
      >
        <span class="weekday">{{ column.weekday }}</span>
        <span class="number">{{ column.number }}</span>
      </button>
    }

    <div class="whole-days">
      @for (bar of bars(); track bar.id) {
        <span
          class="bar"
          [class.over]="bar.over"
          [style.--k]="bar.color"
          [style.grid-column]="bar.columns"
          [style.grid-row]="bar.row"
          >{{ bar.title }}</span
        >
      }
      @for (count of layout().hidden; track $index) {
        @if (count) {
          <span class="more" [style.grid-column]="$index + 1" [style.grid-row]="layout().lanes">+{{ count }}</span>
        }
      }
    </div>

    <div class="axis" aria-hidden="true">
      @for (hour of hours(); track hour.text) {
        <span [style.top.%]="hour.top">{{ hour.text }}</span>
      }
    </div>
    <div class="times">
      @for (hour of hours(); track hour.text) {
        <span class="hour" [style.top.%]="hour.top"></span>
      }
      @for (block of blocks(); track block.id) {
        <span
          class="block"
          [class.single]="block.single"
          [class.over]="block.over"
          [style.--k]="block.color"
          [style.--day]="block.day"
          [style.--left]="block.left / 100"
          [style.--width]="block.width / 100"
          [style.top.%]="block.top"
          [style.height.%]="block.height"
          ><span class="text">{{ block.title }}</span></span
        >
      }
      @if (now(); as now) {
        <span class="now" [style.--day]="now.day" [style.top.%]="now.top"></span>
      }
    </div>
  `,
  styles: `
    :host {
      --gap: 5px;
      flex: 1;
      min-height: 0;
      margin-top: 16px;
      display: grid;
      grid-template-columns: 30px repeat(7, minmax(0, 1fr));
      grid-template-rows: 56px calc(var(--lanes) * 34px) minmax(0, 1fr);
      column-gap: var(--gap);
      font-size: 22px;
      line-height: 26px;
      transition: opacity 0.2s;
    }
    :host(.loading) {
      opacity: 0.6;
    }
    /* Die ganze Spalte ist die Touch-Fläche; Termine liegen darüber und lassen das Tippen durch. */
    .day {
      grid-row: 1 / -1;
      min-width: 0;
      box-sizing: border-box;
      padding: 7px 8px;
      border: 3px solid transparent;
      border-radius: var(--radius-field);
      background: var(--panel2);
      display: flex;
      align-items: flex-start;
      justify-content: center;
      gap: 6px;
      font-size: 24px;
      line-height: 34px;
    }
    .day:active {
      background: var(--line);
    }
    .day[aria-pressed='true'] {
      border-color: var(--c1);
    }
    .weekday {
      font-size: 22px;
      color: var(--muted);
    }
    .number {
      min-width: 34px;
      box-sizing: border-box;
      padding: 0 6px;
      border-radius: 17px;
      font-weight: 600;
      text-align: center;
    }
    .day[aria-current] .number {
      background: var(--c1);
      color: var(--onAccent);
    }
    .whole-days,
    .times {
      grid-column: 2 / -1;
      min-width: 0;
      pointer-events: none;
    }
    .whole-days {
      grid-row: 2;
      display: grid;
      grid-template-columns: repeat(7, minmax(0, 1fr));
      grid-auto-rows: 34px;
      column-gap: var(--gap);
    }
    .bar,
    .more {
      min-width: 0;
      height: 30px;
      box-sizing: border-box;
      margin: 0 4px;
      padding: 0 6px;
      line-height: 30px;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .bar,
    .block {
      border-left: 5px solid var(--k);
      border-radius: 4px;
      background: color-mix(in srgb, var(--k) 28%, var(--panel2));
    }
    .bar.over,
    .block.over,
    .more {
      color: var(--muted);
    }
    .axis,
    .times {
      grid-row: 3;
      position: relative;
      margin: 14px 0;
    }
    .axis {
      grid-column: 1;
      color: var(--muted);
    }
    .axis > span {
      position: absolute;
      right: 0;
      transform: translateY(-50%);
    }
    .hour {
      position: absolute;
      left: 0;
      right: 0;
      height: 1px;
      background: var(--line);
    }
    .block,
    .now {
      --column: calc((100% - 6 * var(--gap)) / 7);
      --inner: calc(var(--column) - 8px);
      position: absolute;
      left: calc(var(--day) * (var(--column) + var(--gap)) + 4px + var(--left, 0) * var(--inner));
      width: calc(var(--width, 1) * var(--inner) - 2px);
    }
    .block {
      box-sizing: border-box;
      padding: 1px 0 1px 5px;
      border-top: 1px solid var(--panel2);
      border-bottom: 1px solid var(--panel2);
      overflow: hidden;
    }
    /* Nur ganze Zeilen zeigen */
    .text {
      display: block;
      max-height: max(26px, round(down, 100%, 26px));
      overflow: hidden;
      overflow-wrap: anywhere;
      hyphens: auto;
    }
    .single > .text {
      white-space: nowrap;
      text-overflow: ellipsis;
    }
    .now {
      height: 3px;
      margin-top: -1px;
      border-radius: 2px;
      background: var(--text);
    }
    @container stage (max-width: 1700px) {
      :host {
        flex: none;
        height: 640px;
      }
    }
    /* Handy: Wochentag über der Zahl; Termine nur als Anhalt, Einzelheiten stehen in der Tagesliste darunter */
    @container stage (max-width: 1200px) {
      :host {
        --gap: 4px;
        grid-template-rows: 80px calc(var(--lanes) * 34px) minmax(0, 1fr);
      }
      .day {
        flex-direction: column;
        align-items: center;
        justify-content: flex-start;
        gap: 0;
        padding: 5px 2px;
      }
      .weekday {
        line-height: 28px;
      }
      .bar,
      .more {
        margin: 0 2px;
        padding: 0 3px;
      }
      .block {
        padding-left: 2px;
        border-left-width: 4px;
      }
    }
  `,
})
export class WeekView {
  private readonly clock = inject(Clock);

  /** Montag der gezeigten Woche. */
  readonly monday = input.required<string>();
  /** Gewählter Tag. */
  readonly day = input.required<string>();
  readonly calendars = input.required<readonly CalendarInfo[]>();
  /** `null`, solange die Woche lädt. */
  readonly events = input.required<readonly CalendarEvent[] | null>();
  readonly failed = input(false);

  readonly selectDay = output<string>();

  protected readonly today = computed(() => dayKey(this.clock.now()));
  protected readonly layout = computed(() => layoutWeek(this.events() ?? [], this.monday()));

  protected readonly columns = computed(() => {
    const monday = this.monday();
    const byDay = eventsByDay(this.events() ?? [], monday, shiftDay(monday, 6));
    return WEEKDAYS.map((weekday, i) => {
      const day = shiftDay(monday, i);
      return { day, weekday, number: Number(day.slice(8)), label: dayAria(day, this.today(), byDay.get(day)?.length ?? 0) };
    });
  });

  protected readonly bars = computed(() =>
    this.layout().bars.map((bar) => ({
      ...this.look(bar.event),
      id: bar.event.id,
      columns: `${bar.from + 1} / ${bar.to + 2}`,
      row: bar.lane + 1,
    })),
  );

  protected readonly blocks = computed(() =>
    this.layout().blocks.map((block) => ({
      ...block,
      ...this.look(block.event),
      id: `${block.event.id}/${block.day}`,
      single: block.height < 200 / GRID_LINES,
    })),
  );

  protected readonly hours = computed(() => {
    const { firstHour, lastHour } = this.layout();
    const count = lastHour - firstHour;
    const step = count > MAX_LABELS ? 2 : 1;
    return Array.from({ length: Math.floor(count / step) + 1 }, (_, i) => ({
      text: `${firstHour + i * step}`,
      top: ((i * step) / count) * 100,
    }));
  });

  /** Linie bei der aktuellen Uhrzeit, wenn sie in Woche und Raster liegt. */
  protected readonly now = computed(() => {
    const day = this.columns().findIndex((c) => c.day === this.today());
    const { firstHour, lastHour } = this.layout();
    const top = ((minuteOfDay(this.clock.now()) / 60 - firstHour) / (lastHour - firstHour)) * 100;
    return day >= 0 && top >= 0 && top <= 100 ? { day, top } : null;
  });

  private look(event: CalendarEvent) {
    return { title: event.title, over: isOver(event, this.clock.now()), color: calendarColor(this.calendars(), event.calendarId) };
  }
}
