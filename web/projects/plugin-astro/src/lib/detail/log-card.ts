import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { LogEntry } from './view-model';

/** StarMessage-Verlauf der Session, neueste zuerst; die Liste scrollt innerhalb der Karte. */
@Component({
  selector: 'dn-astro-log-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card panel' },
  styleUrls: ['./panel.css'],
  template: `
    <header class="panel-head">
      <div>
        <h3>StarMessage-Verlauf</h3>
        <p>In dieser Session gesendet</p>
      </div>
      <span class="count">{{ log().length === 1 ? '1 Nachricht' : log().length + ' Nachrichten' }}</span>
    </header>
    <ul class="scroll log">
      @for (e of log(); track e.n) {
        <li>
          <span class="n" [style.background]="e.color">{{ e.n }}</span>
          <div class="body">
            <div class="top">
              <span class="title">{{ e.title }}</span>
              <span class="time">{{ e.time }}</span>
            </div>
            @if (e.detail) {
              <div class="detail" [class.failed]="e.failed">{{ e.detail }}</div>
            }
            @for (c of e.conditions; track c) {
              <div class="cond">
                <svg class="ico" viewBox="0 0 24 24" aria-hidden="true">
                  <path d="M12 3.5 22 20.5H2z" />
                  <path d="M12 10v4.5M12 17.5v.5" />
                </svg>
                {{ c }}
              </div>
            }
            @if (e.channels.length) {
              <div class="chips">
                @for (c of e.channels; track c) {
                  <span>{{ c }}</span>
                }
              </div>
            }
          </div>
        </li>
      } @empty {
        <li class="empty">In dieser Session wurde noch keine StarMessage gesendet.</li>
      }
    </ul>
  `,
  styles: `
    :host {
      min-height: 0;
    }
    .count {
      font-size: 22px;
      color: var(--muted);
      white-space: nowrap;
      margin-top: 6px;
    }
    .log {
      flex: 1;
      min-height: 0;
      list-style: none;
      margin: 0 -12px 0 0;
      padding: 0 12px 0 0;
    }
    li {
      display: flex;
      gap: 16px;
      padding: 14px 0;
      border-top: 1px solid var(--grid);
    }
    .n {
      flex: none;
      width: 36px;
      height: 36px;
      border-radius: 18px;
      color: var(--bg);
      font-size: 22px;
      font-weight: 600;
      display: flex;
      align-items: center;
      justify-content: center;
    }
    .body {
      flex: 1;
      min-width: 0;
    }
    .top {
      display: flex;
      justify-content: space-between;
      gap: 12px;
    }
    .title {
      font-size: 24px;
      font-weight: 600;
    }
    .time {
      font-size: 22px;
      color: var(--muted);
      white-space: nowrap;
    }
    .detail {
      font-size: 22px;
      color: var(--muted);
      margin-top: 2px;
    }
    .detail.failed {
      color: var(--warn);
    }
    .cond {
      display: flex;
      gap: 8px;
      align-items: flex-start;
      margin-top: 6px;
      font-size: 22px;
      font-weight: 500;
      color: var(--warn);
    }
    .cond .ico {
      width: 22px;
      height: 22px;
      margin-top: 3px;
    }
    .chips {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      margin-top: 8px;
    }
    .chips span {
      height: 36px;
      padding: 0 14px;
      border-radius: 18px;
      border: 1px solid var(--line);
      font-size: 22px;
      display: inline-flex;
      align-items: center;
    }
    li.empty {
      color: var(--muted);
      font-size: 22px;
    }
  `,
})
export class LogCard {
  readonly log = input.required<readonly LogEntry[]>();
}
