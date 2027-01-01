import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { DashboardApi } from '../dashboard-api';
import { CredentialField } from '../models';

type LoadState = 'loading' | 'ready' | 'error';

/** Hosts, auf denen die Eingabe den Rechner nicht verlässt (Kiosk am Pi, Entwicklung). */
const LOCAL_HOSTS = new Set(['localhost', '127.0.0.1', '[::1]']);

/**
 * Formular für die Zugangsdaten eines Plugins (`/api/plugins/{id}/credentials`), für die Einstellungen-Komponenten
 * der Plugins.
 *
 * - Passwörter, API-Schlüssel und Benutzernamen werden verdeckt eingegeben (`type="password"`) und nie vorbelegt:
 *   Der Host liefert sie nicht zurück. Ein leeres Feld bleibt beim Speichern unverändert.
 * - Adressen und Texte sind sichtbar und mit dem aktuellen Wert vorbelegt; geheime Adressen sind verdeckt wie Passwörter.
 * - Felder mit `group` stehen unter einer Überschrift; ihre gespeicherten Werte lassen sich zusammen entfernen
 *   (zweites Tippen bestätigt).
 * - Schlüssel der Art `Generated` erzeugt der Host; sie stehen nur bis zum Verlassen der Ansicht im Klartext da.
 *   Ersetzen braucht ein zweites Tippen, weil der bisherige Schlüssel sofort ungültig wird.
 * - Nach dem Speichern werden die Eingaben verworfen; der Host ruft das Plugin sofort neu ab.
 */
@Component({
  selector: 'dn-credentials-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (state()) {
      @case ('loading') {
        <div class="state">Lade Zugangsdaten …</div>
      }
      @case ('error') {
        <div class="state warn">Zugangsdaten nicht abrufbar – ist der Dienst erreichbar?</div>
      }
      @default {
        <form novalidate autocomplete="off" (submit)="save($event)">
          @for (field of fields(); track field.key; let i = $index) {
            @if (field.group; as group) {
              @if (group !== fields()[i - 1]?.group) {
                <div class="group">
                  <h5>{{ group }}</h5>
                  @if (removable(group)) {
                    <button
                      type="button"
                      class="save remove"
                      [class.danger]="confirming() === group"
                      [disabled]="saving()"
                      (click)="removeGroup(group)"
                    >
                      {{ confirming() === group ? 'Wirklich entfernen?' : 'Entfernen' }}
                    </button>
                  }
                </div>
              }
            }
            <div class="row">
              <label class="label" [for]="inputId(field)">
                <span class="name">{{ field.label }}</span>
                <span class="source" [class.warn]="field.source === 'Missing' && field.required">{{ sourceText(field) }}</span>
                @if (field.kind === 'Identifier' && field.display) {
                  <span class="shown">{{ field.display }}</span>
                }
              </label>
              <div class="control">
                @if (field.kind === 'Generated') {
                  <div class="generate">
                    <output class="key" [id]="inputId(field)" [class.empty]="!generated()[field.key]">{{
                      generated()[field.key] ?? (field.source === 'Missing' ? 'Noch kein Schlüssel' : 'Gesetzt – nicht mehr einsehbar')
                    }}</output>
                    <button
                      type="button"
                      class="save"
                      [class.danger]="confirming() === field.key"
                      [disabled]="saving()"
                      (click)="generate(field)"
                    >
                      {{ confirming() === field.key ? 'Wirklich ersetzen?' : field.source === 'Missing' ? 'Erzeugen' : 'Neu erzeugen' }}
                    </button>
                  </div>
                } @else {
                <input
                  [id]="inputId(field)"
                  [type]="isVisible(field) ? 'text' : 'password'"
                  [attr.inputmode]="field.kind === 'Address' ? 'url' : null"
                  [attr.autocomplete]="isVisible(field) ? 'off' : 'new-password'"
                  autocapitalize="off"
                  spellcheck="false"
                  [placeholder]="placeholder(field)"
                  [value]="valueOf(field)"
                  [class.invalid]="errors()[field.key]"
                  [attr.aria-invalid]="errors()[field.key] ? true : null"
                  (input)="edit(field.key, $event)"
                />
                }
                @if (errors()[field.key]; as error) {
                  <div class="error">{{ error }}</div>
                } @else if (confirming() === field.key) {
                  <div class="error">Der bisherige Schlüssel gilt dann sofort nicht mehr.</div>
                } @else if (generated()[field.key]) {
                  <div class="hint">Jetzt abschreiben – er wird nur dieses eine Mal angezeigt. {{ field.hint }}</div>
                } @else if (field.hint) {
                  <div class="hint">{{ field.hint }}</div>
                }
              </div>
            </div>
          }
          @if (message() || editable()) {
          <div class="actions">
            <span class="message" [class.warn]="message()?.warn" role="status">
              {{ message()?.text ?? (insecure ? 'Unverschlüsselte Verbindung (HTTP) – nur im eigenen Heimnetz eingeben.' : '') }}
            </span>
            @if (editable()) {
              <button type="submit" class="save" [disabled]="!dirty() || saving()">
                {{ saving() ? 'Speichert …' : 'Speichern' }}
              </button>
            }
          </div>
          }
        </form>
      }
    }
  `,
  styles: `
    :host {
      display: block;
    }
    .state {
      font-size: var(--fs-body);
      color: var(--muted);
    }
    .warn {
      color: var(--warn);
    }
    form {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    .group {
      display: flex;
      align-items: center;
      justify-content: space-between;
      min-height: var(--touch-min);
    }
    .group:not(:first-child) {
      margin-top: 8px;
      padding-top: 16px;
      border-top: 1px solid var(--line);
    }
    h5 {
      margin: 0;
      font-size: 28px;
      font-weight: 600;
    }
    .row {
      display: grid;
      grid-template-columns: 300px minmax(0, 1fr);
      gap: 32px;
      align-items: start;
    }
    .label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      padding-top: 12px;
    }
    .name {
      font-size: var(--fs-body);
      font-weight: 600;
    }
    .source,
    .shown {
      font-size: var(--fs-min);
      color: var(--muted);
    }
    .shown {
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    .source.warn {
      color: var(--warn);
    }
    input {
      box-sizing: border-box;
      width: 100%;
      height: var(--touch-min);
      padding: 0 26px;
      border-radius: var(--radius-field);
      border: 1px solid var(--line);
      background: var(--panel2);
      color: var(--text);
      font: inherit;
      font-size: 28px;
    }
    input::placeholder {
      color: var(--muted);
      opacity: 1;
    }
    input:focus {
      outline: none;
      border-color: var(--c1);
    }
    input.invalid {
      border-color: var(--warn);
    }
    .hint,
    .error {
      margin-top: 8px;
      font-size: var(--fs-min);
      color: var(--muted);
    }
    .error {
      color: var(--warn);
    }
    .actions {
      display: flex;
      align-items: center;
      justify-content: flex-end;
      gap: 28px;
    }
    .message {
      font-size: var(--fs-min);
      color: var(--muted);
      text-align: right;
    }
    .message.warn {
      color: var(--warn);
    }
    .save {
      height: var(--touch-min);
      min-width: 240px;
      flex: none;
      padding: 0 40px;
      border: none;
      border-radius: var(--radius-button);
      background: var(--text);
      color: var(--bg);
      font-size: var(--fs-body);
      font-weight: 600;
    }
    .generate {
      display: flex;
      gap: 20px;
    }
    .key {
      flex: 1;
      display: flex;
      align-items: center;
      min-width: 0;
      height: var(--touch-min);
      box-sizing: border-box;
      padding: 0 26px;
      border-radius: var(--radius-field);
      border: 1px solid var(--line);
      background: var(--panel2);
      font-size: 26px;
      font-weight: 600;
      font-variant-numeric: tabular-nums;
      white-space: nowrap;
      user-select: all;
    }
    .key.empty {
      color: var(--muted);
      font-size: 28px;
      font-weight: 400;
      user-select: none;
    }
    .save.remove:not(.danger) {
      background: var(--panel2);
      border: 1px solid var(--line);
      color: var(--text);
    }
    .save.danger {
      background: var(--warn);
      color: var(--onAccent);
    }
    .save:disabled {
      background: var(--panel2);
      color: var(--muted);
      cursor: default;
    }
    /* Handy: Bezeichnung über dem Feld, Knöpfe über die ganze Breite */
    @container stage (max-width: 1200px) {
      .row {
        grid-template-columns: minmax(0, 1fr);
        gap: 10px;
      }
      .label {
        flex-direction: row;
        flex-wrap: wrap;
        align-items: baseline;
        gap: 0 16px;
      }
      .generate,
      .actions {
        flex-direction: column;
        align-items: stretch;
        gap: 14px;
      }
      .message {
        text-align: left;
      }
      .message:empty {
        display: none;
      }
      .key {
        flex: none;
        height: auto;
        min-height: var(--touch-min);
        padding: 12px 20px;
        white-space: normal;
        overflow-wrap: anywhere;
      }
    }
  `,
})
export class CredentialsForm {
  private readonly api = inject(DashboardApi);

  readonly pluginId = input.required<string>();

  protected readonly state = signal<LoadState>('loading');
  protected readonly fields = signal<readonly CredentialField[]>([]);
  /** Eingaben je Schlüssel; nur was hier steht, wird gespeichert. */
  protected readonly draft = signal<Readonly<Record<string, string>>>({});
  protected readonly errors = signal<Readonly<Record<string, string>>>({});
  protected readonly saving = signal(false);
  /** Gerade erzeugte Schlüssel im Klartext, nur bis die Ansicht verlassen wird. */
  protected readonly generated = signal<Readonly<Record<string, string | undefined>>>({});
  /** Feld, dessen Schlüssel beim nächsten Tippen ersetzt, oder Gruppe, die dann entfernt wird. */
  protected readonly confirming = signal<string | null>(null);
  protected readonly editable = computed(() => this.fields().some((f) => f.kind !== 'Generated'));
  protected readonly message = signal<{ text: string; warn: boolean } | null>(null);

  /** Eingabe über das Netz statt am Gerät selbst und ohne HTTPS. */
  protected readonly insecure = (() => {
    const location = inject(DOCUMENT).location;
    return location?.protocol === 'http:' && !LOCAL_HOSTS.has(location.hostname);
  })();

  /** Zu speichernde Werte: geänderte sichtbare Felder und alles, was in verdeckte Felder eingegeben wurde. */
  protected readonly changes = computed(() => {
    const draft = this.draft();
    const changes: Record<string, string> = {};
    for (const field of this.fields()) {
      const value = draft[field.key];
      if (value === undefined) {
        continue;
      }
      if (this.isVisible(field) ? value.trim() !== (field.display ?? '') : value !== '') {
        changes[field.key] = value;
      }
    }
    return changes;
  });
  protected readonly dirty = computed(() => Object.keys(this.changes()).length > 0);

  constructor() {
    effect(() => {
      const id = this.pluginId();
      untracked(() => void this.load(id));
    });
  }

  /** Sichtbar und vorbelegt statt verdeckt. */
  protected isVisible(field: CredentialField): boolean {
    return field.kind === 'Address' || field.kind === 'Text';
  }

  protected inputId(field: CredentialField): string {
    return `credential-${this.pluginId()}-${field.key.replace(/[^a-zA-Z0-9]+/g, '-')}`;
  }

  protected valueOf(field: CredentialField): string {
    return this.draft()[field.key] ?? (this.isVisible(field) ? (field.display ?? '') : '');
  }

  protected sourceText(field: CredentialField): string {
    switch (field.source) {
      case 'Stored':
        return 'Gespeichert';
      case 'Configuration':
        return 'Aus der Konfiguration';
      case 'Missing':
        return field.required ? 'Fehlt' : 'Nicht gesetzt';
    }
  }

  protected placeholder(field: CredentialField): string {
    if (field.kind === 'Address') {
      return 'http://192.168.178.20';
    }
    if (field.kind === 'Text') {
      return '';
    }
    return field.source === 'Missing' ? 'Eingeben' : 'Gesetzt – zum Ändern neu eingeben';
  }

  protected edit(key: string, event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.draft.update((d) => ({ ...d, [key]: value }));
    this.errors.update((errors) => {
      const next: Record<string, string> = { ...errors };
      delete next[key];
      return next;
    });
    this.message.set(null);
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    await this.store(this.changes(), 'Gespeichert – die Daten werden neu abgerufen.');
  }

  protected removable(group: string): boolean {
    return this.fields().some((f) => f.group === group && f.source === 'Stored');
  }

  protected async removeGroup(group: string): Promise<void> {
    if (this.confirming() !== group) {
      this.confirming.set(group);
      return;
    }
    const stored = this.fields().filter((f) => f.group === group && f.source === 'Stored');
    await this.store(Object.fromEntries(stored.map((f) => [f.key, ''])), `${group} entfernt.`);
  }

  /** Schickt die Werte an den Host; andere Eingaben im Formular bleiben dabei stehen. */
  private async store(values: Readonly<Record<string, string>>, done: string): Promise<void> {
    if (Object.keys(values).length === 0 || this.saving()) {
      return;
    }
    this.confirming.set(null);
    this.saving.set(true);
    this.message.set(null);
    try {
      const status = await this.api.saveCredentials(this.pluginId(), values);
      this.fields.set(status.fields);
      // Gespeichertes nicht länger als nötig im Speicher halten
      this.draft.update((draft) => Object.fromEntries(Object.entries(draft).filter(([key]) => !(key in values))));
      this.errors.set({});
      this.message.set({ text: done, warn: false });
    } catch (error) {
      const fieldErrors = validationErrors(error);
      this.errors.set(fieldErrors ?? {});
      this.message.set({
        text: fieldErrors ? 'Nicht gespeichert – bitte die markierten Felder prüfen.' : 'Speichern fehlgeschlagen – ist der Dienst erreichbar?',
        warn: true,
      });
    } finally {
      this.saving.set(false);
    }
  }

  protected async generate(field: CredentialField): Promise<void> {
    if (this.saving()) {
      return;
    }
    if (field.source !== 'Missing' && this.confirming() !== field.key) {
      this.confirming.set(field.key);
      return;
    }
    const id = this.pluginId();
    this.confirming.set(null);
    this.message.set(null);
    this.saving.set(true);
    try {
      const result = await this.api.generateCredential(id, field.key);
      if (id === this.pluginId()) {
        this.fields.set(result.fields);
        this.generated.update((g) => ({ ...g, [field.key]: result.value }));
      }
    } catch {
      this.message.set({ text: 'Kein Schlüssel erzeugt – ist der Dienst erreichbar?', warn: true });
    } finally {
      this.saving.set(false);
    }
  }

  private async load(id: string): Promise<void> {
    this.state.set('loading');
    this.draft.set({});
    this.generated.set({});
    this.confirming.set(null);
    this.errors.set({});
    this.message.set(null);
    try {
      const status = await this.api.credentials(id);
      if (id === this.pluginId()) {
        this.fields.set(status.fields);
        this.state.set('ready');
      }
    } catch {
      if (id === this.pluginId()) {
        this.state.set('error');
      }
    }
  }
}

/** Fehler je Feld aus einer 400-Antwort (ValidationProblem), sonst `null`. */
function validationErrors(error: unknown): Record<string, string> | null {
  if (!(error instanceof HttpErrorResponse) || error.status !== 400) {
    return null;
  }
  const errors = (error.error as { errors?: Record<string, string[]> } | null)?.errors;
  if (!errors) {
    return null;
  }
  return Object.fromEntries(Object.entries(errors).map(([key, messages]) => [key, messages[0] ?? 'Ungültig']));
}
