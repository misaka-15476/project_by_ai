using System;

namespace ChronoEcho.Core
{
    public enum RelayPhase
    {
        Idle = 0,
        AmberPulse = 1,
        OverloadBlackout = 2,
        DefenseCharge = 3,
        DefenseRecover = 4,
    }

    public sealed partial class EnemyEntity
    {
        // Relay choreography constants (120 Hz ticks)
        private const float RelayRange = TurretRange;              // 420 px
        internal const float RelayLinkRange = 480f;                 // 15 tiles
        private const float RelayCloseDefenseRange = 210f;         // high-tier peel distance
        private const float RelayMuzzleOffset = 14f;
        private const float RelayBoltRadius = 5f;
        private const float RelaySupportThreshold = 0.75f;         // matches GameWorld.cs Telegraph > .75f
        private const float RelayDefenseMaxTelegraph = 0.68f;      // strictly below support threshold
        private const int RelayPulseTicks = 72;                    // 0.60s amber pulse windup
        private const int RelayBlackoutTicks = 96;                 // 0.80s mandatory overload blackout
        private const int RelayLockLeadTicks = 12;                 // 0.10s final aim lock

        private RelayPhase _relayPhase = RelayPhase.Idle;
        private bool _relayLinked;
        private bool _relayHasAllySnapshot;
        private bool _relayAllyAlive;
        private float _relayAllyDist = -1f;
        private bool _relayFireOnPulseEnd;
        private bool _relayLastWasPulse;
        private int _relayCycleCount;

        public RelayPhase RelayCurrentPhase => (Alive && !Stunned && State != EnemyState.Idle) ? _relayPhase : RelayPhase.Idle;
        public bool RelayIsLinked => Alive && !Stunned && State != EnemyState.Idle && _relayLinked;
        public bool RelayHasAllySnapshot => _relayHasAllySnapshot;
        public bool RelayAllyAlive => _relayAllyAlive;
        public float RelayAllyDistance => _relayAllyDist;
        public int RelayBlackoutRemainingTicks =>
            Alive && !Stunned && _relayPhase == RelayPhase.OverloadBlackout
                ? Math.Max(0, RelayBlackoutTicks - _stateTicks)
                : 0;

        private int RelayDefenseChargeTicks => Math.Max(36, 54 - 4 * _tier);
        private int RelayDefenseRecoverTicks => Math.Max(28, 48 - 4 * _tier);
        private int RelayCycleCooldownTicks => Math.Max(24, 32 - 2 * _tier);

        /// <summary>
        /// Optional ally snapshot hook for GameWorld.cs.
        /// When wired, Relay immediately severs its amber link and switches to
        /// self-defense firing if no live ally exists within link range.
        /// Safe to call before or after Damage/kill on the same tick.
        /// </summary>
        public void SetRelayAllySnapshot(bool hasLiveAlly, float allyDist)
        {
            _relayHasAllySnapshot = true;
            _relayAllyAlive = hasLiveAlly;
            if (!hasLiveAlly || float.IsNaN(allyDist) || float.IsInfinity(allyDist) || allyDist < 0f)
            {
                _relayAllyDist = -1f;
            }
            else
            {
                _relayAllyDist = allyDist;
            }

            if (!Alive || !_relayAllyAlive || _relayAllyDist > RelayLinkRange)
            {
                RelayBreakLink();
            }
        }

        /// <summary>
        /// Immediately breaks any active amber support link.
        /// If mid-AmberPulse, cancels Telegraph immediately so no lingering support remains.
        /// If already in OverloadBlackout, keeps the mandatory blackout intact.
        /// </summary>
        public void RelayBreakLink()
        {
            _relayLinked = false;
            _relayFireOnPulseEnd = false;

            if (!Alive)
            {
                _relayPhase = RelayPhase.Idle;
                State = EnemyState.Dead;
                _stateTicks = 0;
                Telegraph = 0f;
                return;
            }

            if (_relayPhase == RelayPhase.AmberPulse)
            {
                _relayPhase = RelayPhase.Idle;
                State = EnemyState.Idle;
                _stateTicks = 0;
                Telegraph = 0f;
                _cooldownTicks = 0;
            }
        }

        /// <summary>
        /// Deterministic hash extension for Relay internal state.
        /// Called by EnemyEntity.HashInto for relay units.
        /// </summary>
        public void HashRelayInto(Fnv1aHasher h)
        {
            h.Int((int)_relayPhase)
                .Bool(_relayLinked)
                .Bool(_relayHasAllySnapshot)
                .Bool(_relayAllyAlive)
                .Float(_relayAllyDist)
                .Bool(_relayFireOnPulseEnd)
                .Bool(_relayLastWasPulse)
                .Int(_relayCycleCount);
        }

        private bool RelayCanLinkAlly()
        {
            if (!_relayHasAllySnapshot)
            {
                return true;
            }
            return _relayAllyAlive && _relayAllyDist >= 0f && _relayAllyDist <= RelayLinkRange;
        }

        private void ResetRelayRuntimeState()
        {
            _relayPhase = RelayPhase.Idle;
            _relayLinked = false;
            _relayFireOnPulseEnd = false;
            _stateTicks = 0;
            Telegraph = 0f;
        }

        private void FireRelayBolt(EnemyUpdateContext ctx, float cx, float cy)
        {
            float muzzleX = cx + _aimDirX * RelayMuzzleOffset;
            float muzzleY = cy + _aimDirY * RelayMuzzleOffset;
            ctx.SpawnBullet(
                muzzleX,
                muzzleY,
                _aimDirX * TurretBoltSpeed,
                _aimDirY * TurretBoltSpeed,
                BulletOwner.Enemy,
                RelayBoltRadius);
            ctx.Events.Add(new GameEvent
            {
                Type = GameEventType.BulletFire,
                X = muzzleX,
                Y = muzzleY,
                Owner = BulletOwner.Enemy,
            });
        }

        private bool RelayHasLineOfSight(EnemyUpdateContext ctx, float cx, float cy, float px, float py)
        {
            RaycastHit hit = Physics2D.RaycastWorld(ctx.Level, ctx.ExtraSolids, cx, cy, px, py);
            ctx.Rays.Add(new RayDebug
            {
                X1 = cx,
                Y1 = cy,
                X2 = hit.Hit ? hit.X : px,
                Y2 = hit.Hit ? hit.Y : py,
                Hit = hit.Hit,
                Label = Id + ":los",
            });
            return !hit.Hit;
        }

        private void RelayTrackAim(float dx, float dy, float dist)
        {
            if (dist <= 1f)
            {
                return;
            }
            Facing = dx >= 0f ? 1 : -1;
            _aimDirX = dx / dist;
            _aimDirY = dy / dist;
        }

        private void UpdateRelay(EnemyUpdateContext ctx)
        {
            // Priority 1: dead / stunned guard (also handled upstream in EnemyEntity.Update)
            if (!Alive)
            {
                ResetRelayRuntimeState();
                State = EnemyState.Dead;
                return;
            }
            if (Stunned)
            {
                ResetRelayRuntimeState();
                return;
            }

            // Resync internal phase if upstream stun recovery forced State back to Idle
            if (State == EnemyState.Idle && _relayPhase != RelayPhase.Idle)
            {
                _relayPhase = RelayPhase.Idle;
                _relayLinked = false;
                _relayFireOnPulseEnd = false;
                _stateTicks = 0;
                Telegraph = 0f;
            }

            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;

            float dx = px - cx;
            float dy = py - cy;
            float dist = (float)Math.Sqrt((double)dx * dx + (double)dy * dy);

            // Priority 2: committed actions (AmberPulse, OverloadBlackout, DefenseCharge, DefenseRecover)
            switch (_relayPhase)
            {
                case RelayPhase.AmberPulse:
                    if (!RelayCanLinkAlly())
                    {
                        // Ally disappeared mid-pulse: break link immediately (no lingering support)
                        RelayBreakLink();
                        break;
                    }

                    _stateTicks++;
                    if (ctx.PlayerAlive && dist > 1f && _stateTicks <= RelayPulseTicks - RelayLockLeadTicks)
                    {
                        RelayTrackAim(dx, dy, dist);
                    }

                    if (_stateTicks >= RelayPulseTicks)
                    {
                        // Clear Telegraph BEFORE firing so BulletFire never shares a tick with Telegraph > 0.75f
                        Telegraph = 0f;
                        bool fireCompatBolt = _relayFireOnPulseEnd;
                        _relayFireOnPulseEnd = false;
                        _relayLinked = false;
                        _relayLastWasPulse = true;
                        _relayCycleCount++;

                        if (fireCompatBolt)
                        {
                            FireRelayBolt(ctx, cx, cy);
                        }

                        _relayPhase = RelayPhase.OverloadBlackout;
                        State = EnemyState.Recover;
                        _stateTicks = 0;
                        return;
                    }

                    Telegraph = Math.Min(1f, (float)_stateTicks / RelayPulseTicks);
                    return;

                case RelayPhase.OverloadBlackout:
                    // Mandatory blackout window: Telegraph stays strictly 0f, no support chaining possible
                    Telegraph = 0f;
                    _relayLinked = false;
                    _stateTicks++;
                    if (_stateTicks >= RelayBlackoutTicks)
                    {
                        _relayPhase = RelayPhase.Idle;
                        State = EnemyState.Idle;
                        _stateTicks = 0;
                        _cooldownTicks = RelayCycleCooldownTicks;
                    }
                    return;

                case RelayPhase.DefenseCharge:
                    int chargeTicks = RelayDefenseChargeTicks;
                    _stateTicks++;
                    if (ctx.PlayerAlive && dist > 1f && _stateTicks <= chargeTicks - RelayLockLeadTicks)
                    {
                        RelayTrackAim(dx, dy, dist);
                    }

                    if (_stateTicks >= chargeTicks)
                    {
                        Telegraph = 0f;
                        FireRelayBolt(ctx, cx, cy);
                        _relayLastWasPulse = false;
                        _relayCycleCount++;
                        _relayPhase = RelayPhase.DefenseRecover;
                        State = EnemyState.Recover;
                        _stateTicks = 0;
                        return;
                    }

                    // Strictly cap below RelaySupportThreshold (0.75f) so self-defense NEVER triggers support
                    float rawProgress = Math.Min(1f, (float)_stateTicks / chargeTicks);
                    Telegraph = rawProgress * RelayDefenseMaxTelegraph;
                    return;

                case RelayPhase.DefenseRecover:
                    Telegraph = 0f;
                    _stateTicks++;
                    if (_stateTicks >= RelayDefenseRecoverTicks)
                    {
                        _relayPhase = RelayPhase.Idle;
                        State = EnemyState.Idle;
                        _stateTicks = 0;
                        _cooldownTicks = RelayCycleCooldownTicks;
                    }
                    return;
            }

            // Priority 3: Idle cooldown & new decision
            Telegraph = 0f;
            _relayLinked = false;
            if (_cooldownTicks > 0)
            {
                _cooldownTicks--;
                return;
            }

            if (!ctx.PlayerAlive || dist <= 1f || dist > RelayRange)
            {
                return;
            }

            if (!RelayHasLineOfSight(ctx, cx, cy, px, py))
            {
                return;
            }

            RelayTrackAim(dx, dy, dist);

            bool canLink = RelayCanLinkAlly();
            if (!canLink)
            {
                // No live ally in range: self-defense only (never emit amber support)
                StartRelayDefenseCharge();
                return;
            }

            // Chapter opening volley and standalone compatibility mode:
            // First contact cycle emits the 72-tick AmberPulse (support peak ticks 55..71,
            // bolt released at tick 72 with Telegraph=0f) to preserve existing forge/casting
            // room readability contracts, then strictly alternates pure AmberPulse and DefenseCharge.
            if ((!_relayHasAllySnapshot || ctx.Level?.Chapter == true) && _relayCycleCount == 0)
            {
                StartRelayAmberPulse(fireCompatBolt: true);
                return;
            }

            // Tier-aware staggered alternation between amber support pulse and self-defense shot:
            // - Low tier (0): strict alternating AmberPulse (72) -> Blackout (96) -> DefenseCharge -> Recover
            // - Mid tier (1..2): same strict stagger with faster DefenseCharge acquisition
            // - High tier (3..4): prioritizes DefenseCharge peel when player closes inside RelayCloseDefenseRange
            bool shouldFireDefense;
            if (_tier >= 3 && dist <= RelayCloseDefenseRange && _relayLastWasPulse)
            {
                shouldFireDefense = true;
            }
            else
            {
                shouldFireDefense = _relayLastWasPulse;
            }

            if (shouldFireDefense)
            {
                StartRelayDefenseCharge();
            }
            else
            {
                StartRelayAmberPulse(fireCompatBolt: false);
            }
        }

        private void StartRelayAmberPulse(bool fireCompatBolt)
        {
            _relayPhase = RelayPhase.AmberPulse;
            _relayLinked = true;
            _relayFireOnPulseEnd = fireCompatBolt;
            State = EnemyState.Charge;
            _stateTicks = 0;
            Telegraph = 0f;
        }

        private void StartRelayDefenseCharge()
        {
            _relayPhase = RelayPhase.DefenseCharge;
            _relayLinked = false;
            _relayFireOnPulseEnd = false;
            State = EnemyState.Charge;
            _stateTicks = 0;
            Telegraph = 0f;
        }
    }
}
