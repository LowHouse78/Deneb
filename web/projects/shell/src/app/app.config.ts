import { provideHttpClient, withFetch } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideDashboardPlugins } from '@deneb/core';
import { ASTRO_PLUGIN } from '@deneb/plugin-astro';
import { AUTO_PLUGIN } from '@deneb/plugin-auto';
import { CALENDAR_PLUGIN } from '@deneb/plugin-calendar';
import { PV_PLUGIN } from '@deneb/plugin-pv';

import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withFetch()),
    // Neue Plugins: Library anlegen und hier eintragen (Id muss zum Backend passen).
    provideDashboardPlugins(AUTO_PLUGIN, PV_PLUGIN, CALENDAR_PLUGIN, ASTRO_PLUGIN),
  ],
};
