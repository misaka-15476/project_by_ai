// Deterministic Celeste/Katana-Zero player movement, 8-dir dash, wall-jump, and 4-dir melee slash.

import {
  COYOTE_TICKS,
  ECHO_MAX_FRAMES,
  FIXED_DT,
  JUMP_BUFFER_TICKS,
  PLAYER_H,
  PLAYER_W,
  TILE_SIZE,
  TileType,
  type EchoState,
  type GameEvent,
  type InputFrame,
  type LevelData,
  type PlayerAnimState,
  type PlayerView,
  type Rect,
} from '../core/contracts';
import type { Hasher } from '../core/hash';
import { getTile, moveAndCollide, type SolidRect } from '../core/physics';

export interface SlashHitbox {
  readonly active: boolean;
  readonly rect: Rect;
  readonly dirX: number;
  readonly dirY: number;
  readonly eventId: number;
  readonly owner: 'player';
}

export interface PlayerDirectionOverrides {
  readonly dashMoveX?: number | undefined;
  readonly dashMoveY?: number | undefined;
  readonly slashMoveX?: number | undefined;
  readonly slashMoveY?: number | undefined;
}

const GRAVITY = 1650;
const FALL_GRAVITY_MULT = 1.25;
const MAX_FALL_SPEED = 660;
const WALL_SLIDE_MAX_FALL = 125;

const RUN_SPEED = 240;
const GROUND_ACCEL = 2600;
const GROUND_DECEL = 2800;
const AIR_ACCEL = 1800;
const AIR_DECEL = 1200;

const JUMP_VY = -595;
const JUMP_CUT_MULT = 0.48;
const JUMP_CUT_THRESHOLD = -120;
const ECHO_BOUNCE_VY = -635;

const WALL_JUMP_VX = 310;
const WALL_JUMP_VY = -550;
const WALL_JUMP_LOCK_TICKS = 12;

const DASH_SPEED = 560;
const DASH_DURATION_TICKS = 18;
const DASH_COOLDOWN_TICKS = 14;

const SLASH_DURATION_TICKS = 14;
const SLASH_COOLDOWN_TICKS = 24;
const SLASH_REACH_W = 48;
const SLASH_REACH_H = 44;

const INVULN_DURATION_TICKS = 72;
const DROP_THROUGH_TICKS = 10;

function clamp(v: number, min: number, max: number): number {
  return v < min ? min : v > max ? max : v;
}

function moveToward(current: number, target: number, maxDelta: number): number {
  if (Math.abs(target - current) <= maxDelta) {
    return target;
  }
  return current + Math.sign(target - current) * maxDelta;
}

export class PlayerController {
  public x = 0;
  public y = 0;
  public prevX = 0;
  public prevY = 0;
  public vx = 0;
  public vy = 0;
  public readonly w = PLAYER_W;
  public readonly h = PLAYER_H;
  public facing: -1 | 1 = 1;
  public anim: PlayerAnimState = 'idle';
  public hp = 3;
  public maxHp = 3;
  public grounded = false;
  public onWall: -1 | 0 | 1 = 0;
  public dashReady = true;
  public dashing = false;
  public dashTicks = 0;
  public dashCooldownTicks = 0;
  public dashDirX = 1;
  public dashDirY = 0;
  public slashTicks = 0;
  public slashCooldownTicks = 0;
  public slashDirX = 1;
  public slashDirY = 0;
  public slashAngle = 0;
  public slashEventId = 0;
  public nextSlashId = 0;
  public invulnTicks = 0;
  public alive = true;
  public coyoteTicks = 0;
  public jumpBufferTicks = 0;
  public wallJumpLockTicks = 0;
  public squashX = 1;
  public squashY = 1;
  public lastCornerNudge = false;

  private jumpCutAllowed = false;
  private dropThroughTicks = 0;

  constructor(spawnX: number, spawnY: number) {
    this.reset(spawnX, spawnY);
  }

  public reset(spawnX: number, spawnY: number): void {
    this.x = spawnX;
    this.y = spawnY;
    this.prevX = spawnX;
    this.prevY = spawnY;
    this.vx = 0;
    this.vy = 0;
    this.facing = 1;
    this.anim = 'idle';
    this.hp = this.maxHp;
    this.grounded = false;
    this.onWall = 0;
    this.dashReady = true;
    this.dashing = false;
    this.dashTicks = 0;
    this.dashCooldownTicks = 0;
    this.dashDirX = 1;
    this.dashDirY = 0;
    this.slashTicks = 0;
    this.slashCooldownTicks = 0;
    this.slashDirX = 1;
    this.slashDirY = 0;
    this.slashAngle = 0;
    this.slashEventId = 0;
    this.nextSlashId = 0;
    this.invulnTicks = 0;
    this.alive = true;
    this.coyoteTicks = 0;
    this.jumpBufferTicks = 0;
    this.wallJumpLockTicks = 0;
    this.squashX = 1;
    this.squashY = 1;
    this.lastCornerNudge = false;
    this.jumpCutAllowed = false;
    this.dropThroughTicks = 0;
  }

  public step(
    input: InputFrame,
    level: LevelData,
    closedGates: readonly SolidRect[],
    events: GameEvent[],
    slowScale = 1,
    directionOverrides?: PlayerDirectionOverrides,
  ): void {
    this.prevX = this.x;
    this.prevY = this.y;
    this.lastCornerNudge = false;

    // Smooth squash & stretch recovery.
    this.squashX += (1 - this.squashX) * 0.2;
    this.squashY += (1 - this.squashY) * 0.2;
    if (Math.abs(1 - this.squashX) < 0.005) {
      this.squashX = 1;
    }
    if (Math.abs(1 - this.squashY) < 0.005) {
      this.squashY = 1;
    }

    if (!this.alive) {
      this.anim = 'dead';
      return;
    }

    const scale = clamp(slowScale, 0.05, 1);
    const dt = FIXED_DT * scale;

    if (this.invulnTicks > 0) {
      this.invulnTicks--;
    }
    if (this.dashCooldownTicks > 0) {
      this.dashCooldownTicks--;
    }
    if (this.slashTicks > 0) {
      this.slashTicks--;
    }
    if (this.slashCooldownTicks > 0) {
      this.slashCooldownTicks--;
    }
    if (this.wallJumpLockTicks > 0) {
      this.wallJumpLockTicks--;
    }
    if (this.dropThroughTicks > 0) {
      this.dropThroughTicks--;
    }

    if (this.grounded) {
      this.coyoteTicks = COYOTE_TICKS;
    } else if (this.coyoteTicks > 0) {
      this.coyoteTicks--;
    }

    if (input.jumpPressed) {
      this.jumpBufferTicks = JUMP_BUFFER_TICKS;
    } else if (this.jumpBufferTicks > 0) {
      this.jumpBufferTicks--;
    }

    const moveX = clamp(input.moveX, -1, 1);
    const moveY = clamp(input.moveY, -1, 1);

    if (!this.dashing && this.wallJumpLockTicks === 0) {
      if (moveX > 0.1) {
        this.facing = 1;
      } else if (moveX < -0.1) {
        this.facing = -1;
      }
    }

    // Melee slash trigger (4-way directional support).
    if (input.slashPressed && this.slashCooldownTicks === 0) {
      const slashX =
        directionOverrides?.slashMoveX !== undefined
          ? clamp(directionOverrides.slashMoveX, -1, 1)
          : moveX;
      const slashY =
        directionOverrides?.slashMoveY !== undefined
          ? clamp(directionOverrides.slashMoveY, -1, 1)
          : moveY;
      let dirX = 0;
      let dirY = 0;
      if (slashY < -0.5 && Math.abs(slashY) >= Math.abs(slashX)) {
        dirY = -1;
      } else if (slashY > 0.5 && Math.abs(slashY) >= Math.abs(slashX)) {
        dirY = 1;
      } else if (slashX > 0.1) {
        dirX = 1;
      } else if (slashX < -0.1) {
        dirX = -1;
      } else {
        dirX = this.facing;
      }

      this.slashDirX = dirX;
      this.slashDirY = dirY;
      this.slashAngle = Math.atan2(dirY, dirX);
      this.slashTicks = SLASH_DURATION_TICKS;
      this.slashCooldownTicks = SLASH_COOLDOWN_TICKS;
      this.nextSlashId++;
      this.slashEventId = this.nextSlashId;

      events.push({
        type: 'slash',
        x: this.x + this.w * 0.5,
        y: this.y + this.h * 0.5,
        dirX,
        dirY,
        fromEcho: false,
      });
    }

    // 8-direction dash trigger.
    if (
      input.dashPressed &&
      this.dashReady &&
      this.dashCooldownTicks === 0 &&
      !this.dashing
    ) {
      const dashX =
        directionOverrides?.dashMoveX !== undefined
          ? clamp(directionOverrides.dashMoveX, -1, 1)
          : moveX;
      const dashY =
        directionOverrides?.dashMoveY !== undefined
          ? clamp(directionOverrides.dashMoveY, -1, 1)
          : moveY;
      let dx = dashX > 0.2 ? 1 : dashX < -0.2 ? -1 : 0;
      let dy = dashY > 0.2 ? 1 : dashY < -0.2 ? -1 : 0;
      if (dx === 0 && dy === 0) {
        dx = this.facing;
        dy = 0;
      }
      if (dx !== 0 && dy !== 0) {
        const inv = 1 / Math.SQRT2;
        dx *= inv;
        dy *= inv;
      }

      this.dashing = true;
      this.dashReady = false;
      this.dashTicks = DASH_DURATION_TICKS;
      this.dashDirX = dx;
      this.dashDirY = dy;
      if (dx > 0.1) {
        this.facing = 1;
      } else if (dx < -0.1) {
        this.facing = -1;
      }

      this.vx = dx * DASH_SPEED;
      this.vy = dy * DASH_SPEED;
      this.coyoteTicks = 0;
      this.jumpCutAllowed = false;

      if (Math.abs(dx) >= Math.abs(dy)) {
        this.squashX = 1.35;
        this.squashY = 0.72;
      } else {
        this.squashX = 0.72;
        this.squashY = 1.35;
      }

      events.push({
        type: 'dash',
        x: this.x + this.w * 0.5,
        y: this.y + this.h * 0.5,
        dirX: dx,
        dirY: dy,
      });
    }

    if (this.dashing) {
      this.vx = this.dashDirX * DASH_SPEED;
      this.vy = this.dashDirY * DASH_SPEED;
      this.dashTicks--;
      if (this.dashTicks <= 0) {
        this.dashing = false;
        this.dashCooldownTicks = DASH_COOLDOWN_TICKS;
        this.vx *= 0.55;
        if (this.vy < 0) {
          this.vy *= 0.5;
        }
      }
    } else {
      // Drop through one-way platform when holding down + pressing jump on a one-way ledge.
      let droppedThrough = false;
      if (
        this.grounded &&
        moveY > 0.65 &&
        input.jumpPressed &&
        this.isStandingOnlyOnOneWay(level, closedGates)
      ) {
        this.dropThroughTicks = DROP_THROUGH_TICKS;
        this.grounded = false;
        this.coyoteTicks = 0;
        this.jumpBufferTicks = 0;
        this.y += 2;
        droppedThrough = true;
      }

      // Jump & wall-jump resolution.
      if (!droppedThrough && this.jumpBufferTicks > 0) {
        if (this.coyoteTicks > 0) {
          this.vy = JUMP_VY;
          this.grounded = false;
          this.coyoteTicks = 0;
          this.jumpBufferTicks = 0;
          this.jumpCutAllowed = true;
          this.squashX = 0.76;
          this.squashY = 1.28;
          events.push({
            type: 'jump',
            x: this.x + this.w * 0.5,
            y: this.y + this.h,
          });
        } else if (this.onWall !== 0) {
          const wallDir = this.onWall;
          this.vx = -wallDir * WALL_JUMP_VX;
          this.vy = WALL_JUMP_VY;
          this.facing = (-wallDir) as -1 | 1;
          this.wallJumpLockTicks = WALL_JUMP_LOCK_TICKS;
          this.jumpBufferTicks = 0;
          this.jumpCutAllowed = true;
          this.squashX = 0.78;
          this.squashY = 1.26;
          events.push({
            type: 'wall_jump',
            x: this.x + (wallDir === 1 ? this.w : 0),
            y: this.y + this.h * 0.5,
            wallDir,
          });
        }
      }

      // Variable jump height cut on early release.
      if (!input.jumpHeld && this.jumpCutAllowed && this.vy < JUMP_CUT_THRESHOLD) {
        this.vy *= JUMP_CUT_MULT;
        this.jumpCutAllowed = false;
      }

      // Horizontal acceleration & deceleration.
      if (this.wallJumpLockTicks === 0) {
        const targetVx = moveX * RUN_SPEED;
        const accelerating =
          Math.abs(moveX) > 0.05 &&
          (Math.sign(moveX) === Math.sign(this.vx) || Math.abs(this.vx) < 1);
        const rate = this.grounded
          ? accelerating
            ? GROUND_ACCEL
            : GROUND_DECEL
          : accelerating
            ? AIR_ACCEL
            : AIR_DECEL;
        this.vx = moveToward(this.vx, targetVx, rate * dt);
      }

      // Gravity & wall-slide cap.
      const grav = this.vy > 0 ? GRAVITY * FALL_GRAVITY_MULT : GRAVITY;
      this.vy += grav * dt;

      if (
        !this.grounded &&
        this.onWall !== 0 &&
        this.vy > 0 &&
        moveX * this.onWall >= -0.1
      ) {
        if (this.vy > WALL_SLIDE_MAX_FALL) {
          this.vy = WALL_SLIDE_MAX_FALL;
        }
      } else if (this.vy > MAX_FALL_SPEED) {
        this.vy = MAX_FALL_SPEED;
      }
    }

    const wasGrounded = this.grounded;
    const preImpactVy = this.vy;
    const dropOneWay = this.dropThroughTicks > 0 || (!this.grounded && moveY > 0.65);

    const result = moveAndCollide(
      level,
      closedGates,
      { x: this.x, y: this.y, w: this.w, h: this.h },
      this.vx,
      this.vy,
      dt,
      dropOneWay,
    );

    this.x = result.x;
    this.y = result.y;
    this.vx = result.vx;
    this.vy = result.vy;
    this.grounded = result.grounded;
    this.onWall = result.onWall;
    this.lastCornerNudge = result.cornerCorrected;

    if (this.grounded) {
      this.jumpCutAllowed = false;
      if (!this.dashing) {
        this.dashReady = true;
      }
      if (!wasGrounded) {
        const intensity = clamp(preImpactVy / MAX_FALL_SPEED, 0.15, 1);
        this.squashX = 1 + 0.25 * intensity;
        this.squashY = 1 - 0.22 * intensity;
        events.push({
          type: 'land',
          x: this.x + this.w * 0.5,
          y: this.y + this.h,
          intensity,
        });
      }
    }

    if (result.hitCeiling) {
      this.jumpCutAllowed = false;
    }

    this.updateAnimState();
  }

  public getRect(): Rect {
    return {
      x: this.x,
      y: this.y,
      w: this.w,
      h: this.h,
    };
  }

  public getSlashHitbox(): SlashHitbox {
    const cx = this.x + this.w * 0.5;
    const cy = this.y + this.h * 0.5;
    let rect: Rect;

    if (Math.abs(this.slashDirX) >= Math.abs(this.slashDirY)) {
      if (this.slashDirX >= 0) {
        rect = {
          x: this.x + this.w * 0.35,
          y: cy - SLASH_REACH_H * 0.5,
          w: SLASH_REACH_W,
          h: SLASH_REACH_H,
        };
      } else {
        rect = {
          x: this.x + this.w * 0.65 - SLASH_REACH_W,
          y: cy - SLASH_REACH_H * 0.5,
          w: SLASH_REACH_W,
          h: SLASH_REACH_H,
        };
      }
    } else if (this.slashDirY < 0) {
      rect = {
        x: cx - SLASH_REACH_H * 0.5,
        y: this.y + this.h * 0.65 - SLASH_REACH_W,
        w: SLASH_REACH_H,
        h: SLASH_REACH_W,
      };
    } else {
      rect = {
        x: cx - SLASH_REACH_H * 0.5,
        y: this.y + this.h * 0.35,
        w: SLASH_REACH_H,
        h: SLASH_REACH_W,
      };
    }

    return {
      active: this.alive && this.slashTicks > 0,
      rect,
      dirX: this.slashDirX,
      dirY: this.slashDirY,
      eventId: this.slashEventId,
      owner: 'player',
    };
  }

  public refreshDash(): void {
    this.dashReady = true;
    this.dashCooldownTicks = 0;
  }

  public applyEchoBounce(): void {
    this.vy = ECHO_BOUNCE_VY;
    this.grounded = false;
    this.dashReady = true;
    this.dashing = false;
    this.dashTicks = 0;
    this.coyoteTicks = 0;
    this.jumpCutAllowed = false;
    this.squashX = 0.72;
    this.squashY = 1.34;
    this.updateAnimState();
  }

  public damage(amount: number, events: GameEvent[], knockX?: number): boolean {
    if (!this.alive || this.invulnTicks > 0 || amount <= 0) {
      return false;
    }

    this.hp = Math.max(0, this.hp - amount);
    if (this.hp <= 0) {
      this.kill(events);
      return true;
    }

    this.invulnTicks = INVULN_DURATION_TICKS;
    this.dashing = false;
    this.dashTicks = 0;
    if (knockX !== undefined && knockX !== 0) {
      this.vx = Math.sign(knockX) * 260;
    }
    this.vy = Math.min(this.vy, -240);
    this.squashX = 1.25;
    this.squashY = 0.78;

    events.push({
      type: 'player_hit',
      x: this.x + this.w * 0.5,
      y: this.y + this.h * 0.5,
      intensity: clamp(amount / this.maxHp, 0.25, 1),
    });

    return false;
  }

  public kill(events: GameEvent[]): void {
    if (!this.alive) {
      return;
    }
    this.alive = false;
    this.hp = 0;
    this.vx = 0;
    this.vy = 0;
    this.dashing = false;
    this.dashTicks = 0;
    this.slashTicks = 0;
    this.anim = 'dead';
    events.push({
      type: 'player_die',
      x: this.x + this.w * 0.5,
      y: this.y + this.h * 0.5,
    });
  }

  public hashInto(h: Hasher): void {
    h.float(this.x)
      .float(this.y)
      .float(this.vx)
      .float(this.vy)
      .int(this.facing)
      .string(this.anim)
      .int(this.hp)
      .bool(this.grounded)
      .int(this.onWall)
      .bool(this.dashReady)
      .bool(this.dashing)
      .int(this.dashTicks)
      .int(this.dashCooldownTicks)
      .float(this.dashDirX)
      .float(this.dashDirY)
      .int(this.slashTicks)
      .int(this.slashCooldownTicks)
      .float(this.slashDirX)
      .float(this.slashDirY)
      .int(this.slashEventId)
      .int(this.nextSlashId)
      .int(this.invulnTicks)
      .bool(this.alive)
      .int(this.coyoteTicks)
      .int(this.jumpBufferTicks)
      .int(this.wallJumpLockTicks)
      .bool(this.jumpCutAllowed)
      .int(this.dropThroughTicks);
  }

  public toView(echoState: EchoState, echoRecordTicks: number): PlayerView {
    return {
      x: this.x,
      y: this.y,
      prevX: this.prevX,
      prevY: this.prevY,
      vx: this.vx,
      vy: this.vy,
      w: this.w,
      h: this.h,
      facing: this.facing,
      anim: this.anim,
      hp: this.hp,
      maxHp: this.maxHp,
      grounded: this.grounded,
      onWall: this.onWall,
      dashReady: this.dashReady,
      dashing: this.dashing,
      dashDirX: this.dashDirX,
      dashDirY: this.dashDirY,
      slashTimer: this.slashTicks * FIXED_DT,
      slashDirX: this.slashDirX,
      slashDirY: this.slashDirY,
      slashAngle: this.slashAngle,
      invulnTimer: this.invulnTicks * FIXED_DT,
      alive: this.alive,
      echoState,
      echoRecordTicks,
      echoMaxTicks: ECHO_MAX_FRAMES,
      coyoteTicks: this.coyoteTicks,
      jumpBufferTicks: this.jumpBufferTicks,
      squashX: this.squashX,
      squashY: this.squashY,
    };
  }

  private updateAnimState(): void {
    if (!this.alive) {
      this.anim = 'dead';
    } else if (this.dashing) {
      this.anim = 'dash';
    } else if (this.slashTicks > 0) {
      this.anim = 'slash';
    } else if (!this.grounded && this.onWall !== 0 && this.vy > 0) {
      this.anim = 'wall';
    } else if (!this.grounded) {
      this.anim = this.vy < 0 ? 'jump' : 'fall';
    } else if (Math.abs(this.vx) > 15) {
      this.anim = 'run';
    } else {
      this.anim = 'idle';
    }
  }

  private isStandingOnlyOnOneWay(
    level: LevelData,
    closedGates: readonly SolidRect[],
  ): boolean {
    const footY = this.y + this.h;
    const footTy = Math.floor((footY + 1) / TILE_SIZE);
    const minTx = Math.floor((this.x + 1e-4) / TILE_SIZE);
    const maxTx = Math.floor((this.x + this.w - 1e-4) / TILE_SIZE);

    let hasOneWay = false;
    for (let tx = minTx; tx <= maxTx; tx++) {
      const tile = getTile(level, tx, footTy);
      if (tile === TileType.SOLID) {
        return false;
      }
      if (tile === TileType.ONEWAY) {
        hasOneWay = true;
      }
    }

    for (let i = 0; i < closedGates.length; i++) {
      const g = closedGates[i];
      if (g === undefined) {
        continue;
      }
      if (
        this.x + 1e-4 < g.x + g.w &&
        this.x + this.w - 1e-4 > g.x &&
        footY + 1 > g.y &&
        footY <= g.y + 2
      ) {
        return false;
      }
    }

    return hasOneWay;
  }
}
