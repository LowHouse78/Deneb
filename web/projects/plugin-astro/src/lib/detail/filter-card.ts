import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { XAxis } from '../chart/x-axis';
import { ViewModel } from './view-model';

/** „Filter & Integration“: welcher Filter wann lief und wie viel Belichtungszeit zusammenkam. */
@Component({
  selector: 'dn-astro-filter-card',
  imports: [XAxis],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card panel' },
  styleUrls: ['./panel.css'],
  template: `
    <header class="panel-head">
      <div>
        <h3>Filter &amp; Integration</h3>
        <p>Welcher Filter wann lief und wie viel Belichtungszeit zusammenkam</p>
      </div>
      <div class="big-value">
        <div>{{ view().integTotal }}</div>
        <small>im Zeitraum</small>
      </div>
    </header>
    <div>
      <div class="track">
        @for (g of view().segments; track $index) {
          <div [attr.title]="g.tip" [style.left]="g.left" [style.width]="g.width" [style.background]="g.color">
            {{ g.label }}
          </div>
        }
      </div>
      <dn-astro-x-axis class="axis" [ticks]="view().xTicks" />
    </div>
    <div class="integ">
      @for (s of view().filterSums; track s.name) {
        <div class="integ-row">
          <span class="integ-name"><i [style.background]="s.color"></i>{{ s.name }}</span>
          <div class="integ-bar"><div [style.width]="s.width" [style.background]="s.color"></div></div>
          <span class="integ-label">{{ s.label }}</span>
        </div>
      }
    </div>
  `,
  styles: `
    .track {
      position: relative;
      height: 48px;
      border-radius: 12px;
      background: var(--track);
      overflow: hidden;
    }
    .track div {
      position: absolute;
      top: 0;
      bottom: 0;
      box-sizing: border-box;
      border-right: 3px solid var(--panel);
      display: flex;
      align-items: center;
      padding-left: 10px;
      font-size: 22px;
      font-weight: 600;
      color: var(--onAccent);
      overflow: hidden;
      white-space: nowrap;
    }
    .axis {
      margin-top: 8px;
    }
    .integ {
      display: flex;
      flex-direction: column;
      gap: 12px;
    }
    .integ-row {
      display: grid;
      grid-template-columns: 150px minmax(0, 1fr) 250px;
      gap: 16px;
      align-items: center;
      font-size: 22px;
    }
    .integ-name {
      display: inline-flex;
      align-items: center;
      gap: 10px;
      font-weight: 500;
      min-width: 0;
      white-space: nowrap;
    }
    .integ-name i {
      width: 14px;
      height: 14px;
      border-radius: 4px;
      flex: none;
    }
    .integ-bar {
      height: 14px;
      border-radius: 7px;
      background: var(--track);
      overflow: hidden;
    }
    .integ-bar div {
      height: 100%;
      border-radius: 7px;
    }
    .integ-label {
      text-align: right;
      color: var(--muted);
      white-space: nowrap;
    }
    @container stage (max-width: 1200px) {
      .integ-row {
        grid-template-columns: 130px minmax(0, 1fr) auto;
      }
    }
  `,
})
export class FilterCard {
  readonly view = input.required<ViewModel>();
}
