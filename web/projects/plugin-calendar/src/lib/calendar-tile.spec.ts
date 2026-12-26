import { TestBed } from '@angular/core/testing';
import tileJson from '../../../../../docs/api/calendar-tile.json';
import { CalendarTile } from './calendar-tile';
import { CalendarTileData } from './models';
import { CALENDAR_INFO, NOW, providers, text } from './test-support';

const sample = tileJson as unknown as CalendarTileData;

function render(data: CalendarTileData | null, now = NOW, info = CALENDAR_INFO) {
  TestBed.configureTestingModule({ providers: providers(now) });
  const fixture = TestBed.createComponent(CalendarTile);
  fixture.componentRef.setInput('info', info);
  fixture.componentRef.setInput('data', data);
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

describe('CalendarTile', () => {
  it('zeigt den nächsten Termin und die drei folgenden (Beispiel aus docs/api)', () => {
    const el = render(sample);

    expect(text(el.querySelector('dn-tile-header')!)).toBe(
      'Kalender Demo-Daten · heute noch 4 Termine Arbeit',
    );
    expect(text(el.querySelector('.next')!)).toBe('in 45 min 14:00 Teambesprechung bis 15:00 · Videokonferenz');
    expect(text(el.querySelector('.following')!)).toBe('1. Weihnachtstag 16:30 Zahnarzt 19:00 Abendessen mit Freunden');
  });

  it('geht über Mitternacht hinaus und nennt dann den Tag', () => {
    const el = render(sample, '2026-12-25T18:00:00Z');

    expect(text(el.querySelector('.next')!)).toBe('Jetzt 19:00 Abendessen mit Freunden bis 21:30');
    expect(el.querySelector('.when')!.classList).toContain('now');
    expect(text(el.querySelector('.following')!)).toBe(
      '1. Weihnachtstag Morgen 2. Weihnachtstag 09:00 Auto in die Werkstatt bringen',
    );
  });

  it('nennt ohne Demo-Daten die Abrufzeit', () => {
    const el = render({ ...sample, source: 'None', calendars: [], events: [] });

    expect(text(el.querySelector('.sub')!)).toBe('Abgerufen 13:15');
  });

  it('meldet nicht abrufbare Kalender statt der Anzahl und zeigt ihre letzten Termine weiter', () => {
    const calendars = sample.calendars.map((c, i) => ({ ...c, error: i === 1 ? 'Der Anbieter antwortet mit HTTP 500.' : null }));
    const el = render({ ...sample, source: 'ICal', calendars });

    expect(text(el.querySelector('.sub')!)).toBe('Abgerufen 13:15 · Familie nicht abrufbar');
    expect(text(el.querySelector('.next')!)).toContain('Teambesprechung');

    TestBed.resetTestingModule();
    const all = render({ ...sample, source: 'ICal', calendars: calendars.map((c) => ({ ...c, error: 'x' })), events: [] });
    expect(text(all.querySelector('.empty')!)).toBe('5 Kalender nicht abrufbar');
  });

  it('unterscheidet keine Quelle, keine Termine, Fehler und noch keine Daten', () => {
    const messages = [
      render({ ...sample, source: 'None', calendars: [], events: [] }),
      (TestBed.resetTestingModule(), render({ ...sample, events: [] })),
      (TestBed.resetTestingModule(), render(null, NOW, { ...CALENDAR_INFO, lastError: 'Adresse antwortet nicht.' })),
      (TestBed.resetTestingModule(), render(null)),
    ].map((el) => text(el.querySelector('.empty')!));

    expect(messages).toEqual([
      'Noch kein Kalender eingerichtet',
      'Keine Termine in den nächsten 30 Tagen',
      'Keine Termine – Adresse antwortet nicht.',
      'Warte auf die ersten Termine …',
    ]);
  });
});
