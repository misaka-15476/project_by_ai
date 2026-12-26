using System;

namespace ChronoEcho.Core
{
    public enum ShieldMove
    {
        None = 0,
        GuardAdvance = 1,
        Bash = 2,
        Charge = 3,
        WallRecoil = 4,
    }

    public sealed partial class EnemyEntity
    {
        // Shield attack choreography constants (120 Hz logical ticks)
        private const int ShieldBashWindupTicks = 42;
        private const int ShieldBashActiveTicks = 14;
        private const float ShieldBashSpeed = 190f;
        private const float ShieldBashRangeX = 68f;
        private int ShieldBashRecoverTicks => Math.Max(30, 44 - 3 * _tier);
        private int ShieldBashCooldownTicks => Math.Max(42, 72 - 6 * _tier);

        private const int ShieldChargeWindupTicks = 66;
        private const int ShieldChargeActiveTicks = 42;
        private const float ShieldChargeMinRangeX = 76f;
        private const float ShieldChargeMaxRangeX = 185f;
        private float ShieldChargeSpeed => 270f + 12f * _tier;
        private int ShieldChargeRecoverTicks => Math.Max(40, 56 - 4 * _tier);
        private int ShieldChargeCooldownTicks => Math.Max(56, 92 - 8 * _tier);

        private const int ShieldWallStaggerTicks = 80;
        private const float ShieldWallRecoilSpeed = 95f;

        // Guard-line perception constants
        private const float ShieldAttackMaxRangeY = 52f;
        private const float ShieldTurnDeadzoneX = 14f;
        private const float ShieldOverlapTurnMaxY = 24f;
        private const float ShieldGuardSlackPx = 16f;
        private const int ShieldHighTierChainCooldownTicks = 20;
        private int ShieldTurnDelayTicks => Math.Max(14, 30 - 4 * _tier);

        // Shield-local deterministic state (prefixed for partial-class isolation)
        private ShieldMove _shieldMove;
        private int _shieldThreatDir;
        private int _shieldTurnDelayTicks;
        private bool _shieldWallStagger;

        public ShieldMove ShieldAction => _shieldMove;

        private bool ShieldHasWallBlockingSight(
            EnemyUpdateContext ctx,
            float cx,
            float cy,
            float px,
            float py)
        {
            return Physics2D.RaycastWorld(ctx.Level, ctx.ExtraSolids, cx, cy, px, py).Hit;
        }

        private bool ShieldWithinGuardZone(float nextCenterX, int dir, float slack)
        {
            float limit = PatrolRangePx + slack;
            if (dir == 1)
            {
                return nextCenterX <= HomeX + limit;
            }
            return nextCenterX >= HomeX - limit;
        }

        private bool ShieldIsInFront(float dx)
        {
            return (Facing == 1 && dx >= 0f) || (Facing == -1 && dx <= 0f);
        }

        private void ShieldEnterAttack(ShieldMove move, EnemyUpdateContext ctx)
        {
            _shieldMove = move;
            _stateTicks = 0;
            _shieldTurnDelayTicks = 0;
            Telegraph = 0f;
            Vx = 0f;
            State = EnemyState.Telegraph;
            ApplyGroundPhysics(ctx);
        }

        private void ShieldEnterWallStagger(EnemyUpdateContext ctx)
        {
            Stunned = true;
            ShieldActive = false;
            _shieldWallStagger = true;
            _shieldMove = ShieldMove.WallRecoil;
            _stunTicks = ShieldWallStaggerTicks;
            _stateTicks = 0;
            _shieldTurnDelayTicks = 0;
            Telegraph = 0f;
            Vx = -Facing * ShieldWallRecoilSpeed;
            State = EnemyState.Stunned;
        }

        private void ShieldUpdateStunned(EnemyUpdateContext ctx)
        {
            State = EnemyState.Stunned;
            Telegraph = 0f;
            _shieldTurnDelayTicks = 0;
            if (!_shieldWallStagger)
            {
                _shieldMove = ShieldMove.None;
                _stateTicks = 0;
            }
            Vx *= 0.85f;
            if (Math.Abs(Vx) < 2f)
            {
                Vx = 0f;
            }
            _stunTicks--;
            if (_stunTicks <= 0)
            {
                bool wasWallStagger = _shieldWallStagger;
                Stunned = false;
                ShieldActive = Kind == EnemyKind.Shield;
                _shieldMove = ShieldMove.None;
                _shieldWallStagger = false;
                _stateTicks = 0;
                _cooldownTicks = Math.Max(_cooldownTicks, wasWallStagger ? 24 : 18);
                State = EnemyState.Patrol;
            }
            ApplyGroundPhysics(ctx);
        }

        private void UpdateShield(EnemyUpdateContext ctx)
        {
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;
            float dx = px - cx;
            float dy = py - cy;
            float absDx = Math.Abs(dx);
            float absDy = Math.Abs(dy);

            // 1. Stunned / wall-slam stagger always takes top priority.
            if (Stunned)
            {
                ShieldUpdateStunned(ctx);
                return;
            }

            bool seesPlayer =
                ctx.PlayerAlive &&
                absDx <= ShieldAlertRangeX &&
                absDy <= ShieldAlertRangeY &&
                !ShieldHasWallBlockingSight(ctx, cx, cy, px, py);

            // 2. Committed attack phases: facing stays strictly locked.
            if (State == EnemyState.Telegraph)
            {
                Vx = 0f;
                _shieldTurnDelayTicks = 0;
                int windup = _shieldMove == ShieldMove.Charge
                    ? ShieldChargeWindupTicks
                    : ShieldBashWindupTicks;
                _stateTicks++;
                Telegraph = Math.Min(1f, (float)_stateTicks / windup);
                ApplyGroundPhysics(ctx);
                if (_stateTicks >= windup)
                {
                    State = EnemyState.Lunge;
                    _stateTicks = 0;
                    Telegraph = 0f;
                }
                return;
            }

            if (State == EnemyState.Lunge)
            {
                Telegraph = 0f;
                _stateTicks++;
                bool isCharge = _shieldMove == ShieldMove.Charge;
                float speed = isCharge ? ShieldChargeSpeed : ShieldBashSpeed;
                int maxActive = isCharge ? ShieldChargeActiveTicks : ShieldBashActiveTicks;

                float nextCenterX = cx + Facing * speed * GameConstants.FixedDtF;
                bool hasFloorAhead = HasFloorAhead(ctx.Level, Facing);
                bool withinGuardZone = ShieldWithinGuardZone(nextCenterX, Facing, ShieldGuardSlackPx);

                if (!hasFloorAhead || !withinGuardZone)
                {
                    Vx = 0f;
                    ApplyGroundPhysics(ctx);
                    State = EnemyState.Recover;
                    _stateTicks = 0;
                    return;
                }

                Vx = Facing * speed;
                bool hitX = ApplyGroundPhysics(ctx);
                if (hitX)
                {
                    if (isCharge)
                    {
                        ShieldEnterWallStagger(ctx);
                    }
                    else
                    {
                        Vx = 0f;
                        State = EnemyState.Recover;
                        _stateTicks = 0;
                    }
                    return;
                }

                if (_stateTicks >= maxActive)
                {
                    Vx = 0f;
                    State = EnemyState.Recover;
                    _stateTicks = 0;
                }
                return;
            }

            if (State == EnemyState.Recover)
            {
                Telegraph = 0f;
                Vx *= 0.78f;
                if (Math.Abs(Vx) < 2f)
                {
                    Vx = 0f;
                }
                _stateTicks++;
                int recoverTicks = _shieldMove == ShieldMove.Charge
                    ? ShieldChargeRecoverTicks
                    : ShieldBashRecoverTicks;
                ApplyGroundPhysics(ctx);
                if (_stateTicks >= recoverTicks)
                {
                    ShieldMove finishedMove = _shieldMove;
                    _shieldMove = ShieldMove.None;
                    _stateTicks = 0;
                    if (finishedMove == ShieldMove.Charge)
                    {
                        _cooldownTicks = ShieldChargeCooldownTicks;
                    }
                    else if (
                        _tier >= 3 &&
                        seesPlayer &&
                        ShieldIsInFront(dx) &&
                        absDy <= ShieldAttackMaxRangeY &&
                        absDx >= ShieldChargeMinRangeX &&
                        absDx <= ShieldChargeMaxRangeX)
                    {
                        // High tier conditional re-pressure after full bash recovery.
                        _cooldownTicks = ShieldHighTierChainCooldownTicks;
                    }
                    else
                    {
                        _cooldownTicks = ShieldBashCooldownTicks;
                    }
                    _shieldTurnDelayTicks = 0;
                    State = seesPlayer ? EnemyState.Alert : EnemyState.Patrol;
                }
                return;
            }

            // 3. New guard-line decision (Patrol / Alert).
            if (_cooldownTicks > 0)
            {
                _cooldownTicks--;
            }
            Telegraph = 0f;

            if (seesPlayer)
            {
                State = EnemyState.Alert;
                int desiredDir = dx >= 0f ? 1 : -1;
                _shieldThreatDir = desiredDir;

                if (absDx <= ShieldTurnDeadzoneX && absDy > ShieldOverlapTurnMaxY)
                {
                    // Overhead deadzone prevents jitter while jumping over.
                    _shieldTurnDelayTicks = Math.Max(0, _shieldTurnDelayTicks - 1);
                    Vx = 0f;
                    _shieldMove = ShieldMove.None;
                }
                else if (desiredDir != Facing)
                {
                    // Delayed reaction turn for rear threats (including close grounded overshoot).
                    _shieldMove = ShieldMove.None;
                    Vx = 0f;
                    _shieldTurnDelayTicks++;
                    if (_shieldTurnDelayTicks >= ShieldTurnDelayTicks)
                    {
                        Facing = desiredDir;
                        _shieldTurnDelayTicks = 0;
                    }
                }
                else
                {
                    _shieldTurnDelayTicks = Math.Max(0, _shieldTurnDelayTicks - 1);

                    if (_grounded && _cooldownTicks <= 0 && absDy <= ShieldAttackMaxRangeY)
                    {
                        if (absDx <= ShieldBashRangeX)
                        {
                            ShieldEnterAttack(ShieldMove.Bash, ctx);
                            return;
                        }
                        if (
                            _tier >= 1 &&
                            absDx >= ShieldChargeMinRangeX &&
                            absDx <= ShieldChargeMaxRangeX &&
                            HasFloorAhead(ctx.Level, Facing) &&
                            ShieldWithinGuardZone(cx + Facing * 24f, Facing, ShieldGuardSlackPx))
                        {
                            ShieldEnterAttack(ShieldMove.Charge, ctx);
                            return;
                        }
                    }

                    float nextCenterX = cx + Facing * ShieldAlertSpeed * GameConstants.FixedDtF;
                    bool withinPatrol = ShieldWithinGuardZone(nextCenterX, Facing, ShieldGuardSlackPx);
                    bool hasFloorAhead = HasFloorAhead(ctx.Level, Facing);
                    if (withinPatrol && hasFloorAhead && absDx > 26f)
                    {
                        Vx = Facing * ShieldAlertSpeed;
                        _shieldMove = ShieldMove.GuardAdvance;
                    }
                    else
                    {
                        Vx = 0f;
                        _shieldMove = ShieldMove.None;
                    }
                }
            }
            else
            {
                State = EnemyState.Patrol;
                _shieldMove = ShieldMove.None;
                _shieldTurnDelayTicks = 0;
                bool atPatrolLimit =
                    (Facing == 1 && cx >= HomeX + PatrolRangePx) ||
                    (Facing == -1 && cx <= HomeX - PatrolRangePx);
                bool hasFloorAhead = HasFloorAhead(ctx.Level, Facing);
                int otherDir = Facing == 1 ? -1 : 1;
                bool otherFloor = HasFloorAhead(ctx.Level, otherDir);

                if ((atPatrolLimit || !hasFloorAhead) && otherFloor)
                {
                    Facing = otherDir;
                }
                Vx = HasFloorAhead(ctx.Level, Facing) ? Facing * ShieldPatrolSpeed : 0f;
            }

            bool patrolHitX = ApplyGroundPhysics(ctx);
            if (patrolHitX && State == EnemyState.Patrol)
            {
                int otherDir = Facing == 1 ? -1 : 1;
                if (HasFloorAhead(ctx.Level, otherDir))
                {
                    Facing = otherDir;
                }
            }
        }
    }
}
