import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CredentialsForm, DashboardStore, PluginInfo } from '@deneb/core';
import { calendarColor } from './events';
import { CalendarTileData } from './models';

/** Einstellungen des Kalender-Plugins (`/settings/calendar`): Stand der Kalender und ihre geheimen iCal-Adressen. */
@Component({
  selector: 'dn-calendar-settings',
  imports: [CredentialsForm],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h4>Kalender</h4>
    @if (data()?.source === 'Demo') {
      <p class="demo">Demo-Daten sind eingeschaltet (Calendar:Mode); gespeicherte Kalender werden nicht abgerufen.</p>
    }
    @if (calendars().length) {
      <ul>
        @for (calendar of calendars(); track calendar.id) {
          <li>
            <span class="dot" [style.background]="calendar.color"></span>
            <span class="name">{{ calendar.name }}</span>
            <span [class.warn]="calendar.error">{{ calendar.error ?? 'Abgerufen' }}</span>
          </li>
        }
      </ul>
    }

    <h4>iCal-Adressen</h4>
    <p>
      In Google Kalender am Computer: Einstellungen → Kalender auswählen → „Kalender integrieren“ → „Privatadresse im
      iCal-Format“ kopieren, für jeden Kalender einzeln. Andere Anbieter mit iCal-Adresse gehen ebenso.
    </p>
    <p>
      Wer die Adresse kennt, kann den Kalender lesen: Deneb speichert sie verschlüsselt und zeigt sie nicht mehr an. Die
      Termine selbst sieht jeder, der diese Oberfläche im Heimnetz öffnet.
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
    .demo {
      margin-bottom: 20px;
      color: var(--c2);
    }
    ul {
      margin: 12px 0 32px;
      padding: 0;
      list-style: none;
      display: grid;
      gap: 10px;
    }
    li {
      display: flex;
      align-items: baseline;
      gap: 14px;
      font-size: var(--fs-min);
      color: var(--muted);
    }
    .dot {
      width: 14px;
      height: 14px;
      flex: none;
      border-radius: 7px;
    }
    .name {
      font-size: var(--fs-body);
      font-weight: 600;
      color: var(--text);
    }
    .warn {
      color: var(--warn);
    }
  `,
})
export class CalendarSettings {
  private readonly store = inject(DashboardStore);

  readonly info = input.required<PluginInfo>();

  protected readonly data = computed(() => this.store.tile(this.info().id) as CalendarTileData | null);

  /** Farben wie in Kachel und Detailansicht. */
  protected readonly calendars = computed(() => {
    const data = this.data();
    if (!data || data.source !== 'ICal') {
      return [];
    }
    return data.calendars.map((c) => ({ ...c, color: calendarColor(data.calendars, c.id) }));
  });
}
