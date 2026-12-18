import { Routes } from '@angular/router';
import { Home } from './home/home';
import { PluginDetailPage } from './detail/plugin-detail-page';
import { SettingsPage } from './settings/settings-page';

export const routes: Routes = [
  { path: '', component: Home, title: 'Deneb' },
  { path: 'plugin/:id', component: PluginDetailPage, title: 'Deneb' },
  { path: 'settings', component: SettingsPage, title: 'Deneb – Einstellungen' },
  { path: 'settings/:id', component: SettingsPage, title: 'Deneb – Einstellungen' },
  { path: '**', redirectTo: '' },
];
