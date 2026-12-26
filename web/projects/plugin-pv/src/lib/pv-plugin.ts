import { DashboardPluginUi } from '@deneb/core';
import { PvDetail } from './detail/pv-detail';
import { PvSettings } from './pv-settings';
import { PvTile } from './pv-tile';

/** Oberfläche des Backend-Plugins „pv“ (Fronius-Wechselrichter). */
export const PV_PLUGIN: DashboardPluginUi = {
  id: 'pv',
  icon: 'sun',
  tile: PvTile,
  detail: PvDetail,
  settings: PvSettings,
};
