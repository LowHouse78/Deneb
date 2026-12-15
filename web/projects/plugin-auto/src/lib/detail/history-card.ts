import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { Clock, Icon, IconName, Tone, dayKey, formatDate, formatDayHeading, formatNumber, formatTime } from '@deneb/core';
import { notificationIcon, notificationTone } from '../labels';
import { NotificationItem, NotificationSummary, ServiceItem } from '../models';

type Tab = 'messages' | 'service';

interface Row {
  readonly id: string;
  readonly icon: IconName;
  readonly tone: Tone;
  readonly title: string;
  readonly subtitle: string | null;
  readonly time: string;
  readonly unread: boolean;
}

interface Group {
  readonly key: string;
  readonly heading: string;
  readonly rows: Row[];
}

/** Verlauf: Meldungen (nach Tag gruppiert, neueste zuerst) und Service-Historie, scrollbar. */
@Component({
  selector: 'dn-auto-history-card',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'card' },
  templateUrl: './history-card.html',
  styleUrl: './history-card.css',
})
export class HistoryCard {
  private readonly clock = inject(Clock);

  readonly notifications = input<readonly NotificationItem[] | null>(null);
  readonly summary = input<NotificationSummary | null>(null);
  readonly service = input<readonly ServiceItem[] | null>(null);

  protected readonly tab = signal<Tab>('messages');
  protected readonly tabs: readonly { id: Tab; label: string }[] = [
    { id: 'messages', label: 'Meldungen' },
    { id: 'service', label: 'Service' },
  ];

  protected readonly note = computed(() => {
    if (this.tab() === 'service') {
      const n = this.service()?.length;
      if (n === undefined) {
        return 'Keine Daten';
      }
      return n === 1 ? '1 Werkstatt-Eintrag' : `${n} Werkstatt-Einträge`;
    }
    const s = this.summary();
    if (!s) {
      return 'Keine Daten';
    }
    const count = s.count === 1 ? '1 Benachrichtigung' : `${formatNumber(s.count)} Benachrichtigungen`;
    if (s.count === 0) {
      return count;
    }
    return s.unreadCount === 0 ? `${count} · alle gelesen` : `${count} · ${s.unreadCount} ungelesen`;
  });

  protected readonly groups = computed<Group[]>(() => {
    const now = this.clock.now();
    const groups: Group[] = [];
    (this.notifications() ?? []).forEach((n, index) => {
      const key = n.at ? dayKey(n.at) : 'ohne-datum';
      let group = groups.find((g) => g.key === key);
      if (!group) {
        group = { key, heading: n.at ? formatDayHeading(n.at, now) : 'Ohne Datum', rows: [] };
        groups.push(group);
      }
      group.rows.push({
        id: n.id ?? `${index}`,
        icon: notificationIcon(n),
        tone: notificationTone(n),
        title: n.title,
        subtitle: n.subtitle,
        time: n.at ? formatTime(n.at) : '',
        unread: !n.isRead,
      });
    });
    return groups;
  });

  protected readonly serviceRows = computed(() =>
    (this.service() ?? []).map((s) => ({
      title: s.title,
      code: s.category && s.category !== s.title ? s.category : null,
      provider: s.provider,
      date: s.date ? formatDate(s.date) : '',
      km: s.mileageKm !== null ? `bei ${formatNumber(s.mileageKm)} km` : '',
    })),
  );

  protected select(tab: Tab): void {
    this.tab.set(tab);
  }
}
