import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DashboardApi, SlideshowStatus } from '@deneb/core';
import { DEFAULT_GENERAL_PREFS, GeneralPreferences, GeneralPrefsState, IDLE_MINUTES, SLIDE_SECONDS } from './general-preferences';
import { PowerOff } from './power-off';

/** Einstellbare Zeit mit festen Stufen. */
type TimeKey = 'dimAfterMinutes' | 'slideshowAfterMinutes' | 'slideshowSeconds';

interface TimeRow {
  readonly key: TimeKey;
  readonly label: string;
  readonly note: string;
  readonly value: string;
  readonly shorter: number | undefined;
  readonly longer: number | undefined;
  /** `undefined` = lässt sich nicht ausschalten. */
  readonly off: boolean | undefined;
}

/**
 * Einstellungen → Allgemein (`/settings/general`): alles, was zu keinem Plugin gehört. Bisher, was das Display bei
 * Inaktivität tut (abdunkeln oder Diashow), und das Herunterfahren; weitere Themen bekommen hier einen eigenen `<section>`.
 */
@Component({
  selector: 'dn-general-settings',
  imports: [PowerOff],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (saveFailed()) {
      <p class="status warn" role="alert">
        Nicht gespeichert – der Dienst ist nicht erreichbar. Neuer Versuch, sobald die Verbindung wieder steht.
      </p>
    } @else if (!prefs.ready()) {
      <p class="status" role="status">Einstellungen werden geladen …</p>
    }

    <section>
      <h3>Display bei Inaktivität</h3>
      <p>
        @if (slideshow()) {
          Berührt eine Zeit lang niemand das Display am Raspberry Pi, zeigt es Bilder in voller Helligkeit und wird nicht
          abgedunkelt. Die erste Berührung beendet nur die Diashow. Handys und PCs betrifft das nicht.
        } @else {
          Berührt eine Zeit lang niemand das Display am Raspberry Pi, wird es so dunkel wie möglich. Die erste Berührung macht
          es nur wieder hell. Handys und PCs betrifft das nicht.
        }
      </p>
      <fieldset [disabled]="!prefs.ready()">
        <button type="button" class="toggle" role="switch" [attr.aria-checked]="slideshow()" (click)="toggleSlideshow()">
          <span class="txt">
            <b>Diashow</b>
            <small>Bilder zeigen statt abdunkeln</small>
          </span>
          <span class="switch" aria-hidden="true"></span>
        </button>
        @for (row of rows(); track row.key) {
          <div class="row" [class.off]="row.off">
            <div class="txt">
              <b>{{ row.label }}</b>
              <small>{{ row.note }}</small>
            </div>
            <div class="stepper">
              <button
                type="button"
                [attr.aria-label]="row.label + ': Zeit verkürzen'"
                [disabled]="row.shorter === undefined"
                (click)="set(row.key, row.shorter)"
              >
                −
              </button>
              <output>{{ row.value }}</output>
              <button
                type="button"
                [attr.aria-label]="row.label + ': Zeit verlängern'"
                [disabled]="row.longer === undefined"
                (click)="set(row.key, row.longer)"
              >
                +
              </button>
            </div>
            @if (row.off !== undefined) {
              <button type="button" class="pill" [class.on]="row.off" [attr.aria-pressed]="row.off" (click)="toggleDimOff()">Aus</button>
            }
          </div>
        }
      </fieldset>
      @if (slideshow()) {
        @if (images(); as images) {
          <p class="status images" [class.warn]="images.count === 0">
            @if (images.count === 0) {
              Noch keine Bilder, die Diashow startet nicht. Kopiere sie auf den Raspberry Pi nach
            } @else {
              {{ images.count === 1 ? '1 Bild' : images.count + ' Bilder' }} in
            }
            <code>{{ images.path }}</code>
            <small>JPG, PNG, WebP, AVIF, GIF oder BMP, auch in Unterordnern. HEIC-Fotos vom iPhone vorher in JPG umwandeln.</small>
          </p>
        }
      } @else if (available() === false) {
        <p class="status warn">
          Ohne Wirkung: Das Gerät, auf dem Deneb läuft, hat kein Display mit regelbarer Helligkeit, oder Deneb darf sie nicht ändern.
        </p>
      }
    </section>

    <dn-power-off />
  `,
  styleUrl: './general-settings.css',
})
export class GeneralSettings {
  protected readonly prefs = inject(GeneralPreferences);
  protected readonly saveFailed = computed(() => this.prefs.saveState() === 'error');
  protected readonly slideshow = computed(() => this.prefs.state().slideshow);

  /** Beide: `undefined` = noch nicht bekannt. */
  protected readonly available = signal<boolean | undefined>(undefined);
  protected readonly images = signal<SlideshowStatus | undefined>(undefined);

  protected readonly rows = computed<TimeRow[]>(() => {
    const state = this.prefs.state();
    if (state.slideshow) {
      return [
        this.row(state, 'slideshowAfterMinutes', 'Diashow starten', 'nach der letzten Berührung'),
        this.row(state, 'slideshowSeconds', 'Bildwechsel', 'so lange bleibt ein Bild stehen'),
      ];
    }
    const off = state.dimAfterMinutes === 'off';
    return [{ ...this.row(state, 'dimAfterMinutes', 'Abdunkeln', off ? 'Display bleibt immer hell' : 'nach der letzten Berührung'), off }];
  });

  constructor() {
    const api = inject(DashboardApi);
    // Dienst nicht erreichbar: kein Urteil über Display und Bilder
    api.display().then((display) => this.available.set(display.available), () => undefined);
    api.slideshow().then((images) => this.images.set(images), () => undefined);
  }

  protected set(key: TimeKey, value: number | undefined): void {
    if (value !== undefined) {
      this.prefs.update({ [key]: value });
    }
  }

  protected toggleSlideshow(): void {
    this.prefs.update({ slideshow: !this.slideshow() });
  }

  protected toggleDimOff(): void {
    const off = this.prefs.state().dimAfterMinutes === 'off';
    this.prefs.update({ dimAfterMinutes: off ? DEFAULT_GENERAL_PREFS.dimAfterMinutes : 'off' });
  }

  private row(state: GeneralPrefsState, key: TimeKey, label: string, note: string): TimeRow {
    const seconds = key === 'slideshowSeconds';
    const steps: readonly number[] = seconds ? SLIDE_SECONDS : IDLE_MINUTES;
    const current = state[key];
    const common = { key, label, note, off: undefined };
    if (current === 'off') {
      // Mit + und − geht es beim Standard weiter.
      const start = DEFAULT_GENERAL_PREFS[key] as number;
      return { ...common, value: 'Aus', shorter: start, longer: start };
    }
    const index = steps.indexOf(current);
    return { ...common, value: duration(seconds ? current : current * 60), shorter: steps[index - 1], longer: steps[index + 1] };
  }
}

/** „30 s“, „5 min“, „1 h“ – die Stufen gehen immer glatt auf. */
function duration(seconds: number): string {
  return seconds < 60 ? `${seconds} s` : seconds < 3600 ? `${seconds / 60} min` : `${seconds / 3600} h`;
}
