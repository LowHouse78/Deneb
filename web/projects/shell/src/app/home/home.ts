import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterNextRender, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Chip, Clock, DashboardStore, Icon, NightToggle, formatLongDate, formatTime } from '@deneb/core';
import { ConnectionStatus } from '../connection-status';
import { Stage } from '../stage';
import { HomePager, layoutPages } from './pages';
import { PluginTile } from './plugin-tile';
import { Swipe } from './swipe';

/** Am Rand (keine weitere Seite) folgt der Inhalt dem Finger nur zu diesem Anteil. */
const EDGE_RESISTANCE = 0.25;

/**
 * Startbildschirm: Kacheln im 4 × 2-Raster, weitere Plugins auf den nächsten Seiten (Wischen, Punkte im Kopf, Pfeiltasten).
 * Im kompakten Layout (Handy) stehen alle Kacheln untereinander auf einer Seite, die scrollt.
 */
@Component({
  selector: 'dn-home',
  imports: [Chip, Icon, NightToggle, PluginTile, RouterLink, Swipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:keydown.arrowleft)': 'turn(-1)',
    '(document:keydown.arrowright)': 'turn(1)',
  },
  templateUrl: './home.html',
  styleUrl: './home.css',
})
export class Home {
  private readonly clock = inject(Clock);
  private readonly pager = inject(HomePager);
  protected readonly store = inject(DashboardStore);
  protected readonly connection = inject(ConnectionStatus);
  protected readonly stage = inject(Stage);

  protected readonly time = computed(() => formatTime(this.clock.now()));
  protected readonly date = computed(() => formatLongDate(this.clock.now()));
  protected readonly activeLabel = computed(() => {
    const n = this.store.plugins().length;
    return n === 1 ? '1 Plugin aktiv' : `${n} Plugins aktiv`;
  });

  protected readonly pages = computed(() =>
    this.stage.compact() ? [{ plugins: this.store.plugins(), placeholder: false }] : layoutPages(this.store.plugins()),
  );
  /** Nie hinter der letzten Seite, auch wenn ein Plugin wegfällt. */
  protected readonly page = computed(() => Math.min(this.pager.page(), this.pages().length - 1));

  /** Versatz beim Wischen; `null` = in Ruhe (dann gleitet die Seite an ihren Platz). */
  protected readonly drag = signal<number | null>(null);
  protected readonly transform = computed(() => {
    const drag = this.drag() ?? 0;
    const atEdge = drag > 0 ? this.page() === 0 : this.page() === this.pages().length - 1;
    return `translateX(calc(${-100 * this.page()}% + ${Math.round(atEdge ? drag * EDGE_RESISTANCE : drag)}px))`;
  });

  constructor() {
    // Zurück aus einer Detailansicht: dort weiter, wo man war. Ohne Angular-Listener, sonst prüfte jedes Scrollen die Ansicht.
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const remember = () => (this.pager.scrollTop = host.scrollTop);
    afterNextRender(() => {
      host.scrollTop = this.pager.scrollTop;
      host.addEventListener('scroll', remember, { passive: true });
    });
    inject(DestroyRef).onDestroy(() => host.removeEventListener('scroll', remember));
  }

  protected show(page: number): void {
    this.pager.page.set(Math.max(0, Math.min(page, this.pages().length - 1)));
  }

  protected turn(direction: number): void {
    this.show(this.page() + direction);
  }
}
