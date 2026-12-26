import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DashboardStore } from '@deneb/core';
import { CALENDAR_PLUGIN } from './calendar-plugin';
import { CalendarSettings } from './calendar-settings';
import { CalendarTileData } from './models';
import { CALENDAR_INFO, NOW, text } from './test-support';

function render(data: Partial<CalendarTileData>) {
  const tile = { source: 'ICal', fetchedAt: NOW, calendars: [], events: [], ...data };
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: DashboardStore, useValue: { tile: () => tile } as unknown as DashboardStore },
    ],
  });
  const fixture = TestBed.createComponent(CalendarSettings);
  fixture.componentRef.setInput('info', CALENDAR_INFO);
  fixture.detectChanges();
  TestBed.inject(HttpTestingController).expectOne('/api/plugins/calendar/credentials').flush({ fields: [] });
  return fixture.nativeElement as HTMLElement;
}

describe('CalendarSettings', () => {
  it('ist registriert und zeigt je Kalender, ob der Abruf klappt', () => {
    expect(CALENDAR_PLUGIN.settings).toBe(CalendarSettings);

    const el = render({
      calendars: [
        { id: '1', name: 'Familie', error: null },
        { id: '3', name: 'Arbeit', error: 'Der Anbieter antwortet mit HTTP 500.' },
      ],
    });

    expect([...el.querySelectorAll('li')].map(text)).toEqual(['Familie Abgerufen', 'Arbeit Der Anbieter antwortet mit HTTP 500.']);
    expect(el.querySelector('.demo')).toBeNull();
  });

  it('sagt im Demo-Modus, dass gespeicherte Kalender nicht abgerufen werden', () => {
    const el = render({ source: 'Demo', calendars: [{ id: 'privat', name: 'Privat', error: null }] });

    expect(el.querySelectorAll('li').length).toBe(0);
    expect(el.querySelector('.demo')).not.toBeNull();
  });
});
