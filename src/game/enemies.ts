import {
  FIXED_DT,
  TILE_SIZE,
  TileType,
  type EnemyDef,
  type EnemyKind,
  type EnemyView,
  type GameEvent,
  type LevelData,
  type RayDebug,
  type Rect,
} from '../core/contracts';
import type { Hasher } from '../core/hash';
import {
  getTile,
  moveAndCollide,
  raycastWorld,
  type SolidRect,
} from '../core/physics';

export type EnemyState =
  | 'idle'
  | 'charge'
  | 'recover'
  | 'patrol'
  | 'alert'
  | 'stunned'
  | 'telegraph'
  | 'lunge'
  | 'dead';

export interface EnemyDamageResult {
  readonly dealt: number;
  readonly blocked: boolean;
  readonly shieldBroken: boolean;
  readonly killed: boolean;
  readonly knockbackDir: -1 | 0 | 1;
}

export interface EnemyUpdateContext {
  readonly level: LevelData;
  readonly extraSolids: readonly SolidRect[];
  readonly playerRect: Rect;
  readonly playerAlive: boolean;
  readonly events: GameEvent[];
  readonly rays: RayDebug[];
  readonly spawnBullet: (
    x: number,
    y: number,
    vx: number,
    vy: number,
    owner: 'enemy' | 'player' | 'echo',
    radius?: number
  ) => void;
}

const GRAVITY = 1050;
const MAX_FALL_SPEED = 560;

// Turret constants (120Hz ticks)
const TURRET_W = 26;
const TURRET_H = 26;
const TURRET_HP = 2;
const TURRET_RANGE = 420;
const TURRET_CHARGE_TICKS = 78; // 0.65s
const TURRET_RECOVER_TICKS = 108; // 0.90s
const TURRET_INITIAL_COOLDOWN = 42;
const TURRET_BOLT_SPEED = 320;

// Shield sentinel constants
const SHIELD_W = 26;
const SHIELD_H = 34;
const SHIELD_HP = 3;
const SHIELD_DEFAULT_PATROL_PX = 96;
const SHIELD_PATROL_SPEED = 58;
const SHIELD_ALERT_SPEED = 74;
const SHIELD_ALERT_RANGE_X = 210;
const SHIELD_ALERT_RANGE_Y = 96;
const SHIELD_STUN_TICKS = 240; // 2.0s

// Stalker assassin constants
const STALKER_W = 22;
const STALKER_H = 30;
const STALKER_HP = 2;
const STALKER_DETECT_X = 280;
const STALKER_DETECT_Y = 112;
const STALKER_TELEGRAPH_TICKS = 50; // ~0.42s
const STALKER_LUNGE_TICKS = 31; // ~0.26s
const STALKER_LUNGE_SPEED = 440;
const STALKER_RECOVER_TICKS = 66; // 0.55s

const HIT_FLASH_MAX_TICKS = 12;
const INVULN_ON_HIT_TICKS = 14;

function resolvePatrolRangePx(raw: number | undefined): number {
  if (raw === undefined || !Number.isFinite(raw) || raw <= 0) {
    return SHIELD_DEFAULT_PATROL_PX;
  }
  return raw <= 16 ? raw * TILE_SIZE : raw;
}

function isSupportTile(tile: TileType): boolean {
  return tile === TileType.SOLID || tile === TileType.ONEWAY;
}

export class EnemyEntity {
  readonly id: string;
  readonly kind: EnemyKind;
  readonly w: number;
  readonly h: number;
  readonly maxHp: number;
  readonly homeX: number;
  readonly homeY: number;
  readonly patrolRangePx: number;

  x: number;
  y: number;
  prevX: number;
  prevY: number;
  vx = 0;
  vy = 0;
  facing: -1 | 1;
  hp: number;
  state: EnemyState;
  telegraph = 0;
  shieldActive: boolean;
  stunned = false;
  alive = true;

  hitFlashTicks = 0;
  invulnTicks = 0;

  private stateTicks = 0;
  private cooldownTicks = 0;
  private stunTicks = 0;
  private aimDirX = -1;
  private aimDirY = 0;
  private grounded = false;

  constructor(def: EnemyDef) {
    this.id = def.id;
    this.kind = def.kind;
    this.facing = def.facing === 1 ? 1 : -1;
    this.patrolRangePx = resolvePatrolRangePx(def.patrolRange);

    if (def.kind === 'turret') {
      this.w = TURRET_W;
      this.h = TURRET_H;
      this.maxHp = TURRET_HP;
      this.x = def.tx * TILE_SIZE + (TILE_SIZE - this.w) * 0.5;
      this.y = def.ty * TILE_SIZE + (TILE_SIZE - this.h) * 0.5;
      this.state = 'idle';
      this.shieldActive = false;
      this.cooldownTicks = TURRET_INITIAL_COOLDOWN;
    } else if (def.kind === 'shield') {
      this.w = SHIELD_W;
      this.h = SHIELD_H;
      this.maxHp = SHIELD_HP;
      this.x = def.tx * TILE_SIZE + (TILE_SIZE - this.w) * 0.5;
      this.y = (def.ty + 1) * TILE_SIZE - this.h;
      this.state = 'patrol';
      this.shieldActive = true;
    } else {
      this.w = STALKER_W;
      this.h = STALKER_H;
      this.maxHp = STALKER_HP;
      this.x = def.tx * TILE_SIZE + (TILE_SIZE - this.w) * 0.5;
      this.y = (def.ty + 1) * TILE_SIZE - this.h;
      this.state = 'idle';
      this.shieldActive = false;
      this.cooldownTicks = 24;
    }

    this.hp = this.maxHp;
    this.prevX = this.x;
    this.prevY = this.y;
    this.homeX = this.x + this.w * 0.5;
    this.homeY = this.y + this.h * 0.5;
    this.aimDirX = this.facing;
  }

  getRect(): Rect {
    return { x: this.x, y: this.y, w: this.w, h: this.h };
  }

  getCenter(): { x: number; y: number } {
    return { x: this.x + this.w * 0.5, y: this.y + this.h * 0.5 };
  }

  isHazardousContact(): boolean {
    if (!this.alive || this.stunned) {
      return false;
    }
    if (this.kind === 'stalker') {
      return this.state === 'lunge';
    }
    return this.kind === 'shield';
  }

  update(ctx: EnemyUpdateContext): void {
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
      this.vx = 0;
      this.vy = 0;
      this.telegraph = 0;
      return;
    }

    if (this.kind === 'turret') {
      this.updateTurret(ctx);
    } else if (this.kind === 'shield') {
      this.updateShield(ctx);
    } else {
      this.updateStalker(ctx);
    }
  }

  damage(
    amount: number,
    events: GameEvent[],
    fromX: number,
    isParriedBullet: boolean
  ): EnemyDamageResult {
    if (!this.alive || amount <= 0) {
      return { dealt: 0, blocked: false, shieldBroken: false, killed: false, knockbackDir: 0 };
    }
    if (!isParriedBullet && this.invulnTicks > 0) {
      return { dealt: 0, blocked: false, shieldBroken: false, killed: false, knockbackDir: 0 };
    }

    const cx = this.x + this.w * 0.5;
    const cy = this.y + this.h * 0.5;
    let effectiveDamage = amount;
    let shieldBroken = false;

    if (this.kind === 'shield' && this.shieldActive) {
      const attackerInFront =
        (this.facing === 1 && fromX >= cx) || (this.facing === -1 && fromX <= cx);

      if (!isParriedBullet && attackerInFront) {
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
          killed: false,
          knockbackDir: this.facing,
        };
      }

      // Backstab (player or Echo from behind) OR parried bullet shatters shield!
      this.shieldActive = false;
      this.stunned = true;
      this.stunTicks = SHIELD_STUN_TICKS;
      this.state = 'stunned';
      this.vx = 0;
      shieldBroken = true;
      effectiveDamage = amount * 2;
      events.push({
        type: 'shield_break',
        x: cx,
        y: cy,
        id: this.id,
      });
    } else if (this.kind === 'shield' && this.stunned) {
      effectiveDamage = amount * 2;
    }

    this.hp = Math.max(0, this.hp - effectiveDamage);
    this.hitFlashTicks = HIT_FLASH_MAX_TICKS;
    this.invulnTicks = isParriedBullet ? 4 : INVULN_ON_HIT_TICKS;

    // Slight knockback for grounded enemies
    if (this.kind !== 'turret') {
      const pushDir: -1 | 1 = fromX <= cx ? 1 : -1;
      this.vx = pushDir * 110;
    }

    events.push({
      type: 'enemy_hit',
      x: cx,
      y: cy,
      id: this.id,
      intensity: shieldBroken || isParriedBullet ? 1.4 : 1.0,
    });

    if (this.hp <= 0) {
      this.alive = false;
      this.state = 'dead';
      this.shieldActive = false;
      this.telegraph = 0;
      this.vx = 0;
      this.vy = 0;
      events.push({
        type: 'enemy_die',
        x: cx,
        y: cy,
        id: this.id,
        kind: this.kind,
      });
      return {
        dealt: effectiveDamage,
        blocked: false,
        shieldBroken,
        killed: true,
        knockbackDir: 0,
      };
    }

    return {
      dealt: effectiveDamage,
      blocked: false,
      shieldBroken,
      killed: false,
      knockbackDir: 0,
    };
  }

  hashInto(h: Hasher): void {
    h.string(this.id)
      .string(this.kind)
      .float(this.x)
      .float(this.y)
      .float(this.vx)
      .float(this.vy)
      .int(this.facing)
      .int(this.hp)
      .string(this.state)
      .float(this.telegraph)
      .bool(this.shieldActive)
      .bool(this.stunned)
      .bool(this.alive)
      .int(this.hitFlashTicks)
      .int(this.invulnTicks)
      .int(this.stateTicks)
      .int(this.cooldownTicks)
      .int(this.stunTicks)
      .float(this.aimDirX)
      .float(this.aimDirY);
  }

  toView(): EnemyView {
    return {
      id: this.id,
      kind: this.kind,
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
      state: this.state,
      telegraph: this.telegraph,
      shieldActive: this.shieldActive,
      stunned: this.stunned,
      alive: this.alive,
      hitFlash: this.hitFlashTicks / HIT_FLASH_MAX_TICKS,
    };
  }

  private updateTurret(ctx: EnemyUpdateContext): void {
    const cx = this.x + this.w * 0.5;
    const cy = this.y + this.h * 0.5;
    const px = ctx.playerRect.x + ctx.playerRect.w * 0.5;
    const py = ctx.playerRect.y + ctx.playerRect.h * 0.5;

    const dx = px - cx;
    const dy = py - cy;
    const dist = Math.hypot(dx, dy);

    if (this.state === 'idle') {
      this.telegraph = 0;
      if (this.cooldownTicks > 0) {
        this.cooldownTicks--;
        return;
      }

      if (ctx.playerAlive && dist > 1 && dist <= TURRET_RANGE) {
        const hit = raycastWorld(ctx.level, ctx.extraSolids, cx, cy, px, py);
        ctx.rays.push({
          x1: cx,
          y1: cy,
          x2: hit.hit ? hit.x : px,
          y2: hit.hit ? hit.y : py,
          hit: hit.hit,
          label: `${this.id}:los`,
        });

        if (!hit.hit) {
          this.facing = dx >= 0 ? 1 : -1;
          this.aimDirX = dx / dist;
          this.aimDirY = dy / dist;
          this.state = 'charge';
          this.stateTicks = 0;
          this.telegraph = 0;
        }
      }
      return;
    }

    if (this.state === 'charge') {
      this.stateTicks++;
      this.telegraph = Math.min(1, this.stateTicks / TURRET_CHARGE_TICKS);

      // Track player during early/mid charge, lock final 12 ticks for crisp readability
      if (ctx.playerAlive && dist > 1 && this.stateTicks <= TURRET_CHARGE_TICKS - 12) {
        this.facing = dx >= 0 ? 1 : -1;
        this.aimDirX = dx / dist;
        this.aimDirY = dy / dist;
      }

      if (this.stateTicks >= TURRET_CHARGE_TICKS) {
        const muzzleX = cx + this.aimDirX * 14;
        const muzzleY = cy + this.aimDirY * 14;
        ctx.spawnBullet(
          muzzleX,
          muzzleY,
          this.aimDirX * TURRET_BOLT_SPEED,
          this.aimDirY * TURRET_BOLT_SPEED,
          'enemy',
          5
        );
        ctx.events.push({
          type: 'bullet_fire',
          x: muzzleX,
          y: muzzleY,
          owner: 'enemy',
        });
        this.state = 'recover';
        this.stateTicks = 0;
        this.telegraph = 0;
      }
      return;
    }

    // recover
    this.telegraph = 0;
    this.stateTicks++;
    if (this.stateTicks >= TURRET_RECOVER_TICKS) {
      this.state = 'idle';
      this.stateTicks = 0;
      this.cooldownTicks = 12;
    }
  }

  private updateShield(ctx: EnemyUpdateContext): void {
    const cx = this.x + this.w * 0.5;
    const cy = this.y + this.h * 0.5;
    const px = ctx.playerRect.x + ctx.playerRect.w * 0.5;
    const py = ctx.playerRect.y + ctx.playerRect.h * 0.5;

    if (this.stunned) {
      this.state = 'stunned';
      this.telegraph = 0;
      this.vx *= 0.85;
      if (Math.abs(this.vx) < 2) this.vx = 0;
      this.stunTicks--;
      if (this.stunTicks <= 0) {
        this.stunned = false;
        this.shieldActive = true;
        this.state = 'patrol';
      }
      this.applyGroundPhysics(ctx);
      return;
    }

    const dx = px - cx;
    const dy = py - cy;
    const seesPlayer =
      ctx.playerAlive &&
      Math.abs(dx) <= SHIELD_ALERT_RANGE_X &&
      Math.abs(dy) <= SHIELD_ALERT_RANGE_Y;

    if (seesPlayer) {
      this.state = 'alert';
      if (Math.abs(dx) > 10) {
        this.facing = dx >= 0 ? 1 : -1;
      }
      const nextCenterX = cx + this.facing * SHIELD_ALERT_SPEED * FIXED_DT;
      const withinPatrol = Math.abs(nextCenterX - this.homeX) <= this.patrolRangePx + 16;
      const hasFloorAhead = this.hasFloorAhead(ctx.level, this.facing);
      if (withinPatrol && hasFloorAhead && Math.abs(dx) > 26) {
        this.vx = this.facing * SHIELD_ALERT_SPEED;
      } else {
        this.vx = 0;
      }
    } else {
      this.state = 'patrol';
      const atPatrolLimit =
        (this.facing === 1 && cx >= this.homeX + this.patrolRangePx) ||
        (this.facing === -1 && cx <= this.homeX - this.patrolRangePx);
      const hasFloorAhead = this.hasFloorAhead(ctx.level, this.facing);

      if (atPatrolLimit || !hasFloorAhead) {
        this.facing = this.facing === 1 ? -1 : 1;
      }
      this.vx = this.facing * SHIELD_PATROL_SPEED;
    }

    const hitX = this.applyGroundPhysics(ctx);
    if (hitX && this.state === 'patrol') {
      this.facing = this.facing === 1 ? -1 : 1;
    }
  }

  private updateStalker(ctx: EnemyUpdateContext): void {
    const cx = this.x + this.w * 0.5;
    const cy = this.y + this.h * 0.5;
    const px = ctx.playerRect.x + ctx.playerRect.w * 0.5;
    const py = ctx.playerRect.y + ctx.playerRect.h * 0.5;
    const dx = px - cx;
    const dy = py - cy;

    if (this.state === 'idle') {
      this.telegraph = 0;
      this.vx *= 0.82;
      if (Math.abs(this.vx) < 2) this.vx = 0;

      if (this.cooldownTicks > 0) {
        this.cooldownTicks--;
      } else if (
        ctx.playerAlive &&
        Math.abs(dx) <= STALKER_DETECT_X &&
        Math.abs(dy) <= STALKER_DETECT_Y
      ) {
        const los = raycastWorld(ctx.level, ctx.extraSolids, cx, cy, px, py);
        if (!los.hit) {
          this.facing = dx >= 0 ? 1 : -1;
          this.state = 'telegraph';
          this.stateTicks = 0;
          this.telegraph = 0;
          this.vx = 0;
        }
      }

      this.applyGroundPhysics(ctx);
      return;
    }

    if (this.state === 'telegraph') {
      this.stateTicks++;
      this.telegraph = Math.min(1, this.stateTicks / STALKER_TELEGRAPH_TICKS);
      this.vx = 0;

      if (ctx.playerAlive && this.stateTicks <= Math.floor(STALKER_TELEGRAPH_TICKS * 0.6)) {
        this.facing = dx >= 0 ? 1 : -1;
      }

      this.applyGroundPhysics(ctx);

      if (this.stateTicks >= STALKER_TELEGRAPH_TICKS) {
        this.state = 'lunge';
        this.stateTicks = 0;
        this.telegraph = 1;
        this.vx = this.facing * STALKER_LUNGE_SPEED;
      }
      return;
    }

    if (this.state === 'lunge') {
      this.stateTicks++;
      this.telegraph = 0;
      this.vx = this.facing * STALKER_LUNGE_SPEED;
      const hitX = this.applyGroundPhysics(ctx);

      // Avoid lunging off a cliff into spikes
      const floorAhead = this.hasFloorAhead(ctx.level, this.facing);
      if (hitX || (!floorAhead && this.grounded) || this.stateTicks >= STALKER_LUNGE_TICKS) {
        this.state = 'recover';
        this.stateTicks = 0;
        this.vx = 0;
      }
      return;
    }

    // recover
    this.telegraph = 0;
    this.vx *= 0.8;
    if (Math.abs(this.vx) < 2) this.vx = 0;
    this.stateTicks++;
    this.applyGroundPhysics(ctx);

    if (this.stateTicks >= STALKER_RECOVER_TICKS) {
      this.state = 'idle';
      this.stateTicks = 0;
      this.cooldownTicks = 18;
    }
  }

  private hasFloorAhead(level: LevelData, dir: -1 | 1): boolean {
    const probeX = dir === 1 ? this.x + this.w + 4 : this.x - 4;
    const probeY = this.y + this.h + 4;
    const tx = Math.floor(probeX / TILE_SIZE);
    const ty = Math.floor(probeY / TILE_SIZE);
    const tileBelow = getTile(level, tx, ty);
    if (!isSupportTile(tileBelow)) {
      return false;
    }
    const bodyTx = tx;
    const bodyTy = Math.floor((this.y + this.h - 4) / TILE_SIZE);
    return getTile(level, bodyTx, bodyTy) !== TileType.SPIKE;
  }

  private applyGroundPhysics(ctx: EnemyUpdateContext): boolean {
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
    this.grounded = res.grounded;
    return res.hitX;
  }
}
