import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ViewModel } from './view-model';

/** „Aktuelle StarMessage“: Vorschau, letzte Nachricht mit erfüllten Bedingungen und alle Werte des letzten Bildes. */
@Component({
  selector: 'dn-astro-current-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card panel' },
  styleUrls: ['./panel.css'],
  template: `
    <header class="panel-head">
      <div>
        <h3>Aktuelle StarMessage</h3>
        <p>Stand des letzten Bildes – gleicher Inhalt wie die Nachricht</p>
      </div>
    </header>
    <div class="body">
      <div class="preview" role="img" [attr.aria-label]="'Vorschau von Bild ' + view().lastBadge">
        @if (previewUrl(); as url) {
          <img [src]="url" alt="" />
        } @else {
          <span class="preview-empty">Keine Vorschau gespeichert</span>
        }
        <span class="badge">{{ view().lastBadge }}</span>
      </div>
      <div class="side">
        @if (view().lastMessage; as lm) {
          <div class="last-msg" [class.cond]="lm.isCondition || lm.failed">
            @if (lm.isCondition || lm.failed) {
              <svg class="ico" viewBox="0 0 24 24" aria-hidden="true">
                <path d="M12 3.5 22 20.5H2z" />
                <path d="M12 10v4.5M12 17.5v.5" />
              </svg>
            } @else {
              <svg class="ico" viewBox="0 0 24 24" aria-hidden="true">
                <path d="M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15z" />
                <path d="M10 20.5a2 2 0 0 0 4 0" />
              </svg>
            }
            <div class="last-msg-body">
              <div class="last-msg-title">Letzte StarMessage #{{ lm.n }} · {{ lm.time }} – {{ lm.title }}</div>
              @for (c of lm.conditions; track c) {
                <div class="last-msg-cond">{{ c }}</div>
              }
              @if (lm.when) {
                <div class="last-msg-when">{{ lm.when }}</div>
              }
            </div>
          </div>
        } @else {
          <div class="last-msg">In dieser Session wurde noch keine StarMessage gesendet.</div>
        }
        <dl class="values">
          @for (item of view().currentVals; track item.k) {
            <div [class.hit]="item.hit">
              <dt>
                @if (item.hit) {
                  <svg class="ico small" viewBox="0 0 24 24" role="img" aria-label="Bedingung der letzten StarMessage erfüllt">
                    <path d="M12 3.5 22 20.5H2z" />
                    <path d="M12 10v4.5M12 17.5v.5" />
                  </svg>
                }
                {{ item.k }}
              </dt>
              <dd>{{ item.v }}</dd>
            </div>
          }
        </dl>
      </div>
    </div>
  `,
  styles: `
    .body {
      display: grid;
      grid-template-columns: 460px minmax(0, 1fr);
      gap: 28px;
      align-items: start;
    }
    .preview {
      position: relative;
      height: 276px;
      border-radius: var(--radius-field);
      overflow: hidden;
      background: #05070b;
      border: 1px solid var(--line);
      display: flex;
      align-items: center;
      justify-content: center;
    }
    .preview img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
    /* Nachtmodus: Vorschau in Rottönen, damit die Dunkeladaption bleibt */
    :host-context(.night) .preview img {
      filter: grayscale(1) sepia(1) saturate(6) hue-rotate(-45deg) brightness(0.75);
    }
    .preview-empty {
      color: var(--muted);
      font-size: 22px;
    }
    .badge {
      position: absolute;
      left: 12px;
      bottom: 12px;
      height: 40px;
      padding: 0 12px;
      border-radius: 10px;
      background: rgba(0, 0, 0, 0.7);
      color: #eef2fa;
      font-size: 22px;
      display: inline-flex;
      align-items: center;
    }
    :host-context(.night) .badge {
      color: var(--text);
    }
    .side {
      min-width: 0;
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    .last-msg {
      display: flex;
      gap: 14px;
      align-items: flex-start;
      padding: 14px 18px;
      border-radius: var(--radius-field);
      border: 1px solid var(--line);
      background: var(--panel2);
      font-size: 22px;
      color: var(--muted);
    }
    .last-msg .ico {
      margin-top: 2px;
    }
    .last-msg.cond {
      border-color: var(--warn);
      color: var(--warn);
    }
    .last-msg-body {
      min-width: 0;
      display: flex;
      flex-direction: column;
      gap: 4px;
    }
    .last-msg-title {
      font-weight: 600;
      color: var(--text);
    }
    .last-msg.cond .last-msg-title {
      color: var(--warn);
    }
    .last-msg-cond {
      font-weight: 500;
    }
    .values {
      margin: 0;
      display: grid;
      grid-template-columns: repeat(4, minmax(0, 1fr));
      gap: 0 28px;
    }
    .values div {
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: 10px;
      padding: 6px 0;
      border-bottom: 1px solid var(--grid);
      font-size: 22px;
      min-width: 0;
    }
    dt {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      color: var(--muted);
      white-space: nowrap;
    }
    dd {
      margin: 0;
      font-weight: 600;
      text-align: right;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    .values div.hit dt,
    .values div.hit dd {
      color: var(--warn);
      font-weight: 600;
    }
    .ico.small {
      width: 20px;
      height: 20px;
    }
    @container stage (max-width: 1700px) {
      .values {
        grid-template-columns: repeat(2, minmax(0, 1fr));
      }
    }
    @container stage (max-width: 1200px) {
      .body {
        grid-template-columns: minmax(0, 1fr);
        gap: 20px;
      }
      .preview {
        height: 320px;
      }
      .values {
        grid-template-columns: minmax(0, 1fr);
      }
    }
  `,
})
export class CurrentCard {
  readonly view = input.required<ViewModel>();
  readonly previewUrl = input<string | null>(null);
}
