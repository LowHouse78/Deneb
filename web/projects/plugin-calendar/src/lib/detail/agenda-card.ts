import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, input, viewChild } from '@angular/core';
import { Clock, dayKey, dayTitle, formatDayHeading, shiftDay } from '@deneb/core';
import { calendarColor, calendarName, dayOfSpan, eventsByDay, isOver, shortDay, timesOn } from '../events';
import { CalendarEvent, CalendarInfo } from '../models';

/** So viele Tage nach dem gewählten stehen in der Liste (nur solche mit Terminen). */
const DAYS_AFTER = 14;

/** Tagesliste: der gewählte Tag (auch ohne Termine) und die Tage danach; scrollt in der Karte. */
@Component({
  selector: 'dn-calendar-agenda-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <div class="scroll" #list>
      @for (group of groups(); track group.day) {
        <section>
          <h3>{{ group.title }} <span>{{ group.date }}</span></h3>
          @for (event of group.events; track event.id) {
            <div class="event" [class.over]="event.over">
              <div class="times">
                <div>{{ event.from }}</div>
                @if (event.to) {
                  <div class="to">{{ event.to }}</div>
                }
              </div>
              <span class="bar" [style.background]="event.color"></span>
              <div class="what">
                <div class="title">{{ event.title }}</div>
                <div class="more">{{ event.more }}</div>
              </div>
            </div>
          } @empty {
            <div class="none">{{ emptyText() }}</div>
          }
        </section>
      }
    </div>
  `,
  styles: `
    :host {
      min-height: 0;
      padding: 28px 12px 28px 32px;
      display: flex;
    }
    .scroll {
      flex: 1;
      min-width: 0;
      padding-right: 20px;
    }
    section + section {
      margin-top: 32px;
    }
    h3 {
      margin: 0 0 6px;
      font-family: var(--font-display);
      font-size: 32px;
      font-weight: 600;
    }
    h3 span {
      margin-left: 8px;
      font-family: var(--font-body);
      font-size: 24px;
      font-weight: 400;
      color: var(--muted);
    }
    .event {
      display: grid;
      grid-template-columns: 112px 6px minmax(0, 1fr);
      gap: 18px;
      padding: 16px 0;
      border-bottom: 1px solid var(--grid);
    }
    .event:last-child {
      border-bottom: 0;
    }
    .event.over {
      opacity: 0.55;
    }
    .times {
      font-size: 22px;
      line-height: 32px;
      font-weight: 600;
    }
    .to {
      font-weight: 400;
      color: var(--muted);
    }
    .bar {
      border-radius: 3px;
    }
    .title {
      font-size: 26px;
      line-height: 32px;
      font-weight: 600;
      overflow-wrap: anywhere;
    }
    .more {
      margin-top: 2px;
      font-size: 22px;
      line-height: 30px;
      color: var(--muted);
      overflow-wrap: anywhere;
    }
    .none {
      padding: 12px 0;
      font-size: 24px;
      color: var(--muted);
    }
    @container stage (max-width: 1700px) {
      :host {
        padding: 28px;
      }
      .scroll {
        padding-right: 0;
      }
    }
  `,
})
export class AgendaCard {
  private readonly clock = inject(Clock);
  private readonly list = viewChild.required<ElementRef<HTMLElement>>('list');

  readonly day = input.required<string>();
  readonly calendars = input.required<readonly CalendarInfo[]>();
  /** `null`, solange der Monat fehlt. */
  readonly events = input.required<readonly CalendarEvent[] | null>();
  /** Der Monat ließ sich nicht laden. */
  readonly failed = input(false);

  protected readonly emptyText = computed(() => {
    if (this.events()) {
      return 'Keine Termine';
    }
    return this.failed() ? 'Termine nicht verfügbar' : 'Termine werden geladen …';
  });

  constructor() {
    // Neuer Tag: Liste von oben zeigen
    effect(() => {
      this.day();
      this.list().nativeElement.scrollTop = 0;
    });
  }

  protected readonly groups = computed(() => {
    const now = this.clock.now();
    const today = dayKey(now);
    const first = this.day();
    const byDay = eventsByDay(this.events() ?? [], first, shiftDay(first, DAYS_AFTER));
    const days = [...new Set([first, ...byDay.keys()])].sort();
    return days.map((day) => ({
      day,
      title: dayTitle(day, today),
      // „Heute Freitag, 25.12.“, aber „Montag 28.12.“
      date: Math.abs(Date.parse(day) - Date.parse(today)) <= 86_400_000 ? formatDayHeading(`${day}T12:00:00Z`, now) : shortDay(day, now),
      events: (byDay.get(day) ?? []).map((e) => ({
        id: e.id,
        title: e.title,
        ...timesOn(e, day),
        more: [dayOfSpan(e, day), e.location, calendarName(this.calendars(), e.calendarId)].filter(Boolean).join(' · '),
        color: calendarColor(this.calendars(), e.calendarId),
        over: isOver(e, now) || day < today,
      })),
    }));
  });
}
