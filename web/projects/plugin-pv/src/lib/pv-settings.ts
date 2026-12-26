import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CredentialsForm, PluginInfo } from '@deneb/core';

/** Einstellungen des PV-Plugins (`/settings/pv`): Adressen der Fronius-Datamanager, Zugang zur Wallbox. */
@Component({
  selector: 'dn-pv-settings',
  imports: [CredentialsForm],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h4>Datamanager und Wallbox im Heimnetz</h4>
    <p>
      Die lokale Solar API braucht keine Anmeldung, nur die Adresse jedes Datamanagers. Name und Reihenfolge der
      Anlagen stehen in appsettings.json; eine neue Adresse gilt ab dem nächsten Abruf.
    </p>
    <p>
      Die Wallbox (Fronius Wattpilot) ist optional: Mit Adresse und Passwort zeigt die Übersicht das Auto als eigenen
      Verbraucher. Deneb liest nur und steuert die Wallbox nicht; das Passwort wird verschlüsselt gespeichert.
    </p>
    <dn-credentials-form [pluginId]="info().id" />
  `,
  styles: `
    :host {
      display: block;
    }
    h4 {
      margin: 0;
      font-size: var(--fs-title);
      font-weight: 600;
    }
    p {
      margin: 6px 0 0;
      max-width: 1180px;
      font-size: var(--fs-min);
      line-height: 1.4;
      color: var(--muted);
    }
    p:last-of-type {
      margin-bottom: 20px;
    }
  `,
})
export class PvSettings {
  readonly info = input.required<PluginInfo>();
}
