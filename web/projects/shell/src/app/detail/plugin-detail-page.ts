import { NgComponentOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DASHBOARD_PLUGINS, DashboardStore, DetailHeader, Icon } from '@deneb/core';

/** `/plugin/:id`: Detailansicht des Plugins (füllt die ganze Seite) oder ein Hinweis, wenn es sie nicht gibt. */
@Component({
  selector: 'dn-plugin-detail-page',
  imports: [NgComponentOutlet, RouterLink, DetailHeader, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (info(); as info) {
      @if (ui(); as ui) {
        <ng-container *ngComponentOutlet="ui.detail; inputs: { info: info, data: data() }" />
      } @else {
        <dn-detail-header [info]="info" />
        <div class="notice">Für dieses Plugin ist keine Detailansicht installiert.</div>
      }
    } @else if (store.loadState() === 'ready') {
      <div class="notice">
        Plugin „{{ id() }}“ gibt es nicht.
        <a routerLink="/"><dn-icon name="chevron-left" [size]="26" [stroke]="2.2" /> Zur Übersicht</a>
      </div>
    } @else {
      <div class="notice">Verbinde mit dem Dienst …</div>
    }
  `,
  styles: `
    :host {
      box-sizing: border-box;
      width: 100%;
      height: 100%;
      padding: 40px 56px;
      display: flex;
      flex-direction: column;
      gap: 32px;
    }
    .notice {
      flex: 1;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 32px;
      font-size: var(--fs-title);
      color: var(--muted);
    }
    a {
      display: inline-flex;
      align-items: center;
      gap: 12px;
      min-height: var(--touch-min);
      padding: 0 30px 0 20px;
      border-radius: var(--radius-button);
      border: 1px solid var(--line);
      color: var(--text);
      text-decoration: none;
      font-size: 26px;
    }
    /* Kompakt (Handy, Tablet hochkant): Die Seite ist so hoch wie ihr Inhalt und scrollt */
    @container stage (max-width: 1700px) {
      :host {
        padding: 24px 24px 40px;
        gap: 24px;
        overflow: hidden auto;
        overscroll-behavior: contain;
      }
    }
  `,
})
export class PluginDetailPage {
  private readonly plugins = inject(DASHBOARD_PLUGINS);
  protected readonly store = inject(DashboardStore);

  /** Aus der Route (`withComponentInputBinding`). */
  readonly id = input.required<string>();

  protected readonly info = computed(() => this.store.info(this.id()));
  protected readonly ui = computed(() => this.plugins.find((p) => p.id === this.id()));
  protected readonly data = computed(() => this.store.detail(this.id()));

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => this.store.watchDetail(id));
    });
  }
}
