import {
  GHOST_LIMIT, type GhostPoint, type Challenge,
  MAX_LEVEL_WIDTH, MAX_LEVEL_HEIGHT, TILE_SIZE,
  RANK_ORDER,
  type LevelData,
  type RankGrade,
  type SaveData,
  type StageRecord,
} from '../core/contracts';
import { validateLevel } from '../content/levelValidator';

export const SAVE_STORAGE_KEY = 'chrono_echo_save_v1';

const MAX_CUSTOM_LEVELS = 5;
const FORBIDDEN_KEYS = new Set([
  '__proto__',
  'constructor',
  'prototype',
  'toString',
  'valueOf',
  'hasOwnProperty',
]);
const STAGE_ID_RE = /^[a-zA-Z0-9_-]{1,32}$/;

function isValidRank(value: unknown): value is RankGrade {
  return value === 'S' || value === 'A' || value === 'B' || value === 'C';
}

function isPlainRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

export function recordKey(id: string, challenge: Challenge): string {
  return challenge === 'standard' ? id : challenge + ':' + id;
}

function cleanGhost(raw: unknown): GhostPoint[] | undefined {
  if (!Array.isArray(raw) || !raw.length) return;
  const result: GhostPoint[] = [];
  for (const point of raw.slice(0, GHOST_LIMIT)) {
    if (!isPlainRecord(point) || Object.keys(point).length !== 3) return;
    const { x, y, facing } = point;
    if (typeof x !== 'number' || !Number.isInteger(x) || x < -128 || x > MAX_LEVEL_WIDTH * TILE_SIZE + 128 ||
        typeof y !== 'number' || !Number.isInteger(y) || y < -128 || y > MAX_LEVEL_HEIGHT * TILE_SIZE + 128 ||
        (facing !== 1 && facing !== -1)) return;
    result.push({ x, y, facing });
  }
  return result;
}

function resolveStorage(storage?: Storage): Storage | undefined {
  if (storage !== undefined) return storage;
  try {
    if (typeof window !== 'undefined' && window.localStorage) {
      return window.localStorage;
    }
  } catch {
    return undefined;
  }
  return undefined;
}

export function createDefaultSaveData(): SaveData {
  return {
    version: 1,
    muted: false,
    volume: 0.7,
    stages: {},
    customLevels: [],
  };
}

export function loadSaveData(storage?: Storage): SaveData {
  try {
    const store = resolveStorage(storage);
    if (!store) return createDefaultSaveData();

    const rawText = store.getItem(SAVE_STORAGE_KEY);
    if (!rawText || rawText.trim().length === 0) {
      return createDefaultSaveData();
    }

    const parsed: unknown = JSON.parse(rawText);
    if (!isPlainRecord(parsed) || parsed.version !== 1) {
      return createDefaultSaveData();
    }

    const muted = typeof parsed.muted === 'boolean' ? parsed.muted : false;
    const rawVolume = typeof parsed.volume === 'number' && Number.isFinite(parsed.volume)
      ? parsed.volume
      : 0.7;
    const volume = Math.min(1, Math.max(0, rawVolume));

    const stages: Record<string, StageRecord> = {};
    if (isPlainRecord(parsed.stages)) {
      const keys = Object.getOwnPropertyNames(parsed.stages);
      for (let i = 0; i < keys.length; i++) {
        const key = keys[i];
        if (key === undefined) continue;
        if (FORBIDDEN_KEYS.has(key) || !STAGE_ID_RE.test(key.replace(/^(turbo|glass_cannon):/, ''))) continue;
        const entry = parsed.stages[key];
        if (!isPlainRecord(entry)) continue;

        const bestTimeSec = entry.bestTimeSec;
        const bestRank = entry.bestRank;
        const deathless = entry.deathless;
        const bestParries = entry.bestParries;

        if (
          typeof bestTimeSec !== 'number' ||
          !Number.isFinite(bestTimeSec) ||
          bestTimeSec <= 0
        ) {
          continue;
        }
        if (!isValidRank(bestRank)) continue;
        if (typeof deathless !== 'boolean') continue;
        if (
          typeof bestParries !== 'number' ||
          !Number.isFinite(bestParries) ||
          !Number.isInteger(bestParries) ||
          bestParries < 0
        ) {
          continue;
        }

        const ghost = cleanGhost(entry.ghost);
        stages[key] = {
          ...(ghost && { ghost }),
          bestTimeSec,
          bestRank,
          deathless,
          bestParries,
        };
      }
    }

    const customLevels: LevelData[] = [];
    if (Array.isArray(parsed.customLevels)) {
      for (let i = 0; i < parsed.customLevels.length && customLevels.length < MAX_CUSTOM_LEVELS; i++) {
        const res = validateLevel(parsed.customLevels[i]);
        if (res.ok) {
          customLevels.push(res.value);
        }
      }
    }

    return {
      version: 1,
      muted,
      volume,
      stages,
      customLevels,
    };
  } catch {
    return createDefaultSaveData();
  }
}

export function saveSaveData(data: SaveData, storage?: Storage): boolean {
  try {
    const store = resolveStorage(storage);
    if (!store) return false;
    const stages = Object.fromEntries(Object.entries(data.stages).map(([key, record]) =>
      [key, { ...record, ghost: cleanGhost(record.ghost) }]
    ));
    store.setItem(SAVE_STORAGE_KEY, JSON.stringify({ ...data, stages }));
    return true;
  } catch {
    return false;
  }
}

export function recordStageCompletion(
  data: SaveData,
  stageId: string,
  timeSec: number,
  rank: RankGrade,
  deaths: number,
  parries: number,
  trace?: readonly GhostPoint[],
  challenge: Challenge = 'standard',
): { updated: SaveData; isNewBest: boolean } {
  const safeTime = Number.isFinite(timeSec) && timeSec > 0 ? timeSec : 0.01;
  const safeParries = Number.isFinite(parries) && parries > 0 ? Math.floor(parries) : 0;
  const safeDeathless = deaths === 0;
  const key = recordKey(stageId, challenge);
  const prev = Object.prototype.hasOwnProperty.call(data.stages, key)
    ? data.stages[key]
    : undefined;

  let isNewBest = false;
  let nextRecord: StageRecord;

  if (!prev) {
    isNewBest = true;
    nextRecord = {
      bestTimeSec: safeTime,
      bestRank: rank,
      deathless: safeDeathless,
      bestParries: safeParries,
    };
  } else {
    const faster = safeTime < prev.bestTimeSec;
    const betterRank = RANK_ORDER[rank] > RANK_ORDER[prev.bestRank];
    isNewBest = faster || betterRank;
    nextRecord = {
      bestTimeSec: faster ? safeTime : prev.bestTimeSec,
      bestRank: betterRank ? rank : prev.bestRank,
      deathless: prev.deathless || safeDeathless,
      bestParries: safeParries > prev.bestParries ? safeParries : prev.bestParries,
    };
  }

  const nextStages: Record<string, StageRecord> = { ...data.stages };
  if (!FORBIDDEN_KEYS.has(stageId) && STAGE_ID_RE.test(stageId)) {
    const ghost = cleanGhost(!prev || safeTime < prev.bestTimeSec ? trace : prev.ghost);
    if (ghost) nextRecord.ghost = ghost;
    nextStages[key] = nextRecord;
  }

  return {
    updated: {
      version: 1,
      muted: data.muted,
      volume: data.volume,
      stages: nextStages,
      customLevels: data.customLevels.slice(0, MAX_CUSTOM_LEVELS),
    },
    isNewBest,
  };
}
