import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { Clock, dayKey, monthGrid } from '@deneb/core';
import { calendarColor, dayAria, eventsByDay, isOver } from '../events';
import { CalendarEvent, CalendarInfo } from '../models';

/** So viele Zeilen passen unter die Tageszahl. */
const LINES = 2;

/** Monatsblatt: sechs Wochen, je Tag bis zu zwei Termine. Antippen wählt den Tag für die Tagesliste. */
@Component({
  selector: 'dn-calendar-month-view',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="weekdays" aria-hidden="true">
      @for (name of weekdays; track name) {
        <span>{{ name }}</span>
      }
    </div>
    <div class="days" [class.loading]="!events() && !failed()">
      @for (cell of cells(); track cell.day) {
        <button
          type="button"
          class="day"
          [class.outside]="cell.outside"
          [attr.aria-label]="cell.label"
          [attr.aria-pressed]="cell.day === day()"
          [attr.aria-current]="cell.day === today() ? 'date' : null"
          (click)="selectDay.emit(cell.day)"
        >
          <span class="number">{{ cell.number }}</span>
          @for (line of cell.lines; track line.id) {
            <span class="line" [class.whole]="line.allDay" [class.over]="line.over" [style.--k]="line.color">{{ line.title }}</span>
          }
          @if (cell.more) {
            <span class="more">+{{ cell.more }}<span class="word"> weitere</span></span>
          }
        </button>
      }
    </div>
  `,
  styles: `
    :host {
      flex: 1;
      min-height: 0;
      display: flex;
      flex-direction: column;
    }
    .weekdays,
    .days {
      display: grid;
      grid-template-columns: repeat(7, minmax(0, 1fr));
      gap: 8px;
    }
    .weekdays {
      margin: 14px 0 8px;
      padding-left: 14px;
      font-size: 22px;
      color: var(--muted);
    }
    .days {
      flex: 1;
      min-height: 0;
      grid-template-rows: repeat(6, minmax(0, 1fr));
      transition: opacity 0.2s;
    }
    .days.loading {
      opacity: 0.6;
    }
    .day {
      min-width: 0;
      box-sizing: border-box;
      padding: 5px 8px;
      border: 3px solid transparent;
      border-radius: var(--radius-field);
      background: var(--panel2);
      display: flex;
      flex-direction: column;
      gap: 3px;
      text-align: left;
      font-size: 22px;
      line-height: 28px;
      overflow: hidden;
    }
    .day.outside {
      background: transparent;
    }
    .day.outside > * {
      opacity: 0.5;
    }
    .day:active {
      background: var(--line);
    }
    .day[aria-pressed='true'] {
      border-color: var(--c1);
    }
    .number {
      flex: none;
      align-self: flex-start;
      min-width: 34px;
      box-sizing: border-box;
      padding: 0 6px;
      border-radius: 17px;
      font-size: 24px;
      line-height: 34px;
      font-weight: 600;
      text-align: center;
    }
    .day[aria-current] .number {
      background: var(--c1);
      color: var(--onAccent);
    }
    .line,
    .more {
      flex: none;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .line {
      padding-left: 7px;
      border-left: 5px solid var(--k);
      border-radius: 4px;
    }
    .line.whole {
      background: color-mix(in srgb, var(--k) 28%, transparent);
    }
    .line.over {
      color: var(--muted);
    }
    .more {
      padding-left: 12px;
      color: var(--muted);
    }
    @container stage (max-width: 1700px) {
      .days {
        flex: none;
        grid-template-rows: repeat(6, 116px);
      }
    }
    /* Handy: Termine nur als farbige Striche, ihre Titel stehen in der Tagesliste darunter */
    @container stage (max-width: 1200px) {
      .weekdays,
      .days {
        gap: 6px;
      }
      .weekdays {
        padding-left: 0;
        text-align: center;
      }
      .days {
        grid-template-rows: repeat(6, 96px);
      }
      .day {
        padding: 4px;
        gap: 5px;
      }
      .number {
        align-self: center;
      }
      .line,
      .line.whole,
      .line.over {
        height: 8px;
        margin: 0 4px;
        padding: 0;
        border: 0;
        background: var(--k);
        color: transparent;
        font-size: 0;
      }
      .line.over {
        opacity: 0.45;
      }
      .more {
        padding: 0;
        line-height: 24px;
        text-align: center;
      }
      .word {
        display: none;
      }
    }
  `,
})
export class MonthView {
  private readonly clock = inject(Clock);

  /** Gezeigter Monat „2026-12“. */
  readonly month = input.required<string>();
  /** Gewählter Tag. */
  readonly day = input.required<string>();
  readonly calendars = input.required<readonly CalendarInfo[]>();
  /** `null`, solange der Monat lädt. */
  readonly events = input.required<readonly CalendarEvent[] | null>();
  readonly failed = input(false);

  readonly selectDay = output<string>();

  protected readonly weekdays = ['Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa', 'So'];
  protected readonly today = computed(() => dayKey(this.clock.now()));

  protected readonly cells = computed(() => {
    const days = monthGrid(this.month());
    const byDay = eventsByDay(this.events() ?? [], days[0], days[days.length - 1]);
    const now = this.clock.now();
    return days.map((day) => {
      const events = byDay.get(day) ?? [];
      const shown = events.length > LINES ? LINES - 1 : events.length;
      return {
        day,
        number: Number(day.slice(8)),
        outside: !day.startsWith(this.month()),
        label: dayAria(day, this.today(), events.length),
        lines: events.slice(0, shown).map((e) => ({
          id: e.id,
          title: e.title,
          allDay: e.allDay,
          over: isOver(e, now),
          color: calendarColor(this.calendars(), e.calendarId),
        })),
        more: events.length - shown,
      };
    });
  });
}
