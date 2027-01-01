/**
 * Zufällige Reihenfolge der Bilder: Jedes kommt einmal dran, dann wird neu gemischt. Vor jeder Runde fragt sie die Liste neu
 * ab, neue und gelöschte Bilder wirken also ohne Neustart.
 */
export class SlideshowQueue {
  private rest: string[] = [];
  private last?: string;
  /** Anzahl der Bilder in der laufenden Runde. */
  size = 0;

  constructor(
    private readonly load: () => Promise<readonly string[]>,
    private readonly random: () => number = Math.random,
  ) {}

  /** `undefined`: keine Bilder oder die Liste ist gerade nicht abrufbar. */
  async next(): Promise<string | undefined> {
    if (this.rest.length === 0) {
      this.rest = await this.load().then((names) => this.shuffle(names), () => []);
      this.size = this.rest.length;
      if (this.size > 1 && this.rest[0] === this.last) {
        this.rest.push(this.rest.shift()!); // nicht zweimal hintereinander dasselbe
      }
    }
    return (this.last = this.rest.shift());
  }

  private shuffle(names: readonly string[]): string[] {
    const result = [...names];
    for (let i = result.length - 1; i > 0; i--) {
      const j = Math.floor(this.random() * (i + 1));
      [result[i], result[j]] = [result[j], result[i]];
    }
    return result;
  }
}
