import {
  DEFAULT_SEED,
  type Challenge, FIXED_DT,
  FIXED_STEP_EPS,
  MAX_FRAME_DT,
  MAX_SUBSTEPS,
  TileType,
  cloneLevelData,
  type DeterminismReport,
  type EditorCommand,
  type GameEvent,
  type GameMode,
  type InputFrame,
  type LevelData,
  type ReplayData,
  type TelemetrySnapshot,
  type WorldView,
} from '../core/contracts';
import { validateLevel } from '../content/levelValidator';
import {
  ReplayRecorder,
  createShowcaseReplayInputs,
  verifyMultiHzDeterminism,
} from './replay';
import { GameWorld } from './world';

export interface EngineTickResult {
  readonly alpha: number;
  readonly steps: number;
  readonly events: GameEvent[];
}

export interface ParticlePoolStats {
  readonly active: number;
  readonly peak: number;
  readonly cap: number;
}

const FRAME_HISTORY_SIZE = 120;
const MIN_RECORDED_TICKS_FOR_VERIFY = 60;
const SHOWCASE_VERIFY_TICKS = 360;

const MAX_EDITOR_PLATES = 16;
const MAX_EDITOR_GATES = 16;
const MAX_EDITOR_CRYSTALS = 24;
const MAX_EDITOR_ENEMIES = 32;

const VALID_EDITOR_TILES: ReadonlySet<number> = new Set([
  TileType.EMPTY,
  TileType.SOLID,
  TileType.SPIKE,
  TileType.ONEWAY,
  TileType.GOAL,
]);

const VALID_ENTITY_TOOLS: ReadonlySet<string> = new Set([
  'plate',
  'gate',
  'crystal',
  'turret',
  'shield',
  'stalker',
  'spawn',
  'goal',
]);

export class GameEngine {
  private readonly seed: number;
  private baseLevel: LevelData;
  private editableLevel: LevelData;
  private readonly world: GameWorld;
  private readonly recorder: ReplayRecorder;

  private accumulator = 0;
  private lastFixedSteps = 0;
  private nextEditorEntitySeq = 1;

  // Rolling wall-clock frame duration buffer (ms) for real P50 / P99 / FPS telemetry
  private readonly frameTimesMs = new Float64Array(FRAME_HISTORY_SIZE);
  private frameSampleIndex = 0;
  private frameSampleCount = 0;
  private lastWallClockMs: number | null = null;
  private readonly sortScratch: number[] = [];

  constructor(initialLevel: LevelData, seed: number = DEFAULT_SEED, mode: GameMode = 'title', challenge: Challenge = 'standard') {
    this.seed = seed >>> 0;
    this.baseLevel = cloneLevelData(initialLevel);
    this.editableLevel = cloneLevelData(initialLevel);
    this.world = new GameWorld(this.editableLevel, this.seed, mode, challenge);
    this.recorder = new ReplayRecorder();
    this.recorder.reset(this.editableLevel.id, this.seed, this.world.challenge);
  }

  public tick(
    rawDtSec: number,
    inputProvider: (tick: number) => InputFrame
  ): EngineTickResult {
    this.recordFrameTelemetry(rawDtSec);

    const safeDt =
      Number.isFinite(rawDtSec) && rawDtSec > 0
        ? Math.min(rawDtSec, MAX_FRAME_DT)
        : 0;

    if (this.world.mode !== 'playing' || this.world.cleared) {
      this.accumulator = 0;
      this.lastFixedSteps = 0;
      return { alpha: 0, steps: 0, events: [] };
    }

    this.accumulator += safeDt * (this.world.challenge === 'turbo' ? 1.25 : 1);
    const events: GameEvent[] = [];
    let steps = 0;

    while (this.accumulator + FIXED_STEP_EPS >= FIXED_DT && steps < MAX_SUBSTEPS) {
      const input = inputProvider(this.world.tick);
      this.recorder.record(input);
      const stepEvents = this.world.step(input);
      for (let i = 0; i < stepEvents.length; i++) {
        const ev = stepEvents[i];
        if (ev) events.push(ev);
      }
      this.accumulator -= FIXED_DT;
      if (this.accumulator < 0) {
        this.accumulator = 0;
      }
      steps++;

      if (this.world.cleared || this.world.mode !== 'playing') {
        this.accumulator = 0;
        break;
      }
    }

    // Prevent spiral of death if a frame hitch leaves excess backlog
    const maxRemainder = MAX_SUBSTEPS * FIXED_DT;
    if (this.accumulator > maxRemainder) {
      this.accumulator = maxRemainder;
    }

    this.lastFixedSteps = steps;
    const alpha = Math.max(0, Math.min(1, this.accumulator / FIXED_DT));

    return { alpha, steps, events };
  }

  public handleVisibilityPause(): void {
    this.accumulator = 0;
    this.lastFixedSteps = 0;
    this.lastWallClockMs = null;
    if (this.world.mode === 'playing') {
      this.world.mode = 'paused';
    }
  }

  public loadLevel(level: LevelData, mode?: GameMode): void {
    this.baseLevel = cloneLevelData(level);
    this.editableLevel = cloneLevelData(level);
    this.accumulator = 0;
    this.lastFixedSteps = 0;
    this.world.loadLevel(this.editableLevel, mode);
    this.recorder.reset(this.editableLevel.id, this.seed, this.world.challenge);
  }

  public restart(): void {
    this.accumulator = 0;
    this.lastFixedSteps = 0;
    this.world.mode = 'playing';
    this.world.restartStage();
    this.recorder.reset(this.editableLevel.id, this.seed, this.world.challenge);
  }

  public setMode(mode: GameMode): void {
    const prevMode = this.world.mode;
    this.accumulator = 0;
    this.lastFixedSteps = 0;

    if (mode === 'editor') {
      this.world.loadLevel(this.editableLevel, 'editor');
      this.recorder.reset(this.editableLevel.id, this.seed, this.world.challenge);
      return;
    }

    if (mode === 'playing' && (prevMode === 'editor' || prevMode === 'title' || prevMode === 'victory')) {
      this.world.loadLevel(this.editableLevel, 'playing');
      this.recorder.reset(this.editableLevel.id, this.seed, this.world.challenge);
      return;
    }

    this.world.mode = mode;
  }

  public applyEditorCommand(cmd: EditorCommand): boolean {
    if (cmd.type === 'load_level') {
      const validated = validateLevel(cmd.level);
      if (!validated.ok) {
        return false;
      }
      this.baseLevel = cloneLevelData(validated.value);
      this.editableLevel = cloneLevelData(validated.value);
      this.refreshWorldAfterEdit();
      return true;
    }

    if (cmd.type === 'reset_level') {
      if (this.world.mode !== 'editor') {
        return false;
      }
      this.editableLevel = cloneLevelData(this.baseLevel);
      this.refreshWorldAfterEdit();
      return true;
    }

    // Only allow tile/entity mutations while actively in editor mode
    if (this.world.mode !== 'editor') {
      return false;
    }

    if (
      typeof cmd.tx !== 'number' ||
      typeof cmd.ty !== 'number' ||
      !Number.isFinite(cmd.tx) ||
      !Number.isFinite(cmd.ty)
    ) {
      return false;
    }

    const lvl = this.editableLevel;
    const tx = Math.floor(cmd.tx);
    const ty = Math.floor(cmd.ty);
    if (tx < 0 || tx >= lvl.width || ty < 0 || ty >= lvl.height) {
      return false;
    }

    const isBorder =
      tx === 0 || ty === 0 || tx === lvl.width - 1 || ty === lvl.height - 1;
    const idx = ty * lvl.width + tx;
    const candidate = cloneLevelData(lvl);

    if (cmd.type === 'set_tile') {
      if (
        typeof cmd.tile !== 'number' ||
        !Number.isInteger(cmd.tile) ||
        !VALID_EDITOR_TILES.has(cmd.tile)
      ) {
        return false;
      }
      if (isBorder && cmd.tile !== TileType.SOLID) {
        return false;
      }
      if (cmd.tile === TileType.GOAL) {
        if (isBorder) {
          return false;
        }
        if (tx === candidate.spawn.tx && ty === candidate.spawn.ty) {
          return false;
        }
        this.setGoalTile(candidate, tx, ty);
      } else {
        // Avoid overwriting spawn, goal, or checkpoints with SOLID/SPIKE
        const onSpawn = tx === candidate.spawn.tx && ty === candidate.spawn.ty;
        const onGoal = tx === candidate.goal.tx && ty === candidate.goal.ty;
        const onCheckpoint = candidate.checkpoints.some(
          (cp) => cp.tx === tx && cp.ty === ty
        );
        if ((onSpawn || onGoal || onCheckpoint) && cmd.tile !== TileType.EMPTY) {
          return false;
        }
        if (onGoal && cmd.tile === TileType.EMPTY) {
          // Keep goal authoritative tile intact unless moved
          return false;
        }
        candidate.grid[idx] = cmd.tile;
      }
    } else if (cmd.type === 'erase_at') {
      if (!isBorder) {
        const isGoal = tx === candidate.goal.tx && ty === candidate.goal.ty;
        if (!isGoal) {
          candidate.grid[idx] = TileType.EMPTY;
        }
      }
      const removedPlateIds = new Set<string>();
      candidate.plates = candidate.plates.filter((p) => {
        const hit = ty === p.ty && tx >= p.tx && tx < p.tx + p.widthTiles;
        if (hit) {
          removedPlateIds.add(p.id);
        }
        return !hit;
      });
      candidate.gates = candidate.gates.filter(
        (g) =>
          !removedPlateIds.has(g.plateId) &&
          !(tx === g.tx && ty >= g.ty && ty < g.ty + g.heightTiles)
      );
      candidate.crystals = candidate.crystals.filter(
        (c) => !(c.tx === tx && c.ty === ty)
      );
      candidate.checkpoints = candidate.checkpoints.filter(
        (cp) => !(cp.tx === tx && cp.ty === ty)
      );
      candidate.enemies = candidate.enemies.filter(
        (e) => !(e.tx === tx && e.ty === ty)
      );
      if (
        candidate.boss !== null &&
        candidate.boss.tx === tx &&
        candidate.boss.ty === ty
      ) {
        candidate.boss = null;
      }
    } else if (cmd.type === 'place_entity') {
      if (isBorder || typeof cmd.tool !== 'string' || !VALID_ENTITY_TOOLS.has(cmd.tool)) {
        return false;
      }

      const existingTile = candidate.grid[idx] ?? TileType.EMPTY;
      const isGoalTile = tx === candidate.goal.tx && ty === candidate.goal.ty;

      switch (cmd.tool) {
        case 'spawn': {
          if (isGoalTile) {
            return false;
          }
          if (existingTile === TileType.SOLID || existingTile === TileType.SPIKE) {
            return false;
          }
          candidate.spawn = { tx, ty };
          break;
        }
        case 'goal': {
          if (tx === candidate.spawn.tx && ty === candidate.spawn.ty) {
            return false;
          }
          if (existingTile === TileType.SOLID || existingTile === TileType.SPIKE) {
            return false;
          }
          this.setGoalTile(candidate, tx, ty);
          break;
        }
        case 'plate': {
          candidate.plates = candidate.plates.filter(
            (p) => !(p.tx === tx && p.ty === ty)
          );
          if (candidate.plates.length >= MAX_EDITOR_PLATES) {
            return false;
          }
          const maxWidthTiles = Math.max(1, Math.min(2, candidate.width - 1 - tx));
          const plateId = this.allocateEditorId(
            'ed-p',
            new Set(candidate.plates.map((p) => p.id))
          );
          candidate.plates.push({
            id: plateId,
            tx,
            ty,
            widthTiles: maxWidthTiles,
          });
          if (!isGoalTile) {
            candidate.grid[idx] = TileType.EMPTY;
          }
          break;
        }
        case 'gate': {
          if (candidate.plates.length === 0) {
            return false;
          }
          candidate.gates = candidate.gates.filter(
            (g) => !(g.tx === tx && g.ty === ty)
          );
          if (candidate.gates.length >= MAX_EDITOR_GATES) {
            return false;
          }
          const lastPlate = candidate.plates[candidate.plates.length - 1];
          if (!lastPlate) {
            return false;
          }
          const maxHeightTiles = Math.max(1, candidate.height - 1 - ty);
          const heightTiles = Math.min(3, maxHeightTiles);
          const gateId = this.allocateEditorId(
            'ed-g',
            new Set(candidate.gates.map((g) => g.id))
          );
          candidate.gates.push({
            id: gateId,
            tx,
            ty,
            heightTiles,
            plateId: lastPlate.id,
          });
          if (!isGoalTile) {
            candidate.grid[idx] = TileType.EMPTY;
          }
          break;
        }
        case 'crystal': {
          candidate.crystals = candidate.crystals.filter(
            (c) => !(c.tx === tx && c.ty === ty)
          );
          if (candidate.crystals.length >= MAX_EDITOR_CRYSTALS) {
            return false;
          }
          const crystalId = this.allocateEditorId(
            'ed-c',
            new Set(candidate.crystals.map((c) => c.id))
          );
          candidate.crystals.push({
            id: crystalId,
            tx,
            ty,
          });
          if (!isGoalTile) {
            candidate.grid[idx] = TileType.EMPTY;
          }
          break;
        }
        case 'turret':
        case 'shield':
        case 'stalker': {
          candidate.enemies = candidate.enemies.filter(
            (e) => !(e.tx === tx && e.ty === ty)
          );
          if (candidate.enemies.length >= MAX_EDITOR_ENEMIES) {
            return false;
          }
          const enemyId = this.allocateEditorId(
            `ed-${cmd.tool}`,
            new Set(candidate.enemies.map((e) => e.id))
          );
          candidate.enemies.push({
            id: enemyId,
            kind: cmd.tool,
            tx,
            ty,
            patrolRange: cmd.tool === 'shield' ? 3 : undefined,
            facing: -1,
          });
          if (!isGoalTile) {
            candidate.grid[idx] = TileType.EMPTY;
          }
          break;
        }
        default:
          return false;
      }
    } else {
      return false;
    }

    const validated = validateLevel(candidate);
    if (!validated.ok) {
      return false;
    }

    this.editableLevel = validated.value;
    this.refreshWorldAfterEdit();
    return true;
  }

  public verifyDeterminism(): DeterminismReport {
    if (this.recorder.getTicks() >= MIN_RECORDED_TICKS_FOR_VERIFY) {
      const replay = this.recorder.finalize(this.world.computeWorldHash());
      return verifyMultiHzDeterminism(this.editableLevel, replay, 'recorded');
    }

    const showcaseInputs = createShowcaseReplayInputs(SHOWCASE_VERIFY_TICKS);
    const replay: ReplayData = {
      challenge: this.world.challenge,
      levelId: this.editableLevel.id,
      seed: this.seed,
      ticks: showcaseInputs.length,
      inputs: showcaseInputs,
      finalHash: 0,
      truncated: false,
    };

    return verifyMultiHzDeterminism(this.editableLevel, replay, 'showcase');
  }

  public getTelemetry(particleStats: ParticlePoolStats): TelemetrySnapshot {
    let frameP50Ms = 16.67;
    let frameP99Ms = 16.67;
    let fps = 60;

    if (this.frameSampleCount > 0) {
      const count = this.frameSampleCount;
      const scratch = this.sortScratch;
      scratch.length = count;
      let sumMs = 0;
      for (let i = 0; i < count; i++) {
        const sample = this.frameTimesMs[i] ?? 16.67;
        scratch[i] = sample;
        sumMs += sample;
      }
      scratch.sort((a, b) => a - b);

      const p50Idx = Math.floor((count - 1) * 0.5);
      const p99Idx = Math.floor((count - 1) * 0.99);
      frameP50Ms = scratch[p50Idx] ?? 16.67;
      frameP99Ms = scratch[p99Idx] ?? 16.67;

      const avgMs = sumMs / count;
      fps = avgMs > 0.1 ? Math.min(999, 1000 / avgMs) : 0;
    }

    return {
      fps: Number(fps.toFixed(1)),
      frameP50Ms: Number(frameP50Ms.toFixed(2)),
      frameP99Ms: Number(frameP99Ms.toFixed(2)),
      fixedStepsLastFrame: this.lastFixedSteps,
      tick: this.world.tick,
      stateHash: this.world.computeWorldHash(),
      bulletPoolActive: this.world.bullets.activeCount,
      bulletPoolPeak: this.world.bullets.peakActive,
      bulletPoolCap: this.world.bullets.capacity,
      particlePoolActive: particleStats.active,
      particlePoolPeak: particleStats.peak,
      particlePoolCap: particleStats.cap,
      entityCount: this.world.getEntityCount(),
      echoState: this.world.echo.state,
      echoFrames: this.world.echo.recordCount,
    };
  }

  public getWorldView(): WorldView {
    return this.world.toWorldView();
  }

  public getCurrentLevel(): LevelData {
    return cloneLevelData(this.editableLevel);
  }

  public getSeed(): number {
    return this.seed;
  }

  public getWorld(): GameWorld {
    return this.world;
  }

  public getRecorder(): ReplayRecorder {
    return this.recorder;
  }

  private allocateEditorId(prefix: string, existing: ReadonlySet<string>): string {
    let id = `${prefix}-${this.nextEditorEntitySeq++}`;
    while (existing.has(id)) {
      id = `${prefix}-${this.nextEditorEntitySeq++}`;
    }
    return id;
  }

  private setGoalTile(lvl: LevelData, tx: number, ty: number): void {
    for (let i = 0; i < lvl.grid.length; i++) {
      if (lvl.grid[i] === TileType.GOAL) {
        lvl.grid[i] = TileType.EMPTY;
      }
    }
    lvl.goal = { tx, ty };
    const newIdx = ty * lvl.width + tx;
    if (newIdx >= 0 && newIdx < lvl.grid.length) {
      lvl.grid[newIdx] = TileType.GOAL;
    }
  }

  private refreshWorldAfterEdit(): void {
    this.accumulator = 0;
    this.lastFixedSteps = 0;
    const currentMode = this.world.mode;
    this.world.loadLevel(this.editableLevel, currentMode);
    this.recorder.reset(this.editableLevel.id, this.seed, this.world.challenge);
  }

  private recordFrameTelemetry(rawDtSec: number): void {
    let dtMs = 0;
    if (typeof globalThis.performance !== 'undefined') {
      const now = globalThis.performance.now();
      if (this.lastWallClockMs !== null) {
        const wallDelta = now - this.lastWallClockMs;
        if (wallDelta > 0 && wallDelta < 500) {
          dtMs = wallDelta;
        }
      }
      this.lastWallClockMs = now;
    }

    if (dtMs <= 0 && Number.isFinite(rawDtSec) && rawDtSec > 0) {
      dtMs = Math.min(250, rawDtSec * 1000);
    }

    if (dtMs > 0) {
      this.frameTimesMs[this.frameSampleIndex] = dtMs;
      this.frameSampleIndex = (this.frameSampleIndex + 1) % FRAME_HISTORY_SIZE;
      if (this.frameSampleCount < FRAME_HISTORY_SIZE) {
        this.frameSampleCount++;
      }
    }
  }
}
