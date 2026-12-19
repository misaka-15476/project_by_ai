// Deterministic Chrono-Echo recorder, TypedArray playback, kinematic head-bounce, and slash deduplication.

import {
  ECHO_H,
  ECHO_MAX_FRAMES,
  ECHO_W,
  type EchoState,
  type EchoView,
  type GameEvent,
  type PlayerAnimState,
  type Rect,
} from '../core/contracts';
import type { Hasher } from '../core/hash';
import type { PlayerController } from './player';

export interface EchoSlashHitbox {
  readonly active: boolean;
  readonly rect: Rect;
  readonly dirX: number;
  readonly dirY: number;
  readonly eventId: number;
  readonly owner: 'echo';
}

const ANIM_TABLE: readonly PlayerAnimState[] = [
  'idle',
  'run',
  'jump',
  'fall',
  'wall',
  'dash',
  'slash',
  'dead',
];

const ECHO_MIN_RECORD_FRAMES = 6;
const ECHO_HOLD_TICKS = 300; // 2.5s hold at final pose after playback completes
const ECHO_BOUNCE_COOLDOWN_TICKS = 18;
const ECHO_PATH_STRIDE = 6;

const SLASH_REACH_W = 48;
const SLASH_REACH_H = 44;

function encodeAnim(anim: PlayerAnimState): number {
  const idx = ANIM_TABLE.indexOf(anim);
  return idx >= 0 ? idx : 0;
}

function decodeAnim(code: number): PlayerAnimState {
  return ANIM_TABLE[code] ?? 'idle';
}

export class ChronoEchoSystem {
  private readonly bufX = new Float32Array(ECHO_MAX_FRAMES);
  private readonly bufY = new Float32Array(ECHO_MAX_FRAMES);
  private readonly bufVx = new Float32Array(ECHO_MAX_FRAMES);
  private readonly bufVy = new Float32Array(ECHO_MAX_FRAMES);
  private readonly bufFacing = new Int8Array(ECHO_MAX_FRAMES);
  private readonly bufAnim = new Uint8Array(ECHO_MAX_FRAMES);
  private readonly bufSlashActive = new Uint8Array(ECHO_MAX_FRAMES);
  private readonly bufSlashDirX = new Float32Array(ECHO_MAX_FRAMES);
  private readonly bufSlashDirY = new Float32Array(ECHO_MAX_FRAMES);
  private readonly bufSlashEventId = new Int32Array(ECHO_MAX_FRAMES);

  public state: EchoState = 'idle';
  public recordCount = 0;
  public playIndex = 0;
  public x = 0;
  public y = 0;
  public prevX = 0;
  public prevY = 0;
  public vx = 0;
  public vy = 0;
  public readonly w = ECHO_W;
  public readonly h = ECHO_H;
  public facing: -1 | 1 = 1;
  public anim: PlayerAnimState = 'idle';
  public slashActive = false;
  public slashDirX = 1;
  public slashDirY = 0;
  public slashEventId = 0;
  public bounceCooldownTicks = 0;

  public readonly hitRecords = new Set<string>();

  private holdTicks = 0;
  private lastEmittedSlashEventId = -1;

  public reset(events?: GameEvent[]): void {
    if (events !== undefined && this.state !== 'idle') {
      events.push({
        type: 'echo_clear',
        x: this.x + this.w * 0.5,
        y: this.y + this.h * 0.5,
      });
    }
    this.state = 'idle';
    this.recordCount = 0;
    this.playIndex = 0;
    this.holdTicks = 0;
    this.x = 0;
    this.y = 0;
    this.prevX = 0;
    this.prevY = 0;
    this.vx = 0;
    this.vy = 0;
    this.facing = 1;
    this.anim = 'idle';
    this.slashActive = false;
    this.slashDirX = 1;
    this.slashDirY = 0;
    this.slashEventId = 0;
    this.bounceCooldownTicks = 0;
    this.lastEmittedSlashEventId = -1;
    this.hitRecords.clear();
  }

  public handleToggle(player: PlayerController, events: GameEvent[]): void {
    if (!player.alive) {
      return;
    }

    if (this.state === 'idle') {
      this.startRecording(player, events);
    } else if (this.state === 'recording') {
      if (this.recordCount >= ECHO_MIN_RECORD_FRAMES) {
        this.spawnEcho(events);
      } else {
        this.state = 'idle';
        this.recordCount = 0;
        this.playIndex = 0;
        this.holdTicks = 0;
        events.push({
          type: 'echo_clear',
          x: player.x + player.w * 0.5,
          y: player.y + player.h * 0.5,
        });
      }
    } else {
      // Active: clear current Echo and immediately start recording a new one.
      events.push({
        type: 'echo_clear',
        x: this.x + this.w * 0.5,
        y: this.y + this.h * 0.5,
      });
      this.slashActive = false;
      this.startRecording(player, events);
    }
  }

  public recordFrame(player: PlayerController, events: GameEvent[]): void {
    if (this.state !== 'recording' || !player.alive) {
      return;
    }
    if (this.recordCount >= ECHO_MAX_FRAMES) {
      this.spawnEcho(events);
      return;
    }

    const idx = this.recordCount;
    this.bufX[idx] = player.x;
    this.bufY[idx] = player.y;
    this.bufVx[idx] = player.vx;
    this.bufVy[idx] = player.vy;
    this.bufFacing[idx] = player.facing;
    this.bufAnim[idx] = encodeAnim(player.anim);
    this.bufSlashActive[idx] = player.slashTicks > 0 ? 1 : 0;
    this.bufSlashDirX[idx] = player.slashDirX;
    this.bufSlashDirY[idx] = player.slashDirY;
    this.bufSlashEventId[idx] = player.slashEventId;

    this.recordCount++;

    if (this.recordCount >= ECHO_MAX_FRAMES) {
      this.spawnEcho(events);
    }
  }

  public stepPlayback(events: GameEvent[]): void {
    if (this.bounceCooldownTicks > 0) {
      this.bounceCooldownTicks--;
    }

    if (this.state !== 'active') {
      return;
    }

    this.prevX = this.x;
    this.prevY = this.y;

    if (this.playIndex < this.recordCount) {
      const idx = this.playIndex;
      this.applyFrame(idx);

      if (
        this.slashActive &&
        this.slashEventId > 0 &&
        this.slashEventId !== this.lastEmittedSlashEventId
      ) {
        this.lastEmittedSlashEventId = this.slashEventId;
        events.push({
          type: 'slash',
          x: this.x + this.w * 0.5,
          y: this.y + this.h * 0.5,
          dirX: this.slashDirX,
          dirY: this.slashDirY,
          fromEcho: true,
        });
      }

      this.playIndex++;
    } else {
      // Hold final recorded pose as a static violet holo-anchor for 2.5s.
      this.vx = 0;
      this.vy = 0;
      this.slashActive = false;
      this.anim = 'idle';
      this.holdTicks++;

      if (this.holdTicks > ECHO_HOLD_TICKS) {
        events.push({
          type: 'echo_clear',
          x: this.x + this.w * 0.5,
          y: this.y + this.h * 0.5,
        });
        this.state = 'idle';
        this.playIndex = 0;
        this.holdTicks = 0;
        this.slashActive = false;
        this.lastEmittedSlashEventId = -1;
        this.hitRecords.clear();
      }
    }
  }

  public checkHeadBounce(player: PlayerController, events: GameEvent[]): boolean {
    if (
      this.state !== 'active' ||
      this.bounceCooldownTicks > 0 ||
      !player.alive ||
      player.vy <= 0
    ) {
      return false;
    }

    const horizOverlap =
      player.x + player.w > this.x - 4 && player.x < this.x + this.w + 4;
    if (!horizOverlap) {
      return false;
    }

    const prevRel = (player.prevY + player.h) - this.prevY;
    const currRel = (player.y + player.h) - this.y;
    const verticalCross = prevRel <= 8 && currRel >= -4;
    if (!verticalCross) {
      return false;
    }

    this.bounceCooldownTicks = ECHO_BOUNCE_COOLDOWN_TICKS;
    if (player.y + player.h > this.y) {
      player.y = this.y - player.h;
    }
    player.applyEchoBounce();

    events.push({
      type: 'echo_bounce',
      x: this.x + this.w * 0.5,
      y: this.y,
    });

    return true;
  }

  public canHitTarget(eventId: number, targetId: string): boolean {
    return !this.hitRecords.has(`${eventId}:${targetId}`);
  }

  public markTargetHit(eventId: number, targetId: string): void {
    this.hitRecords.add(`${eventId}:${targetId}`);
  }

  public getRect(): Rect {
    return {
      x: this.x,
      y: this.y,
      w: this.w,
      h: this.h,
    };
  }

  public getSlashHitbox(): EchoSlashHitbox {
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
      active: this.state === 'active' && this.slashActive,
      rect,
      dirX: this.slashDirX,
      dirY: this.slashDirY,
      eventId: this.slashEventId,
      owner: 'echo',
    };
  }

  public hashInto(h: Hasher): void {
    h.string(this.state)
      .int(this.recordCount)
      .int(this.playIndex)
      .int(this.holdTicks)
      .float(this.x)
      .float(this.y)
      .float(this.vx)
      .float(this.vy)
      .int(this.facing)
      .string(this.anim)
      .bool(this.slashActive)
      .float(this.slashDirX)
      .float(this.slashDirY)
      .int(this.slashEventId)
      .int(this.bounceCooldownTicks)
      .int(this.lastEmittedSlashEventId)
      .int(this.hitRecords.size);
  }

  public toView(): EchoView {
    const recordingPath: Array<{ readonly x: number; readonly y: number }> = [];
    if (this.state === 'recording' || this.state === 'active') {
      for (let i = 0; i < this.recordCount; i += ECHO_PATH_STRIDE) {
        recordingPath.push({
          x: (this.bufX[i] ?? 0) + this.w * 0.5,
          y: (this.bufY[i] ?? 0) + this.h * 0.5,
        });
      }
      if (this.recordCount > 0 && (this.recordCount - 1) % ECHO_PATH_STRIDE !== 0) {
        const last = this.recordCount - 1;
        recordingPath.push({
          x: (this.bufX[last] ?? 0) + this.w * 0.5,
          y: (this.bufY[last] ?? 0) + this.h * 0.5,
        });
      }
    }

    let progress = 0;
    if (this.state === 'recording') {
      progress = this.recordCount / ECHO_MAX_FRAMES;
    } else if (this.state === 'active') {
      const total = Math.max(1, this.recordCount + ECHO_HOLD_TICKS);
      progress = Math.min(1, (this.playIndex + this.holdTicks) / total);
    }

    return {
      active: this.state === 'active',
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
      slashActive: this.state === 'active' && this.slashActive,
      slashDirX: this.slashDirX,
      slashDirY: this.slashDirY,
      progress,
      recordingPath,
    };
  }

  private startRecording(player: PlayerController, events: GameEvent[]): void {
    this.state = 'recording';
    this.recordCount = 0;
    this.playIndex = 0;
    this.holdTicks = 0;
    this.lastEmittedSlashEventId = -1;
    this.hitRecords.clear();
    events.push({
      type: 'echo_record_start',
      x: player.x + player.w * 0.5,
      y: player.y + player.h * 0.5,
    });
  }

  private spawnEcho(events: GameEvent[]): void {
    this.state = 'active';
    this.playIndex = 0;
    this.holdTicks = 0;
    this.bounceCooldownTicks = 0;
    this.lastEmittedSlashEventId = -1;
    this.hitRecords.clear();

    this.applyFrame(0);
    this.prevX = this.x;
    this.prevY = this.y;

    events.push({
      type: 'echo_spawn',
      x: this.x + this.w * 0.5,
      y: this.y + this.h * 0.5,
      frames: this.recordCount,
    });
  }

  private applyFrame(idx: number): void {
    this.x = this.bufX[idx] ?? 0;
    this.y = this.bufY[idx] ?? 0;
    this.vx = this.bufVx[idx] ?? 0;
    this.vy = this.bufVy[idx] ?? 0;
    this.facing = (this.bufFacing[idx] ?? 1) < 0 ? -1 : 1;
    this.anim = decodeAnim(this.bufAnim[idx] ?? 0);
    this.slashActive = (this.bufSlashActive[idx] ?? 0) !== 0;
    this.slashDirX = this.bufSlashDirX[idx] ?? 1;
    this.slashDirY = this.bufSlashDirY[idx] ?? 0;
    this.slashEventId = this.bufSlashEventId[idx] ?? 0;
  }
}
