import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Clock } from '../clock';
import { DashboardStore } from '../dashboard-store';
import { formatTimeOrDay } from '../format';
import { PluginInfo } from '../models';
import { Icon } from './icon';
import { NightToggle } from './night-toggle';

/**
 * Kopfzeile einer Detailansicht: „‹ Übersicht“, Titel, Untertitel (Inhalt), „Abgerufen HH:MM“,
 * Refresh-Button und Nachtmodus.
 */
@Component({
  selector: 'dn-detail-header',
  imports: [RouterLink, Icon, NightToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="left">
      <a class="back" routerLink="/" aria-label="Übersicht">
        <dn-icon name="chevron-left" [size]="30" [stroke]="2.2" />
        <span class="back-text">Übersicht</span>
      </a>
      <div class="titles">
        <h1>{{ info().name }}</h1>
        <div class="sub"><ng-content /></div>
      </div>
    </div>
    <div class="right">
      <div class="status">
        @if (fetched(); as fetched) {
          <span>Abgerufen {{ fetched }}</span>
        }
        @if (failed(); as failed) {
          <span class="error">{{ failed }}</span>
        }
      </div>
      <button
        type="button"
        class="icon-button"
        [attr.aria-label]="refreshing() ? 'Daten werden abgerufen' : 'Daten jetzt abrufen'"
        [disabled]="refreshing()"
        (click)="refresh()"
      >
        <dn-icon name="refresh" [size]="36" [class.spin]="refreshing()" />
      </button>
      <dn-night-toggle />
    </div>
  `,
  styles: `
    :host {
      height: var(--header-h);
      flex: none;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 32px;
    }
    .left,
    .right {
      display: flex;
      align-items: center;
      min-width: 0;
    }
    .left {
      gap: 32px;
    }
    .right {
      gap: 16px;
      flex: none;
    }
    .back {
      height: var(--touch-min);
      box-sizing: border-box;
      padding: 0 30px 0 20px;
      border-radius: var(--radius-button);
      border: 1px solid var(--line);
      display: inline-flex;
      align-items: center;
      gap: 12px;
      font-size: 26px;
      font-weight: 500;
      color: var(--text);
      text-decoration: none;
      flex: none;
    }
    .back:active {
      background: var(--panel2);
    }
    .titles {
      min-width: 0;
    }
    h1 {
      margin: 0;
      font-family: var(--font-display);
      font-size: var(--fs-h1);
      font-weight: 600;
      letter-spacing: -0.02em;
      line-height: 1.1;
    }
    .sub {
      font-size: 22px;
      color: var(--muted);
      margin-top: 6px;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .status {
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      gap: 2px;
      font-size: 22px;
      color: var(--muted);
      margin-right: 8px;
    }
    .error {
      color: var(--warn);
    }
    .spin {
      animation: spin 1.1s linear infinite;
    }
    @keyframes spin {
      to {
        transform: rotate(360deg);
      }
    }
    /* Kompakt: langer Untertitel umbrechen statt abschneiden */
    @container stage (max-width: 1700px) {
      :host {
        height: auto;
      }
      .sub {
        white-space: normal;
      }
    }
    /* Handy: Zurück nur als Pfeil neben dem Titel, darunter Untertitel und Abrufzeit */
    @container stage (max-width: 1200px) {
      :host {
        display: grid;
        grid-template-columns: auto minmax(0, 1fr) auto auto;
        gap: 8px 16px;
      }
      .left,
      .right,
      .titles {
        display: contents;
      }
      .back {
        width: var(--touch-min);
        padding: 0;
        justify-content: center;
      }
      .back-text {
        display: none;
      }
      h1 {
        font-size: 38px;
      }
      .sub,
      .status {
        grid-column: 1 / -1;
        order: 1;
        margin: 0;
        line-height: 1.35;
      }
      .sub {
        margin-top: 8px;
      }
      .status {
        flex-direction: row;
        flex-wrap: wrap;
        align-items: baseline;
        gap: 2px 16px;
      }
    }
  `,
})
export class DetailHeader {
  private readonly store = inject(DashboardStore);
  private readonly clock = inject(Clock);

  readonly info = input.required<PluginInfo>();

  protected readonly refreshing = computed(() => this.store.isRefreshing(this.info().id));
  protected readonly fetched = computed(() => {
    const at = this.info().lastRefresh;
    return at ? formatTimeOrDay(at, this.clock.now()) : null;
  });
  protected readonly failed = computed(() => {
    const { lastError, lastAttempt } = this.info();
    return lastError && lastAttempt ? `Abruf fehlgeschlagen ${formatTimeOrDay(lastAttempt, this.clock.now())}` : null;
  });

  protected refresh(): void {
    void this.store.refresh(this.info().id);
  }
}
