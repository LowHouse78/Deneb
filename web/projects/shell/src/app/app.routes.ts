import { Routes } from '@angular/router';
import { Home } from './home/home';
import { PluginDetailPage } from './detail/plugin-detail-page';

export const routes: Routes = [
  { path: '', component: Home, title: 'Deneb' },
  { path: 'plugin/:id', component: PluginDetailPage, title: 'Deneb' },
  { path: '**', redirectTo: '' },
];
