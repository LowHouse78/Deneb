import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { Icon, dateText, monthDays, monthText, shiftMonth } from '@deneb/core';

/** So weit zurück nimmt der Host Tage an (`PvPlugin.MaxYearsBack`). */
const MAX_YEARS_BACK = 20;

/**
 * Kalender zum Auswählen eines Tages, mittig über der abgedunkelten Ansicht. ‹ › blättert Monate, « » Jahre; Tage in der
 * Zukunft sind gesperrt. Antippen eines Tages wählt ihn, daneben tippen oder Escape schließt ohne Auswahl.
 *
 * Kein `<dialog>`: Dessen oberste Ebene würde die Skalierung der Bühne (`Stage`) nicht mitmachen. `position: fixed`
 * bezieht sich dagegen auf die skalierte Bühne.
 */
@Component({
  selector: 'dn-pv-day-calendar',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(click)': 'backdrop($event)',
    '(document:keydown.escape)': 'closed.emit()',
  },
  template: `
    <div class="panel" role="dialog" aria-modal="true" aria-label="Datum wählen">
      <div class="head">
        <button type="button" class="icon-button" aria-label="Voriges Jahr" [disabled]="month() <= minMonth()" (click)="move(-12)">
          <dn-icon name="chevrons-left" [size]="36" [stroke]="2.2" />
        </button>
        <button type="button" class="icon-button" aria-label="Voriger Monat" [disabled]="month() <= minMonth()" (click)="move(-1)">
          <dn-icon name="chevron-left" [size]="36" [stroke]="2.2" />
        </button>
        <div class="month" aria-live="polite">{{ title() }}</div>
        <button type="button" class="icon-button" aria-label="Nächster Monat" [disabled]="month() >= maxMonth()" (click)="move(1)">
          <dn-icon name="chevron-right" [size]="36" [stroke]="2.2" />
        </button>
        <button type="button" class="icon-button" aria-label="Nächstes Jahr" [disabled]="month() >= maxMonth()" (click)="move(12)">
          <dn-icon name="chevrons-right" [size]="36" [stroke]="2.2" />
        </button>
      </div>
      <div class="grid weekdays" aria-hidden="true">
        @for (name of weekdays; track name) {
          <span>{{ name }}</span>
        }
      </div>
      <div class="grid days">
        @for (cell of cells(); track $index) {
          @if (cell) {
            <button
              type="button"
              [class.today]="cell.day === today()"
              [attr.aria-label]="cell.label"
              [attr.aria-pressed]="cell.day === day()"
              [attr.aria-current]="cell.day === today() ? 'date' : null"
              [disabled]="cell.disabled"
              (click)="selectDay.emit(cell.day)"
            >
              {{ cell.number }}
            </button>
          } @else {
            <span></span>
          }
        }
      </div>
    </div>
  `,
  styles: `
    :host {
      position: fixed;
      inset: 0;
      z-index: 10;
      display: grid;
      place-items: center;
      background: rgba(0, 0, 0, 0.6);
    }
    .panel {
      padding: 32px 36px 36px;
      background: var(--panel);
      border: 1px solid var(--line);
      border-radius: var(--radius-card);
    }
    .head {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .month {
      flex: 1;
      text-align: center;
      font-family: var(--font-display);
      font-size: var(--fs-title);
      font-weight: 600;
      white-space: nowrap;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(7, var(--touch-min));
      gap: 8px;
    }
    .weekdays {
      margin: 20px 0 10px;
      text-align: center;
      font-size: 22px;
      color: var(--muted);
    }
    /* immer sechs Wochen: Die Pfeile bleiben beim Blättern an ihrem Platz */
    .days {
      grid-template-rows: repeat(6, var(--touch-min));
    }
    .days button {
      padding: 0;
      border: 1px solid transparent;
      border-radius: var(--radius-field);
      background: var(--panel2);
      font-size: 28px;
      font-weight: 500;
      font-variant-numeric: tabular-nums;
    }
    .days button.today {
      border: 3px solid var(--c1);
    }
    .days button:active {
      background: var(--line);
    }
    .days button[aria-pressed='true'] {
      background: var(--text);
      color: var(--bg);
      font-weight: 600;
    }
    .days button:disabled {
      background: transparent;
      color: var(--muted);
      opacity: 0.4;
      cursor: default;
    }
    .icon-button:disabled {
      color: var(--muted);
      opacity: 0.4;
    }
    @container stage (max-width: 1700px) {
      :host {
        align-items: safe center;
        overflow-y: auto;
      }
      .panel {
        --touch-min: 72px;
        padding: 24px 18px;
      }
    }
  `,
})
export class DayCalendar {
  /** Gewählter Tag; sein Monat ist beim Öffnen zu sehen. */
  readonly day = input.required<string>();
  /** Heute = letzter wählbarer Tag. */
  readonly today = input.required<string>();
  readonly selectDay = output<string>();
  readonly closed = output<void>();

  protected readonly weekdays = ['Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa', 'So'];
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly moved = signal<string | null>(null);

  /** Gezeigter Monat „2026-12“. */
  protected readonly month = computed(() => this.moved() ?? this.day().slice(0, 7));
  protected readonly maxMonth = computed(() => this.today().slice(0, 7));
  /** Der angebrochene erste Monat bleibt weg: Dann ist jeder Tag eines gezeigten Monats abrufbar. */
  protected readonly minMonth = computed(() => shiftMonth(this.maxMonth(), 1 - 12 * MAX_YEARS_BACK));
  protected readonly title = computed(() => monthText(this.month()));

  protected readonly cells = computed(() =>
    monthDays(this.month()).map((day) =>
      day === null ? null : { day, number: Number(day.slice(8)), label: dateText(day), disabled: day > this.today() },
    ),
  );

  constructor() {
    afterNextRender(() => this.host.querySelector<HTMLElement>('[aria-pressed="true"]')?.focus());
  }

  protected move(months: number): void {
    const target = shiftMonth(this.month(), months);
    this.moved.set(target < this.minMonth() ? this.minMonth() : target > this.maxMonth() ? this.maxMonth() : target);
  }

  protected backdrop(event: Event): void {
    if (event.target === this.host) {
      this.closed.emit();
    }
  }
}
