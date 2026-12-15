import { TestBed } from '@angular/core/testing';
import { PluginInfo } from '@deneb/core';
import { ASTRO_PLUGIN, AstroTile } from './astro-plugin';

const info: PluginInfo = {
  id: 'astro',
  name: 'Astrosession',
  tileSize: 'Wide2x1',
  pollIntervalSeconds: 60,
  lastRefresh: null,
  lastAttempt: null,
  lastError: null,
};

describe('Astro-Plugin', () => {
  it('passt zur Id im Backend', () => {
    expect(ASTRO_PLUGIN.id).toBe('astro');
  });

  it('zeigt eine Kachel ohne Daten', () => {
    const fixture = TestBed.createComponent(AstroTile);
    fixture.componentRef.setInput('info', info);
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Astrosession');
    expect(text).toContain('Nicht verbunden');
  });
});
