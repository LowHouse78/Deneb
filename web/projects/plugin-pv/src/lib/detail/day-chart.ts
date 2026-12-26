import { PvHistoryPoint } from '../models';

/*
 * Geometrie der Tageskurve, ohne Angular: Die Zeichenfläche ist 1000 × 1000 Einheiten groß und wird
 * per `preserveAspectRatio="none"` auf die Karte gestreckt. Linien behalten mit `vector-effect` ihre Breite,
 * Beschriftungen und Punkte liegen als HTML darüber (Positionen in Prozent).
 */

export const VIEW = 1000;

const HOUR_MS = 3_600_000;

export interface Tick {
  /** Position in Prozent (x von links, y von oben). */
  readonly pos: number;
  readonly label: string;
}

export interface Point {
  /** Position in Prozent (x von links, y von oben). */
  readonly x: number;
  readonly y: number;
}

export interface Series {
  /** SVG-Pfad der Linie; mehrere Teilstücke bei Lücken. */
  readonly line: string;
  /** SVG-Pfad der Fläche bis zur Nulllinie (nur für die Erzeugung genutzt). */
  readonly area: string;
  /** Einzelne Werte ohne Nachbarn (z. B. kurz nach dem Start): als Punkt zeichnen, eine Linie wäre unsichtbar. */
  readonly dots: readonly Point[];
}

export interface ChartGeometry {
  readonly start: number;
  readonly end: number;
  readonly maxW: number;
  readonly yTicks: readonly Tick[];
  readonly xTicks: readonly Tick[];
  readonly pv: Series;
  /** Hausverbrauch ohne Fahrzeug. */
  readonly home: Series;
  /** Fahrzeug; null, wenn kein Abschnitt Wallbox-Werte hat. */
  readonly vehicle: Series | null;
}

/** Achsenwert: „0“, „500 W“, „1 kW“, „2,5 kW“. */
export function axisLabel(watts: number): string {
  if (watts === 0) {
    return '0';
  }
  return watts < 1000 ? `${watts} W` : `${(watts / 1000).toLocaleString('de-DE')} kW`;
}

/** Runder Achsen-Höchstwert mit 2–5 Teilstrichen, mindestens 1 kW. */
export function niceScale(maxW: number): { max: number; step: number } {
  const target = Math.max(maxW, 1000);
  for (const step of [250, 500, 1000, 2000, 2500, 5000, 10_000, 20_000, 25_000, 50_000]) {
    const max = Math.ceil(target / step) * step;
    if (max / step <= 5) {
      return { max, step };
    }
  }
  return { max: Math.ceil(target / 100_000) * 100_000, step: 100_000 };
}

/** Mitte des Zeitabschnitts (Mittelwerte gelten für den ganzen Abschnitt). */
function centerMs(point: PvHistoryPoint, bucketMs: number): number {
  return Date.parse(point.at) + bucketMs / 2;
}

function series(
  points: readonly PvHistoryPoint[],
  value: (p: PvHistoryPoint) => number | null,
  x: (ms: number) => number,
  y: (w: number) => number,
  bucketMs: number,
): Series {
  const runs: [number, number][][] = [];
  let run: [number, number][] = [];
  let lastMs = Number.NaN;
  for (const p of points) {
    const v = value(p);
    const ms = centerMs(p, bucketMs);
    // Lücke: fehlender Wert oder mehr als ein Abschnitt ohne Aufzeichnung (Dienst lief nicht).
    if (v === null || ms - lastMs > bucketMs * 1.5) {
      if (run.length) {
        runs.push(run);
      }
      run = [];
    }
    if (v !== null) {
      run.push([x(ms), y(Math.max(0, v))]);
    }
    lastMs = ms;
  }
  if (run.length) {
    runs.push(run);
  }
  const f = (n: number) => Math.round(n * 10) / 10;
  const lines = runs.filter((r) => r.length > 1);
  const line = lines.map((r) => r.map(([px, py], i) => `${i ? 'L' : 'M'}${f(px)} ${f(py)}`).join('')).join('');
  const area = lines
    .map((r) => `M${f(r[0][0])} ${VIEW}${r.map(([px, py]) => `L${f(px)} ${f(py)}`).join('')}L${f(r[r.length - 1][0])} ${VIEW}Z`)
    .join('');
  const dots = runs
    .filter((r) => r.length === 1)
    .map(([[px, py]]) => ({ x: (px / VIEW) * 100, y: (py / VIEW) * 100 }));
  return { line, area, dots };
}

/** Kurve eines Tages: x von 0 bis 24 Uhr (Berlin), y von 0 bis zum runden Höchstwert der gezeichneten Reihen. */
export function dayChart(day: string, dayEnd: string, bucketMinutes: number, points: readonly PvHistoryPoint[]): ChartGeometry {
  const start = Date.parse(day);
  const end = Date.parse(dayEnd);
  const length = end - start;
  const bucketMs = bucketMinutes * 60_000;
  const highest = points.reduce((m, p) => Math.max(m, p.pvW ?? 0, p.homeW ?? 0, p.vehicleW ?? 0), 0);
  const hasVehicle = points.some((p) => p.vehicleW !== null);
  const { max, step } = niceScale(highest);

  const x = (ms: number) => ((ms - start) / length) * VIEW;
  const y = (w: number) => VIEW - (Math.min(w, max) / max) * VIEW;

  const yTicks: Tick[] = [];
  for (let w = 0; w <= max; w += step) {
    yTicks.push({ pos: (y(w) / VIEW) * 100, label: axisLabel(w) });
  }
  const xTicks: Tick[] = [];
  for (let h = 0; h <= 24; h += 3) {
    // Umgestellt wird zwischen 2 und 3 Uhr: Danach liegt jede Uhrzeit um die fehlende oder doppelte Stunde versetzt.
    const elapsed = h * HOUR_MS + (h >= 3 ? length - 24 * HOUR_MS : 0);
    xTicks.push({ pos: (elapsed / length) * 100, label: `${h.toString().padStart(2, '0')}:00` });
  }

  return {
    start,
    end,
    maxW: max,
    yTicks,
    xTicks,
    pv: series(points, (p) => p.pvW, x, y, bucketMs),
    home: series(points, (p) => p.homeW, x, y, bucketMs),
    vehicle: hasVehicle ? series(points, (p) => p.vehicleW, x, y, bucketMs) : null,
  };
}

/** Index des Abschnitts, der dem Zeitpunkt am nächsten liegt, höchstens einen Abschnitt entfernt; sonst -1. */
export function nearestPoint(points: readonly PvHistoryPoint[], ms: number, bucketMinutes: number): number {
  const bucketMs = bucketMinutes * 60_000;
  let best = -1;
  let bestDistance = Number.POSITIVE_INFINITY;
  points.forEach((p, i) => {
    const distance = Math.abs(centerMs(p, bucketMs) - ms);
    if (distance < bestDistance) {
      best = i;
      bestDistance = distance;
    }
  });
  return bestDistance <= bucketMs ? best : -1;
}

/** Position eines Werts in Prozent (für Punkte und Tooltip über der gestreckten Zeichenfläche). */
export function percentX(geometry: ChartGeometry, point: PvHistoryPoint, bucketMinutes: number): number {
  return ((centerMs(point, bucketMinutes * 60_000) - geometry.start) / (geometry.end - geometry.start)) * 100;
}

export function percentY(geometry: ChartGeometry, watts: number): number {
  return 100 - (Math.min(Math.max(watts, 0), geometry.maxW) / geometry.maxW) * 100;
}
