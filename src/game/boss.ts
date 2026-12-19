import {
  FIXED_DT,
  TILE_SIZE,
  type BossDef,
  type BossView,
  type GameEvent,
  type LevelData,
  type Rect,
} from '../core/contracts';
import type { Hasher } from '../core/hash';
import { moveAndCollide, type SolidRect } from '../core/physics';

export type BossState =
  | 'intro'
  | 'idle'
  | 'telegraph_lance'
  | 'lance_lunge'
  | 'telegraph_volley'
  | 'volley_fire'
  | 'stagger'
  | 'dead';

export interface BossDamageResult {
  readonly dealt: number;
  readonly blocked: boolean;
  readonly shieldBroken: boolean;
  readonly staggered: boolean;
  readonly phaseChanged: boolean;
  readonly killed: boolean;
  readonly knockbackDir: -1 | 0 | 1;
}

export interface BossUpdateContext {
  readonly level: LevelData;
  readonly extraSolids: readonly SolidRect[];
  readonly playerRect: Rect;
  readonly playerAlive: boolean;
  readonly events: GameEvent[];
  readonly spawnBullet: (
    x: number,
    y: number,
    vx: number,
    vy: number,
    owner: 'enemy' | 'player' | 'echo',
    radius?: number
  ) => void;
}

const BOSS_W = 48;
const BOSS_H = 64;
const BOSS_MAX_HP = 24;
const BOSS_PHASE2_HP = 12;

const GRAVITY = 1050;
const MAX_FALL_SPEED = 560;

// Timing constants (120Hz fixed ticks)
const INTRO_TICKS = 60; // 0.50s
const IDLE_TICKS_P1 = 54; // 0.45s
const IDLE_TICKS_P2 = 38; // ~0.32s

const LANCE_TELEGRAPH_P1 = 66; // 0.55s
const LANCE_TELEGRAPH_P2 = 52; // ~0.43s
const LANCE_LUNGE_TICKS_P1 = 48; // 0.40s
const LANCE_LUNGE_TICKS_P2 = 44; // ~0.37s
const LANCE_SPEED_P1 = 540;
const LANCE_SPEED_P2 = 640;

const VOLLEY_TELEGRAPH_P1 = 54; // 0.45s
const VOLLEY_TELEGRAPH_P2 = 46; // ~0.38s
const VOLLEY_FIRE_TICKS = 28; // recovery pause after firing
const VOLLEY_SPEED_P1 = 310;
const VOLLEY_SPEED_P2 = 350;

const STAGGER_TICKS = 264; // 2.2s
const HIT_FLASH_MAX_TICKS = 12;
const INVULN_TICKS_NORMAL = 8;
const PARRY_HITS_TO_STAGGER = 2;

const DEG_TO_RAD = Math.PI / 180;
const VOLLEY_ANGLES_P1: readonly number[] = [-14 * DEG_TO_RAD, 0, 14 * DEG_TO_RAD];
const VOLLEY_ANGLES_P2: readonly number[] = [
  -24 * DEG_TO_RAD,
  -12 * DEG_TO_RAD,
  0,
  12 * DEG_TO_RAD,
  24 * DEG_TO_RAD,
];

export class BossArchon {
  readonly id: string;
  readonly name = 'ARCHON-0 // 墨骸执行者';
  readonly w = BOSS_W;
  readonly h = BOSS_H;
  readonly maxHp = BOSS_MAX_HP;
  readonly arenaLeftPx: number;
  readonly arenaRightPx: number;

  active = true;
  alive = true;
  x: number;
  y: number;
  prevX: number;
  prevY: number;
  vx = 0;
  vy = 0;
  facing: -1 | 1 = -1;
  hp: number = BOSS_MAX_HP;
  phase: 1 | 2 = 1;
  state: BossState = 'intro';
  telegraph = 0;
  shieldActive = false;
  staggerTicks = 0;
  hitFlashTicks = 0;
  invulnTicks = 0;
  lanceAngle = Math.PI;

  private stateTicks = 0;
  private patternIndex = 0;
  private aegisParryHits = 0;
  private volleyFired = false;
  private aimAngle = Math.PI;

  constructor(def: BossDef) {
    this.id = def.id;
    this.arenaLeftPx = def.arenaLeftTx * TILE_SIZE;
    this.arenaRightPx = (def.arenaRightTx + 1) * TILE_SIZE;
    this.x = def.tx * TILE_SIZE + (TILE_SIZE - this.w) * 0.5;
    this.y = (def.ty + 1) * TILE_SIZE - this.h;
    this.clampToArena();
    this.prevX = this.x;
    this.prevY = this.y;
  }

  getRect(): Rect {
    return { x: this.x, y: this.y, w: this.w, h: this.h };
  }

  getCenter(): { x: number; y: number } {
    return { x: this.x + this.w * 0.5, y: this.y + this.h * 0.5 };
  }

  isLanceLunging(): boolean {
    return this.alive && this.state === 'lance_lunge';
  }

  isHazardousContact(): boolean {
    if (!this.alive || this.state === 'intro' || this.state === 'stagger' || this.state === 'dead') {
      return false;
    }
    return this.state === 'lance_lunge';
  }

  update(ctx: BossUpdateContext): void {
    this.prevX = this.x;
    this.prevY = this.y;

    if (this.hitFlashTicks > 0) {
      this.hitFlashTicks--;
    }
    if (this.invulnTicks > 0) {
      this.invulnTicks--;
    }

    if (!this.alive) {
      this.state = 'dead';
      this.active = false;
      this.vx = 0;
      this.vy = 0;
      this.telegraph = 0;
      return;
    }

    const cx = this.x + this.w * 0.5;
    const cy = this.y + this.h * 0.5;
    const px = ctx.playerRect.x + ctx.playerRect.w * 0.5;
    const py = ctx.playerRect.y + ctx.playerRect.h * 0.5;
    const dx = px - cx;
    const dy = py - cy;

    if (this.state === 'intro') {
      this.vx = 0;
      this.telegraph = 0;
      if (Math.abs(dx) > 4) {
        this.facing = dx >= 0 ? 1 : -1;
      }
      this.lanceAngle = this.facing === 1 ? 0 : Math.PI;
      this.stateTicks++;
      this.applyPhysics(ctx);
      if (this.stateTicks >= INTRO_TICKS) {
        this.state = 'idle';
        this.stateTicks = 0;
      }
      return;
    }

    if (this.state === 'stagger') {
      this.vx *= 0.84;
      if (Math.abs(this.vx) < 2) this.vx = 0;
      this.telegraph = 0;
      this.shieldActive = false;
      this.staggerTicks = Math.max(0, this.staggerTicks - 1);
      this.lanceAngle = this.facing === 1 ? 0.55 : Math.PI - 0.55;
      this.applyPhysics(ctx);

      if (this.staggerTicks <= 0) {
        this.aegisParryHits = 0;
        this.shieldActive = this.phase === 2;
        this.state = 'idle';
        this.stateTicks = 0;
      }
      return;
    }

    if (this.state === 'idle') {
      this.vx *= 0.82;
      if (Math.abs(this.vx) < 2) this.vx = 0;
      this.telegraph = 0;
      if (ctx.playerAlive && Math.abs(dx) > 6) {
        this.facing = dx >= 0 ? 1 : -1;
      }
      this.lanceAngle = this.facing === 1 ? 0 : Math.PI;
      this.stateTicks++;
      this.applyPhysics(ctx);

      const idleDuration = this.phase === 1 ? IDLE_TICKS_P1 : IDLE_TICKS_P2;
      if (this.stateTicks >= idleDuration && ctx.playerAlive) {
        const doLance = this.patternIndex % 2 === 0;
        this.patternIndex++;
        this.stateTicks = 0;
        this.volleyFired = false;
        this.state = doLance ? 'telegraph_lance' : 'telegraph_volley';
      }
      return;
    }

    if (this.state === 'telegraph_lance') {
      this.vx = 0;
      this.stateTicks++;
      const duration = this.phase === 1 ? LANCE_TELEGRAPH_P1 : LANCE_TELEGRAPH_P2;
      this.telegraph = Math.min(1, this.stateTicks / duration);

      // Track player in first 65% of telegraph, then lock direction
      if (ctx.playerAlive && this.stateTicks <= Math.floor(duration * 0.65) && Math.abs(dx) > 4) {
        this.facing = dx >= 0 ? 1 : -1;
      }
      this.lanceAngle = this.facing === 1 ? 0 : Math.PI;
      this.applyPhysics(ctx);

      if (this.stateTicks >= duration) {
        this.state = 'lance_lunge';
        this.stateTicks = 0;
        this.telegraph = 1;
        this.vx = this.facing * (this.phase === 1 ? LANCE_SPEED_P1 : LANCE_SPEED_P2);
      }
      return;
    }

    if (this.state === 'lance_lunge') {
      this.stateTicks++;
      this.telegraph = 0;
      const speed = this.phase === 1 ? LANCE_SPEED_P1 : LANCE_SPEED_P2;
      const maxTicks = this.phase === 1 ? LANCE_LUNGE_TICKS_P1 : LANCE_LUNGE_TICKS_P2;
      this.vx = this.facing * speed;
      this.lanceAngle = this.facing === 1 ? 0 : Math.PI;

      const hitWall = this.applyPhysics(ctx);
      const hitArenaEdge =
        (this.facing === -1 && this.x <= this.arenaLeftPx + 1) ||
        (this.facing === 1 && this.x >= this.arenaRightPx - this.w - 1);

      if (hitWall || hitArenaEdge || this.stateTicks >= maxTicks) {
        this.vx = 0;
        this.state = 'idle';
        this.stateTicks = 0;
      }
      return;
    }

    if (this.state === 'telegraph_volley') {
      this.vx *= 0.85;
      if (Math.abs(this.vx) < 2) this.vx = 0;
      this.stateTicks++;
      const duration = this.phase === 1 ? VOLLEY_TELEGRAPH_P1 : VOLLEY_TELEGRAPH_P2;
      this.telegraph = Math.min(1, this.stateTicks / duration);

      if (ctx.playerAlive) {
        if (Math.abs(dx) > 4) {
          this.facing = dx >= 0 ? 1 : -1;
        }
        this.aimAngle = Math.atan2(dy, dx);
        this.lanceAngle = this.aimAngle;
      }

      this.applyPhysics(ctx);

      if (this.stateTicks >= duration) {
        this.state = 'volley_fire';
        this.stateTicks = 0;
        this.volleyFired = false;
      }
      return;
    }

    // volley_fire
    this.vx = 0;
    this.telegraph = 0;
    if (!this.volleyFired) {
      this.fireVolley(ctx);
      this.volleyFired = true;
    }
    this.stateTicks++;
    this.applyPhysics(ctx);

    if (this.stateTicks >= VOLLEY_FIRE_TICKS) {
      this.state = 'idle';
      this.stateTicks = 0;
    }
  }

  /**
   * Called when player or Echo parries ARCHON-0 mid-lance-lunge.
   */
  parryLance(events: GameEvent[]): boolean {
    if (!this.alive || this.state !== 'lance_lunge') {
      return false;
    }
    this.enterStagger(events);
    this.vx = -this.facing * 160;
    return true;
  }

  damage(
    amount: number,
    fromX: number,
    isParriedBullet: boolean,
    events: GameEvent[]
  ): BossDamageResult {
    if (!this.alive || amount <= 0) {
      return {
        dealt: 0,
        blocked: false,
        shieldBroken: false,
        staggered: false,
        phaseChanged: false,
        killed: false,
        knockbackDir: 0,
      };
    }

    if (!isParriedBullet && this.invulnTicks > 0 && this.state !== 'stagger') {
      return {
        dealt: 0,
        blocked: false,
        shieldBroken: false,
        staggered: false,
        phaseChanged: false,
        killed: false,
        knockbackDir: 0,
      };
    }

    const cx = this.x + this.w * 0.5;
    const cy = this.y + this.h * 0.5;
    let shieldBroken = false;
    let staggered = false;

    const attackerInFront =
      (this.facing === 1 && fromX >= cx) || (this.facing === -1 && fromX <= cx);

    if (this.shieldActive) {
      if (!isParriedBullet && attackerInFront) {
        // Blocked by frontal Phase 2 energy aegis
        this.hitFlashTicks = Math.max(this.hitFlashTicks, 5);
        events.push({
          type: 'shield_block',
          x: cx + this.facing * (this.w * 0.5),
          y: cy,
          id: this.id,
        });
        return {
          dealt: 0,
          blocked: true,
          shieldBroken: false,
          staggered: false,
          phaseChanged: false,
          killed: false,
          knockbackDir: this.facing,
        };
      }

      if (!isParriedBullet && !attackerInFront) {
        // Flanked from behind (Chrono-Echo pincer or agile dash-through) -> shatter Aegis + stagger!
        this.shieldActive = false;
        shieldBroken = true;
        events.push({
          type: 'shield_break',
          x: cx,
          y: cy,
          id: this.id,
        });
        this.enterStagger(events);
        staggered = true;
      } else if (isParriedBullet) {
        this.aegisParryHits++;
        if (this.aegisParryHits >= PARRY_HITS_TO_STAGGER) {
          this.shieldActive = false;
          shieldBroken = true;
          events.push({
            type: 'shield_break',
            x: cx,
            y: cy,
            id: this.id,
          });
          this.enterStagger(events);
          staggered = true;
        }
      }
    } else if (isParriedBullet && this.state !== 'stagger') {
      // Phase 1 (or unshielded) parried bolts build stagger pressure cleanly
      this.aegisParryHits++;
      if (this.aegisParryHits >= PARRY_HITS_TO_STAGGER) {
        this.enterStagger(events);
        staggered = true;
      }
    }

    const effectiveDamage = isParriedBullet ? Math.max(2, amount) : amount;
    this.hp = Math.max(0, this.hp - effectiveDamage);
    this.hitFlashTicks = HIT_FLASH_MAX_TICKS;
    this.invulnTicks = this.state === 'stagger' ? 2 : isParriedBullet ? 4 : INVULN_TICKS_NORMAL;

    events.push({
      type: 'enemy_hit',
      x: cx,
      y: cy,
      id: this.id,
      intensity: staggered || isParriedBullet ? 1.5 : 1.0,
    });

    if (this.hp <= 0) {
      this.alive = false;
      this.active = false;
      this.state = 'dead';
      this.shieldActive = false;
      this.telegraph = 0;
      this.vx = 0;
      this.vy = 0;
      events.push({
        type: 'boss_die',
        x: cx,
        y: cy,
      });
      return {
        dealt: effectiveDamage,
        blocked: false,
        shieldBroken,
        staggered,
        phaseChanged: false,
        killed: true,
        knockbackDir: 0,
      };
    }

    let phaseChanged = false;
    if (this.phase === 1 && this.hp <= BOSS_PHASE2_HP) {
      this.phase = 2;
      this.shieldActive = true;
      this.staggerTicks = 0;
      this.aegisParryHits = 0;
      this.state = 'idle';
      this.stateTicks = 0;
      this.patternIndex = 0;
      this.telegraph = 0;
      this.vx = 0;
      phaseChanged = true;
      events.push({
        type: 'boss_phase2',
        x: cx,
        y: cy,
      });
    }

    return {
      dealt: effectiveDamage,
      blocked: false,
      shieldBroken,
      staggered,
      phaseChanged,
      killed: false,
      knockbackDir: 0,
    };
  }

  hashInto(h: Hasher): void {
    h.string(this.id)
      .bool(this.active)
      .bool(this.alive)
      .float(this.x)
      .float(this.y)
      .float(this.vx)
      .float(this.vy)
      .int(this.facing)
      .int(this.hp)
      .int(this.phase)
      .string(this.state)
      .float(this.telegraph)
      .bool(this.shieldActive)
      .int(this.staggerTicks)
      .int(this.hitFlashTicks)
      .int(this.invulnTicks)
      .float(this.lanceAngle)
      .int(this.stateTicks)
      .int(this.patternIndex)
      .int(this.aegisParryHits)
      .bool(this.volleyFired)
      .float(this.aimAngle);
  }

  toView(): BossView {
    return {
      active: this.active,
      id: this.id,
      name: this.name,
      x: this.x,
      y: this.y,
      prevX: this.prevX,
      prevY: this.prevY,
      vx: this.vx,
      vy: this.vy,
      w: this.w,
      h: this.h,
      facing: this.facing,
      hp: this.hp,
      maxHp: this.maxHp,
      phase: this.phase,
      state: this.state,
      telegraph: this.telegraph,
      shieldActive: this.shieldActive,
      staggerTimer: this.staggerTicks * FIXED_DT,
      hitFlash: this.hitFlashTicks / HIT_FLASH_MAX_TICKS,
      lanceAngle: this.lanceAngle,
      alive: this.alive,
    };
  }

  private enterStagger(events: GameEvent[]): void {
    this.state = 'stagger';
    this.stateTicks = 0;
    this.staggerTicks = STAGGER_TICKS;
    this.shieldActive = false;
    this.telegraph = 0;
    this.aegisParryHits = 0;
    this.vx = 0;
    events.push({
      type: 'boss_stagger',
      x: this.x + this.w * 0.5,
      y: this.y + this.h * 0.5,
    });
  }

  private fireVolley(ctx: BossUpdateContext): void {
    const cx = this.x + this.w * 0.5 + this.facing * 18;
    const cy = this.y + this.h * 0.42;
    const angles = this.phase === 1 ? VOLLEY_ANGLES_P1 : VOLLEY_ANGLES_P2;
    const speed = this.phase === 1 ? VOLLEY_SPEED_P1 : VOLLEY_SPEED_P2;

    for (let i = 0; i < angles.length; i++) {
      const offset = angles[i] ?? 0;
      const angle = this.aimAngle + offset;
      // Phase 2 criss-cross slight velocity stagger between outer/inner bolts
      const speedMul = this.phase === 2 && i % 2 === 1 ? 0.92 : 1.0;
      const vx = Math.cos(angle) * speed * speedMul;
      const vy = Math.sin(angle) * speed * speedMul;
      ctx.spawnBullet(cx, cy, vx, vy, 'enemy', 6);
    }

    ctx.events.push({
      type: 'bullet_fire',
      x: cx,
      y: cy,
      owner: 'enemy',
    });
  }

  private clampToArena(): void {
    const maxX = Math.max(this.arenaLeftPx, this.arenaRightPx - this.w);
    if (this.x < this.arenaLeftPx) {
      this.x = this.arenaLeftPx;
    } else if (this.x > maxX) {
      this.x = maxX;
    }
  }

  private applyPhysics(ctx: BossUpdateContext): boolean {
    this.vy = Math.min(MAX_FALL_SPEED, this.vy + GRAVITY * FIXED_DT);
    const res = moveAndCollide(
      ctx.level,
      ctx.extraSolids,
      { x: this.x, y: this.y, w: this.w, h: this.h },
      this.vx,
      this.vy,
      FIXED_DT,
      false
    );
    this.x = res.x;
    this.y = res.y;
    this.vx = res.vx;
    this.vy = res.vy;
    this.clampToArena();
    return res.hitX;
  }
}
