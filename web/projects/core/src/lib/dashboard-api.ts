import { HttpClient, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PluginInfo } from './models';

/** REST-Zugriff auf den Host (`/api/plugins/…`). */
@Injectable({ providedIn: 'root' })
export class DashboardApi {
  private readonly http = inject(HttpClient);

  plugins(): Promise<PluginInfo[]> {
    return firstValueFrom(this.http.get<PluginInfo[]>('/api/plugins'));
  }

  plugin(id: string): Promise<PluginInfo> {
    return firstValueFrom(this.http.get<PluginInfo>(`/api/plugins/${encodeURIComponent(id)}`));
  }

  /** Kacheldaten; `null` bei 204 (noch keine Daten). */
  tile<T = unknown>(id: string): Promise<T | null> {
    return this.optional<T>(`/api/plugins/${encodeURIComponent(id)}/tile`);
  }

  /** Detaildaten; `null` bei 204 (noch keine Daten). */
  detail<T = unknown>(id: string): Promise<T | null> {
    return this.optional<T>(`/api/plugins/${encodeURIComponent(id)}/detail`);
  }

  /** Stößt einen Abruf an (202). Das Ergebnis kommt per SignalR. */
  async refresh(id: string): Promise<void> {
    await firstValueFrom(this.http.post(`/api/plugins/${encodeURIComponent(id)}/refresh`, null));
  }

  private async optional<T>(url: string): Promise<T | null> {
    const response: HttpResponse<T> = await firstValueFrom(this.http.get<T>(url, { observe: 'response' }));
    return response.status === 204 ? null : response.body;
  }
}
