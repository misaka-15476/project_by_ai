import { describe, expect, it } from 'vitest';
import { TileType, cloneLevelData, type LevelData } from '../src/core/contracts';
import {
  MAX_JSON_DEPTH,
  MAX_LEVEL_JSON_BYTES,
  getSampleCustomLevelJson,
  parseLevelJson,
  validateLevel,
} from '../src/content/levelValidator';
import { BUILTIN_LEVELS, createBlankEditableLevel } from '../src/content/levels';

function makeValidLevel(): LevelData {
  return cloneLevelData(createBlankEditableLevel());
}

describe('levelValidator', () => {
  it('accepts all 5 BUILTIN_LEVELS, createBlankEditableLevel(), and sample custom JSON', () => {
    expect(BUILTIN_LEVELS.length).toBe(5);
    for (const level of BUILTIN_LEVELS) {
      const res = validateLevel(level);
      expect(res.ok, `Expected built-in level "${level.id}" to be valid`).toBe(true);
    }

    const blankRes = validateLevel(createBlankEditableLevel());
    expect(blankRes.ok).toBe(true);

    const sampleRes = parseLevelJson(getSampleCustomLevelJson());
    expect(sampleRes.ok).toBe(true);
  });

  it('rejects raw JSON exceeding MAX_LEVEL_JSON_BYTES (64KB)', () => {
    const oversized = JSON.stringify({
      padding: 'x'.repeat(MAX_LEVEL_JSON_BYTES + 1),
    });
    const res = parseLevelJson(oversized);
    expect(res.ok).toBe(false);
    if (!res.ok) {
      expect(res.error).toContain(String(MAX_LEVEL_JSON_BYTES));
    }
  });

  it('rejects JSON nesting depth greater than MAX_JSON_DEPTH (8)', () => {
    let nested: unknown = 'leaf';
    for (let i = 0; i < MAX_JSON_DEPTH + 2; i++) {
      nested = { child: nested };
    }
    const res = parseLevelJson(JSON.stringify(nested));
    expect(res.ok).toBe(false);
    if (!res.ok) {
      expect(res.error.toLowerCase()).toContain('depth');
    }
  });

  it('rejects prototype pollution payloads without polluting Object.prototype', () => {
    const payloads = [
      '{"__proto__":{"polluted":true}}',
      '{"constructor":{"prototype":{"polluted":true}}}',
      '{"prototype":{"polluted":true}}',
    ];

    for (const payload of payloads) {
      const res = parseLevelJson(payload);
      expect(res.ok).toBe(false);
      expect(({} as Record<string, unknown>).polluted).toBeUndefined();
    }

    const withNestedProto = makeValidLevel() as unknown as Record<string, unknown>;
    Object.defineProperty(withNestedProto, '__proto__', {
      value: { polluted: true },
      enumerable: true,
      configurable: true,
    });
    const objRes = validateLevel(withNestedProto);
    expect(objRes.ok).toBe(false);
    expect(({} as Record<string, unknown>).polluted).toBeUndefined();
  });

  it('rejects XSS and dangerous URL strings in level text fields', () => {
    const dangerousStrings = [
      '<script>alert(1)</script>',
      'javascript:alert(1)',
      'https://evil.test/payload',
      'data:text/html,<svg onload=alert(1)>',
    ];

    for (const bad of dangerousStrings) {
      const level = makeValidLevel();
      level.name = bad;
      const nameRes = validateLevel(level);
      expect(nameRes.ok, `Expected "${bad}" in name to be rejected`).toBe(false);

      const hintLevel = makeValidLevel();
      hintLevel.hints = [{ tx: 3, ty: 3, text: bad }];
      const hintRes = validateLevel(hintLevel);
      expect(hintRes.ok, `Expected "${bad}" in hint text to be rejected`).toBe(false);
    }
  });

  it('rejects out-of-bounds, NaN, Infinity, invalid tile types, mismatched grid length, and orphan gates', () => {
    // Out-of-bounds spawn
    const oobSpawn = makeValidLevel();
    oobSpawn.spawn = { tx: 0, ty: 0 };
    expect(validateLevel(oobSpawn).ok).toBe(false);

    // NaN parTimeSec
    const nanPar = makeValidLevel();
    nanPar.parTimeSec = Number.NaN;
    expect(validateLevel(nanPar).ok).toBe(false);

    // Infinity parTimeSec
    const infPar = makeValidLevel();
    infPar.parTimeSec = Number.POSITIVE_INFINITY;
    expect(validateLevel(infPar).ok).toBe(false);

    // Invalid tile type
    const badTile = makeValidLevel();
    badTile.grid[0] = 99 as unknown as TileType;
    expect(validateLevel(badTile).ok).toBe(false);

    // Mismatched grid length
    const badGridLen = makeValidLevel();
    badGridLen.grid.pop();
    expect(validateLevel(badGridLen).ok).toBe(false);

    // Orphan gate referencing missing plateId
    const orphanGate = makeValidLevel();
    orphanGate.plates = [];
    orphanGate.gates = [
      { id: 'g1', tx: 10, ty: 5, heightTiles: 3, plateId: 'nonexistent-plate' },
    ];
    const orphanRes = validateLevel(orphanGate);
    expect(orphanRes.ok).toBe(false);
    if (!orphanRes.ok) {
      expect(orphanRes.error).toContain('missing plate');
    }
  });

  it('rejects entity count DoS when enemies.length > 32', () => {
    const level = makeValidLevel();
    level.enemies = Array.from({ length: 33 }, (_, i) => ({
      id: `e${i}`,
      kind: 'turret' as const,
      tx: 5 + (i % 15),
      ty: 5 + Math.floor(i / 15),
      facing: -1 as const,
    }));
    const res = validateLevel(level);
    expect(res.ok).toBe(false);
    if (!res.ok) {
      expect(res.error).toContain('32');
    }
  });

  it('reconstructs fresh objects so mutating raw input does not mutate validated output', () => {
    const raw = makeValidLevel();
    raw.plates = [{ id: 'p1', tx: 8, ty: 11, widthTiles: 2 }];
    raw.gates = [{ id: 'g1', tx: 12, ty: 9, heightTiles: 3, plateId: 'p1' }];
    raw.hints = [{ tx: 4, ty: 8, text: 'Original hint' }];

    const res = validateLevel(raw);
    expect(res.ok).toBe(true);
    if (!res.ok) return;

    const validated = res.value;

    raw.name = 'MUTATED';
    raw.grid[0] = TileType.EMPTY;
    raw.spawn.tx = 1;
    raw.plates[0]!.tx = 1;
    raw.gates[0]!.heightTiles = 1;
    raw.hints[0]!.text = 'MUTATED';

    expect(validated.name).not.toBe('MUTATED');
    expect(validated.grid[0]).toBe(TileType.SOLID);
    expect(validated.spawn.tx).toBe(3);
    expect(validated.plates[0]!.tx).toBe(8);
    expect(validated.gates[0]!.heightTiles).toBe(3);
    expect(validated.hints[0]!.text).toBe('Original hint');
  });

  it('rejects checkpoints placed on spikes or solids', () => {
    const onSpike = makeValidLevel();
    const spikeTx = 10;
    const spikeTy = onSpike.height - 3;
    onSpike.grid[spikeTy * onSpike.width + spikeTx] = TileType.SPIKE;
    onSpike.checkpoints = [{ id: 'cp-spike', tx: spikeTx, ty: spikeTy }];
    const spikeRes = validateLevel(onSpike);
    expect(spikeRes.ok).toBe(false);

    const onSolid = makeValidLevel();
    onSolid.grid[spikeTy * onSolid.width + spikeTx] = TileType.SOLID;
    onSolid.checkpoints = [{ id: 'cp-solid', tx: spikeTx, ty: spikeTy }];
    expect(validateLevel(onSolid).ok).toBe(false);
  });

  it('rejects reserved JavaScript property names as level.id or entity IDs', () => {
    for (const badId of ['toString', 'constructor', 'valueOf', 'hasOwnProperty', '__proto__']) {
      const badLevel = makeValidLevel();
      badLevel.id = badId;
      expect(validateLevel(badLevel).ok, `Expected level.id "${badId}" to be rejected`).toBe(false);

      const badCrystal = makeValidLevel();
      badCrystal.crystals = [{ id: badId, tx: 8, ty: 8 }];
      expect(validateLevel(badCrystal).ok, `Expected crystal.id "${badId}" to be rejected`).toBe(false);
    }
  });

  it('rejects stray extra GOAL tiles that do not match level.goal', () => {
    const level = makeValidLevel();
    level.grid[6 * level.width + 6] = TileType.GOAL;
    const res = validateLevel(level);
    expect(res.ok).toBe(false);
    if (!res.ok) {
      expect(res.error.toLowerCase()).toContain('goal');
    }
  });

  it('rejects spawn overlapping goal', () => {
    const level = makeValidLevel();
    level.spawn = { tx: level.goal.tx, ty: level.goal.ty };
    const res = validateLevel(level);
    expect(res.ok).toBe(false);
  });

  it('rejects an inverted gate covering spawn or a checkpoint', () => {
    const onSpawn = makeValidLevel();
    onSpawn.plates = [{ id: 'p1', tx: 8, ty: onSpawn.height - 2, widthTiles: 2 }];
    onSpawn.gates = [
      {
        id: 'g-inv-spawn',
        tx: onSpawn.spawn.tx,
        ty: onSpawn.spawn.ty - 1,
        heightTiles: 2,
        plateId: 'p1',
        inverted: true,
      },
    ];
    const spawnRes = validateLevel(onSpawn);
    expect(spawnRes.ok).toBe(false);
    if (!spawnRes.ok) {
      expect(spawnRes.error.toLowerCase()).toContain('gate');
    }

    const onCheckpoint = makeValidLevel();
    onCheckpoint.plates = [{ id: 'p1', tx: 8, ty: onCheckpoint.height - 2, widthTiles: 2 }];
    onCheckpoint.checkpoints = [{ id: 'cp1', tx: 12, ty: onCheckpoint.height - 2 }];
    onCheckpoint.gates = [
      {
        id: 'g-inv-cp',
        tx: 12,
        ty: onCheckpoint.height - 3,
        heightTiles: 2,
        plateId: 'p1',
        inverted: true,
      },
    ];
    const cpRes = validateLevel(onCheckpoint);
    expect(cpRes.ok).toBe(false);
    if (!cpRes.ok) {
      expect(cpRes.error.toLowerCase()).toContain('gate');
    }
  });

  it('normalizes a missing GOAL tile at (goal.tx, goal.ty) to TileType.GOAL', () => {
    const level = makeValidLevel();
    const goalIdx = level.goal.ty * level.width + level.goal.tx;
    level.grid[goalIdx] = TileType.EMPTY;

    const res = validateLevel(level);
    expect(res.ok).toBe(true);
    if (!res.ok) return;
    expect(res.value.grid[goalIdx]).toBe(TileType.GOAL);
  });
});
