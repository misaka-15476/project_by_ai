using System;

namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        public enum JammerPhase
        {
            Anchor = 0,
            Charge = 1,
            Evade = 2,
            Reposition = 3,
            Expose = 4,
        }

        // Fixed 120 Hz tuning constants (starting point per Jammer/TASK.md).
        private const float JammerDetectRange = 260f;
        private const float JammerDetectRangeY = 176f;
        private const float JammerCloseEvadeRange = 80f;
        private const float JammerEvadeResetRange = 144f;

        private const int JammerChargeTicks = 60;
        private const int JammerAimLockTick = 46;
        private const int JammerEvadeTicks = 24;
        private const int JammerEvadeThrustTicks = 16;
        private const int JammerRepositionTicks = 42;
        private const int JammerRepositionThrustTicks = 24;
        private const int JammerExposeTicks = 80;
        private const int JammerIdleSettleCooldown = 18;
        private const int JammerRetreatCooldownTicks = 240;
        private const int JammerPostRepositionEvadeCooldown = 140;

        private const float JammerBulletSpeed = 190f;
        private const float JammerBulletRadius = 5f;

        // Compact anchor tether prevents infinite kiting AND keeps all chapter safe perches
        // outside JamRadius (135px) in skyline, mirror, shards, stage-5, and stairs.
        private int _flightTick;
        private float JammerTetherX => _roaming ? 576f : 24f;
        private float JammerTetherUpY => _roaming ? 224f : 12f;
        private float JammerTetherDownY => _roaming ? 192f : 8f;

        private const float JammerEvadeSpeedX = 115f;
        private const float JammerEvadeSpeedY = -58f;
        // 24 thrust + 18 linear brake = 32.5 effective ticks -> ~21.7px smooth shift (< 24px tether).
        private const float JammerRepositionSpeed = 80f;
        private const float JammerAnchorReturnSpeed = 72f;
        private const float JammerMinClearancePx = 12f;

        // Jammer-prefixed state fields (compile inside partial EnemyEntity).
        private JammerPhase _jammerPhase;
        private bool _jammerEvaded;
        private int _jammerRetreatCooldown;
        private bool _jammerAimLocked;
        private float _jammerMoveDirX;
        private float _jammerMoveDirY;
        private int _jammerRepositionDir = 1;
        private int _jammerCycles;

        private void UpdateJammer(EnemyUpdateContext ctx)
        {
            // Priority 1: dead/stunned are already intercepted in EnemyEntity.Update.
            // Detect recovery from Stunned/BreakPoise (EnemyEntity resets State to Idle).
            if (_jammerPhase != JammerPhase.Anchor && State == EnemyState.Idle)
            {
                JammerResetToAnchor();
            }

            if (_jammerRetreatCooldown > 0)
            {
                _jammerRetreatCooldown--;
            }

            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;
            float dx = px - cx;
            float dy = py - cy;
            float absDx = Math.Abs(dx);
            float absDy = Math.Abs(dy);
            float dist = (float)Math.Sqrt((double)dx * dx + (double)dy * dy);

            // Re-arm the single diagonal evade only after cooldown expires AND player disengages.
            if (_jammerEvaded && _jammerRetreatCooldown <= 0 && (!ctx.PlayerAlive || dist >= JammerEvadeResetRange))
            {
                _jammerEvaded = false;
            }

            // Priority 2: finish committed actions before taking any new decision.
            if (_jammerPhase == JammerPhase.Charge)
            {
                JammerTickCharge(ctx, cx, cy, dx, dy, dist);
                return;
            }
            if (_jammerPhase == JammerPhase.Evade)
            {
                JammerTickEvade(ctx);
                return;
            }
            if (_jammerPhase == JammerPhase.Reposition)
            {
                JammerTickReposition(ctx);
                return;
            }
            if (_jammerPhase == JammerPhase.Expose)
            {
                JammerTickExpose();
                return;
            }

            // Priority 3: Anchor hover & new decision.
            Telegraph = 0f;
            State = EnemyState.Idle;
            if (_cooldownTicks > 0)
            {
                _cooldownTicks--;
            }

            bool inSenseBox =
                ctx.PlayerAlive &&
                absDx <= JammerDetectRange &&
                absDy <= JammerDetectRangeY;
            bool hasLos = false;
            if (inSenseBox)
            {
                hasLos = !Physics2D.RaycastWorld(ctx.Level, ctx.ExtraSolids, cx, cy, px, py).Hit;
            }

            if (hasLos)
            {
                if (absDx > 6f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }

                // Mid/High tier: single diagonal retreat when player rushes inside close range.
                if (_tier >= 1 &&
                    !_jammerEvaded &&
                    _jammerRetreatCooldown <= 0 &&
                    dist < JammerCloseEvadeRange)
                {
                    JammerEnterEvade(ctx, cx, cy, dx);
                    return;
                }

                // Attack decision (only when cooldown is ready).
                if (_cooldownTicks <= 0)
                {
                    JammerEnterCharge(ctx, cx, cy, dx, dy, dist);
                    return;
                }
            }

            // Glide smoothly back to cruise anchor when idle.
            if (_roaming)
            {
                // Vary attack altitude and side without interrupting the locked aim or recovery.
                int leg = (_flightTick++ / 132) % 4;
                bool hunt = ctx.PlayerAlive && dist < 480;
                float tx = (hunt ? px : HomeX) + (leg < 2 ? -1 : 1) * (hunt ? 130 : 320);
                float ty = (hunt ? py : HomeY) - (leg % 2 == 0 ? 112 : 32);
                float vx = Math.Max(-184f, Math.Min(184f, (tx-cx)*4));
                float vy = Math.Max(-128f, Math.Min(128f, (ty-cy)*5));
                JammerMoveWithBounds(ctx,vx,vy);
                if (Math.Abs(vx)>50 && Math.Abs(Vx)<1) _flightTick+=3;
                return;
            }
            JammerCruiseToAnchor(ctx, cx, cy);
        }

        private void JammerResetToAnchor()
        {
            _jammerPhase = JammerPhase.Anchor;
            _stateTicks = 0;
            Telegraph = 0f;
            Vx = 0f;
            Vy = 0f;
            _jammerAimLocked = false;
            _jammerMoveDirX = 0f;
            _jammerMoveDirY = 0f;
        }

        private void JammerEnterCharge(EnemyUpdateContext ctx, float cx, float cy, float dx, float dy, float dist)
        {
            _jammerPhase = JammerPhase.Charge;
            State = EnemyState.Charge;
            _stateTicks = 1;
            Telegraph = 1f / JammerChargeTicks;
            Vx = 0f;
            Vy = 0f;
            _jammerAimLocked = false;
            JammerSetAim(dx, dy, dist);
            ctx.Events.Add(new GameEvent
            {
                Type = GameEventType.JamLock,
                Id = Id,
                X = cx,
                Y = cy,
            });
        }

        private void JammerTickCharge(EnemyUpdateContext ctx, float cx, float cy, float dx, float dy, float dist)
        {
            // Firing and moving are strictly mutually exclusive.
            Vx = 0f;
            Vy = 0f;
            _stateTicks++;
            Telegraph = Math.Min(1f, (float)_stateTicks / JammerChargeTicks);

            if (!_jammerAimLocked)
            {
                if (ctx.PlayerAlive && dist > 1f)
                {
                    JammerSetAim(dx, dy, dist);
                }
                if (_stateTicks >= JammerAimLockTick)
                {
                    _jammerAimLocked = true;
                }
            }

            if (_stateTicks < JammerChargeTicks)
            {
                return;
            }

            ctx.Events.Add(new GameEvent
            {
                Type = GameEventType.JamFire,
                Id = Id,
                X = cx,
                Y = cy,
            });
            ctx.SpawnBullet?.Invoke(
                cx,
                cy,
                _aimDirX * JammerBulletSpeed,
                _aimDirY * JammerBulletSpeed,
                BulletOwner.Enemy,
                JammerBulletRadius);

            Telegraph = 0f;
            _jammerAimLocked = false;

            if (_tier >= 3)
            {
                JammerEnterReposition(ctx, cx, cy);
            }
            else
            {
                JammerEnterExpose();
            }
        }

        private void JammerEnterEvade(EnemyUpdateContext ctx, float cx, float cy, float dx)
        {
            float awayX = Math.Abs(dx) >= 1f ? (dx >= 0f ? -1f : 1f) : -Facing;
            float horizRoom = Math.Min(
                JammerProbeClearance(ctx, cx, cy, awayX, 0f, 36f),
                Math.Max(0f, awayX > 0f ? (HomeX + JammerTetherX - cx) : (cx - (HomeX - JammerTetherX))));
            float upRoom = Math.Min(
                JammerProbeClearance(ctx, cx, cy, 0f, -1f, 24f),
                Math.Max(0f, cy - (HomeY - JammerTetherUpY)));

            _jammerMoveDirX = horizRoom >= 4f ? awayX * JammerEvadeSpeedX : 0f;
            _jammerMoveDirY = (!JammerCeilingBlocked(ctx, 6f) && upRoom >= 4f) ? JammerEvadeSpeedY : 0f;

            // Consume single retreat allowance regardless of wall clamp to prevent wall-looping.
            _jammerEvaded = true;
            _jammerRetreatCooldown = JammerRetreatCooldownTicks;
            _jammerPhase = JammerPhase.Evade;
            State = EnemyState.Alert;
            _stateTicks = 0;
            Telegraph = 0f;
            _jammerAimLocked = false;
        }

        private void JammerTickEvade(EnemyUpdateContext ctx)
        {
            Telegraph = 0f;
            _stateTicks++;

            float scale = 1f;
            if (_stateTicks > JammerEvadeThrustTicks)
            {
                int brakeSpan = Math.Max(1, JammerEvadeTicks - JammerEvadeThrustTicks);
                scale = Math.Max(0f, (float)(JammerEvadeTicks - _stateTicks) / brakeSpan);
            }

            float targetVx = _jammerMoveDirX * scale;
            float targetVy = _jammerMoveDirY * scale;
            if (targetVy < 0f && JammerCeilingBlocked(ctx, 4f))
            {
                targetVy = 0f;
            }
            if (Math.Abs(targetVx) > 0.1f && JammerHasWallAhead(ctx, targetVx > 0f ? 1f : -1f, 4f))
            {
                targetVx = 0f;
            }

            JammerMoveWithBounds(ctx, targetVx, targetVy);

            if (_stateTicks >= JammerEvadeTicks)
            {
                JammerEnterExpose();
            }
        }

        private void JammerEnterReposition(EnemyUpdateContext ctx, float cx, float cy)
        {
            int preferredDir = (_jammerCycles % 2 == 0) ? -1 : 1;
            _jammerCycles++;

            float prefRoom = Math.Min(
                JammerProbeClearance(ctx, cx, cy, preferredDir, 0f, JammerTetherX + 8f),
                Math.Max(0f, preferredDir > 0 ? (HomeX + JammerTetherX - cx) : (cx - (HomeX - JammerTetherX))));
            int otherDir = -preferredDir;
            float otherRoom = Math.Min(
                JammerProbeClearance(ctx, cx, cy, otherDir, 0f, JammerTetherX + 8f),
                Math.Max(0f, otherDir > 0 ? (HomeX + JammerTetherX - cx) : (cx - (HomeX - JammerTetherX))));

            if (prefRoom >= JammerMinClearancePx)
            {
                _jammerRepositionDir = preferredDir;
            }
            else if (otherRoom >= JammerMinClearancePx)
            {
                _jammerRepositionDir = otherDir;
            }
            else
            {
                // Narrow corridor: brake in place instead of slamming into walls.
                _jammerRepositionDir = 0;
            }

            if (_jammerRetreatCooldown < JammerPostRepositionEvadeCooldown)
            {
                _jammerRetreatCooldown = JammerPostRepositionEvadeCooldown;
            }

            _jammerPhase = JammerPhase.Reposition;
            State = EnemyState.Patrol;
            _stateTicks = 0;
            Telegraph = 0f;
            _jammerAimLocked = false;
        }

        private void JammerTickReposition(EnemyUpdateContext ctx)
        {
            // High-tier reposition/brake is strictly mutually exclusive with firing.
            Telegraph = 0f;
            _stateTicks++;

            float targetVx = 0f;
            if (_jammerRepositionDir != 0)
            {
                if (_stateTicks <= JammerRepositionThrustTicks)
                {
                    targetVx = _jammerRepositionDir * JammerRepositionSpeed;
                }
                else
                {
                    int brakeSpan = Math.Max(1, JammerRepositionTicks - JammerRepositionThrustTicks);
                    float ratio = Math.Max(0f, (float)(JammerRepositionTicks - _stateTicks) / brakeSpan);
                    targetVx = _jammerRepositionDir * JammerRepositionSpeed * ratio;
                }

                if (Math.Abs(targetVx) > 0.1f && JammerHasWallAhead(ctx, targetVx > 0f ? 1f : -1f, 4f))
                {
                    targetVx = 0f;
                }
            }

            JammerMoveWithBounds(ctx, targetVx, 0f);

            if (_stateTicks >= JammerRepositionTicks)
            {
                JammerEnterExpose();
            }
        }

        private void JammerEnterExpose()
        {
            _jammerPhase = JammerPhase.Expose;
            State = EnemyState.Recover;
            _stateTicks = 0;
            Telegraph = 0f;
            Vx = 0f;
            Vy = 0f;
            _jammerAimLocked = false;
            _jammerMoveDirX = 0f;
            _jammerMoveDirY = 0f;
        }

        private void JammerTickExpose()
        {
            Vx = 0f;
            Vy = 0f;
            Telegraph = 0f;
            _stateTicks++;

            if (_stateTicks >= JammerExposeTicks)
            {
                _jammerPhase = JammerPhase.Anchor;
                State = EnemyState.Idle;
                _stateTicks = 0;
                _cooldownTicks = _tier >= 3 ? 0 : JammerIdleSettleCooldown;
            }
        }

        private void JammerCruiseToAnchor(EnemyUpdateContext ctx, float cx, float cy)
        {
            float toX = HomeX - cx;
            float toY = HomeY - cy;
            float dist = (float)Math.Sqrt((double)toX * toX + (double)toY * toY);
            if (dist <= 0.5f)
            {
                Vx = 0f;
                Vy = 0f;
                return;
            }

            float maxStep = JammerAnchorReturnSpeed * GameConstants.FixedDtF;
            float speed = dist <= maxStep ? (dist / GameConstants.FixedDtF) : JammerAnchorReturnSpeed;
            float targetVx = (toX / dist) * speed;
            float targetVy = (toY / dist) * speed;
            JammerMoveWithBounds(ctx, targetVx, targetVy);
        }

        private void JammerMoveWithBounds(EnemyUpdateContext ctx, float targetVx, float targetVy)
        {
            float dt = GameConstants.FixedDtF;
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float minCx = HomeX - JammerTetherX;
            float maxCx = HomeX + JammerTetherX;
            float minCy = HomeY - JammerTetherUpY;
            float maxCy = HomeY + JammerTetherDownY;

            float nextCx = cx + targetVx * dt;
            if (nextCx < minCx)
            {
                targetVx = (minCx - cx) / dt;
            }
            else if (nextCx > maxCx)
            {
                targetVx = (maxCx - cx) / dt;
            }

            float nextCy = cy + targetVy * dt;
            if (nextCy < minCy)
            {
                targetVy = (minCy - cy) / dt;
            }
            else if (nextCy > maxCy)
            {
                targetVy = (maxCy - cy) / dt;
            }

            if (Math.Abs(targetVx) < 0.01f) targetVx = 0f;
            if (Math.Abs(targetVy) < 0.01f) targetVy = 0f;

            if (targetVx == 0f && targetVy == 0f)
            {
                Vx = 0f;
                Vy = 0f;
                return;
            }

            MoveResult res = Physics2D.MoveAndCollide(
                ctx.Level,
                ctx.ExtraSolids,
                new RectF(X, Y, W, H),
                targetVx,
                targetVy,
                dt,
                false);
            X = res.X;
            Y = res.Y;
            Vx = res.Vx;
            Vy = res.Vy;
        }

        private float JammerProbeClearance(EnemyUpdateContext ctx, float cx, float cy, float dirX, float dirY, float maxDist)
        {
            RaycastHit hit = Physics2D.RaycastWorld(
                ctx.Level,
                ctx.ExtraSolids,
                cx,
                cy,
                cx + dirX * maxDist,
                cy + dirY * maxDist,
                W * 0.45f);
            return hit.Hit ? hit.T * maxDist : maxDist;
        }

        private bool JammerCeilingBlocked(EnemyUpdateContext ctx, float probeOffsetY)
        {
            const float tileSize = GameConstants.TileSize;
            int ty = (int)Math.Floor((double)(Y - probeOffsetY) / tileSize);
            int txL = (int)Math.Floor((double)(X + 2f) / tileSize);
            int txR = (int)Math.Floor((double)(X + W - 2f) / tileSize);
            if (Physics2D.GetTile(ctx.Level, txL, ty) == TileType.Solid ||
                Physics2D.GetTile(ctx.Level, txR, ty) == TileType.Solid)
            {
                return true;
            }
            return Physics2D.OverlapsAnySolid(ctx.Level, ctx.ExtraSolids, X, Y - probeOffsetY, W, 4f);
        }

        private bool JammerHasWallAhead(EnemyUpdateContext ctx, float dirX, float probeDist)
        {
            const float tileSize = GameConstants.TileSize;
            float probeX = dirX > 0f ? X + W + probeDist : X - probeDist;
            int tx = (int)Math.Floor((double)probeX / tileSize);
            int tyTop = (int)Math.Floor((double)(Y + 2f) / tileSize);
            int tyBot = (int)Math.Floor((double)(Y + H - 2f) / tileSize);
            if (Physics2D.GetTile(ctx.Level, tx, tyTop) == TileType.Solid ||
                Physics2D.GetTile(ctx.Level, tx, tyBot) == TileType.Solid)
            {
                return true;
            }
            float rectX = dirX > 0f ? X + W : X - probeDist;
            return Physics2D.OverlapsAnySolid(ctx.Level, ctx.ExtraSolids, rectX, Y + 1f, probeDist, H - 2f);
        }

        private void JammerSetAim(float dx, float dy, float dist)
        {
            if (Math.Abs(dx) > 6f)
            {
                Facing = dx >= 0f ? 1 : -1;
            }
            if (dist > 1f)
            {
                _aimDirX = dx / dist;
                _aimDirY = dy / dist;
            }
            else
            {
                _aimDirX = Facing;
                _aimDirY = 0f;
            }
        }
    }
}
