import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Chip, Clock, PluginInfo, TileHeader, TileMore, Tone, formatTimeOrDay } from '@deneb/core';
import { TimeChart } from '../chart/time-chart';
import { sessionDate } from '../format';
import { AstroTileData } from '../models';
import { AstroPrefs, effectiveLimits } from '../prefs';
import { buildTileView } from './tile-view';

/**
 * Kachel 2 × 1: aktueller RMS mit Guiding-Verlauf der Session und Ausreißern, daneben der HFR.
 * Grenzwerte wie in der Detailansicht (Einstellungen → Grenzlinien, sonst StarMessenger-Bedingungen).
 */
@Component({
  selector: 'dn-astro-tile',
  imports: [Chip, TileHeader, TileMore, TimeChart],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './astro-tile.html',
  styleUrl: './astro-tile.css',
})
export class AstroTile {
  private readonly clock = inject(Clock);
  private readonly prefs = inject(AstroPrefs);

  readonly info = input.required<PluginInfo>();
  readonly data = input<AstroTileData | null>(null);

  protected readonly limits = computed(() => effectiveLimits(this.prefs.state(), this.data()?.thresholds));

  protected readonly view = computed(() => {
    const d = this.data();
    return d?.session ? buildTileView(d.frames, this.limits()) : null;
  });

  protected readonly demo = computed(() => this.data()?.source === 'Demo');

  protected readonly subtitle = computed(() => {
    const d = this.data();
    if (!d || d.source === 'None') {
      return 'StarMessenger · N.I.N.A.';
    }
    const at = this.info().lastRefresh ?? d.fetchedAt;
    const parts = [at ? `Abgerufen ${formatTimeOrDay(at, this.clock.now())}` : 'Noch nicht abgerufen'];
    const s = d.session;
    if (s) {
      parts.push(...(s.isLive ? [s.target ?? 'Ohne Ziel', `Bild #${s.frameCount}`] : [sessionDate(s), s.target ?? 'Ohne Ziel']));
    }
    return parts.join(' · ');
  });

  protected readonly chip = computed<{ label: string; tone: Tone }>(() => {
    const d = this.data();
    if (!d) {
      return { label: 'Warte auf Daten', tone: 'muted' };
    }
    if (d.source === 'None') {
      return { label: 'Nicht verbunden', tone: 'muted' };
    }
    if (!d.session) {
      return { label: 'Keine Session', tone: 'muted' };
    }
    return d.session.isLive ? { label: 'Läuft', tone: 'ok' } : { label: 'Beendet', tone: 'muted' };
  });

  protected readonly emptyText = computed(() => {
    const d = this.data();
    if (!d) {
      return this.info().lastError ? null : 'Warte auf die ersten Daten …';
    }
    if (d.source === 'None') {
      return 'Datenquelle ausgeschaltet (Konfiguration Astro:Mode).';
    }
    return 'Noch keine Aufnahmen. Sobald StarMessenger das erste Bild sendet, erscheint es hier.';
  });
}
