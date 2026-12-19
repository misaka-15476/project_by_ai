// Pre-allocated object pool with O(1) swap-remove release and zero hot-loop allocations.

export class ObjectPool<T> {
  private readonly _capacity: number;
  private readonly resetFn: (item: T) => void;
  private readonly activeList: T[] = [];
  private readonly freeList: T[] = [];
  private readonly indexMap: Map<T, number> = new Map();
  private _peakActive = 0;

  constructor(factory: () => T, reset: (item: T) => void, capacity: number) {
    const cap = Math.max(0, Math.floor(capacity));
    this._capacity = cap;
    this.resetFn = reset;

    const initial: T[] = [];
    for (let i = 0; i < cap; i++) {
      const item = factory();
      initial.push(item);
      this.activeList.push(item);
      this.indexMap.set(item, -1);
    }
    // Keep pre-allocated backing store capacity on activeList while starting empty.
    this.activeList.length = 0;

    // Push in reverse so acquire() pops items in deterministic creation order.
    for (let i = cap - 1; i >= 0; i--) {
      const item = initial[i];
      if (item !== undefined) {
        this.freeList.push(item);
      }
    }
  }

  get capacity(): number {
    return this._capacity;
  }

  get activeCount(): number {
    return this.activeList.length;
  }

  get peakActive(): number {
    return this._peakActive;
  }

  acquire(): T | null {
    const item = this.freeList.pop();
    if (item === undefined) {
      return null;
    }
    this.resetFn(item);
    const idx = this.activeList.length;
    this.activeList.push(item);
    this.indexMap.set(item, idx);
    if (this.activeList.length > this._peakActive) {
      this._peakActive = this.activeList.length;
    }
    return item;
  }

  release(item: T): void {
    const idx = this.indexMap.get(item);
    if (idx === undefined || idx < 0) {
      return;
    }
    const lastIdx = this.activeList.length - 1;
    const lastItem = this.activeList[lastIdx];
    if (idx !== lastIdx && lastItem !== undefined) {
      this.activeList[idx] = lastItem;
      this.indexMap.set(lastItem, idx);
    }
    this.activeList.pop();
    this.indexMap.set(item, -1);
    this.resetFn(item);
    this.freeList.push(item);
  }

  releaseAll(): void {
    for (let i = this.activeList.length - 1; i >= 0; i--) {
      const item = this.activeList[i];
      if (item !== undefined) {
        this.indexMap.set(item, -1);
        this.resetFn(item);
        this.freeList.push(item);
      }
    }
    this.activeList.length = 0;
  }

  /**
   * Iterates over all active items in reverse order so callbacks may safely call release(item).
   */
  forEachActive(cb: (item: T) => void): void {
    for (let i = this.activeList.length - 1; i >= 0; i--) {
      const item = this.activeList[i];
      if (item !== undefined) {
        cb(item);
      }
    }
  }

  getActiveItems(): readonly T[] {
    return this.activeList;
  }

  resetPeak(): void {
    this._peakActive = this.activeList.length;
  }
}
