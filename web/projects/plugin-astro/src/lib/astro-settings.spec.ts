import { TestBed } from '@angular/core/testing';
import tileJson from '../../../../../docs/api/astro-tile.json';
import { ASTRO_PLUGIN } from './astro-plugin';
import { AstroSettings } from './astro-settings';
import { AstroDetail } from './detail/astro-detail';
import { AstroPrefs } from './prefs';
import { ASTRO_INFO, FakePreferences, clearPrefs, fakeStoreProviders, text } from './test-support';
import { AstroTile } from './tile/astro-tile';

function render(tile: unknown = tileJson, host = new FakePreferences()) {
  TestBed.configureTestingModule({ providers: fakeStoreProviders(tile, host) });
  const fixture = TestBed.createComponent(AstroSettings);
  fixture.componentRef.setInput('info', ASTRO_INFO);
  fixture.detectChanges();
  const el = fixture.nativeElement as HTMLElement;
  const click = (button: Element) => {
    (button as HTMLButtonElement).click();
    fixture.detectChanges();
  };
  return { el, click, fixture, host, prefs: TestBed.inject(AstroPrefs) };
}

const limitRow = (el: HTMLElement, i: number) => el.querySelectorAll('.limit')[i];

describe('AstroSettings', () => {
  beforeEach(() => clearPrefs());

  it('ist mit Kachel und Detailansicht registriert', () => {
    expect(ASTRO_PLUGIN).toMatchObject({ id: 'astro', icon: 'star', tile: AstroTile, detail: AstroDetail });
    expect(ASTRO_PLUGIN.settings).toBe(AstroSettings);
  });

  it('zeigt Datenquelle, Session und die Bedingungen aus StarMessenger', () => {
    const { el } = render();

    expect([...el.querySelectorAll('.facts .field')].map((f) => text(f))).toEqual([
      'Quelle Demo-Daten',
      'Session M 33 · läuft',
      'Bedingungen in StarMessenger RMS > 1,00″ · HFR > 3,00 · Sterne < 600',
    ]);
    expect(text(el)).toContain('Gestrichelt: M 33 vom 16./17.12.');
    expect(text(el)).toContain('Die Einstellungen gelten auf allen Geräten, auch am Kiosk.');
    expect(el.querySelector('.status')).toBeNull();
  });

  it('zeigt beim Empfang von StarMessenger Adresse und Schlüssel, bei Demo-Daten nicht', () => {
    expect(render().el.querySelector('dn-credentials-form')).toBeNull();
    TestBed.resetTestingModule();

    const { el } = render({ ...tileJson, source: 'StarMessenger' });

    expect(text(el.querySelector('.facts .field')!)).toBe('Quelle StarMessenger');
    expect(text(el.querySelector('.address')!)).toContain('http://<IP dieses Geräts>');
    expect(el.querySelector('dn-credentials-form')).not.toBeNull();
  });

  it('ohne Daten', () => {
    const { el } = render(null);

    expect([...el.querySelectorAll('.facts .field')].map((f) => text(f))).toEqual([
      'Quelle Noch keine Daten',
      'Session Keine Session',
      'Bedingungen in StarMessenger Keine',
    ]);
  });

  it('schaltet Vergleich, Markierungen, Bereiche und Kanäle', () => {
    const { el, click, prefs } = render();
    const switches = [...el.querySelectorAll('[role="switch"]')];
    expect(switches.length).toBe(11);
    expect(switches.map((s) => s.getAttribute('aria-checked'))).toEqual([
      'false',
      'true',
      ...Array(9).fill('true'),
    ]);

    click(switches[0]);
    click(switches[1]);
    click(switches.find((s) => text(s).startsWith('Rotator'))!);
    click([...el.querySelectorAll('.channels .pill')].find((p) => text(p) === 'ntfy')!);

    expect(prefs.state()).toMatchObject({ compare: true, markers: false });
    expect(prefs.state().panels.rotator).toBe(false);
    expect(prefs.state().channels).toEqual({ pushover: true, ntfy: false, email: true });
    expect(switches[0].getAttribute('aria-checked')).toBe('true');
  });

  it('verstellt Grenzlinien und übernimmt sie wieder aus StarMessenger', () => {
    const { el, click, prefs } = render();
    const reset = el.querySelector<HTMLButtonElement>('.reset')!;
    expect([0, 1, 2].map((i) => text(limitRow(el, i)))).toEqual([
      'RMS Total höchstens Bedingung aus StarMessenger − 1,00″ + Aus',
      'HFR höchstens Bedingung aus StarMessenger − 3,00 px + Aus',
      'Sterne mindestens Bedingung aus StarMessenger − 600 + Aus',
    ]);
    expect(reset.disabled).toBe(true);

    click(limitRow(el, 0).querySelector('[aria-label="RMS Total erhöhen"]')!);
    click(limitRow(el, 2).querySelector('[aria-label="Sterne verringern"]')!);
    click(limitRow(el, 1).querySelector('.pill')!);

    expect([prefs.state().rmsMax, prefs.state().hfrMax, prefs.state().starsMin]).toEqual([1.05, 'off', 550]);
    expect(text(limitRow(el, 0))).toBe('RMS Total höchstens Eigener Wert − 1,05″ + Aus');
    expect(text(limitRow(el, 1))).toBe('HFR höchstens Keine Grenzlinie − Aus + Aus');
    expect(limitRow(el, 1).querySelector<HTMLButtonElement>('[aria-label="HFR verringern"]')!.disabled).toBe(true);
    expect(reset.disabled).toBe(false);

    // „+“ nach „Aus“ beginnt wieder beim Wert aus StarMessenger
    click(limitRow(el, 1).querySelector('[aria-label="HFR erhöhen"]')!);
    expect(prefs.state().hfrMax).toBe(3);

    click(reset);
    expect([prefs.state().rmsMax, prefs.state().hfrMax, prefs.state().starsMin]).toEqual([null, null, null]);
  });

  it('speichert Änderungen im Host', () => {
    const { el, click, host } = render();

    click(el.querySelector('[role="switch"]')!);

    expect(host.saved).toEqual([expect.objectContaining({ compare: true })]);
    expect(host.saved[0]).not.toHaveProperty('range');
  });

  it('sperrt die Schalter, bis die Einstellungen geladen sind', () => {
    const host = new FakePreferences();
    host.stored.set(undefined);
    const { el, fixture } = render(tileJson, host);

    expect(el.querySelector('fieldset')!.disabled).toBe(true);
    expect(text(el.querySelector('.status')!)).toBe('Einstellungen werden geladen …');

    host.stored.set(null);
    fixture.detectChanges();
    expect(el.querySelector('fieldset')!.disabled).toBe(false);
    expect(el.querySelector('.status')).toBeNull();
  });

  it('meldet, wenn das Speichern fehlgeschlagen ist', () => {
    const host = new FakePreferences();
    host.saveState.set('error');
    const { el } = render(tileJson, host);

    expect(text(el.querySelector('.status.warn')!)).toContain('Nicht gespeichert – der Dienst ist nicht erreichbar.');
  });
});
