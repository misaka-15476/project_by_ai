#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ChronoEcho.Core
{
    public readonly struct SolidRect
    {
        public readonly float X;
        public readonly float Y;
        public readonly float W;
        public readonly float H;

        public SolidRect(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public RectF ToRectF()
        {
            return new RectF(X, Y, W, H);
        }
    }

    public struct MoveResult
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public bool HitX;
        public bool HitY;
        public bool Grounded;
        public bool HitCeiling;
        public int OnWall;
        public bool CornerCorrected;
    }

    public struct SweepHit
    {
        public bool Hit;
        public float T;
        public float Hx;
        public float Hy;
        public float Nx;
        public float Ny;
    }

    public struct RaycastHit
    {
        public bool Hit;
        public float T;
        public float X;
        public float Y;
        public float Nx;
        public float Ny;
    }

    /// <summary>
    /// Deterministic 2D tile &amp; solid-rect collision, sweeping raycasts, and Celeste-style corner correction.
    /// Exact C# port of Astra-audited TypeScript src/core/physics.ts.
    /// </summary>
    public static class Physics2D
    {
        public const float Skin = 1e-4f;
        public const float SubstepMaxPx = 8f;
        public const int MaxSubstepsHardCap = 64;
        public const float CornerCorrectionPx = 6f;
        public const float OneWaySnapTolerancePx = 6f;
        public const float MaxAbsCoord = 1e6f;
        public const float MaxAbsVel = 1e5f;
        public const float MaxAbsDt = 10f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int FloorToInt(float v)
        {
            return (int)Math.Floor((double)v);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ClampTileIndex(int value, int max)
        {
            if (value < -1) return -1;
            if (value > max) return max;
            return value;
        }

        public static TileType GetTile(LevelData level, int tx, int ty)
        {
            if (tx < 0 || tx >= level.Width || ty < 0)
            {
                return TileType.Solid;
            }
            if (ty >= level.Height)
            {
                return TileType.Empty;
            }
            int idx = ty * level.Width + tx;
            if (level.Grid == null || idx < 0 || idx >= level.Grid.Length)
            {
                return TileType.Empty;
            }
            return (TileType)level.Grid[idx];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsSolidTile(TileType t)
        {
            return t == TileType.Solid;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool RectOverlap(RectF a, RectF b)
        {
            return a.X < b.X + b.W &&
                   a.X + a.W > b.X &&
                   a.Y < b.Y + b.H &&
                   a.Y + a.H > b.Y;
        }

        public static SweepHit SweepSegmentAABB(float x1, float y1, float x2, float y2, RectF box)
        {
            float minX = box.X;
            float maxX = box.X + box.W;
            float minY = box.Y;
            float maxY = box.Y + box.H;
            float dx = x2 - x1;
            float dy = y2 - y1;

            // Segment starts inside or on the boundary of the AABB.
            if (x1 >= minX && x1 <= maxX && y1 >= minY && y1 <= maxY)
            {
                float distLeft = x1 - minX;
                float distRight = maxX - x1;
                float distTop = y1 - minY;
                float distBottom = maxY - y1;
                float insideNx = 0f;
                float insideNy = 0f;
                float minDist = Math.Min(Math.Min(distLeft, distRight), Math.Min(distTop, distBottom));
                if (minDist == distLeft)
                {
                    insideNx = -1f;
                }
                else if (minDist == distRight)
                {
                    insideNx = 1f;
                }
                else if (minDist == distTop)
                {
                    insideNy = -1f;
                }
                else
                {
                    insideNy = 1f;
                }
                return new SweepHit
                {
                    Hit = true,
                    T = 0f,
                    Hx = x1,
                    Hy = y1,
                    Nx = insideNx,
                    Ny = insideNy,
                };
            }

            float tmin = 0f;
            float tmax = 1f;
            float nx = 0f;
            float ny = 0f;

            if (dx == 0f)
            {
                if (x1 < minX || x1 > maxX)
                {
                    return new SweepHit { Hit = false, T = 1f, Hx = x2, Hy = y2, Nx = 0f, Ny = 0f };
                }
            }
            else
            {
                float invDx = 1f / dx;
                float tx1 = (minX - x1) * invDx;
                float tx2 = (maxX - x1) * invDx;
                float tEnterX = tx1 < tx2 ? tx1 : tx2;
                float tExitX = tx1 < tx2 ? tx2 : tx1;
                float enterNx = dx > 0f ? -1f : 1f;

                if (tEnterX > tmin)
                {
                    tmin = tEnterX;
                    nx = enterNx;
                    ny = 0f;
                }
                if (tExitX < tmax)
                {
                    tmax = tExitX;
                }
                if (tmin > tmax)
                {
                    return new SweepHit { Hit = false, T = 1f, Hx = x2, Hy = y2, Nx = 0f, Ny = 0f };
                }
            }

            if (dy == 0f)
            {
                if (y1 < minY || y1 > maxY)
                {
                    return new SweepHit { Hit = false, T = 1f, Hx = x2, Hy = y2, Nx = 0f, Ny = 0f };
                }
            }
            else
            {
                float invDy = 1f / dy;
                float ty1 = (minY - y1) * invDy;
                float ty2 = (maxY - y1) * invDy;
                float tEnterY = ty1 < ty2 ? ty1 : ty2;
                float tExitY = ty1 < ty2 ? ty2 : ty1;
                float enterNy = dy > 0f ? -1f : 1f;

                if (tEnterY > tmin)
                {
                    tmin = tEnterY;
                    nx = 0f;
                    ny = enterNy;
                }
                if (tExitY < tmax)
                {
                    tmax = tExitY;
                }
                if (tmin > tmax)
                {
                    return new SweepHit { Hit = false, T = 1f, Hx = x2, Hy = y2, Nx = 0f, Ny = 0f };
                }
            }

            if (tmin < 0f || tmin > 1f || tmin > tmax)
            {
                return new SweepHit { Hit = false, T = 1f, Hx = x2, Hy = y2, Nx = 0f, Ny = 0f };
            }

            return new SweepHit
            {
                Hit = true,
                T = tmin,
                Hx = x1 + dx * tmin,
                Hy = y1 + dy * tmin,
                Nx = nx,
                Ny = ny,
            };
        }

        public static RaycastHit RaycastWorld(
            LevelData level,
            IReadOnlyList<SolidRect>? closedGates,
            float x1,
            float y1,
            float x2,
            float y2,
            float inflatePx = 0f)
        {
            if (!IsFinite(x1) ||
                !IsFinite(y1) ||
                !IsFinite(x2) ||
                !IsFinite(y2) ||
                Math.Abs(x1) > MaxAbsCoord ||
                Math.Abs(y1) > MaxAbsCoord ||
                Math.Abs(x2) > MaxAbsCoord ||
                Math.Abs(y2) > MaxAbsCoord ||
                (IsFinite(inflatePx) && Math.Abs(inflatePx) > MaxAbsCoord))
            {
                return new RaycastHit { Hit = false, T = 1f, X = x2, Y = y2, Nx = 0f, Ny = 0f };
            }

            float pad = IsFinite(inflatePx) && inflatePx > 0f ? inflatePx : 0f;

            bool bestHit = false;
            float bestT = 1f;
            float bestX = x2;
            float bestY = y2;
            float bestNx = 0f;
            float bestNy = 0f;

            float dx = x2 - x1;
            float dy = y2 - y1;
            const float tileSize = GameConstants.TileSize;

            float minY = Math.Min(y1, y2) - pad;
            float maxY = Math.Max(y1, y2) + pad;
            int minTy = Math.Max(-1, FloorToInt(minY / tileSize));
            int maxTy = Math.Min(level.Height, FloorToInt(maxY / tileSize));

            for (int ty = minTy; ty <= maxTy; ty++)
            {
                float segMinX;
                float segMaxX;
                if (dy == 0f)
                {
                    segMinX = Math.Min(x1, x2);
                    segMaxX = Math.Max(x1, x2);
                }
                else
                {
                    float rowTop = ty * tileSize - pad;
                    float rowBottom = (ty + 1) * tileSize + pad;
                    float tA = (rowTop - y1) / dy;
                    float tB = (rowBottom - y1) / dy;
                    float tLow = Math.Max(0f, Math.Min(tA, tB));
                    float tHigh = Math.Min(1f, Math.Max(tA, tB));
                    if (tLow > tHigh)
                    {
                        continue;
                    }
                    float xa = x1 + dx * tLow;
                    float xb = x1 + dx * tHigh;
                    segMinX = Math.Min(xa, xb);
                    segMaxX = Math.Max(xa, xb);
                }

                int minTx = Math.Max(-1, FloorToInt((segMinX - pad) / tileSize) - 1);
                int maxTx = Math.Min(level.Width, FloorToInt((segMaxX + pad) / tileSize) + 1);

                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    if (!IsSolidTile(GetTile(level, tx, ty)))
                    {
                        continue;
                    }
                    SweepHit res = SweepSegmentAABB(
                        x1,
                        y1,
                        x2,
                        y2,
                        new RectF(
                            tx * tileSize - pad,
                            ty * tileSize - pad,
                            tileSize + pad * 2f,
                            tileSize + pad * 2f));
                    if (res.Hit && (!bestHit || res.T < bestT))
                    {
                        bestHit = true;
                        bestT = res.T;
                        bestX = res.Hx;
                        bestY = res.Hy;
                        bestNx = res.Nx;
                        bestNy = res.Ny;
                    }
                }
            }

            if (closedGates != null)
            {
                for (int i = 0; i < closedGates.Count; i++)
                {
                    SolidRect gate = closedGates[i];
                    RectF box = pad > 0f
                        ? new RectF(gate.X - pad, gate.Y - pad, gate.W + pad * 2f, gate.H + pad * 2f)
                        : new RectF(gate.X, gate.Y, gate.W, gate.H);
                    SweepHit res = SweepSegmentAABB(x1, y1, x2, y2, box);
                    if (res.Hit && (!bestHit || res.T < bestT))
                    {
                        bestHit = true;
                        bestT = res.T;
                        bestX = res.Hx;
                        bestY = res.Hy;
                        bestNx = res.Nx;
                        bestNy = res.Ny;
                    }
                }
            }

            return new RaycastHit
            {
                Hit = bestHit,
                T = bestT,
                X = bestX,
                Y = bestY,
                Nx = bestNx,
                Ny = bestNy,
            };
        }

        public static bool OverlapsAnySolid(
            LevelData level,
            IReadOnlyList<SolidRect>? closedGates,
            float x,
            float y,
            float w,
            float h)
        {
            if (!IsFinite(x) ||
                !IsFinite(y) ||
                !IsFinite(w) ||
                !IsFinite(h) ||
                Math.Abs(x) > MaxAbsCoord ||
                Math.Abs(y) > MaxAbsCoord ||
                Math.Abs(w) > MaxAbsCoord ||
                Math.Abs(h) > MaxAbsCoord)
            {
                return false;
            }

            const float tileSize = GameConstants.TileSize;
            float left = x + Skin;
            float right = x + w - Skin;
            float top = y + Skin;
            float bottom = y + h - Skin;

            int minTx = ClampTileIndex(FloorToInt(left / tileSize), level.Width);
            int maxTx = ClampTileIndex(FloorToInt(right / tileSize), level.Width);
            int minTy = ClampTileIndex(FloorToInt(top / tileSize), level.Height);
            int maxTy = ClampTileIndex(FloorToInt(bottom / tileSize), level.Height);

            for (int ty = minTy; ty <= maxTy; ty++)
            {
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    if (IsSolidTile(GetTile(level, tx, ty)))
                    {
                        return true;
                    }
                }
            }

            if (closedGates != null)
            {
                for (int i = 0; i < closedGates.Count; i++)
                {
                    SolidRect g = closedGates[i];
                    if (left < g.X + g.W && right > g.X && top < g.Y + g.H && bottom > g.Y)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryCeilingCornerCorrection(
            LevelData level,
            IReadOnlyList<SolidRect>? closedGates,
            float x,
            float y,
            float prevY,
            float w,
            float h,
            out float newX)
        {
            const float tileSize = GameConstants.TileSize;
            float left = x + Skin;
            float right = x + w - Skin;
            float top = y + Skin;
            float bottom = y + h - Skin;

            int minTx = ClampTileIndex(FloorToInt(left / tileSize), level.Width);
            int maxTx = ClampTileIndex(FloorToInt(right / tileSize), level.Width);
            int minTy = ClampTileIndex(FloorToInt(top / tileSize), level.Height);
            int maxTy = ClampTileIndex(FloorToInt(bottom / tileSize), level.Height);

            float bestNudge = CornerCorrectionPx + 1f;
            float bestNewX = x;

            void ConsiderCandidate(float candidateX)
            {
                float dist = Math.Abs(candidateX - x);
                if (dist <= 0f || dist > CornerCorrectionPx || dist >= bestNudge)
                {
                    return;
                }
                if (!OverlapsAnySolid(level, closedGates, candidateX, y, w, h) &&
                    !OverlapsAnySolid(level, closedGates, candidateX, prevY, w, h))
                {
                    bestNudge = dist;
                    bestNewX = candidateX;
                }
            }

            for (int ty = minTy; ty <= maxTy; ty++)
            {
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    if (!IsSolidTile(GetTile(level, tx, ty)))
                    {
                        continue;
                    }
                    float tileLeft = tx * tileSize;
                    float tileRight = tileLeft + tileSize;
                    // Nudge left so right edge aligns with tileLeft.
                    if (x + w > tileLeft && x + w - tileLeft <= CornerCorrectionPx)
                    {
                        ConsiderCandidate(tileLeft - w);
                    }
                    // Nudge right so left edge aligns with tileRight.
                    if (x < tileRight && tileRight - x <= CornerCorrectionPx)
                    {
                        ConsiderCandidate(tileRight);
                    }
                }
            }

            if (closedGates != null)
            {
                for (int i = 0; i < closedGates.Count; i++)
                {
                    SolidRect g = closedGates[i];
                    if (left < g.X + g.W && right > g.X && top < g.Y + g.H && bottom > g.Y)
                    {
                        if (x + w > g.X && x + w - g.X <= CornerCorrectionPx)
                        {
                            ConsiderCandidate(g.X - w);
                        }
                        if (x < g.X + g.W && g.X + g.W - x <= CornerCorrectionPx)
                        {
                            ConsiderCandidate(g.X + g.W);
                        }
                    }
                }
            }

            if (bestNudge <= CornerCorrectionPx)
            {
                newX = bestNewX;
                return true;
            }

            newX = x;
            return false;
        }

        public static MoveResult MoveAndCollide(
            LevelData level,
            IReadOnlyList<SolidRect>? closedGates,
            RectF rect,
            float vx,
            float vy,
            float dt,
            bool dropThroughOneWay = false)
        {
            if (!IsFinite(rect.X) ||
                !IsFinite(rect.Y) ||
                !IsFinite(rect.W) ||
                !IsFinite(rect.H) ||
                !IsFinite(vx) ||
                !IsFinite(vy) ||
                !IsFinite(dt) ||
                Math.Abs(rect.X) > MaxAbsCoord ||
                Math.Abs(rect.Y) > MaxAbsCoord ||
                Math.Abs(rect.W) > MaxAbsCoord ||
                Math.Abs(rect.H) > MaxAbsCoord ||
                Math.Abs(vx) > MaxAbsVel ||
                Math.Abs(vy) > MaxAbsVel ||
                Math.Abs(dt) > MaxAbsDt)
            {
                return new MoveResult
                {
                    X = IsFinite(rect.X) ? rect.X : 0f,
                    Y = IsFinite(rect.Y) ? rect.Y : 0f,
                    Vx = 0f,
                    Vy = 0f,
                    HitX = false,
                    HitY = false,
                    Grounded = false,
                    HitCeiling = false,
                    OnWall = 0,
                    CornerCorrected = false,
                };
            }

            const float tileSize = GameConstants.TileSize;
            float x = rect.X;
            float y = rect.Y;
            float w = rect.W > 0f ? rect.W : 1f;
            float h = rect.H > 0f ? rect.H : 1f;
            float curVx = vx;
            float curVy = vy;
            float safeDt = dt > 0f ? dt : 0f;

            bool hitX = false;
            bool hitY = false;
            bool grounded = false;
            bool hitCeiling = false;
            bool cornerCorrected = false;

            float totalDx = curVx * safeDt;
            float totalDy = curVy * safeDt;
            float maxDelta = Math.Max(Math.Abs(totalDx), Math.Abs(totalDy));
            int rawSteps = IsFinite(maxDelta) && maxDelta > SubstepMaxPx
                ? (int)Math.Ceiling((double)maxDelta / SubstepMaxPx)
                : 1;
            int steps = Math.Max(1, Math.Min(MaxSubstepsHardCap, rawSteps));
            float stepDt = safeDt / steps;

            for (int s = 0; s < steps; s++)
            {
                // --- Axis X ---
                if (curVx != 0f)
                {
                    x += curVx * stepDt;
                    int minTx = ClampTileIndex(FloorToInt((x + Skin) / tileSize), level.Width);
                    int maxTx = ClampTileIndex(FloorToInt((x + w - Skin) / tileSize), level.Width);
                    int minTy = ClampTileIndex(FloorToInt((y + Skin) / tileSize), level.Height);
                    int maxTy = ClampTileIndex(FloorToInt((y + h - Skin) / tileSize), level.Height);

                    bool resolvedX = false;
                    if (curVx > 0f)
                    {
                        float snapX = x;
                        for (int ty = minTy; ty <= maxTy; ty++)
                        {
                            for (int tx = minTx; tx <= maxTx; tx++)
                            {
                                if (IsSolidTile(GetTile(level, tx, ty)))
                                {
                                    float candidate = tx * tileSize - w;
                                    if (!resolvedX || candidate < snapX)
                                    {
                                        snapX = candidate;
                                        resolvedX = true;
                                    }
                                }
                            }
                        }
                        if (closedGates != null)
                        {
                            for (int i = 0; i < closedGates.Count; i++)
                            {
                                SolidRect g = closedGates[i];
                                if (x + Skin < g.X + g.W &&
                                    x + w - Skin > g.X &&
                                    y + Skin < g.Y + g.H &&
                                    y + h - Skin > g.Y)
                                {
                                    float candidate = g.X - w;
                                    if (!resolvedX || candidate < snapX)
                                    {
                                        snapX = candidate;
                                        resolvedX = true;
                                    }
                                }
                            }
                        }
                        if (resolvedX)
                        {
                            x = snapX;
                            curVx = 0f;
                            hitX = true;
                        }
                    }
                    else
                    {
                        float snapX = x;
                        for (int ty = minTy; ty <= maxTy; ty++)
                        {
                            for (int tx = minTx; tx <= maxTx; tx++)
                            {
                                if (IsSolidTile(GetTile(level, tx, ty)))
                                {
                                    float candidate = (tx + 1) * tileSize;
                                    if (!resolvedX || candidate > snapX)
                                    {
                                        snapX = candidate;
                                        resolvedX = true;
                                    }
                                }
                            }
                        }
                        if (closedGates != null)
                        {
                            for (int i = 0; i < closedGates.Count; i++)
                            {
                                SolidRect g = closedGates[i];
                                if (x + Skin < g.X + g.W &&
                                    x + w - Skin > g.X &&
                                    y + Skin < g.Y + g.H &&
                                    y + h - Skin > g.Y)
                                {
                                    float candidate = g.X + g.W;
                                    if (!resolvedX || candidate > snapX)
                                    {
                                        snapX = candidate;
                                        resolvedX = true;
                                    }
                                }
                            }
                        }
                        if (resolvedX)
                        {
                            x = snapX;
                            curVx = 0f;
                            hitX = true;
                        }
                    }
                }

                // --- Axis Y ---
                float prevY = y;
                float prevBottom = prevY + h;
                if (curVy != 0f)
                {
                    y += curVy * stepDt;

                    // Celeste-style upward corner correction before resolving ceiling collision.
                    if (curVy < 0f && OverlapsAnySolid(level, closedGates, x, y, w, h))
                    {
                        if (TryCeilingCornerCorrection(level, closedGates, x, y, prevY, w, h, out float nudgedX))
                        {
                            x = nudgedX;
                            cornerCorrected = true;
                        }
                    }

                    int minTx = ClampTileIndex(FloorToInt((x + Skin) / tileSize), level.Width);
                    int maxTx = ClampTileIndex(FloorToInt((x + w - Skin) / tileSize), level.Width);
                    int minTy = ClampTileIndex(FloorToInt((y + Skin) / tileSize), level.Height);
                    int maxTy = ClampTileIndex(FloorToInt((y + h - Skin) / tileSize), level.Height);

                    bool resolvedY = false;
                    if (curVy > 0f)
                    {
                        float snapY = y;
                        for (int ty = minTy; ty <= maxTy; ty++)
                        {
                            for (int tx = minTx; tx <= maxTx; tx++)
                            {
                                if (IsSolidTile(GetTile(level, tx, ty)))
                                {
                                    float candidate = ty * tileSize - h;
                                    // Never snap an actor above the top of the room (e.g. Row 0 ceiling -> y = -30).
                                    if (candidate < 0f)
                                    {
                                        continue;
                                    }
                                    if (!resolvedY || candidate < snapY)
                                    {
                                        snapY = candidate;
                                        resolvedY = true;
                                    }
                                }
                            }
                        }
                        if (closedGates != null)
                        {
                            for (int i = 0; i < closedGates.Count; i++)
                            {
                                SolidRect g = closedGates[i];
                                if (prevBottom <= g.Y + OneWaySnapTolerancePx &&
                                    x + Skin < g.X + g.W &&
                                    x + w - Skin > g.X &&
                                    y + Skin < g.Y + g.H &&
                                    y + h - Skin > g.Y)
                                {
                                    float candidate = g.Y - h;
                                    // Do not stand on top of a ceiling-mounted gate (e.g. Ty=1) if that pushes into Row 0 solid ceiling.
                                    if (OverlapsAnySolid(level, null, x, candidate, w, h))
                                    {
                                        continue;
                                    }
                                    if (!resolvedY || candidate < snapY)
                                    {
                                        snapY = candidate;
                                        resolvedY = true;
                                    }
                                }
                            }
                        }

                        // One-way platforms: collide only when falling and crossing top surface.
                        if (!dropThroughOneWay)
                        {
                            float currBottom = y + h;
                            int owMinTy = ClampTileIndex(
                                FloorToInt(Math.Min(prevBottom, currBottom) / tileSize),
                                level.Height);
                            int owMaxTy = ClampTileIndex(FloorToInt(currBottom / tileSize), level.Height);
                            for (int ty = owMinTy; ty <= owMaxTy; ty++)
                            {
                                float tileTop = ty * tileSize;
                                if (prevBottom <= tileTop + OneWaySnapTolerancePx && currBottom >= tileTop)
                                {
                                    for (int tx = minTx; tx <= maxTx; tx++)
                                    {
                                        if (GetTile(level, tx, ty) == TileType.OneWay)
                                        {
                                            float candidate = tileTop - h;
                                            if (!resolvedY || candidate < snapY)
                                            {
                                                snapY = candidate;
                                                resolvedY = true;
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        if (resolvedY)
                        {
                            y = snapY;
                            curVy = 0f;
                            hitY = true;
                            grounded = true;
                        }
                    }
                    else
                    {
                        float snapY = y;
                        for (int ty = minTy; ty <= maxTy; ty++)
                        {
                            for (int tx = minTx; tx <= maxTx; tx++)
                            {
                                if (IsSolidTile(GetTile(level, tx, ty)))
                                {
                                    float candidate = (ty + 1) * tileSize;
                                    if (!resolvedY || candidate > snapY)
                                    {
                                        snapY = candidate;
                                        resolvedY = true;
                                    }
                                }
                            }
                        }
                        if (closedGates != null)
                        {
                            for (int i = 0; i < closedGates.Count; i++)
                            {
                                SolidRect g = closedGates[i];
                                if (x + Skin < g.X + g.W &&
                                    x + w - Skin > g.X &&
                                    y + Skin < g.Y + g.H &&
                                    y + h - Skin > g.Y)
                                {
                                    float candidate = g.Y + g.H;
                                    if (!resolvedY || candidate > snapY)
                                    {
                                        snapY = candidate;
                                        resolvedY = true;
                                    }
                                }
                            }
                        }
                        if (resolvedY)
                        {
                            y = snapY;
                            curVy = 0f;
                            hitY = true;
                            hitCeiling = true;
                        }
                    }
                }
            }

            // Ground probe when resting at vy == 0 (e.g., horizontal dash along ground or stationary query).
            if (!grounded && curVy >= 0f)
            {
                if (OverlapsAnySolid(level, closedGates, x, y + 1f, w, h))
                {
                    grounded = true;
                }
                else if (!dropThroughOneWay)
                {
                    float bottom = y + h;
                    int footTy = FloorToInt((bottom + 0.5f) / tileSize);
                    float tileTop = footTy * tileSize;
                    if (bottom >= tileTop - 0.5f && bottom <= tileTop + 1f)
                    {
                        int minTx = ClampTileIndex(FloorToInt((x + Skin) / tileSize), level.Width);
                        int maxTx = ClampTileIndex(FloorToInt((x + w - Skin) / tileSize), level.Width);
                        for (int tx = minTx; tx <= maxTx; tx++)
                        {
                            if (GetTile(level, tx, footTy) == TileType.OneWay)
                            {
                                grounded = true;
                                break;
                            }
                        }
                    }
                }
            }

            // Wall touch probe when airborne (within 1px of a solid tile or closed gate).
            int onWall = 0;
            if (!grounded)
            {
                float probeY = y + 2f;
                float probeH = Math.Max(1f, h - 4f);
                bool touchLeft = OverlapsAnySolid(level, closedGates, x - 1f, probeY, 1f, probeH);
                bool touchRight = OverlapsAnySolid(level, closedGates, x + w, probeY, 1f, probeH);
                if (touchLeft && !touchRight)
                {
                    onWall = -1;
                }
                else if (touchRight && !touchLeft)
                {
                    onWall = 1;
                }
                else if (touchLeft && touchRight)
                {
                    onWall = vx < 0f ? -1 : 1;
                }
            }

            return new MoveResult
            {
                X = x,
                Y = y,
                Vx = curVx,
                Vy = curVy,
                HitX = hitX,
                HitY = hitY,
                Grounded = grounded,
                HitCeiling = hitCeiling,
                OnWall = onWall,
                CornerCorrected = cornerCorrected,
            };
        }

        public static bool IsPointOrRectOnSpike(LevelData level, RectF rect, float insetPx = 5f)
        {
            if (!IsFinite(rect.X) ||
                !IsFinite(rect.Y) ||
                !IsFinite(rect.W) ||
                !IsFinite(rect.H) ||
                Math.Abs(rect.X) > MaxAbsCoord ||
                Math.Abs(rect.Y) > MaxAbsCoord ||
                Math.Abs(rect.W) > MaxAbsCoord ||
                Math.Abs(rect.H) > MaxAbsCoord)
            {
                return false;
            }

            const float tileSize = GameConstants.TileSize;
            int minTx = Math.Max(-1, FloorToInt(rect.X / tileSize));
            int maxTx = Math.Min(level.Width, FloorToInt((rect.X + rect.W) / tileSize));
            int minTy = Math.Max(-1, FloorToInt(rect.Y / tileSize));
            int maxTy = Math.Min(level.Height, FloorToInt((rect.Y + rect.H) / tileSize));

            float spikeW = Math.Max(1f, tileSize - 2f * insetPx);
            bool isPoint = rect.W == 0f && rect.H == 0f;

            for (int ty = minTy; ty <= maxTy; ty++)
            {
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    if (GetTile(level, tx, ty) != TileType.Spike)
                    {
                        continue;
                    }
                    RectF spikeRect = new RectF(
                        tx * tileSize + insetPx,
                        ty * tileSize + 12f,
                        spikeW,
                        20f);
                    if (isPoint)
                    {
                        if (rect.X >= spikeRect.X &&
                            rect.X <= spikeRect.X + spikeRect.W &&
                            rect.Y >= spikeRect.Y &&
                            rect.Y <= spikeRect.Y + spikeRect.H)
                        {
                            return true;
                        }
                    }
                    else if (RectOverlap(rect, spikeRect))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool IsRectTouchingGoal(LevelData level, RectF rect)
        {
            const float tileSize = GameConstants.TileSize;
            RectF goalRect = new RectF(
                level.Goal.Tx * tileSize,
                level.Goal.Ty * tileSize,
                tileSize,
                tileSize);
            return RectOverlap(rect, goalRect);
        }
    }
}
