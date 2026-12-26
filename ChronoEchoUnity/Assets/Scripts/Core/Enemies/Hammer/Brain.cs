#nullable enable
using System;

namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        public enum HammerMoveKind
        {
            None = 0,
            VerticalSlam = 1,
            Sweep = 2,
            LeapSlam = 3,
        }

        // 120 Hz choreography constants (initial tuning values from Hammer/TASK.md).
        private const int HammerSlamWindupTicks = 78;       // 竖砸预警/蓄势
        private const int HammerSweepWindupTicks = 54;      // 扫锤预警/蓄势
        private const int HammerLeapWindupTicks = 42;       // 远距屈膝起跳蓄势
        private const int HammerLeapAirMaxTicks = 48;       // 跃砸滞空上限
        private const int HammerLeapTotalTicks = 90;        // 远距屈膝跳砸基准总时长 (42 + 48)
        private const int HammerPullOutTicks = 60;          // 拔锤可惩罚恢复窗口
        private const int HammerFollowUpDelayTicks = 12;    // 高档追击扫锤前短促回身硬直

        private const float HammerSlamRange = 72f;          // 竖砸触发距离 (留 13px 余量于 GameWorld < 85px 判定内)
        private const float HammerSlamRepositionRange = 54f; // 落空后重估站位目标距离 (px)
        private const int HammerRepositionMaxTicks = 45;    // 落空后前踏重估上限 (ticks)
        private const float HammerSweepMinRange = 4f;       // 扫锤最小触发距离 (避开 dx==0 死点)
        private const float HammerSweepRange = 112f;        // 扫锤触发距离 (留 16px 余量于 0 < dx < 128px 内)
        private const float HammerLeapMinRange = 108f;      // 远距跳砸最小触发距离
        private const float HammerLeapMaxRange = 220f;      // 远距跳砸最大触发距离
        private const float HammerStepRange = 280f;         // 前踏试距感知距离
        private const float HammerStepSpeed = 52f;          // 重装前踏试距速度 (px/s)
        private const float HammerVerticalAggroBand = 56f;  // 纵向接敌阈值 (1.75格：覆盖同层与±1格台阶，避免跨两层隔板空追)
        private const float HammerLeapVx = 275f;            // 跳砸水平速度 (0.40s ≈ 110px)
        private const float HammerLeapVy = -210f;           // 跳砸起跳初速 (峰高 ≈ 21px, 滞空 ≈ 48 ticks)
        private const float HammerLeapProbeDist = 110f;     // 预测落点距离 (px)
        private const float HammerLeapOvershootDist = 126f; // 落点防滑越界余量 (px)
        private const float HammerSweepOffsetX = 64f;       // 扫锤判定偏移 (与 GameWorld.cs 一致)
        private const int HammerMinHeadroomTiles = 3;       // 跃砸所需最小净空 (3格 = 96px)

        private HammerMoveKind _hammerMove;
        private bool _hammerLocked;
        private bool _hammerImpactDone;
        private bool _hammerFollowUpUsed;
        private bool _hammerPendingFollowUp;
        private bool _hammerLeaping;
        private bool _hammerReposition;
        private int _hammerRepositionTicks;
        private int _hammerPhaseTicks;
        private int _hammerPullOutRemaining;
        private int _hammerFollowUpDelay;
        private int _hammerLockedFacing;
        private float _hammerTargetX;
        private float _hammerTargetY;

        private int HammerCooldownTicks => 125 - _tier * 9;

        private void UpdateHammer(EnemyUpdateContext ctx)
        {
            // Priority 1: dead / stunned guard (EnemyEntity.Update already handles both,
            // kept defensive in case UpdateHammer is called directly in isolation).
            if (!Alive)
            {
                State = EnemyState.Dead;
                Vx = 0f;
                Vy = 0f;
                Telegraph = 0f;
                HammerResetTransientState();
                return;
            }
            if (Stunned)
            {
                Telegraph = 0f;
                Vx *= 0.85f;
                if (ctx.Level != null) ApplyGroundPhysics(ctx);
                HammerResetTransientState();
                return;
            }

            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float dx = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f - cx;
            float dy = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f - cy;

            // Priority 2: committed recovery / pull-out window (or brief high-tier follow-up link).
            if (State == EnemyState.Recover)
            {
                HammerUpdateRecover(ctx, cx, cy, dx, dy);
                return;
            }

            // Priority 3: committed attack windup / leap execution.
            if (State == EnemyState.Charge)
            {
                HammerUpdateCommittedAttack(ctx, cx, cy, dx, dy);
                return;
            }

            // Priority 4: Idle / probing / new decision.
            // Reset transient flags whenever entering Idle (including post-stun recovery).
            if (_hammerMove != HammerMoveKind.None || _hammerLocked || _hammerPendingFollowUp || _hammerLeaping)
            {
                HammerResetTransientState();
            }

            Telegraph = 0f;
            if (_cooldownTicks > 0)
            {
                _cooldownTicks--;
                Vx = 0f;
                if (ctx.Level != null) ApplyGroundPhysics(ctx);
                return;
            }

            if (!ctx.PlayerAlive || Math.Abs(dy) > HammerVerticalAggroBand)
            {
                _hammerReposition = false;
                _hammerRepositionTicks = 0;
                Vx = 0f;
                if (ctx.Level != null) ApplyGroundPhysics(ctx);
                return;
            }

            int desiredFacing = dx >= 0f ? 1 : -1;
            Facing = desiredFacing;
            float absDx = Math.Abs(dx);

            // After a whiff, safely re-evaluate spacing and step closer before committing another swing.
            if (_hammerReposition)
            {
                if (ctx.Level == null ||
                    absDx <= HammerSlamRepositionRange ||
                    absDx > HammerStepRange ||
                    _hammerRepositionTicks >= HammerRepositionMaxTicks ||
                    !HammerCanStep(ctx.Level, desiredFacing))
                {
                    _hammerReposition = false;
                    _hammerRepositionTicks = 0;
                }
                else
                {
                    _hammerRepositionTicks++;
                    Vx = desiredFacing * HammerStepSpeed;
                    ApplyGroundPhysics(ctx);
                    return;
                }
            }

            // Honor existing EnemyEntity.Sweeping alternation for tier 4.
            if (Sweeping && absDx > HammerSweepMinRange && absDx <= HammerSweepRange)
            {
                HammerStartMove(ctx, HammerMoveKind.Sweep, desiredFacing, cx, cy, isFollowUp: false);
                return;
            }

            // Close range: vertical slam (available across all tiers).
            if (absDx <= HammerSlamRange)
            {
                HammerStartMove(ctx, HammerMoveKind.VerticalSlam, desiredFacing, cx, cy, isFollowUp: false);
                return;
            }

            // Mid/High tier: far jump-slam only if grounded, headroom clear, and landing spot supported.
            if (_tier >= 1 &&
                absDx >= HammerLeapMinRange &&
                absDx <= HammerLeapMaxRange &&
                ctx.Level != null &&
                _grounded &&
                HammerCanLeapSlam(ctx.Level, desiredFacing))
            {
                HammerStartMove(ctx, HammerMoveKind.LeapSlam, desiredFacing, cx, cy, isFollowUp: false);
                return;
            }

            // Otherwise step forward cautiously to probe distance without walking off ledges or into walls.
            if (absDx <= HammerStepRange && ctx.Level != null && HammerCanStep(ctx.Level, desiredFacing))
            {
                Vx = desiredFacing * HammerStepSpeed;
            }
            else
            {
                Vx = 0f;
            }
            if (ctx.Level != null) ApplyGroundPhysics(ctx);
        }

        private void HammerUpdateRecover(EnemyUpdateContext ctx, float cx, float cy, float dx, float dy)
        {
            Telegraph = 0f;
            Vx = 0f;
            if (_hammerLocked)
            {
                Facing = _hammerLockedFacing;
            }
            if (ctx.Level != null) ApplyGroundPhysics(ctx);

            // High-tier conditional single follow-up link (before mandatory pull-out recovery).
            if (_hammerPendingFollowUp)
            {
                if (--_hammerFollowUpDelay <= 0)
                {
                    _hammerPendingFollowUp = false;
                    HammerStartMove(ctx, HammerMoveKind.Sweep, _hammerLockedFacing, cx, cy, isFollowUp: true);
                }
                return;
            }

            if (_cooldownTicks > 0) _cooldownTicks--;
            if (_hammerPullOutRemaining > 0) _hammerPullOutRemaining--;

            if (_hammerPullOutRemaining <= 0)
            {
                State = EnemyState.Idle;
                HammerResetTransientState(clearReposition: false);
            }
        }

        private void HammerUpdateCommittedAttack(EnemyUpdateContext ctx, float cx, float cy, float dx, float dy)
        {
            // Keep facing strictly locked during committed windup & leap so dashing behind exposes the back.
            Facing = _hammerLockedFacing;

            if (_hammerMove == HammerMoveKind.LeapSlam)
            {
                HammerUpdateLeapSlam(ctx, cx, cy);
                return;
            }

            Vx = 0f;
            if (ctx.Level != null) ApplyGroundPhysics(ctx);

            int windupTicks = _hammerMove == HammerMoveKind.Sweep ? HammerSweepWindupTicks : HammerSlamWindupTicks;
            _stateTicks++;
            Telegraph = Math.Min(1f, _stateTicks / (float)windupTicks);
            if (_stateTicks < windupTicks)
            {
                return;
            }

            if (_hammerImpactDone)
            {
                HammerEnterPullOut();
                return;
            }

            _hammerImpactDone = true;
            Telegraph = 0f;

            if (_hammerMove == HammerMoveKind.Sweep)
            {
                _knightBeat++;
                _hammerReposition = !HammerWouldHit(ctx, _hammerTargetX, _hammerTargetY, isSweep: true);
                _hammerRepositionTicks = 0;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.HammerSlam,
                        Id = "sweep",
                        X = _hammerTargetX,
                        Y = _hammerTargetY,
                    });
                }
                HammerEnterPullOut();
                return;
            }

            // Vertical slam impact at the locked coordinates.
            _hammerReposition = !HammerWouldHit(ctx, _hammerTargetX, _hammerTargetY, isSweep: false);
            _hammerRepositionTicks = 0;
            if (ctx.Events != null)
            {
                ctx.Events.Add(new GameEvent
                {
                    Type = GameEventType.HammerSlam,
                    X = _hammerTargetX,
                    Y = _hammerTargetY,
                });
            }

            // Tier 4 maintains alternating rhythm via _knightBeat.
            if (_tier == 4)
            {
                _knightBeat++;
            }

            // High tier (3..4): allow AT MOST ONE conditional sweep follow-up if the player stays in front.
            bool canFollowUp =
                _tier >= 3 &&
                !_hammerFollowUpUsed &&
                ctx.PlayerAlive &&
                dx * _hammerLockedFacing > 0f &&
                Math.Abs(dx) <= HammerSweepRange &&
                Math.Abs(dy) <= 48f;

            if (canFollowUp)
            {
                _hammerFollowUpUsed = true;
                _hammerPendingFollowUp = true;
                _hammerFollowUpDelay = HammerFollowUpDelayTicks;
                State = EnemyState.Recover;
                _stateTicks = 0;
                _hammerPullOutRemaining = 0;
                return;
            }

            HammerEnterPullOut();
        }

        private void HammerUpdateLeapSlam(EnemyUpdateContext ctx, float cx, float cy)
        {
            if (!_hammerLeaping)
            {
                Vx = 0f;
                if (ctx.Level != null) ApplyGroundPhysics(ctx);
                _stateTicks++;
                Telegraph = Math.Min(1f, _stateTicks / (float)HammerLeapTotalTicks);
                if (_stateTicks < HammerLeapWindupTicks)
                {
                    return;
                }

                // Launch along locked direction with fixed velocity.
                _hammerLeaping = true;
                _hammerPhaseTicks = 0;
                Vx = _hammerLockedFacing * HammerLeapVx;
                Vy = HammerLeapVy;
                if (ctx.Level != null)
                {
                    bool hitWall = ApplyGroundPhysics(ctx);
                    if (hitWall) Vx = 0f;
                }
                return;
            }

            _hammerPhaseTicks++;
            Telegraph = Math.Min(1f, (HammerLeapWindupTicks + _hammerPhaseTicks) / (float)HammerLeapTotalTicks);

            bool landed = false;
            if (ctx.Level != null)
            {
                bool hitWall = ApplyGroundPhysics(ctx);
                if (hitWall) Vx = 0f;
                landed = _hammerPhaseTicks >= 2 && _grounded;
            }
            else
            {
                landed = _hammerPhaseTicks >= HammerLeapAirMaxTicks;
            }

            if (!landed && _hammerPhaseTicks < HammerLeapAirMaxTicks)
            {
                return;
            }

            Vx = 0f;
            Telegraph = 0f;
            if (!_hammerImpactDone)
            {
                _hammerImpactDone = true;
                float impactX = X + W * 0.5f;
                float impactY = Y + H * 0.5f;
                _hammerReposition = !HammerWouldHit(ctx, impactX, impactY, isSweep: false);
                _hammerRepositionTicks = 0;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.HammerSlam,
                        X = impactX,
                        Y = impactY,
                    });
                }
                if (_tier == 4)
                {
                    _knightBeat++;
                }
            }

            HammerEnterPullOut();
        }

        private void HammerStartMove(
            EnemyUpdateContext ctx,
            HammerMoveKind move,
            int facing,
            float cx,
            float cy,
            bool isFollowUp)
        {
            _hammerMove = move;
            _hammerLocked = true;
            _hammerLockedFacing = facing;
            _hammerImpactDone = false;
            _hammerLeaping = false;
            _hammerReposition = false;
            _hammerRepositionTicks = 0;
            _hammerPendingFollowUp = false;
            _hammerFollowUpDelay = 0;
            _hammerPhaseTicks = 0;
            if (!isFollowUp)
            {
                _hammerFollowUpUsed = false;
            }

            Facing = facing;
            _hammerTargetX = move == HammerMoveKind.Sweep ? cx + facing * HammerSweepOffsetX : cx;
            _hammerTargetY = cy;
            State = EnemyState.Charge;
            _stateTicks = 1;
            int totalTicks = move == HammerMoveKind.Sweep
                ? HammerSweepWindupTicks
                : (move == HammerMoveKind.LeapSlam ? HammerLeapTotalTicks : HammerSlamWindupTicks);
            Telegraph = 1f / totalTicks;
            Vx = 0f;

            if (ctx.Events != null)
            {
                ctx.Events.Add(new GameEvent
                {
                    Type = GameEventType.HammerWarn,
                    X = cx,
                    Y = cy,
                });
            }
        }

        private void HammerEnterPullOut()
        {
            State = EnemyState.Recover;
            Telegraph = 0f;
            Vx = 0f;
            _stateTicks = 0;
            _hammerLeaping = false;
            _hammerPendingFollowUp = false;
            _hammerFollowUpDelay = 0;
            _hammerPullOutRemaining = HammerPullOutTicks;
            _cooldownTicks = HammerCooldownTicks;
        }

        private void HammerResetTransientState(bool clearReposition = true)
        {
            _hammerMove = HammerMoveKind.None;
            _hammerLocked = false;
            _hammerImpactDone = false;
            _hammerFollowUpUsed = false;
            _hammerPendingFollowUp = false;
            _hammerLeaping = false;
            if (clearReposition)
            {
                _hammerReposition = false;
                _hammerRepositionTicks = 0;
            }
            _hammerPhaseTicks = 0;
            _hammerPullOutRemaining = 0;
            _hammerFollowUpDelay = 0;
            _hammerLockedFacing = Facing;
        }

        private static bool HammerWouldHit(EnemyUpdateContext ctx, float slamX, float slamY, bool isSweep)
        {
            if (!ctx.PlayerAlive)
            {
                return false;
            }
            return HammerZone.Hits(ctx.PlayerRect,slamX,slamY,isSweep);
        }

        private bool HammerCanStep(LevelData level, int dir)
        {
            if (!HasFloorAhead(level, dir))
            {
                return false;
            }
            const float tileSize = GameConstants.TileSize;
            float probeX = dir == 1 ? X + W + 4f : X - 4f;
            int tx = (int)Math.Floor((double)probeX / tileSize);
            int footTy = (int)Math.Floor((double)(Y + H - 4f) / tileSize);
            int headTy = (int)Math.Floor((double)(Y + 4f) / tileSize);
            TileType footTile = Physics2D.GetTile(level, tx, footTy);
            TileType headTile = Physics2D.GetTile(level, tx, headTy);
            return footTile != TileType.Solid && footTile != TileType.Spike &&
                   headTile != TileType.Solid && headTile != TileType.Spike;
        }

        private bool HammerCanLeapSlam(LevelData level, int dir)
        {
            float cx = X + W * 0.5f;
            float feetY = Y + H;
            float midX = cx + dir * (HammerLeapProbeDist * 0.5f);
            float landX = cx + dir * HammerLeapProbeDist;
            float overshootX = cx + dir * HammerLeapOvershootDist;

            return HammerHasHeadroom(level, cx, feetY) &&
                   HammerHasHeadroom(level, midX, feetY) &&
                   HammerHasHeadroom(level, landX, feetY) &&
                   HammerHasSafeLanding(level, landX, feetY) &&
                   HammerHasSafeLanding(level, overshootX, feetY);
        }

        private bool HammerHasHeadroom(LevelData level, float centerX, float feetY)
        {
            const float tileSize = GameConstants.TileSize;
            float halfW = W * 0.5f - 1f;
            int minTx = (int)Math.Floor((double)(centerX - halfW) / tileSize);
            int maxTx = (int)Math.Floor((double)(centerX + halfW) / tileSize);
            int bottomTy = (int)Math.Floor((double)(feetY - 4f) / tileSize);
            int topTy = bottomTy - (HammerMinHeadroomTiles - 1);

            for (int ty = topTy; ty <= bottomTy; ty++)
            {
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    TileType t = Physics2D.GetTile(level, tx, ty);
                    if (t == TileType.Solid || t == TileType.Spike)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private bool HammerHasSafeLanding(LevelData level, float landingCenterX, float feetY)
        {
            const float tileSize = GameConstants.TileSize;
            float halfW = W * 0.5f - 1f;
            int minTx = (int)Math.Floor((double)(landingCenterX - halfW) / tileSize);
            int maxTx = (int)Math.Floor((double)(landingCenterX + halfW) / tileSize);
            int supportTy = (int)Math.Floor((double)(feetY + 4f) / tileSize);
            int bodyTy = supportTy - 1;

            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (!IsSupportTile(Physics2D.GetTile(level, tx, supportTy)))
                {
                    return false;
                }
                TileType bodyTile = Physics2D.GetTile(level, tx, bodyTy);
                if (bodyTile == TileType.Solid || bodyTile == TileType.Spike)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
