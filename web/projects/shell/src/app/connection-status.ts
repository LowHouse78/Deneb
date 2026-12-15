import { DOCUMENT, Injectable, computed, inject, signal } from '@angular/core';
import { DashboardStore, IconName, Tone } from '@deneb/core';

export interface ConnectionView {
  readonly label: string;
  readonly icon: IconName;
  readonly tone: Tone;
}

/**
 * Chip im Header: Netz (navigator.onLine, unter Chromium/Linux = Netzwerkschnittstelle aktiv)
 * und Verbindung zum Dienst (SignalR).
 */
@Injectable({ providedIn: 'root' })
export class ConnectionStatus {
  private readonly store = inject(DashboardStore);
  private readonly window = inject(DOCUMENT).defaultView;
  private readonly online = signal(this.window?.navigator.onLine ?? true);

  constructor() {
    this.window?.addEventListener('online', () => this.online.set(true));
    this.window?.addEventListener('offline', () => this.online.set(false));
  }

  readonly view = computed<ConnectionView>(() => {
    if (!this.online()) {
      return { label: 'Offline', icon: 'wifi-off', tone: 'warn' };
    }
    switch (this.store.hubState()) {
      case 'connected':
        return { label: 'WLAN', icon: 'wifi', tone: 'ok' };
      case 'connecting':
        return { label: 'Verbinde …', icon: 'wifi', tone: 'muted' };
      case 'reconnecting':
      case 'disconnected':
        return { label: 'Dienst getrennt', icon: 'wifi-off', tone: 'warn' };
    }
  });
}
