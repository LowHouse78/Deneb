import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon, IconName } from './icon';

/**
 * Kopf einer Kachel: Icon-Feld, Name, Untertitel (Inhalt) und rechts ein optionaler Chip (`<dn-chip>`).
 */
@Component({
  selector: 'dn-tile-header',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="icon-box"><dn-icon [name]="icon()" [size]="42" [stroke]="1.7" /></div>
    <div class="titles">
      <div class="title">{{ title() }}</div>
      <div class="sub"><ng-content /></div>
    </div>
    <ng-content select="dn-chip" />
  `,
  styles: `
    :host {
      display: flex;
      align-items: center;
      gap: 20px;
    }
    .icon-box {
      width: 72px;
      height: 72px;
      flex: none;
      box-sizing: border-box;
      border-radius: var(--radius-field);
      background: var(--panel2);
      border: 1px solid var(--line);
      display: flex;
      align-items: center;
      justify-content: center;
      color: var(--c1);
    }
    .titles {
      flex: 1;
      min-width: 0;
    }
    .title {
      font-family: var(--font-display);
      font-size: 36px;
      font-weight: 600;
      letter-spacing: -0.01em;
      line-height: 1.15;
    }
    .sub {
      font-size: 22px;
      color: var(--muted);
      margin-top: 4px;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    /* Handy: Untertitel über die ganze Breite unter Symbol, Name und Chip */
    @container stage (max-width: 1700px) {
      :host {
        display: grid;
        grid-template-columns: auto minmax(0, 1fr) fit-content(50%);
        gap: 14px;
      }
      .icon-box {
        grid-area: 1 / 1;
      }
      .titles {
        display: contents;
      }
      .title {
        grid-area: 1 / 2;
        font-size: 32px;
      }
      .sub {
        grid-area: 2 / 1 / auto / -1;
        margin-top: 0;
        line-height: 1.35;
        white-space: normal;
      }
    }
  `,
})
export class TileHeader {
  readonly icon = input.required<IconName>();
  readonly title = input.required<string>();
}

/** „Details ›“ unten rechts in einer Kachel (die Kachel selbst ist der Link). */
@Component({
  selector: 'dn-tile-more',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `Details <dn-icon name="chevron-right" [size]="26" [stroke]="2.2" />`,
  styles: `
    :host {
      display: flex;
      justify-content: flex-end;
      align-items: center;
      gap: 10px;
      font-size: 26px;
      font-weight: 600;
      color: var(--c1);
    }
  `,
})
export class TileMore {}
