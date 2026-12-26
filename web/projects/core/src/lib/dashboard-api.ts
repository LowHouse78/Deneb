import { HttpClient, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom, takeUntil } from 'rxjs';
import { CredentialsStatus, GeneratedCredential, PluginInfo } from './models';

/** Meldet sich einmal, wenn `signal` abgebrochen wird oder schon ist. */
function aborted(signal: AbortSignal): Observable<void> {
  return new Observable((subscriber) => {
    const stop = () => subscriber.next();
    if (signal.aborted) {
      stop();
      return undefined;
    }
    signal.addEventListener('abort', stop, { once: true });
    return () => signal.removeEventListener('abort', stop);
  });
}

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

  /**
   * Ein Eintrag der Detailansicht (z. B. eine frühere Astrosession); Fehler, wenn es ihn nicht gibt (404).
   * `signal` bricht die Anfrage ab (das Promise schlägt dann fehl).
   */
  detailItem<T = unknown>(id: string, key: string, signal?: AbortSignal): Promise<T> {
    const item = this.http.get<T>(`/api/plugins/${encodeURIComponent(id)}/detail/${encodeURIComponent(key)}`);
    return firstValueFrom(signal ? item.pipe(takeUntil(aborted(signal))) : item);
  }

  /** Stößt einen Abruf an (202). Das Ergebnis kommt per SignalR. */
  async refresh(id: string): Promise<void> {
    await firstValueFrom(this.http.post(`/api/plugins/${encodeURIComponent(id)}/refresh`, null));
  }

  /** Welche Zugangsdaten das Plugin braucht und ob sie gesetzt sind (ohne die Werte selbst). */
  credentials(id: string): Promise<CredentialsStatus> {
    return firstValueFrom(this.http.get<CredentialsStatus>(`/api/plugins/${encodeURIComponent(id)}/credentials`));
  }

  /**
   * Speichert Zugangsdaten (Schlüssel → Wert; `''` entfernt einen gespeicherten Wert). Der Host stößt danach einen
   * Abruf an. Bei ungültigen Werten 400 mit `errors` je Schlüssel (ValidationProblem).
   */
  saveCredentials(id: string, values: Readonly<Record<string, string>>): Promise<CredentialsStatus> {
    return firstValueFrom(
      this.http.put<CredentialsStatus>(`/api/plugins/${encodeURIComponent(id)}/credentials`, { values }),
    );
  }

  /** Erzeugt einen neuen Schlüssel (Feld der Art `Generated`); der bisherige gilt ab sofort nicht mehr. */
  generateCredential(id: string, key: string): Promise<GeneratedCredential> {
    return firstValueFrom(
      this.http.post<GeneratedCredential>(`/api/plugins/${encodeURIComponent(id)}/credentials/generate`, { key }),
    );
  }

  /** Anzeige-Einstellungen der Plugin-Oberfläche (ein JSON-Objekt); `null` bei 204 (noch nichts gespeichert). */
  preferences<T = unknown>(id: string): Promise<T | null> {
    return this.optional<T>(`/api/plugins/${encodeURIComponent(id)}/preferences`);
  }

  /**
   * Speichert die Anzeige-Einstellungen (ersetzt das ganze Objekt). Der Host meldet danach allen Geräten
   * `PluginPreferencesChanged(id)`.
   */
  savePreferences<T extends object>(id: string, value: T): Promise<T> {
    return firstValueFrom(this.http.put<T>(`/api/plugins/${encodeURIComponent(id)}/preferences`, value));
  }

  private async optional<T>(url: string): Promise<T | null> {
    const response: HttpResponse<T> = await firstValueFrom(this.http.get<T>(url, { observe: 'response' }));
    return response.status === 204 ? null : response.body;
  }
}
