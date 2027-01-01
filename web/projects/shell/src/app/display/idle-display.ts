import { HttpErrorResponse } from '@angular/common/http';
import { DOCUMENT, DestroyRef, Injectable, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DashboardApi, DashboardHub, DisplayLevel, KioskMode } from '@deneb/core';
import { GeneralPreferences } from '../settings/general-preferences';

/** So lange nach dem Loslassen fängt die Abdeckung noch alles ab: Der Klick kommt erst nach `pointerup`. */
export const UNCOVER_DELAY_MS = 300;
/** Falls nach der Berührung kein `pointerup` kommt. */
const UNCOVER_FALLBACK_MS = 2_000;
/** Aufhellen fehlgeschlagen: so bald noch einmal, sonst bliebe das Display dunkel (oder nach der Diashow zu hell). */
export const WAKE_RETRY_MS = 2_000;

/**
 * Was das Display am Pi tut, wenn eine Zeit lang niemand es berührt (Einstellungen → Allgemein): **entweder** abdunkeln
 * **oder** die Diashow mit voller Helligkeit, nie beides. Nur im Kiosk; die Helligkeit ändert der Host. Solange
 * {@link covered} gilt, liegt eine unsichtbare Abdeckung über der Oberfläche: Die erste Berührung beendet nur den
 * Ruhezustand und löst nichts aus.
 */
@Injectable({ providedIn: 'root' })
export class IdleDisplay {
  private readonly api = inject(DashboardApi);
  private readonly kiosk = inject(KioskMode).active;
  private readonly prefs = this.kiosk ? inject(GeneralPreferences) : undefined;
  private readonly slideshowOn = computed(() => this.prefs?.state().slideshow === true);
  private readonly minutes = computed(() => {
    if (!this.prefs?.ready()) {
      return 'off';
    }
    const { slideshowAfterMinutes, dimAfterMinutes } = this.prefs.state();
    return this.slideshowOn() ? slideshowAfterMinutes : dimAfterMinutes;
  });

  readonly covered = signal(false);
  /** Die Diashow läuft. */
  readonly slideshow = signal(false);

  /** Gewünschte Helligkeit (`Full` = Diashow); der Host bekommt sie in {@link sync}. */
  private level: DisplayLevel = 'Normal';
  private syncing = false;
  private idleTimer?: ReturnType<typeof setTimeout>;
  private uncoverTimer?: ReturnType<typeof setTimeout>;
  private retryTimer?: ReturnType<typeof setTimeout>;

  constructor() {
    if (!this.kiosk) {
      return;
    }
    const window = inject(DOCUMENT).defaultView!;
    const destroyRef = inject(DestroyRef);

    // Bewusst ohne `pointermove`: Chromium meldet es auch, wenn sich nur die Seite unter dem Zeiger ändert.
    const listeners: [string, (event: Event) => void][] = [
      ['pointerdown', () => this.onPointerDown()],
      ['pointerup', () => this.onPointerUp()],
      ['pointercancel', () => this.onPointerUp()],
      ['keydown', (event) => this.onKeyOrWheel(event)],
      ['wheel', (event) => this.onKeyOrWheel(event)],
    ];
    const options = { capture: true, passive: false };
    listeners.forEach(([name, listener]) => window.addEventListener(name, listener, options));
    destroyRef.onDestroy(() => {
      listeners.forEach(([name, listener]) => window.removeEventListener(name, listener, options));
      [this.idleTimer, this.uncoverTimer, this.retryTimer].forEach((timer) => clearTimeout(timer));
    });

    // Neue Einstellung: Zeit beginnt von vorn; gilt der laufende Ruhezustand nicht mehr → beenden.
    effect(() => {
      const idleLevel = this.minutes() === 'off' ? 'Normal' : this.idleLevel();
      if (this.level !== 'Normal' && this.level !== idleLevel) {
        this.wake();
        this.covered.set(false);
      }
      this.restartIdleTimer();
    });

    // Nach dem Laden der Seite und nach einem Neustart des Dienstes (er beginnt hell) gilt wieder der Zustand von hier.
    inject(DashboardHub)
      .connected$.pipe(takeUntilDestroyed(destroyRef))
      .subscribe(() => {
        void this.sync();
        this.restartIdleTimer();
      });
  }

  private idleLevel(): DisplayLevel {
    return this.slideshowOn() ? 'Full' : 'Dimmed';
  }

  private onPointerDown(): void {
    this.wake();
    if (this.covered()) {
      this.uncoverIn(UNCOVER_FALLBACK_MS);
    }
  }

  private onPointerUp(): void {
    if (this.covered() && this.level === 'Normal') {
      this.uncoverIn(UNCOVER_DELAY_MS);
    }
  }

  private onKeyOrWheel(event: Event): void {
    if (this.covered()) {
      event.preventDefault();
      event.stopImmediatePropagation();
      this.covered.set(false);
    }
    this.wake();
  }

  private uncoverIn(ms: number): void {
    clearTimeout(this.uncoverTimer);
    this.uncoverTimer = setTimeout(() => this.covered.set(false), ms);
  }

  private restartIdleTimer(): void {
    clearTimeout(this.idleTimer);
    this.idleTimer = undefined;
    const minutes = this.minutes();
    if (minutes !== 'off' && this.level === 'Normal') {
      this.idleTimer = setTimeout(() => void this.goIdle(), minutes * 60_000);
    }
  }

  private async goIdle(): Promise<void> {
    const level = this.idleLevel();
    if (level === 'Full') {
      const timer = this.idleTimer;
      const hasImages = await this.hasImages();
      if (timer !== this.idleTimer) {
        return; // inzwischen berührt oder Einstellung geändert
      }
      if (!hasImages) {
        this.restartIdleTimer(); // nichts zu zeigen: Oberfläche stehen lassen, später noch einmal nachsehen
        return;
      }
    }
    clearTimeout(this.uncoverTimer);
    this.level = level;
    this.covered.set(true);
    this.slideshow.set(level === 'Full');
    void this.sync();
  }

  /** `false` auch an anderen Geräten (403): Die Bilder gibt der Host nur am Gerät selbst heraus. */
  private async hasImages(): Promise<boolean> {
    try {
      return (await this.api.slideshowImages()).length > 0;
    } catch {
      return false;
    }
  }

  private wake(): void {
    if (this.level !== 'Normal') {
      this.level = 'Normal';
      this.slideshow.set(false);
      void this.sync();
    }
    this.restartIdleTimer();
  }

  /** Immer nur eine Anfrage gleichzeitig, sonst könnte „dunkel“ das spätere „hell“ überholen. */
  private async sync(): Promise<void> {
    if (this.syncing) {
      return;
    }
    clearTimeout(this.retryTimer);
    this.syncing = true;
    let sent: DisplayLevel;
    do {
      sent = this.level;
      const result = await this.send(sent);
      if (result !== 'ok' && sent === 'Dimmed' && this.level === 'Dimmed') {
        // Nicht (sicher) abgedunkelt: keine Abdeckung stehen lassen und wieder „hell“ melden, falls nur die Antwort fehlte.
        // Neuer Versuch nach der nächsten Berührung oder Verbindung. Die Diashow läuft dagegen auch ohne regelbare Helligkeit.
        this.level = 'Normal';
        this.covered.set(false);
      }
      if (result === 'retry' && sent !== 'Dimmed' && sent === this.level) {
        this.retryTimer = setTimeout(() => void this.sync(), WAKE_RETRY_MS);
      }
    } while (sent !== this.level);
    this.syncing = false;
  }

  /** `unavailable`: kein regelbares Display oder nicht am Gerät selbst; `retry`: Dienst gerade nicht erreichbar. */
  private async send(level: DisplayLevel): Promise<'ok' | 'unavailable' | 'retry'> {
    try {
      return (await this.api.setDisplay(level)).available ? 'ok' : 'unavailable';
    } catch (error) {
      const status = error instanceof HttpErrorResponse ? error.status : 0;
      return status >= 400 && status < 500 ? 'unavailable' : 'retry';
    }
  }
}
