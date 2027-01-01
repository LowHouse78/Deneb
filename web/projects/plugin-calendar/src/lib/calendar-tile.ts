import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Chip, Clock, PluginInfo, TileHeader, TileMore, dayKey, formatTime, formatTimeOrDay } from '@deneb/core';
import { calendarColor, calendarName, dayLabel, untilText, upcoming, whenLabel, failureText } from './events';
import { CalendarTileData } from './models';

/** So viele Termine stehen rechts neben dem nächsten. */
const FOLLOWING = 3;

interface Row {
  readonly id: string;
  /** Überschrift vor dem ersten Termin eines Tages; heute braucht keine. */
  readonly day: string | null;
  /** `null` bei ganztägigen Terminen: Der Platz gehört dem Titel. */
  readonly time: string | null;
  readonly title: string;
  readonly color: string;
}

/** Kachel 2 × 1: links der nächste Termin groß, rechts die drei folgenden, auch über Mitternacht hinaus. */
@Component({
  selector: 'dn-calendar-tile',
  imports: [Chip, TileHeader, TileMore],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dn-tile-header icon="calendar" [title]="info().name">
      @if (data()?.source === 'Demo') {<span class="demo">Demo-Daten</span> · }{{ subtitle() }}@if (failure(); as failure) { · <span class="warn">{{ failure }}</span>}
      @if (next()?.calendar; as calendar) {
        <dn-chip [dot]="false"><span class="dot" [style.background]="next()!.color"></span>{{ calendar }}</dn-chip>
      }
    </dn-tile-header>

    @if (next(); as next) {
      <div class="body">
        <div class="next">
          <div class="when" [class.now]="next.running">{{ next.when }}</div>
          <div class="time" [class.words]="next.allDay">{{ next.time }}</div>
          <div class="title">{{ next.title }}</div>
          @if (next.more) {
            <div class="more">{{ next.more }}</div>
          }
        </div>
        @if (rows().length) {
          <div class="following">
            @for (row of rows(); track row.id) {
              @if (row.day) {
                <div class="day">{{ row.day }}</div>
              }
              <div class="row">
                <span class="bar" [style.background]="row.color"></span>
                @if (row.time) {
                  <span class="row-time">{{ row.time }}</span>
                }
                <span class="row-title">{{ row.title }}</span>
              </div>
            }
          </div>
        }
      </div>
    } @else {
      <div class="empty">
        @if (data(); as data) {
          @if (data.source === 'None') {
            Noch kein Kalender eingerichtet
          } @else if (failure(); as failure) {
            <span class="warn">{{ failure }}</span>
          } @else {
            Keine Termine in den nächsten 30 Tagen
          }
        } @else if (info().lastError) {
          <span class="warn">Keine Termine – {{ info().lastError }}</span>
        } @else {
          Warte auf die ersten Termine …
        }
      </div>
    }

    <dn-tile-more />
  `,
  styles: `
    :host {
      flex: 1;
      min-height: 0;
      display: flex;
      flex-direction: column;
      gap: 24px;
    }
    .warn {
      color: var(--warn);
    }
    .demo {
      color: var(--c2);
    }
    .dot {
      width: 14px;
      height: 14px;
      border-radius: 7px;
    }
    .body {
      flex: 1;
      min-height: 0;
      display: grid;
      grid-template-columns: minmax(0, 0.8fr) minmax(0, 1fr);
      align-items: center;
      gap: 32px;
    }
    .body > :only-child {
      grid-column: 1 / -1;
    }
    .when {
      font-size: 24px;
      font-weight: 600;
      color: var(--c1);
    }
    .when.now {
      color: var(--ok);
    }
    .time {
      font-family: var(--font-display);
      font-size: 84px;
      font-weight: 600;
      letter-spacing: -0.03em;
      line-height: 1.05;
    }
    .time.words {
      font-size: 56px;
      line-height: 1.3;
    }
    .title {
      margin-top: 4px;
      font-size: 30px;
      font-weight: 600;
      line-height: 1.25;
    }
    .more {
      margin-top: 4px;
      font-size: 22px;
      color: var(--muted);
    }
    .title,
    .more,
    .row-title {
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .following {
      min-width: 0;
      padding-left: 32px;
      border-left: 1px solid var(--line);
      display: flex;
      flex-direction: column;
      gap: 6px;
    }
    .day {
      font-size: 22px;
      line-height: 27px;
      color: var(--muted);
    }
    .row {
      display: flex;
      align-items: center;
      gap: 14px;
      font-size: 26px;
      line-height: 34px;
    }
    .bar {
      width: 6px;
      height: 28px;
      flex: none;
      border-radius: 3px;
    }
    .row-time {
      flex: none;
      font-weight: 600;
    }
    .empty {
      flex: 1;
      display: flex;
      align-items: center;
      justify-content: center;
      text-align: center;
      font-size: var(--fs-body);
      color: var(--muted);
    }
    /* Kompakt: folgende Termine unter dem nächsten */
    @container stage (max-width: 1700px) {
      .body {
        grid-template-columns: minmax(0, 1fr);
        gap: 24px;
      }
      .following {
        padding: 20px 0 0;
        border-left: 0;
        border-top: 1px solid var(--line);
        gap: 10px;
      }
      .title,
      .more {
        white-space: normal;
      }
    }
  `,
})
export class CalendarTile {
  private readonly clock = inject(Clock);

  readonly info = input.required<PluginInfo>();
  readonly data = input<CalendarTileData | null>(null);

  private readonly upcoming = computed(() => upcoming(this.data()?.events ?? [], this.clock.now(), FOLLOWING));

  protected readonly failure = computed(() =>
    this.info().lastError ? 'Abruf fehlgeschlagen' : failureText(this.data()?.calendars ?? []),
  );

  protected readonly subtitle = computed(() => {
    const data = this.data();
    const at = this.info().lastRefresh ?? data?.fetchedAt;
    const fetched = at ? `Abgerufen ${formatTimeOrDay(at, this.clock.now())}` : 'Noch nicht abgerufen';
    // Demo-Termine werden nicht abgerufen; die Zeit hätte neben „Demo-Daten“ auch keinen Platz
    const parts = data?.source === 'Demo' ? [] : [fetched];
    // Eine Störung ist wichtiger als die Anzahl, für beides fehlt der Platz
    if (data && data.source !== 'None' && !this.failure()) {
      const n = this.upcoming().today;
      parts.push(n === 0 ? 'heute nichts mehr' : n === 1 ? 'heute noch 1 Termin' : `heute noch ${n} Termine`);
    }
    return parts.join(' · ');
  });

  protected readonly next = computed(() => {
    const event = this.upcoming().next;
    if (!event) {
      return null;
    }
    const now = this.clock.now();
    const calendars = this.data()?.calendars ?? [];
    const when = whenLabel(event, now);
    return {
      when,
      running: when === 'Jetzt',
      allDay: event.allDay,
      time: event.start ? formatTime(event.start) : 'Ganztägig',
      title: event.title,
      more: [untilText(event, now), event.location].filter(Boolean).join(' · '),
      calendar: calendarName(calendars, event.calendarId),
      color: calendarColor(calendars, event.calendarId),
    };
  });

  protected readonly rows = computed<Row[]>(() => {
    const now = this.clock.now();
    const today = dayKey(now);
    let previous = today;
    return this.upcoming().following.map((event) => {
      const day = event.firstDay < today ? today : event.firstDay;
      const heading = day === previous ? null : dayLabel(day, now);
      previous = day;
      return {
        id: event.id,
        day: heading,
        time: event.start && formatTime(event.start),
        title: event.title,
        color: calendarColor(this.data()?.calendars ?? [], event.calendarId),
      };
    });
  });
}
