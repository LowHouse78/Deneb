import { chargingChip, doorsText, hoodText, lightsText, notificationsText, parkingLabel, windowsText } from './labels';

describe('labels', () => {
  const closedDoors = { count: 5, unlocked: [], open: [], allLocked: true, allClosed: true };

  it('beschreibt Türen', () => {
    expect(doorsText(closedDoors)).toEqual({ value: 'Verriegelt', detail: '4 + Heckklappe zu', tone: 'ok' });
    expect(doorsText({ ...closedDoors, open: ['driver', 'rearBack'], allClosed: false })).toEqual({
      value: 'Verriegelt',
      detail: 'offen: Fahrertür, Heckklappe',
      tone: 'warn',
    });
    expect(doorsText({ ...closedDoors, unlocked: ['passenger'], allLocked: false })).toEqual({
      value: 'Nicht verriegelt',
      detail: 'entriegelt: Beifahrertür',
      tone: 'warn',
    });
  });

  it('beschreibt Fenster, Motorhaube und Licht', () => {
    expect(windowsText({ count: 4, open: [], allClosed: true }).detail).toBe('alle 4');
    expect(windowsText({ count: 4, open: ['rearLeft'], allClosed: false })).toEqual({ value: 'Offen', detail: 'hinten links', tone: 'warn' });
    expect(hoodText(null).value).toBe('Keine Daten');
    expect(hoodText(true).tone).toBe('warn');
    expect(lightsText({ count: 3, on: ['hazard'], allOff: false })).toEqual({ value: 'An', detail: 'Warnblinker', tone: 'warn' });
  });

  it('beschreibt Ladezustand und Meldungen', () => {
    expect(chargingChip({ batteryLevel: 80, state: 'Charging', rawStatus: 'charging', lastEvent: null })).toEqual({ label: 'Lädt', tone: 'charge' });
    expect(chargingChip({ batteryLevel: 80, state: 'Unknown', rawStatus: 'chargeComplete', lastEvent: null }).label).toBe('Status: chargeComplete');
    expect(notificationsText({ count: 13, unreadCount: 2 })).toEqual({ value: '13 Meldungen', detail: '2 ungelesen', tone: 'accent' });
    expect(notificationsText({ count: 1, unreadCount: 0 }).value).toBe('1 Meldung');
  });

  it('übersetzt das Standort-Label', () => {
    expect(parkingLabel('Last Parked')).toBe('Zuletzt geparkt');
    expect(parkingLabel('Home')).toBe('Home');
    expect(parkingLabel(null)).toBe('Standort');
  });
});
