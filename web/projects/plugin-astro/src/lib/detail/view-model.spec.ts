import detailJson from '../../../../../../docs/api/astro-detail.json';
import { AstroDetailData } from '../models';
import { ViewInput, buildView, conditionText } from './view-model';

const sample = detailJson as unknown as AstroDetailData;

function input(patch: Partial<ViewInput> = {}): ViewInput {
  return {
    frames: sample.frames,
    messages: sample.messages,
    compare: null,
    target: 'M 33',
    range: 'all',
    hfrMax: 3.0,
    rmsMax: 1.0,
    starsMin: 600,
    channels: { pushover: true, ntfy: true, email: true },
    markers: true,
    ...patch,
  };
}

describe('buildView', () => {
  it('berechnet Kennzahlen der ganzen Session (Beispiel aus docs/api)', () => {
    const v = buildView(input())!;

    expect(v.headerLast).toBe('Bild #100 um 23:30 · Filter G');
    expect(v.kpis.map((k) => `${k.label}: ${k.value} ${k.unit} – ${k.status}`)).toEqual([
      'HFR: 2,37 px – OK',
      'RMS Total: 0,59 ″ – OK',
      'Sterne: 982  – OK',
      'Himmelsqualität: 20,81 mag/″² – OK',
      'Temperatur: 4,5 °C – OK',
      'Integration: 3:20 h – Gesamt',
    ]);
    expect(v.kpis[1].note).toBe('+0,05 ggü. Median · 5× außerhalb');
    expect(v.kpis[1].hit).toBe('StarMessage #1 · RMS Total > 1,00″ (1,39″) · 21:00');
    expect(v.kpis[3].note).toBe('Bortle 4 · +0,05 ggü. Median');
    expect(v.kpis[4].note).toBe('−3,8 °C seit Beginn');
    expect(v.kpis[5].note).toBe('100 Bilder im Zeitraum');
    expect(v.windowCount).toBe(100);
    expect(v.integTotal).toBe('3 h 20 min');
    expect(v.xTicks.map((t) => t.label)).toEqual(['20:00', '20:30', '21:00', '21:30', '22:00', '22:30', '23:00']);
  });

  it('zeigt gesendete StarMessages und wo ihre Bedingungen erfüllt waren', () => {
    const v = buildView(input())!;

    expect(v.markers.map((m) => m.n)).toEqual([1, 2, 3]);
    expect(v.log.map((e) => `#${e.n} ${e.time} ${e.title} [${e.channels.join(', ')}]`)).toEqual([
      '#3 22:41 Routine-StarMessage [ntfy]',
      '#2 21:07 Routine-StarMessage [ntfy]',
      '#1 21:00 RMS Total über 1,00″ [Pushover]',
    ]);
    expect(v.log[2].conditions).toEqual(['RMS Total > 1,00″ · gemessen 1,39″ · 3× in Folge']);
    // auslösendes Bild und die zwei davor, die zu „3× in Folge“ zählten
    expect(v.guiding.points.length).toBe(3);
    expect(v.guiding.points.filter((p) => p.primary).length).toBe(1);
    expect(v.guiding.threshold?.label).toBe('Grenze 1,00″');
    expect(v.lastMessage).toMatchObject({ n: 3, isCondition: false, when: 'Gesendet bei Bild #80 (22:41)' });
  });

  it('blendet StarMessages ausgeblendeter Kanäle aus', () => {
    const v = buildView(input({ channels: { pushover: false, ntfy: true, email: true } }))!;

    expect(v.log.map((e) => e.n)).toEqual([3, 2]);
    expect(v.markers.length).toBe(2);
    expect(v.guiding.points.length).toBe(0);
    expect(v.kpis[1].hit).toBeNull();
  });

  it('ohne Markierungen gibt es keine Bedingungspunkte', () => {
    const v = buildView(input({ markers: false }))!;

    expect(v.guiding.points.length).toBe(0);
    expect(v.kpis[1].marks.length).toBe(0);
  });

  it('zeigt im Zeitraum „1 h“ nur die letzte Stunde', () => {
    const v = buildView(input({ range: '1h' }))!;

    expect(v.windowCount).toBeGreaterThan(20);
    expect(v.windowCount).toBeLessThan(30);
    expect(v.kpis[5].note).toBe(`${v.windowCount} Bilder im Zeitraum`);
    expect(v.markers.map((m) => m.n)).toEqual([3]);
    expect(v.xTicks.map((t) => t.label)).toEqual(['22:45', '23:00', '23:15']);
  });

  it('fasst Filter und Integration zusammen', () => {
    const v = buildView(input())!;

    expect(v.filterSums.map((f) => `${f.name}: ${f.label}`)).toEqual([
      'Luminanz: 2 h 00 min · 60 Bilder',
      'Rot: 1 h 00 min · 30 Bilder',
      'Grün: 20 min · 10 Bilder',
    ]);
    expect(v.segments.map((s) => s.label)).toEqual(['L', 'R', 'G']);
  });

  it('zeigt die Werte des letzten Bildes und den Rotator', () => {
    const v = buildView(input())!;
    const value = (k: string) => v.currentVals.find((c) => c.k === k)?.v;

    expect(value('Zeitpunkt')).toBe('23:30:00');
    expect(value('Ziel')).toBe('M 33');
    expect(value('RMS Total')).toBe('0,59″');
    expect(value('Max')).toBe('65.535');
    expect(v.lastBadge).toBe('#100 · G · 120 s · HFR 2,37');
    expect(v.rotator).toMatchObject({ skyLabel: '87,8°', mechLabel: '92,5°' });
  });

  it('legt die vorige Session gestrichelt darunter', () => {
    const v = buildView(input({ compare: sample.compareFrames }))!;

    expect(v.guiding.series.length).toBe(4);
    expect(v.guiding.series[0].dashed).toBe(true);
    expect(v.hfr.series[0].dashed).toBe(true);
  });

  it('liefert ohne Bilder nichts', () => {
    expect(buildView(input({ frames: [] }))).toBeNull();
  });

  it('beschreibt Bedingungen auf Deutsch', () => {
    expect(conditionText({ parameter: 'Stars', operator: '<', value: '600', actual: '512', consecutiveCount: 2 })).toBe(
      'Sterne < 600',
    );
    expect(conditionText({ parameter: 'HFR', operator: '>', value: '3.0', actual: null, consecutiveCount: 1 })).toBe(
      'HFR > 3,00',
    );
    expect(conditionText({ parameter: 'Neu', operator: '>', value: '1.5', actual: null, consecutiveCount: 1 })).toBe(
      'Neu > 1.5',
    );
  });
});
