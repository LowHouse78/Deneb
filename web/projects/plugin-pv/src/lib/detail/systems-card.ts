import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Chip, Clock, formatDayTime } from '@deneb/core';
import { StateText, energyText, inverterState, powerText } from '../labels';
import { PvEnergyTotals, PvSystemInfo } from '../models';

interface SystemRow {
  readonly id: string;
  readonly name: string;
  readonly kind: string;
  readonly chip: StateText;
  readonly facts: readonly { label: string; value: string }[];
}

/** Rangfolge für den Chip einer Anlage mit mehreren Wechselrichtern: Fehler vor Unbekannt vor Betrieb. */
const SEVERITY: Record<string, number> = { warn: 3, accent: 2, muted: 1, charge: 1, ok: 0 };

/** Anlagen: je Datamanager Zustand, Leistung und Erträge; oben die Summen aller Zähler. */
@Component({
  selector: 'dn-pv-systems-card',
  imports: [Chip],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <header>
      <h2>Anlagen</h2>
      <div class="sub">{{ totals() }}</div>
    </header>
    <div class="systems">
      @for (s of rows(); track s.id) {
        <section class="system">
          <div class="system-head">
            <div class="names">
              <h3>{{ s.name }}</h3>
              <div class="kind">{{ s.kind }}</div>
            </div>
            <dn-chip size="sm" [tone]="s.chip.tone">{{ s.chip.label }}</dn-chip>
          </div>
          <dl>
            @for (f of s.facts; track f.label) {
              <div>
                <dt>{{ f.label }}</dt>
                <dd>{{ f.value }}</dd>
              </div>
            }
          </dl>
        </section>
      } @empty {
        <div class="none">Keine Anlage konfiguriert</div>
      }
    </div>
  `,
  styles: `
    :host {
      min-width: 0;
      min-height: 0;
      overflow: hidden;
      padding: 30px 36px;
      display: flex;
      flex-direction: column;
      gap: 18px;
    }
    h2 {
      margin: 0;
      font-family: var(--font-display);
      font-size: var(--fs-title);
      font-weight: 600;
    }
    .sub,
    .kind {
      font-size: 22px;
      color: var(--muted);
      margin-top: 4px;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .systems {
      flex: 1;
      min-height: 0;
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    .system {
      flex: 1;
      min-height: 0;
      border-radius: var(--radius-field);
      background: var(--panel2);
      padding: 16px 22px;
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      gap: 10px;
    }
    .system-head {
      display: flex;
      align-items: flex-start;
      justify-content: space-between;
      gap: 16px;
    }
    .names {
      min-width: 0;
    }
    h3 {
      margin: 0;
      font-size: 26px;
      font-weight: 600;
    }
    .kind {
      margin-top: 0;
    }
    dl {
      margin: 0;
      display: grid;
      grid-template-columns: repeat(3, minmax(0, 1fr));
      gap: 12px;
    }
    dt {
      font-size: 22px;
      color: var(--muted);
    }
    dd {
      margin: 0;
      font-size: 28px;
      font-weight: 600;
      white-space: nowrap;
    }
    .none {
      font-size: var(--fs-body);
      color: var(--muted);
    }
    @container stage (max-width: 1700px) {
      :host {
        padding: 28px;
      }
      .sub {
        white-space: normal;
      }
      .system {
        flex: none;
        padding: 18px 20px;
        gap: 14px;
      }
      dd {
        font-size: 26px;
      }
    }
  `,
})
export class SystemsCard {
  private readonly clock = inject(Clock);

  readonly systems = input.required<readonly PvSystemInfo[]>();
  readonly energy = input.required<PvEnergyTotals>();

  protected readonly totals = computed(() => {
    const e = this.energy();
    return `Gesamt erzeugt ${energyText(e.totalWh)} · dieses Jahr ${energyText(e.yearWh)}`;
  });

  protected readonly rows = computed<SystemRow[]>(() =>
    this.systems().map((s) => {
      const peak = s.inverters.reduce((sum, i) => sum + (i.peakPowerW ?? 0), 0);
      const kind = [
        peak > 0 ? `${(peak / 1000).toLocaleString('de-DE', { maximumFractionDigits: 2 })} kWp` : null,
        s.hasBattery ? 'Akku' : null,
        s.hasMeter ? 'Netzzähler' : null,
      ].filter((p) => !!p);
      return {
        id: s.id,
        name: s.name,
        kind: kind.join(' · ') || 'Wechselrichter',
        chip: this.state(s),
        facts: [
          { label: 'PV jetzt', value: s.reachable ? powerText(s.pvW) : '–' },
          { label: 'Heute', value: energyText(s.energyTodayWh) },
          { label: 'Gesamt', value: energyText(s.energyTotalWh) },
        ],
      };
    }),
  );

  private state(s: PvSystemInfo): StateText {
    if (!s.reachable) {
      const since = s.measuredAt ? ` seit ${formatDayTime(s.measuredAt, this.clock.now())}` : '';
      return { label: `Nicht erreichbar${since}`, tone: 'warn' };
    }
    const states = s.inverters.map((i) => inverterState(i.state, i.statusCode, i.errorCode));
    return states.reduce<StateText | null>(
      (worst, st) => (!worst || SEVERITY[st.tone] > SEVERITY[worst.tone] ? st : worst),
      null,
    ) ?? { label: 'Erreichbar', tone: 'ok' };
  }
}
