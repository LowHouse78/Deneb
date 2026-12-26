import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { DashboardStore, KioskMode, ThemeService } from '@deneb/core';
import { Stage } from './stage';

@Component({
  selector: 'dn-root',
  imports: [RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<router-outlet />`,
  // Bühne mit fester Entwurfsgröße, per transform ins Fenster eingepasst (siehe Stage).
  styles: `
    :host {
      position: fixed;
      top: 0;
      left: 0;
      width: 1920px;
      height: 1200px;
      transform-origin: 0 0;
    }
  `,
  host: { '[style.transform]': 'stage.transform()' },
})
export class App {
  protected readonly stage = inject(Stage);

  constructor() {
    inject(ThemeService); // setzt .night am <html> beim Start
    inject(KioskMode); // .kiosk am <html>, wenn der Pi-Kiosk die Seite mit ?kiosk öffnet
    inject(DashboardStore).start();
  }
}
