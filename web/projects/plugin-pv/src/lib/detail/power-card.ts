import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Chip, Icon, IconName, Tone } from '@deneb/core';
import { StateText, power } from '../labels';

export interface CardLine {
  readonly label: string;
  readonly value: string;
  readonly tone?: Tone;
}

/** Karte der oberen Reihe: Leistung groß (ohne Vorzeichen, Richtung im Chip), darunter Kennzahlen. */
@Component({
  selector: 'dn-pv-power-card',
  imports: [Chip, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  template: `
    <div class="head">
      <h2 [class]="'tone-' + tone()"><dn-icon [name]="icon()" [size]="30" [stroke]="1.9" />{{ heading() }}</h2>
      @if (chip(); as chip) {
        <dn-chip size="sm" [tone]="chip.tone">{{ chip.label }}</dn-chip>
      }
    </div>
    <div class="value">
      <span class="hero">{{ quantity().value }}</span>
      <span class="unit">{{ quantity().unit }}</span>
    </div>
    <div class="spacer"></div>
    <dl>
      @for (line of lines(); track line.label) {
        <div class="line" [class.warn]="line.tone === 'warn'">
          <dt>{{ line.label }}</dt>
          <dd>{{ line.value }}</dd>
        </div>
      }
    </dl>
  `,
  styleUrl: './card.css',
})
export class PowerCard {
  readonly heading = input.required<string>();
  readonly icon = input.required<IconName>();
  /** Farbe des Icons im Titel (Zuordnung zur Tageskurve). */
  readonly tone = input<Tone>('muted');
  readonly watts = input<number | null>(null);
  readonly chip = input<StateText | null>(null);
  readonly lines = input<readonly CardLine[]>([]);

  protected readonly quantity = computed(() => {
    const w = this.watts();
    return w === null ? { value: '–', unit: '' } : power(w);
  });
}
