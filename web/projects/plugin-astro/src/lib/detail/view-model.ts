import {
  Band,
  ChartModel,
  ChartPoint,
  ChartSeries,
  EMPTY_CHART,
  Marker,
  Scale,
  XTick,
  bandPath,
  buildScale,
  linePath,
  sparkPoints,
  stepPath,
} from '../chart/chart';
import { dur, durShort, epoch, filterLabel, hm, hms, median, nf, signed } from '../format';
import {
  AstroFrame,
  AstroFrameSummary,
  AstroMessageCondition,
  AstroStarMessage,
  CHANNELS,
  ChannelKey,
  RangeKey,
} from '../models';
import { Timed, timeAxis, timed } from '../timeline';

/*
 * Alles, was die Detailansicht zeigt, berechnet aus den Bildern einer Session (Port von StarBoards view-model.ts):
 * Kennzahlen, Diagramme, Filter, letzte StarMessage, Verlauf. Reine Funktion, ohne Angular.
 */

export type Frame = Timed<AstroFrame> & {
  /** laufende Summe der Belichtungszeit in s */
  readonly cum: number;
};

type CompareFrame = Timed<AstroFrameSummary>;

export interface ViewInput {
  readonly frames: readonly AstroFrame[];
  readonly messages: readonly AstroStarMessage[];
  /** Vorige Session; `null` = nicht vergleichen */
  readonly compare: readonly AstroFrameSummary[] | null;
  readonly target: string | null;
  readonly range: RangeKey;
  readonly hfrMax: number | null;
  readonly rmsMax: number | null;
  readonly starsMin: number | null;
  readonly channels: Readonly<Record<ChannelKey, boolean>>;
  /** StarMessages (und wo ihre Bedingungen erfüllt waren) in den Diagrammen zeigen */
  readonly markers: boolean;
}

export interface Kpi {
  readonly label: string;
  readonly unit: string;
  readonly value: string;
  readonly pts: string;
  readonly stroke: string;
  readonly dot: string;
  readonly status: string;
  readonly note: string;
  /** letzte StarMessage im Zeitraum, die dieser Wert ausgelöst hat */
  readonly hit: string | null;
  /** Punkte auf der Verlaufslinie, an denen eine Bedingung auf diesen Wert erfüllt war */
  readonly marks: readonly ChartPoint[];
}

export interface LogEntry {
  readonly n: number;
  readonly title: string;
  readonly time: string;
  readonly detail: string;
  readonly color: string;
  readonly channels: readonly string[];
  readonly failed: boolean;
  /** erfüllte Bedingungen, z. B. „RMS Total > 1,00″ · gemessen 1,23″ · 3× in Folge“ */
  readonly conditions: readonly string[];
}

export interface FilterSegment {
  readonly left: string;
  readonly width: string;
  readonly color: string;
  readonly label: string;
  readonly tip: string;
}

export interface FilterSum {
  readonly name: string;
  readonly color: string;
  readonly width: string;
  readonly label: string;
}

export interface CurrentValue {
  readonly k: string;
  readonly v: string;
  /** gesetzt, wenn dieser Wert die letzte StarMessage ausgelöst hat */
  readonly hit: string | null;
}

export interface LastMessage {
  readonly n: number;
  readonly title: string;
  readonly time: string;
  /** gesendet, weil eine Bedingung erfüllt war */
  readonly isCondition: boolean;
  readonly failed: boolean;
  /** „Ausgelöst mit diesem Bild“, „Ausgelöst bei Bild #87 (23:14)“ … */
  readonly when: string;
  readonly conditions: readonly string[];
}

export interface RotatorView {
  readonly sky: number;
  readonly mech: number;
  readonly skyLabel: string;
  readonly mechLabel: string;
  readonly aria: string;
  readonly skyHit: string | null;
  readonly mechHit: string | null;
}

export interface ViewModel {
  readonly last: Frame;
  /** „Bild #87 um 23:12 · Filter L“ */
  readonly headerLast: string;
  readonly kpis: readonly Kpi[];
  readonly xTicks: readonly XTick[];
  readonly markers: readonly Marker[];
  readonly guiding: ChartModel;
  readonly hfr: ChartModel;
  readonly stars: ChartModel;
  readonly focus: ChartModel;
  readonly temp: ChartModel;
  readonly sky: ChartModel;
  readonly stats: ChartModel;
  readonly bortleNow: string;
  readonly segments: readonly FilterSegment[];
  readonly filterSums: readonly FilterSum[];
  readonly integTotal: string;
  readonly currentVals: readonly CurrentValue[];
  readonly lastBadge: string;
  readonly lastMessage: LastMessage | null;
  readonly rotator: RotatorView | null;
  readonly log: readonly LogEntry[];
  readonly windowCount: number;
}

type NumKey = { [K in keyof Frame]: Frame[K] extends number | null ? K : never }[keyof Frame];
type CompareKey = 'rmsTotal' | 'hfr' | 'stars' | 'skyQuality';

/** StarMessenger-Parameter (Namen der Einstellungen) → Feld, Bezeichnung und Format. */
interface ParamInfo {
  readonly key: NumKey | null;
  readonly label: string;
  readonly unit: string;
  readonly digits: number;
  /** Zeile in „Aktuelle StarMessage“ */
  readonly row: string;
}

const PARAMS: Record<string, ParamInfo> = {
  RMSTotal: { key: 'rmsTotal', label: 'RMS Total', unit: '″', digits: 2, row: 'RMS Total' },
  RMSRa: { key: 'rmsRa', label: 'RMS RA', unit: '″', digits: 2, row: 'RMS RA' },
  RMSDec: { key: 'rmsDec', label: 'RMS Dec', unit: '″', digits: 2, row: 'RMS Dec' },
  HFR: { key: 'hfr', label: 'HFR', unit: '', digits: 2, row: 'HFR' },
  Stars: { key: 'stars', label: 'Sterne', unit: '', digits: 0, row: 'Sterne' },
  Mean: { key: 'mean', label: 'Mittelwert', unit: '', digits: 1, row: 'Mittelwert' },
  Median: { key: 'median', label: 'Median', unit: '', digits: 1, row: 'Median' },
  Min: { key: 'min', label: 'Min', unit: '', digits: 0, row: 'Min' },
  Max: { key: 'max', label: 'Max', unit: '', digits: 0, row: 'Max' },
  StDev: { key: 'stdDev', label: 'Std.-Abw.', unit: '', digits: 1, row: 'Std.-Abw.' },
  MAD: { key: 'mad', label: 'MAD', unit: '', digits: 1, row: 'MAD' },
  Temperature: { key: 'temperature', label: 'Temperatur', unit: ' °C', digits: 1, row: 'Temperatur' },
  SkyQuality: { key: 'skyQuality', label: 'Himmelsqualität', unit: '', digits: 2, row: 'Himmelsqualität' },
  Bortle: { key: 'bortle', label: 'Bortle', unit: '', digits: 0, row: 'Bortle' },
  FocuserPosition: { key: 'focuserPosition', label: 'Fokusposition', unit: '', digits: 0, row: 'Fokusposition' },
  RotatorPosition: { key: 'rotatorPosition', label: 'Rotorposition', unit: '°', digits: 1, row: 'Rotorposition' },
  RotatorMechanicalPosition: {
    key: 'rotatorMechPosition',
    label: 'Rotator mech.',
    unit: '°',
    digits: 1,
    row: 'Rotator mech.',
  },
  Duration: { key: 'duration', label: 'Belichtungszeit', unit: ' s', digits: 0, row: 'Belichtung' },
  Filter: { key: null, label: 'Filter', unit: '', digits: 0, row: 'Filter' },
};

function paramInfo(parameter: string): ParamInfo {
  return PARAMS[parameter] ?? { key: null, label: parameter, unit: '', digits: 2, row: parameter };
}

function num(v: string | null | undefined): number | null {
  if (v == null) {
    return null;
  }
  const n = parseFloat(v.replace(',', '.'));
  return isFinite(n) ? n : null;
}

function fulfils(v: number, op: string, thr: number): boolean {
  switch (op) {
    case '>':
      return v > thr;
    case '<':
      return v < thr;
    case '=':
      return Math.abs(v - thr) < 1e-9;
    case '≠':
    case '!=':
      return Math.abs(v - thr) >= 1e-9;
    default:
      return false;
  }
}

/** „RMS Total > 1,00″“ */
export function conditionText(c: AstroMessageCondition): string {
  const info = paramInfo(c.parameter);
  const value = num(c.value);
  return `${info.label} ${c.operator} ${value != null && info.key ? nf(value, info.digits) : c.value}${info.unit}`;
}

/** „1,23″“ */
function actualText(c: AstroMessageCondition): string | null {
  if (c.actual == null) {
    return null;
  }
  const info = paramInfo(c.parameter);
  const value = num(c.actual);
  return value != null && info.key ? nf(value, info.digits) + info.unit : c.actual;
}

/** Erfüllte Bedingung einer StarMessage, verortet auf den Bildern, auf die sie sich bezieht. */
interface Hit {
  readonly n: number;
  readonly t: number;
  readonly info: ParamInfo;
  readonly text: string;
  readonly actual: string | null;
  readonly trigger: Frame | undefined;
  /** auslösendes Bild und die vorherigen, die zu „x-mal in Folge“ zählten */
  readonly frames: readonly Frame[];
}

const FILTER_INFO: Record<string, { color: string; name: string; order: number }> = {
  L: { color: 'var(--fL)', name: 'Luminanz', order: 0 },
  R: { color: 'var(--fR)', name: 'Rot', order: 1 },
  G: { color: 'var(--fG)', name: 'Grün', order: 2 },
  B: { color: 'var(--fB)', name: 'Blau', order: 3 },
  HA: { color: 'var(--fHa)', name: 'H-Alpha', order: 4 },
  OIII: { color: 'var(--fO3)', name: 'O-III', order: 5 },
  SII: { color: 'var(--fS2)', name: 'S-II', order: 6 },
};
const FALLBACK_FILTER_COLORS = ['var(--c3)', 'var(--c2)', 'var(--c1)'];

type FilterInfo = { color: string; name: string; order: number };

function filterInfo(filter: string | null, unknown: string[]): FilterInfo {
  const f = filter ?? '–';
  const key = f.toUpperCase().replace(/[^A-Z0-9]/g, '');
  const known = FILTER_INFO[key] ?? FILTER_INFO[key.replace(/^H(ALPHA)?$/, 'HA')];
  if (known) {
    return known;
  }
  let i = unknown.indexOf(f);
  if (i < 0) {
    unknown.push(f);
    i = unknown.length - 1;
  }
  return { color: FALLBACK_FILTER_COLORS[i % FALLBACK_FILTER_COLORS.length], name: f, order: 10 + i };
}

export function toFrames(frames: readonly AstroFrame[]): Frame[] {
  let cum = 0;
  return timed(frames).map((f) => {
    cum += f.duration ?? 0;
    return { ...f, cum };
  });
}

export function channelsOf(m: AstroStarMessage): string[] {
  return m.channels.map((c) => c.trim().toLowerCase().replace('e-mail', 'email')).filter(Boolean);
}

export function buildView(input: ViewInput): ViewModel | null {
  const F = toFrames(input.frames);
  if (!F.length) {
    return null;
  }
  const first = F[0];
  const last = F[F.length - 1];
  const span = input.range === '1h' ? 3600 : input.range === '3h' ? 10800 : Infinity;
  const win = F.filter((f) => f.s >= last.s - span);
  const s0 = win[0].s;
  const s1 = Math.max(last.e, s0 + 60);
  const tstep = input.range === '1h' ? 900 : input.range === '3h' ? 1800 : s1 - s0 > 6 * 3600 ? 3600 : 1800;
  const { x: X, ticks: xTicks } = timeAxis(s0, s1, tstep);
  const pct = (s: number) => (X(s) / 10).toFixed(2) + '%';
  const xMid = (f: Frame) => X(f.s);

  // StarMessages (über die ganze Session nummeriert) und die Bedingungen, die sie ausgelöst haben
  const byId = new Map(F.map((f) => [f.id, f]));
  const indexOf = new Map(F.map((f, i) => [f.id, i]));
  const channelOn = (m: AstroStarMessage) => {
    const list = channelsOf(m);
    return list.length === 0 || list.some((c) => input.channels[c as ChannelKey] !== false);
  };
  const all = input.messages.map((m, i) => {
    const frame = m.frameId != null ? byId.get(m.frameId) : undefined;
    return { m, n: i + 1, t: frame ? frame.e : epoch(m.sentAt), frame };
  });
  const visible = all.filter((x) => channelOn(x.m));

  const hits: Hit[] = [];
  for (const x of visible) {
    for (const c of x.m.conditions ?? []) {
      const info = paramInfo(c.parameter);
      const frames: Frame[] = [];
      const thr = num(c.value);
      if (x.frame) {
        frames.push(x.frame);
        const start = indexOf.get(x.frame.id)!;
        // zurück über die Bilder, die zu „x-mal in Folge“ zählten
        for (let i = start - 1; i >= 0 && frames.length < Math.max(1, c.consecutiveCount); i--) {
          const v = info.key ? (F[i][info.key] as number | null) : null;
          if (v == null || thr == null || !fulfils(v, c.operator, thr)) {
            break;
          }
          frames.push(F[i]);
        }
      }
      hits.push({ n: x.n, t: x.t, info, text: conditionText(c), actual: actualText(c), trigger: x.frame, frames });
    }
  }

  const hitTips = (keys: NumKey[]) => {
    const map = new Map<number, string[]>();
    for (const h of hits) {
      if (h.info.key && keys.includes(h.info.key)) {
        for (const f of h.frames) {
          const lines = map.get(f.id) ?? [];
          lines.push(`StarMessage #${h.n}: ${h.text}`);
          map.set(f.id, lines);
        }
      }
    }
    return map;
  };
  /** `plotKey`: auf einer anderen Linie zeichnen als der eigene Wert (Bortle → Linie der Himmelsqualität). */
  const hitPoints = (scale: Scale, keys: NumKey[], plotKey?: NumKey): ChartPoint[] => {
    if (!input.markers) {
      return [];
    }
    const points: ChartPoint[] = [];
    for (const h of hits) {
      const key = h.info.key;
      if (!key || !keys.includes(key)) {
        continue;
      }
      for (const f of h.frames) {
        const v = f[key] as number | null;
        const y = f[plotKey ?? key] as number | null;
        if (v == null || y == null || f.s < s0) {
          continue;
        }
        points.push({
          left: (X(f.s) / 10).toFixed(2) + '%',
          top: scale.y(y).toFixed(2) + '%',
          primary: f === h.trigger,
          n: h.n,
          tip: `StarMessage #${h.n} · ${h.text}${f === h.trigger ? ' · ausgelöst' : ' · mitgezählt'} (Bild #${f.n}: ${nf(v, h.info.digits)}${h.info.unit})`,
        });
      }
    }
    // auslösende Punkte obenauf
    return points.sort((a, b) => Number(a.primary) - Number(b.primary));
  };

  // Vorige Session: ausgerichtet nach der Zeit seit Beginn der Session
  const cmp: CompareFrame[] | null = input.compare?.length ? timed(input.compare) : null;
  const cmpPts = (key: CompareKey) =>
    cmp
      ? cmp.map((f) => ({ x: X(first.s + (f.s - cmp[0].s)), v: f[key] })).filter((p) => p.x >= 0 && p.x <= 1000)
      : [];
  const cmpVals = (key: CompareKey) =>
    cmpPts(key)
      .map((p) => p.v)
      .filter((v): v is number => v != null);

  const tipTime = (f: Frame) => `#${f.n} · ${hm(f.e)} · ${filterLabel(f.filter)}`;
  const vals = (key: NumKey) => win.map((f) => f[key] as number | null).filter((v): v is number => v != null);
  const pts = (key: NumKey) => win.map((f) => ({ x: xMid(f), v: f[key] as number | null }));
  const line = (scale: Scale, key: NumKey, color: string, width: number): ChartSeries => ({
    d: linePath(pts(key), scale.y),
    color,
    width,
  });
  const cmpLine = (scale: Scale, key: CompareKey): ChartSeries[] =>
    cmp ? [{ d: linePath(cmpPts(key), scale.y), color: 'var(--muted)', width: 2, dashed: true, opacity: 0.8 }] : [];
  const thrOf = (scale: Scale, v: number | null, digits: number, unit = '') =>
    v != null && isFinite(v) ? { top: scale.y(v).toFixed(2) + '%', label: 'Grenze ' + nf(v, digits) + unit } : null;
  const hover = (fmt: (f: Frame) => string, keys: NumKey[]) => {
    const extra = hitTips(keys);
    return {
      xs: win.map(xMid),
      tips: win.map((f) => [tipTime(f), fmt(f), ...(extra.get(f.id) ?? [])].join('\n')),
    };
  };

  // Guiding
  let guiding: ChartModel = EMPTY_CHART;
  const gKeys: NumKey[] = ['rmsTotal', 'rmsRa', 'rmsDec'];
  const gScale = buildScale([...vals('rmsTotal'), ...vals('rmsRa'), ...vals('rmsDec'), ...cmpVals('rmsTotal')], {
    floor: 0,
    thr: input.rmsMax,
  });
  if (gScale) {
    guiding = {
      empty: false,
      ticks: gScale.ticks,
      series: [
        ...cmpLine(gScale, 'rmsTotal'),
        line(gScale, 'rmsRa', 'var(--c1)', 2),
        line(gScale, 'rmsDec', 'var(--c2)', 2),
        line(gScale, 'rmsTotal', 'var(--c3)', 3),
      ],
      threshold: thrOf(gScale, input.rmsMax, 2, '″'),
      bands: [],
      points: hitPoints(gScale, gKeys),
      ...hover((f) => `Total ${nf(f.rmsTotal, 2)}″ · RA ${nf(f.rmsRa, 2)}″ · Dec ${nf(f.rmsDec, 2)}″`, gKeys),
    };
  }

  const simple = (
    key: NumKey,
    color: string,
    opts: { n?: number; floor?: number; thr?: number | null; digits?: number; unit?: string; compare?: CompareKey },
    fmt: (f: Frame) => string,
  ): ChartModel => {
    const scale = buildScale([...vals(key), ...(opts.compare ? cmpVals(opts.compare) : [])], opts);
    if (!scale) {
      return EMPTY_CHART;
    }
    return {
      empty: false,
      ticks: scale.ticks,
      series: [...(opts.compare ? cmpLine(scale, opts.compare) : []), line(scale, key, color, 2.5)],
      threshold: opts.thr !== undefined ? thrOf(scale, opts.thr, opts.digits ?? 2, opts.unit) : null,
      bands: [],
      points: hitPoints(scale, [key]),
      ...hover(fmt, [key]),
    };
  };

  const hfr = simple('hfr', 'var(--c1)', { n: 3, thr: input.hfrMax, compare: 'hfr' }, (f) => `HFR ${nf(f.hfr, 2)}`);
  const stars = simple(
    'stars',
    'var(--c2)',
    { n: 3, floor: 0, thr: input.starsMin, digits: 0, compare: 'stars' },
    (f) => `Sterne ${nf(f.stars, 0)}`,
  );
  const temp = simple('temperature', 'var(--c1)', { n: 3 }, (f) => `Temperatur ${nf(f.temperature, 1)} °C`);

  // Fokus: Stufen zwischen den Autofokus-Läufen
  let focus: ChartModel = EMPTY_CHART;
  const fScale = buildScale(vals('focuserPosition'), { n: 3 });
  if (fScale) {
    focus = {
      empty: false,
      ticks: fScale.ticks,
      series: [{ d: stepPath(pts('focuserPosition'), fScale.y), color: 'var(--c2)', width: 2.5 }],
      threshold: null,
      bands: [],
      points: hitPoints(fScale, ['focuserPosition']),
      ...hover((f) => `Fokus ${nf(f.focuserPosition, 0)}`, ['focuserPosition']),
    };
  }

  // Himmelsqualität mit Bortle-Bändern (eine Bortle-Bedingung erscheint auf der SQM-Linie, aus der sie stammt)
  let sky: ChartModel = EMPTY_CHART;
  const sScale = buildScale([...vals('skyQuality'), ...cmpVals('skyQuality')], { n: 4 });
  if (sScale) {
    const classes = [
      { c: 1, a: 21.99, b: 22.5 },
      { c: 2, a: 21.89, b: 21.99 },
      { c: 3, a: 21.69, b: 21.89 },
      { c: 4, a: 20.49, b: 21.69 },
      { c: 5, a: 19.5, b: 20.49 },
      { c: 6, a: 18.94, b: 19.5 },
      { c: 7, a: 18.38, b: 18.94 },
      { c: 8, a: 17.8, b: 18.38 },
      { c: 9, a: 0, b: 17.8 },
    ];
    const bands: Band[] = [];
    classes.forEach((k) => {
      const top = sScale.y(Math.min(k.b, sScale.hi));
      const bot = sScale.y(Math.max(k.a, sScale.lo));
      if (bot - top > 0.5) {
        bands.push({
          top: top.toFixed(2) + '%',
          height: (bot - top).toFixed(2) + '%',
          bg: k.c % 2 ? 'var(--band)' : 'transparent',
          label: 'Bortle ' + k.c,
        });
      }
    });
    sky = {
      empty: false,
      ticks: sScale.ticks,
      series: [...cmpLine(sScale, 'skyQuality'), line(sScale, 'skyQuality', 'var(--c3)', 2.5)],
      threshold: null,
      bands,
      points: [...hitPoints(sScale, ['skyQuality']), ...hitPoints(sScale, ['bortle'], 'skyQuality')],
      ...hover((f) => `SQM ${nf(f.skyQuality, 2)} · Bortle ${f.bortle ?? '–'}`, ['skyQuality', 'bortle']),
    };
  }

  // Bildstatistik mit ± Standardabweichung
  let stats: ChartModel = EMPTY_CHART;
  const bandSrc = win.filter((f) => f.mean != null && f.stdDev != null);
  const stScale = buildScale(
    [
      ...bandSrc.map((f) => f.mean! + f.stdDev!),
      ...bandSrc.map((f) => f.mean! - f.stdDev!),
      ...vals('mean'),
      ...vals('median'),
    ],
    { n: 4, floor: 0 },
  );
  if (stScale) {
    stats = {
      empty: false,
      ticks: stScale.ticks,
      area: {
        d: bandPath(
          bandSrc.map((f) => ({ x: xMid(f), hi: f.mean! + f.stdDev!, lo: f.mean! - f.stdDev! })),
          stScale.y,
        ),
        color: 'var(--c1)',
        opacity: 0.12,
      },
      series: [line(stScale, 'median', 'var(--c2)', 2), line(stScale, 'mean', 'var(--c1)', 2.5)],
      threshold: null,
      bands: [],
      points: hitPoints(stScale, ['mean', 'median']),
      ...hover(
        (f) => `Mittelwert ${nf(f.mean, 1)} · Median ${nf(f.median, 1)} · σ ${nf(f.stdDev, 1)}`,
        ['mean', 'median', 'stdDev'],
      ),
    };
  }

  // Filter-Abschnitte und Integration
  const unknown: string[] = [];
  const segs: { f: string | null; a: number; b: number; n: number }[] = [];
  let cur: { f: string | null; a: number; b: number; n: number } | null = null;
  for (const f of win) {
    if (!cur || cur.f !== f.filter) {
      cur = { f: f.filter, a: f.s, b: f.e, n: 0 };
      segs.push(cur);
    }
    cur.b = f.e;
    cur.n++;
  }
  const segments: FilterSegment[] = segs.map((g) => {
    const info = filterInfo(g.f, unknown);
    const l = Math.max(0, X(g.a) / 10);
    const w = Math.max(0.3, Math.min(100 - l, X(g.b) / 10 - l));
    return {
      left: l.toFixed(2) + '%',
      width: w.toFixed(2) + '%',
      color: info.color,
      label: w > 5 ? filterLabel(g.f) : '',
      tip: `${info.name} · ${g.n} Bilder · ${hm(g.a)}–${hm(g.b)}`,
    };
  });
  const sums = new Map<string, { info: FilterInfo; sec: number; n: number }>();
  for (const f of F) {
    const key = f.filter ?? '–';
    if (!sums.has(key)) {
      sums.set(key, { info: filterInfo(f.filter, unknown), sec: 0, n: 0 });
    }
  }
  for (const f of win) {
    const sum = sums.get(f.filter ?? '–')!;
    sum.sec += f.duration ?? 0;
    sum.n++;
  }
  const ordered = [...sums.values()].sort((a, b) => a.info.order - b.info.order);
  const maxSec = Math.max(1, ...ordered.map((s) => s.sec));
  const filterSums: FilterSum[] = ordered.map((s) => ({
    name: s.info.name,
    color: s.info.color,
    width: ((s.sec / maxSec) * 100).toFixed(1) + '%',
    label: s.n ? `${dur(s.sec)} · ${s.n} Bilder` : '–',
  }));
  const integSec = win.reduce((a, f) => a + (f.duration ?? 0), 0);

  // Kennzahlen
  const latestHit = (key: NumKey): string | null => {
    const h = hits.filter((x) => x.info.key === key && x.t >= s0).at(-1);
    return h ? `StarMessage #${h.n} · ${h.text}${h.actual ? ' (' + h.actual + ')' : ''} · ${hm(h.t)}` : null;
  };
  const spark = (key: NumKey) => sparkPoints(win.map((f) => ({ x: xMid(f), v: f[key] as number | null })));
  /** Bedingungspunkte auf der Verlaufslinie: gleiche Skalierung wie sparkPoints (viewBox 0 0 120 28), y in %. */
  const sparkMarks = (key: NumKey, conditionKeys: NumKey[]): ChartPoint[] => {
    const values = vals(key);
    if (values.length < 2) {
      return [];
    }
    const lo = Math.min(...values);
    const r = Math.max(...values) - lo || 1;
    const scale: Scale = { ticks: [], lo, hi: lo + r, y: (v) => ((26 - ((v - lo) / r) * 24) / 28) * 100 };
    return conditionKeys
      .flatMap((k) => hitPoints(scale, [k], key))
      .sort((a, b) => Number(a.primary) - Number(b.primary));
  };
  const kpi = (
    key: NumKey,
    label: string,
    unit: string,
    digits: number,
    lim: number | null,
    kind: 'max' | 'min' | null,
  ): Kpi => {
    const values = vals(key);
    const med = median(values);
    const v = last[key] as number | null;
    const out = lim == null ? 0 : values.filter((x) => (kind === 'max' ? x > lim : x < lim)).length;
    const warn = v != null && lim != null && (kind === 'max' ? v > lim : v < lim);
    const delta = v != null && isFinite(med) ? signed(v - med, digits) + ' ggü. Median' : 'keine Werte';
    return {
      label,
      unit,
      value: nf(v, digits),
      pts: spark(key),
      stroke: warn ? 'var(--warn)' : 'var(--c1)',
      dot: v == null ? 'var(--muted)' : warn ? 'var(--warn)' : 'var(--ok)',
      status: v == null ? '–' : warn ? (kind === 'min' ? 'Unter Grenze' : 'Über Grenze') : 'OK',
      note: out ? `${delta} · ${out}× außerhalb` : delta,
      hit: latestHit(key),
      marks: sparkMarks(key, [key]),
    };
  };
  const skyValues = vals('skyQuality');
  const sqmKpi: Kpi = {
    ...kpi('skyQuality', 'Himmelsqualität', 'mag/″²', 2, null, null),
    marks: sparkMarks('skyQuality', ['skyQuality', 'bortle']),
  };
  const sqm: Kpi = {
    ...sqmKpi,
    hit: sqmKpi.hit ?? latestHit('bortle'),
    note:
      last.skyQuality != null
        ? `Bortle ${last.bortle ?? '–'} · ${signed(last.skyQuality - median(skyValues), 2)} ggü. Median`
        : sqmKpi.note,
  };
  const tempKpi = kpi('temperature', 'Temperatur', '°C', 1, null, null);
  const temperature: Kpi =
    last.temperature != null && first.temperature != null
      ? { ...tempKpi, note: `${signed(last.temperature - first.temperature, 1)} °C seit Beginn` }
      : tempKpi;
  const kpis: Kpi[] = [
    kpi('hfr', 'HFR', 'px', 2, input.hfrMax, 'max'),
    kpi('rmsTotal', 'RMS Total', '″', 2, input.rmsMax, 'max'),
    kpi('stars', 'Sterne', '', 0, input.starsMin, 'min'),
    sqm,
    temperature,
    {
      label: 'Integration',
      unit: 'h',
      value: durShort(integSec),
      pts: spark('cum'),
      stroke: 'var(--c1)',
      dot: 'var(--ok)',
      status: 'Gesamt',
      note: win.length === 1 ? '1 Bild im Zeitraum' : `${win.length} Bilder im Zeitraum`,
      hit: null,
      marks: [],
    },
  ];

  // StarMessage-Markierungen und Verlauf
  const colorOf = (m: AstroStarMessage) => (!m.success || m.triggerKind === 'condition' ? 'var(--warn)' : 'var(--muted)');
  const markers: Marker[] = visible
    .filter((x) => x.t >= s0 && x.t <= s1)
    .map((x) => ({ n: x.n, left: pct(x.t), color: colorOf(x.m), tip: `#${x.n} ${hm(x.t)} – ${x.m.title}` }));
  const conditionLines = (m: AstroStarMessage) =>
    (m.conditions ?? []).map((c) => {
      const actual = actualText(c);
      const times = c.consecutiveCount > 1 ? ` · ${c.consecutiveCount}× in Folge` : '';
      return `${conditionText(c)}${actual ? ' · gemessen ' + actual : ''}${times}`;
    });
  const log: LogEntry[] = [...visible].reverse().map((x) => ({
    n: x.n,
    title: x.m.title,
    time: hm(epoch(x.m.sentAt)),
    detail: [x.m.detail, x.frame ? `Bild #${x.frame.n}` : null, x.m.success ? null : 'Senden fehlgeschlagen']
      .filter(Boolean)
      .join(' · '),
    color: colorOf(x.m),
    channels: channelsOf(x.m).map((c) => CHANNELS.find((k) => k.key === c)?.label ?? c),
    failed: !x.m.success,
    conditions: conditionLines(x.m),
  }));

  // Letzte StarMessage: Welche Werte haben sie ausgelöst?
  const lastX = visible.at(-1);
  const isCondition = !!lastX && lastX.m.triggerKind === 'condition' && (lastX.m.conditions?.length ?? 0) > 0;
  const when = !lastX?.frame
    ? ''
    : lastX.frame.id === last.id
      ? 'mit diesem Bild'
      : `bei Bild #${lastX.frame.n} (${hm(lastX.frame.e)})`;
  const lastMessage: LastMessage | null = lastX
    ? {
        n: lastX.n,
        title: lastX.m.title,
        time: hm(epoch(lastX.m.sentAt)),
        isCondition,
        failed: !lastX.m.success,
        when: [when ? (isCondition ? 'Ausgelöst ' : 'Gesendet ') + when : '', lastX.m.success ? '' : 'Senden fehlgeschlagen']
          .filter(Boolean)
          .join(' · '),
        conditions: conditionLines(lastX.m),
      }
    : null;
  const rowHits = new Map<string, string>();
  for (const c of lastX?.m.conditions ?? []) {
    const info = paramInfo(c.parameter);
    const actual = actualText(c);
    const at = lastX!.frame && lastX!.frame.id !== last.id ? ` bei Bild #${lastX!.frame.n}` : '';
    rowHits.set(info.row, `StarMessage #${lastX!.n}: ${conditionText(c)}${actual ? ' · gemessen ' + actual + at : ''}`);
  }

  const deg = (v: number | null) => (v == null ? '–' : nf(v, 1) + '°');
  const arcsec = (v: number | null) => (v == null ? '–' : nf(v, 2) + '″');
  const currentVals: [string, string][] = [
    ['Zeitpunkt', hms(last.e)],
    ['Ziel', input.target ?? '–'],
    ['Filter', filterLabel(last.filter)],
    ['Belichtung', last.duration == null ? '–' : nf(last.duration, last.duration % 1 ? 1 : 0) + ' s'],
    ['RMS Total', arcsec(last.rmsTotal)],
    ['RMS RA', arcsec(last.rmsRa)],
    ['RMS Dec', arcsec(last.rmsDec)],
    ['HFR', nf(last.hfr, 2)],
    ['Sterne', nf(last.stars, 0)],
    ['Mittelwert', nf(last.mean, 1)],
    ['Median', nf(last.median, 1)],
    ['Std.-Abw.', nf(last.stdDev, 1)],
    ['MAD', nf(last.mad, 1)],
    ['Min', nf(last.min, 0)],
    ['Max', nf(last.max, 0)],
    ['Temperatur', last.temperature == null ? '–' : nf(last.temperature, 1) + ' °C'],
    ['Himmelsqualität', nf(last.skyQuality, 2)],
    ['Bortle', last.bortle == null ? '–' : String(last.bortle)],
    ['Fokusposition', nf(last.focuserPosition, 0)],
    ['Rotorposition', deg(last.rotatorPosition)],
    ['Rotator mech.', deg(last.rotatorMechPosition)],
  ];

  const rotator: RotatorView | null =
    last.rotatorPosition != null
      ? {
          sky: last.rotatorPosition,
          mech: last.rotatorMechPosition ?? last.rotatorPosition,
          skyLabel: deg(last.rotatorPosition),
          mechLabel: deg(last.rotatorMechPosition),
          aria: `Rotator: Rotorposition ${deg(last.rotatorPosition)}, mechanische Position ${deg(last.rotatorMechPosition)}`,
          skyHit: rowHits.get('Rotorposition') ?? null,
          mechHit: rowHits.get('Rotator mech.') ?? null,
        }
      : null;

  return {
    last,
    headerLast: `Bild #${last.n} um ${hm(last.e)}${last.filter ? ' · Filter ' + filterLabel(last.filter) : ''}`,
    kpis,
    xTicks,
    markers,
    guiding,
    hfr,
    stars,
    focus,
    temp,
    sky,
    stats,
    bortleNow: last.bortle != null ? 'Bortle ' + last.bortle : '–',
    segments,
    filterSums,
    integTotal: dur(integSec),
    currentVals: currentVals.map(([k, v]) => ({ k, v, hit: rowHits.get(k) ?? null })),
    lastBadge: `#${last.n} · ${filterLabel(last.filter)} · ${nf(last.duration, 0)} s · HFR ${nf(last.hfr, 2)}`,
    lastMessage,
    rotator,
    log,
    windowCount: win.length,
  };
}
