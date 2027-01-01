import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { DashboardApi, PowerStatus } from '@deneb/core';

/** So lange wartet die Rückfrage auf eine Antwort. */
export const CONFIRM_MS = 10_000;

/**
 * Einstellungen → Allgemein: den Raspberry Pi sauber herunterfahren. Nur am Gerät selbst, mit Rückfrage. „Abbrechen“ steht
 * dort, wo vorher „Herunterfahren“ stand: Doppeltes Tippen schaltet so nichts aus. Fehlt auf Geräten, die es nicht erlauben
 * (Entwicklungsrechner).
 */
@Component({
  selector: 'dn-power-off',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (power()?.enabled) {
      <h3>Raspberry Pi</h3>
      <div class="row">
        <div class="txt" aria-live="polite">
          @switch (state()) {
            @case ('confirm') {
              <b>Wirklich herunterfahren?</b>
              <small>Deneb ist dann auf allen Geräten aus, bis du den Raspberry Pi wieder einschaltest.</small>
            }
            @case ('off') {
              <b>Wird heruntergefahren …</b>
              <small>Trenne den Strom erst, wenn die LED am Raspberry Pi nicht mehr grün leuchtet oder blinkt.</small>
            }
            @default {
              <b>Herunterfahren</b>
              <small>
                {{ power()?.local ? 'Beendet alles sauber, bevor du den Strom trennst' : 'Nur direkt am Display des Raspberry Pi möglich' }}
              </small>
            }
          }
        </div>
        @if (power()?.local && state() !== 'off') {
          @if (state() === 'confirm') {
            <button type="button" class="danger" (click)="powerOff()">Jetzt herunterfahren</button>
            <button type="button" (click)="cancel()">Abbrechen</button>
          } @else {
            <button type="button" [disabled]="state() === 'sending'" (click)="ask()">Herunterfahren</button>
          }
        }
      </div>
      @if (state() === 'failed') {
        <p role="alert">Herunterfahren hat nicht geklappt. Den Grund nennt auf dem Pi: journalctl -u deneb -n 20</p>
      }
    }
  `,
  styles: `
    h3 {
      margin: 0 0 18px;
      font-size: var(--fs-title);
      font-weight: 600;
    }

    .row {
      box-sizing: border-box;
      min-height: 108px;
      padding: 10px 12px 10px 22px;
      border-radius: var(--radius-field);
      background: var(--panel2);
      display: flex;
      align-items: center;
      gap: 16px;
    }

    .txt {
      flex: 1;
      min-width: 0;
      display: flex;
      flex-direction: column;
      gap: 4px;
    }

    b {
      font-size: 26px;
      font-weight: 600;
    }

    small {
      font-size: var(--fs-min);
      line-height: 1.3;
      color: var(--muted);
    }

    button {
      flex: none;
      height: var(--touch-min);
      min-width: 220px;
      padding: 0 28px;
      border-radius: var(--radius-button);
      border: 1px solid var(--line);
      background: var(--panel);
      color: var(--text);
      font-size: 24px;
      font-weight: 600;
    }

    button:disabled {
      opacity: 0.5;
    }

    button:active:not(:disabled) {
      filter: brightness(1.25);
    }

    .danger {
      border-color: var(--warn);
      color: var(--warn);
    }

    p {
      margin: 16px 0 0;
      padding: 18px 22px;
      border-radius: var(--radius-field);
      border: 1px solid var(--warn);
      background: var(--panel2);
      font-size: 24px;
      color: var(--warn);
    }

    @container stage (max-width: 1200px) {
      .row {
        flex-wrap: wrap;
        gap: 14px 12px;
        padding: 16px;
      }

      .txt {
        flex: 1 1 100%;
      }

      button {
        flex: 1;
        min-width: 0;
        padding: 0 12px;
      }
    }
  `,
})
export class PowerOff {
  private readonly api = inject(DashboardApi);

  /** `undefined` = noch nicht bekannt. */
  protected readonly power = signal<PowerStatus | undefined>(undefined);
  protected readonly state = signal<'idle' | 'confirm' | 'sending' | 'off' | 'failed'>('idle');
  private confirmTimer?: ReturnType<typeof setTimeout>;

  constructor() {
    this.api.power().then((power) => this.power.set(power), () => undefined);
    inject(DestroyRef).onDestroy(() => clearTimeout(this.confirmTimer));
  }

  protected ask(): void {
    this.state.set('confirm');
    this.confirmTimer = setTimeout(() => this.state.set('idle'), CONFIRM_MS);
  }

  protected cancel(): void {
    clearTimeout(this.confirmTimer);
    this.state.set('idle');
  }

  protected async powerOff(): Promise<void> {
    clearTimeout(this.confirmTimer);
    this.state.set('sending');
    try {
      await this.api.powerOff();
      this.state.set('off');
    } catch {
      this.state.set('failed');
    }
  }
}
