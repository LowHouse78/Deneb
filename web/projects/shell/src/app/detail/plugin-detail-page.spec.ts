import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideDashboardPlugins } from '@deneb/core';
import { TEST_UI, fakeStore, plugin } from '../test-support';
import { PluginDetailPage } from './plugin-detail-page';

function render(id: string) {
  const { fake, provider } = fakeStore([plugin('a', 'Large2x2')]);
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideDashboardPlugins(TEST_UI), provider] });
  const fixture = TestBed.createComponent(PluginDetailPage);
  fixture.componentRef.setInput('id', id);
  fixture.detectChanges();
  return { fake, el: fixture.nativeElement as HTMLElement };
}

describe('PluginDetailPage', () => {
  it('zeigt die Detailansicht des Plugins und hält deren Daten aktuell', () => {
    const { fake, el } = render('a');

    expect(el.textContent).toContain('Detail a: detail-a');
    expect(fake.watchDetail).toHaveBeenCalledWith('a');
  });

  it('meldet unbekannte Plugins', () => {
    const { el } = render('gibts-nicht');

    expect(el.textContent).toContain('Plugin „gibts-nicht“ gibt es nicht.');
    expect(el.querySelector('a')?.getAttribute('href')).toBe('/');
  });
});
