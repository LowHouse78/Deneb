import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DashboardApi } from './dashboard-api';

describe('DashboardApi', () => {
  let api: DashboardApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(DashboardApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('liefert null, solange das Plugin keine Daten hat (204)', async () => {
    const result = api.tile('auto');
    http.expectOne('/api/plugins/auto/tile').flush(null, { status: 204, statusText: 'No Content' });
    expect(await result).toBeNull();
  });

  it('liefert die Detaildaten bei 200', async () => {
    const result = api.detail('auto');
    http.expectOne('/api/plugins/auto/detail').flush({ fetchedAt: 'x' });
    expect(await result).toEqual({ fetchedAt: 'x' });
  });

  it('lädt einen einzelnen Eintrag der Detailansicht', async () => {
    const result = api.detailItem('astro', '20261217T183715Z');
    http.expectOne('/api/plugins/astro/detail/20261217T183715Z').flush({ session: 'x' });
    expect(await result).toEqual({ session: 'x' });

    const missing = api.detailItem('astro', 'a/b');
    http.expectOne('/api/plugins/astro/detail/a%2Fb').flush(null, { status: 404, statusText: 'Not Found' });
    await expect(missing).rejects.toMatchObject({ status: 404 });
  });

  it('bricht das Laden eines Eintrags ab', async () => {
    const controller = new AbortController();
    const result = api.detailItem('pv', '2026-12-16', controller.signal);
    const request = http.expectOne('/api/plugins/pv/detail/2026-12-16');

    controller.abort();
    await expect(result).rejects.toThrow();
    expect(request.cancelled).toBe(true);

    await expect(api.detailItem('pv', '2026-12-15', controller.signal)).rejects.toThrow();
    http.expectNone('/api/plugins/pv/detail/2026-12-15');
  });

  it('schickt Zugangsdaten per PUT als JSON', async () => {
    const result = api.saveCredentials('auto', { 'Toyota:Password': 'x' });
    const req = http.expectOne('/api/plugins/auto/credentials');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ values: { 'Toyota:Password': 'x' } });
    req.flush({ fields: [] });
    expect(await result).toEqual({ fields: [] });
  });

  it('lädt Anzeige-Einstellungen (204 = noch keine) und speichert sie per PUT', async () => {
    const empty = api.preferences('astro');
    http.expectOne('/api/plugins/astro/preferences').flush(null, { status: 204, statusText: 'No Content' });
    expect(await empty).toBeNull();

    const saved = api.savePreferences('astro', { compare: true });
    const req = http.expectOne('/api/plugins/astro/preferences');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ compare: true });
    req.flush({ compare: true });
    expect(await saved).toEqual({ compare: true });
  });

  it('kodiert die Id und stößt den Abruf per POST an', async () => {
    const result = api.refresh('a/b');
    const req = http.expectOne('/api/plugins/a%2Fb/refresh');
    expect(req.request.method).toBe('POST');
    req.flush(null, { status: 202, statusText: 'Accepted' });
    await result;
  });
});
