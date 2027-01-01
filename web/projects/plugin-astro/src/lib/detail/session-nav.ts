import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '@deneb/core';
import { epoch, hm, sessionDate } from '../format';
import { AstroSessionInfo } from '../models';

/**
 * Blättern zwischen Sessions: ‹ ältere, › neuere, dazwischen Datum, Uhrzeit und Position der gewählten Session.
 * `sessions` älteste zuerst, `index` = gewählte.
 */
@Component({
  selector: 'dn-astro-session-nav',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      type="button"
      class="icon-button"
      aria-label="Ältere Session"
      [disabled]="index() <= 0"
      (click)="selectSession.emit(sessions()[index() - 1])"
    >
      <dn-icon name="chevron-left" [size]="36" [stroke]="2.2" />
    </button>
    <div class="label" aria-live="polite">
      <div class="date">{{ date() }}</div>
      <div class="time">{{ time() }}</div>
    </div>
    <button
      type="button"
      class="icon-button"
      aria-label="Neuere Session"
      [disabled]="index() >= sessions().length - 1"
      (click)="selectSession.emit(sessions()[index() + 1])"
    >
      <dn-icon name="chevron-right" [size]="36" [stroke]="2.2" />
    </button>
  `,
  styles: `
    :host {
      flex: none;
      display: flex;
      align-items: center;
      gap: 12px;
    }
    /* feste Breite: Die Tasten bleiben beim Blättern an ihrem Platz */
    .label {
      width: 310px;
      text-align: center;
      white-space: nowrap;
      font-variant-numeric: tabular-nums;
    }
    .date {
      font-family: var(--font-display);
      font-size: 32px;
      font-weight: 600;
      line-height: 1.15;
    }
    .time {
      margin-top: 4px;
      font-size: 22px;
      color: var(--muted);
    }
    .icon-button:disabled {
      color: var(--muted);
      opacity: 0.4;
    }
    @container stage (max-width: 1200px) {
      :host {
        width: 100%;
      }
      .label {
        flex: 1;
        width: auto;
      }
    }
  `,
})
export class SessionNav {
  readonly sessions = input.required<readonly AstroSessionInfo[]>();
  readonly index = input.required<number>();
  readonly selectSession = output<AstroSessionInfo>();

  private readonly session = computed(() => this.sessions()[this.index()]);

  protected readonly date = computed(() => {
    const s = this.session();
    return s ? sessionDate(s, true) : '';
  });

  /** „19:37 – 23:30 · 7 von 7“ */
  protected readonly time = computed(() => {
    const s = this.session();
    return s
      ? `${hm(epoch(s.firstExposureStart))} – ${hm(epoch(s.lastExposureEnd))} · ${this.index() + 1} von ${this.sessions().length}`
      : '';
  });
}
