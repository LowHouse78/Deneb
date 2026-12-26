import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PluginInfo } from '@deneb/core';
import { PV_PLUGIN } from './pv-plugin';
import { PvSettings } from './pv-settings';

const info: PluginInfo = {
  id: 'pv',
  name: 'Photovoltaik',
  tileSize: 'Wide2x1',
  pollIntervalSeconds: 15,
  lastRefresh: null,
  lastAttempt: null,
  lastError: null,
};

describe('PvSettings', () => {
  it('ist als Einstellungen des Plugins registriert und fragt die Adressen der Datamanager ab', () => {
    expect(PV_PLUGIN.settings).toBe(PvSettings);

    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(PvSettings);
    fixture.componentRef.setInput('info', info);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('h4')?.textContent).toBe('Datamanager und Wallbox im Heimnetz');
    TestBed.inject(HttpTestingController).expectOne('/api/plugins/pv/credentials').flush({ fields: [] });
  });
});
