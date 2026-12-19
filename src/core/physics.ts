// Deterministic 2D tile & solid-rect collision, sweeping raycasts, and Celeste-style corner correction.

import {
  TILE_SIZE,
  TileType,
  type LevelData,
  type Rect,
} from './contracts';

export interface SolidRect {
  readonly x: number;
  readonly y: number;
  readonly w: number;
  readonly h: number;
}

export interface MoveResult {
  x: number;
  y: number;
  vx: number;
  vy: number;
  hitX: boolean;
  hitY: boolean;
  grounded: boolean;
  hitCeiling: boolean;
  onWall: -1 | 0 | 1;
  cornerCorrected: boolean;
}

export interface SweepHit {
  hit: boolean;
  t: number;
  hx: number;
  hy: number;
  nx: number;
  ny: number;
}

export interface RaycastHit {
  hit: boolean;
  t: number;
  x: number;
  y: number;
  nx: number;
  ny: number;
}

const SKIN = 1e-4;
const SUBSTEP_MAX_PX = 8;
const MAX_COLLISION_SUBSTEPS = 64;
const CORNER_CORRECTION_PX = 6;
const ONEWAY_SNAP_TOLERANCE_PX = 6;
const MAX_ABS_COORD = 1e6;
const MAX_ABS_VEL = 1e5;
const MAX_ABS_DT = 10;

function clampTileIndex(value: number, max: number): number {
  if (value < -1) return -1;
  if (value > max) return max;
  return value;
}

export function getTile(level: LevelData, tx: number, ty: number): TileType {
  if (tx < 0 || tx >= level.width || ty < 0) {
    return TileType.SOLID;
  }
  if (ty >= level.height) {
    return TileType.EMPTY;
  }
  const value = level.grid[ty * level.width + tx];
  if (value === undefined) {
    return TileType.EMPTY;
  }
  return value as TileType;
}

export function isSolidTile(t: TileType): boolean {
  return t === TileType.SOLID;
}

export function rectOverlap(a: Rect, b: Rect): boolean {
  return (
    a.x < b.x + b.w &&
    a.x + a.w > b.x &&
    a.y < b.y + b.h &&
    a.y + a.h > b.y
  );
}

export function sweepSegmentAABB(
  x1: number,
  y1: number,
  x2: number,
  y2: number,
  box: Rect,
): SweepHit {
  const minX = box.x;
  const maxX = box.x + box.w;
  const minY = box.y;
  const maxY = box.y + box.h;
  const dx = x2 - x1;
  const dy = y2 - y1;

  // Segment starts inside or on the boundary of the AABB.
  if (x1 >= minX && x1 <= maxX && y1 >= minY && y1 <= maxY) {
    const distLeft = x1 - minX;
    const distRight = maxX - x1;
    const distTop = y1 - minY;
    const distBottom = maxY - y1;
    let nx = 0;
    let ny = 0;
    const minDist = Math.min(distLeft, distRight, distTop, distBottom);
    if (minDist === distLeft) {
      nx = -1;
    } else if (minDist === distRight) {
      nx = 1;
    } else if (minDist === distTop) {
      ny = -1;
    } else {
      ny = 1;
    }
    return { hit: true, t: 0, hx: x1, hy: y1, nx, ny };
  }

  let tmin = 0;
  let tmax = 1;
  let nx = 0;
  let ny = 0;

  if (dx === 0) {
    if (x1 < minX || x1 > maxX) {
      return { hit: false, t: 1, hx: x2, hy: y2, nx: 0, ny: 0 };
    }
  } else {
    const invDx = 1 / dx;
    const tx1 = (minX - x1) * invDx;
    const tx2 = (maxX - x1) * invDx;
    const tEnterX = tx1 < tx2 ? tx1 : tx2;
    const tExitX = tx1 < tx2 ? tx2 : tx1;
    const enterNx = dx > 0 ? -1 : 1;

    if (tEnterX > tmin) {
      tmin = tEnterX;
      nx = enterNx;
      ny = 0;
    }
    if (tExitX < tmax) {
      tmax = tExitX;
    }
    if (tmin > tmax) {
      return { hit: false, t: 1, hx: x2, hy: y2, nx: 0, ny: 0 };
    }
  }

  if (dy === 0) {
    if (y1 < minY || y1 > maxY) {
      return { hit: false, t: 1, hx: x2, hy: y2, nx: 0, ny: 0 };
    }
  } else {
    const invDy = 1 / dy;
    const ty1 = (minY - y1) * invDy;
    const ty2 = (maxY - y1) * invDy;
    const tEnterY = ty1 < ty2 ? ty1 : ty2;
    const tExitY = ty1 < ty2 ? ty2 : ty1;
    const enterNy = dy > 0 ? -1 : 1;

    if (tEnterY > tmin) {
      tmin = tEnterY;
      nx = 0;
      ny = enterNy;
    }
    if (tExitY < tmax) {
      tmax = tExitY;
    }
    if (tmin > tmax) {
      return { hit: false, t: 1, hx: x2, hy: y2, nx: 0, ny: 0 };
    }
  }

  if (tmin < 0 || tmin > 1 || tmin > tmax) {
    return { hit: false, t: 1, hx: x2, hy: y2, nx: 0, ny: 0 };
  }

  return {
    hit: true,
    t: tmin,
    hx: x1 + dx * tmin,
    hy: y1 + dy * tmin,
    nx,
    ny,
  };
}

export function raycastWorld(
  level: LevelData,
  closedGates: readonly SolidRect[],
  x1: number,
  y1: number,
  x2: number,
  y2: number,
  inflatePx = 0,
): RaycastHit {
  if (
    !Number.isFinite(x1) ||
    !Number.isFinite(y1) ||
    !Number.isFinite(x2) ||
    !Number.isFinite(y2) ||
    Math.abs(x1) > MAX_ABS_COORD ||
    Math.abs(y1) > MAX_ABS_COORD ||
    Math.abs(x2) > MAX_ABS_COORD ||
    Math.abs(y2) > MAX_ABS_COORD ||
    (Number.isFinite(inflatePx) && Math.abs(inflatePx) > MAX_ABS_COORD)
  ) {
    return { hit: false, t: 1, x: x2, y: y2, nx: 0, ny: 0 };
  }

  const pad = Number.isFinite(inflatePx) && inflatePx > 0 ? inflatePx : 0;

  let bestHit = false;
  let bestT = 1;
  let bestX = x2;
  let bestY = y2;
  let bestNx = 0;
  let bestNy = 0;

  const dx = x2 - x1;
  const dy = y2 - y1;

  const minY = Math.min(y1, y2) - pad;
  const maxY = Math.max(y1, y2) + pad;
  const minTy = Math.max(-1, Math.floor(minY / TILE_SIZE));
  const maxTy = Math.min(level.height, Math.floor(maxY / TILE_SIZE));

  for (let ty = minTy; ty <= maxTy; ty++) {
    let segMinX: number;
    let segMaxX: number;
    if (dy === 0) {
      segMinX = Math.min(x1, x2);
      segMaxX = Math.max(x1, x2);
    } else {
      const rowTop = ty * TILE_SIZE - pad;
      const rowBottom = (ty + 1) * TILE_SIZE + pad;
      const tA = (rowTop - y1) / dy;
      const tB = (rowBottom - y1) / dy;
      const tLow = Math.max(0, Math.min(tA, tB));
      const tHigh = Math.min(1, Math.max(tA, tB));
      if (tLow > tHigh) {
        continue;
      }
      const xa = x1 + dx * tLow;
      const xb = x1 + dx * tHigh;
      segMinX = Math.min(xa, xb);
      segMaxX = Math.max(xa, xb);
    }

    const minTx = Math.max(-1, Math.floor((segMinX - pad) / TILE_SIZE) - 1);
    const maxTx = Math.min(level.width, Math.floor((segMaxX + pad) / TILE_SIZE) + 1);

    for (let tx = minTx; tx <= maxTx; tx++) {
      if (!isSolidTile(getTile(level, tx, ty))) {
        continue;
      }
      const res = sweepSegmentAABB(x1, y1, x2, y2, {
        x: tx * TILE_SIZE - pad,
        y: ty * TILE_SIZE - pad,
        w: TILE_SIZE + pad * 2,
        h: TILE_SIZE + pad * 2,
      });
      if (res.hit && (!bestHit || res.t < bestT)) {
        bestHit = true;
        bestT = res.t;
        bestX = res.hx;
        bestY = res.hy;
        bestNx = res.nx;
        bestNy = res.ny;
      }
    }
  }

  for (let i = 0; i < closedGates.length; i++) {
    const gate = closedGates[i];
    if (gate === undefined) {
      continue;
    }
    const res = sweepSegmentAABB(
      x1,
      y1,
      x2,
      y2,
      pad > 0
        ? {
            x: gate.x - pad,
            y: gate.y - pad,
            w: gate.w + pad * 2,
            h: gate.h + pad * 2,
          }
        : gate,
    );
    if (res.hit && (!bestHit || res.t < bestT)) {
      bestHit = true;
      bestT = res.t;
      bestX = res.hx;
      bestY = res.hy;
      bestNx = res.nx;
      bestNy = res.ny;
    }
  }

  return {
    hit: bestHit,
    t: bestT,
    x: bestX,
    y: bestY,
    nx: bestNx,
    ny: bestNy,
  };
}

export function overlapsAnySolid(
  level: LevelData,
  closedGates: readonly SolidRect[],
  x: number,
  y: number,
  w: number,
  h: number,
): boolean {
  if (
    !Number.isFinite(x) ||
    !Number.isFinite(y) ||
    !Number.isFinite(w) ||
    !Number.isFinite(h) ||
    Math.abs(x) > MAX_ABS_COORD ||
    Math.abs(y) > MAX_ABS_COORD ||
    Math.abs(w) > MAX_ABS_COORD ||
    Math.abs(h) > MAX_ABS_COORD
  ) {
    return false;
  }

  const left = x + SKIN;
  const right = x + w - SKIN;
  const top = y + SKIN;
  const bottom = y + h - SKIN;

  const minTx = clampTileIndex(Math.floor(left / TILE_SIZE), level.width);
  const maxTx = clampTileIndex(Math.floor(right / TILE_SIZE), level.width);
  const minTy = clampTileIndex(Math.floor(top / TILE_SIZE), level.height);
  const maxTy = clampTileIndex(Math.floor(bottom / TILE_SIZE), level.height);

  for (let ty = minTy; ty <= maxTy; ty++) {
    for (let tx = minTx; tx <= maxTx; tx++) {
      if (isSolidTile(getTile(level, tx, ty))) {
        return true;
      }
    }
  }

  for (let i = 0; i < closedGates.length; i++) {
    const g = closedGates[i];
    if (g === undefined) {
      continue;
    }
    if (left < g.x + g.w && right > g.x && top < g.y + g.h && bottom > g.y) {
      return true;
    }
  }

  return false;
}

function tryCeilingCornerCorrection(
  level: LevelData,
  closedGates: readonly SolidRect[],
  x: number,
  y: number,
  prevY: number,
  w: number,
  h: number,
): { corrected: boolean; newX: number } {
  // Collect candidate horizontal nudges (up to CORNER_CORRECTION_PX) from overlapped ceiling solids.
  const left = x + SKIN;
  const right = x + w - SKIN;
  const top = y + SKIN;
  const bottom = y + h - SKIN;

  const minTx = clampTileIndex(Math.floor(left / TILE_SIZE), level.width);
  const maxTx = clampTileIndex(Math.floor(right / TILE_SIZE), level.width);
  const minTy = clampTileIndex(Math.floor(top / TILE_SIZE), level.height);
  const maxTy = clampTileIndex(Math.floor(bottom / TILE_SIZE), level.height);

  let bestNudge = CORNER_CORRECTION_PX + 1;
  let bestNewX = x;

  const considerCandidate = (candidateX: number): void => {
    const dist = Math.abs(candidateX - x);
    if (dist <= 0 || dist > CORNER_CORRECTION_PX || dist >= bestNudge) {
      return;
    }
    if (
      !overlapsAnySolid(level, closedGates, candidateX, y, w, h) &&
      !overlapsAnySolid(level, closedGates, candidateX, prevY, w, h)
    ) {
      bestNudge = dist;
      bestNewX = candidateX;
    }
  };

  for (let ty = minTy; ty <= maxTy; ty++) {
    for (let tx = minTx; tx <= maxTx; tx++) {
      if (!isSolidTile(getTile(level, tx, ty))) {
        continue;
      }
      const tileLeft = tx * TILE_SIZE;
      const tileRight = tileLeft + TILE_SIZE;
      // Nudge left so right edge aligns with tileLeft.
      if (x + w > tileLeft && x + w - tileLeft <= CORNER_CORRECTION_PX) {
        considerCandidate(tileLeft - w);
      }
      // Nudge right so left edge aligns with tileRight.
      if (x < tileRight && tileRight - x <= CORNER_CORRECTION_PX) {
        considerCandidate(tileRight);
      }
    }
  }

  for (let i = 0; i < closedGates.length; i++) {
    const g = closedGates[i];
    if (g === undefined) {
      continue;
    }
    if (left < g.x + g.w && right > g.x && top < g.y + g.h && bottom > g.y) {
      if (x + w > g.x && x + w - g.x <= CORNER_CORRECTION_PX) {
        considerCandidate(g.x - w);
      }
      if (x < g.x + g.w && g.x + g.w - x <= CORNER_CORRECTION_PX) {
        considerCandidate(g.x + g.w);
      }
    }
  }

  if (bestNudge <= CORNER_CORRECTION_PX) {
    return { corrected: true, newX: bestNewX };
  }
  return { corrected: false, newX: x };
}

export function moveAndCollide(
  level: LevelData,
  closedGates: readonly SolidRect[],
  rect: { x: number; y: number; w: number; h: number },
  vx: number,
  vy: number,
  dt: number,
  dropThroughOneWay = false,
): MoveResult {
  if (
    !Number.isFinite(rect.x) ||
    !Number.isFinite(rect.y) ||
    !Number.isFinite(rect.w) ||
    !Number.isFinite(rect.h) ||
    !Number.isFinite(vx) ||
    !Number.isFinite(vy) ||
    !Number.isFinite(dt) ||
    Math.abs(rect.x) > MAX_ABS_COORD ||
    Math.abs(rect.y) > MAX_ABS_COORD ||
    Math.abs(rect.w) > MAX_ABS_COORD ||
    Math.abs(rect.h) > MAX_ABS_COORD ||
    Math.abs(vx) > MAX_ABS_VEL ||
    Math.abs(vy) > MAX_ABS_VEL ||
    Math.abs(dt) > MAX_ABS_DT
  ) {
    return {
      x: Number.isFinite(rect.x) ? rect.x : 0,
      y: Number.isFinite(rect.y) ? rect.y : 0,
      vx: 0,
      vy: 0,
      hitX: false,
      hitY: false,
      grounded: false,
      hitCeiling: false,
      onWall: 0,
      cornerCorrected: false,
    };
  }

  let x = rect.x;
  let y = rect.y;
  const w = rect.w > 0 ? rect.w : 1;
  const h = rect.h > 0 ? rect.h : 1;
  let curVx = vx;
  let curVy = vy;
  const safeDt = dt > 0 ? dt : 0;

  let hitX = false;
  let hitY = false;
  let grounded = false;
  let hitCeiling = false;
  let cornerCorrected = false;

  const totalDx = curVx * safeDt;
  const totalDy = curVy * safeDt;
  const maxDelta = Math.max(Math.abs(totalDx), Math.abs(totalDy));
  const rawSteps =
    Number.isFinite(maxDelta) && maxDelta > SUBSTEP_MAX_PX
      ? Math.ceil(maxDelta / SUBSTEP_MAX_PX)
      : 1;
  const steps = Math.max(1, Math.min(MAX_COLLISION_SUBSTEPS, rawSteps));
  const stepDt = safeDt / steps;

  for (let s = 0; s < steps; s++) {
    // --- Axis X ---
    if (curVx !== 0) {
      x += curVx * stepDt;
      const minTx = clampTileIndex(Math.floor((x + SKIN) / TILE_SIZE), level.width);
      const maxTx = clampTileIndex(Math.floor((x + w - SKIN) / TILE_SIZE), level.width);
      const minTy = clampTileIndex(Math.floor((y + SKIN) / TILE_SIZE), level.height);
      const maxTy = clampTileIndex(Math.floor((y + h - SKIN) / TILE_SIZE), level.height);

      let resolvedX = false;
      if (curVx > 0) {
        let snapX = x;
        for (let ty = minTy; ty <= maxTy; ty++) {
          for (let tx = minTx; tx <= maxTx; tx++) {
            if (isSolidTile(getTile(level, tx, ty))) {
              const candidate = tx * TILE_SIZE - w;
              if (!resolvedX || candidate < snapX) {
                snapX = candidate;
                resolvedX = true;
              }
            }
          }
        }
        for (let i = 0; i < closedGates.length; i++) {
          const g = closedGates[i];
          if (g === undefined) {
            continue;
          }
          if (
            x + SKIN < g.x + g.w &&
            x + w - SKIN > g.x &&
            y + SKIN < g.y + g.h &&
            y + h - SKIN > g.y
          ) {
            const candidate = g.x - w;
            if (!resolvedX || candidate < snapX) {
              snapX = candidate;
              resolvedX = true;
            }
          }
        }
        if (resolvedX) {
          x = snapX;
          curVx = 0;
          hitX = true;
        }
      } else {
        let snapX = x;
        for (let ty = minTy; ty <= maxTy; ty++) {
          for (let tx = minTx; tx <= maxTx; tx++) {
            if (isSolidTile(getTile(level, tx, ty))) {
              const candidate = (tx + 1) * TILE_SIZE;
              if (!resolvedX || candidate > snapX) {
                snapX = candidate;
                resolvedX = true;
              }
            }
          }
        }
        for (let i = 0; i < closedGates.length; i++) {
          const g = closedGates[i];
          if (g === undefined) {
            continue;
          }
          if (
            x + SKIN < g.x + g.w &&
            x + w - SKIN > g.x &&
            y + SKIN < g.y + g.h &&
            y + h - SKIN > g.y
          ) {
            const candidate = g.x + g.w;
            if (!resolvedX || candidate > snapX) {
              snapX = candidate;
              resolvedX = true;
            }
          }
        }
        if (resolvedX) {
          x = snapX;
          curVx = 0;
          hitX = true;
        }
      }
    }

    // --- Axis Y ---
    const prevY = y;
    const prevBottom = prevY + h;
    if (curVy !== 0) {
      y += curVy * stepDt;

      // Celeste-style upward corner correction before resolving ceiling collision.
      if (curVy < 0 && overlapsAnySolid(level, closedGates, x, y, w, h)) {
        const nudge = tryCeilingCornerCorrection(level, closedGates, x, y, prevY, w, h);
        if (nudge.corrected) {
          x = nudge.newX;
          cornerCorrected = true;
        }
      }

      const minTx = clampTileIndex(Math.floor((x + SKIN) / TILE_SIZE), level.width);
      const maxTx = clampTileIndex(Math.floor((x + w - SKIN) / TILE_SIZE), level.width);
      const minTy = clampTileIndex(Math.floor((y + SKIN) / TILE_SIZE), level.height);
      const maxTy = clampTileIndex(Math.floor((y + h - SKIN) / TILE_SIZE), level.height);

      let resolvedY = false;
      if (curVy > 0) {
        let snapY = y;
        for (let ty = minTy; ty <= maxTy; ty++) {
          for (let tx = minTx; tx <= maxTx; tx++) {
            if (isSolidTile(getTile(level, tx, ty))) {
              const candidate = ty * TILE_SIZE - h;
              if (!resolvedY || candidate < snapY) {
                snapY = candidate;
                resolvedY = true;
              }
            }
          }
        }
        for (let i = 0; i < closedGates.length; i++) {
          const g = closedGates[i];
          if (g === undefined) {
            continue;
          }
          if (
            x + SKIN < g.x + g.w &&
            x + w - SKIN > g.x &&
            y + SKIN < g.y + g.h &&
            y + h - SKIN > g.y
          ) {
            const candidate = g.y - h;
            if (!resolvedY || candidate < snapY) {
              snapY = candidate;
              resolvedY = true;
            }
          }
        }

        // One-way platforms: collide only when falling and crossing top surface.
        if (!dropThroughOneWay) {
          const currBottom = y + h;
          const owMinTy = clampTileIndex(
            Math.floor(Math.min(prevBottom, currBottom) / TILE_SIZE),
            level.height,
          );
          const owMaxTy = clampTileIndex(Math.floor(currBottom / TILE_SIZE), level.height);
          for (let ty = owMinTy; ty <= owMaxTy; ty++) {
            const tileTop = ty * TILE_SIZE;
            if (prevBottom <= tileTop + ONEWAY_SNAP_TOLERANCE_PX && currBottom >= tileTop) {
              for (let tx = minTx; tx <= maxTx; tx++) {
                if (getTile(level, tx, ty) === TileType.ONEWAY) {
                  const candidate = tileTop - h;
                  if (!resolvedY || candidate < snapY) {
                    snapY = candidate;
                    resolvedY = true;
                  }
                }
              }
            }
          }
        }

        if (resolvedY) {
          y = snapY;
          curVy = 0;
          hitY = true;
          grounded = true;
        }
      } else {
        let snapY = y;
        for (let ty = minTy; ty <= maxTy; ty++) {
          for (let tx = minTx; tx <= maxTx; tx++) {
            if (isSolidTile(getTile(level, tx, ty))) {
              const candidate = (ty + 1) * TILE_SIZE;
              if (!resolvedY || candidate > snapY) {
                snapY = candidate;
                resolvedY = true;
              }
            }
          }
        }
        for (let i = 0; i < closedGates.length; i++) {
          const g = closedGates[i];
          if (g === undefined) {
            continue;
          }
          if (
            x + SKIN < g.x + g.w &&
            x + w - SKIN > g.x &&
            y + SKIN < g.y + g.h &&
            y + h - SKIN > g.y
          ) {
            const candidate = g.y + g.h;
            if (!resolvedY || candidate > snapY) {
              snapY = candidate;
              resolvedY = true;
            }
          }
        }
        if (resolvedY) {
          y = snapY;
          curVy = 0;
          hitY = true;
          hitCeiling = true;
        }
      }
    }
  }

  // Ground probe when resting at vy === 0 (e.g., horizontal dash along ground or stationary query).
  if (!grounded && curVy >= 0) {
    if (overlapsAnySolid(level, closedGates, x, y + 1, w, h)) {
      grounded = true;
    } else if (!dropThroughOneWay) {
      const bottom = y + h;
      const footTy = Math.floor((bottom + 0.5) / TILE_SIZE);
      const tileTop = footTy * TILE_SIZE;
      if (bottom >= tileTop - 0.5 && bottom <= tileTop + 1) {
        const minTx = clampTileIndex(Math.floor((x + SKIN) / TILE_SIZE), level.width);
        const maxTx = clampTileIndex(Math.floor((x + w - SKIN) / TILE_SIZE), level.width);
        for (let tx = minTx; tx <= maxTx; tx++) {
          if (getTile(level, tx, footTy) === TileType.ONEWAY) {
            grounded = true;
            break;
          }
        }
      }
    }
  }

  // Wall touch probe when airborne (within 1px of a solid tile or closed gate).
  let onWall: -1 | 0 | 1 = 0;
  if (!grounded) {
    const probeY = y + 2;
    const probeH = Math.max(1, h - 4);
    const touchLeft = overlapsAnySolid(level, closedGates, x - 1, probeY, 1, probeH);
    const touchRight = overlapsAnySolid(level, closedGates, x + w, probeY, 1, probeH);
    if (touchLeft && !touchRight) {
      onWall = -1;
    } else if (touchRight && !touchLeft) {
      onWall = 1;
    } else if (touchLeft && touchRight) {
      onWall = vx < 0 ? -1 : 1;
    }
  }

  return {
    x,
    y,
    vx: curVx,
    vy: curVy,
    hitX,
    hitY,
    grounded,
    hitCeiling,
    onWall,
    cornerCorrected,
  };
}

export function isPointOrRectOnSpike(
  level: LevelData,
  rect: Rect,
  insetPx = 5,
): boolean {
  if (
    !Number.isFinite(rect.x) ||
    !Number.isFinite(rect.y) ||
    !Number.isFinite(rect.w) ||
    !Number.isFinite(rect.h) ||
    Math.abs(rect.x) > MAX_ABS_COORD ||
    Math.abs(rect.y) > MAX_ABS_COORD ||
    Math.abs(rect.w) > MAX_ABS_COORD ||
    Math.abs(rect.h) > MAX_ABS_COORD
  ) {
    return false;
  }

  const minTx = Math.max(-1, Math.floor(rect.x / TILE_SIZE));
  const maxTx = Math.min(level.width, Math.floor((rect.x + rect.w) / TILE_SIZE));
  const minTy = Math.max(-1, Math.floor(rect.y / TILE_SIZE));
  const maxTy = Math.min(level.height, Math.floor((rect.y + rect.h) / TILE_SIZE));

  const spikeW = Math.max(1, TILE_SIZE - 2 * insetPx);
  const isPoint = rect.w === 0 && rect.h === 0;

  for (let ty = minTy; ty <= maxTy; ty++) {
    for (let tx = minTx; tx <= maxTx; tx++) {
      if (getTile(level, tx, ty) !== TileType.SPIKE) {
        continue;
      }
      const spikeRect: Rect = {
        x: tx * TILE_SIZE + insetPx,
        y: ty * TILE_SIZE + 12,
        w: spikeW,
        h: 20,
      };
      if (isPoint) {
        if (
          rect.x >= spikeRect.x &&
          rect.x <= spikeRect.x + spikeRect.w &&
          rect.y >= spikeRect.y &&
          rect.y <= spikeRect.y + spikeRect.h
        ) {
          return true;
        }
      } else if (rectOverlap(rect, spikeRect)) {
        return true;
      }
    }
  }

  return false;
}

export function isRectTouchingGoal(level: LevelData, rect: Rect): boolean {
  const goalRect: Rect = {
    x: level.goal.tx * TILE_SIZE,
    y: level.goal.ty * TILE_SIZE,
    w: TILE_SIZE,
    h: TILE_SIZE,
  };
  return rectOverlap(rect, goalRect);
}
