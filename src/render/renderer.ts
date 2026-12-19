// Cyber-Ink Canvas2D renderer for CHRONO-ECHO // 时序回响.
// Pure presentation layer: never mutates WorldView or simulation RNG.

import {
  TILE_SIZE,
  TileType,
  type BossView,
  type BulletView,
  type CheckpointView,
  type CrystalView,
  type EchoView,
  type EditorTool,
  type EnemyView,
  type GameEvent,
  type GateView,
  type HintDef,
  type LevelData,
  type PlateView,
  type PlayerView,
  type WorldView,
} from '../core/contracts';
import { VfxSystem } from './vfx';
import { renderXRayOverlay } from './xray';

import { GHOST_INTERVAL, type GhostPoint } from '../core/contracts';

export interface RenderOptions {
  ghost?: readonly GhostPoint[];
  showXRay: boolean;
  editorMode: boolean;
  editorTool: EditorTool;
  hoverTile: { tx: number; ty: number } | null;
}

interface ScarfNode {
  x: number;
  y: number;
  oldX: number;
  oldY: number;
}

interface RainStreak {
  x: number; // normalized [0, 1]
  y: number; // normalized [0, 1]
  len: number;
  speed: number;
  alpha: number;
  layer: number;
}

const SCARF_NODES = 6;
const SCARF_SEG_LEN = 5.4;
const LOOKAHEAD_PX = 70;
const RAIN_COUNT = 68;

function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

function clamp(v: number, min: number, max: number): number {
  return v < min ? min : v > max ? max : v;
}

function tileHash(tx: number, ty: number): number {
  let h = Math.imul(tx, 374761393) ^ Math.imul(ty, 668265263);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967295;
}

function createScarfChain(): ScarfNode[] {
  const nodes: ScarfNode[] = [];
  for (let i = 0; i < SCARF_NODES; i++) {
    nodes.push({ x: 0, y: 0, oldX: 0, oldY: 0 });
  }
  return nodes;
}

function createRainStreaks(): RainStreak[] {
  const streaks: RainStreak[] = [];
  for (let i = 0; i < RAIN_COUNT; i++) {
    const layer = i % 3;
    streaks.push({
      x: Math.random(),
      y: Math.random(),
      len: 14 + layer * 9 + Math.random() * 12,
      speed: 0.42 + layer * 0.22 + Math.random() * 0.16,
      alpha: 0.08 + layer * 0.045,
      layer,
    });
  }
  return streaks;
}

export class GameRenderer {
  private readonly canvas: HTMLCanvasElement;
  private readonly ctx: CanvasRenderingContext2D;
  private readonly vfx: VfxSystem;

  private dpr = 1;
  private viewW = 960;
  private viewH = 540;

  // Critically-damped camera state
  private camX = 0;
  private camY = 0;
  private camVelX = 0;
  private camVelY = 0;
  private lookAheadX = LOOKAHEAD_PX;
  private cameraInitialized = false;
  private lastLevelId = '';

  // Trauma-based screen shake & hitstop/parry screen FX
  private trauma = 0;
  private shakeX = 0;
  private shakeY = 0;
  private visualTime = 0;
  private parryVignette = 0;
  private hurtVignette = 0;
  private impactFlash = 0;
  private dashAfterimageTimer = 0;

  // Purely visual Verlet scarf chains (6 nodes each)
  private readonly playerScarf: ScarfNode[];
  private readonly echoScarf: ScarfNode[];
  private playerScarfReady = false;
  private echoScarfReady = false;

  // Atmospheric cyber-ink rain
  private readonly rain: RainStreak[];

  constructor(canvas: HTMLCanvasElement) {
    this.canvas = canvas;
    const ctx = canvas.getContext('2d');
    if (!ctx) {
      throw new Error('Failed to acquire 2D rendering context for GameRenderer');
    }
    this.ctx = ctx;
    this.vfx = new VfxSystem();
    this.playerScarf = createScarfChain();
    this.echoScarf = createScarfChain();
    this.rain = createRainStreaks();

    const initW = Math.max(1, canvas.clientWidth || canvas.width || 960);
    const initH = Math.max(1, canvas.clientHeight || canvas.height || 540);
    this.resize(initW, initH);
  }

  getVfx(): VfxSystem {
    return this.vfx;
  }

  getCamera(): { x: number; y: number } {
    return { x: this.camX, y: this.camY };
  }

  resize(widthCssPx: number, heightCssPx: number): void {
    const w = Math.max(1, Math.round(widthCssPx));
    const h = Math.max(1, Math.round(heightCssPx));
    this.dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.viewW = w;
    this.viewH = h;

    const targetW = Math.round(w * this.dpr);
    const targetH = Math.round(h * this.dpr);
    if (this.canvas.width !== targetW) {
      this.canvas.width = targetW;
    }
    if (this.canvas.height !== targetH) {
      this.canvas.height = targetH;
    }
    this.canvas.style.width = `${w}px`;
    this.canvas.style.height = `${h}px`;
  }

  addShake(amount: number): void {
    this.trauma = clamp(this.trauma + Math.max(0, amount), 0, 1);
  }

  onEvent(ev: GameEvent): void {
    this.vfx.onEvent(ev);

    switch (ev.type) {
      case 'parry':
        this.addShake(0.45);
        this.parryVignette = 1;
        this.impactFlash = Math.max(this.impactFlash, 0.72);
        break;
      case 'dash':
        this.addShake(0.16);
        break;
      case 'echo_bounce':
        this.addShake(0.24);
        break;
      case 'enemy_hit':
        this.addShake(0.2);
        break;
      case 'enemy_die':
        this.addShake(0.35);
        this.impactFlash = Math.max(this.impactFlash, 0.35);
        break;
      case 'shield_block':
        this.addShake(0.18);
        break;
      case 'shield_break':
        this.addShake(0.5);
        this.parryVignette = Math.max(this.parryVignette, 0.65);
        this.impactFlash = Math.max(this.impactFlash, 0.55);
        break;
      case 'boss_phase2':
        this.addShake(0.85);
        this.impactFlash = 0.9;
        break;
      case 'boss_stagger':
        this.addShake(0.55);
        this.parryVignette = Math.max(this.parryVignette, 0.75);
        break;
      case 'boss_die':
        this.addShake(1.0);
        this.impactFlash = 1.0;
        break;
      case 'player_hit':
        this.addShake(0.48);
        this.hurtVignette = 0.95;
        break;
      case 'player_die':
        this.addShake(0.7);
        this.hurtVignette = 1.0;
        break;
      default:
        break;
    }
  }

  resetCamera(view: WorldView): void {
    const p = view.player;
    this.lookAheadX = p.facing * LOOKAHEAD_PX;
    const target = this.computeCameraTarget(view, p.x + p.w * 0.5, p.y + p.h * 0.5);
    this.camX = target.x;
    this.camY = target.y;
    this.camVelX = 0;
    this.camVelY = 0;
    this.trauma = 0;
    this.shakeX = 0;
    this.shakeY = 0;
    this.cameraInitialized = true;
    this.lastLevelId = view.level.id;

    this.snapScarf(this.playerScarf, p.x + p.w * 0.5, p.y + 9, p.facing);
    this.playerScarfReady = true;
    this.echoScarfReady = false;
  }

  screenToWorld(
    clientX: number,
    clientY: number,
  ): { x: number; y: number; tx: number; ty: number } {
    const rect = this.canvas.getBoundingClientRect();
    const scaleX = rect.width > 0 ? this.viewW / rect.width : 1;
    const scaleY = rect.height > 0 ? this.viewH / rect.height : 1;
    const localX = (clientX - rect.left) * scaleX;
    const localY = (clientY - rect.top) * scaleY;
    const x = localX + this.camX;
    const y = localY + this.camY;
    return {
      x,
      y,
      tx: Math.floor(x / TILE_SIZE),
      ty: Math.floor(y / TILE_SIZE),
    };
  }

  render(
    view: WorldView,
    alpha: number,
    dt: number,
    opts: RenderOptions,
  ): void {
    const safeDt = clamp(dt, 0, 0.05);
    const t = clamp(alpha, 0, 1);

    if (!this.cameraInitialized || this.lastLevelId !== view.level.id) {
      this.resetCamera(view);
    }

    const activeDt = view.mode === 'paused' ? 0 : safeDt;
    const hitstopScale = view.hitstopTicks > 0 ? 0.25 : 1;
    this.visualTime += activeDt;

    // Interpolated player center for smooth 144Hz camera & scarf tracking
    const px = lerp(view.player.prevX, view.player.x, t);
    const py = lerp(view.player.prevY, view.player.y, t);
    const pcx = px + view.player.w * 0.5;
    const pcy = py + view.player.h * 0.5;

    // Update camera, shake, screen flashes, scarves, rain, and VFX
    this.updateCamera(view, pcx, pcy, safeDt, opts.editorMode);
    this.updateScreenFx(view, safeDt);
    if (activeDt > 0) {
      this.updateRain(activeDt);
      this.vfx.update(activeDt * hitstopScale);
      this.updateScarf(
        this.playerScarf,
        pcx - view.player.facing * 2,
        py + 9,
        view.player.vx,
        view.player.vy,
        view.player.facing,
        activeDt * hitstopScale,
        this.playerScarfReady,
      );
      this.playerScarfReady = true;

      if (view.echo.active) {
        const ex = lerp(view.echo.prevX, view.echo.x, t);
        const ey = lerp(view.echo.prevY, view.echo.y, t);
        this.updateScarf(
          this.echoScarf,
          ex + view.echo.w * 0.5 - view.echo.facing * 2,
          ey + 9,
          view.echo.vx,
          view.echo.vy,
          view.echo.facing,
          activeDt * hitstopScale,
          this.echoScarfReady,
        );
        this.echoScarfReady = true;
      } else {
        this.echoScarfReady = false;
      }

      // Subtle dash afterimage emission
      if (view.player.dashing && view.player.alive) {
        this.dashAfterimageTimer -= activeDt;
        if (this.dashAfterimageTimer <= 0) {
          this.dashAfterimageTimer = 0.032;
          this.vfx.spawnAfterimage(
            px,
            py,
            view.player.w,
            view.player.h,
            view.player.facing,
            '#22e6ff',
            0.18,
            0.38,
          );
        }
      } else {
        this.dashAfterimageTimer = 0;
      }
    }

    const drawCamX = opts.editorMode ? this.camX : this.camX + this.shakeX;
    const drawCamY = opts.editorMode ? this.camY : this.camY + this.shakeY;

    const ctx = this.ctx;
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);

    // 1. Multi-layer Cyber-Ink parallax background
    this.drawBackground(ctx, drawCamX, drawCamY);

    // 2. World-space pass
    ctx.save();
    ctx.translate(-drawCamX, -drawCamY);

    this.drawTilemap(ctx, view, drawCamX, drawCamY);
    this.drawHints(ctx, view.level.hints, drawCamX, drawCamY);
    this.drawCheckpoints(ctx, view.checkpoints);
    this.drawPlates(ctx, view.plates);
    this.drawGates(ctx, view.gates);
    this.drawCrystals(ctx, view.crystals);
    this.drawEchoRecordingPath(ctx, view.echo);

    // Entities
    this.drawEnemies(ctx, view.enemies, view.player, t);
    if (view.boss && view.boss.active && view.boss.alive) {
      this.drawBoss(ctx, view.boss, t);
    }
    if (opts.ghost) {
      const frame = Math.max(0, view.tick - 1 + t) / GHOST_INTERVAL;
      const i = Math.floor(frame);
      const a = opts.ghost[i];
      if (a) {
        const b = opts.ghost[i + 1] ?? a;
        ctx.save();
        ctx.translate(lerp(a.x, b.x, frame - i) + 10, lerp(a.y, b.y, frame - i));
        ctx.fillStyle = '#ffda73';
        ctx.textAlign = 'center';
        ctx.font = 'bold 11px monospace';
        ctx.fillText('PB', 0, -6);
        ctx.scale(a.facing, 1);
        ctx.globalAlpha = 0.52;
        ctx.shadowColor = '#ffb534';
        ctx.shadowBlur = 9;
        ctx.beginPath();
        ctx.arc(2, 6, 6, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillRect(-6, 12, 12, 12);
        ctx.fillRect(-7, 24, 5, 6);
        ctx.fillRect(2, 24, 5, 6);
        ctx.fillRect(-19, 11, 14, 3);
        ctx.restore();
      }
    }
    if (view.echo.active) {
      this.drawEcho(ctx, view.echo, t);
    }
    if (view.player.alive) {
      this.drawPlayer(ctx, view.player, px, py);
    }
    this.drawBullets(ctx, view.bullets, t);

    ctx.restore();

    // 3. VFX particle & floating text pass
    this.vfx.render(ctx, drawCamX, drawCamY);

    // 4. Hitstop impact flash, parry vignette & chrono slow-mo tint
    this.drawPostScreenFx(ctx, view);

    // 5. Engineering X-Ray debug overlay
    if (opts.showXRay) {
      renderXRayOverlay(
        ctx,
        view,
        t,
        drawCamX,
        drawCamY,
        this.viewW,
        this.viewH,
      );
    }

    // 6. Editor grid & hover placement cursor
    if (opts.editorMode && opts.hoverTile) {
      this.renderEditorOverlay(
        opts.editorTool,
        opts.hoverTile.tx,
        opts.hoverTile.ty,
      );
    } else if (opts.editorMode) {
      this.drawEditorGridOnly(ctx);
    }
  }

  renderEditorOverlay(
    tool: EditorTool,
    hoverTx: number,
    hoverTy: number,
  ): void {
    const ctx = this.ctx;
    ctx.save();
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);

    this.drawEditorGridOnly(ctx);

    ctx.translate(-this.camX, -this.camY);

    const wx = hoverTx * TILE_SIZE;
    const wy = hoverTy * TILE_SIZE;
    const toolMeta = this.getEditorToolStyle(tool);

    // Multi-tile hint preview for gates (tall) & plates (wide)
    const previewW = tool === 'plate' ? TILE_SIZE * 2 : TILE_SIZE;
    const previewH = tool === 'gate' ? TILE_SIZE * 3 : TILE_SIZE;

    ctx.fillStyle = toolMeta.fill;
    ctx.fillRect(wx, wy, previewW, previewH);

    // Preview silhouette inside hovered tile
    ctx.save();
    ctx.globalAlpha = 0.85;
    switch (tool) {
      case 'solid':
        ctx.fillStyle = '#182234';
        ctx.fillRect(wx + 2, wy + 2, TILE_SIZE - 4, TILE_SIZE - 4);
        ctx.fillStyle = '#38bdf8';
        ctx.fillRect(wx + 2, wy + 2, TILE_SIZE - 4, 3);
        break;
      case 'oneway':
        ctx.fillStyle = '#10b981';
        ctx.fillRect(wx + 2, wy + 1, TILE_SIZE - 4, 6);
        break;
      case 'spike':
        ctx.fillStyle = '#ff3355';
        for (let k = 0; k < 3; k++) {
          const sx = wx + 2 + k * 9.5;
          ctx.beginPath();
          ctx.moveTo(sx, wy + TILE_SIZE - 1);
          ctx.lineTo(sx + 4.75, wy + 7);
          ctx.lineTo(sx + 9.5, wy + TILE_SIZE - 1);
          ctx.closePath();
          ctx.fill();
        }
        break;
      case 'erase':
        ctx.strokeStyle = '#ff3355';
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.moveTo(wx + 6, wy + 6);
        ctx.lineTo(wx + TILE_SIZE - 6, wy + TILE_SIZE - 6);
        ctx.moveTo(wx + TILE_SIZE - 6, wy + 6);
        ctx.lineTo(wx + 6, wy + TILE_SIZE - 6);
        ctx.stroke();
        break;
      case 'crystal':
        ctx.fillStyle = '#34d399';
        ctx.beginPath();
        ctx.moveTo(wx + 16, wy + 5);
        ctx.lineTo(wx + 25, wy + 16);
        ctx.lineTo(wx + 16, wy + 27);
        ctx.lineTo(wx + 7, wy + 16);
        ctx.closePath();
        ctx.fill();
        break;
      case 'plate':
        ctx.fillStyle = '#facc15';
        ctx.fillRect(wx + 4, wy + TILE_SIZE - 8, previewW - 8, 7);
        break;
      case 'gate':
        ctx.fillStyle = 'rgba(245, 158, 11, 0.45)';
        ctx.fillRect(wx + 10, wy + 2, 12, previewH - 4);
        break;
      default:
        ctx.fillStyle = toolMeta.stroke;
        ctx.beginPath();
        ctx.arc(wx + TILE_SIZE * 0.5, wy + TILE_SIZE * 0.5, 8, 0, Math.PI * 2);
        ctx.fill();
        break;
    }
    ctx.restore();

    // Crisp outer cursor border
    ctx.strokeStyle = toolMeta.stroke;
    ctx.lineWidth = 2;
    ctx.strokeRect(wx + 1, wy + 1, previewW - 2, previewH - 2);

    // Coordinate & tool pill badge
    const label = `${tool.toUpperCase()} (${hoverTx}, ${hoverTy})`;
    ctx.font = '600 10px ui-monospace, SFMono-Regular, Menlo, Consolas, monospace';
    const tw = Math.ceil(ctx.measureText(label).width) + 10;
    const bx = wx;
    const by = wy - 19;
    ctx.fillStyle = 'rgba(8, 10, 15, 0.88)';
    ctx.fillRect(bx, by, tw, 15);
    ctx.strokeStyle = toolMeta.stroke;
    ctx.lineWidth = 1;
    ctx.strokeRect(bx + 0.5, by + 0.5, tw - 1, 14);
    ctx.fillStyle = toolMeta.stroke;
    ctx.textAlign = 'left';
    ctx.textBaseline = 'middle';
    ctx.fillText(label, bx + 5, by + 8);

    ctx.restore();
  }

  // -------------------------------------------------------------------------
  // Camera, Shake & Verlet Scarf Helpers
  // -------------------------------------------------------------------------

  private computeCameraTarget(
    view: WorldView,
    focusX: number,
    focusY: number,
  ): { x: number; y: number } {
    const levelW = view.level.width * TILE_SIZE;
    const levelH = view.level.height * TILE_SIZE;

    const rawX = focusX + this.lookAheadX - this.viewW * 0.5;
    const rawY = focusY - this.viewH * 0.52;

    const x =
      levelW <= this.viewW
        ? (levelW - this.viewW) * 0.5
        : clamp(rawX, 0, levelW - this.viewW);
    const y =
      levelH <= this.viewH
        ? (levelH - this.viewH) * 0.5
        : clamp(rawY, 0, levelH - this.viewH);
    return { x, y };
  }

  private updateCamera(
    view: WorldView,
    pcx: number,
    pcy: number,
    dt: number,
    editorMode: boolean,
  ): void {
    const desiredLook = editorMode ? 0 : view.player.facing * LOOKAHEAD_PX;
    this.lookAheadX += (desiredLook - this.lookAheadX) * (1 - Math.exp(-6.5 * dt));

    const target = this.computeCameraTarget(view, pcx, pcy);

    // Critically damped spring (omega = 9.0 rad/s, zeta = 1.0)
    const omega = 9.0;
    const f = 1 + 2 * dt * omega;
    const oo = omega * omega;
    const hoo = dt * oo;
    const hhoo = dt * hoo;
    const detInv = 1 / (f + hhoo);

    const detX = f * this.camX + dt * this.camVelX + hhoo * target.x;
    const detVelX = this.camVelX + hoo * (target.x - this.camX);
    this.camX = detX * detInv;
    this.camVelX = detVelX * detInv;

    const detY = f * this.camY + dt * this.camVelY + hhoo * target.y;
    const detVelY = this.camVelY + hoo * (target.y - this.camY);
    this.camY = detY * detInv;
    this.camVelY = detVelY * detInv;

    // Keep bounds tight after spring integration
    const levelW = view.level.width * TILE_SIZE;
    const levelH = view.level.height * TILE_SIZE;
    if (levelW > this.viewW) {
      this.camX = clamp(this.camX, 0, levelW - this.viewW);
    }
    if (levelH > this.viewH) {
      this.camY = clamp(this.camY, 0, levelH - this.viewH);
    }

    // Trauma-based screen shake decay
    if (this.trauma > 0) {
      this.trauma = Math.max(0, this.trauma - dt * 2.35);
      const shake = this.trauma * this.trauma;
      const maxOffset = 14;
      const t = this.visualTime * 54;
      this.shakeX =
        (Math.sin(t * 1.13) * 0.65 + (Math.random() * 2 - 1) * 0.35) *
        maxOffset *
        shake;
      this.shakeY =
        (Math.cos(t * 1.47) * 0.65 + (Math.random() * 2 - 1) * 0.35) *
        maxOffset *
        shake;
    } else {
      this.shakeX = 0;
      this.shakeY = 0;
    }
  }

  private updateScreenFx(view: WorldView, dt: number): void {
    this.parryVignette = Math.max(0, this.parryVignette - dt * 2.4);
    this.hurtVignette = Math.max(0, this.hurtVignette - dt * 2.8);
    this.impactFlash = Math.max(0, this.impactFlash - dt * 5.2);
    if (view.hitstopTicks > 0) {
      this.impactFlash = Math.max(this.impactFlash, 0.32);
    }
  }

  private snapScarf(
    nodes: ScarfNode[],
    ax: number,
    ay: number,
    facing: -1 | 1,
  ): void {
    for (let i = 0; i < nodes.length; i++) {
      const n = nodes[i];
      if (!n) {
        continue;
      }
      const nx = ax - facing * i * SCARF_SEG_LEN;
      const ny = ay + i * 0.8;
      n.x = nx;
      n.y = ny;
      n.oldX = nx;
      n.oldY = ny;
    }
  }

  private updateScarf(
    nodes: ScarfNode[],
    ax: number,
    ay: number,
    vx: number,
    vy: number,
    facing: -1 | 1,
    dt: number,
    initialized: boolean,
  ): void {
    const head = nodes[0];
    if (!head) {
      return;
    }
    if (!initialized || Math.hypot(ax - head.x, ay - head.y) > 120) {
      this.snapScarf(nodes, ax, ay, facing);
      return;
    }

    head.x = ax;
    head.y = ay;
    head.oldX = ax;
    head.oldY = ay;

    const drag = 0.88;
    const windX = -facing * 165 - vx * 0.38;
    const windBaseY = 48 - vy * 0.14;
    const dtSq = dt * dt;

    for (let i = 1; i < nodes.length; i++) {
      const n = nodes[i];
      if (!n) {
        continue;
      }
      const dvx = (n.x - n.oldX) * drag;
      const dvy = (n.y - n.oldY) * drag;
      n.oldX = n.x;
      n.oldY = n.y;

      const flutter = Math.sin(this.visualTime * 11 - i * 0.95) * (55 + i * 16);
      n.x += dvx + windX * dtSq;
      n.y += dvy + (windBaseY + flutter) * dtSq;
    }

    // Distance constraints (4 iterations for silky stiffness)
    for (let iter = 0; iter < 4; iter++) {
      head.x = ax;
      head.y = ay;
      for (let i = 1; i < nodes.length; i++) {
        const prev = nodes[i - 1];
        const curr = nodes[i];
        if (!prev || !curr) {
          continue;
        }
        const dx = curr.x - prev.x;
        const dy = curr.y - prev.y;
        const dist = Math.hypot(dx, dy) || 0.001;
        const diff = (dist - SCARF_SEG_LEN) / dist;
        if (i === 1) {
          curr.x -= dx * diff;
          curr.y -= dy * diff;
        } else {
          prev.x += dx * diff * 0.35;
          prev.y += dy * diff * 0.35;
          curr.x -= dx * diff * 0.65;
          curr.y -= dy * diff * 0.65;
        }
      }
    }
  }

  private drawScarf(
    ctx: CanvasRenderingContext2D,
    nodes: readonly ScarfNode[],
    coreColor: string,
    glowColor: string,
    alpha: number,
  ): void {
    const first = nodes[0];
    if (!first || nodes.length < 2) {
      return;
    }

    ctx.save();
    ctx.globalAlpha = alpha;
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';

    // Outer neon-ink glow ribbon
    for (let i = 1; i < nodes.length; i++) {
      const a = nodes[i - 1];
      const b = nodes[i];
      if (!a || !b) {
        continue;
      }
      const taper = 1 - i / (nodes.length + 0.6);
      ctx.strokeStyle = glowColor;
      ctx.lineWidth = Math.max(1.5, 6.2 * taper);
      ctx.beginPath();
      ctx.moveTo(a.x, a.y);
      ctx.lineTo(b.x, b.y);
      ctx.stroke();

      ctx.strokeStyle = coreColor;
      ctx.lineWidth = Math.max(1, 3.0 * taper);
      ctx.beginPath();
      ctx.moveTo(a.x, a.y);
      ctx.lineTo(b.x, b.y);
      ctx.stroke();
    }
    ctx.restore();
  }

  private updateRain(dt: number): void {
    for (let i = 0; i < this.rain.length; i++) {
      const r = this.rain[i];
      if (!r) {
        continue;
      }
      r.y += r.speed * dt;
      r.x -= r.speed * 0.22 * dt;
      if (r.y > 1.08) {
        r.y -= 1.16;
        r.x = Math.random();
      }
      if (r.x < -0.05) {
        r.x += 1.1;
      }
    }
  }

  // -------------------------------------------------------------------------
  // Background & Parallax Layers
  // -------------------------------------------------------------------------

  private drawBackground(
    ctx: CanvasRenderingContext2D,
    camX: number,
    camY: number,
  ): void {
    const w = this.viewW;
    const h = this.viewH;

    // Ink-black vertical gradient (#080a0f -> #101622 -> #0b0d14)
    const sky = ctx.createLinearGradient(0, 0, 0, h);
    sky.addColorStop(0, '#080a0f');
    sky.addColorStop(0.56, '#101622');
    sky.addColorStop(1, '#0b0d14');
    ctx.fillStyle = sky;
    ctx.fillRect(0, 0, w, h);

    // Soft moon / data-sun halo disc behind horizon
    const moonX = w * 0.72 - ((camX * 0.03) % (w * 0.4));
    const moonY = h * 0.27 - clamp(camY * 0.02, -40, 40);
    const moonR = Math.min(w, h) * 0.14;

    const halo = ctx.createRadialGradient(
      moonX,
      moonY,
      moonR * 0.2,
      moonX,
      moonY,
      moonR * 2.8,
    );
    halo.addColorStop(0, 'rgba(56, 189, 248, 0.22)');
    halo.addColorStop(0.42, 'rgba(34, 211, 238, 0.08)');
    halo.addColorStop(1, 'rgba(8, 10, 15, 0)');
    ctx.fillStyle = halo;
    ctx.beginPath();
    ctx.arc(moonX, moonY, moonR * 2.8, 0, Math.PI * 2);
    ctx.fill();

    // Pale ink-moon core disc
    ctx.fillStyle = 'rgba(226, 244, 255, 0.14)';
    ctx.beginPath();
    ctx.arc(moonX, moonY, moonR, 0, Math.PI * 2);
    ctx.fill();

    // Subtle concentric orbital data rings around moon
    ctx.save();
    ctx.strokeStyle = 'rgba(125, 211, 252, 0.18)';
    ctx.lineWidth = 1;
    ctx.setLineDash([8, 6]);
    ctx.beginPath();
    ctx.arc(
      moonX,
      moonY,
      moonR * 1.24,
      this.visualTime * 0.08,
      this.visualTime * 0.08 + Math.PI * 1.65,
    );
    ctx.stroke();
    ctx.setLineDash([]);
    ctx.strokeStyle = 'rgba(192, 132, 252, 0.12)';
    ctx.beginPath();
    ctx.arc(moonX, moonY, moonR * 1.48, 0, Math.PI * 2);
    ctx.stroke();
    ctx.restore();

    // Far hazy ink mountain range (parallax 0.08)
    this.drawMountainLayer(
      ctx,
      camX * 0.08,
      h * 0.72,
      h * 0.22,
      260,
      '#0e1420',
      'rgba(56, 189, 248, 0.08)',
      1.3,
    );

    // Mid hazy ink mountain range (parallax 0.16)
    this.drawMountainLayer(
      ctx,
      camX * 0.16,
      h * 0.81,
      h * 0.17,
      190,
      '#0b101a',
      'rgba(34, 230, 255, 0.06)',
      2.7,
    );

    // Glowing neon cyber-pagoda silhouettes (parallax 0.26)
    this.drawPagodaLayer(ctx, camX * 0.26, h);

    // Drifting diagonal neon-ink rain streaks
    ctx.save();
    ctx.lineWidth = 1;
    for (let i = 0; i < this.rain.length; i++) {
      const r = this.rain[i];
      if (!r) {
        continue;
      }
      const rx = r.x * w;
      const ry = r.y * h;
      ctx.strokeStyle =
        r.layer === 2
          ? `rgba(125, 211, 252, ${r.alpha})`
          : `rgba(148, 163, 184, ${r.alpha})`;
      ctx.beginPath();
      ctx.moveTo(rx, ry);
      ctx.lineTo(rx - r.len * 0.24, ry + r.len);
      ctx.stroke();
    }
    ctx.restore();
  }

  private drawMountainLayer(
    ctx: CanvasRenderingContext2D,
    scrollX: number,
    baseY: number,
    amp: number,
    span: number,
    fill: string,
    ridgeGlow: string,
    seedPhase: number,
  ): void {
    const w = this.viewW;
    const h = this.viewH;
    const startIdx = Math.floor(scrollX / span) - 1;
    const endIdx = Math.ceil((scrollX + w) / span) + 1;

    ctx.beginPath();
    ctx.moveTo(-10, h + 10);
    for (let i = startIdx; i <= endIdx; i++) {
      const sx = i * span - scrollX;
      const peak =
        Math.sin(i * 1.7 + seedPhase) * 0.52 +
        Math.cos(i * 0.83 + seedPhase * 2) * 0.48;
      const sy = baseY - (peak * 0.5 + 0.5) * amp;
      ctx.lineTo(sx, sy);
    }
    ctx.lineTo(w + 10, h + 10);
    ctx.closePath();
    ctx.fillStyle = fill;
    ctx.fill();

    // Subtle mist highlight along ridge
    ctx.strokeStyle = ridgeGlow;
    ctx.lineWidth = 1.2;
    ctx.stroke();
  }

  private drawPagodaLayer(
    ctx: CanvasRenderingContext2D,
    scrollX: number,
    h: number,
  ): void {
    const spacing = 340;
    const startIdx = Math.floor(scrollX / spacing) - 1;
    const endIdx = Math.ceil((scrollX + this.viewW) / spacing) + 1;
    const groundY = h * 0.93;

    for (let i = startIdx; i <= endIdx; i++) {
      const hash = tileHash(i, 91);
      if (hash < 0.28) {
        continue;
      }
      const cx = i * spacing - scrollX + (hash - 0.5) * 90;
      const tiers = hash > 0.68 ? 4 : 3;
      const baseW = 54 + (hash * 22);
      const tierH = 22;
      const totalH = tiers * tierH + 26;
      const baseY = groundY;

      // Faint vertical cyber light pillar behind pagoda
      const pillar = ctx.createLinearGradient(cx, baseY - totalH - 60, cx, baseY);
      pillar.addColorStop(0, 'rgba(34, 230, 255, 0)');
      pillar.addColorStop(1, 'rgba(34, 230, 255, 0.055)');
      ctx.fillStyle = pillar;
      ctx.fillRect(cx - baseW * 0.22, baseY - totalH - 60, baseW * 0.44, totalH + 60);

      // Pagoda tiers from bottom up
      for (let t = 0; t < tiers; t++) {
        const tw = baseW * (1 - t * 0.16);
        const yBot = baseY - t * tierH;
        const yTop = yBot - tierH;

        ctx.fillStyle = '#090d16';
        ctx.fillRect(cx - tw * 0.36, yTop, tw * 0.72, tierH);

        // Swept cyber-pagoda eaves
        ctx.beginPath();
        ctx.moveTo(cx - tw * 0.66, yTop + 4);
        ctx.quadraticCurveTo(cx - tw * 0.42, yTop + 6, cx - tw * 0.36, yTop - 3);
        ctx.lineTo(cx + tw * 0.36, yTop - 3);
        ctx.quadraticCurveTo(cx + tw * 0.42, yTop + 6, cx + tw * 0.66, yTop + 4);
        ctx.lineTo(cx + tw * 0.56, yTop + 8);
        ctx.lineTo(cx - tw * 0.56, yTop + 8);
        ctx.closePath();
        ctx.fillStyle = '#0d1422';
        ctx.fill();

        // Neon eave edge trim
        ctx.strokeStyle =
          t === tiers - 1
            ? 'rgba(250, 204, 21, 0.32)'
            : 'rgba(34, 230, 255, 0.22)';
        ctx.lineWidth = 1;
        ctx.beginPath();
        ctx.moveTo(cx - tw * 0.64, yTop + 5);
        ctx.lineTo(cx + tw * 0.64, yTop + 5);
        ctx.stroke();

        // Warm neon window slits
        ctx.fillStyle =
          (i + t) % 2 === 0
            ? 'rgba(34, 230, 255, 0.28)'
            : 'rgba(250, 204, 21, 0.25)';
        ctx.fillRect(cx - 3, yTop + 9, 6, 4);
      }

      // Spire antenna
      const spireBase = baseY - tiers * tierH - 3;
      ctx.strokeStyle = 'rgba(56, 189, 248, 0.32)';
      ctx.lineWidth = 1.2;
      ctx.beginPath();
      ctx.moveTo(cx, spireBase);
      ctx.lineTo(cx, spireBase - 22);
      ctx.stroke();

      ctx.fillStyle = 'rgba(255, 51, 85, 0.65)';
      ctx.beginPath();
      ctx.arc(cx, spireBase - 23, 1.8, 0, Math.PI * 2);
      ctx.fill();
    }
  }

  // -------------------------------------------------------------------------
  // Tilemap Rendering (Viewport-Culled)
  // -------------------------------------------------------------------------

  private getTile(level: LevelData, tx: number, ty: number): number {
    if (tx < 0 || ty < 0 || tx >= level.width || ty >= level.height) {
      return TileType.EMPTY;
    }
    return level.grid[ty * level.width + tx] ?? TileType.EMPTY;
  }

  private drawTilemap(
    ctx: CanvasRenderingContext2D,
    view: WorldView,
    camX: number,
    camY: number,
  ): void {
    const level = view.level;
    const minTx = Math.max(0, Math.floor(camX / TILE_SIZE) - 1);
    const maxTx = Math.min(
      level.width - 1,
      Math.ceil((camX + this.viewW) / TILE_SIZE) + 1,
    );
    const minTy = Math.max(0, Math.floor(camY / TILE_SIZE) - 1);
    const maxTy = Math.min(
      level.height - 1,
      Math.ceil((camY + this.viewH) / TILE_SIZE) + 1,
    );

    const bossAlive = view.boss !== null && view.boss.alive;

    for (let ty = minTy; ty <= maxTy; ty++) {
      for (let tx = minTx; tx <= maxTx; tx++) {
        const tile = this.getTile(level, tx, ty);
        if (tile === TileType.EMPTY) {
          continue;
        }
        const wx = tx * TILE_SIZE;
        const wy = ty * TILE_SIZE;

        switch (tile) {
          case TileType.SOLID:
            this.drawSolidTile(ctx, level, tx, ty, wx, wy);
            break;
          case TileType.ONEWAY:
            this.drawOneWayTile(ctx, wx, wy);
            break;
          case TileType.SPIKE:
            this.drawSpikeTile(ctx, level, tx, ty, wx, wy);
            break;
          case TileType.GOAL:
            // Goal portal is rendered once authoritatively from view.level.goal below.
            break;
          default:
            break;
        }
      }
    }

    // Single authoritative Goal portal rendered directly from view.level.goal
    const goalTx = level.goal.tx;
    const goalTy = level.goal.ty;
    if (
      goalTx >= minTx - 1 &&
      goalTx <= maxTx + 1 &&
      goalTy >= minTy - 1 &&
      goalTy <= maxTy + 1
    ) {
      this.drawGoalTile(ctx, goalTx * TILE_SIZE, goalTy * TILE_SIZE, bossAlive);
    }
  }

  private drawSolidTile(
    ctx: CanvasRenderingContext2D,
    level: LevelData,
    tx: number,
    ty: number,
    wx: number,
    wy: number,
  ): void {
    const s = TILE_SIZE;
    const above = this.getTile(level, tx, ty - 1);
    const left = this.getTile(level, tx - 1, ty);
    const right = this.getTile(level, tx + 1, ty);
    const h = tileHash(tx, ty);

    // Obsidian ink body
    ctx.fillStyle = '#101622';
    ctx.fillRect(wx, wy, s, s);

    // Inner beveled obsidian block
    ctx.fillStyle = h > 0.5 ? '#151e2e' : '#121927';
    ctx.fillRect(wx + 2, wy + 2, s - 4, s - 4);

    // Subtle calligraphy brush/circuit line inside tile
    ctx.strokeStyle = 'rgba(148, 163, 184, 0.08)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    if (h < 0.35) {
      ctx.moveTo(wx + 5, wy + 12);
      ctx.lineTo(wx + s - 6, wy + 12);
      ctx.moveTo(wx + 12, wy + 12);
      ctx.lineTo(wx + 12, wy + s - 6);
    } else if (h < 0.7) {
      ctx.moveTo(wx + 6, wy + s - 9);
      ctx.lineTo(wx + s - 7, wy + 8);
    } else {
      ctx.moveTo(wx + 7, wy + 8);
      ctx.lineTo(wx + s - 8, wy + 8);
      ctx.lineTo(wx + s - 8, wy + s - 7);
    }
    ctx.stroke();

    // Subtle dark mortar border
    ctx.strokeStyle = 'rgba(5, 7, 12, 0.55)';
    ctx.strokeRect(wx + 0.5, wy + 0.5, s - 1, s - 1);

    // Glowing cyan/slate top rim edge where tile above is not SOLID
    if (above !== TileType.SOLID) {
      ctx.fillStyle = 'rgba(34, 230, 255, 0.16)';
      ctx.fillRect(wx, wy, s, 6);
      ctx.fillStyle = '#38bdf8';
      ctx.fillRect(wx, wy, s, 2);
      ctx.fillStyle = '#a5f3fc';
      ctx.fillRect(wx + 3, wy, s - 6, 1);
    }

    // Subtle exposed wall edge sheen (great wall-slide visual readability)
    if (left !== TileType.SOLID) {
      ctx.fillStyle = 'rgba(148, 163, 184, 0.24)';
      ctx.fillRect(wx, wy + 2, 1.5, s - 4);
    }
    if (right !== TileType.SOLID) {
      ctx.fillStyle = 'rgba(148, 163, 184, 0.24)';
      ctx.fillRect(wx + s - 1.5, wy + 2, 1.5, s - 4);
    }
  }

  private drawOneWayTile(
    ctx: CanvasRenderingContext2D,
    wx: number,
    wy: number,
  ): void {
    const s = TILE_SIZE;
    // Soft jade glow below beam
    ctx.fillStyle = 'rgba(52, 211, 153, 0.12)';
    ctx.fillRect(wx, wy + 2, s, 9);

    // Sleek dark obsidian beam core
    ctx.fillStyle = '#0f1c24';
    ctx.fillRect(wx + 1, wy + 1, s - 2, 7);

    // Glowing jade top edge
    ctx.fillStyle = '#34d399';
    ctx.fillRect(wx, wy, s, 2.5);
    ctx.fillStyle = '#a7f3d0';
    ctx.fillRect(wx + 3, wy, s - 6, 1);

    // Dashed underside emitter markings
    ctx.fillStyle = 'rgba(52, 211, 153, 0.58)';
    ctx.fillRect(wx + 3, wy + 8, 6, 1.5);
    ctx.fillRect(wx + 13, wy + 8, 6, 1.5);
    ctx.fillRect(wx + 23, wy + 8, 6, 1.5);
  }

  private drawSpikeTile(
    ctx: CanvasRenderingContext2D,
    level: LevelData,
    tx: number,
    ty: number,
    wx: number,
    wy: number,
  ): void {
    const s = TILE_SIZE;
    const belowSolid = this.getTile(level, tx, ty + 1) === TileType.SOLID;
    const aboveSolid = this.getTile(level, tx, ty - 1) === TileType.SOLID;
    const inverted = !belowSolid && aboveSolid;

    const pulse = 0.72 + Math.sin(this.visualTime * 6 + tx * 0.9) * 0.28;

    ctx.save();
    if (inverted) {
      ctx.translate(wx + s * 0.5, wy + s * 0.5);
      ctx.scale(1, -1);
      ctx.translate(-(wx + s * 0.5), -(wy + s * 0.5));
    }

    // Ember glow under blades
    const glow = ctx.createLinearGradient(wx, wy + 6, wx, wy + s);
    glow.addColorStop(0, `rgba(255, 51, 85, ${0.26 * pulse})`);
    glow.addColorStop(1, 'rgba(255, 51, 85, 0.04)');
    ctx.fillStyle = glow;
    ctx.fillRect(wx, wy + 6, s, s - 6);

    // Three razor-sharp vermilion ink-blade triangles
    const bladeCount = 3;
    const bw = s / bladeCount;
    for (let i = 0; i < bladeCount; i++) {
      const bx = wx + i * bw;
      const tipY = wy + (i === 1 ? 4 : 8);

      ctx.beginPath();
      ctx.moveTo(bx + 0.5, wy + s);
      ctx.lineTo(bx + bw * 0.5, tipY);
      ctx.lineTo(bx + bw - 0.5, wy + s);
      ctx.closePath();
      ctx.fillStyle = '#1c0c14';
      ctx.fill();

      ctx.strokeStyle = '#ff3355';
      ctx.lineWidth = 1.4;
      ctx.stroke();

      // Glowing inner razor edge
      ctx.strokeStyle = `rgba(254, 205, 211, ${0.85 * pulse})`;
      ctx.lineWidth = 0.9;
      ctx.beginPath();
      ctx.moveTo(bx + bw * 0.5, tipY + 1);
      ctx.lineTo(bx + bw * 0.5, wy + s - 4);
      ctx.stroke();
    }

    // Base iron bar
    ctx.fillStyle = '#2b1019';
    ctx.fillRect(wx, wy + s - 3, s, 3);
    ctx.restore();
  }

  private drawGoalTile(
    ctx: CanvasRenderingContext2D,
    wx: number,
    wy: number,
    bossLocked: boolean,
  ): void {
    const cx = wx + TILE_SIZE * 0.5;
    const cy = wy + TILE_SIZE * 0.5;
    const t = this.visualTime;

    ctx.save();

    // Cyber-torii frame anchored around goal tile
    const frameW = 46;
    const frameH = 54;
    const leftX = cx - frameW * 0.5;
    const topY = wy + TILE_SIZE - frameH;

    // Soft radial aura
    const auraR = bossLocked ? 28 : 42 + Math.sin(t * 3.5) * 4;
    const aura = ctx.createRadialGradient(cx, cy - 6, 4, cx, cy - 6, auraR);
    if (bossLocked) {
      aura.addColorStop(0, 'rgba(255, 51, 85, 0.25)');
      aura.addColorStop(1, 'rgba(255, 51, 85, 0)');
    } else {
      aura.addColorStop(0, 'rgba(250, 204, 21, 0.42)');
      aura.addColorStop(0.5, 'rgba(34, 230, 255, 0.16)');
      aura.addColorStop(1, 'rgba(250, 204, 21, 0)');
    }
    ctx.fillStyle = aura;
    ctx.beginPath();
    ctx.arc(cx, cy - 6, auraR, 0, Math.PI * 2);
    ctx.fill();

    // Torii pillars
    ctx.fillStyle = bossLocked ? '#2a1620' : '#1e1b14';
    ctx.fillRect(leftX + 5, topY + 8, 5, frameH - 8);
    ctx.fillRect(leftX + frameW - 10, topY + 8, 5, frameH - 8);

    // Upper swept torii lintel (Kasagi)
    ctx.fillStyle = bossLocked ? '#4c1d2c' : '#f59e0b';
    ctx.beginPath();
    ctx.moveTo(leftX - 5, topY + 2);
    ctx.quadraticCurveTo(cx, topY + 8, leftX + frameW + 5, topY + 2);
    ctx.lineTo(leftX + frameW + 2, topY + 9);
    ctx.quadraticCurveTo(cx, topY + 13, leftX - 2, topY + 9);
    ctx.closePath();
    ctx.fill();

    // Lower crossbeam (Nuki)
    ctx.fillStyle = bossLocked ? '#ff3355' : '#fde047';
    ctx.fillRect(leftX + 1, topY + 15, frameW - 2, 3);

    // Swirling dimensional portal rings inside torii
    const portalY = cy - 4;
    if (bossLocked) {
      // Sealed crimson barrier X
      ctx.strokeStyle = 'rgba(255, 51, 85, 0.72)';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.arc(cx, portalY, 13, 0, Math.PI * 2);
      ctx.stroke();

      ctx.beginPath();
      ctx.moveTo(cx - 9, portalY - 9);
      ctx.lineTo(cx + 9, portalY + 9);
      ctx.moveTo(cx + 9, portalY - 9);
      ctx.lineTo(cx - 9, portalY + 9);
      ctx.stroke();

      // Diegetic lock badge
      ctx.font = '700 9px ui-monospace, SFMono-Regular, Menlo, Consolas, monospace';
      const txt = 'SEALED // DEFEAT ARCHON-0';
      const tw = Math.ceil(ctx.measureText(txt).width) + 10;
      ctx.fillStyle = 'rgba(15, 8, 14, 0.88)';
      ctx.fillRect(cx - tw * 0.5, topY - 19, tw, 15);
      ctx.strokeStyle = '#ff3355';
      ctx.lineWidth = 1;
      ctx.strokeRect(cx - tw * 0.5 + 0.5, topY - 18.5, tw - 1, 14);
      ctx.fillStyle = '#fda4af';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(txt, cx, topY - 11.5);
    } else {
      // Swirling golden & cyan vortex rings
      ctx.strokeStyle = '#fde047';
      ctx.lineWidth = 2.2;
      ctx.beginPath();
      ctx.arc(cx, portalY, 14, t * 2.6, t * 2.6 + Math.PI * 1.45);
      ctx.stroke();

      ctx.strokeStyle = '#22e6ff';
      ctx.lineWidth = 1.6;
      ctx.beginPath();
      ctx.arc(cx, portalY, 9.5, -t * 3.8, -t * 3.8 + Math.PI * 1.35);
      ctx.stroke();

      ctx.fillStyle = 'rgba(254, 240, 138, 0.85)';
      ctx.beginPath();
      ctx.arc(cx, portalY, 3.8 + Math.sin(t * 7) * 0.8, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.restore();
  }

  // -------------------------------------------------------------------------
  // Interactive Props & Diegetic Hints
  // -------------------------------------------------------------------------

  private drawHints(
    ctx: CanvasRenderingContext2D,
    hints: readonly HintDef[],
    camX: number,
    camY: number,
  ): void {
    if (hints.length === 0) {
      return;
    }
    ctx.save();
    ctx.font = '600 11px ui-monospace, SFMono-Regular, Menlo, Consolas, monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';

    for (let i = 0; i < hints.length; i++) {
      const hint = hints[i];
      if (!hint) {
        continue;
      }
      const cx = hint.tx * TILE_SIZE + TILE_SIZE * 0.5;
      const baseY = hint.ty * TILE_SIZE + TILE_SIZE * 0.5;
      if (
        cx < camX - 240 ||
        cx > camX + this.viewW + 240 ||
        baseY < camY - 120 ||
        baseY > camY + this.viewH + 120
      ) {
        continue;
      }
      const bob = Math.sin(this.visualTime * 2.4 + i * 1.3) * 3.2;
      const cy = baseY + bob;

      const lines = hint.text.split('\n');
      let maxW = 0;
      for (let li = 0; li < lines.length; li++) {
        const line = lines[li];
        if (line !== undefined) {
          const w = ctx.measureText(line).width;
          if (w > maxW) {
            maxW = w;
          }
        }
      }
      const padX = 10;
      const padY = 6;
      const lineH = 15;
      const boxW = Math.ceil(maxW) + padX * 2;
      const boxH = lines.length * lineH + padY * 2;
      const bx = Math.round(cx - boxW * 0.5);
      const by = Math.round(cy - boxH * 0.5);

      // Rounded translucent holographic backing
      const r = 5;
      ctx.fillStyle = 'rgba(8, 13, 24, 0.78)';
      ctx.beginPath();
      ctx.moveTo(bx + r, by);
      ctx.lineTo(bx + boxW - r, by);
      ctx.quadraticCurveTo(bx + boxW, by, bx + boxW, by + r);
      ctx.lineTo(bx + boxW, by + boxH - r);
      ctx.quadraticCurveTo(bx + boxW, by + boxH, bx + boxW - r, by + boxH);
      ctx.lineTo(bx + r, by + boxH);
      ctx.quadraticCurveTo(bx, by + boxH, bx, by + boxH - r);
      ctx.lineTo(bx, by + r);
      ctx.quadraticCurveTo(bx, by, bx + r, by);
      ctx.closePath();
      ctx.fill();

      ctx.strokeStyle = 'rgba(34, 230, 255, 0.36)';
      ctx.lineWidth = 1;
      ctx.stroke();

      // Cyan cyber corner brackets
      ctx.strokeStyle = '#22e6ff';
      ctx.lineWidth = 1.6;
      const cLen = 6;
      ctx.beginPath();
      ctx.moveTo(bx, by + cLen);
      ctx.lineTo(bx, by);
      ctx.lineTo(bx + cLen, by);
      ctx.moveTo(bx + boxW - cLen, by);
      ctx.lineTo(bx + boxW, by);
      ctx.lineTo(bx + boxW, by + cLen);
      ctx.moveTo(bx, by + boxH - cLen);
      ctx.lineTo(bx, by + boxH);
      ctx.lineTo(bx + cLen, by + boxH);
      ctx.moveTo(bx + boxW - cLen, by + boxH);
      ctx.lineTo(bx + boxW, by + boxH);
      ctx.lineTo(bx + boxW, by + boxH - cLen);
      ctx.stroke();

      // Text lines
      ctx.fillStyle = '#e0f7ff';
      for (let li = 0; li < lines.length; li++) {
        const line = lines[li];
        if (line !== undefined) {
          ctx.fillText(line, cx, by + padY + lineH * (li + 0.5));
        }
      }
    }
    ctx.restore();
  }

  private drawPlates(
    ctx: CanvasRenderingContext2D,
    plates: readonly PlateView[],
  ): void {
    for (let i = 0; i < plates.length; i++) {
      const p = plates[i];
      if (!p) {
        continue;
      }
      const pressOffset = p.pressed ? 3 : 0;

      // Soft golden upward activation glow when pressed
      if (p.pressed) {
        const g = ctx.createLinearGradient(p.x, p.y - 24, p.x, p.y + p.h);
        g.addColorStop(0, 'rgba(250, 204, 21, 0)');
        g.addColorStop(1, 'rgba(250, 204, 21, 0.35)');
        ctx.fillStyle = g;
        ctx.fillRect(p.x + 2, p.y - 24, p.w - 4, p.h + 24);
      }

      // Recessed dark steel housing
      ctx.fillStyle = '#141b28';
      ctx.fillRect(p.x, p.y + p.h - 4, p.w, 4);

      // Moving pressure pad
      ctx.fillStyle = p.pressed ? '#facc15' : '#475569';
      ctx.fillRect(p.x + 3, p.y + pressOffset, p.w - 6, Math.max(3, p.h - 3 - pressOffset));

      // Top emissive strip
      ctx.fillStyle = p.pressed ? '#fef9c3' : '#f59e0b';
      ctx.fillRect(p.x + 5, p.y + pressOffset, p.w - 10, 2);
    }
  }

  private drawGates(
    ctx: CanvasRenderingContext2D,
    gates: readonly GateView[],
  ): void {
    const t = this.visualTime;
    for (let i = 0; i < gates.length; i++) {
      const g = gates[i];
      if (!g) {
        continue;
      }
      const closedFrac = clamp(1 - g.openAmount, 0, 1);
      const beamH = g.h * closedFrac;

      // Top and bottom emitter caps
      ctx.fillStyle = '#182233';
      ctx.fillRect(g.x - 2, g.y, g.w + 4, 7);
      ctx.fillRect(g.x - 2, g.y + g.h - 7, g.w + 4, 7);

      ctx.fillStyle = g.open ? '#34d399' : '#f59e0b';
      ctx.fillRect(g.x + 1, g.y + 5, g.w - 2, 2);
      ctx.fillRect(g.x + 1, g.y + g.h - 7, g.w - 2, 2);

      if (closedFrac > 0.04) {
        const bx = g.x + g.w * 0.5;
        // Outer glow
        ctx.fillStyle = 'rgba(245, 158, 11, 0.22)';
        ctx.fillRect(g.x - 3, g.y + 7, g.w + 6, Math.max(0, beamH - 14));

        // Vertical laser bars
        ctx.fillStyle = '#f59e0b';
        ctx.fillRect(bx - 4, g.y + 7, 8, Math.max(0, beamH - 14));
        ctx.fillStyle = '#fef3c7';
        ctx.fillRect(bx - 1.5, g.y + 7, 3, Math.max(0, beamH - 14));

        // Animated horizontal energy scan rungs
        ctx.fillStyle = 'rgba(254, 240, 138, 0.8)';
        const rungCount = Math.max(2, Math.floor(beamH / 16));
        for (let r = 0; r < rungCount; r++) {
          const ry = g.y + 10 + ((r * 16 + t * 42) % Math.max(12, beamH - 18));
          ctx.fillRect(g.x + 2, ry, g.w - 4, 2);
        }
      } else {
        // Faint translucent open guide rails
        ctx.save();
        ctx.strokeStyle = 'rgba(52, 211, 153, 0.24)';
        ctx.lineWidth = 1;
        ctx.setLineDash([4, 6]);
        ctx.beginPath();
        ctx.moveTo(g.x + g.w * 0.5, g.y + 8);
        ctx.lineTo(g.x + g.w * 0.5, g.y + g.h - 8);
        ctx.stroke();
        ctx.restore();
      }
    }
  }

  private drawCrystals(
    ctx: CanvasRenderingContext2D,
    crystals: readonly CrystalView[],
  ): void {
    const t = this.visualTime;
    for (let i = 0; i < crystals.length; i++) {
      const c = crystals[i];
      if (!c) {
        continue;
      }
      const bob = Math.sin(t * 3.8 + i * 1.4) * 3.5;
      const cx = c.x;
      const cy = c.y + bob;

      ctx.save();
      if (c.active) {
        // Jade glow halo
        const glow = ctx.createRadialGradient(cx, cy, 2, cx, cy, 20);
        glow.addColorStop(0, 'rgba(52, 211, 153, 0.5)');
        glow.addColorStop(1, 'rgba(52, 211, 153, 0)');
        ctx.fillStyle = glow;
        ctx.beginPath();
        ctx.arc(cx, cy, 20, 0, Math.PI * 2);
        ctx.fill();

        // Orbiting ring
        ctx.strokeStyle = 'rgba(110, 231, 183, 0.55)';
        ctx.lineWidth = 1.2;
        ctx.beginPath();
        ctx.ellipse(cx, cy, 13, 5.5, t * 1.8 + i, 0, Math.PI * 2);
        ctx.stroke();

        // Rotating jade diamond crystal
        ctx.translate(cx, cy);
        ctx.rotate(Math.sin(t * 2.2 + i) * 0.14);
        ctx.beginPath();
        ctx.moveTo(0, -11);
        ctx.lineTo(8, 0);
        ctx.lineTo(0, 11);
        ctx.lineTo(-8, 0);
        ctx.closePath();
        ctx.fillStyle = '#10b981';
        ctx.fill();
        ctx.strokeStyle = '#a7f3d0';
        ctx.lineWidth = 1.4;
        ctx.stroke();

        // Inner white core facet
        ctx.beginPath();
        ctx.moveTo(0, -6);
        ctx.lineTo(3.5, 0);
        ctx.lineTo(0, 6);
        ctx.lineTo(-3.5, 0);
        ctx.closePath();
        ctx.fillStyle = '#ecfdf5';
        ctx.fill();
      } else {
        // Shattered faint diamond outline + respawn ring countdown
        ctx.strokeStyle = 'rgba(100, 116, 139, 0.45)';
        ctx.lineWidth = 1.2;
        ctx.setLineDash([3, 3]);
        ctx.beginPath();
        ctx.moveTo(cx, cy - 9);
        ctx.lineTo(cx + 6.5, cy);
        ctx.lineTo(cx, cy + 9);
        ctx.lineTo(cx - 6.5, cy);
        ctx.closePath();
        ctx.stroke();
        ctx.setLineDash([]);

        // Respawn progress arc
        const ratio = clamp(c.respawnRatio, 0, 1);
        ctx.strokeStyle = '#34d399';
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.arc(
          cx,
          cy,
          12,
          -Math.PI * 0.5,
          -Math.PI * 0.5 + Math.PI * 2 * ratio,
        );
        ctx.stroke();
      }
      ctx.restore();
    }
  }

  private drawCheckpoints(
    ctx: CanvasRenderingContext2D,
    checkpoints: readonly CheckpointView[],
  ): void {
    const t = this.visualTime;
    for (let i = 0; i < checkpoints.length; i++) {
      const cp = checkpoints[i];
      if (!cp) {
        continue;
      }
      const x = cp.x;
      const baseY = cp.y;
      const lanternY = baseY - 22;

      // Pedestal & lantern post
      ctx.fillStyle = '#1e293b';
      ctx.fillRect(x - 7, baseY - 4, 14, 4);
      ctx.fillRect(x - 2, lanternY + 4, 4, 18);

      // Lantern roof eaves
      ctx.fillStyle = cp.activated ? '#065f46' : '#334155';
      ctx.beginPath();
      ctx.moveTo(x - 10, lanternY - 4);
      ctx.lineTo(x, lanternY - 11);
      ctx.lineTo(x + 10, lanternY - 4);
      ctx.closePath();
      ctx.fill();

      // Lantern housing
      ctx.fillStyle = '#0f172a';
      ctx.fillRect(x - 6, lanternY - 4, 12, 10);
      ctx.strokeStyle = cp.activated ? '#34d399' : '#475569';
      ctx.lineWidth = 1.2;
      ctx.strokeRect(x - 6, lanternY - 4, 12, 10);

      if (cp.activated) {
        const pulse = 0.8 + Math.sin(t * 5 + i) * 0.2;
        const glow = ctx.createRadialGradient(x, lanternY + 1, 2, x, lanternY + 1, 26);
        glow.addColorStop(0, `rgba(52, 211, 153, ${0.52 * pulse})`);
        glow.addColorStop(1, 'rgba(52, 211, 153, 0)');
        ctx.fillStyle = glow;
        ctx.beginPath();
        ctx.arc(x, lanternY + 1, 26, 0, Math.PI * 2);
        ctx.fill();

        // Ignited jade diamond flame
        ctx.fillStyle = '#a7f3d0';
        ctx.beginPath();
        ctx.moveTo(x, lanternY - 2.5);
        ctx.lineTo(x + 3.5, lanternY + 1);
        ctx.lineTo(x, lanternY + 4.5);
        ctx.lineTo(x - 3.5, lanternY + 1);
        ctx.closePath();
        ctx.fill();
      } else {
        ctx.fillStyle = '#334155';
        ctx.fillRect(x - 2, lanternY - 1, 4, 4);
      }
    }
  }

  // -------------------------------------------------------------------------
  // Characters: Player, Chrono-Echo, Enemies, Boss & Bullets
  // -------------------------------------------------------------------------

  private drawPlayer(
    ctx: CanvasRenderingContext2D,
    p: PlayerView,
    px: number,
    py: number,
  ): void {
    const cx = px + p.w * 0.5;
    const bottomY = py + p.h;

    // 1. Flowing 6-node Verlet scarf behind player
    this.drawScarf(
      ctx,
      this.playerScarf,
      p.dashReady ? '#22e6ff' : '#38bdf8',
      p.dashReady ? 'rgba(34, 230, 255, 0.36)' : 'rgba(56, 189, 248, 0.16)',
      p.invulnTimer > 0 && Math.floor(this.visualTime * 24) % 2 === 0 ? 0.4 : 0.92,
    );

    // 2. Echo recording chronometer ring around player
    if (p.echoState === 'recording') {
      const ratio =
        p.echoMaxTicks > 0 ? clamp(p.echoRecordTicks / p.echoMaxTicks, 0, 1) : 0;
      ctx.save();
      ctx.strokeStyle = 'rgba(192, 132, 252, 0.35)';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.arc(cx, py + p.h * 0.5, 22, 0, Math.PI * 2);
      ctx.stroke();

      ctx.strokeStyle = '#c084fc';
      ctx.lineWidth = 2.4;
      ctx.beginPath();
      ctx.arc(
        cx,
        py + p.h * 0.5,
        22,
        -Math.PI * 0.5,
        -Math.PI * 0.5 + Math.PI * 2 * (1 - ratio),
      );
      ctx.stroke();
      ctx.restore();
    }

    // 3. Player Cyber-Ronin silhouette with squash-and-stretch
    ctx.save();
    if (p.invulnTimer > 0 && Math.floor(this.visualTime * 24) % 2 === 0) {
      ctx.globalAlpha = 0.45;
    }

    ctx.translate(cx, bottomY);
    ctx.scale(p.squashX, p.squashY);

    // Subtle dash/run lean
    const lean = p.dashing
      ? p.facing * 0.24
      : p.anim === 'run'
        ? p.facing * 0.1
        : p.anim === 'wall'
          ? -p.onWall * 0.08
          : 0;
    ctx.rotate(lean);

    this.drawRoninBody(
      ctx,
      p.w,
      p.h,
      p.facing,
      p.anim,
      p.dashReady ? '#22e6ff' : '#64748b',
      '#0b111c',
      '#1e293b',
      false,
    );

    ctx.restore();

    // 4. Katana crescent arc slash smear
    if (p.slashTimer > 0) {
      const slashAng =
        p.slashAngle !== 0 || (p.slashDirX === 0 && p.slashDirY === 0)
          ? p.slashAngle
          : Math.atan2(p.slashDirY, p.slashDirX);
      this.drawKatanaSlash(
        ctx,
        cx,
        py + p.h * 0.46,
        slashAng,
        p.facing,
        '#22e6ff',
        '#ffffff',
        clamp(p.slashTimer / 0.14, 0.25, 1),
      );
    }
  }

  private drawRoninBody(
    ctx: CanvasRenderingContext2D,
    w: number,
    h: number,
    facing: -1 | 1,
    anim: PlayerView['anim'],
    accent: string,
    cloakDark: string,
    cloakLight: string,
    hologram: boolean,
  ): void {
    const hw = w * 0.5;
    const stride =
      anim === 'run' ? Math.sin(this.visualTime * 22) * 4.5 : anim === 'jump' ? 2.5 : 0;

    // Legs
    ctx.strokeStyle = hologram ? accent : '#0f172a';
    ctx.lineWidth = 3.2;
    ctx.lineCap = 'round';
    ctx.beginPath();
    ctx.moveTo(-2.5, -9);
    ctx.lineTo(-3.5 - stride, -1);
    ctx.moveTo(2.5, -9);
    ctx.lineTo(3.5 + stride, -1);
    ctx.stroke();

    // Flowing cyber-ronin cloak torso
    ctx.fillStyle = cloakDark;
    ctx.beginPath();
    ctx.moveTo(-hw + 1, -h + 11);
    ctx.lineTo(hw - 1, -h + 11);
    ctx.lineTo(hw + 2.5 - facing * 1.5, -6);
    ctx.lineTo(-hw - 2.5 - facing * 1.5, -6);
    ctx.closePath();
    ctx.fill();

    // Cloak inner trim / armor panel
    ctx.fillStyle = cloakLight;
    ctx.beginPath();
    ctx.moveTo(-hw + 3, -h + 12);
    ctx.lineTo(hw - 3, -h + 12);
    ctx.lineTo(hw - 1, -11);
    ctx.lineTo(-hw + 1, -11);
    ctx.closePath();
    ctx.fill();

    // Cyan / Violet cyber sash trim along cloak hem
    ctx.strokeStyle = accent;
    ctx.lineWidth = 1.4;
    ctx.beginPath();
    ctx.moveTo(-hw - 1.5 - facing * 1.5, -7);
    ctx.lineTo(hw + 1.5 - facing * 1.5, -7);
    ctx.stroke();

    // Sheathed katana hilt on back
    ctx.strokeStyle = hologram ? accent : '#94a3b8';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.moveTo(-facing * 3, -15);
    ctx.lineTo(-facing * 12, -23);
    ctx.stroke();

    // Head & sleek cyber-kasa / hood helmet
    ctx.fillStyle = cloakDark;
    ctx.beginPath();
    ctx.arc(0, -h + 6.5, 6.2, 0, Math.PI * 2);
    ctx.fill();

    // Subtle peaked ronin hood brim
    ctx.fillStyle = cloakLight;
    ctx.beginPath();
    ctx.moveTo(-9, -h + 5);
    ctx.lineTo(0, -h - 1.5);
    ctx.lineTo(9, -h + 5);
    ctx.closePath();
    ctx.fill();

    // Glowing cyber visor slit oriented by facing
    ctx.fillStyle = accent;
    ctx.fillRect(facing > 0 ? 0.5 : -6.5, -h + 5.2, 6, 2.4);
    ctx.fillStyle = '#ffffff';
    ctx.fillRect(facing > 0 ? 3.5 : -5.5, -h + 5.6, 2, 1.4);
  }

  private drawKatanaSlash(
    ctx: CanvasRenderingContext2D,
    cx: number,
    cy: number,
    angle: number,
    facing: -1 | 1,
    outerColor: string,
    innerColor: string,
    intensity: number,
  ): void {
    ctx.save();
    ctx.translate(cx, cy);
    ctx.rotate(angle);
    if (facing < 0 && Math.abs(Math.cos(angle)) < 0.2) {
      ctx.scale(1, -1);
    }

    const rOuter = 40;
    const rInner = 24;
    const arcHalf = 1.12;

    ctx.globalAlpha = 0.34 * intensity;
    ctx.fillStyle = outerColor;
    ctx.beginPath();
    ctx.arc(4, 0, rOuter + 5, -arcHalf, arcHalf);
    ctx.arc(10, 0, rInner - 2, arcHalf, -arcHalf, true);
    ctx.closePath();
    ctx.fill();

    // Main bright calligraphy crescent smear
    ctx.globalAlpha = 0.92 * intensity;
    ctx.fillStyle = outerColor;
    ctx.beginPath();
    ctx.arc(3, 0, rOuter, -arcHalf, arcHalf);
    ctx.arc(12, 0, rInner, arcHalf, -arcHalf, true);
    ctx.closePath();
    ctx.fill();

    // Razor white inner blade highlight
    ctx.globalAlpha = intensity;
    ctx.fillStyle = innerColor;
    ctx.beginPath();
    ctx.arc(5, 0, rOuter - 2.5, -arcHalf * 0.85, arcHalf * 0.85);
    ctx.arc(11, 0, rOuter - 8.5, arcHalf * 0.85, -arcHalf * 0.85, true);
    ctx.closePath();
    ctx.fill();

    ctx.restore();
  }

  private drawEchoRecordingPath(
    ctx: CanvasRenderingContext2D,
    echo: EchoView,
  ): void {
    const path = echo.recordingPath;
    if (path.length < 2) {
      return;
    }

    ctx.save();
    // Faint glowing violet chrono trail
    ctx.strokeStyle = echo.active
      ? 'rgba(168, 85, 247, 0.22)'
      : 'rgba(192, 132, 252, 0.42)';
    ctx.lineWidth = 1.6;
    ctx.setLineDash([4, 5]);
    ctx.beginPath();
    for (let i = 0; i < path.length; i++) {
      const pt = path[i];
      if (!pt) {
        continue;
      }
      if (i === 0) {
        ctx.moveTo(pt.x, pt.y);
      } else {
        ctx.lineTo(pt.x, pt.y);
      }
    }
    ctx.stroke();
    ctx.setLineDash([]);

    // Floating preview dots along the recorded trajectory
    const step = Math.max(1, Math.floor(path.length / 22));
    for (let i = 0; i < path.length; i += step) {
      const pt = path[i];
      if (!pt) {
        continue;
      }
      const pulse = 0.55 + Math.sin(this.visualTime * 6 - i * 0.4) * 0.35;
      ctx.fillStyle = `rgba(216, 180, 254, ${echo.active ? 0.32 * pulse : 0.72 * pulse})`;
      ctx.beginPath();
      ctx.arc(pt.x, pt.y, echo.active ? 1.8 : 2.5, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.restore();
  }

  private drawEcho(
    ctx: CanvasRenderingContext2D,
    echo: EchoView,
    t: number,
  ): void {
    const ex = lerp(echo.prevX, echo.x, t);
    const ey = lerp(echo.prevY, echo.y, t);
    const ecx = ex + echo.w * 0.5;
    const bottomY = ey + echo.h;

    // Faint violet ghost Verlet ribbon
    this.drawScarf(
      ctx,
      this.echoScarf,
      '#c084fc',
      'rgba(168, 85, 247, 0.28)',
      0.56,
    );

    ctx.save();
    // Hologram shimmer
    const flicker = 0.62 + Math.sin(this.visualTime * 28) * 0.08;
    ctx.globalAlpha = flicker;

    // Soft violet projection aura
    const aura = ctx.createRadialGradient(
      ecx,
      ey + echo.h * 0.5,
      2,
      ecx,
      ey + echo.h * 0.5,
      24,
    );
    aura.addColorStop(0, 'rgba(192, 132, 252, 0.42)');
    aura.addColorStop(1, 'rgba(168, 85, 247, 0)');
    ctx.fillStyle = aura;
    ctx.beginPath();
    ctx.arc(ecx, ey + echo.h * 0.5, 24, 0, Math.PI * 2);
    ctx.fill();

    ctx.translate(ecx, bottomY);
    this.drawRoninBody(
      ctx,
      echo.w,
      echo.h,
      echo.facing,
      echo.anim,
      '#e9d5ff',
      'rgba(88, 28, 135, 0.82)',
      'rgba(147, 51, 234, 0.75)',
      true,
    );
    ctx.restore();

    // Horizontal CRT scanline overlay across hologram bounding box
    ctx.save();
    ctx.fillStyle = 'rgba(233, 213, 255, 0.22)';
    const scanPhase = (this.visualTime * 36) % 4;
    for (let sy = ey + scanPhase; sy < ey + echo.h; sy += 4) {
      ctx.fillRect(ex - 2, sy, echo.w + 4, 1);
    }
    ctx.restore();

    // Remaining lifetime bar beneath echo
    const rem = clamp(1 - echo.progress, 0, 1);
    ctx.fillStyle = 'rgba(15, 10, 26, 0.7)';
    ctx.fillRect(ex, ey - 6, echo.w, 2.5);
    ctx.fillStyle = '#c084fc';
    ctx.fillRect(ex, ey - 6, echo.w * rem, 2.5);

    if (echo.slashActive) {
      const ang = Math.atan2(echo.slashDirY, echo.slashDirX);
      this.drawKatanaSlash(
        ctx,
        ecx,
        ey + echo.h * 0.46,
        ang,
        echo.facing,
        '#c084fc',
        '#f3e8ff',
        0.85,
      );
    }
  }

  private drawEnemies(
    ctx: CanvasRenderingContext2D,
    enemies: readonly EnemyView[],
    player: PlayerView,
    t: number,
  ): void {
    const pcx = lerp(player.prevX, player.x, t) + player.w * 0.5;
    const pcy = lerp(player.prevY, player.y, t) + player.h * 0.5;

    for (let i = 0; i < enemies.length; i++) {
      const e = enemies[i];
      if (!e || !e.alive) {
        continue;
      }
      const ex = lerp(e.prevX, e.x, t);
      const ey = lerp(e.prevY, e.y, t);
      const ecx = ex + e.w * 0.5;
      const ecy = ey + e.h * 0.5;

      switch (e.kind) {
        case 'turret':
          this.drawTurretEnemy(ctx, e, ecx, ecy, pcx, pcy);
          break;
        case 'shield':
          this.drawShieldEnemy(ctx, e, ex, ey);
          break;
        case 'stalker':
          this.drawStalkerEnemy(ctx, e, ex, ey);
          break;
      }

      // Stunned electric golden arcs above head
      if (e.stunned) {
        ctx.save();
        ctx.strokeStyle = '#fde047';
        ctx.lineWidth = 1.5;
        const r = 10;
        const a = this.visualTime * 6;
        ctx.beginPath();
        ctx.ellipse(ecx, ey - 7, r, 3.5, 0, a, a + Math.PI * 1.4);
        ctx.stroke();
        ctx.restore();
      }

      // Compact HP bar if damaged
      if (e.hp < e.maxHp && e.maxHp > 0) {
        const bw = Math.max(22, e.w);
        const bx = ecx - bw * 0.5;
        const by = ey - 10;
        ctx.fillStyle = 'rgba(8, 10, 16, 0.82)';
        ctx.fillRect(bx, by, bw, 3.5);
        ctx.fillStyle = '#ff3355';
        ctx.fillRect(bx + 0.5, by + 0.5, (bw - 1) * clamp(e.hp / e.maxHp, 0, 1), 2.5);
      }
    }
  }

  private drawTurretEnemy(
    ctx: CanvasRenderingContext2D,
    e: EnemyView,
    cx: number,
    cy: number,
    pcx: number,
    pcy: number,
  ): void {
    const hover = Math.sin(this.visualTime * 4.2 + cx * 0.05) * 2.8;
    const dy = cy + hover;
    const aimAngle = Math.atan2(pcy - dy, pcx - cx);

    // Telegraph laser sightline when charging
    if (e.telegraph > 0.05 && !e.stunned) {
      const charge = clamp(e.telegraph, 0, 1);
      ctx.save();
      ctx.strokeStyle = `rgba(255, 51, 85, ${0.28 + charge * 0.65})`;
      ctx.lineWidth = 1 + charge * 1.8;
      ctx.setLineDash(charge > 0.78 ? [] : [6, 5]);
      ctx.beginPath();
      ctx.moveTo(cx, dy);
      ctx.lineTo(cx + Math.cos(aimAngle) * 320, dy + Math.sin(aimAngle) * 320);
      ctx.stroke();
      ctx.restore();
    }

    ctx.save();
    ctx.translate(cx, dy);

    // Rotating subtle outer cyber halo
    ctx.strokeStyle = 'rgba(255, 51, 85, 0.34)';
    ctx.lineWidth = 1.2;
    ctx.beginPath();
    ctx.arc(0, 0, 15, this.visualTime * 2, this.visualTime * 2 + Math.PI * 1.25);
    ctx.stroke();

    // Floating triangular obsidian ink-drone hull
    const flash = e.hitFlash > 0;
    ctx.fillStyle = flash ? '#ffffff' : '#111622';
    ctx.strokeStyle = flash ? '#ffffff' : '#ff3355';
    ctx.lineWidth = 1.6;
    ctx.beginPath();
    ctx.moveTo(0, -13);
    ctx.lineTo(13, 9);
    ctx.lineTo(-13, 9);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();

    // Pulsing vermilion charging iris
    const irisR = 3.6 + e.telegraph * 3.2;
    ctx.fillStyle = e.telegraph > 0.7 ? '#fef08a' : '#ff3355';
    ctx.beginPath();
    ctx.arc(Math.cos(aimAngle) * 2.5, Math.sin(aimAngle) * 2.5 + 1, irisR, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = '#ffffff';
    ctx.beginPath();
    ctx.arc(Math.cos(aimAngle) * 2.5, Math.sin(aimAngle) * 2.5 + 1, 1.5, 0, Math.PI * 2);
    ctx.fill();

    ctx.restore();
  }

  private drawShieldEnemy(
    ctx: CanvasRenderingContext2D,
    e: EnemyView,
    ex: number,
    ey: number,
  ): void {
    const cx = ex + e.w * 0.5;
    const cy = ey + e.h * 0.5;
    const flash = e.hitFlash > 0;

    ctx.save();
    // Heavy armored sentinel frame
    ctx.fillStyle = flash ? '#ffffff' : '#141a26';
    ctx.strokeStyle = flash ? '#ffffff' : '#475569';
    ctx.lineWidth = 1.5;
    ctx.fillRect(ex + 2, ey + 4, e.w - 4, e.h - 4);
    ctx.strokeRect(ex + 2, ey + 4, e.w - 4, e.h - 4);

    // Armored shoulder pauldrons
    ctx.fillStyle = flash ? '#ffffff' : '#1e293b';
    ctx.fillRect(ex - 1, ey + 5, e.w + 2, 7);

    // Vermilion cyclops visor
    ctx.fillStyle = e.stunned ? '#fde047' : '#ff3355';
    ctx.fillRect(cx + e.facing * 2 - 3, ey + 10, 6, 3);

    // Bright curved golden energy shield on facing side
    if (e.shieldActive && !e.stunned) {
      const sx = cx + e.facing * (e.w * 0.5 + 5);
      const pulse = 0.8 + Math.sin(this.visualTime * 8) * 0.2 + (flash ? 0.5 : 0);

      ctx.strokeStyle = `rgba(250, 204, 21, ${Math.min(1, 0.35 * pulse)})`;
      ctx.lineWidth = 7;
      ctx.lineCap = 'round';
      ctx.beginPath();
      ctx.arc(
        sx - e.facing * 9,
        cy,
        e.h * 0.52,
        e.facing > 0 ? -0.95 : Math.PI - 0.95,
        e.facing > 0 ? 0.95 : Math.PI + 0.95,
      );
      ctx.stroke();

      ctx.strokeStyle = flash ? '#ffffff' : '#fde047';
      ctx.lineWidth = 2.8;
      ctx.stroke();
    }
    ctx.restore();
  }

  private drawStalkerEnemy(
    ctx: CanvasRenderingContext2D,
    e: EnemyView,
    ex: number,
    ey: number,
  ): void {
    const cx = ex + e.w * 0.5;
    const bottomY = ey + e.h;
    const flash = e.hitFlash > 0;
    const tele = clamp(e.telegraph, 0, 1);

    ctx.save();
    // Glowing crimson dash telegraph arrow ahead of stalker
    if (tele > 0.05 && !e.stunned) {
      const arrowX = cx + e.facing * (e.w * 0.5 + 8);
      const arrowY = ey + e.h * 0.5;
      const len = 18 + tele * 24;

      ctx.strokeStyle = `rgba(255, 51, 85, ${0.45 + tele * 0.55})`;
      ctx.fillStyle = `rgba(255, 51, 85, ${0.55 + tele * 0.45})`;
      ctx.lineWidth = 2.2;
      ctx.beginPath();
      ctx.moveTo(arrowX, arrowY);
      ctx.lineTo(arrowX + e.facing * len, arrowY);
      ctx.stroke();

      const tipX = arrowX + e.facing * (len + 6);
      ctx.beginPath();
      ctx.moveTo(tipX, arrowY);
      ctx.lineTo(tipX - e.facing * 8, arrowY - 5);
      ctx.lineTo(tipX - e.facing * 8, arrowY + 5);
      ctx.closePath();
      ctx.fill();
    }

    ctx.translate(cx, bottomY);
    // Crouch & lean back while telegraphing, lean forward while lunging
    const lean = tele > 0.05 ? -e.facing * 0.22 : e.facing * 0.18;
    ctx.rotate(lean);

    // Sleek horned blade-runner body
    ctx.fillStyle = flash ? '#ffffff' : '#120d16';
    ctx.strokeStyle = flash ? '#ffffff' : '#ff3355';
    ctx.lineWidth = 1.4;
    ctx.beginPath();
    ctx.moveTo(e.facing * 9, -e.h + 5);
    ctx.lineTo(-e.facing * 10, -e.h + 10);
    ctx.lineTo(-e.facing * 8, -2);
    ctx.lineTo(e.facing * 8, -2);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();

    // Twin swept cyber-horns
    ctx.strokeStyle = flash ? '#ffffff' : '#fb7185';
    ctx.lineWidth = 1.8;
    ctx.beginPath();
    ctx.moveTo(e.facing * 2, -e.h + 6);
    ctx.lineTo(-e.facing * 9, -e.h - 4);
    ctx.moveTo(e.facing * 5, -e.h + 7);
    ctx.lineTo(-e.facing * 4, -e.h - 2);
    ctx.stroke();

    // Swept crimson arm blade
    ctx.strokeStyle = '#ff3355';
    ctx.lineWidth = 2.2;
    ctx.beginPath();
    ctx.moveTo(0, -11);
    ctx.lineTo(e.facing * 15, -9);
    ctx.stroke();

    // Glowing crimson eye
    ctx.fillStyle = e.stunned ? '#fde047' : '#ff3355';
    ctx.fillRect(e.facing > 0 ? 3 : -6, -e.h + 9, 3.5, 2.2);

    ctx.restore();
  }

  private drawBoss(
    ctx: CanvasRenderingContext2D,
    boss: BossView,
    t: number,
  ): void {
    const bx = lerp(boss.prevX, boss.x, t);
    const by = lerp(boss.prevY, boss.y, t);
    const cx = bx + boss.w * 0.5;
    const cy = by + boss.h * 0.5;
    const phase2 = boss.phase === 2;
    const flash = boss.hitFlash > 0;
    const staggered = boss.staggerTimer > 0;
    const wobble = staggered ? Math.sin(this.visualTime * 30) * 0.14 : 0;

    // 1. Sweeping lance beam telegraph / active lance beam along boss.lanceAngle
    const stateLower = boss.state.toLowerCase();
    const isLanceFiring =
      !staggered &&
      (stateLower.includes('lance') ||
        stateLower.includes('sweep') ||
        stateLower.includes('beam')) &&
      boss.telegraph <= 0.05;

    if (!staggered && (boss.telegraph > 0.05 || isLanceFiring)) {
      const len = 540;
      const ex = cx + Math.cos(boss.lanceAngle) * len;
      const ey = cy + Math.sin(boss.lanceAngle) * len;

      ctx.save();
      if (isLanceFiring) {
        // Blinding crimson-white sweeping ink lance beam
        ctx.strokeStyle = 'rgba(255, 31, 76, 0.32)';
        ctx.lineWidth = 22;
        ctx.lineCap = 'round';
        ctx.beginPath();
        ctx.moveTo(cx, cy);
        ctx.lineTo(ex, ey);
        ctx.stroke();

        ctx.strokeStyle = '#ff1f4c';
        ctx.lineWidth = 10;
        ctx.stroke();

        ctx.strokeStyle = '#ffffff';
        ctx.lineWidth = 3.5;
        ctx.stroke();
      } else {
        const charge = clamp(boss.telegraph, 0, 1);
        ctx.strokeStyle = `rgba(255, 51, 85, ${0.26 + charge * 0.65})`;
        ctx.lineWidth = 1.5 + charge * 3.5;
        ctx.setLineDash(charge > 0.8 ? [] : [10, 6]);
        ctx.beginPath();
        ctx.moveTo(cx, cy);
        ctx.lineTo(ex, ey);
        ctx.stroke();
      }
      ctx.restore();
    }

    ctx.save();
    ctx.translate(cx, cy);
    ctx.rotate(wobble);

    // 2. Floating counter-rotating ink-halos behind ARCHON-0
    const haloOuter = Math.max(boss.w, boss.h) * 0.72;
    ctx.save();
    ctx.rotate(this.visualTime * (phase2 ? 1.8 : 0.9));
    ctx.strokeStyle = phase2
      ? 'rgba(255, 31, 76, 0.72)'
      : 'rgba(250, 204, 21, 0.45)';
    ctx.lineWidth = phase2 ? 2.6 : 1.8;
    ctx.setLineDash([14, 8]);
    ctx.beginPath();
    ctx.arc(0, -4, haloOuter, 0, Math.PI * 2);
    ctx.stroke();
    ctx.restore();

    ctx.save();
    ctx.rotate(-this.visualTime * (phase2 ? 2.4 : 1.2));
    ctx.strokeStyle = phase2
      ? 'rgba(250, 204, 21, 0.62)'
      : 'rgba(148, 163, 184, 0.35)';
    ctx.lineWidth = 1.6;
    ctx.setLineDash([7, 10]);
    ctx.beginPath();
    ctx.arc(0, -4, haloOuter * 0.78, 0, Math.PI * 2);
    ctx.stroke();
    ctx.restore();

    // 3. Multi-part animated mech-ink sovereign body
    const hw = boss.w * 0.5;
    const hh = boss.h * 0.5;
    const hoverPulse = Math.sin(this.visualTime * 4) * 2;

    // Cloak wings / ink mantle
    ctx.fillStyle = flash ? '#ffffff' : '#0c0d16';
    ctx.strokeStyle = phase2 ? '#ff1f4c' : '#94a3b8';
    ctx.lineWidth = 1.8;
    ctx.beginPath();
    ctx.moveTo(-hw - 6, -hh + 12 + hoverPulse);
    ctx.lineTo(0, -hh - 4);
    ctx.lineTo(hw + 6, -hh + 12 + hoverPulse);
    ctx.lineTo(hw + 2, hh);
    ctx.lineTo(-hw - 2, hh);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();

    // Central armored chest & glowing sovereign core
    ctx.fillStyle = flash ? '#ffffff' : '#181426';
    ctx.fillRect(-hw * 0.65, -hh + 10, boss.w * 0.65, boss.h - 16);

    const coreGlow = ctx.createRadialGradient(0, -2, 2, 0, -2, 16);
    coreGlow.addColorStop(0, staggered ? '#fde047' : '#ffffff');
    coreGlow.addColorStop(0.45, phase2 ? '#ff1f4c' : '#f43f5e');
    coreGlow.addColorStop(1, 'rgba(255, 31, 76, 0)');
    ctx.fillStyle = coreGlow;
    ctx.beginPath();
    ctx.arc(0, -2, 16, 0, Math.PI * 2);
    ctx.fill();

    // Crown horns
    ctx.strokeStyle = phase2 ? '#fde047' : '#ff3355';
    ctx.lineWidth = 2.6;
    ctx.beginPath();
    ctx.moveTo(-8, -hh + 4);
    ctx.lineTo(-18, -hh - 13);
    ctx.moveTo(8, -hh + 4);
    ctx.lineTo(18, -hh - 13);
    ctx.stroke();

    // Visor eyes
    ctx.fillStyle = staggered ? '#fde047' : '#ff3355';
    ctx.fillRect(-9 + boss.facing * 3, -hh + 11, 7, 3);
    ctx.fillRect(2 + boss.facing * 3, -hh + 11, 7, 3);

    // 4. Phase-2 curved golden/crimson Aegis shield
    if (boss.shieldActive && !staggered) {
      const aegisX = boss.facing * (hw + 11);
      ctx.strokeStyle = phase2
        ? 'rgba(255, 31, 76, 0.35)'
        : 'rgba(250, 204, 21, 0.35)';
      ctx.lineWidth = 9;
      ctx.lineCap = 'round';
      ctx.beginPath();
      ctx.arc(
        aegisX - boss.facing * 14,
        0,
        hh + 8,
        boss.facing > 0 ? -1.05 : Math.PI - 1.05,
        boss.facing > 0 ? 1.05 : Math.PI + 1.05,
      );
      ctx.stroke();

      ctx.strokeStyle = '#fde047';
      ctx.lineWidth = 3;
      ctx.stroke();
    }

    // 5. Dramatic stagger halo & crackling sparks
    if (staggered) {
      ctx.strokeStyle = '#fde047';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.ellipse(
        0,
        -hh - 10,
        22,
        6,
        0,
        this.visualTime * 8,
        this.visualTime * 8 + Math.PI * 1.5,
      );
      ctx.stroke();
    }

    ctx.restore();
  }

  private drawBullets(
    ctx: CanvasRenderingContext2D,
    bullets: readonly BulletView[],
    t: number,
  ): void {
    for (let i = 0; i < bullets.length; i++) {
      const b = bullets[i];
      if (!b || !b.active) {
        continue;
      }
      const bx = lerp(b.prevX, b.x, t);
      const by = lerp(b.prevY, b.y, t);
      const speed = Math.hypot(b.vx, b.vy);
      const ang = speed > 1 ? Math.atan2(b.vy, b.vx) : 0;

      ctx.save();
      if (b.parried) {
        // Electric gold-cyan parried laser bolt!
        const tailLen = Math.min(40, Math.max(16, speed * 0.055));
        const grad = ctx.createLinearGradient(
          bx,
          by,
          bx - Math.cos(ang) * tailLen,
          by - Math.sin(ang) * tailLen,
        );
        grad.addColorStop(0, '#fde047');
        grad.addColorStop(0.5, '#22e6ff');
        grad.addColorStop(1, 'rgba(34, 230, 255, 0)');

        ctx.strokeStyle = grad;
        ctx.lineWidth = b.radius * 1.9;
        ctx.lineCap = 'round';
        ctx.beginPath();
        ctx.moveTo(bx, by);
        ctx.lineTo(bx - Math.cos(ang) * tailLen, by - Math.sin(ang) * tailLen);
        ctx.stroke();

        ctx.fillStyle = '#ffffff';
        ctx.beginPath();
        ctx.arc(bx, by, b.radius + 1.2, 0, Math.PI * 2);
        ctx.fill();
      } else {
        const primary =
          b.owner === 'player'
            ? '#22e6ff'
            : b.owner === 'echo'
              ? '#c084fc'
              : '#ff3355';
        const tailLen = Math.min(28, Math.max(10, speed * 0.045));

        // Glowing comet trail
        ctx.strokeStyle = primary;
        ctx.globalAlpha = 0.55;
        ctx.lineWidth = b.radius * 1.4;
        ctx.lineCap = 'round';
        ctx.beginPath();
        ctx.moveTo(bx, by);
        ctx.lineTo(bx - Math.cos(ang) * tailLen, by - Math.sin(ang) * tailLen);
        ctx.stroke();

        // Outer halo
        ctx.globalAlpha = 0.35;
        ctx.fillStyle = primary;
        ctx.beginPath();
        ctx.arc(bx, by, b.radius * 2.0, 0, Math.PI * 2);
        ctx.fill();

        // Bright orb core
        ctx.globalAlpha = 1;
        ctx.fillStyle = primary;
        ctx.beginPath();
        ctx.arc(bx, by, b.radius, 0, Math.PI * 2);
        ctx.fill();

        ctx.fillStyle = '#ffffff';
        ctx.beginPath();
        ctx.arc(bx, by, Math.max(1.5, b.radius * 0.5), 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }
  }

  // -------------------------------------------------------------------------
  // Screen-Space Post FX & Editor Grid Helpers
  // -------------------------------------------------------------------------

  private drawPostScreenFx(
    ctx: CanvasRenderingContext2D,
    view: WorldView,
  ): void {
    const w = this.viewW;
    const h = this.viewH;
    const cx = w * 0.5;
    const cy = h * 0.5;
    const outerR = Math.hypot(cx, cy);

    // Subtle radial golden parry vignette
    if (this.parryVignette > 0.01) {
      const grad = ctx.createRadialGradient(cx, cy, outerR * 0.35, cx, cy, outerR);
      grad.addColorStop(0, 'rgba(253, 224, 71, 0)');
      grad.addColorStop(1, `rgba(250, 204, 21, ${0.32 * this.parryVignette})`);
      ctx.fillStyle = grad;
      ctx.fillRect(0, 0, w, h);
    }

    // Crimson hurt vignette
    if (this.hurtVignette > 0.01) {
      const grad = ctx.createRadialGradient(cx, cy, outerR * 0.4, cx, cy, outerR);
      grad.addColorStop(0, 'rgba(255, 31, 76, 0)');
      grad.addColorStop(1, `rgba(255, 31, 76, ${0.36 * this.hurtVignette})`);
      ctx.fillStyle = grad;
      ctx.fillRect(0, 0, w, h);
    }

    // Chrono slow-mo violet-cyan edge tint
    if (view.slowMoTimer > 0.01) {
      const strength = clamp(view.slowMoTimer * 1.4, 0, 0.25);
      const grad = ctx.createRadialGradient(cx, cy, outerR * 0.45, cx, cy, outerR);
      grad.addColorStop(0, 'rgba(168, 85, 247, 0)');
      grad.addColorStop(1, `rgba(168, 85, 247, ${strength})`);
      ctx.fillStyle = grad;
      ctx.fillRect(0, 0, w, h);
    }

    // Brief hitstop impact flash
    if (this.impactFlash > 0.01) {
      ctx.fillStyle = `rgba(224, 247, 255, ${0.14 * this.impactFlash})`;
      ctx.fillRect(0, 0, w, h);
    }
  }

  private drawEditorGridOnly(ctx: CanvasRenderingContext2D): void {
    ctx.save();
    ctx.translate(-this.camX, -this.camY);

    const minTx = Math.floor(this.camX / TILE_SIZE);
    const maxTx = Math.ceil((this.camX + this.viewW) / TILE_SIZE);
    const minTy = Math.floor(this.camY / TILE_SIZE);
    const maxTy = Math.ceil((this.camY + this.viewH) / TILE_SIZE);

    ctx.strokeStyle = 'rgba(148, 163, 184, 0.16)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    for (let tx = minTx; tx <= maxTx; tx++) {
      const wx = tx * TILE_SIZE + 0.5;
      ctx.moveTo(wx, minTy * TILE_SIZE);
      ctx.lineTo(wx, maxTy * TILE_SIZE);
    }
    for (let ty = minTy; ty <= maxTy; ty++) {
      const wy = ty * TILE_SIZE + 0.5;
      ctx.moveTo(minTx * TILE_SIZE, wy);
      ctx.lineTo(maxTx * TILE_SIZE, wy);
    }
    ctx.stroke();
    ctx.restore();
  }

  private getEditorToolStyle(tool: EditorTool): { stroke: string; fill: string } {
    switch (tool) {
      case 'solid':
        return { stroke: '#38bdf8', fill: 'rgba(56, 189, 248, 0.18)' };
      case 'oneway':
        return { stroke: '#34d399', fill: 'rgba(52, 211, 153, 0.18)' };
      case 'spike':
        return { stroke: '#ff3355', fill: 'rgba(255, 51, 85, 0.18)' };
      case 'erase':
        return { stroke: '#fb7185', fill: 'rgba(251, 113, 133, 0.15)' };
      case 'plate':
      case 'gate':
        return { stroke: '#facc15', fill: 'rgba(250, 204, 21, 0.18)' };
      case 'crystal':
        return { stroke: '#34d399', fill: 'rgba(52, 211, 153, 0.2)' };
      case 'turret':
      case 'shield':
      case 'stalker':
        return { stroke: '#ff3355', fill: 'rgba(255, 51, 85, 0.2)' };
      case 'spawn':
        return { stroke: '#22e6ff', fill: 'rgba(34, 230, 255, 0.2)' };
      case 'goal':
        return { stroke: '#fde047', fill: 'rgba(253, 224, 71, 0.22)' };
    }
  }
}
