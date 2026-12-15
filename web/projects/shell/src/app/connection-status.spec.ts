import { TestBed } from '@angular/core/testing';
import { HubState } from '@deneb/core';
import { ConnectionStatus } from './connection-status';
import { fakeStore } from './test-support';

describe('ConnectionStatus', () => {
  function setup() {
    const { fake, provider } = fakeStore([]);
    TestBed.configureTestingModule({ providers: [provider] });
    return { fake, status: TestBed.inject(ConnectionStatus) };
  }

  it.each<[HubState, string, string]>([
    ['connected', 'WLAN', 'ok'],
    ['connecting', 'Verbinde …', 'muted'],
    ['reconnecting', 'Dienst getrennt', 'warn'],
    ['disconnected', 'Dienst getrennt', 'warn'],
  ])('Hub %s → %s', (state, label, tone) => {
    const { fake, status } = setup();
    fake.hubState.set(state);

    expect(status.view()).toMatchObject({ label, tone });
  });

  it('zeigt „Offline“, wenn das Gerät kein Netz hat', () => {
    const { status } = setup();
    window.dispatchEvent(new Event('offline'));

    expect(status.view()).toMatchObject({ label: 'Offline', tone: 'warn' });

    window.dispatchEvent(new Event('online'));
    expect(status.view().label).toBe('WLAN');
  });
});
