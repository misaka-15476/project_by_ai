import {
  GHOST_INTERVAL, GHOST_LIMIT, type GhostPoint, type Challenge,
  DEFAULT_SEED,
  FIXED_DT,
  HITSTOP_KILL_TICKS,
  HITSTOP_PARRY_TICKS,
  PLAYER_H,
  PLAYER_W,
  TILE_SIZE,
  cloneLevelData,
  type BulletView,
  type CheckpointView,
  type CrystalView,
  type GameEvent,
  type GameMode,
  type GateView,
  type InputFrame,
  type LevelData,
  type PlateView,
  type RankGrade,
  type RayDebug,
  type Rect,
  type Vec2,
  type WorldView,
} from '../core/contracts';
import { Hasher } from '../core/hash';
import {
  isPointOrRectOnSpike,
  isRectTouchingGoal,
  overlapsAnySolid,
  raycastWorld,
  rectOverlap,
  type SolidRect,
} from '../core/physics';
import { ObjectPool } from '../core/pool';
import { Mulberry32 } from '../core/prng';
import { BossArchon } from './boss';
import { ChronoEchoSystem } from './echo';
import { EnemyEntity } from './enemies';
import { PlayerController, type PlayerDirectionOverrides } from './player';

export interface BulletEntity {
  id: number;
  x: number;
  y: number;
  prevX: number;
  prevY: number;
  vx: number;
  vy: number;
  radius: number;
  owner: 'enemy' | 'player' | 'echo';
  parried: boolean;
  active: boolean;
  lifeTicks: number;
}

interface PlateRuntime {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
  pressed: boolean;
}

interface GateRuntime {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
  readonly plateId: string;
  readonly inverted: boolean;
  open: boolean;
  openAmount: number;
}

interface CrystalRuntime {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  active: boolean;
  respawnTicks: number;
}

interface CheckpointRuntime {
  readonly id: string;
  readonly tx: number;
  readonly ty: number;
  readonly x: number;
  readonly y: number;
  activated: boolean;
}

const BULLET_POOL_CAPACITY = 128;
const BULLET_MAX_LIFE_TICKS = 480; // 4.0s
const CRYSTAL_RESPAWN_TICKS = 300; // 2.5s
const RESPAWN_DELAY_TICKS = 42; // 0.35s
const PARRY_SLOWMO_TICKS = 18; // 0.15s
const GATE_SPEED_PER_SEC = 4.5;
const PLATE_HEIGHT_PX = 8;

function createBlankBullet(): BulletEntity {
  return {
    id: 0,
    x: 0,
    y: 0,
    prevX: 0,
    prevY: 0,
    vx: 0,
    vy: 0,
    radius: 5,
    owner: 'enemy',
    parried: false,
    active: false,
    lifeTicks: 0,
  };
}

function resetBullet(b: BulletEntity): void {
  b.id = 0;
  b.x = 0;
  b.y = 0;
  b.prevX = 0;
  b.prevY = 0;
  b.vx = 0;
  b.vy = 0;
  b.radius = 5;
  b.owner = 'enemy';
  b.parried = false;
  b.active = false;
  b.lifeTicks = 0;
}

function segmentIntersectsRect(
  x1: number,
  y1: number,
  x2: number,
  y2: number,
  r: Rect,
  pad: number
): boolean {
  const minX = r.x - pad;
  const maxX = r.x + r.w + pad;
  const minY = r.y - pad;
  const maxY = r.y + r.h + pad;

  const dx = x2 - x1;
  const dy = y2 - y1;
  let t0 = 0;
  let t1 = 1;

  if (dx === 0) {
    if (x1 < minX || x1 > maxX) return false;
  } else {
    const invDx = 1 / dx;
    let tx1 = (minX - x1) * invDx;
    let tx2 = (maxX - x1) * invDx;
    if (tx1 > tx2) {
      const tmp = tx1;
      tx1 = tx2;
      tx2 = tmp;
    }
    if (tx1 > t0) t0 = tx1;
    if (tx2 < t1) t1 = tx2;
    if (t0 > t1) return false;
  }

  if (dy === 0) {
    if (y1 < minY || y1 > maxY) return false;
  } else {
    const invDy = 1 / dy;
    let ty1 = (minY - y1) * invDy;
    let ty2 = (maxY - y1) * invDy;
    if (ty1 > ty2) {
      const tmp = ty1;
      ty1 = ty2;
      ty2 = tmp;
    }
    if (ty1 > t0) t0 = ty1;
    if (ty2 < t1) t1 = ty2;
    if (t0 > t1) return false;
  }

  return t0 <= t1 && t1 >= 0 && t0 <= 1;
}

function spawnPosForTile(tx: number, ty: number): Vec2 {
  return {
    x: tx * TILE_SIZE + (TILE_SIZE - PLAYER_W) * 0.5,
    y: (ty + 1) * TILE_SIZE - PLAYER_H,
  };
}

const STYLE_POINTS: Partial<Record<GameEvent['type'], number>> = {
  parry: 300, shield_break: 250, echo_bounce: 150, enemy_die: 150, boss_die: 150, boss_stagger: 400,
};

export class GameWorld {
  public level: LevelData;
  public readonly seed: number;
  public readonly prng: Mulberry32;
  public readonly player: PlayerController;
  public readonly echo: ChronoEchoSystem;
  public readonly bullets: ObjectPool<BulletEntity>;

  public enemies: EnemyEntity[] = [];
  public boss: BossArchon | null = null;
  public rays: RayDebug[] = [];

  public stylePoints = 0;
  public styleCombo = 0;
  public styleDecayTicks = 0;
  public peakStyleCombo = 0;
  public readonly trace: GhostPoint[] = [];

  public get dynamicStyleRank(): WorldView['dynamicStyleRank'] {
    const n = this.styleCombo;
    return n >= 10 ? 'SS' : n >= 7 ? 'S' : n >= 5 ? 'A' : n >= 3 ? 'B' : n ? 'C' : 'D';
  }

  public tick = 0;
  public elapsedSec = 0;
  public mode: GameMode;
  public hitstopTicks = 0;
  public slowMoTicks = 0;
  public deathCount = 0;
  public parryCount = 0;
  public echoBounceCount = 0;
  public enemiesKilled = 0;
  public cleared = false;
  public rank: RankGrade = 'C';

  private plates: PlateRuntime[] = [];
  private gates: GateRuntime[] = [];
  private crystals: CrystalRuntime[] = [];
  private checkpoints: CheckpointRuntime[] = [];

  private respawnX = 0;
  private respawnY = 0;
  private respawnDelayTicks = 0;
  private nextBulletId = 1;
  private readonly playerSlashHits = new Set<string>();
  private lastPlayerSlashEventId = 0;
  private readonly hasher = new Hasher();
  private readonly sortedBulletsScratch: BulletEntity[] = [];

  // Deterministic latched edge inputs preserved across hitstop & slow-mo skip ticks
  private latchedJump = false;
  private latchedDash = false;
  private latchedSlash = false;
  private latchedEcho = false;
  private latchedDashDirX = 0;
  private latchedDashDirY = 0;
  private hasLatchedDashDir = false;
  private latchedSlashMoveX = 0;
  private latchedSlashMoveY = 0;
  private hasLatchedSlashDir = false;
  private latchedAimX = 0;
  private latchedAimY = 0;
  private hasLatchedAim = false;

  constructor(level: LevelData, seed: number = DEFAULT_SEED, mode: GameMode = 'playing', public challenge: Challenge = 'standard') {
    this.level = cloneLevelData(level);
    this.seed = seed >>> 0;
    this.mode = mode;
    this.prng = new Mulberry32(this.seed);

    const startPos = spawnPosForTile(this.level.spawn.tx, this.level.spawn.ty);
    this.respawnX = startPos.x;
    this.respawnY = startPos.y;

    this.player = new PlayerController(startPos.x, startPos.y);
    if (challenge === 'glass_cannon') this.player.hp = this.player.maxHp = 1;
    this.echo = new ChronoEchoSystem();
    this.bullets = new ObjectPool<BulletEntity>(
      createBlankBullet,
      resetBullet,
      BULLET_POOL_CAPACITY
    );

    this.rebuildWorldEntities();
  }

  public loadLevel(level: LevelData, mode?: GameMode): void {
    this.level = cloneLevelData(level);
    if (mode !== undefined) {
      this.mode = mode;
    }
    this.restartStage();
  }

  public restartStage(): void {
    this.prng.reset(this.seed);
    this.stylePoints = this.styleCombo = this.styleDecayTicks = this.peakStyleCombo = 0;
    this.trace.length = 0;
    this.player.maxHp = this.challenge === 'glass_cannon' ? 1 : 3;
    this.tick = 0;
    this.elapsedSec = 0;
    this.hitstopTicks = 0;
    this.slowMoTicks = 0;
    this.deathCount = 0;
    this.parryCount = 0;
    this.echoBounceCount = 0;
    this.enemiesKilled = 0;
    this.cleared = false;
    this.rank = 'C';
    this.respawnDelayTicks = 0;
    this.nextBulletId = 1;
    this.playerSlashHits.clear();
    this.lastPlayerSlashEventId = 0;
    this.clearLatchedInputs();
    this.rays = [];

    this.bullets.releaseAll();
    this.bullets.resetPeak();

    const startPos = spawnPosForTile(this.level.spawn.tx, this.level.spawn.ty);
    this.respawnX = startPos.x;
    this.respawnY = startPos.y;

    this.player.reset(startPos.x, startPos.y);
    this.echo.reset();
    this.rebuildWorldEntities();
  }

  public respawnAtCheckpoint(): void {
    this.respawnDelayTicks = 0;
    this.hitstopTicks = 0;
    this.slowMoTicks = 0;
    this.playerSlashHits.clear();
    this.lastPlayerSlashEventId = 0;
    this.clearLatchedInputs();

    this.echo.reset();
    this.bullets.releaseAll();

    const closedGates = this.getClosedGateSolids();
    if (!this.isSpawnPosSafe(this.respawnX, this.respawnY, closedGates)) {
      const fallback = spawnPosForTile(this.level.spawn.tx, this.level.spawn.ty);
      this.respawnX = fallback.x;
      this.respawnY = fallback.y;
      if (!this.isSpawnPosSafe(this.respawnX, this.respawnY, closedGates)) {
        this.resetPlatesAndGatesToInitial();
      }
    }

    this.player.reset(this.respawnX, this.respawnY);

    // Refresh dash crystals so recovery paths are always ready
    for (let i = 0; i < this.crystals.length; i++) {
      const c = this.crystals[i];
      if (c) {
        c.active = true;
        c.respawnTicks = 0;
      }
    }

    // Reset boss cleanly on checkpoint respawn so boss arena is fair
    if (this.level.boss !== null) {
      this.boss = new BossArchon(this.level.boss);
    }
  }

  public getClosedGateSolids(): SolidRect[] {
    const solids: SolidRect[] = [];
    for (let i = 0; i < this.gates.length; i++) {
      const g = this.gates[i];
      if (!g) continue;
      const closedH = g.h * (1 - g.openAmount);
      if (closedH >= 4) {
        solids.push({
          x: g.x,
          y: g.y,
          w: g.w,
          h: closedH,
        });
      }
    }
    return solids;
  }

  public step(input: InputFrame): GameEvent[] {
    const events: GameEvent[] = [];

    if (this.mode !== 'playing' || this.cleared) {
      return events;
    }

    if (this.tick % GHOST_INTERVAL === 0 && this.trace.length < GHOST_LIMIT) {
      const { x, y, facing } = this.player;
      this.trace.push({ x: Math.round(x), y: Math.round(y), facing });
    }
    if (this.styleDecayTicks > 0 && --this.styleDecayTicks === 0) this.styleCombo = 0;
    this.tick++;
    this.elapsedSec = this.tick * FIXED_DT;

    // Hitstop freeze frame (deterministic tick countdown)
    if (this.hitstopTicks > 0) {
      this.latchEdgeInputs(input);
      this.hitstopTicks--;
      this.syncPrevPositions();
      return events;
    }

    // Deterministic parry slow-mo: skip odd ticks cleanly inside fixed simulation
    if (this.slowMoTicks > 0) {
      const skipTick = (this.slowMoTicks & 1) === 1;
      this.slowMoTicks--;
      if (skipTick) {
        this.latchEdgeInputs(input);
        this.syncPrevPositions();
        return events;
      }
    }

    this.rays = [];

    // Handle pending death respawn timer
    if (!this.player.alive) {
      this.clearLatchedInputs();
      if (this.respawnDelayTicks > 0) {
        this.respawnDelayTicks--;
        if (this.respawnDelayTicks === 0) {
          this.respawnAtCheckpoint();
        }
      }
      return events;
    }

    // Merge any edge inputs latched during hitstop or slow-mo skipped ticks
    const hasLatched =
      this.latchedJump ||
      this.latchedDash ||
      this.latchedSlash ||
      this.latchedEcho;
    const useLatchedDashDir =
      !input.dashPressed && this.latchedDash && this.hasLatchedDashDir;
    const useLatchedSlashDir =
      !input.slashPressed && this.latchedSlash && this.hasLatchedSlashDir;
    const useLatchedSlashAim =
      !input.slashPressed && this.latchedSlash && this.hasLatchedAim;
    const effectiveInput: InputFrame = hasLatched
      ? {
          tick: input.tick,
          moveX: input.moveX,
          moveY: input.moveY,
          jumpHeld: input.jumpHeld,
          jumpPressed: input.jumpPressed || this.latchedJump,
          dashPressed: input.dashPressed || this.latchedDash,
          slashPressed: input.slashPressed || this.latchedSlash,
          echoPressed: input.echoPressed || this.latchedEcho,
          aimX: useLatchedSlashAim ? this.latchedAimX : input.aimX,
          aimY: useLatchedSlashAim ? this.latchedAimY : input.aimY,
        }
      : input;
    const directionOverrides: PlayerDirectionOverrides | undefined =
      useLatchedDashDir || useLatchedSlashDir
        ? {
            dashMoveX: useLatchedDashDir ? this.latchedDashDirX : undefined,
            dashMoveY: useLatchedDashDir ? this.latchedDashDirY : undefined,
            slashMoveX: useLatchedSlashDir ? this.latchedSlashMoveX : undefined,
            slashMoveY: useLatchedSlashDir ? this.latchedSlashMoveY : undefined,
          }
        : undefined;
    if (hasLatched) {
      this.clearLatchedInputs();
    }

    // ---------------------------------------------------------------------
    // 1. Player input, physics, Chrono-Echo record/playback, Echo head-bounce
    // ---------------------------------------------------------------------
    if (effectiveInput.echoPressed) {
      this.echo.handleToggle(this.player, events);
    }

    let closedGates = this.getClosedGateSolids();
    this.player.step(
      effectiveInput,
      this.level,
      closedGates,
      events,
      1,
      directionOverrides
    );

    if (this.player.slashEventId !== this.lastPlayerSlashEventId) {
      this.lastPlayerSlashEventId = this.player.slashEventId;
      this.playerSlashHits.clear();
    }

    this.echo.recordFrame(this.player, events);
    this.echo.stepPlayback(events);

    if (this.echo.checkHeadBounce(this.player, events)) {
      this.echoBounceCount++;
    }

    // ---------------------------------------------------------------------
    // 2. Plates, Gates, Crystals, Checkpoints
    // ---------------------------------------------------------------------
    this.updatePlatesAndGates(events);
    closedGates = this.getClosedGateSolids();
    this.updateCrystals(events);
    this.updateCheckpoints(events);

    // ---------------------------------------------------------------------
    // 3. Enemies, Boss, Slashes, Parry, Bullets (CCD)
    // ---------------------------------------------------------------------
    const playerRect = this.player.getRect();
    const spawnBullet = (
      x: number,
      y: number,
      vx: number,
      vy: number,
      owner: 'enemy' | 'player' | 'echo',
      radius = 5
    ): void => {
      this.spawnBulletInternal(x, y, vx, vy, owner, radius);
    };

    for (let i = 0; i < this.enemies.length; i++) {
      const enemy = this.enemies[i];
      if (!enemy) continue;
      enemy.update({
        level: this.level,
        extraSolids: closedGates,
        playerRect,
        playerAlive: this.player.alive,
        events,
        rays: this.rays,
        spawnBullet,
      });
    }

    if (this.boss !== null) {
      this.boss.update({
        level: this.level,
        extraSolids: closedGates,
        playerRect,
        playerAlive: this.player.alive,
        events,
        spawnBullet,
      });
    }

    this.resolveSlashesAndParries(events);
    this.updateBullets(closedGates, events);

    // ---------------------------------------------------------------------
    // 4. Hazards: spikes, out-of-world pit, enemy/boss contact
    // ---------------------------------------------------------------------
    if (this.player.alive) {
      const latestPlayerRect = this.player.getRect();
      const fallLimitY = this.level.height * TILE_SIZE + 96;

      if (
        isPointOrRectOnSpike(this.level, latestPlayerRect) ||
        latestPlayerRect.y > fallLimitY
      ) {
        this.player.kill(events);
      } else {
        const playerCenterX = latestPlayerRect.x + latestPlayerRect.w * 0.5;
        let tookContact = false;

        for (let i = 0; i < this.enemies.length; i++) {
          const enemy = this.enemies[i];
          if (!enemy || !enemy.isHazardousContact()) continue;
          const eRect = enemy.getRect();
          if (rectOverlap(latestPlayerRect, eRect)) {
            const enemyCenterX = eRect.x + eRect.w * 0.5;
            const knockX = playerCenterX >= enemyCenterX ? 1 : -1;
            this.player.damage(1, events, knockX);
            tookContact = true;
            break;
          }
        }

        if (!tookContact && this.boss !== null && this.boss.isHazardousContact()) {
          const bRect = this.boss.getRect();
          if (rectOverlap(latestPlayerRect, bRect)) {
            const bossCenterX = bRect.x + bRect.w * 0.5;
            const knockX = playerCenterX >= bossCenterX ? 1 : -1;
            this.player.damage(1, events, knockX);
          }
        }
      }
    }

    // ---------------------------------------------------------------------
    for (const event of events) {
      const points = STYLE_POINTS[event.type];
      if (points) {
        this.stylePoints += points;
        this.peakStyleCombo = Math.max(++this.styleCombo, this.peakStyleCombo);
        this.styleDecayTicks = 540;
      }
    }
    if (!this.player.alive || events.some(event => event.type === 'player_hit')) {
      this.styleCombo = this.styleDecayTicks = 0;
    }

    // 5. Same-frame Death Priority Rule: NEVER clear stage if dead this tick
    // ---------------------------------------------------------------------
    if (!this.player.alive) {
      if (this.respawnDelayTicks === 0) {
        this.deathCount++;
        this.echo.reset(events);
        this.respawnDelayTicks = RESPAWN_DELAY_TICKS;
      }
      return events;
    }

    // ---------------------------------------------------------------------
    // 6. Goal Clear Check (only if alive AND boss defeated / absent)
    // ---------------------------------------------------------------------
    const bossCleared = this.boss === null || !this.boss.alive;
    if (bossCleared && isRectTouchingGoal(this.level, this.player.getRect())) {
      this.cleared = true;
      this.rank = this.computeRank();
      this.mode = 'victory';
      events.push({
        type: 'stage_clear',
        x: this.player.x + this.player.w * 0.5,
        y: this.player.y + this.player.h * 0.5,
        rank: this.rank,
        elapsedSec: this.elapsedSec,
      });
    }

    return events;
  }

  public computeWorldHash(): number {
    const h = this.hasher.reset();
    h.int(this.tick).string(this.challenge)
      .int(this.stylePoints).int(this.styleCombo).int(this.styleDecayTicks)
      .int(this.peakStyleCombo).string(this.dynamicStyleRank)
      .int(this.prng.getState())
      .int(this.hitstopTicks)
      .int(this.slowMoTicks)
      .int(this.respawnDelayTicks)
      .int(this.deathCount)
      .int(this.parryCount)
      .int(this.echoBounceCount)
      .int(this.enemiesKilled)
      .bool(this.cleared)
      .string(this.rank)
      .int(this.nextBulletId)
      .float(this.respawnX)
      .float(this.respawnY)
      .bool(this.latchedJump)
      .bool(this.latchedDash)
      .bool(this.latchedSlash)
      .bool(this.latchedEcho)
      .bool(this.hasLatchedDashDir)
      .float(this.latchedDashDirX)
      .float(this.latchedDashDirY)
      .bool(this.hasLatchedSlashDir)
      .float(this.latchedSlashMoveX)
      .float(this.latchedSlashMoveY)
      .bool(this.hasLatchedAim)
      .float(this.latchedAimX)
      .float(this.latchedAimY);

    this.player.hashInto(h);
    this.echo.hashInto(h);

    h.int(this.enemies.length);
    for (let i = 0; i < this.enemies.length; i++) {
      const e = this.enemies[i];
      if (e) e.hashInto(h);
    }

    h.bool(this.boss !== null);
    if (this.boss !== null) {
      this.boss.hashInto(h);
    }

    const sortedBullets = this.getSortedActiveBullets();
    h.int(sortedBullets.length);
    for (let i = 0; i < sortedBullets.length; i++) {
      const b = sortedBullets[i];
      if (!b) continue;
      h.int(b.id)
        .float(b.x)
        .float(b.y)
        .float(b.vx)
        .float(b.vy)
        .float(b.radius)
        .string(b.owner)
        .bool(b.parried)
        .int(b.lifeTicks);
    }

    h.int(this.plates.length);
    for (let i = 0; i < this.plates.length; i++) {
      const p = this.plates[i];
      if (!p) continue;
      h.string(p.id).bool(p.pressed);
    }

    h.int(this.gates.length);
    for (let i = 0; i < this.gates.length; i++) {
      const g = this.gates[i];
      if (!g) continue;
      h.string(g.id).bool(g.open).float(g.openAmount);
    }

    h.int(this.crystals.length);
    for (let i = 0; i < this.crystals.length; i++) {
      const c = this.crystals[i];
      if (!c) continue;
      h.string(c.id).bool(c.active).int(c.respawnTicks);
    }

    h.int(this.checkpoints.length);
    for (let i = 0; i < this.checkpoints.length; i++) {
      const cp = this.checkpoints[i];
      if (!cp) continue;
      h.string(cp.id).bool(cp.activated);
    }

    return h.digest();
  }

  public toWorldView(): WorldView {
    const sortedBullets = this.getSortedActiveBullets();
    const bulletViews: BulletView[] = new Array(sortedBullets.length);
    for (let i = 0; i < sortedBullets.length; i++) {
      const b = sortedBullets[i]!;
      bulletViews[i] = {
        id: b.id,
        x: b.x,
        y: b.y,
        prevX: b.prevX,
        prevY: b.prevY,
        vx: b.vx,
        vy: b.vy,
        radius: b.radius,
        owner: b.owner,
        parried: b.parried,
        active: b.active,
      };
    }

    const plateViews: PlateView[] = this.plates.map((p) => ({
      id: p.id,
      x: p.x,
      y: p.y,
      w: p.w,
      h: p.h,
      pressed: p.pressed,
    }));

    const gateViews: GateView[] = this.gates.map((g) => ({
      id: g.id,
      x: g.x,
      y: g.y,
      w: g.w,
      h: g.h,
      plateId: g.plateId,
      open: g.open,
      openAmount: g.openAmount,
    }));

    const crystalViews: CrystalView[] = this.crystals.map((c) => ({
      id: c.id,
      x: c.x,
      y: c.y,
      active: c.active,
      respawnRatio: c.active ? 1 : 1 - c.respawnTicks / CRYSTAL_RESPAWN_TICKS,
    }));

    const checkpointViews: CheckpointView[] = this.checkpoints.map((cp) => ({
      id: cp.id,
      x: cp.x,
      y: cp.y,
      activated: cp.activated,
    }));

    return {
      level: this.level,
      tick: this.tick,
      elapsedSec: this.elapsedSec,
      mode: this.mode,
      hitstopTicks: this.hitstopTicks,
      slowMoTimer: this.slowMoTicks * FIXED_DT,
      deathCount: this.deathCount,
      challenge: this.challenge,
      stylePoints: this.stylePoints,
      styleCombo: this.styleCombo,
      styleDecayTicks: this.styleDecayTicks,
      peakStyleCombo: this.peakStyleCombo,
      dynamicStyleRank: this.dynamicStyleRank,
      parryCount: this.parryCount,
      echoBounceCount: this.echoBounceCount,
      enemiesKilled: this.enemiesKilled,
      player: this.player.toView(this.echo.state, this.echo.recordCount),
      echo: this.echo.toView(),
      enemies: this.enemies.map((e) => e.toView()),
      boss: this.boss !== null ? this.boss.toView() : null,
      bullets: bulletViews,
      plates: plateViews,
      gates: gateViews,
      crystals: crystalViews,
      checkpoints: checkpointViews,
      rays: this.rays.slice(),
      stateHash: this.computeWorldHash(),
      bulletPoolActive: this.bullets.activeCount,
      bulletPoolPeak: this.bullets.peakActive,
      bulletPoolCap: this.bullets.capacity,
      cleared: this.cleared,
      rank: this.rank,
      spawnWorld: {
        x: this.level.spawn.tx * TILE_SIZE + TILE_SIZE * 0.5,
        y: this.level.spawn.ty * TILE_SIZE + TILE_SIZE * 0.5,
      },
      goalWorld: {
        x: this.level.goal.tx * TILE_SIZE + TILE_SIZE * 0.5,
        y: this.level.goal.ty * TILE_SIZE + TILE_SIZE * 0.5,
      },
    };
  }

  public getEntityCount(): number {
    let count = 1; // player
    if (this.echo.state === 'active') count++;
    for (let i = 0; i < this.enemies.length; i++) {
      if (this.enemies[i]?.alive) count++;
    }
    if (this.boss !== null && this.boss.alive) count++;
    count += this.bullets.activeCount;
    count += this.plates.length + this.gates.length + this.crystals.length;
    return count;
  }

  private rebuildWorldEntities(): void {
    this.enemies = this.level.enemies.map((def) => new EnemyEntity(def));
    this.boss = this.level.boss !== null ? new BossArchon(this.level.boss) : null;

    this.plates = this.level.plates.map((p) => ({
      id: p.id,
      x: p.tx * TILE_SIZE,
      y: (p.ty + 1) * TILE_SIZE - PLATE_HEIGHT_PX,
      w: Math.max(1, p.widthTiles) * TILE_SIZE,
      h: PLATE_HEIGHT_PX,
      pressed: false,
    }));

    this.gates = this.level.gates.map((g) => ({
      id: g.id,
      x: g.tx * TILE_SIZE,
      y: g.ty * TILE_SIZE,
      w: TILE_SIZE,
      h: Math.max(1, g.heightTiles) * TILE_SIZE,
      plateId: g.plateId,
      inverted: Boolean(g.inverted),
      open: Boolean(g.inverted),
      openAmount: g.inverted ? 1 : 0,
    }));

    this.crystals = this.level.crystals.map((c) => ({
      id: c.id,
      x: c.tx * TILE_SIZE + TILE_SIZE * 0.5,
      y: c.ty * TILE_SIZE + TILE_SIZE * 0.5,
      active: true,
      respawnTicks: 0,
    }));

    this.checkpoints = this.level.checkpoints.map((cp) => ({
      id: cp.id,
      tx: cp.tx,
      ty: cp.ty,
      x: cp.tx * TILE_SIZE + TILE_SIZE * 0.5,
      y: cp.ty * TILE_SIZE + TILE_SIZE * 0.5,
      activated: false,
    }));
  }

  private syncPrevPositions(): void {
    this.player.prevX = this.player.x;
    this.player.prevY = this.player.y;
    this.echo.prevX = this.echo.x;
    this.echo.prevY = this.echo.y;
    for (let i = 0; i < this.enemies.length; i++) {
      const e = this.enemies[i];
      if (e) {
        e.prevX = e.x;
        e.prevY = e.y;
      }
    }
    if (this.boss !== null) {
      this.boss.prevX = this.boss.x;
      this.boss.prevY = this.boss.y;
    }
    const activeBullets = this.bullets.getActiveItems();
    for (let i = 0; i < activeBullets.length; i++) {
      const b = activeBullets[i];
      if (b) {
        b.prevX = b.x;
        b.prevY = b.y;
      }
    }
  }

  private spawnBulletInternal(
    x: number,
    y: number,
    vx: number,
    vy: number,
    owner: 'enemy' | 'player' | 'echo',
    radius: number
  ): void {
    const b = this.bullets.acquire();
    if (b === null) {
      return;
    }
    b.id = this.nextBulletId++;
    b.x = x;
    b.y = y;
    b.prevX = x;
    b.prevY = y;
    b.vx = vx;
    b.vy = vy;
    b.radius = radius;
    b.owner = owner;
    b.parried = false;
    b.active = true;
    b.lifeTicks = BULLET_MAX_LIFE_TICKS;
  }

  private updatePlatesAndGates(events: GameEvent[]): void {
    const pRect = this.player.getRect();
    const echoActive = this.echo.state === 'active';
    const eRect = echoActive ? this.echo.getRect() : null;

    for (let i = 0; i < this.plates.length; i++) {
      const plate = this.plates[i];
      if (!plate) continue;
      const sensor: Rect = {
        x: plate.x,
        y: plate.y - 8,
        w: plate.w,
        h: plate.h + 10,
      };
      const nowPressed =
        (this.player.alive && rectOverlap(pRect, sensor)) ||
        (eRect !== null && rectOverlap(eRect, sensor));

      if (nowPressed !== plate.pressed) {
        plate.pressed = nowPressed;
        events.push({
          type: 'plate_toggle',
          x: plate.x + plate.w * 0.5,
          y: plate.y,
          id: plate.id,
          pressed: nowPressed,
        });
      }
    }

    for (let i = 0; i < this.gates.length; i++) {
      const gate = this.gates[i];
      if (!gate) continue;
      let platePressed = false;
      for (let j = 0; j < this.plates.length; j++) {
        const p = this.plates[j];
        if (p && p.id === gate.plateId) {
          platePressed = p.pressed;
          break;
        }
      }

      const shouldBeOpen = gate.inverted ? !platePressed : platePressed;
      gate.open = shouldBeOpen;
      const delta = GATE_SPEED_PER_SEC * FIXED_DT;
      if (shouldBeOpen) {
        gate.openAmount = Math.min(1, gate.openAmount + delta);
      } else {
        gate.openAmount = Math.max(0, gate.openAmount - delta);
      }
    }
  }

  private updateCrystals(events: GameEvent[]): void {
    const pRect = this.player.getRect();
    for (let i = 0; i < this.crystals.length; i++) {
      const c = this.crystals[i];
      if (!c) continue;
      if (!c.active) {
        c.respawnTicks--;
        if (c.respawnTicks <= 0) {
          c.active = true;
          c.respawnTicks = 0;
        }
        continue;
      }

      const cRect: Rect = { x: c.x - 12, y: c.y - 12, w: 24, h: 24 };
      if (this.player.alive && rectOverlap(pRect, cRect)) {
        c.active = false;
        c.respawnTicks = CRYSTAL_RESPAWN_TICKS;
        this.player.refreshDash();
        events.push({
          type: 'crystal_pickup',
          x: c.x,
          y: c.y,
          id: c.id,
        });
      }
    }
  }

  private updateCheckpoints(events: GameEvent[]): void {
    const pRect = this.player.getRect();
    const closedGates = this.getClosedGateSolids();
    for (let i = 0; i < this.checkpoints.length; i++) {
      const cp = this.checkpoints[i];
      if (!cp || cp.activated) continue;
      const cpRect: Rect = {
        x: cp.tx * TILE_SIZE,
        y: cp.ty * TILE_SIZE - 16,
        w: TILE_SIZE,
        h: TILE_SIZE + 16,
      };
      if (this.player.alive && rectOverlap(pRect, cpRect)) {
        const pos = spawnPosForTile(cp.tx, cp.ty);
        if (this.isSpawnPosSafe(pos.x, pos.y, closedGates)) {
          cp.activated = true;
          this.respawnX = pos.x;
          this.respawnY = pos.y;
          events.push({
            type: 'checkpoint',
            x: cp.x,
            y: cp.y,
            id: cp.id,
          });
        } else {
          const fallback = spawnPosForTile(this.level.spawn.tx, this.level.spawn.ty);
          this.respawnX = fallback.x;
          this.respawnY = fallback.y;
        }
      }
    }
  }

  private isSpawnPosSafe(
    x: number,
    y: number,
    closedGates: readonly SolidRect[]
  ): boolean {
    const rect: Rect = { x, y, w: PLAYER_W, h: PLAYER_H };
    if (overlapsAnySolid(this.level, closedGates, x, y, PLAYER_W, PLAYER_H)) {
      return false;
    }
    if (isPointOrRectOnSpike(this.level, rect)) {
      return false;
    }
    return true;
  }

  private resetPlatesAndGatesToInitial(): void {
    for (let i = 0; i < this.plates.length; i++) {
      const p = this.plates[i];
      if (p) {
        p.pressed = false;
      }
    }
    for (let i = 0; i < this.gates.length; i++) {
      const g = this.gates[i];
      if (g) {
        g.open = g.inverted;
        g.openAmount = g.inverted ? 1 : 0;
      }
    }
  }

  private clearLatchedInputs(): void {
    this.latchedJump = false;
    this.latchedDash = false;
    this.latchedSlash = false;
    this.latchedEcho = false;
    this.latchedDashDirX = 0;
    this.latchedDashDirY = 0;
    this.hasLatchedDashDir = false;
    this.latchedSlashMoveX = 0;
    this.latchedSlashMoveY = 0;
    this.hasLatchedSlashDir = false;
    this.latchedAimX = 0;
    this.latchedAimY = 0;
    this.hasLatchedAim = false;
  }

  private latchEdgeInputs(input: InputFrame): void {
    if (input.jumpPressed) {
      this.latchedJump = true;
    }
    if (input.dashPressed) {
      this.latchedDash = true;
      this.latchedDashDirX = input.moveX;
      this.latchedDashDirY = input.moveY;
      this.hasLatchedDashDir = true;
    }
    if (input.slashPressed) {
      this.latchedSlash = true;
      this.latchedSlashMoveX = input.moveX;
      this.latchedSlashMoveY = input.moveY;
      this.hasLatchedSlashDir = true;
      this.latchedAimX = input.aimX;
      this.latchedAimY = input.aimY;
      this.hasLatchedAim = true;
    }
    if (input.echoPressed) {
      this.latchedEcho = true;
    }
  }

  private resolveSlashesAndParries(events: GameEvent[]): void {
    const playerSlash = this.player.getSlashHitbox();
    if (playerSlash.active) {
      this.applySlash(
        'player',
        playerSlash.eventId,
        playerSlash.rect,
        playerSlash.dirX,
        playerSlash.dirY,
        this.player.x + this.player.w * 0.5,
        events
      );
    }

    const echoSlash = this.echo.getSlashHitbox();
    if (echoSlash.active) {
      this.applySlash(
        'echo',
        echoSlash.eventId,
        echoSlash.rect,
        echoSlash.dirX,
        echoSlash.dirY,
        this.echo.x + this.echo.w * 0.5,
        events
      );
    }
  }

  private canSlashHit(owner: 'player' | 'echo', eventId: number, targetKey: string): boolean {
    if (owner === 'player') {
      return !this.playerSlashHits.has(`${eventId}:${targetKey}`);
    }
    return this.echo.canHitTarget(eventId, targetKey);
  }

  private markSlashHit(owner: 'player' | 'echo', eventId: number, targetKey: string): void {
    if (owner === 'player') {
      this.playerSlashHits.add(`${eventId}:${targetKey}`);
    } else {
      this.echo.markTargetHit(eventId, targetKey);
    }
  }

  private applySlash(
    owner: 'player' | 'echo',
    eventId: number,
    slashRect: Rect,
    dirX: number,
    dirY: number,
    attackerX: number,
    events: GameEvent[]
  ): void {
    // 1. Parry incoming enemy bullets overlapping slash rect
    const sortedBullets = this.getSortedActiveBullets();
    for (let i = 0; i < sortedBullets.length; i++) {
      const b = sortedBullets[i];
      if (!b || !b.active || b.owner !== 'enemy') continue;
      const bRect: Rect = {
        x: b.x - b.radius - 4,
        y: b.y - b.radius - 4,
        w: (b.radius + 4) * 2,
        h: (b.radius + 4) * 2,
      };
      if (!rectOverlap(slashRect, bRect)) continue;

      const key = `bullet:${b.id}`;
      if (!this.canSlashHit(owner, eventId, key)) continue;
      this.markSlashHit(owner, eventId, key);

      const prevSpeed = Math.hypot(b.vx, b.vy);
      const newSpeed = Math.max(460, prevSpeed * 1.8);
      const aim = this.findParryReflectDir(b.x, b.y, dirX, dirY, b.vx, b.vy);

      b.owner = owner;
      b.parried = true;
      b.vx = aim.x * newSpeed;
      b.vy = aim.y * newSpeed;
      b.lifeTicks = 360;

      this.parryCount++;
      this.hitstopTicks = Math.max(this.hitstopTicks, HITSTOP_PARRY_TICKS);
      this.slowMoTicks = Math.max(this.slowMoTicks, PARRY_SLOWMO_TICKS);
      if (owner === 'player') {
        this.player.refreshDash();
      }

      events.push({
        type: 'parry',
        x: b.x,
        y: b.y,
        intensity: 1,
      });
    }

    // 2. Melee hits on enemies
    for (let i = 0; i < this.enemies.length; i++) {
      const enemy = this.enemies[i];
      if (!enemy || !enemy.alive) continue;
      if (!rectOverlap(slashRect, enemy.getRect())) continue;

      const key = `enemy:${enemy.id}`;
      if (!this.canSlashHit(owner, eventId, key)) continue;
      this.markSlashHit(owner, eventId, key);

      const res = enemy.damage(1, events, attackerX, false);
      if (res.blocked && owner === 'player' && res.knockbackDir !== 0) {
        this.player.vx = res.knockbackDir * 190;
      }
      if (res.shieldBroken) {
        this.hitstopTicks = Math.max(this.hitstopTicks, HITSTOP_KILL_TICKS);
      }
      if (res.killed) {
        this.enemiesKilled++;
        this.hitstopTicks = Math.max(this.hitstopTicks, HITSTOP_KILL_TICKS);
      }
    }

    // 3. Melee hits (and lance parry!) on Boss
    if (this.boss !== null && this.boss.alive && rectOverlap(slashRect, this.boss.getRect())) {
      const key = `boss:${this.boss.id}`;
      if (this.canSlashHit(owner, eventId, key)) {
        this.markSlashHit(owner, eventId, key);

        if (this.boss.isLanceLunging()) {
          if (this.boss.parryLance(events)) {
            this.parryCount++;
            this.hitstopTicks = Math.max(this.hitstopTicks, HITSTOP_PARRY_TICKS);
            this.slowMoTicks = Math.max(this.slowMoTicks, PARRY_SLOWMO_TICKS);
            if (owner === 'player') {
              this.player.refreshDash();
            }
            events.push({
              type: 'parry',
              x: this.boss.x + this.boss.w * 0.5,
              y: this.boss.y + this.boss.h * 0.5,
              intensity: 1.3,
            });
          }
        } else {
          const res = this.boss.damage(1, attackerX, false, events);
          if (res.blocked && owner === 'player' && res.knockbackDir !== 0) {
            this.player.vx = res.knockbackDir * 210;
          }
          if (res.killed || res.staggered || res.phaseChanged) {
            this.hitstopTicks = Math.max(this.hitstopTicks, HITSTOP_PARRY_TICKS);
          }
        }
      }
    }
  }

  private findParryReflectDir(
    bx: number,
    by: number,
    slashDirX: number,
    slashDirY: number,
    oldVx: number,
    oldVy: number
  ): Vec2 {
    let bestX = 0;
    let bestY = 0;
    let bestDistSq = 560 * 560;
    let found = false;

    const considerTarget = (tx: number, ty: number): void => {
      const dx = tx - bx;
      const dy = ty - by;
      const dSq = dx * dx + dy * dy;
      if (dSq > 1 && dSq < bestDistSq) {
        bestDistSq = dSq;
        bestX = dx;
        bestY = dy;
        found = true;
      }
    };

    for (let i = 0; i < this.enemies.length; i++) {
      const e = this.enemies[i];
      if (!e || !e.alive) continue;
      considerTarget(e.x + e.w * 0.5, e.y + e.h * 0.5);
    }

    if (this.boss !== null && this.boss.alive) {
      considerTarget(this.boss.x + this.boss.w * 0.5, this.boss.y + this.boss.h * 0.5);
    }

    if (found) {
      const len = Math.hypot(bestX, bestY);
      if (len > 1e-4) {
        return { x: bestX / len, y: bestY / len };
      }
    }

    const slashLen = Math.hypot(slashDirX, slashDirY);
    if (slashLen > 1e-4) {
      return { x: slashDirX / slashLen, y: slashDirY / slashLen };
    }

    const oldLen = Math.hypot(oldVx, oldVy);
    if (oldLen > 1e-4) {
      return { x: -oldVx / oldLen, y: -oldVy / oldLen };
    }

    return { x: 1, y: 0 };
  }

  private updateBullets(closedGates: readonly SolidRect[], events: GameEvent[]): void {
    const sorted = this.getSortedActiveBullets();
    const worldMaxX = this.level.width * TILE_SIZE + 128;
    const worldMaxY = this.level.height * TILE_SIZE + 128;
    const pRect = this.player.getRect();

    for (let i = 0; i < sorted.length; i++) {
      const b = sorted[i];
      if (!b || !b.active) continue;

      b.prevX = b.x;
      b.prevY = b.y;
      const nextX = b.x + b.vx * FIXED_DT;
      const nextY = b.y + b.vy * FIXED_DT;

      // Bullet CCD raycast against solid tiles + closed gates (zero tunneling, radius-aware)
      const wallHit = raycastWorld(
        this.level,
        closedGates,
        b.prevX,
        b.prevY,
        nextX,
        nextY,
        b.radius
      );
      const endX = wallHit.hit ? wallHit.x : nextX;
      const endY = wallHit.hit ? wallHit.y : nextY;

      if (b.parried) {
        this.rays.push({
          x1: b.prevX,
          y1: b.prevY,
          x2: endX,
          y2: endY,
          hit: wallHit.hit,
          label: `parry-ccd:${b.id}`,
        });
      }

      let consumed = false;

      if (b.owner === 'enemy') {
        if (
          this.player.alive &&
          segmentIntersectsRect(b.prevX, b.prevY, endX, endY, pRect, b.radius)
        ) {
          this.player.damage(1, events, b.vx);
          consumed = true;
        }
      } else {
        // Player or Echo reflected bullet damages enemies & boss!
        for (let j = 0; j < this.enemies.length; j++) {
          const enemy = this.enemies[j];
          if (!enemy || !enemy.alive) continue;
          if (
            segmentIntersectsRect(b.prevX, b.prevY, endX, endY, enemy.getRect(), b.radius)
          ) {
            const res = enemy.damage(2, events, b.prevX, b.parried);
            if (res.shieldBroken || res.killed) {
              this.hitstopTicks = Math.max(this.hitstopTicks, HITSTOP_KILL_TICKS);
            }
            if (res.killed) {
              this.enemiesKilled++;
            }
            consumed = true;
            break;
          }
        }

        if (
          !consumed &&
          this.boss !== null &&
          this.boss.alive &&
          segmentIntersectsRect(b.prevX, b.prevY, endX, endY, this.boss.getRect(), b.radius)
        ) {
          const res = this.boss.damage(3, b.prevX, b.parried, events);
          if (res.staggered || res.killed || res.phaseChanged || res.shieldBroken) {
            this.hitstopTicks = Math.max(this.hitstopTicks, HITSTOP_PARRY_TICKS);
          }
          consumed = true;
        }
      }

      if (consumed || wallHit.hit) {
        this.bullets.release(b);
        continue;
      }

      b.x = nextX;
      b.y = nextY;
      b.lifeTicks--;

      if (
        b.lifeTicks <= 0 ||
        b.x < -128 ||
        b.x > worldMaxX ||
        b.y < -128 ||
        b.y > worldMaxY
      ) {
        this.bullets.release(b);
      }
    }
  }

  private getSortedActiveBullets(): readonly BulletEntity[] {
    const active = this.bullets.getActiveItems();
    const out = this.sortedBulletsScratch;
    out.length = 0;
    for (let i = 0; i < active.length; i++) {
      const b = active[i];
      if (b && b.active) {
        out.push(b);
      }
    }
    out.sort((a, b) => a.id - b.id);
    return out;
  }

  private computeRank(): RankGrade {
    const par = Math.max(5, this.level.parTimeSec);
    if (
      this.deathCount === 0 &&
      (this.elapsedSec <= par * 1.15 || (this.elapsedSec <= par * 1.35 && this.parryCount >= 2))
    ) {
      return 'S';
    }
    if (this.deathCount <= 1 && this.elapsedSec <= par * 1.5) {
      return 'A';
    }
    if (this.deathCount <= 3 && this.elapsedSec <= par * 2.2) {
      return 'B';
    }
    return 'C';
  }
}
