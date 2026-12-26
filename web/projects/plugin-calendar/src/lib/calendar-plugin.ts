import { DashboardPluginUi } from '@deneb/core';
import { CalendarTile } from './calendar-tile';
import { CalendarSettings } from './calendar-settings';
import { CalendarDetail } from './detail/calendar-detail';

/** Oberfläche des Backend-Plugins „calendar“. */
export const CALENDAR_PLUGIN: DashboardPluginUi = {
  id: 'calendar',
  icon: 'calendar',
  tile: CalendarTile,
  detail: CalendarDetail,
  settings: CalendarSettings,
};
