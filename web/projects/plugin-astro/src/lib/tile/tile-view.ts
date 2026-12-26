import { ChartModel, ChartPoint, XTick, buildScale, linePath } from '../chart/chart';
import { filterLabel, hm, median, nf, signed } from '../format';
import { AstroFrameSummary } from '../models';
import { Limits } from '../prefs';
import { timeAxis, timed } from '../timeline';

/** Ohne RMS-Grenze: Ausreißer liegen mehr als so viele robuste Standardabweichungen über dem Median. */
const ROBUST_SIGMAS = 3;

export interface TileView {
  /** „Bild #87 um 23:12 · L“ */
  readonly last: string;
  readonly rms: { readonly value: string; readonly warn: boolean; readonly detail: string };
  readonly hfr: { readonly value: string; readonly warn: boolean; readonly note: string };
  /** Bilder mit RMS Total über der Grenze (bzw. ohne Grenze: statistische Ausreißer) */
  readonly outliers: number;
  /** „3 Ausreißer über 1,00″“, `null` ohne Ausreißer */
  readonly outlierText: string | null;
  readonly chart: ChartModel;
  readonly xTicks: readonly XTick[];
}

/** Obere Grenze für Ausreißer ohne eingestellte Grenze: Median + 3 × 1,4826 × MAD (robust gegen die Ausreißer selbst). */
export function robustUpper(values: readonly number[]): number | null {
  if (values.length < 5) {
    return null;
  }
  const med = median(values);
  const mad = median(values.map((v) => Math.abs(v - med)));
  return med + ROBUST_SIGMAS * 1.4826 * Math.max(mad, 0.01);
}

/** Kachel: aktueller RMS, Guiding-Verlauf der ganzen Session mit Ausreißern, aktueller HFR. */
export function buildTileView(frames: readonly AstroFrameSummary[], limits: Limits): TileView | null {
  const F = timed(frames);
  if (!F.length) {
    return null;
  }
  const last = F[F.length - 1];
  const s0 = F[0].s;
  const s1 = Math.max(last.e, s0 + 60);
  const { x, ticks } = timeAxis(s0, s1, s1 - s0 > 5 * 3600 ? 7200 : 3600);

  const values = (pick: (f: AstroFrameSummary) => number | null) =>
    F.map(pick).filter((v): v is number => v != null && isFinite(v));
  const totals = values((f) => f.rmsTotal);
  const hfrs = values((f) => f.hfr);

  // Guiding: RA und Dec dünn, Total kräftig (wie in der Detailansicht), Grenze gestrichelt
  const rmsLimit = limits.rmsMax;
  const outlierAbove = rmsLimit ?? robustUpper(totals);
  const scale = buildScale([...totals, ...values((f) => f.rmsRa), ...values((f) => f.rmsDec)], {
    n: 3,
    floor: 0,
    thr: rmsLimit,
  });
  const outlierFrames = outlierAbove == null ? [] : F.filter((f) => f.rmsTotal != null && f.rmsTotal > outlierAbove);
  let chart: ChartModel = {
    empty: true,
    points: [],
    ticks: [],
    series: [],
    threshold: null,
    bands: [],
    xs: [],
    tips: [],
  };
  if (scale) {
    const line = (pick: (f: AstroFrameSummary) => number | null) =>
      linePath(
        F.map((f) => ({ x: x(f.s), v: pick(f) })),
        scale.y,
      );
    const points: ChartPoint[] = outlierFrames.map((f) => ({
      left: (x(f.s) / 10).toFixed(2) + '%',
      top: scale.y(f.rmsTotal!).toFixed(2) + '%',
      primary: false,
      n: f.n,
      tip: `Bild #${f.n} · ${hm(f.e)} · RMS Total ${nf(f.rmsTotal, 2)}″`,
    }));
    chart = {
      empty: false,
      ticks: scale.ticks,
      series: [
        { d: line((f) => f.rmsRa), color: 'var(--c1)', width: 1.6 },
        { d: line((f) => f.rmsDec), color: 'var(--c2)', width: 1.6 },
        { d: line((f) => f.rmsTotal), color: 'var(--c3)', width: 2.6 },
      ],
      threshold: rmsLimit != null ? { top: scale.y(rmsLimit).toFixed(2) + '%', label: nf(rmsLimit, 2) + '″' } : null,
      bands: [],
      points,
      xs: [],
      tips: [],
    };
  }

  const lastRms = [...F].reverse().find((f) => f.rmsTotal != null) ?? null;
  const rmsWarn = lastRms != null && rmsLimit != null && lastRms.rmsTotal! > rmsLimit;

  const hfrNow = last.hfr;
  const hfrMed = median(hfrs);
  const hfrOver = limits.hfrMax == null ? 0 : hfrs.filter((v) => v > limits.hfrMax!).length;
  const hfrNote = [
    hfrNow != null && isFinite(hfrMed) ? `${signed(hfrNow - hfrMed, 2)} ggü. Median` : null,
    hfrOver ? `${hfrOver}× über ${nf(limits.hfrMax, 2)}` : null,
  ]
    .filter(Boolean)
    .join(' · ');

  const n = outlierFrames.length;
  return {
    last: `Bild #${last.n} um ${hm(last.e)} · ${filterLabel(last.filter)}`,
    rms: {
      value: nf(lastRms?.rmsTotal, 2),
      warn: rmsWarn,
      detail: lastRms ? `RA ${nf(lastRms.rmsRa, 2)}″ · Dec ${nf(lastRms.rmsDec, 2)}″` : 'kein Guiding',
    },
    hfr: {
      value: nf(hfrNow, 2),
      warn: hfrNow != null && limits.hfrMax != null && hfrNow > limits.hfrMax,
      note: hfrNote || 'kein HFR gemessen',
    },
    outliers: n,
    outlierText: n === 0 ? null : rmsLimit != null ? `${n} Ausreißer über ${nf(rmsLimit, 2)}″` : `${n} Ausreißer`,
    chart,
    xTicks: ticks,
  };
}
