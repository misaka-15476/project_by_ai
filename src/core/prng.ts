// Deterministic 32-bit PRNG (Mulberry32). Never calls Math.random().

export class Mulberry32 {
  private state: number;

  constructor(seed: number) {
    this.state = seed >>> 0;
  }

  /**
   * Returns a deterministic pseudo-random float in [0, 1).
   */
  next(): number {
    this.state = (this.state + 0x6d2b79f5) | 0;
    let t = Math.imul(this.state ^ (this.state >>> 15), 1 | this.state);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  }

  /**
   * Returns a deterministic float in [min, max).
   */
  range(min: number, max: number): number {
    return min + (max - min) * this.next();
  }

  /**
   * Returns a deterministic integer in [min, maxInclusive].
   */
  int(min: number, maxInclusive: number): number {
    const lo = Math.ceil(Math.min(min, maxInclusive));
    const hi = Math.floor(Math.max(min, maxInclusive));
    if (hi <= lo) {
      return lo;
    }
    return lo + Math.floor(this.next() * (hi - lo + 1));
  }

  getState(): number {
    return this.state >>> 0;
  }

  setState(s: number): void {
    this.state = s >>> 0;
  }

  reset(seed: number): void {
    this.state = seed >>> 0;
  }
}
