import {
  batteryState,
  carPresent,
  energyText,
  gridState,
  inverterState,
  powerText,
  socText,
  vehicleState,
} from './labels';

describe('PV-Formate', () => {
  it('zeigt Leistung in W oder kW ohne Vorzeichen', () => {
    expect(powerText(0)).toBe('0 W');
    expect(powerText(-6)).toBe('6 W');
    expect(powerText(999)).toBe('999 W');
    expect(powerText(999.6)).toBe('1,00 kW');
    expect(powerText(1259)).toBe('1,26 kW');
    expect(powerText(-12_400)).toBe('12,4 kW');
    expect(powerText(null)).toBe('–');
  });

  it('zeigt Energie in kWh oder MWh', () => {
    expect(energyText(19)).toBe('0,02 kWh');
    expect(energyText(625)).toBe('0,63 kWh');
    expect(energyText(12_345)).toBe('12,3 kWh');
    expect(energyText(475_203)).toBe('475 kWh');
    expect(energyText(9_475_203)).toBe('9,5 MWh');
    expect(energyText(73_534_795)).toBe('73,5 MWh');
    expect(energyText(null)).toBe('–');
  });

  it('rundet den Ladestand', () => {
    expect(socText(14.5)).toBe('15 %');
    expect(socText(null)).toBe('–');
  });

  it('leitet die Richtung von Netz und Akku aus dem Vorzeichen ab', () => {
    expect(gridState(-500)).toEqual({ label: 'Speist ein', tone: 'ok' });
    expect(gridState(800)).toEqual({ label: 'Netzbezug', tone: 'charge' });
    expect(gridState(-6).label).toBe('Ausgeglichen');
    expect(batteryState(-703)).toEqual({ label: 'Lädt', tone: 'ok' });
    expect(batteryState(1200)).toEqual({ label: 'Entlädt', tone: 'charge' });
    expect(batteryState(10).label).toBe('Ruht');
  });

  it('übersetzt den Zustand der Wechselrichter', () => {
    expect(inverterState('Running', 7, 0)).toEqual({ label: 'In Betrieb', tone: 'ok' });
    expect(inverterState('Running', 7, 567)).toEqual({ label: 'Fehler 567', tone: 'warn' });
    expect(inverterState('Unknown', 12, 0).label).toBe('Status 12');
    expect(inverterState('Standby', 8, null).label).toBe('Standby');
  });

  it('übersetzt den Zustand an der Wallbox kurz für den Chip', () => {
    expect(vehicleState('Charging')).toEqual({ label: 'Lädt', tone: 'charge' });
    expect(vehicleState('Waiting')).toEqual({ label: 'Angesteckt', tone: 'accent' });
    expect(vehicleState('Offline')).toEqual({ label: 'Getrennt', tone: 'warn' });
    expect(vehicleState('Neu' as never)).toEqual({ label: 'Unbekannt', tone: 'muted' });
    expect((['NoCar', 'Charging', 'Waiting', 'Complete', 'Error', 'Offline'] as const).map(carPresent)).toEqual([
      false,
      true,
      true,
      true,
      true,
      false,
    ]);
  });
});
