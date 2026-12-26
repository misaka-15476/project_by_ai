using System;

namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        public enum TurretPhase
        {
            Sweep = 0,
            Charge = 1,
            BurstGap = 2,
            BurstCharge = 3,
            RoundRecover = 4,
            OverheatVent = 5,
        }

        // Core choreography constants (120 Hz ticks)
        private const int TurretSingleChargeTicks = 48;
        private const int TurretDoubleBurstIntervalTicks = 36;
        private const int TurretLockWindowTicks = 20;
        private const int TurretMaxHeatRounds = 3;
        private const int TurretOverheatVentTicks = 110;
        private const int TurretAbortCooldownTicks = 12;

        // Fixed-base sector & sweep constants
        private const float TurretSectorHalfAngle = 1.45f; // ~83.1 deg forward cone (< 90 deg so base never flips)
        private const float TurretSectorCosHalfAngle = 0.12050277f; // cos(1.45f)
        private const float TurretSweepHalfAngle = 0.55f; // ~31.5 deg idle scan oscillation
        private const float TurretSweepSpeedRadPerTick = 0.012f;

        // Distance thresholds for tier-scaled double-shot bursts
        private const float TurretMidBurstMinRange = 120f;
        private const float TurretHighBurstMinRange = 140f;

        // Turret-prefixed state fields (compile inside partial EnemyEntity)
        private bool _turretInitialized;
        private int _turretBaseFacing = -1;
        private TurretPhase _turretPhase = TurretPhase.Sweep;
        private int _turretRoundsFired;
        private int _turretHeat;
        private int _turretBurstTicks;
        private float _turretSweepAngle = (float)Math.PI;
        private int _turretSweepDir = 1;
        private float _turretLockedDist;

        private int TurretWindupTicks => TurretSingleChargeTicks - 2 * _tier; // T0:48 T1:46 T2:44 T3:42 T4:40
        private int TurretRoundRecoverTicks => Math.Max(30, 54 - 6 * _tier); // T0:54 T1:48 T2:42 T3:36 T4:30
        private int TurretBurstGapTicks => TurretDoubleBurstIntervalTicks - TurretLockWindowTicks; // 16 ticks before 20-tick lock

        private void UpdateTurret(EnemyUpdateContext ctx)
        {
            if (_singleShot)
            {
                SharedFiringCycle(ctx);
                return;
            }
            // Priority 1: dead / stunned guard (also enforced in EnemyEntity.Update)
            if (!Alive)
            {
                State = EnemyState.Dead;
                Telegraph = 0f;
                return;
            }
            if (Stunned)
            {
                Telegraph = 0f;
                return;
            }

            TurretEnsureInitialized();

            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;
            float dx = px - cx;
            float dy = py - cy;
            float dist = (float)Math.Sqrt((double)dx * dx + (double)dy * dy);

            // Priority 2: committed active phases
            if (_turretPhase == TurretPhase.OverheatVent)
            {
                if (_stateTicks >= TurretOverheatVentTicks)
                {
                    _turretPhase = TurretPhase.Sweep;
                    _turretHeat = 0;
                    _turretRoundsFired = 0;
                    _stateTicks = 0;
                    _cooldownTicks = 0;
                    State = EnemyState.Idle;
                }
                else
                {
                    State = EnemyState.Recover;
                    Telegraph = 0f;
                    Facing = _turretBaseFacing;
                    _stateTicks++;
                    return;
                }
            }

            if (_turretPhase == TurretPhase.RoundRecover)
            {
                State = EnemyState.Recover;
                Telegraph = 0f;
                Facing = _turretBaseFacing;
                _stateTicks++;
                if (_stateTicks >= TurretRoundRecoverTicks)
                {
                    _turretPhase = TurretPhase.Sweep;
                    _stateTicks = 0;
                    _cooldownTicks = 0;
                    State = EnemyState.Idle;
                }
                return;
            }

            if (_turretPhase == TurretPhase.BurstGap)
            {
                _turretBurstTicks++;
                State = EnemyState.Recover;
                Telegraph = 0f;
                Facing = _turretBaseFacing;

                if (!TurretTryTrackLos(ctx, cx, cy, px, py, dx, dy, dist))
                {
                    _turretBurstTicks = 0;
                    TurretEndRound();
                    return;
                }

                _turretLockedDist = dist;
                if (_turretBurstTicks >= TurretBurstGapTicks)
                {
                    _turretPhase = TurretPhase.BurstCharge;
                    State = EnemyState.Charge;
                    _stateTicks = 0;
                    Telegraph = 0f;
                }
                return;
            }

            if (_turretPhase == TurretPhase.BurstCharge)
            {
                // Final 20 ticks of the 36-tick burst interval: strictly locked aim ray.
                _turretBurstTicks++;
                _stateTicks++;
                State = EnemyState.Charge;
                Telegraph = Math.Min(1f, (float)_stateTicks / TurretLockWindowTicks);

                if (_stateTicks >= TurretLockWindowTicks)
                {
                    TurretFireBolt(ctx, cx, cy);
                    _turretBurstTicks = 0;
                    TurretEndRound();
                }
                return;
            }

            if (_turretPhase == TurretPhase.Charge)
            {
                _stateTicks++;
                int windup = TurretWindupTicks;
                int lockStart = windup - TurretLockWindowTicks;
                State = EnemyState.Charge;
                Telegraph = Math.Min(1f, (float)_stateTicks / windup);

                if (_stateTicks <= lockStart)
                {
                    // Early/mid charge tracks target and aborts cleanly on LOS/sector loss.
                    if (!TurretTryTrackLos(ctx, cx, cy, px, py, dx, dy, dist))
                    {
                        TurretAbortChargeToSweep();
                        return;
                    }
                    _turretLockedDist = dist;
                }
                // Else: final 20 ticks — aim ray is locked; crossing behind or hiding cannot bend/cancel.

                if (_stateTicks >= windup)
                {
                    TurretFireBolt(ctx, cx, cy);
                    if (TurretShouldDoubleBurst(_turretLockedDist))
                    {
                        _turretBurstTicks = 0;
                        _turretPhase = TurretPhase.BurstGap;
                        State = EnemyState.Recover;
                        _stateTicks = 0;
                        Telegraph = 0f;
                    }
                    else
                    {
                        TurretEndRound();
                    }
                }
                return;
            }

            // Priority 3: idle sector sweep & new target acquisition
            State = EnemyState.Idle;
            Telegraph = 0f;
            Facing = _turretBaseFacing;
            TurretAdvanceSweep();

            if (_cooldownTicks > 0)
            {
                _cooldownTicks--;
                return;
            }

            if (TurretTryTrackLos(ctx, cx, cy, px, py, dx, dy, dist))
            {
                _turretLockedDist = dist;
                _turretPhase = TurretPhase.Charge;
                State = EnemyState.Charge;
                _stateTicks = 0;
                Telegraph = 0f;
            }
        }

        private void TurretEnsureInitialized()
        {
            if (_turretInitialized)
            {
                return;
            }
            _turretInitialized = true;
            _turretBaseFacing = Facing == 1 ? 1 : -1;
            _turretSweepAngle = _turretBaseFacing == 1 ? 0f : (float)Math.PI;
            _turretSweepDir = 1;
            _turretPhase = TurretPhase.Sweep;
            _turretRoundsFired = 0;
            _turretHeat = 0;
            _turretBurstTicks = 0;
            _turretLockedDist = 0f;
        }

        private bool TurretInSector(float dx, float dy, float dist)
        {
            if (dist <= 1f)
            {
                return false;
            }
            float dot = (dx * _turretBaseFacing) / dist;
            return dot >= TurretSectorCosHalfAngle;
        }

        private bool TurretTryTrackLos(
            EnemyUpdateContext ctx,
            float cx,
            float cy,
            float px,
            float py,
            float dx,
            float dy,
            float dist)
        {
            if (!ctx.PlayerAlive || dist <= 1f || dist > TurretRange || !TurretInSector(dx, dy, dist))
            {
                return false;
            }

            RaycastHit hit = Physics2D.RaycastWorld(ctx.Level, ctx.ExtraSolids, cx, cy, px, py);
            if (ctx.Rays != null)
            {
                ctx.Rays.Add(new RayDebug
                {
                    X1 = cx,
                    Y1 = cy,
                    X2 = hit.Hit ? hit.X : px,
                    Y2 = hit.Hit ? hit.Y : py,
                    Hit = hit.Hit,
                    Label = Id + ":los",
                });
            }

            if (hit.Hit)
            {
                return false;
            }

            Facing = _turretBaseFacing;
            _aimDirX = dx / dist;
            _aimDirY = dy / dist;
            _turretSweepAngle = (float)Math.Atan2((double)dy, (double)dx);
            return true;
        }

        private void TurretAdvanceSweep()
        {
            float baseAngle = _turretBaseFacing == 1 ? 0f : (float)Math.PI;
            float minAngle = baseAngle - TurretSweepHalfAngle;
            float maxAngle = baseAngle + TurretSweepHalfAngle;

            // Clamp smoothly if returning from a steep sector tracking angle.
            if (_turretSweepAngle < minAngle)
            {
                _turretSweepAngle = Math.Min(minAngle, _turretSweepAngle + TurretSweepSpeedRadPerTick);
                _turretSweepDir = 1;
            }
            else if (_turretSweepAngle > maxAngle)
            {
                _turretSweepAngle = Math.Max(maxAngle, _turretSweepAngle - TurretSweepSpeedRadPerTick);
                _turretSweepDir = -1;
            }
            else
            {
                _turretSweepAngle += _turretSweepDir * TurretSweepSpeedRadPerTick;
                if (_turretSweepAngle >= maxAngle)
                {
                    _turretSweepAngle = maxAngle;
                    _turretSweepDir = -1;
                }
                else if (_turretSweepAngle <= minAngle)
                {
                    _turretSweepAngle = minAngle;
                    _turretSweepDir = 1;
                }
            }

            _aimDirX = (float)Math.Cos((double)_turretSweepAngle);
            _aimDirY = (float)Math.Sin((double)_turretSweepAngle);
        }

        private void TurretAbortChargeToSweep()
        {
            _turretPhase = TurretPhase.Sweep;
            _turretBurstTicks = 0;
            State = EnemyState.Idle;
            _stateTicks = 0;
            Telegraph = 0f;
            _cooldownTicks = TurretAbortCooldownTicks;
        }

        private bool TurretShouldDoubleBurst(float dist)
        {
            if (_tier <= 0)
            {
                return false;
            }
            if (_tier <= 2)
            {
                return _turretRoundsFired == 1 && dist >= TurretMidBurstMinRange;
            }
            return _turretRoundsFired == 1 || (_turretRoundsFired == 2 && dist >= TurretHighBurstMinRange);
        }

        private void TurretFireBolt(EnemyUpdateContext ctx, float cx, float cy)
        {
            float muzzleX = cx + _aimDirX * 14f;
            float muzzleY = cy + _aimDirY * 14f;
            float radius = Id == "bell" ? 9f : 5f;
            ctx.SpawnBullet(
                muzzleX,
                muzzleY,
                _aimDirX * TurretBoltSpeed,
                _aimDirY * TurretBoltSpeed,
                BulletOwner.Enemy,
                radius);
            if (ctx.Events != null)
            {
                ctx.Events.Add(new GameEvent
                {
                    Type = GameEventType.BulletFire,
                    X = muzzleX,
                    Y = muzzleY,
                    Owner = BulletOwner.Enemy,
                });
            }
        }

        private void TurretEndRound()
        {
            _turretRoundsFired++;
            _turretHeat = _turretRoundsFired;
            _stateTicks = 0;
            Telegraph = 0f;
            State = EnemyState.Recover;
            if (_turretHeat >= TurretMaxHeatRounds)
            {
                _turretPhase = TurretPhase.OverheatVent;
                _turretRoundsFired = 0;
            }
            else
            {
                _turretPhase = TurretPhase.RoundRecover;
            }
        }
    }
}
