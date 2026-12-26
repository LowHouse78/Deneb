import { nf } from '../format';

/*
 * Bausteine der Zeitreihen-Diagramme (aus StarBoard). Zeichenfläche: x 0…1000 (Zeit), y 0…100 (oben = Maximum),
 * gestreckt mit preserveAspectRatio="none"; Linien behalten per vector-effect ihre Breite, Beschriftungen und Punkte
 * liegen als HTML darüber (Positionen in Prozent).
 */

export interface Tick {
  readonly label: string;
  /** CSS `top`, z. B. „37.50%“ */
  readonly top: string;
}

export interface XTick {
  readonly label: string;
  readonly left: string;
}

/** Gesendete StarMessage auf der Zeitachse (nummeriert über die ganze Session). */
export interface Marker {
  readonly n: number;
  readonly left: string;
  readonly color: string;
  readonly tip: string;
}

/** Waagrechtes Band, z. B. eine Bortle-Klasse. */
export interface Band {
  readonly top: string;
  readonly height: string;
  readonly bg: string;
  readonly label: string;
}

export interface ChartSeries {
  readonly d: string;
  readonly color: string;
  readonly width: number;
  readonly dashed?: boolean;
  readonly opacity?: number;
}

/** Hervorgehobener Messpunkt: erfüllte StarMessage-Bedingung bzw. Ausreißer. */
export interface ChartPoint {
  readonly left: string;
  readonly top: string;
  /** Bild, das die Nachricht ausgelöst hat (Ring); die übrigen zählten nur zu „x-mal in Folge“. */
  readonly primary: boolean;
  readonly n: number;
  readonly tip: string;
}

export interface ChartModel {
  readonly empty: boolean;
  readonly points: readonly ChartPoint[];
  readonly ticks: readonly Tick[];
  readonly series: readonly ChartSeries[];
  /** Gefüllte Fläche, z. B. ± Standardabweichung */
  readonly area?: { readonly d: string; readonly color: string; readonly opacity: number };
  readonly threshold: { readonly top: string; readonly label: string } | null;
  readonly bands: readonly Band[];
  /** x-Positionen (0…1000) der Bilder, für die Anzeige beim Antippen */
  readonly xs: readonly number[];
  readonly tips: readonly string[];
}

export interface Scale {
  readonly ticks: readonly Tick[];
  readonly y: (v: number) => number;
  readonly lo: number;
  readonly hi: number;
}

export const EMPTY_CHART: ChartModel = {
  empty: true,
  points: [],
  ticks: [],
  series: [],
  threshold: null,
  bands: [],
  xs: [],
  tips: [],
};

export function niceStep(span: number, n: number): number {
  const raw = span / n;
  const p = Math.pow(10, Math.floor(Math.log10(raw)));
  const m = raw / p;
  return (m <= 1 ? 1 : m <= 2 ? 2 : m <= 2.5 ? 2.5 : m <= 5 ? 5 : 10) * p;
}

function decimalsOf(step: number): number {
  let d = 0;
  while (d < 4 && Math.abs(Math.round(step * Math.pow(10, d)) - step * Math.pow(10, d)) > 1e-6) {
    d++;
  }
  return d;
}

/** Runde y-Achse für die Werte; `thr` (Grenzlinie) liegt immer im Bereich. */
export function buildScale(
  values: readonly number[],
  opts: { n?: number; floor?: number; thr?: number | null } = {},
): Scale | null {
  let lo = Infinity;
  let hi = -Infinity;
  for (const v of values) {
    if (v != null && isFinite(v)) {
      lo = Math.min(lo, v);
      hi = Math.max(hi, v);
    }
  }
  if (!isFinite(lo)) {
    return null;
  }
  if (opts.thr != null && isFinite(opts.thr)) {
    lo = Math.min(lo, opts.thr);
    hi = Math.max(hi, opts.thr);
  }
  const pad = (hi - lo) * 0.06 || Math.max(Math.abs(hi) * 0.05, 1);
  lo = opts.floor != null ? Math.min(lo, opts.floor) : lo - pad;
  hi += pad;
  const step = niceStep(hi - lo, opts.n ?? 4);
  lo = Math.floor(lo / step + 1e-9) * step;
  hi = Math.ceil(hi / step - 1e-9) * step;
  if (hi <= lo) {
    hi = lo + step;
  }
  const y = (v: number) => 100 - ((v - lo) / (hi - lo)) * 100;
  const dec = decimalsOf(step);
  const ticks: Tick[] = [];
  for (let v = lo; v <= hi + step / 2; v += step) {
    ticks.push({ label: nf(v, dec), top: y(v).toFixed(2) + '%' });
  }
  return { ticks, y, lo, hi };
}

/** Linie als SVG-Pfad; fehlende Werte unterbrechen sie. */
export function linePath(points: readonly { x: number; v: number | null | undefined }[], y: (v: number) => number): string {
  let d = '';
  let pen = false;
  for (const p of points) {
    if (p.v == null || !isFinite(p.v) || !isFinite(p.x)) {
      pen = false;
      continue;
    }
    d += (pen ? 'L' : 'M') + p.x.toFixed(1) + ',' + y(p.v).toFixed(2);
    pen = true;
  }
  return d;
}

/** Treppenlinie (Wert gilt bis zum nächsten Punkt), z. B. Fokusposition zwischen Autofokus-Läufen. */
export function stepPath(points: readonly { x: number; v: number | null | undefined }[], y: (v: number) => number): string {
  let d = '';
  let prev: number | null = null;
  for (const p of points) {
    if (p.v == null || !isFinite(p.v)) {
      prev = null;
      continue;
    }
    if (prev == null) {
      d += 'M' + p.x.toFixed(1) + ',' + y(p.v).toFixed(2);
    } else {
      if (p.v !== prev) {
        d += 'L' + p.x.toFixed(1) + ',' + y(prev).toFixed(2);
      }
      d += 'L' + p.x.toFixed(1) + ',' + y(p.v).toFixed(2);
    }
    prev = p.v;
  }
  return d;
}

/** Geschlossene Fläche zwischen oberer und unterer Linie. */
export function bandPath(points: readonly { x: number; hi: number; lo: number }[], y: (v: number) => number): string {
  if (points.length < 2) {
    return '';
  }
  const top = points.map((p) => p.x.toFixed(1) + ',' + y(p.hi).toFixed(2));
  const bottom = [...points].reverse().map((p) => p.x.toFixed(1) + ',' + y(p.lo).toFixed(2));
  return 'M' + top.join('L') + 'L' + bottom.join('L') + 'Z';
}

/** Kleine Verlaufslinie der Kennzahl-Karten (viewBox 0 0 120 28). */
export function sparkPoints(points: readonly { x: number; v: number | null }[]): string {
  const vals = points.filter((p): p is { x: number; v: number } => p.v != null && isFinite(p.v));
  if (vals.length < 2) {
    return '';
  }
  let lo = Infinity;
  let hi = -Infinity;
  vals.forEach((p) => {
    lo = Math.min(lo, p.v);
    hi = Math.max(hi, p.v);
  });
  const r = hi - lo || 1;
  return vals.map((p) => ((p.x / 1000) * 120).toFixed(1) + ',' + (26 - ((p.v - lo) / r) * 24).toFixed(1)).join(' ');
}
