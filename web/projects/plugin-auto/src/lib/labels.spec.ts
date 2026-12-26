import { chargingChip, doorsText, hoodText, lightsText, mileageRow, parkingLabel, windowsText } from './labels';
import { MileagePeriod } from './models';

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

  it('beschreibt den Ladezustand', () => {
    expect(chargingChip({ batteryLevel: 80, state: 'Charging', rawStatus: 'charging', lastEvent: null, estimatedFullAt: null })).toEqual({ label: 'Lädt', tone: 'ok' });
    expect(chargingChip({ batteryLevel: 80, state: 'NotCharging', rawStatus: 'none', lastEvent: null, estimatedFullAt: null })).toEqual({ label: 'Lädt nicht', tone: 'muted' });
    expect(chargingChip({ batteryLevel: 80, state: 'Unknown', rawStatus: 'chargeComplete', lastEvent: null, estimatedFullAt: null }).label).toBe('Status: chargeComplete');
  });

  it('beschreibt Vertragsjahr und -monat der Laufleistung', () => {
    const december: MileagePeriod = {
      start: '2026-12-01',
      end: '2026-12-31',
      limitKm: 1250,
      drivenKm: 491,
      percent: 39,
      warning: false,
      countedFrom: '2026-12-01',
    };

    expect(mileageRow('month', december)).toEqual({
      label: 'Dezember',
      percent: 39,
      warning: false,
      driven: '491 von 1.250 km',
      rest: 'noch 759 km',
      note: null,
    });
    expect(mileageRow('year', { ...december, end: '2027-11-30', limitKm: 15000, percent: 3 }).label).toBe('Jahr');
    expect(mileageRow('month', { ...december, start: '2027-01-31', end: '2027-02-27' }).label).toBe('31.01. – 27.02.');
    expect(mileageRow('month', { ...december, start: '2027-02-01', end: '2027-02-28' }).label).toBe('Februar');
    expect(mileageRow('month', { ...december, drivenKm: 1400, percent: 112, warning: true }).rest).toBe('150 km zu viel');
    expect(mileageRow('month', { ...december, countedFrom: '2026-12-14' }).note).toBe('gezählt ab 14.12.');
    expect(mileageRow('month', null)).toEqual({
      label: 'Monat',
      percent: null,
      warning: false,
      driven: 'Kilometerstand zu Beginn',
      rest: 'nicht bekannt',
      note: null,
    });
  });

  it('übersetzt das Standort-Label', () => {
    expect(parkingLabel('Last Parked')).toBe('Zuletzt geparkt');
    expect(parkingLabel('Home')).toBe('Home');
    expect(parkingLabel(null)).toBe('Standort');
  });
});
