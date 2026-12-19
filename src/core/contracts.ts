// Core frozen contracts, constants, and shared types for CHRONO-ECHO // 时序回响.

export const TILE_SIZE = 32;
export const FIXED_DT = 1 / 120;
export const FIXED_STEP_EPS = 1e-9;
export const MAX_FRAME_DT = 0.05;
export const MAX_SUBSTEPS = 6;
export const ECHO_MAX_FRAMES = 360;

export const PLAYER_W = 20;
export const PLAYER_H = 30;
export const ECHO_W = 20;
export const ECHO_H = 30;

export const COYOTE_TICKS = 12;
export const JUMP_BUFFER_TICKS = 14;
export const HITSTOP_PARRY_TICKS = 6;
export const HITSTOP_KILL_TICKS = 4;

export const MAX_LEVEL_WIDTH = 120;
export const MIN_LEVEL_WIDTH = 20;
export const MAX_LEVEL_HEIGHT = 40;
export const MIN_LEVEL_HEIGHT = 12;

export const DEFAULT_SEED = 0xc4e0_2026;

export const TileType = {
  EMPTY: 0,
  SOLID: 1,
  SPIKE: 2,
  ONEWAY: 3,
  GOAL: 4,
} as const;

export type TileType = (typeof TileType)[keyof typeof TileType];

export type Result<T> = { ok: true; value: T } | { ok: false; error: string };

export interface Vec2 {
  readonly x: number;
  readonly y: number;
}

export interface Rect {
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
}

export interface InputFrame {
  tick: number;
  moveX: number;
  moveY: number;
  jumpHeld: boolean;
  jumpPressed: boolean;
  dashPressed: boolean;
  slashPressed: boolean;
  echoPressed: boolean;
  aimX: number;
  aimY: number;
}

// ---------------------------------------------------------------------------
// Level Data Types
// ---------------------------------------------------------------------------

export interface PlateDef {
  id: string;
  tx: number;
  ty: number;
  widthTiles: number;
}

export interface GateDef {
  id: string;
  tx: number;
  ty: number;
  heightTiles: number;
  plateId: string;
  inverted?: boolean;
}

export interface CrystalDef {
  id: string;
  tx: number;
  ty: number;
}

export interface CheckpointDef {
  id: string;
  tx: number;
  ty: number;
}

export type EnemyKind = 'turret' | 'shield' | 'stalker';

export interface EnemyDef {
  id: string;
  kind: EnemyKind;
  tx: number;
  ty: number;
  patrolRange?: number;
  facing?: -1 | 1;
}

export interface BossDef {
  id: string;
  tx: number;
  ty: number;
  arenaLeftTx: number;
  arenaRightTx: number;
}

export interface HintDef {
  tx: number;
  ty: number;
  text: string;
}

export interface LevelData {
  version: 1;
  id: string;
  name: string;
  subtitle: string;
  width: number;
  height: number;
  grid: number[];
  spawn: { tx: number; ty: number };
  goal: { tx: number; ty: number };
  plates: PlateDef[];
  gates: GateDef[];
  crystals: CrystalDef[];
  checkpoints: CheckpointDef[];
  enemies: EnemyDef[];
  boss: BossDef | null;
  hints: HintDef[];
  parTimeSec: number;
}

// ---------------------------------------------------------------------------
// Readonly View / Snapshot Types (Renderer & UI)
// ---------------------------------------------------------------------------

export type PlayerAnimState =
  | 'idle'
  | 'run'
  | 'jump'
  | 'fall'
  | 'wall'
  | 'dash'
  | 'slash'
  | 'dead';

export type EchoState = 'idle' | 'recording' | 'active';

export interface PlayerView {
  readonly x: number;
  readonly y: number;
  readonly prevX: number;
  readonly prevY: number;
  readonly vx: number;
  readonly vy: number;
  readonly w: number;
  readonly h: number;
  readonly facing: -1 | 1;
  readonly anim: PlayerAnimState;
  readonly hp: number;
  readonly maxHp: number;
  readonly grounded: boolean;
  readonly onWall: -1 | 0 | 1;
  readonly dashReady: boolean;
  readonly dashing: boolean;
  readonly dashDirX: number;
  readonly dashDirY: number;
  readonly slashTimer: number;
  readonly slashDirX: number;
  readonly slashDirY: number;
  readonly slashAngle: number;
  readonly invulnTimer: number;
  readonly alive: boolean;
  readonly echoState: EchoState;
  readonly echoRecordTicks: number;
  readonly echoMaxTicks: number;
  readonly coyoteTicks: number;
  readonly jumpBufferTicks: number;
  readonly squashX: number;
  readonly squashY: number;
}

export interface EchoView {
  readonly active: boolean;
  readonly x: number;
  readonly y: number;
  readonly prevX: number;
  readonly prevY: number;
  readonly vx: number;
  readonly vy: number;
  readonly w: number;
  readonly h: number;
  readonly facing: -1 | 1;
  readonly anim: PlayerAnimState;
  readonly slashActive: boolean;
  readonly slashDirX: number;
  readonly slashDirY: number;
  readonly progress: number;
  readonly recordingPath: ReadonlyArray<{ readonly x: number; readonly y: number }>;
}

export interface EnemyView {
  readonly id: string;
  readonly kind: EnemyKind;
  readonly x: number;
  readonly y: number;
  readonly prevX: number;
  readonly prevY: number;
  readonly vx: number;
  readonly vy: number;
  readonly w: number;
  readonly h: number;
  readonly facing: -1 | 1;
  readonly hp: number;
  readonly maxHp: number;
  readonly state: string;
  readonly telegraph: number;
  readonly shieldActive: boolean;
  readonly stunned: boolean;
  readonly alive: boolean;
  readonly hitFlash: number;
}

export interface BossView {
  readonly active: boolean;
  readonly id: string;
  readonly name: string;
  readonly x: number;
  readonly y: number;
  readonly prevX: number;
  readonly prevY: number;
  readonly vx: number;
  readonly vy: number;
  readonly w: number;
  readonly h: number;
  readonly facing: -1 | 1;
  readonly hp: number;
  readonly maxHp: number;
  readonly phase: 1 | 2;
  readonly state: string;
  readonly telegraph: number;
  readonly shieldActive: boolean;
  readonly staggerTimer: number;
  readonly hitFlash: number;
  readonly lanceAngle: number;
  readonly alive: boolean;
}

export interface BulletView {
  readonly id: number;
  readonly x: number;
  readonly y: number;
  readonly prevX: number;
  readonly prevY: number;
  readonly vx: number;
  readonly vy: number;
  readonly radius: number;
  readonly owner: 'enemy' | 'player' | 'echo';
  readonly parried: boolean;
  readonly active: boolean;
}

export interface PlateView {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
  readonly pressed: boolean;
}

export interface GateView {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
  readonly plateId: string;
  readonly open: boolean;
  readonly openAmount: number;
}

export interface CrystalView {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  readonly active: boolean;
  readonly respawnRatio: number;
}

export interface CheckpointView {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  readonly activated: boolean;
}

export interface RayDebug {
  readonly x1: number;
  readonly y1: number;
  readonly x2: number;
  readonly y2: number;
  readonly hit: boolean;
  readonly label: string;
}

export type RankGrade = 'S' | 'A' | 'B' | 'C';

export const RANK_ORDER: Readonly<Record<RankGrade, number>> = {
  S: 4,
  A: 3,
  B: 2,
  C: 1,
} as const;

export type GameMode = 'title' | 'playing' | 'paused' | 'victory' | 'editor';

export const challenges = { standard: '标准模式', glass_cannon: '一刀修罗', turbo: '超频速通' } as const;
export type Challenge = keyof typeof challenges;
export type GhostPoint = { x: number; y: number; facing: -1 | 1 };
export const GHOST_LIMIT = 600;
export const GHOST_INTERVAL = 12;

export interface WorldView {
  readonly challenge: Challenge;
  readonly stylePoints: number;
  readonly styleCombo: number;
  readonly styleDecayTicks: number;
  readonly peakStyleCombo: number;
  readonly dynamicStyleRank: RankGrade | 'D' | 'SS';
  readonly level: LevelData;
  readonly tick: number;
  readonly elapsedSec: number;
  readonly mode: GameMode;
  readonly hitstopTicks: number;
  readonly slowMoTimer: number;
  readonly deathCount: number;
  readonly parryCount: number;
  readonly echoBounceCount: number;
  readonly enemiesKilled: number;
  readonly player: PlayerView;
  readonly echo: EchoView;
  readonly enemies: readonly EnemyView[];
  readonly boss: BossView | null;
  readonly bullets: readonly BulletView[];
  readonly plates: readonly PlateView[];
  readonly gates: readonly GateView[];
  readonly crystals: readonly CrystalView[];
  readonly checkpoints: readonly CheckpointView[];
  readonly rays: readonly RayDebug[];
  readonly stateHash: number;
  readonly bulletPoolActive: number;
  readonly bulletPoolPeak: number;
  readonly bulletPoolCap: number;
  readonly cleared: boolean;
  readonly rank: RankGrade;
  readonly spawnWorld: Vec2;
  readonly goalWorld: Vec2;
}

// ---------------------------------------------------------------------------
// Simulation Events (Sim -> Audio / VFX / Telemetry)
// ---------------------------------------------------------------------------

export type GameEvent =
  | { readonly type: 'jump'; readonly x: number; readonly y: number }
  | { readonly type: 'land'; readonly x: number; readonly y: number; readonly intensity?: number }
  | { readonly type: 'wall_jump'; readonly x: number; readonly y: number; readonly wallDir?: -1 | 1 }
  | { readonly type: 'dash'; readonly x: number; readonly y: number; readonly dirX?: number; readonly dirY?: number }
  | {
      readonly type: 'slash';
      readonly x: number;
      readonly y: number;
      readonly dirX?: number;
      readonly dirY?: number;
      readonly fromEcho?: boolean;
    }
  | { readonly type: 'parry'; readonly x: number; readonly y: number; readonly intensity?: number }
  | { readonly type: 'echo_record_start'; readonly x: number; readonly y: number }
  | { readonly type: 'echo_spawn'; readonly x: number; readonly y: number; readonly frames?: number }
  | { readonly type: 'echo_clear'; readonly x: number; readonly y: number }
  | { readonly type: 'echo_bounce'; readonly x: number; readonly y: number }
  | {
      readonly type: 'plate_toggle';
      readonly x: number;
      readonly y: number;
      readonly id?: string;
      readonly pressed?: boolean;
    }
  | { readonly type: 'crystal_pickup'; readonly x: number; readonly y: number; readonly id?: string }
  | {
      readonly type: 'enemy_hit';
      readonly x: number;
      readonly y: number;
      readonly id?: string;
      readonly intensity?: number;
    }
  | {
      readonly type: 'enemy_die';
      readonly x: number;
      readonly y: number;
      readonly id?: string;
      readonly kind?: EnemyKind;
    }
  | { readonly type: 'shield_block'; readonly x: number; readonly y: number; readonly id?: string }
  | { readonly type: 'shield_break'; readonly x: number; readonly y: number; readonly id?: string }
  | { readonly type: 'boss_phase2'; readonly x: number; readonly y: number }
  | { readonly type: 'boss_stagger'; readonly x: number; readonly y: number }
  | { readonly type: 'boss_die'; readonly x: number; readonly y: number }
  | { readonly type: 'player_hit'; readonly x: number; readonly y: number; readonly intensity?: number }
  | { readonly type: 'player_die'; readonly x: number; readonly y: number }
  | {
      readonly type: 'stage_clear';
      readonly x: number;
      readonly y: number;
      readonly rank?: RankGrade;
      readonly elapsedSec?: number;
    }
  | { readonly type: 'checkpoint'; readonly x: number; readonly y: number; readonly id?: string }
  | {
      readonly type: 'bullet_fire';
      readonly x: number;
      readonly y: number;
      readonly owner?: 'enemy' | 'player' | 'echo';
    };

// ---------------------------------------------------------------------------
// Editor, Telemetry, Replay, Determinism & Persistence
// ---------------------------------------------------------------------------

export type EditorTool =
  | 'solid'
  | 'oneway'
  | 'spike'
  | 'erase'
  | 'plate'
  | 'gate'
  | 'crystal'
  | 'turret'
  | 'shield'
  | 'stalker'
  | 'spawn'
  | 'goal';

export type EditorCommand =
  | { type: 'set_tile'; tx: number; ty: number; tile: TileType }
  | {
      type: 'place_entity';
      tool: Exclude<EditorTool, 'solid' | 'oneway' | 'spike' | 'erase'>;
      tx: number;
      ty: number;
    }
  | { type: 'erase_at'; tx: number; ty: number }
  | { type: 'load_level'; level: LevelData }
  | { type: 'reset_level' };

export interface TelemetrySnapshot {
  fps: number;
  frameP50Ms: number;
  frameP99Ms: number;
  fixedStepsLastFrame: number;
  tick: number;
  stateHash: number;
  bulletPoolActive: number;
  bulletPoolPeak: number;
  bulletPoolCap: number;
  particlePoolActive: number;
  particlePoolPeak: number;
  particlePoolCap: number;
  entityCount: number;
  echoState: EchoState;
  echoFrames: number;
}

export interface ReplayData {
  challenge?: Challenge;
  levelId: string;
  seed: number;
  ticks: number;
  inputs: InputFrame[];
  finalHash: number;
  truncated?: boolean;
}

export interface DeterminismReport {
  passed: boolean;
  levelId: string;
  ticksVerified: number;
  firstDivergenceTick: number | null;
  hashes: { hz30: string; hz60: string; hz144: string };
  stepP99Ms: number;
  cadenceConsistent: boolean;
  matchesRecording: boolean | null;
  truncated: boolean;
  source: 'recorded' | 'showcase';
  error?: string;
}

export interface StageRecord {
  ghost?: GhostPoint[];
  bestTimeSec: number;
  bestRank: RankGrade;
  deathless: boolean;
  bestParries: number;
}

export interface SaveData {
  version: 1;
  muted: boolean;
  volume: number;
  stages: Record<string, StageRecord>;
  customLevels: LevelData[];
}

// ---------------------------------------------------------------------------
// Pure Helpers
// ---------------------------------------------------------------------------

export function createEmptyInput(tick: number): InputFrame {
  return {
    tick,
    moveX: 0,
    moveY: 0,
    jumpHeld: false,
    jumpPressed: false,
    dashPressed: false,
    slashPressed: false,
    echoPressed: false,
    aimX: 1,
    aimY: 0,
  };
}

export function cloneLevelData(level: LevelData): LevelData {
  return {
    version: level.version,
    id: level.id,
    name: level.name,
    subtitle: level.subtitle,
    width: level.width,
    height: level.height,
    grid: level.grid.slice(),
    spawn: { tx: level.spawn.tx, ty: level.spawn.ty },
    goal: { tx: level.goal.tx, ty: level.goal.ty },
    plates: level.plates.map((p) => ({
      id: p.id,
      tx: p.tx,
      ty: p.ty,
      widthTiles: p.widthTiles,
    })),
    gates: level.gates.map((g) => {
      const cloned: GateDef = {
        id: g.id,
        tx: g.tx,
        ty: g.ty,
        heightTiles: g.heightTiles,
        plateId: g.plateId,
      };
      if (g.inverted !== undefined) {
        cloned.inverted = g.inverted;
      }
      return cloned;
    }),
    crystals: level.crystals.map((c) => ({
      id: c.id,
      tx: c.tx,
      ty: c.ty,
    })),
    checkpoints: level.checkpoints.map((cp) => ({
      id: cp.id,
      tx: cp.tx,
      ty: cp.ty,
    })),
    enemies: level.enemies.map((e) => {
      const cloned: EnemyDef = {
        id: e.id,
        kind: e.kind,
        tx: e.tx,
        ty: e.ty,
      };
      if (e.patrolRange !== undefined) {
        cloned.patrolRange = e.patrolRange;
      }
      if (e.facing !== undefined) {
        cloned.facing = e.facing;
      }
      return cloned;
    }),
    boss: level.boss
      ? {
          id: level.boss.id,
          tx: level.boss.tx,
          ty: level.boss.ty,
          arenaLeftTx: level.boss.arenaLeftTx,
          arenaRightTx: level.boss.arenaRightTx,
        }
      : null,
    hints: level.hints.map((h) => ({
      tx: h.tx,
      ty: h.ty,
      text: h.text,
    })),
    parTimeSec: level.parTimeSec,
  };
}
