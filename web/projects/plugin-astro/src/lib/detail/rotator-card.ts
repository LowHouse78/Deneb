import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RotatorView } from './view-model';

/** Rotator: Ausrichtung des Bildfelds (Rotorposition) und mechanische Position auf einer Kompassrose. */
@Component({
  selector: 'dn-astro-rotator-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card panel' },
  styleUrls: ['./panel.css'],
  template: `
    <header class="panel-head">
      <div>
        <h3>Rotator</h3>
        <p>Ausrichtung des Bildfelds</p>
      </div>
    </header>
    @if (rotator(); as rot) {
      <div class="dial">
        <svg viewBox="0 0 160 160" width="270" height="270" role="img" [attr.aria-label]="rot.aria">
          <circle cx="80" cy="80" r="70" class="ring" />
          <circle cx="80" cy="80" r="56" class="face" />
          <line x1="80" y1="10" x2="80" y2="18" class="tick" />
          <line x1="150" y1="80" x2="142" y2="80" class="tick" />
          <line x1="80" y1="150" x2="80" y2="142" class="tick" />
          <line x1="10" y1="80" x2="18" y2="80" class="tick" />
          <text x="80" y="36" text-anchor="middle">N</text>
          <text x="130" y="85" text-anchor="middle">O</text>
          <text x="80" y="134" text-anchor="middle">S</text>
          <text x="30" y="85" text-anchor="middle">W</text>
          <g [attr.transform]="'rotate(' + rot.mech + ' 80 80)'">
            <line x1="80" y1="80" x2="80" y2="14" class="mech" />
          </g>
          <g [attr.transform]="'rotate(' + rot.sky + ' 80 80)'">
            <rect x="56" y="64" width="48" height="32" rx="2" class="frame" />
            <line x1="80" y1="64" x2="80" y2="22" class="needle" />
            <circle cx="80" cy="22" r="4" class="tip" />
          </g>
          <circle cx="80" cy="80" r="3" class="center" />
        </svg>
      </div>
      <div class="values">
        <div>
          <div class="key"><i class="solid"></i>Rotorposition</div>
          <div class="val" [class.hit]="rot.skyHit" [attr.title]="rot.skyHit">{{ rot.skyLabel }}</div>
        </div>
        <div>
          <div class="key"><i class="dash"></i>mech. Position</div>
          <div class="val" [class.hit]="rot.mechHit" [attr.title]="rot.mechHit">{{ rot.mechLabel }}</div>
        </div>
      </div>
    } @else {
      <div class="panel-empty">Kein Rotator für dieses Bild gemeldet</div>
    }
  `,
  styles: `
    .dial {
      flex: 1;
      display: flex;
      align-items: center;
      justify-content: center;
    }
    /* 14 Einheiten bei 270 px für 160 Einheiten = 23,6 px (Mindestschrift 22 px) */
    text {
      fill: var(--muted);
      font-size: 14px;
      font-family: var(--font-body);
    }
    .ring {
      fill: none;
      stroke: var(--line);
      stroke-width: 1.5;
    }
    .face {
      fill: var(--panel2);
      stroke: var(--grid);
      stroke-width: 1;
    }
    .tick {
      stroke: var(--muted);
      stroke-width: 1.5;
    }
    .mech {
      stroke: var(--c2);
      stroke-width: 1.8;
      stroke-dasharray: 4 3;
    }
    .frame {
      fill: var(--c1);
      fill-opacity: 0.14;
      stroke: var(--c1);
      stroke-width: 1.5;
    }
    .needle {
      stroke: var(--c1);
      stroke-width: 2.5;
      stroke-linecap: round;
    }
    .tip {
      fill: var(--c1);
    }
    .center {
      fill: var(--text);
    }
    .values {
      display: flex;
      flex-direction: column;
      gap: 6px;
    }
    .values > div {
      display: flex;
      align-items: baseline;
      justify-content: space-between;
      gap: 12px;
    }
    .key {
      display: flex;
      align-items: center;
      gap: 10px;
      font-size: 22px;
      color: var(--muted);
      white-space: nowrap;
    }
    .key i {
      flex: none;
    }
    .key i.solid {
      width: 18px;
      height: 4px;
      background: var(--c1);
      border-radius: 2px;
    }
    .key i.dash {
      width: 18px;
      border-top: 3px dashed var(--c2);
    }
    .val {
      font-family: var(--font-display);
      font-size: 32px;
      font-weight: 600;
      font-variant-numeric: tabular-nums;
    }
    .val.hit {
      color: var(--warn);
    }
  `,
})
export class RotatorCard {
  readonly rotator = input<RotatorView | null>(null);
}
