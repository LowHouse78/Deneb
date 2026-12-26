import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CredentialField, CredentialsStatus } from '../models';
import { CredentialsForm } from './credentials-form';

const USERNAME: CredentialField = {
  key: 'Toyota:Username',
  label: 'Benutzername',
  kind: 'Identifier',
  hint: 'E-Mail-Adresse des MyToyota-Kontos',
  required: true,
  group: null,
  source: 'Stored',
  display: 'ma•••@example.com',
};
const PASSWORD: CredentialField = {
  key: 'Toyota:Password',
  label: 'Passwort',
  kind: 'Secret',
  hint: null,
  required: true,
  group: null,
  source: 'Missing',
  display: null,
};
const ADDRESS: CredentialField = {
  key: 'Fronius:Systems:0:BaseUrl',
  label: 'Hybrid',
  kind: 'Address',
  hint: null,
  required: true,
  group: null,
  source: 'Configuration',
  display: 'http://192.0.2.10',
};
const STATUS: CredentialsStatus = { fields: [USERNAME, PASSWORD, ADDRESS] };

async function render(status = STATUS) {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const http = TestBed.inject(HttpTestingController);
  const fixture = TestBed.createComponent(CredentialsForm);
  fixture.componentRef.setInput('pluginId', 'auto');
  fixture.detectChanges();
  http.expectOne('/api/plugins/auto/credentials').flush(status);
  await settle();

  async function settle() {
    await fixture.whenStable();
    fixture.detectChanges();
  }
  const el = fixture.nativeElement as HTMLElement;
  const inputs = () => [...el.querySelectorAll('input')];
  const type = async (index: number, value: string) => {
    const input = inputs()[index];
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };
  const submit = () => el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
  return { http, el, inputs, type, submit, settle };
}

const text = (el: Element | null) => (el?.textContent ?? '').replace(/\s+/g, ' ').trim();

describe('CredentialsForm', () => {
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('gibt Zugangsdaten verdeckt ein, belegt sie nicht vor und zeigt, woher sie kommen', async () => {
    const { el, inputs } = await render();

    expect(inputs().map((i) => i.type)).toEqual(['password', 'password', 'text']);
    expect(inputs().map((i) => i.value)).toEqual(['', '', 'http://192.0.2.10']);
    expect(inputs().map((i) => i.placeholder)).toEqual([
      'Gesetzt – zum Ändern neu eingeben',
      'Eingeben',
      'http://192.168.178.20',
    ]);
    const sources = [...el.querySelectorAll('.source')];
    expect(sources.map(text)).toEqual(['Gespeichert', 'Fehlt', 'Aus der Konfiguration']);
    expect([...el.querySelectorAll('.shown')].map(text)).toEqual(['ma•••@example.com']); // Adresse steht im Feld
    expect(sources.map((s) => s.classList.contains('warn'))).toEqual([false, true, false]);
    expect(el.querySelector<HTMLButtonElement>('.save')!.disabled).toBe(true);
  });

  it('speichert nur Geändertes und verwirft danach die Eingaben', async () => {
    const { http, el, inputs, type, submit, settle } = await render();

    await type(1, 'Geheim 123!');
    await type(2, 'http://192.0.2.10'); // unverändert → wird nicht geschickt
    expect(el.querySelector<HTMLButtonElement>('.save')!.disabled).toBe(false);
    submit();

    const req = http.expectOne('/api/plugins/auto/credentials');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ values: { 'Toyota:Password': 'Geheim 123!' } });
    req.flush({ fields: [USERNAME, { ...PASSWORD, source: 'Stored' }, ADDRESS] });
    await settle();

    expect(inputs().map((i) => i.value)).toEqual(['', '', 'http://192.0.2.10']);
    expect(text(el.querySelectorAll('.source')[1])).toBe('Gespeichert');
    expect(text(el.querySelector('.message'))).toBe('Gespeichert – die Daten werden neu abgerufen.');
    expect(el.querySelector<HTMLButtonElement>('.save')!.disabled).toBe(true);
  });

  it('zeigt Fehler des Hosts am Feld und behält die Eingaben', async () => {
    const { http, el, inputs, type, submit, settle } = await render();

    await type(2, 'ftp://192.0.2.10');
    submit();
    http
      .expectOne('/api/plugins/auto/credentials')
      .flush(
        { errors: { 'Fronius:Systems:0:BaseUrl': ['Adresse wie http://192.168.178.20 angeben.'] } },
        { status: 400, statusText: 'Bad Request' },
      );
    await settle();

    expect(inputs()[2].classList).toContain('invalid');
    expect(inputs()[2].value).toBe('ftp://192.0.2.10');
    expect(text(el.querySelector('.error'))).toBe('Adresse wie http://192.168.178.20 angeben.');
    expect(el.querySelector('.message')!.classList).toContain('warn');

    await type(2, 'http://192.0.2.11');
    expect(el.querySelector('.error')).toBeNull();
    expect(inputs()[2].classList).not.toContain('invalid');
  });

  it('erzeugt einen Schlüssel, zeigt ihn einmal und ersetzt ihn erst nach Bestätigung', async () => {
    const key: CredentialField = { ...PASSWORD, key: 'Astro:ApiKey', label: 'Schlüssel', kind: 'Generated', hint: 'Hinweis' };
    const stored: CredentialField = { ...key, source: 'Stored' };
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CredentialsForm);
    fixture.componentRef.setInput('pluginId', 'astro');
    fixture.detectChanges();
    http.expectOne('/api/plugins/astro/credentials').flush({ fields: [key] });
    const el = fixture.nativeElement as HTMLElement;
    const settle = async () => {
      await fixture.whenStable();
      fixture.detectChanges();
    };
    await settle();
    const button = () => el.querySelector<HTMLButtonElement>('.generate button')!;

    expect(text(el.querySelector('.key'))).toBe('Noch kein Schlüssel');
    expect(el.querySelector('input, [type="submit"]')).toBeNull();
    button().click();
    const first = http.expectOne('/api/plugins/astro/credentials/generate');
    expect(first.request.body).toEqual({ key: 'Astro:ApiKey' });
    first.flush({ value: 'AAAAA-BBBBB', fields: [stored] });
    await settle();
    expect(text(el.querySelector('.key'))).toBe('AAAAA-BBBBB');
    expect(text(el.querySelector('.hint'))).toContain('nur dieses eine Mal');

    button().click();
    await settle();
    http.expectNone('/api/plugins/astro/credentials/generate');
    expect(text(button())).toBe('Wirklich ersetzen?');
    button().click();
    http.expectOne('/api/plugins/astro/credentials/generate').flush(null, { status: 500, statusText: 'Fehler' });
    await settle();
    expect(text(el.querySelector('.message'))).toBe('Kein Schlüssel erzeugt – ist der Dienst erreichbar?');
  });

  it('meldet, wenn der Dienst nicht erreichbar ist', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(CredentialsForm);
    fixture.componentRef.setInput('pluginId', 'pv');
    fixture.detectChanges();
    TestBed.inject(HttpTestingController)
      .expectOne('/api/plugins/pv/credentials')
      .flush(null, { status: 503, statusText: 'Service Unavailable' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(text(fixture.nativeElement.querySelector('.state'))).toBe('Zugangsdaten nicht abrufbar – ist der Dienst erreichbar?');
  });

  it('fasst Felder in Gruppen zusammen und entfernt eine Gruppe erst nach Bestätigung', async () => {
    const field = (n: number, name: string, over: Partial<CredentialField>): CredentialField => ({
      key: `Calendar:Calendars:${n}:${name}`, label: name, kind: 'SecretAddress', hint: null, required: false,
      group: `Kalender ${n}`, source: 'Missing', display: null, ...over,
    });
    const free = (n: number) => [field(n, 'Address', {}), field(n, 'Name', { kind: 'Text' })];
    const { http, el, inputs, type, submit, settle } = await render({
      fields: [field(1, 'Address', { source: 'Stored' }), field(1, 'Name', { kind: 'Text', source: 'Stored', display: 'Familie' }), ...free(2)],
    });

    expect([...el.querySelectorAll('h5')].map((h) => h.textContent)).toEqual(['Kalender 1', 'Kalender 2']);
    expect(inputs().map((i) => i.type)).toEqual(['password', 'text', 'password', 'text']);
    expect(inputs().map((i) => i.value)).toEqual(['', 'Familie', '', '']);

    // Nur der gespeicherte Kalender lässt sich entfernen; eine Eingabe daneben bleibt stehen.
    await type(2, 'https://calendar.example/zwei.ics');
    const remove = () => el.querySelectorAll<HTMLButtonElement>('button.remove');
    expect(remove().length).toBe(1);
    remove()[0].click();
    await settle();
    expect(remove()[0].textContent?.trim()).toBe('Wirklich entfernen?');
    http.expectNone({ method: 'PUT' });
    remove()[0].click();
    const request = http.expectOne({ method: 'PUT' });
    expect(request.request.body).toEqual({ values: { 'Calendar:Calendars:1:Address': '', 'Calendar:Calendars:1:Name': '' } });
    request.flush({ fields: [...free(1), ...free(2)] });
    await settle();
    expect(remove().length).toBe(0);
    expect(inputs().map((i) => i.value)).toEqual(['', '', 'https://calendar.example/zwei.ics', '']);
    expect(el.querySelector('.message')?.textContent).toContain('Kalender 1 entfernt.');

    submit();
    expect(http.expectOne({ method: 'PUT' }).request.body).toEqual({ values: { 'Calendar:Calendars:2:Address': 'https://calendar.example/zwei.ics' } });
  });
});
