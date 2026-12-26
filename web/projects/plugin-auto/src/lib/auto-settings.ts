import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CredentialsForm, PluginInfo } from '@deneb/core';

/** Einstellungen des Auto-Plugins (`/settings/auto`): Zugangsdaten der MyToyota-App. */
@Component({
  selector: 'dn-auto-settings',
  imports: [CredentialsForm],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h4>Toyota-Konto</h4>
    <p>
      Anmeldung wie in der MyToyota-App. Gespeichertes liegt verschlüsselt im Dienst und wird nie wieder angezeigt –
      zum Ändern neu eingeben. Nach dem Speichern meldet sich der Dienst sofort neu an.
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
      margin: 6px 0 20px;
      max-width: 1180px;
      font-size: var(--fs-min);
      line-height: 1.4;
      color: var(--muted);
    }
  `,
})
export class AutoSettings {
  readonly info = input.required<PluginInfo>();
}
