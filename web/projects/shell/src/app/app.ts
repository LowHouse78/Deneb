import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { DashboardStore, KioskMode, ThemeService } from '@deneb/core';
import { IdleDisplay } from './display/idle-display';
import { Slideshow } from './display/slideshow';
import { Stage } from './stage';

@Component({
  selector: 'dn-root',
  imports: [RouterOutlet, Slideshow],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <router-outlet />
    @if (idle.slideshow()) {
      <dn-slideshow />
    }
    @if (idle.covered()) {
      <div class="cover"></div>
    }
  `,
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

    /* Abgedunkeltes Display oder Diashow: unsichtbar über allem, damit die erste Berührung nur diesen Zustand beendet */
    .cover {
      position: absolute;
      inset: 0;
      z-index: 1000;
      touch-action: none;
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
  protected readonly idle = inject(IdleDisplay); // Kiosk bei Inaktivität: abdunkeln oder Diashow

  constructor() {
    inject(ThemeService); // setzt .night am <html> beim Start
    inject(KioskMode); // .kiosk am <html>, wenn der Pi-Kiosk die Seite mit ?kiosk öffnet
    inject(DashboardStore).start();
  }
}
