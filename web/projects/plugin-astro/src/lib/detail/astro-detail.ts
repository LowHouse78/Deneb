import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Chip, DashboardApi, DetailHeader, PluginInfo } from '@deneb/core';
import { TimeChart } from '../chart/time-chart';
import { dur, sessionDate } from '../format';
import { AstroDetailData, AstroSessionInfo, RANGES, RangeKey } from '../models';
import { AstroPrefs, effectiveLimits } from '../prefs';
import { CurrentCard } from './current-card';
import { FilterCard } from './filter-card';
import { KpiCard } from './kpi-card';
import { LogCard } from './log-card';
import { RotatorCard } from './rotator-card';
import { SessionNav } from './session-nav';
import { buildView } from './view-model';

/**
 * Detailansicht Astrosession = Hauptbereich von StarBoard: Session (Ziel, Datum, Zeitraum), Kennzahlen, Guiding,
 * aktuelle StarMessage, Bildqualität, Fokus & Temperatur, Himmelsqualität, Filter, Bildstatistik, Rotator, Verlauf.
 * Unter der Session-Zeile scrollt der Bereich (feste Fläche 1920 × 1200, alle Bereiche passen nicht auf einmal).
 * Gezeigt wird eine Session, zuerst die neueste; ‹ › blättert zu früheren, die einzeln vom Host geladen werden.
 * Welche Bereiche erscheinen, Grenzlinien und Vergleich: Einstellungen → Astrosession.
 */
@Component({
  selector: 'dn-astro-detail',
  imports: [DetailHeader, Chip, TimeChart, KpiCard, CurrentCard, FilterCard, RotatorCard, LogCard, SessionNav],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './astro-detail.html',
  styleUrls: ['./panel.css', './astro-detail.css'],
})
export class AstroDetail {
  private readonly api = inject(DashboardApi);
  protected readonly prefsService = inject(AstroPrefs);
  protected readonly prefs = this.prefsService.state;
  protected readonly ranges = RANGES;

  readonly info = input.required<PluginInfo>();
  /** Detaildaten der neuesten Session, hält der Store aktuell. */
  readonly data = input<AstroDetailData | null>(null);

  /** Vom Nutzer gewählte frühere Session; `null` = der neuesten folgen (auch wenn eine neue beginnt). */
  private readonly picked = signal<string | null>(null);
  /** Zuletzt geladene frühere Session. */
  private readonly loaded = signal<AstroDetailData | null>(null);
  protected readonly loadFailed = signal(false);

  protected readonly sessions = computed(() => this.data()?.sessions ?? []);

  /** Gewählte Session; gibt es sie nicht mehr, die neueste. */
  protected readonly index = computed(() => {
    const i = this.sessions().findIndex((s) => s.id === this.picked());
    return i >= 0 ? i : this.sessions().length - 1;
  });

  /** Id der gewählten früheren Session, `null` bei der neuesten. */
  private readonly olderId = computed(() =>
    this.index() < this.sessions().length - 1 ? this.sessions()[this.index()].id : null,
  );

  /** Was die Karten zeigen: Bis eine gewählte Session geladen ist, bleibt die vorherige stehen. */
  protected readonly shown = computed(() => (this.olderId() ? (this.loaded() ?? this.data()) : this.data()));

  protected readonly pending = computed(() => {
    const id = this.olderId();
    return id !== null && this.loaded()?.session?.id !== id;
  });

  constructor() {
    // Frühere Sessions ändern sich nicht mehr: einmal laden, nach einem Fehler mit den nächsten Daten erneut versuchen.
    effect(() => {
      const id = this.olderId();
      this.data();
      untracked(() => {
        if (id === null) {
          this.loaded.set(null);
          this.loadFailed.set(false);
        } else if (this.pending()) {
          void this.load(id);
        }
      });
    });
  }

  protected readonly limits = computed(() => effectiveLimits(this.prefs(), this.data()?.thresholds));

  /** Vergleich nur, wenn eingeschaltet und es eine Session davor gibt. */
  protected readonly comparing = computed(() => this.prefs().compare && !!this.shown()?.compareFrames.length);

  protected readonly view = computed(() => {
    const d = this.shown();
    if (!d?.session) {
      return null;
    }
    const p = this.prefs();
    return buildView({
      frames: d.frames,
      messages: d.messages,
      compare: this.comparing() ? d.compareFrames : null,
      target: d.session.target,
      range: p.range,
      ...this.limits(),
      channels: p.channels,
      markers: p.markers,
    });
  });

  protected readonly markers = computed(() => (this.prefs().markers ? (this.view()?.markers ?? []) : []));

  protected readonly subtitle = computed(() => {
    const d = this.shown();
    const s = d?.session;
    if (!s) {
      return 'StarMessenger · N.I.N.A.';
    }
    const frames = s.frameCount === 1 ? '1 Bild' : `${s.frameCount} Bilder`;
    const parts = ['StarMessenger', frames, `${dur(s.integrationSeconds)} Integration`];
    if (this.comparing() && d.compare) {
      parts.push(`Vergleich: ${d.compare.target ?? 'Ohne Ziel'} vom ${sessionDate(d.compare)}`);
    }
    return parts.join(' · ');
  });

  protected readonly anyPanel = computed(() => Object.values(this.prefs().panels).some(Boolean));

  protected setRange(range: RangeKey): void {
    this.prefsService.update({ range });
  }

  protected select(session: AstroSessionInfo): void {
    this.loadFailed.set(false);
    this.picked.set(session.id === this.sessions().at(-1)?.id ? null : session.id);
  }

  private async load(id: string): Promise<void> {
    try {
      const data = await this.api.detailItem<AstroDetailData>(this.info().id, id);
      // Inzwischen weitergeblättert? Dann zählt nur die Antwort zur gewählten Session.
      if (this.olderId() === id) {
        this.loaded.set(data);
        this.loadFailed.set(false);
      }
    } catch (error) {
      console.warn(`Astrosession ${id} konnte nicht geladen werden`, error);
      if (this.olderId() === id) {
        this.loadFailed.set(true);
      }
    }
  }
}
