import { DashboardPluginUi } from '@deneb/core';
import { AutoTile } from './auto-tile';
import { AutoDetail } from './detail/auto-detail';

/** Oberfläche des Backend-Plugins „auto“ (Toyota C-HR+). */
export const AUTO_PLUGIN: DashboardPluginUi = {
  id: 'auto',
  icon: 'car',
  tile: AutoTile,
  detail: AutoDetail,
};
