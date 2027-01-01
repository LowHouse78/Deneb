import { ChangeDetectionStrategy, Component, input } from '@angular/core';

export type Tone = 'muted' | 'ok' | 'warn' | 'charge' | 'accent';

/** Status-Chip (Punkt + Text), z. B. „Lädt nicht“. Mit `dot=false` für eigene Icons im Inhalt. */
@Component({
  selector: 'dn-chip',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': '"tone-" + tone() + " size-" + size()',
  },
  template: `
    @if (dot()) {
      <span class="dot" aria-hidden="true"></span>
    }
    <ng-content />
  `,
  styles: `
    :host {
      --tone: var(--muted);
      display: inline-flex;
      flex: none;
      align-items: center;
      gap: 10px;
      box-sizing: border-box;
      border-radius: 999px;
      background: var(--panel2);
      border: 1px solid var(--line);
      font-weight: 500;
      color: var(--muted);
      white-space: nowrap;
    }
    :host(.size-md) {
      height: 52px;
      padding: 0 22px;
      font-size: 24px;
    }
    :host(.size-sm) {
      height: 48px;
      padding: 0 18px;
      font-size: 22px;
    }
    :host(.tone-ok) { --tone: var(--ok); color: var(--text); }
    :host(.tone-charge) { --tone: var(--c2); color: var(--text); }
    :host(.tone-accent) { --tone: var(--c1); color: var(--text); }
    :host(.tone-warn) { --tone: var(--warn); color: var(--warn); }
    .dot {
      width: 12px;
      height: 12px;
      flex: none;
      border-radius: 50%;
      background: var(--tone);
    }
    /* Handy: Lange Namen (Kalender) werden abgeschnitten statt die Zeile zu sprengen */
    @container stage (max-width: 1700px) {
      :host {
        min-width: 0;
        max-width: 100%;
        overflow: hidden;
      }
      :host(.size-md) {
        padding: 0 18px;
        font-size: 22px;
      }
    }
  `,
})
export class Chip {
  readonly tone = input<Tone>('muted');
  readonly size = input<'md' | 'sm'>('md');
  readonly dot = input(true);
}
