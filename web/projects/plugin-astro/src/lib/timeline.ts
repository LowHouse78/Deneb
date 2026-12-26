import { XTick } from './chart/chart';
import { berlinOffset, epoch, hm } from './format';
import { AstroFrameSummary } from './models';

/** Bild mit Zeitachse: Beginn `s` und Ende `e` in Epoch-Sekunden, `n` = Nummer in der Session (ab 1). */
export type Timed<T extends AstroFrameSummary> = T & { readonly s: number; readonly e: number; readonly n: number };

export function timed<T extends AstroFrameSummary>(frames: readonly T[]): Timed<T>[] {
  return frames.map((f, i) => ({ ...f, s: epoch(f.exposureStart), e: epoch(f.exposureEnd), n: i + 1 }));
}

/**
 * Zeitachse von `s0` bis `s1` (Epoch-Sekunden) auf 0…1000: Funktion für x und Beschriftungen zu vollen
 * `step` Sekunden in Berliner Ortszeit (z. B. alle 30 min: 21:00, 21:30 …).
 */
export function timeAxis(s0: number, s1: number, step: number): { x: (s: number) => number; ticks: XTick[] } {
  const x = (s: number) => ((s - s0) / (s1 - s0)) * 1000;
  const offset = berlinOffset(s0);
  const ticks: XTick[] = [];
  for (let t = Math.ceil((s0 + offset) / step) * step - offset; t <= s1; t += step) {
    const p = x(t) / 10;
    if (p > 2 && p < 97) {
      ticks.push({ label: hm(t), left: p.toFixed(2) + '%' });
    }
  }
  return { x, ticks };
}
