import { DashboardPluginUi } from '@deneb/core';
import { AstroSettings } from './astro-settings';
import { AstroDetail } from './detail/astro-detail';
import { AstroTile } from './tile/astro-tile';

/** Oberfläche des Backend-Plugins „astro“ (Astrosession aus N.I.N.A. bzw. StarMessenger). */
export const ASTRO_PLUGIN: DashboardPluginUi = {
  id: 'astro',
  icon: 'star',
  tile: AstroTile,
  detail: AstroDetail,
  settings: AstroSettings,
};
