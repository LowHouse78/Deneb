import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '@deneb/core';

export type CalendarViewKind = 'week' | 'month';

/** Kopf über Woche und Monat: Zeitraum, „Heute“, Pfeile und dazwischen der Umschalter der Ansicht. */
@Component({
  selector: 'dn-calendar-head',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="title">
      <h2 aria-live="polite">{{ title() }}</h2>
      @if (failed()) {
        <div class="failed">Konnte nicht geladen werden</div>
      } @else if (subtitle()) {
        <div>{{ subtitle() }}</div>
      }
    </div>
    @if (showToday()) {
      <button type="button" class="today-button" (click)="goToday.emit()">Heute</button>
    }
    <button
      type="button"
      class="icon-button"
      [attr.aria-label]="view() === 'week' ? 'Vorige Woche' : 'Voriger Monat'"
      [disabled]="!canGoBack()"
      (click)="turn.emit(-1)"
    >
      <dn-icon name="chevron-left" [size]="36" [stroke]="2.2" />
    </button>
    <button
      type="button"
      class="view-button"
      [attr.aria-label]="view() === 'week' ? 'Zur Monatsansicht' : 'Zur Wochenansicht'"
      (click)="switchView.emit()"
    >
      <span [class.active]="view() === 'week'">Woche</span>
      <span [class.active]="view() === 'month'">Monat</span>
    </button>
    <button
      type="button"
      class="icon-button"
      [attr.aria-label]="view() === 'week' ? 'Nächste Woche' : 'Nächster Monat'"
      [disabled]="!canGoForward()"
      (click)="turn.emit(1)"
    >
      <dn-icon name="chevron-right" [size]="36" [stroke]="2.2" />
    </button>
  `,
  styles: `
    :host {
      display: flex;
      align-items: center;
      gap: 12px;
      min-height: var(--touch-min);
    }
    .title {
      flex: 1;
      min-width: 0;
      font-size: 22px;
      line-height: 28px;
      color: var(--muted);
    }
    h2 {
      margin: 0;
      font-family: var(--font-display);
      font-size: 40px;
      line-height: 48px;
      font-weight: 600;
      letter-spacing: -0.01em;
      white-space: nowrap;
      color: var(--text);
    }
    .failed {
      color: var(--warn);
    }
    .today-button {
      height: var(--touch-min);
      padding: 0 30px;
      border: 1px solid var(--line);
      border-radius: var(--radius-button);
      background: transparent;
      font-weight: 500;
    }
    .today-button:active {
      background: var(--panel2);
    }
    .icon-button:disabled {
      color: var(--muted);
      opacity: 0.4;
    }
    .view-button {
      height: var(--touch-min);
      box-sizing: border-box;
      padding: 8px;
      border: 1px solid var(--line);
      border-radius: var(--radius-button);
      background: transparent;
      display: flex;
      font-weight: 500;
      color: var(--muted);
    }
    .view-button > span {
      height: 100%;
      padding: 0 24px;
      border-radius: 14px;
      display: flex;
      align-items: center;
    }
    .view-button > .active {
      background: var(--text);
      color: var(--bg);
    }
    /* Handy: Zeitraum in eigener Zeile, darunter die Knöpfe; „Heute“ rechts, damit die Pfeile an ihrem Platz bleiben */
    @container stage (max-width: 1200px) {
      :host {
        flex-wrap: wrap;
      }
      .title {
        flex: none;
        width: 100%;
      }
      h2 {
        font-size: 36px;
      }
      .today-button {
        order: 1;
        margin-left: auto;
        padding: 0 22px;
      }
      .view-button > span {
        padding: 0 18px;
      }
    }
  `,
})
export class CalendarHead {
  readonly view = input.required<CalendarViewKind>();
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
  readonly failed = input(false);
  readonly showToday = input(false);
  readonly canGoBack = input(true);
  readonly canGoForward = input(true);

  readonly turn = output<1 | -1>();
  readonly switchView = output<void>();
  readonly goToday = output<void>();
}
