import { DestroyRef, Injectable, inject, signal } from '@angular/core';

/**
 * Aktuelle Zeit als Signal, aktualisiert zu jeder vollen Minute (Uhr im Header, „gestern“/„heute“ in Texten).
 * In Tests mit `{ provide: Clock, useValue: fixedClock(...) }` ersetzen.
 */
@Injectable({ providedIn: 'root' })
export class Clock {
  private readonly current = signal(new Date());
  private timer?: ReturnType<typeof setTimeout>;

  readonly now = this.current.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
    this.schedule();
  }

  private schedule(): void {
    const now = new Date();
    this.current.set(now);
    const untilNextMinute = 60_000 - (now.getTime() % 60_000) + 50;
    this.timer = setTimeout(() => this.schedule(), untilNextMinute);
  }
}

/** Uhr mit fester Zeit für Tests. */
export function fixedClock(iso: string): Pick<Clock, 'now'> {
  return { now: signal(new Date(iso)).asReadonly() };
}
