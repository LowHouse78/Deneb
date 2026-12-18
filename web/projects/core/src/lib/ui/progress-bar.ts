import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Balken 40 px, Füllung `--ok` (beim Laden `--c2`, bei `warn` `--warn`). `value` in Prozent. */
@Component({
  selector: 'dn-progress-bar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'progressbar',
    'aria-valuemin': '0',
    'aria-valuemax': '100',
    '[attr.aria-valuenow]': 'clamped()',
    '[attr.aria-label]': 'label()',
  },
  template: `<div class="fill" [class.charging]="charging()" [class.warn]="warn()" [style.width.%]="clamped()"></div>`,
  styles: `
    :host {
      display: block;
      position: relative;
      height: 40px;
      border-radius: 20px;
      background: var(--track);
      overflow: hidden;
    }
    .fill {
      position: absolute;
      inset: 0 auto 0 0;
      border-radius: 20px;
      background: var(--ok);
    }
    .fill.charging {
      background: var(--c2);
    }
    .fill.warn {
      background: var(--warn);
    }
  `,
})
export class ProgressBar {
  readonly value = input.required<number>();
  readonly charging = input(false);
  readonly warn = input(false);
  readonly label = input<string>();
  protected readonly clamped = computed(() => Math.max(0, Math.min(100, this.value())));
}
