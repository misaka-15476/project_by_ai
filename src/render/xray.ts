// Engineering X-Ray debug overlay for CHRONO-ECHO // 时序回响.
// Pure presentation layer: strictly read-only over WorldView.

import { TILE_SIZE, type PlateView, type WorldView } from '../core/contracts';

const MONO_FONT = '600 10px ui-monospace, SFMono-Regular, Menlo, Consolas, monospace';
const GRID_FONT = '500 9px ui-monospace, SFMono-Regular, Menlo, Consolas, monospace';

function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

function drawPillBadge(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  text: string,
  accent: string,
  align: 'center' | 'left' = 'center',
): void {
  ctx.font = MONO_FONT;
  const metrics = ctx.measureText(text);
  const padX = 5;
  const h = 15;
  const w = Math.ceil(metrics.width) + padX * 2;
  const bx = align === 'center' ? Math.round(x - w * 0.5) : Math.round(x);
  const by = Math.round(y - h * 0.5);
  const r = 3;

  ctx.fillStyle = 'rgba(8, 10, 16, 0.86)';
  ctx.beginPath();
  ctx.moveTo(bx + r, by);
  ctx.lineTo(bx + w - r, by);
  ctx.quadraticCurveTo(bx + w, by, bx + w, by + r);
  ctx.lineTo(bx + w, by + h - r);
  ctx.quadraticCurveTo(bx + w, by + h, bx + w - r, by + h);
  ctx.lineTo(bx + r, by + h);
  ctx.quadraticCurveTo(bx, by + h, bx, by + h - r);
  ctx.lineTo(bx, by + r);
  ctx.quadraticCurveTo(bx, by, bx + r, by);
  ctx.closePath();
  ctx.fill();

  ctx.strokeStyle = accent;
  ctx.lineWidth = 1;
  ctx.stroke();

  ctx.fillStyle = accent;
  ctx.textAlign = 'left';
  ctx.textBaseline = 'middle';
  ctx.fillText(text, bx + padX, by + h * 0.5 + 0.5);
}

function drawVelocityArrow(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  vx: number,
  vy: number,
  color: string,
  scale = 0.14,
  maxLen = 68,
): void {
  const speed = Math.hypot(vx, vy);
  if (speed < 8) {
    return;
  }
  const len = Math.min(maxLen, Math.max(10, speed * scale));
  const nx = vx / speed;
  const ny = vy / speed;
  const ex = x + nx * len;
  const ey = y + ny * len;

  ctx.save();
  ctx.strokeStyle = color;
  ctx.fillStyle = color;
  ctx.lineWidth = 1.5;
  ctx.beginPath();
  ctx.moveTo(x, y);
  ctx.lineTo(ex, ey);
  ctx.stroke();

  // Arrowhead
  const head = 6;
  const px = -ny;
  const py = nx;
  ctx.beginPath();
  ctx.moveTo(ex, ey);
  ctx.lineTo(ex - nx * head + px * 3.5, ey - ny * head + py * 3.5);
  ctx.lineTo(ex - nx * head - px * 3.5, ey - ny * head - py * 3.5);
  ctx.closePath();
  ctx.fill();
  ctx.restore();
}

function drawAabb(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  w: number,
  h: number,
  stroke: string,
  fill: string,
  dashed = false,
): void {
  ctx.save();
  ctx.fillStyle = fill;
  ctx.fillRect(x, y, w, h);
  ctx.strokeStyle = stroke;
  ctx.lineWidth = 1.25;
  if (dashed) {
    ctx.setLineDash([4, 3]);
  }
  ctx.strokeRect(x + 0.5, y + 0.5, Math.max(0, w - 1), Math.max(0, h - 1));
  ctx.restore();
}

export function renderXRayOverlay(
  ctx: CanvasRenderingContext2D,
  view: WorldView,
  alpha: number,
  camX: number,
  camY: number,
  viewW: number,
  viewH: number,
): void {
  const t = Math.max(0, Math.min(1, alpha));

  ctx.save();
  ctx.translate(-camX, -camY);

  // 1. Subtle tile grid inside visible viewport bounds
  const minTx = Math.max(0, Math.floor(camX / TILE_SIZE));
  const maxTx = Math.min(view.level.width, Math.ceil((camX + viewW) / TILE_SIZE));
  const minTy = Math.max(0, Math.floor(camY / TILE_SIZE));
  const maxTy = Math.min(view.level.height, Math.ceil((camY + viewH) / TILE_SIZE));

  ctx.strokeStyle = 'rgba(56, 189, 248, 0.13)';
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

  // Sparse tile coordinate ticks along visible grid
  ctx.font = GRID_FONT;
  ctx.fillStyle = 'rgba(148, 163, 184, 0.42)';
  ctx.textAlign = 'left';
  ctx.textBaseline = 'top';
  for (let tx = minTx; tx < maxTx; tx += 4) {
    for (let ty = minTy; ty < maxTy; ty += 4) {
      ctx.fillText(`${tx},${ty}`, tx * TILE_SIZE + 3, ty * TILE_SIZE + 2);
    }
  }

  // 2. Wiring lines connecting every pressure plate to its linked gate(s)
  const plateById = new Map<string, PlateView>();
  for (let i = 0; i < view.plates.length; i++) {
    const plate = view.plates[i];
    if (plate) {
      plateById.set(plate.id, plate);
    }
  }

  for (let i = 0; i < view.gates.length; i++) {
    const gate = view.gates[i];
    if (!gate) {
      continue;
    }
    const plate = plateById.get(gate.plateId);
    if (!plate) {
      continue;
    }
    const px = plate.x + plate.w * 0.5;
    const py = plate.y + plate.h * 0.5;
    const gx = gate.x + gate.w * 0.5;
    const gy = gate.y + gate.h * 0.5;
    const wireColor = plate.pressed || gate.open ? '#34d399' : '#facc15';

    ctx.save();
    ctx.strokeStyle = wireColor;
    ctx.lineWidth = 1.6;
    ctx.setLineDash([6, 4]);
    ctx.beginPath();
    ctx.moveTo(px, py);
    // Clean orthogonal-ish cyber elbow midpoint for visual clarity
    const midX = (px + gx) * 0.5;
    ctx.lineTo(midX, py);
    ctx.lineTo(midX, gy);
    ctx.lineTo(gx, gy);
    ctx.stroke();
    ctx.setLineDash([]);

    ctx.fillStyle = wireColor;
    ctx.beginPath();
    ctx.arc(px, py, 3.2, 0, Math.PI * 2);
    ctx.arc(gx, gy, 3.2, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();

    drawPillBadge(
      ctx,
      midX,
      (py + gy) * 0.5,
      `${plate.id} -> ${gate.id}`,
      wireColor,
    );
  }

  // 3. Interactive props AABBs: Plates, Gates, Crystals, Checkpoints
  for (let i = 0; i < view.plates.length; i++) {
    const plate = view.plates[i];
    if (!plate) {
      continue;
    }
    const col = plate.pressed ? '#34d399' : '#facc15';
    drawAabb(ctx, plate.x, plate.y, plate.w, plate.h, col, 'rgba(250, 204, 21, 0.14)');
    drawPillBadge(
      ctx,
      plate.x + plate.w * 0.5,
      plate.y - 10,
      `PLATE ${plate.pressed ? 'ON' : 'OFF'}`,
      col,
    );
  }

  for (let i = 0; i < view.gates.length; i++) {
    const gate = view.gates[i];
    if (!gate) {
      continue;
    }
    const col = gate.open ? '#34d399' : '#f59e0b';
    drawAabb(
      ctx,
      gate.x,
      gate.y,
      gate.w,
      gate.h,
      col,
      gate.open ? 'rgba(52, 211, 153, 0.08)' : 'rgba(245, 158, 11, 0.16)',
      gate.open,
    );
    drawPillBadge(
      ctx,
      gate.x + gate.w * 0.5,
      gate.y - 10,
      gate.open ? 'GATE OPEN' : 'GATE LOCK',
      col,
    );
  }

  for (let i = 0; i < view.crystals.length; i++) {
    const c = view.crystals[i];
    if (!c) {
      continue;
    }
    const r = 11;
    const col = c.active ? '#34d399' : '#64748b';
    drawAabb(
      ctx,
      c.x - r,
      c.y - r,
      r * 2,
      r * 2,
      col,
      c.active ? 'rgba(52, 211, 153, 0.15)' : 'rgba(100, 116, 139, 0.1)',
      !c.active,
    );
    const label = c.active
      ? 'CRYSTAL'
      : `CRYSTAL ${Math.round(c.respawnRatio * 100)}%`;
    drawPillBadge(ctx, c.x, c.y - r - 10, label, col);
  }

  for (let i = 0; i < view.checkpoints.length; i++) {
    const cp = view.checkpoints[i];
    if (!cp) {
      continue;
    }
    const col = cp.activated ? '#34d399' : '#94a3b8';
    drawAabb(
      ctx,
      cp.x - 10,
      cp.y - 24,
      20,
      24,
      col,
      cp.activated ? 'rgba(52, 211, 153, 0.16)' : 'rgba(148, 163, 184, 0.1)',
    );
    drawPillBadge(
      ctx,
      cp.x,
      cp.y - 34,
      cp.activated ? 'CHK ACTIVE' : 'CHK',
      col,
    );
  }

  // 4. Turret LOS Rays from view.rays
  for (let i = 0; i < view.rays.length; i++) {
    const ray = view.rays[i];
    if (!ray) {
      continue;
    }
    const rayColor = ray.hit ? '#ff3355' : 'rgba(52, 211, 153, 0.7)';
    ctx.save();
    ctx.strokeStyle = rayColor;
    ctx.lineWidth = ray.hit ? 1.6 : 1.1;
    ctx.setLineDash(ray.hit ? [6, 4] : [3, 5]);
    ctx.beginPath();
    ctx.moveTo(ray.x1, ray.y1);
    ctx.lineTo(ray.x2, ray.y2);
    ctx.stroke();
    ctx.setLineDash([]);

    if (ray.hit) {
      ctx.strokeStyle = '#ff3355';
      ctx.lineWidth = 1.6;
      ctx.beginPath();
      ctx.moveTo(ray.x2 - 4, ray.y2 - 4);
      ctx.lineTo(ray.x2 + 4, ray.y2 + 4);
      ctx.moveTo(ray.x2 + 4, ray.y2 - 4);
      ctx.lineTo(ray.x2 - 4, ray.y2 + 4);
      ctx.stroke();
    } else {
      ctx.fillStyle = '#34d399';
      ctx.beginPath();
      ctx.arc(ray.x2, ray.y2, 2.5, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.restore();

    if (ray.label.length > 0) {
      drawPillBadge(
        ctx,
        (ray.x1 + ray.x2) * 0.5,
        (ray.y1 + ray.y2) * 0.5 - 9,
        ray.label,
        ray.hit ? '#ff3355' : '#34d399',
      );
    }
  }

  // 5. Echo recorded hologram trajectory polyline + Echo AABB
  const echo = view.echo;
  if (echo.recordingPath.length > 1) {
    ctx.save();
    ctx.strokeStyle = 'rgba(192, 132, 252, 0.8)';
    ctx.lineWidth = 1.5;
    ctx.setLineDash([4, 3]);
    ctx.beginPath();
    for (let i = 0; i < echo.recordingPath.length; i++) {
      const pt = echo.recordingPath[i];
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

    ctx.fillStyle = '#e9d5ff';
    const step = Math.max(1, Math.floor(echo.recordingPath.length / 18));
    for (let i = 0; i < echo.recordingPath.length; i += step) {
      const pt = echo.recordingPath[i];
      if (pt) {
        ctx.beginPath();
        ctx.arc(pt.x, pt.y, 2, 0, Math.PI * 2);
        ctx.fill();
      }
    }
    ctx.restore();
  }

  if (echo.active) {
    const ex = lerp(echo.prevX, echo.x, t);
    const ey = lerp(echo.prevY, echo.y, t);
    drawAabb(ctx, ex, ey, echo.w, echo.h, '#c084fc', 'rgba(168, 85, 247, 0.18)');
    drawVelocityArrow(
      ctx,
      ex + echo.w * 0.5,
      ey + echo.h * 0.5,
      echo.vx,
      echo.vy,
      '#c084fc',
    );
    drawPillBadge(
      ctx,
      ex + echo.w * 0.5,
      ey - 11,
      `ECHO ${Math.round(echo.progress * 100)}%`,
      '#c084fc',
    );
    if (echo.slashActive) {
      const ecx = ex + echo.w * 0.5 + echo.slashDirX * 26;
      const ecy = ey + echo.h * 0.5 + echo.slashDirY * 22;
      drawAabb(
        ctx,
        ecx - 22,
        ecy - 18,
        44,
        36,
        '#e9d5ff',
        'rgba(192, 132, 252, 0.16)',
        true,
      );
    }
  }

  // 6. Enemies AABB + AI state badges + velocity vectors
  for (let i = 0; i < view.enemies.length; i++) {
    const e = view.enemies[i];
    if (!e || !e.alive) {
      continue;
    }
    const ex = lerp(e.prevX, e.x, t);
    const ey = lerp(e.prevY, e.y, t);
    const color = e.stunned
      ? '#fde047'
      : e.shieldActive
        ? '#f59e0b'
        : '#ff3355';
    const fill = e.stunned
      ? 'rgba(253, 224, 71, 0.16)'
      : e.shieldActive
        ? 'rgba(245, 158, 11, 0.16)'
        : 'rgba(255, 51, 85, 0.16)';

    drawAabb(ctx, ex, ey, e.w, e.h, color, fill);
    drawVelocityArrow(
      ctx,
      ex + e.w * 0.5,
      ey + e.h * 0.5,
      e.vx,
      e.vy,
      color,
    );

    const stateLabel = e.stunned
      ? 'STUN'
      : e.telegraph > 0.01
        ? `${e.state.toUpperCase()} ${Math.round(e.telegraph * 100)}%`
        : e.state.toUpperCase();
    const badge = `${e.kind.toUpperCase()} · ${stateLabel} · ${e.hp}/${e.maxHp}`;
    drawPillBadge(ctx, ex + e.w * 0.5, ey - 12, badge, color);
  }

  // 7. Boss AABB + phase/state/stagger label + velocity vector
  const boss = view.boss;
  if (boss && boss.active && boss.alive) {
    const bx = lerp(boss.prevX, boss.x, t);
    const by = lerp(boss.prevY, boss.y, t);
    const bColor =
      boss.staggerTimer > 0
        ? '#fde047'
        : boss.shieldActive
          ? '#f59e0b'
          : '#ff1f4c';

    drawAabb(ctx, bx, by, boss.w, boss.h, bColor, 'rgba(255, 31, 76, 0.16)');
    drawVelocityArrow(
      ctx,
      bx + boss.w * 0.5,
      by + boss.h * 0.5,
      boss.vx,
      boss.vy,
      bColor,
    );

    const staggerPart =
      boss.staggerTimer > 0 ? ` STAGGER ${boss.staggerTimer.toFixed(1)}s` : '';
    const telePart =
      boss.telegraph > 0.01 ? ` ${Math.round(boss.telegraph * 100)}%` : '';
    const bossLabel = `${boss.name} P${boss.phase} · ${boss.state.toUpperCase()}${telePart}${staggerPart} · HP ${boss.hp}/${boss.maxHp}`;
    drawPillBadge(ctx, bx + boss.w * 0.5, by - 14, bossLabel, bColor);
  }

  // 8. Bullets circle hitboxes + velocity arrows
  for (let i = 0; i < view.bullets.length; i++) {
    const b = view.bullets[i];
    if (!b || !b.active) {
      continue;
    }
    const bx = lerp(b.prevX, b.x, t);
    const by = lerp(b.prevY, b.y, t);
    const col = b.parried
      ? '#fde047'
      : b.owner === 'player'
        ? '#22e6ff'
        : b.owner === 'echo'
          ? '#c084fc'
          : '#ff3355';

    ctx.save();
    ctx.strokeStyle = col;
    ctx.fillStyle = b.parried
      ? 'rgba(253, 224, 71, 0.25)'
      : 'rgba(255, 51, 85, 0.2)';
    ctx.lineWidth = 1.4;
    ctx.beginPath();
    ctx.arc(bx, by, b.radius + 1.5, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();
    ctx.restore();

    drawVelocityArrow(ctx, bx, by, b.vx, b.vy, col, 0.08, 42);
  }

  // 9. Player AABB + slash zone + velocity vector + state badge
  const p = view.player;
  if (p.alive) {
    const px = lerp(p.prevX, p.x, t);
    const py = lerp(p.prevY, p.y, t);
    const pcx = px + p.w * 0.5;
    const pcy = py + p.h * 0.5;

    drawAabb(ctx, px, py, p.w, p.h, '#22e6ff', 'rgba(34, 230, 255, 0.16)');
    drawVelocityArrow(ctx, pcx, pcy, p.vx, p.vy, '#22e6ff');

    // Active slash hitbox zone
    if (p.slashTimer > 0) {
      const sDirLen = Math.hypot(p.slashDirX, p.slashDirY) || 1;
      const sx = pcx + (p.slashDirX / sDirLen) * 28;
      const sy = pcy + (p.slashDirY / sDirLen) * 24;
      drawAabb(
        ctx,
        sx - 24,
        sy - 20,
        48,
        40,
        '#f8fafc',
        'rgba(34, 230, 255, 0.2)',
        true,
      );
      drawPillBadge(ctx, sx, sy - 27, 'SLASH', '#f8fafc');
    }

    const flags: string[] = [p.anim.toUpperCase()];
    if (p.grounded) {
      flags.push('GND');
    } else if (p.onWall !== 0) {
      flags.push(p.onWall < 0 ? 'WALL-L' : 'WALL-R');
    } else {
      flags.push('AIR');
    }
    if (p.coyoteTicks > 0 && !p.grounded) {
      flags.push(`COY:${p.coyoteTicks}`);
    }
    if (p.jumpBufferTicks > 0) {
      flags.push(`BUF:${p.jumpBufferTicks}`);
    }
    if (p.dashReady) {
      flags.push('DASH');
    }
    drawPillBadge(ctx, pcx, py - 12, flags.join(' · '), '#22e6ff');
  }

  ctx.restore();
}
