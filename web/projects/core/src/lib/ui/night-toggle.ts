import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ThemeService } from '../theme';
import { Icon } from './icon';

@Component({
  selector: 'dn-night-toggle',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      type="button"
      class="icon-button"
      aria-label="Nachtmodus umschalten"
      [attr.aria-pressed]="theme.night()"
      (click)="theme.toggle()"
    >
      <dn-icon name="moon" [size]="38" [stroke]="1.8" />
    </button>
  `,
})
export class NightToggle {
  protected readonly theme = inject(ThemeService);
}
