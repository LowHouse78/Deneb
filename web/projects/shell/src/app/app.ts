import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { DashboardStore, KioskMode, ThemeService } from '@deneb/core';
import { Stage } from './stage';

@Component({
  selector: 'dn-root',
  imports: [RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<router-outlet />`,
  // Bühne in Entwurfspixeln, per transform (kompakt: zoom) ins Fenster eingepasst (siehe Stage). Die Styles fragen ihre Breite ab:
  // `@container stage (max-width: 1700px)` = kompakt (Handy, Tablet hochkant), `(max-width: 1200px)` = nur eine Spalte.
  styles: `
    :host {
      position: fixed;
      top: 0;
      left: 0;
      transform-origin: 0 0;
      container: stage / inline-size;
    }
  `,
  host: {
    '[style.width.px]': 'stage.fit().width',
    '[style.height.px]': 'stage.fit().height',
    '[style.transform]': 'stage.transform()',
    '[style.zoom]': 'stage.zoom()',
  },
})
export class App {
  protected readonly stage = inject(Stage);

  constructor() {
    inject(ThemeService); // setzt .night am <html> beim Start
    inject(KioskMode); // .kiosk am <html>, wenn der Pi-Kiosk die Seite mit ?kiosk öffnet
    inject(DashboardStore).start();
  }
}
