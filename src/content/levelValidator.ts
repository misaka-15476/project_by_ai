import {
  MIN_LEVEL_WIDTH,
  MAX_LEVEL_WIDTH,
  MIN_LEVEL_HEIGHT,
  MAX_LEVEL_HEIGHT,
  PLAYER_H,
  PLAYER_W,
  TILE_SIZE,
  TileType,
  type BossDef,
  type CheckpointDef,
  type CrystalDef,
  type EnemyDef,
  type EnemyKind,
  type GateDef,
  type HintDef,
  type LevelData,
  type PlateDef,
  type Rect,
  type Result,
} from '../core/contracts';
import {
  isPointOrRectOnSpike,
  overlapsAnySolid,
  rectOverlap,
  type SolidRect,
} from '../core/physics';

export const MAX_LEVEL_JSON_BYTES = 65536;
export const MAX_JSON_DEPTH = 8;

const MAX_PLATES = 16;
const MAX_GATES = 16;
const MAX_CRYSTALS = 24;
const MAX_CHECKPOINTS = 8;
const MAX_ENEMIES = 32;
const MAX_HINTS = 12;

const FORBIDDEN_KEYS = new Set(['__proto__', 'constructor', 'prototype']);
const RESERVED_ID_NAMES = new Set([
  '__proto__',
  'constructor',
  'prototype',
  'toString',
  'valueOf',
  'hasOwnProperty',
]);
const ENTITY_ID_RE = /^[a-zA-Z0-9_-]{1,24}$/;
const LEVEL_ID_RE = /^[a-zA-Z0-9_-]{1,32}$/;
const CONTROL_CHARS_RE = /[\u0000-\u001F\u007F]/g;
const DANGEROUS_PATTERNS: readonly RegExp[] = [
  /https?:\/\//i,
  /javascript:/i,
  /data:/i,
  /<[^>]*>/,
];

const VALID_ENEMY_KINDS = new Set<string>(['turret', 'shield', 'stalker']);

function utf8ByteLength(text: string): number {
  if (typeof TextEncoder !== 'undefined') {
    return new TextEncoder().encode(text).byteLength;
  }
  let bytes = 0;
  for (let i = 0; i < text.length; i++) {
    const code = text.charCodeAt(i);
    if (code <= 0x7f) bytes += 1;
    else if (code <= 0x7ff) bytes += 2;
    else if (code >= 0xd800 && code <= 0xdbff) {
      bytes += 4;
      i += 1;
    } else bytes += 3;
  }
  return bytes;
}

function isPlainRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function isFiniteInt(value: unknown): value is number {
  return typeof value === 'number' && Number.isFinite(value) && Number.isInteger(value);
}

function scanObjectSafety(value: unknown, depth: number): Result<true> {
  if (depth > MAX_JSON_DEPTH) {
    return { ok: false, error: `JSON nesting depth exceeds maximum (${MAX_JSON_DEPTH}).` };
  }
  if (value === null || typeof value !== 'object') {
    return { ok: true, value: true };
  }
  if (Array.isArray(value)) {
    for (let i = 0; i < value.length; i++) {
      const res = scanObjectSafety(value[i], depth + 1);
      if (!res.ok) return res;
    }
    return { ok: true, value: true };
  }

  const keys = Object.getOwnPropertyNames(value);
  for (let i = 0; i < keys.length; i++) {
    const key = keys[i];
    if (key === undefined) continue;
    if (FORBIDDEN_KEYS.has(key) && Object.prototype.hasOwnProperty.call(value, key)) {
      return { ok: false, error: `Forbidden object key detected: "${key}".` };
    }
    const child = (value as Record<string, unknown>)[key];
    const res = scanObjectSafety(child, depth + 1);
    if (!res.ok) return res;
  }
  return { ok: true, value: true };
}

function validateSafeString(
  raw: unknown,
  fieldName: string,
  maxLen: number,
  allowEmpty = false,
): Result<string> {
  if (typeof raw !== 'string') {
    return { ok: false, error: `"${fieldName}" must be a string.` };
  }
  const cleaned = raw.replace(CONTROL_CHARS_RE, '').trim();
  if (!allowEmpty && cleaned.length === 0) {
    return { ok: false, error: `"${fieldName}" cannot be empty.` };
  }
  if (cleaned.length > maxLen) {
    return { ok: false, error: `"${fieldName}" exceeds max length (${maxLen}).` };
  }
  for (let i = 0; i < DANGEROUS_PATTERNS.length; i++) {
    const pattern = DANGEROUS_PATTERNS[i];
    if (pattern && pattern.test(cleaned)) {
      return { ok: false, error: `"${fieldName}" contains disallowed content.` };
    }
  }
  return { ok: true, value: cleaned };
}

function validateEntityId(raw: unknown, fieldName: string, seen: Set<string>): Result<string> {
  if (typeof raw !== 'string') {
    return { ok: false, error: `"${fieldName}" must be a string.` };
  }
  const trimmed = raw.trim();
  if (!ENTITY_ID_RE.test(trimmed)) {
    return { ok: false, error: `"${fieldName}" must match ${ENTITY_ID_RE.source}.` };
  }
  if (RESERVED_ID_NAMES.has(trimmed)) {
    return { ok: false, error: `"${fieldName}" cannot use reserved identifier "${trimmed}".` };
  }
  if (seen.has(trimmed)) {
    return { ok: false, error: `Duplicate ID "${trimmed}" in ${fieldName}.` };
  }
  seen.add(trimmed);
  return { ok: true, value: trimmed };
}

function playerBoundingBoxAtTile(tx: number, ty: number): Rect {
  return {
    x: tx * TILE_SIZE + (TILE_SIZE - PLAYER_W) * 0.5,
    y: (ty + 1) * TILE_SIZE - PLAYER_H,
    w: PLAYER_W,
    h: PLAYER_H,
  };
}

export function parseLevelJson(jsonText: string): Result<LevelData> {
  if (typeof jsonText !== 'string') {
    return { ok: false, error: 'Level JSON input must be a string.' };
  }
  if (jsonText.length > MAX_LEVEL_JSON_BYTES) {
    return {
      ok: false,
      error: `Level JSON exceeds maximum size of ${MAX_LEVEL_JSON_BYTES} bytes.`,
    };
  }
  if (jsonText.trim().length === 0) {
    return { ok: false, error: 'Level JSON input cannot be empty.' };
  }
  if (utf8ByteLength(jsonText) > MAX_LEVEL_JSON_BYTES) {
    return {
      ok: false,
      error: `Level JSON exceeds maximum size of ${MAX_LEVEL_JSON_BYTES} bytes.`,
    };
  }

  let parsed: unknown;
  try {
    parsed = JSON.parse(jsonText);
  } catch {
    return { ok: false, error: 'Malformed JSON syntax.' };
  }

  const safety = scanObjectSafety(parsed, 0);
  if (!safety.ok) {
    return safety;
  }

  return validateLevelInternal(parsed, true);
}

export function validateLevel(raw: unknown): Result<LevelData> {
  return validateLevelInternal(raw, false);
}

function validateLevelInternal(raw: unknown, skipScan: boolean): Result<LevelData> {
  if (!skipScan) {
    const safety = scanObjectSafety(raw, 0);
    if (!safety.ok) {
      return safety;
    }
  }

  if (!isPlainRecord(raw)) {
    return { ok: false, error: 'Level data must be a JSON object.' };
  }

  if (raw.version !== 1) {
    return { ok: false, error: 'Level version must be 1.' };
  }

  const idRes = validateSafeString(raw.id, 'id', 32);
  if (!idRes.ok) return idRes;
  if (!LEVEL_ID_RE.test(idRes.value)) {
    return { ok: false, error: `"id" must match ${LEVEL_ID_RE.source}.` };
  }
  if (RESERVED_ID_NAMES.has(idRes.value)) {
    return { ok: false, error: `"id" cannot use reserved identifier "${idRes.value}".` };
  }

  const nameRes = validateSafeString(raw.name, 'name', 40);
  if (!nameRes.ok) return nameRes;

  const subtitleRes = validateSafeString(raw.subtitle ?? '', 'subtitle', 64, true);
  if (!subtitleRes.ok) return subtitleRes;

  const width = raw.width;
  const height = raw.height;
  if (!isFiniteInt(width) || width < MIN_LEVEL_WIDTH || width > MAX_LEVEL_WIDTH) {
    return {
      ok: false,
      error: `"width" must be an integer between ${MIN_LEVEL_WIDTH} and ${MAX_LEVEL_WIDTH}.`,
    };
  }
  if (!isFiniteInt(height) || height < MIN_LEVEL_HEIGHT || height > MAX_LEVEL_HEIGHT) {
    return {
      ok: false,
      error: `"height" must be an integer between ${MIN_LEVEL_HEIGHT} and ${MAX_LEVEL_HEIGHT}.`,
    };
  }

  const expectedGridLen = width * height;
  if (!Array.isArray(raw.grid) || raw.grid.length !== expectedGridLen) {
    return {
      ok: false,
      error: `"grid" must be an array of exact length ${expectedGridLen}.`,
    };
  }
  const grid: number[] = new Array<number>(expectedGridLen);
  for (let i = 0; i < expectedGridLen; i++) {
    const cell = raw.grid[i];
    if (!isFiniteInt(cell) || cell < 0 || cell > 4) {
      return { ok: false, error: `Invalid tile value at grid[${i}]. Expected 0..4.` };
    }
    grid[i] = cell;
  }

  const tileAt = (tx: number, ty: number): number => grid[ty * width + tx] ?? TileType.SOLID;

  if (!isPlainRecord(raw.spawn) || !isFiniteInt(raw.spawn.tx) || !isFiniteInt(raw.spawn.ty)) {
    return { ok: false, error: '"spawn" must have integer tx and ty.' };
  }
  const spawnTx = raw.spawn.tx;
  const spawnTy = raw.spawn.ty;
  if (spawnTx < 1 || spawnTx > width - 2 || spawnTy < 1 || spawnTy > height - 2) {
    return { ok: false, error: '"spawn" must be strictly inside level bounds (1..w-2, 1..h-2).' };
  }
  const spawnTile = tileAt(spawnTx, spawnTy);
  if (spawnTile === TileType.SOLID || spawnTile === TileType.SPIKE) {
    return { ok: false, error: '"spawn" cannot be placed on a SOLID or SPIKE tile.' };
  }

  if (!isPlainRecord(raw.goal) || !isFiniteInt(raw.goal.tx) || !isFiniteInt(raw.goal.ty)) {
    return { ok: false, error: '"goal" must have integer tx and ty.' };
  }
  const goalTx = raw.goal.tx;
  const goalTy = raw.goal.ty;
  if (goalTx < 1 || goalTx > width - 2 || goalTy < 1 || goalTy > height - 2) {
    return { ok: false, error: '"goal" must be strictly inside level bounds (1..w-2, 1..h-2).' };
  }
  const goalTile = tileAt(goalTx, goalTy);
  if (goalTile === TileType.SOLID || goalTile === TileType.SPIKE) {
    return { ok: false, error: '"goal" cannot be placed on a SOLID or SPIKE tile.' };
  }

  if (spawnTx === goalTx && spawnTy === goalTy) {
    return { ok: false, error: '"spawn" and "goal" cannot overlap the same tile.' };
  }

  for (let ty = 0; ty < height; ty++) {
    for (let tx = 0; tx < width; tx++) {
      if (tileAt(tx, ty) === TileType.GOAL && (tx !== goalTx || ty !== goalTy)) {
        return {
          ok: false,
          error: `Stray GOAL tile at (${tx}, ${ty}) does not match level.goal (${goalTx}, ${goalTy}).`,
        };
      }
    }
  }

  // Normalize the authoritative goal cell so reconstructed grid and level.goal always agree
  grid[goalTy * width + goalTx] = TileType.GOAL;

  const parTimeSec = raw.parTimeSec;
  if (typeof parTimeSec !== 'number' || !Number.isFinite(parTimeSec) || parTimeSec < 5 || parTimeSec > 600) {
    return { ok: false, error: '"parTimeSec" must be a finite number between 5 and 600.' };
  }

  // Plates
  if (!Array.isArray(raw.plates)) {
    return { ok: false, error: '"plates" must be an array.' };
  }
  if (raw.plates.length > MAX_PLATES) {
    return { ok: false, error: `"plates" exceeds maximum count (${MAX_PLATES}).` };
  }
  const plateIds = new Set<string>();
  const plates: PlateDef[] = [];
  for (let i = 0; i < raw.plates.length; i++) {
    const p = raw.plates[i];
    if (!isPlainRecord(p)) {
      return { ok: false, error: `plates[${i}] must be an object.` };
    }
    const pId = validateEntityId(p.id, `plates[${i}].id`, plateIds);
    if (!pId.ok) return pId;
    if (!isFiniteInt(p.tx) || p.tx < 0 || p.tx >= width) {
      return { ok: false, error: `plates[${i}].tx is out of bounds.` };
    }
    if (!isFiniteInt(p.ty) || p.ty < 0 || p.ty >= height) {
      return { ok: false, error: `plates[${i}].ty is out of bounds.` };
    }
    if (!isFiniteInt(p.widthTiles) || p.widthTiles < 1 || p.widthTiles > 8 || p.tx + p.widthTiles > width) {
      return { ok: false, error: `plates[${i}].widthTiles is invalid or out of bounds.` };
    }
    plates.push({
      id: pId.value,
      tx: p.tx,
      ty: p.ty,
      widthTiles: p.widthTiles,
    });
  }

  // Gates
  if (!Array.isArray(raw.gates)) {
    return { ok: false, error: '"gates" must be an array.' };
  }
  if (raw.gates.length > MAX_GATES) {
    return { ok: false, error: `"gates" exceeds maximum count (${MAX_GATES}).` };
  }
  const gateIds = new Set<string>();
  const gates: GateDef[] = [];
  for (let i = 0; i < raw.gates.length; i++) {
    const g = raw.gates[i];
    if (!isPlainRecord(g)) {
      return { ok: false, error: `gates[${i}] must be an object.` };
    }
    const gId = validateEntityId(g.id, `gates[${i}].id`, gateIds);
    if (!gId.ok) return gId;
    if (!isFiniteInt(g.tx) || g.tx < 0 || g.tx >= width) {
      return { ok: false, error: `gates[${i}].tx is out of bounds.` };
    }
    if (!isFiniteInt(g.ty) || g.ty < 0 || g.ty >= height) {
      return { ok: false, error: `gates[${i}].ty is out of bounds.` };
    }
    if (!isFiniteInt(g.heightTiles) || g.heightTiles < 1 || g.heightTiles > 10 || g.ty + g.heightTiles > height) {
      return { ok: false, error: `gates[${i}].heightTiles is invalid or out of bounds.` };
    }
    if (typeof g.plateId !== 'string' || !plateIds.has(g.plateId)) {
      return { ok: false, error: `gates[${i}].plateId references a missing plate.` };
    }
    if (g.inverted !== undefined && typeof g.inverted !== 'boolean') {
      return { ok: false, error: `gates[${i}].inverted must be a boolean.` };
    }
    const gateDef: GateDef = {
      id: gId.value,
      tx: g.tx,
      ty: g.ty,
      heightTiles: g.heightTiles,
      plateId: g.plateId,
    };
    if (g.inverted !== undefined) {
      gateDef.inverted = g.inverted;
    }
    gates.push(gateDef);
  }

  // Crystals
  if (!Array.isArray(raw.crystals)) {
    return { ok: false, error: '"crystals" must be an array.' };
  }
  if (raw.crystals.length > MAX_CRYSTALS) {
    return { ok: false, error: `"crystals" exceeds maximum count (${MAX_CRYSTALS}).` };
  }
  const crystalIds = new Set<string>();
  const crystals: CrystalDef[] = [];
  for (let i = 0; i < raw.crystals.length; i++) {
    const c = raw.crystals[i];
    if (!isPlainRecord(c)) {
      return { ok: false, error: `crystals[${i}] must be an object.` };
    }
    const cId = validateEntityId(c.id, `crystals[${i}].id`, crystalIds);
    if (!cId.ok) return cId;
    if (!isFiniteInt(c.tx) || c.tx < 0 || c.tx >= width) {
      return { ok: false, error: `crystals[${i}].tx is out of bounds.` };
    }
    if (!isFiniteInt(c.ty) || c.ty < 0 || c.ty >= height) {
      return { ok: false, error: `crystals[${i}].ty is out of bounds.` };
    }
    crystals.push({
      id: cId.value,
      tx: c.tx,
      ty: c.ty,
    });
  }

  // Checkpoints
  if (!Array.isArray(raw.checkpoints)) {
    return { ok: false, error: '"checkpoints" must be an array.' };
  }
  if (raw.checkpoints.length > MAX_CHECKPOINTS) {
    return { ok: false, error: `"checkpoints" exceeds maximum count (${MAX_CHECKPOINTS}).` };
  }
  const checkpointIds = new Set<string>();
  const checkpoints: CheckpointDef[] = [];
  for (let i = 0; i < raw.checkpoints.length; i++) {
    const cp = raw.checkpoints[i];
    if (!isPlainRecord(cp)) {
      return { ok: false, error: `checkpoints[${i}] must be an object.` };
    }
    const cpId = validateEntityId(cp.id, `checkpoints[${i}].id`, checkpointIds);
    if (!cpId.ok) return cpId;
    if (!isFiniteInt(cp.tx) || cp.tx < 0 || cp.tx >= width) {
      return { ok: false, error: `checkpoints[${i}].tx is out of bounds.` };
    }
    if (!isFiniteInt(cp.ty) || cp.ty < 0 || cp.ty >= height) {
      return { ok: false, error: `checkpoints[${i}].ty is out of bounds.` };
    }
    checkpoints.push({
      id: cpId.value,
      tx: cp.tx,
      ty: cp.ty,
    });
  }

  // Enemies
  if (!Array.isArray(raw.enemies)) {
    return { ok: false, error: '"enemies" must be an array.' };
  }
  if (raw.enemies.length > MAX_ENEMIES) {
    return { ok: false, error: `"enemies" exceeds maximum count (${MAX_ENEMIES}).` };
  }
  const enemyIds = new Set<string>();
  const enemies: EnemyDef[] = [];
  for (let i = 0; i < raw.enemies.length; i++) {
    const e = raw.enemies[i];
    if (!isPlainRecord(e)) {
      return { ok: false, error: `enemies[${i}] must be an object.` };
    }
    const eId = validateEntityId(e.id, `enemies[${i}].id`, enemyIds);
    if (!eId.ok) return eId;
    if (typeof e.kind !== 'string' || !VALID_ENEMY_KINDS.has(e.kind)) {
      return { ok: false, error: `enemies[${i}].kind must be turret, shield, or stalker.` };
    }
    if (!isFiniteInt(e.tx) || e.tx < 0 || e.tx >= width) {
      return { ok: false, error: `enemies[${i}].tx is out of bounds.` };
    }
    if (!isFiniteInt(e.ty) || e.ty < 0 || e.ty >= height) {
      return { ok: false, error: `enemies[${i}].ty is out of bounds.` };
    }
    const enemyDef: EnemyDef = {
      id: eId.value,
      kind: e.kind as EnemyKind,
      tx: e.tx,
      ty: e.ty,
    };
    if (e.patrolRange !== undefined) {
      if (typeof e.patrolRange !== 'number' || !Number.isFinite(e.patrolRange) || e.patrolRange < 0 || e.patrolRange > width) {
        return { ok: false, error: `enemies[${i}].patrolRange is invalid.` };
      }
      enemyDef.patrolRange = e.patrolRange;
    }
    if (e.facing !== undefined) {
      if (e.facing !== -1 && e.facing !== 1) {
        return { ok: false, error: `enemies[${i}].facing must be -1 or 1.` };
      }
      enemyDef.facing = e.facing;
    }
    enemies.push(enemyDef);
  }

  // Boss
  let boss: BossDef | null = null;
  if (raw.boss !== null && raw.boss !== undefined) {
    if (!isPlainRecord(raw.boss)) {
      return { ok: false, error: '"boss" must be null or an object.' };
    }
    const b = raw.boss;
    const bossIds = new Set<string>();
    const bId = validateEntityId(b.id, 'boss.id', bossIds);
    if (!bId.ok) return bId;
    if (!isFiniteInt(b.tx) || b.tx < 1 || b.tx > width - 2) {
      return { ok: false, error: 'boss.tx is out of bounds.' };
    }
    if (!isFiniteInt(b.ty) || b.ty < 1 || b.ty > height - 2) {
      return { ok: false, error: 'boss.ty is out of bounds.' };
    }
    if (
      !isFiniteInt(b.arenaLeftTx) ||
      !isFiniteInt(b.arenaRightTx) ||
      b.arenaLeftTx < 1 ||
      b.arenaLeftTx >= b.arenaRightTx ||
      b.arenaRightTx > width - 2
    ) {
      return { ok: false, error: 'boss arena bounds must satisfy 1 <= arenaLeftTx < arenaRightTx <= width - 2.' };
    }
    boss = {
      id: bId.value,
      tx: b.tx,
      ty: b.ty,
      arenaLeftTx: b.arenaLeftTx,
      arenaRightTx: b.arenaRightTx,
    };
  }

  // Hints
  if (!Array.isArray(raw.hints)) {
    return { ok: false, error: '"hints" must be an array.' };
  }
  if (raw.hints.length > MAX_HINTS) {
    return { ok: false, error: `"hints" exceeds maximum count (${MAX_HINTS}).` };
  }
  const hints: HintDef[] = [];
  for (let i = 0; i < raw.hints.length; i++) {
    const h = raw.hints[i];
    if (!isPlainRecord(h)) {
      return { ok: false, error: `hints[${i}] must be an object.` };
    }
    if (!isFiniteInt(h.tx) || h.tx < 0 || h.tx >= width) {
      return { ok: false, error: `hints[${i}].tx is out of bounds.` };
    }
    if (!isFiniteInt(h.ty) || h.ty < 0 || h.ty >= height) {
      return { ok: false, error: `hints[${i}].ty is out of bounds.` };
    }
    const textRes = validateSafeString(h.text, `hints[${i}].text`, 80);
    if (!textRes.ok) return textRes;
    hints.push({
      tx: h.tx,
      ty: h.ty,
      text: textRes.value,
    });
  }

  const reconstructed: LevelData = {
    version: 1,
    id: idRes.value,
    name: nameRes.value,
    subtitle: subtitleRes.value,
    width,
    height,
    grid,
    spawn: { tx: spawnTx, ty: spawnTy },
    goal: { tx: goalTx, ty: goalTy },
    plates,
    gates,
    crystals,
    checkpoints,
    enemies,
    boss,
    hints,
    parTimeSec,
  };

  // Validate full player bounding box safety for spawn and all checkpoints against ALL gates
  // (including inverted gates, which start open but can close during gameplay).
  const allGateSolids: SolidRect[] = [];
  for (let i = 0; i < gates.length; i++) {
    const g = gates[i];
    if (!g) continue;
    allGateSolids.push({
      x: g.tx * TILE_SIZE,
      y: g.ty * TILE_SIZE,
      w: TILE_SIZE,
      h: g.heightTiles * TILE_SIZE,
    });
  }

  const spawnRect = playerBoundingBoxAtTile(spawnTx, spawnTy);
  const goalRect: Rect = {
    x: goalTx * TILE_SIZE,
    y: goalTy * TILE_SIZE,
    w: TILE_SIZE,
    h: TILE_SIZE,
  };
  if (rectOverlap(spawnRect, goalRect)) {
    return { ok: false, error: '"spawn" player bounds cannot overlap "goal".' };
  }
  if (
    overlapsAnySolid(
      reconstructed,
      allGateSolids,
      spawnRect.x,
      spawnRect.y,
      spawnRect.w,
      spawnRect.h,
    ) ||
    isPointOrRectOnSpike(reconstructed, spawnRect)
  ) {
    return {
      ok: false,
      error: '"spawn" player bounding box overlaps SOLID, SPIKE, or a gate.',
    };
  }

  for (let i = 0; i < checkpoints.length; i++) {
    const cp = checkpoints[i];
    if (!cp) continue;
    const cpRect = playerBoundingBoxAtTile(cp.tx, cp.ty);
    if (
      overlapsAnySolid(
        reconstructed,
        allGateSolids,
        cpRect.x,
        cpRect.y,
        cpRect.w,
        cpRect.h,
      ) ||
      isPointOrRectOnSpike(reconstructed, cpRect)
    ) {
      return {
        ok: false,
        error: `checkpoints[${i}] player bounding box overlaps SOLID, SPIKE, or a gate.`,
      };
    }
  }

  return { ok: true, value: reconstructed };
}

export function getSampleCustomLevelJson(): string {
  const width = 26;
  const height = 14;
  const rows: string[] = [
    '##########################',
    '#                        #',
    '#                        #',
    '#                        #',
    '#                        #',
    '#                        #',
    '#                    === #',
    '#                        #',
    '#            ====      G #',
    '#         #       #  #####',
    '#         #       #  #####',
    '#    ^^   #       #  #####',
    '##########################',
    '##########################',
  ];
  const grid: number[] = [];
  for (let y = 0; y < height; y++) {
    const row = rows[y] ?? '';
    for (let x = 0; x < width; x++) {
      const ch = row[x] ?? ' ';
      if (ch === '#') grid.push(TileType.SOLID);
      else if (ch === '^') grid.push(TileType.SPIKE);
      else if (ch === '=') grid.push(TileType.ONEWAY);
      else if (ch === 'G') grid.push(TileType.GOAL);
      else grid.push(TileType.EMPTY);
    }
  }

  const sample: LevelData = {
    version: 1,
    id: 'custom-sample-1',
    name: '残影试炼 · Sample',
    subtitle: 'Custom Echo Showcase',
    width,
    height,
    grid,
    spawn: { tx: 2, ty: 11 },
    goal: { tx: 23, ty: 8 },
    plates: [{ id: 'p1', tx: 13, ty: 11, widthTiles: 2 }],
    gates: [{ id: 'g1', tx: 19, ty: 9, heightTiles: 3, plateId: 'p1' }],
    crystals: [{ id: 'c1', tx: 10, ty: 7 }],
    checkpoints: [],
    enemies: [{ id: 't1', kind: 'turret', tx: 21, ty: 5, facing: -1 }],
    boss: null,
    hints: [{ tx: 3, ty: 9, text: 'E 录制残影踩压机关 · 冲刺夺晶' }],
    parTimeSec: 20,
  };

  return JSON.stringify(sample, null, 2);
}
