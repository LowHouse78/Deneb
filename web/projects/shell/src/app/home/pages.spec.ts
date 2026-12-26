import { TileSize } from '@deneb/core';
import { plugin } from '../test-support';
import { layoutPages } from './pages';

const layout = (...sizes: TileSize[]) => {
  const pages = layoutPages(sizes.map((size, i) => plugin(`${i}`, size)));
  return { ids: pages.map((p) => p.plugins.map((x) => x.id).join('')), placeholder: pages.map((p) => p.placeholder) };
};

describe('layoutPages', () => {
  it('beginnt eine neue Seite, wenn das Raster voll ist', () => {
    expect(layout('Large2x2', 'Wide2x1', 'Wide2x1', 'Wide2x1')).toEqual({ ids: ['012', '3'], placeholder: [false, true] });
  });

  it('bleibt bei einer Seite, solange alles passt', () => {
    expect(layout()).toEqual({ ids: [''], placeholder: [true] });
    expect(layout('Large2x2', 'Wide2x1')).toEqual({ ids: ['01'], placeholder: [true] });
    expect(layout('Large2x2', 'Large2x2')).toEqual({ ids: ['01'], placeholder: [false] });
  });

  it('rechnet mit Plätzen statt mit freien Zellen', () => {
    // 0 11 2 / _ 11 _ : zwei Zellen frei, aber nicht nebeneinander
    expect(layout('Small1x1', 'Large2x2', 'Small1x1')).toEqual({ ids: ['012'], placeholder: [false] });
    expect(layout('Small1x1', 'Large2x2', 'Small1x1', 'Wide2x1')).toEqual({ ids: ['012', '3'], placeholder: [false, true] });
  });

  it('füllt frühere Seiten nicht nachträglich, die Reihenfolge bleibt', () => {
    expect(layout('Large2x2', 'Wide2x1', 'Large2x2', 'Wide2x1').ids).toEqual(['01', '23']);
  });
});
