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

  it('kodiert die Id und stößt den Abruf per POST an', async () => {
    const result = api.refresh('a/b');
    const req = http.expectOne('/api/plugins/a%2Fb/refresh');
    expect(req.request.method).toBe('POST');
    req.flush(null, { status: 202, statusText: 'Accepted' });
    await result;
  });
});
