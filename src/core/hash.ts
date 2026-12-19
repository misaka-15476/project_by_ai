// Deterministic 32-bit FNV-1a state hashing with float quantization and -0 / non-finite handling.

export const FNV_OFFSET_BASIS = 0x811c9dc5;
export const FNV_PRIME = 0x01000193;

const NON_FINITE_SENTINEL = 0x7f800001;

export function quantizeFloat(v: number): number {
  if (!Number.isFinite(v)) {
    return NON_FINITE_SENTINEL;
  }
  const normalized = v === 0 ? 0 : v;
  const rounded = Math.round(normalized * 1000);
  const cleaned = rounded === 0 ? 0 : rounded;
  return cleaned | 0;
}

export function hashInt(hash: number, value: number): number {
  const v = value | 0;
  let h = hash >>> 0;
  h = Math.imul(h ^ (v & 0xff), FNV_PRIME) >>> 0;
  h = Math.imul(h ^ ((v >>> 8) & 0xff), FNV_PRIME) >>> 0;
  h = Math.imul(h ^ ((v >>> 16) & 0xff), FNV_PRIME) >>> 0;
  h = Math.imul(h ^ ((v >>> 24) & 0xff), FNV_PRIME) >>> 0;
  return h;
}

export function hashFloat(hash: number, value: number): number {
  return hashInt(hash, quantizeFloat(value));
}

export function hashBool(hash: number, value: boolean): number {
  return hashInt(hash, value ? 1 : 0);
}

export function hashString(hash: number, value: string): number {
  let h = hashInt(hash, value.length);
  for (let i = 0; i < value.length; i++) {
    const code = value.charCodeAt(i);
    h = Math.imul(h ^ (code & 0xff), FNV_PRIME) >>> 0;
    h = Math.imul(h ^ ((code >>> 8) & 0xff), FNV_PRIME) >>> 0;
  }
  return h;
}

export function toHexHash(hash: number): string {
  return (hash >>> 0).toString(16).padStart(8, '0');
}

export class Hasher {
  private state: number;

  constructor(seed: number = FNV_OFFSET_BASIS) {
    this.state = seed >>> 0;
  }

  reset(seed: number = FNV_OFFSET_BASIS): this {
    this.state = seed >>> 0;
    return this;
  }

  int(value: number): this {
    this.state = hashInt(this.state, value);
    return this;
  }

  float(value: number): this {
    this.state = hashFloat(this.state, value);
    return this;
  }

  bool(value: boolean): this {
    this.state = hashBool(this.state, value);
    return this;
  }

  string(value: string): this {
    this.state = hashString(this.state, value);
    return this;
  }

  digest(): number {
    return this.state >>> 0;
  }

  hex(): string {
    return toHexHash(this.state);
  }
}
