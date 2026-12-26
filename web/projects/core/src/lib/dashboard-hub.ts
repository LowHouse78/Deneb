import { Injectable, OnDestroy, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { Subject } from 'rxjs';

/** `connecting` = erster Verbindungsaufbau; `reconnecting`/`disconnected` = Verbindung verloren, neue Versuche laufen. */
export type HubState = 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

/** Wartezeit bis zum nächsten Verbindungsversuch: schnell anfangen, dann höchstens alle 30 s. */
export function retryDelayMs(attempt: number): number {
  return Math.min(30_000, 1_000 * 2 ** Math.min(attempt, 5));
}

/**
 * SignalR-Verbindung zu `/hubs/dashboard`. Verbindet sich nach einem Abbruch (z. B. Neustart des Dienstes)
 * selbst wieder und meldet das über `connected$`, damit alle Daten neu geladen werden.
 */
@Injectable({ providedIn: 'root' })
export class DashboardHub implements OnDestroy {
  readonly state = signal<HubState>('disconnected');
  /** `PluginUpdated(id)`: neue Daten. */
  readonly updated$ = new Subject<string>();
  /** `PluginRefreshFailed(id)`: Abruf fehlgeschlagen, Daten unverändert. */
  readonly failed$ = new Subject<string>();
  /** `PluginPreferencesChanged(id)`: Anzeige-Einstellungen wurden gespeichert (von irgendeinem Gerät). */
  readonly preferencesChanged$ = new Subject<string>();
  /** Verbindung (wieder) hergestellt; vorher verpasste Meldungen sind verloren. */
  readonly connected$ = new Subject<void>();

  private connection?: HubConnection;
  private retryTimer?: ReturnType<typeof setTimeout>;
  private attempt = 0;
  private stopped = false;

  start(): void {
    if (this.connection) {
      return;
    }
    this.stopped = false;
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/dashboard')
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (ctx) => retryDelayMs(ctx.previousRetryCount) })
      .configureLogging(LogLevel.Warning)
      .build();
    connection.on('PluginUpdated', (id: string) => this.updated$.next(id));
    connection.on('PluginRefreshFailed', (id: string) => this.failed$.next(id));
    connection.on('PluginPreferencesChanged', (id: string) => this.preferencesChanged$.next(id));
    connection.onreconnecting(() => this.state.set('reconnecting'));
    connection.onreconnected(() => this.onConnected());
    connection.onclose(() => this.scheduleStart());
    this.connection = connection;
    void this.connect();
  }

  ngOnDestroy(): void {
    this.stopped = true;
    clearTimeout(this.retryTimer);
    void this.connection?.stop();
  }

  private async connect(): Promise<void> {
    const connection = this.connection;
    if (!connection || this.stopped || connection.state !== HubConnectionState.Disconnected) {
      return;
    }
    if (this.attempt === 0) {
      this.state.set('connecting'); // spätere Versuche bleiben „disconnected“, damit die Anzeige nicht flackert
    }
    try {
      await connection.start();
      this.onConnected();
    } catch {
      this.scheduleStart();
    }
  }

  /** Der erste Start und ein endgültig abgebrochener Reconnect werden hier wiederholt. */
  private scheduleStart(): void {
    if (this.stopped) {
      return;
    }
    this.state.set('disconnected');
    clearTimeout(this.retryTimer);
    this.retryTimer = setTimeout(() => void this.connect(), retryDelayMs(this.attempt++));
  }

  private onConnected(): void {
    this.attempt = 0;
    this.state.set('connected');
    this.connected$.next();
  }
}
