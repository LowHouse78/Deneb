import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { CredentialsForm, DashboardStore, PluginInfo } from '@deneb/core';
import { nf, sessionDate } from './format';
import { AstroSourceKind, AstroTileData, CHANNELS, ChannelKey, PANELS } from './models';
import { AstroPrefs, DEFAULT_LIMITS, LimitKey, LimitPref, effectiveLimits } from './prefs';

interface LimitDef {
  readonly key: LimitKey;
  readonly label: string;
  readonly hint: string;
  readonly unit: string;
  readonly digits: number;
  readonly step: number;
  readonly min: number;
  readonly max: number;
}

/** Grenzlinien in den Diagrammen; Schritte so, dass ein paar Antipper reichen. */
const LIMITS: readonly LimitDef[] = [
  { key: 'rmsMax', label: 'RMS Total', hint: 'höchstens', unit: '″', digits: 2, step: 0.05, min: 0.1, max: 5 },
  { key: 'hfrMax', label: 'HFR', hint: 'höchstens', unit: ' px', digits: 2, step: 0.1, min: 0.5, max: 10 },
  { key: 'starsMin', label: 'Sterne', hint: 'mindestens', unit: '', digits: 0, step: 50, min: 50, max: 10000 },
];

const SOURCES: Record<AstroSourceKind, string> = {
  StarMessenger: 'StarMessenger',
  Demo: 'Demo-Daten',
  None: 'Ausgeschaltet',
};

/**
 * Einstellungen des Astro-Plugins (`/settings/astro`) = linke Seitenleiste von StarBoard: Datenquelle,
 * Vergleich mit voriger Session, angezeigte Bereiche, Grenzlinien, StarMessages und Kanäle.
 * Gespeichert im Host ({@link AstroPrefs}), gelten also auf allen Geräten.
 */
@Component({
  selector: 'dn-astro-settings',
  imports: [CredentialsForm],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './astro-settings.html',
  styleUrl: './astro-settings.css',
})
export class AstroSettings {
  private readonly store = inject(DashboardStore);
  private readonly prefsService = inject(AstroPrefs);

  protected readonly prefs = this.prefsService.state;
  protected readonly ready = this.prefsService.ready;
  protected readonly saveFailed = computed(() => this.prefsService.saveState() === 'error');
  protected readonly panels = PANELS;
  protected readonly channels = CHANNELS;

  readonly info = input.required<PluginInfo>();

  protected readonly data = computed(() => this.store.tile(this.info().id) as AstroTileData | null);

  /** Am Gerät selbst (Kiosk) steht im Browser nur „localhost“, das hilft am N.I.N.A.-PC nicht. */
  protected readonly address = (() => {
    const { protocol, hostname, port, origin } = inject(DOCUMENT).location;
    return ['localhost', '127.0.0.1', '[::1]'].includes(hostname)
      ? `${protocol}//<IP dieses Geräts>${port ? `:${port}` : ''}`
      : origin;
  })();

  protected readonly facts = computed(() => {
    const d = this.data();
    const s = d?.session;
    const t = d?.thresholds;
    const conditions = t
      ? [
          t.rmsMax != null ? `RMS > ${nf(t.rmsMax, 2)}″` : null,
          t.hfrMax != null ? `HFR > ${nf(t.hfrMax, 2)}` : null,
          t.starsMin != null ? `Sterne < ${nf(t.starsMin, 0)}` : null,
        ].filter(Boolean)
      : [];
    return [
      {
        label: 'Quelle',
        value: !d ? 'Noch keine Daten' : SOURCES[d.source],
        warn: d?.source === 'None',
      },
      {
        label: 'Session',
        value: s ? `${s.target ?? 'Ohne Ziel'} · ${s.isLive ? 'läuft' : sessionDate(s)}` : 'Keine Session',
        warn: false,
      },
      {
        label: 'Bedingungen in StarMessenger',
        value: conditions.length ? conditions.join(' · ') : 'Keine',
        warn: false,
      },
    ];
  });

  /** Womit die Kachel-Session verglichen wird; in der Detailansicht jeweils die Session vor der angezeigten. */
  protected readonly compareNote = computed(() => {
    const d = this.data();
    if (!d?.session) {
      return 'Gestrichelt in Guiding, Bildqualität und Himmelsqualität';
    }
    return d.compare
      ? `Gestrichelt: ${d.compare.target ?? 'Ohne Ziel'} vom ${sessionDate(d.compare)}`
      : 'Keine frühere Session';
  });

  protected readonly limitRows = computed(() => {
    const p = this.prefs();
    const thresholds = this.data()?.thresholds;
    const effective = effectiveLimits(p, thresholds);
    return LIMITS.map((def) => {
      const pref: LimitPref = p[def.key];
      const value = effective[def.key];
      const fromCondition = thresholds?.[def.key] ?? null;
      return {
        def,
        off: pref === 'off',
        value: value == null ? 'Aus' : nf(value, def.digits) + def.unit,
        source:
          pref === 'off'
            ? 'Keine Grenzlinie'
            : pref != null
              ? 'Eigener Wert'
              : fromCondition != null
                ? 'Bedingung aus StarMessenger'
                : 'Standard (keine Bedingung)',
        canDown: value != null && value - def.step >= def.min - 1e-9,
        canUp: value == null || value + def.step <= def.max + 1e-9,
      };
    });
  });

  /** Mindestens ein Grenzwert ist selbst gesetzt oder ausgeschaltet. */
  protected readonly customLimits = computed(() => LIMITS.some((def) => this.prefs()[def.key] !== null));

  protected toggleCompare(): void {
    this.prefsService.update({ compare: !this.prefs().compare });
  }

  protected toggleMarkers(): void {
    this.prefsService.update({ markers: !this.prefs().markers });
  }

  protected togglePanel(key: (typeof PANELS)[number]['key']): void {
    this.prefsService.togglePanel(key);
  }

  protected toggleChannel(key: ChannelKey): void {
    this.prefsService.toggleChannel(key);
  }

  /** −/+ ändert den wirksamen Wert; ab dann gilt er als eigener Wert. Aus dem Zustand „Aus“ geht es beim Standard weiter. */
  protected step(def: LimitDef, direction: 1 | -1): void {
    const current = effectiveLimits(this.prefs(), this.data()?.thresholds)[def.key];
    const base = current ?? this.data()?.thresholds?.[def.key] ?? DEFAULT_LIMITS[def.key];
    const next = current == null ? base : base + direction * def.step;
    const rounded = Math.round(next / def.step) * def.step;
    const clamped = Math.min(def.max, Math.max(def.min, rounded));
    this.prefsService.update({ [def.key]: Number(clamped.toFixed(def.digits)) });
  }

  /** „Aus“ blendet die Grenzlinie aus; nochmal tippen nimmt wieder den Wert aus StarMessenger. */
  protected toggleOff(def: LimitDef): void {
    this.prefsService.update({ [def.key]: this.prefs()[def.key] === 'off' ? null : 'off' });
  }

  protected resetLimits(): void {
    this.prefsService.resetLimits();
  }
}
