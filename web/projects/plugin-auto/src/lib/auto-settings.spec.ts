import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PluginInfo } from '@deneb/core';
import { AUTO_PLUGIN } from './auto-plugin';
import { AutoSettings } from './auto-settings';

const info: PluginInfo = {
  id: 'auto',
  name: 'Toyota C-HR+',
  tileSize: 'Large2x2',
  pollIntervalSeconds: 900,
  lastRefresh: null,
  lastAttempt: null,
  lastError: null,
};

describe('AutoSettings', () => {
  it('ist als Einstellungen des Plugins registriert und fragt die Toyota-Zugangsdaten ab', () => {
    expect(AUTO_PLUGIN.settings).toBe(AutoSettings);

    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(AutoSettings);
    fixture.componentRef.setInput('info', info);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('h4')?.textContent).toBe('Toyota-Konto');
    TestBed.inject(HttpTestingController).expectOne('/api/plugins/auto/credentials').flush({ fields: [] });
  });
});
