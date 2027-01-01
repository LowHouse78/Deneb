import { ChangeDetectionStrategy, Component, ElementRef, computed, input, output, signal, viewChild } from '@angular/core';
import { Icon, dateText, dayTitle, shiftDay } from '@deneb/core';
import { DayCalendar } from './day-calendar';

/**
 * Blättern zwischen Tagen: ‹ früher, › später (gesperrt bei heute), dazwischen Wochentag und Datum.
 * Antippen des Datums öffnet einen Kalender. Auf einem vergangenen Tag führt links davon „Heute“ direkt zurück. Tage als „2026-12-17“ (Berlin).
 */
@Component({
  selector: 'dn-pv-day-nav',
  imports: [Icon, DayCalendar],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (day() !== today()) {
      <button type="button" class="back" (click)="selectDay.emit(today())">Heute</button>
    }
    <button type="button" class="icon-button" aria-label="Früherer Tag" (click)="step(-1)">
      <dn-icon name="chevron-left" [size]="36" [stroke]="2.2" />
    </button>
    <button
      #label
      type="button"
      class="label"
      title="Datum wählen"
      aria-haspopup="dialog"
      aria-live="polite"
      [attr.aria-expanded]="open()"
      (click)="open.set(true)"
    >
      <span class="title">{{ title() }}</span>
      <span class="date">{{ date() }}</span>
    </button>
    <button type="button" class="icon-button" aria-label="Späterer Tag" [disabled]="day() >= today()" (click)="step(1)">
      <dn-icon name="chevron-right" [size]="36" [stroke]="2.2" />
    </button>
    @if (open()) {
      <dn-pv-day-calendar [day]="day()" [today]="today()" (selectDay)="pick($event)" (closed)="close()" />
    }
  `,
  styles: `
    :host {
      flex: none;
      display: flex;
      align-items: center;
      gap: 8px;
    }
    /* feste Breite: Die Tasten bleiben beim Blättern an ihrem Platz */
    .label {
      box-sizing: border-box;
      width: 172px;
      height: var(--touch-min);
      padding: 0;
      border: 1px solid var(--line);
      border-radius: var(--radius-button);
      background: transparent;
      text-align: center;
      white-space: nowrap;
      font-variant-numeric: tabular-nums;
    }
    .label:active,
    .label[aria-expanded='true'] {
      background: var(--panel2);
    }
    .label span {
      display: block;
    }
    .title {
      font-family: var(--font-display);
      font-size: 26px;
      font-weight: 600;
      line-height: 1.15;
    }
    .date {
      margin-top: 2px;
      font-size: 22px;
      color: var(--muted);
    }
    .back {
      height: var(--touch-min);
      padding: 0 22px;
      margin-right: 4px;
      border: 1px solid var(--line);
      border-radius: var(--radius-button);
      background: transparent;
      color: var(--text);
      font: inherit;
      font-size: 24px;
      font-weight: 600;
    }
    .back:active {
      background: var(--panel2);
    }
    .icon-button:disabled {
      color: var(--muted);
      opacity: 0.4;
    }
    @container stage (max-width: 1200px) {
      .label {
        flex: 1;
        width: auto;
      }
    }
  `,
})
export class DayNav {
  readonly day = input.required<string>();
  readonly today = input.required<string>();
  readonly selectDay = output<string>();

  protected readonly title = computed(() => dayTitle(this.day(), this.today()));
  protected readonly date = computed(() => dateText(this.day()));

  protected readonly open = signal(false);
  private readonly label = viewChild.required<ElementRef<HTMLElement>>('label');

  protected pick(day: string): void {
    this.close();
    if (day !== this.day()) {
      this.selectDay.emit(day);
    }
  }

  protected close(): void {
    this.open.set(false);
    this.label().nativeElement.focus();
  }

  protected step(days: number): void {
    this.selectDay.emit(shiftDay(this.day(), days));
  }
}
