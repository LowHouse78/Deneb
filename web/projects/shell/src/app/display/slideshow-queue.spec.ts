import { SlideshowQueue } from './slideshow-queue';

async function take(queue: SlideshowQueue, count: number): Promise<(string | undefined)[]> {
  const names: (string | undefined)[] = [];
  for (let i = 0; i < count; i++) {
    names.push(await queue.next());
  }
  return names;
}

describe('SlideshowQueue', () => {
  it('zeigt jedes Bild einmal je Runde und nie zweimal hintereinander dasselbe', async () => {
    const all = ['a', 'b', 'c', 'd'];
    const names = await take(new SlideshowQueue(async () => all), 400);
    for (let round = 0; round < 100; round++) {
      expect(names.slice(round * 4, round * 4 + 4).sort()).toEqual(all);
    }
    expect(names.some((name, i) => i > 0 && name === names[i - 1])).toBe(false);
  });

  it('fragt die Liste vor jeder Runde neu ab', async () => {
    let list = ['a'];
    const queue = new SlideshowQueue(async () => list);
    expect(await take(queue, 2)).toEqual(['a', 'a']);
    list = ['b'];
    expect(await queue.next()).toBe('b');
  });

  it('liefert nichts ohne Bilder oder wenn die Abfrage scheitert', async () => {
    expect(await new SlideshowQueue(async () => []).next()).toBeUndefined();
    expect(await new SlideshowQueue(() => Promise.reject(new Error('weg'))).next()).toBeUndefined();
  });
});
