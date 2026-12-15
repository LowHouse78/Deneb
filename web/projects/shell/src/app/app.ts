import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { DashboardStore, ThemeService } from '@deneb/core';

@Component({
  selector: 'dn-root',
  imports: [RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<router-outlet />`,
})
export class App {
  constructor() {
    inject(ThemeService); // setzt .night am <html> beim Start
    inject(DashboardStore).start();
  }
}
