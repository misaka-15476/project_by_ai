using System;

namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        public enum ZhouAction
        {
            None = 0,
            SlamWindup = 1,
            SweepWindup = 2,
            InterceptWindup = 3,
            InterceptLunge = 4,
            HighWindup = 5,
            HighLunge = 6,
            CycloneWindup = 7,
            CycloneDash = 8,
            MeteorWindup = 9,
            MeteorLeap = 10,
            MeteorCrash = 11,
            BoomerangWindup = 12,
            BoomerangThrow = 13,
            LanternWindup = 14,
            LanternRain = 15,
            TremorWindup = 16,
            TremorSlam = 17,
            BullWindup = 18,
            BullCharge = 19,
        }

        // Phase & attack choreography constants (120 Hz ticks, v1.2.0: 1.3x speed & expanded hall mobility)
        private int ZhouPhase2Hp => MaxHp / 2;

        private const int ZhouSlamWindupTicks = 60;
        private const int ZhouSweepWindupTicks = 42;
        private const int ZhouInterceptWindupTicks = 56;
        private const int ZhouInterceptLungeTicks = 20;
        private const int ZhouHighWindupTicks = 52;
        private const int ZhouHighLungeTicks = 20;

        // New Skill 1: Pendulum Cyclone Charge (钟摆飓风斩)
        private const int ZhouCycloneWindupTicks = 52;
        private const int ZhouCycloneDashTicks = 36;
        private const int ZhouCycloneCooldownTicksP1 = 760;
        private const int ZhouCycloneCooldownTicksP2 = 760;
        private const int ZhouCycloneRecoverTicksP1 = 44;
        private const int ZhouCycloneRecoverTicksP2 = 34;
        private const float ZhouCycloneDashSpeed = 468f; // 360 * 1.3
        private const float ZhouCycloneMinRange = 136f;
        private const float ZhouCycloneMaxRange = 420f;

        // New Skill 2: Twelve-Lamp Meteor Slam (十二灯审判砸, Phase 2 signature)
        private const int ZhouMeteorWindupTicks = 44;
        private const int ZhouMeteorLeapTicks = 28;
        private const int ZhouMeteorCrashTicks = 18;
        private const int ZhouMeteorCooldownTicks = 780;
        private const int ZhouMeteorRecoverTicks = 52;
        private const float ZhouMeteorApexHeight = 148f;
        private const float ZhouMeteorMinRange = 96f;
        private const float ZhouMeteorMaxRange = 460f;

        // New Skill 3: Brass Pendulum Boomerang (黄铜摆锤回旋)
        private const int ZhouBoomerangWindupTicks = 48;
        private const int ZhouBoomerangThrowTicks = 22;
        private const int ZhouBoomerangCooldownTicks = 760;
        private const int ZhouBoomerangRecoverTicks = 36;
        private const int ZhouBoomerangReturnDelayTicks = 42;
        private const float ZhouBoomerangSpeed = 440f;

        // New Skill 4: Twelve-Lamp Ember Rain (十二灯火雨)
        private const int ZhouLanternWindupTicks = 54;
        private const int ZhouLanternRainTicks = 48;
        private const int ZhouLanternCooldownTicks = 760;
        private const int ZhouLanternRecoverTicks = 40;

        // New Skill 5: Tremor Triple-Cascade (震地连环三连波)
        private const int ZhouTremorWindupTicks = 50;
        private const int ZhouTremorBeatTicks = 18;
        private const int ZhouTremorCooldownTicks = 760;
        private const int ZhouTremorRecoverTicks = 46;

        // New Skill 6: Ironclad Bull Rush (重甲冲撞铁壁, Phase 2)
        private const int ZhouBullWindupTicks = 48;
        private const int ZhouBullChargeTicks = 34;
        private const int ZhouBullCooldownTicks = 780;
        private const int ZhouBullRecoverTicks = 52;
        private const float ZhouBullChargeSpeed = 520f;

        private const int ZhouSlamRecoverTicksP1 = 36;
        private const int ZhouSlamRecoverTicksP2 = 26;
        private const int ZhouSweepRecoverTicksP1 = 30;
        private const int ZhouSweepRecoverTicksP2 = 22;
        private const int ZhouInterceptRecoverTicksP1 = 36;
        private const int ZhouInterceptRecoverTicksP2 = 28;
        private const int ZhouHighRecoverTicksP1 = 40;
        private const int ZhouHighRecoverTicksP2 = 30;

        private const int ZhouCooldownP1 = 86;
        private const int ZhouCooldownP2 = 64;
        private const int ZhouInterceptCooldownTicks = 190;
        private const int ZhouHighCooldownTicksP1 = 96;
        private const int ZhouHighCooldownTicksP2 = 72;
        private const int ZhouRetreatTriggerTicks = 40;
        private const int ZhouCornerPauseTicks = 18;

        // Anti-platform (rising high-line intercept) constants
        private const int ZhouHighDwellThreshold = 90; // +2/tick supported (~45 ticks = 0.375s), +1/tick airborne
        private const int ZhouHighDwellMax = 180;
        private const float ZhouHighMinDy = -128f;
        private const float ZhouHighMaxDy = -24f;
        private const float ZhouHighResetDy = -18f;
        private const float ZhouHighMaxRange = 280f;
        private const float ZhouHighDuelZoneRadius = 400f; // Expanded for 46-tile Grand Hall, leaves observation ledge x=6..10 safe
        private const float ZhouHighLungeSpeed = 416f; // 320 * 1.3
        private const float ZhouHighStopOffsetX = 32f;
        private const float ZhouHighHammerReach = 96f;
        private const float ZhouHighWaveSpeed = 338f; // 260 * 1.3
        private const float ZhouHighWaveRadius = 8f;
        private const float ZhouHighWaveOffsetY = 15f; // PlayerH * 0.5f: sweeps torso band, clears floor

        // Ranges & movement (px, px/s — 1.3x faster & freed from tight leash)
        private const float ZhouSlamRange = 146f;
        private const float ZhouSweepRange = 116f;
        private const float ZhouInterceptMinRange = 155f;
        private const float ZhouInterceptMaxRange = 480f;
        private const float ZhouMarchSpeed = 78f; // Freed high-tempo stalking across the Grand Hall
        private const float ZhouReturnSpeed = 96f;
        private const float ZhouInterceptSpeed = 416f; // 320 * 1.3
        private const float ZhouHomeSnapTolerance = 10f;
        private const float ZhouFacingDeadzone = 6f;
        private const float ZhouPhase1GuardLeash = 240f; // Freed from 40px -> 7.5 tiles in P1, full PatrolRange (10 tiles) in P2

        // Shockwave parameters (1.3x faster; Phase 2 adds staggered slow high wave for jumpable gap)
        private const int ZhouPhase2SlowWaveDelayTicks = 24;
        private const float ZhouFastWaveSpeed = 338f; // 260 * 1.3
        private const float ZhouSlowWaveSpeed = 227.5f; // 175 * 1.3
        private const float ZhouFastWaveRadius = 8f;
        private const float ZhouSlowWaveRadius = 9f;
        private const float ZhouFastWaveOffsetY = 6f;
        private const float ZhouSlowWaveOffsetY = -9f;

        private ZhouAction _zhouAction, _zhouRecoveryPose;
        private int _zhouMoveTicks;
        private int _zhouRecoverTicks;
        private int _zhouInterceptCooldownTicks;
        private int _zhouHighCooldownTicks;
        private int _zhouCycloneCooldownTicks;
        private int _zhouMeteorCooldownTicks;
        private int _zhouBoomerangCooldownTicks;
        private int _zhouLanternCooldownTicks;
        private int _zhouTremorCooldownTicks;
        private int _zhouBullCooldownTicks;
        private int _zhouTremorStep;
        private int _zhouReturnBoomerangTicks;
        private float _zhouReturnBoomerangX;
        private float _zhouReturnBoomerangY;
        private int _zhouReturnBoomerangDir;
        private float _zhouMeteorTargetX;
        private float _zhouMeteorGroundY;
        private float _zhouMeteorStartX;
        private int _zhouHighDwellTicks;
        private float _zhouHighTargetX;
        private float _zhouHighTargetY;
        private int _zhouPlayerRetreatTicks;
        private int _zhouCornerPauseTicks;
        private int _zhouPendingSlowWaveTicks;
        private float _zhouPendingSlowWaveX;
        private float _zhouPendingSlowWaveY;
        private float _zhouPrevAbsDx;
        private bool _zhouHasPrevDx;
        private bool _zhouMustReturnHome;

        private void UpdateZhou(EnemyUpdateContext ctx)
        {
            // Priority 1: dead / incapacitated guard
            if (!Alive || Hp <= 0)
            {
                ZhouResetPendingState();
                State = EnemyState.Dead;
                Vx = 0f;
                Vy = 0f;
                Telegraph = 0f;
                return;
            }

            // Priority 2: detect external poise-break/stun reset that returned State to Idle
            if (State == EnemyState.Idle &&
                (_zhouAction != ZhouAction.None || _zhouRecoverTicks > 0 || _zhouPendingSlowWaveTicks > 0))
            {
                ZhouResetPendingState();
            }

            bool phase2 = Hp <= ZhouPhase2Hp;
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;
            float dx = px - cx;
            float dy = py - cy;
            float absDx = Math.Abs(dx);

            if (_zhouInterceptCooldownTicks > 0) _zhouInterceptCooldownTicks--;
            if (_zhouHighCooldownTicks > 0) _zhouHighCooldownTicks--;
            if (_zhouCycloneCooldownTicks > 0) _zhouCycloneCooldownTicks--;
            if (_zhouMeteorCooldownTicks > 0) _zhouMeteorCooldownTicks--;
            if (_zhouBoomerangCooldownTicks > 0) _zhouBoomerangCooldownTicks--;
            if (_zhouLanternCooldownTicks > 0) _zhouLanternCooldownTicks--;
            if (_zhouTremorCooldownTicks > 0) _zhouTremorCooldownTicks--;
            if (_zhouBullCooldownTicks > 0) _zhouBullCooldownTicks--;
            if (_zhouCornerPauseTicks > 0) _zhouCornerPauseTicks--;

            // Deliver staggered Phase 2 slow shockwave & returning boomerang (cleared if interrupted or dead)
            ZhouFirePendingSlowWave(ctx);
            ZhouFirePendingBoomerangReturn(ctx);

            // Track continuous dwell on duel-zone high platforms (outside zone / ground resets)
            ZhouTrackHighPlatformDwell(ctx, px, absDx, dy);

            // Priority 3: committed action (windup / lunge) — facing stays locked
            if (_zhouAction != ZhouAction.None)
            {
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // Recovery / kneeling punish window — facing stays locked
            if (_zhouRecoverTicks > 0)
            {
                _zhouRecoverTicks--;
                State = EnemyState.Recover;
                Telegraph = 0f;
                if (_cooldownTicks > 0) _cooldownTicks--;
                ZhouApplyIdlePhysics(ctx);
                if (_zhouRecoverTicks == 0)
                {
                    State = EnemyState.Idle;
                }
                return;
            }

            if (_cooldownTicks > 0) _cooldownTicks--;

            // Update retreat tracker only when we have a live target
            ZhouTrackPlayerRetreat(absDx, ctx.PlayerAlive);

            // Priority 4: return to gatekeeper guard anchor after intercept, corner block, or lost target
            if (_zhouMustReturnHome || !ctx.PlayerAlive)
            {
                ZhouReturnTowardHome(ctx, cx, phase2, ctx.PlayerAlive);
                return;
            }

            // Face player with a small deadzone to prevent jitter when jumped overhead
            if (absDx > ZhouFacingDeadzone)
            {
                Facing = dx > 0f ? 1 : -1;
            }

            // Cooldown still active: slowly seal the duel line without attacking
            if (_cooldownTicks > 0)
            {
                ZhouSealGuardLine(ctx, cx, dx, absDx, phase2);
                return;
            }

            // Priority 5: choose a new committed attack
            // Rising high-line intercept against sustained duel-zone platform camping
            if (ZhouShouldStartHighIntercept(ctx, cx, cy, px, py, absDx, dy))
            {
                _zhouAction = ZhouAction.HighWindup;
                _zhouMoveTicks = 0;
                _zhouHighTargetX = px;
                _zhouHighTargetY = ctx.PlayerRect.Y;
                _zhouHighDwellTicks = 0;
                Facing = dx >= 0f ? 1 : -1;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.HammerWarn,
                        Id = "high",
                        X = cx,
                        Y = cy,
                    });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            bool wantSweep = Sweeping;
            if (wantSweep && absDx <= ZhouSweepRange)
            {
                _zhouAction = ZhouAction.SweepWindup;
                _zhouMoveTicks = 0;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.HammerWarn,
                        Id = "sweep",
                        X = cx,
                        Y = cy,
                    });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            if (!wantSweep && absDx <= ZhouSlamRange)
            {
                _zhouAction = ZhouAction.SlamWindup;
                _zhouMoveTicks = 0;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.HammerWarn,
                        X = cx,
                        Y = cy,
                    });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // Single step-intercept if player continuously retreats beyond mid-range
            if (_zhouPlayerRetreatTicks >= ZhouRetreatTriggerTicks &&
                _zhouInterceptCooldownTicks <= 0 &&
                !_zhouMustReturnHome &&
                absDx > ZhouInterceptMinRange &&
                absDx <= ZhouInterceptMaxRange)
            {
                _zhouAction = ZhouAction.InterceptWindup;
                _zhouMoveTicks = 0;
                _zhouPlayerRetreatTicks = 0;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.HammerWarn,
                        Id = "intercept",
                        X = cx,
                        Y = cy,
                    });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // Phase 2 signature: Twelve-Lamp Meteor Slam (十二灯审判砸)
            if (phase2 &&
                _zhouMeteorCooldownTicks <= 0 &&
                absDx >= ZhouMeteorMinRange &&
                absDx <= ZhouMeteorMaxRange &&
                Math.Abs(px - HomeX) <= ZhouHighDuelZoneRadius &&
                ZhouHasLineOfSight(ctx, cx, cy, px, py))
            {
                _zhouAction = ZhouAction.MeteorWindup;
                _zhouMoveTicks = 0;
                _zhouMeteorStartX = X;
                _zhouMeteorGroundY = Y;
                float clampedTargetX = Math.Max(HomeX - PatrolRangePx, Math.Min(HomeX + PatrolRangePx, px));
                _zhouMeteorTargetX = clampedTargetX;
                Facing = dx >= 0f ? 1 : -1;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.HammerWarn,
                        Id = "meteor",
                        X = clampedTargetX,
                        Y = cy,
                    });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // New Skill 6 (Phase 2): Ironclad Bull Rush (重甲冲撞铁壁)
            if (phase2 &&
                _zhouBullCooldownTicks <= 0 &&
                absDx >= 140f &&
                absDx <= 440f &&
                Math.Abs(px - HomeX) <= ZhouHighDuelZoneRadius)
            {
                _zhouAction = ZhouAction.BullWindup;
                _zhouMoveTicks = 0;
                Facing = dx >= 0f ? 1 : -1;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent { Type = GameEventType.HammerWarn, Id = "bull", X = cx, Y = cy });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // New Skill 4: Twelve-Lamp Ember Rain (十二灯火雨)
            if (_zhouLanternCooldownTicks <= 0 &&
                absDx >= 120f &&
                absDx <= 460f &&
                Math.Abs(px - HomeX) <= ZhouHighDuelZoneRadius &&
                (phase2 || _knightBeat >= 2))
            {
                _zhouAction = ZhouAction.LanternWindup;
                _zhouMoveTicks = 0;
                Facing = dx >= 0f ? 1 : -1;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent { Type = GameEventType.HammerWarn, Id = "lantern", X = cx, Y = cy });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // New Skill 3: Brass Pendulum Boomerang (黄铜摆锤回旋)
            if (_zhouBoomerangCooldownTicks <= 0 &&
                absDx >= 130f &&
                absDx <= 440f &&
                Math.Abs(px - HomeX) <= ZhouHighDuelZoneRadius &&
                (phase2 || _knightBeat >= 1))
            {
                _zhouAction = ZhouAction.BoomerangWindup;
                _zhouMoveTicks = 0;
                Facing = dx >= 0f ? 1 : -1;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent { Type = GameEventType.HammerWarn, Id = "boomerang", X = cx, Y = cy });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // New Skill 5: Tremor Triple-Cascade (震地连环三连波)
            if (_zhouTremorCooldownTicks <= 0 &&
                absDx >= 80f &&
                absDx <= 360f &&
                Math.Abs(px - HomeX) <= ZhouHighDuelZoneRadius &&
                (phase2 || _knightBeat >= 2))
            {
                _zhouAction = ZhouAction.TremorWindup;
                _zhouMoveTicks = 0;
                _zhouTremorStep = 0;
                Facing = dx >= 0f ? 1 : -1;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent { Type = GameEventType.HammerWarn, Id = "tremor", X = cx, Y = cy });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // New Skill 1: Pendulum Cyclone Charge (钟摆飓风斩) across the open hall
            if (_zhouCycloneCooldownTicks <= 0 &&
                absDx >= ZhouCycloneMinRange &&
                absDx <= ZhouCycloneMaxRange &&
                Math.Abs(px - HomeX) <= ZhouHighDuelZoneRadius &&
                (_knightBeat % 2 == 1 || phase2))
            {
                _zhouAction = ZhouAction.CycloneWindup;
                _zhouMoveTicks = 0;
                Facing = dx >= 0f ? 1 : -1;
                State = EnemyState.Charge;
                if (ctx.Events != null)
                {
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.HammerWarn,
                        Id = "cyclone",
                        X = cx,
                        Y = cy,
                    });
                }
                ZhouUpdateAction(ctx, cx, cy, phase2);
                return;
            }

            // Otherwise, slowly march to seal the duel line within guard zone
            ZhouSealGuardLine(ctx, cx, dx, absDx, phase2);
        }

        private void ZhouResetPendingState()
        {
            _zhouRecoveryPose = _zhouAction;
            _zhouAction = ZhouAction.None;
            _zhouMoveTicks = 0;
            _zhouRecoverTicks = 0;
            _zhouPendingSlowWaveTicks = 0;
            _zhouReturnBoomerangTicks = 0;
            _zhouTremorStep = 0;
            _zhouHighDwellTicks = 0;
            _zhouPlayerRetreatTicks = 0;
            _zhouHasPrevDx = false;
            Telegraph = 0f;
        }

        private void ZhouFirePendingSlowWave(EnemyUpdateContext ctx)
        {
            if (_zhouPendingSlowWaveTicks <= 0) return;
            _zhouPendingSlowWaveTicks--;
            if (_zhouPendingSlowWaveTicks > 0) return;

            if (ctx.SpawnBullet != null)
            {
                float waveY = _zhouPendingSlowWaveY + ZhouSlowWaveOffsetY;
                ctx.SpawnBullet(_zhouPendingSlowWaveX, waveY, -ZhouSlowWaveSpeed, 0f, BulletOwner.Enemy, ZhouSlowWaveRadius);
                ctx.SpawnBullet(_zhouPendingSlowWaveX, waveY, ZhouSlowWaveSpeed, 0f, BulletOwner.Enemy, ZhouSlowWaveRadius);
            }
        }

        private void ZhouFirePendingBoomerangReturn(EnemyUpdateContext ctx)
        {
            if (_zhouReturnBoomerangTicks <= 0) return;
            _zhouReturnBoomerangTicks--;
            if (_zhouReturnBoomerangTicks > 0) return;

            if (ctx.SpawnBullet != null)
            {
                // Returning brass pendulum sweeps back slightly higher for jump/duck rhythm
                ctx.SpawnBullet(_zhouReturnBoomerangX, _zhouReturnBoomerangY - 18f, -_zhouReturnBoomerangDir * 390f, 0f, BulletOwner.Enemy, 10f);
            }
        }

        private void ZhouUpdateAction(EnemyUpdateContext ctx, float cx, float cy, bool phase2)
        {
            if (_zhouAction == ZhouAction.SlamWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouSlamWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                ZhouFireSlam(ctx, cx, cy, phase2);
                return;
            }

            if (_zhouAction == ZhouAction.SweepWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouSweepWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                ZhouFireSweep(ctx, cx, cy, phase2);
                return;
            }

            if (_zhouAction == ZhouAction.InterceptWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouInterceptWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                _zhouAction = ZhouAction.InterceptLunge;
                _zhouMoveTicks = 0;
                State = EnemyState.Lunge;
                Telegraph = 0f;
                return;
            }

            if (_zhouAction == ZhouAction.InterceptLunge)
            {
                State = EnemyState.Lunge;
                Telegraph = 0f;
                _zhouMoveTicks++;
                bool blocked = ZhouStepHorizontal(ctx, Facing, ZhouInterceptSpeed);
                if (blocked || _zhouMoveTicks >= ZhouInterceptLungeTicks)
                {
                    float impactCx = X + W * 0.5f;
                    float impactCy = Y + H * 0.5f;
                    ZhouFireInterceptImpact(ctx, impactCx, impactCy, phase2);
                }
                return;
            }

            if (_zhouAction == ZhouAction.HighWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouHighWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                _zhouAction = ZhouAction.HighLunge;
                _zhouMoveTicks = 0;
                State = EnemyState.Lunge;
                Telegraph = 0f;
                return;
            }

            if (_zhouAction == ZhouAction.HighLunge)
            {
                State = EnemyState.Lunge;
                Telegraph = 0f;
                _zhouMoveTicks++;
                float curCx = X + W * 0.5f;
                float remainingToTarget = (_zhouHighTargetX - curCx) * Facing;
                bool blocked = false;
                if (remainingToTarget > ZhouHighStopOffsetX)
                {
                    blocked = ZhouStepHorizontal(ctx, Facing, ZhouHighLungeSpeed);
                }
                else
                {
                    ZhouApplyIdlePhysics(ctx);
                }
                if (blocked || remainingToTarget <= ZhouHighStopOffsetX || _zhouMoveTicks >= ZhouHighLungeTicks)
                {
                    float impactCx = X + W * 0.5f;
                    float impactCy = Y + H * 0.5f;
                    ZhouFireHighImpact(ctx, impactCx, impactCy, phase2);
                }
                return;
            }

            if (_zhouAction == ZhouAction.CycloneWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouCycloneWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                _zhouAction = ZhouAction.CycloneDash;
                _zhouMoveTicks = 0;
                State = EnemyState.Lunge;
                Telegraph = 0f;
                return;
            }

            if (_zhouAction == ZhouAction.CycloneDash)
            {
                State = EnemyState.Lunge;
                Telegraph = 0f;
                _zhouMoveTicks++;
                bool blocked = ZhouStepHorizontal(ctx, Facing, ZhouCycloneDashSpeed);
                // Throw spinning bronze bell shards every 9 ticks during the cyclone dash
                if (_zhouMoveTicks % 9 == 0 && ctx.SpawnBullet != null)
                {
                    float shardCx = X + W * 0.5f;
                    float shardCy = Y + H * 0.38f;
                    ctx.SpawnBullet(shardCx, shardCy, Facing * 260f, -155f, BulletOwner.Enemy, 6f);
                    ctx.SpawnBullet(shardCx, shardCy, -Facing * 170f, -205f, BulletOwner.Enemy, 6f);
                }
                if (blocked || _zhouMoveTicks >= ZhouCycloneDashTicks)
                {
                    float impactCx = X + W * 0.5f;
                    float impactCy = Y + H * 0.5f;
                    ZhouFireCycloneImpact(ctx, impactCx, impactCy, phase2);
                }
                return;
            }

            if (_zhouAction == ZhouAction.MeteorWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouMeteorWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                _zhouAction = ZhouAction.MeteorLeap;
                _zhouMoveTicks = 0;
                State = EnemyState.Lunge;
                Telegraph = 1f;
                return;
            }

            if (_zhouAction == ZhouAction.MeteorLeap)
            {
                State = EnemyState.Lunge;
                _zhouMoveTicks++;
                float t = Math.Min(1f, _zhouMoveTicks / (float)ZhouMeteorLeapTicks);
                float targetLeft = _zhouMeteorTargetX - W * 0.5f;
                if (ctx.Level != null)
                {
                    float minX = GameConstants.TileSize * 2f;
                    float maxX = (ctx.Level.Width - 2) * GameConstants.TileSize - W;
                    targetLeft = Math.Max(minX, Math.Min(maxX, targetLeft));
                }
                X = _zhouMeteorStartX + (targetLeft - _zhouMeteorStartX) * t;
                // Smooth parabolic vault up to apex
                float arc = (float)Math.Sin(t * Math.PI * 0.5);
                Y = Math.Max(GameConstants.TileSize * 1.5f, _zhouMeteorGroundY - ZhouMeteorApexHeight * arc);
                Vx = 0f;
                Vy = 0f;
                Telegraph = 1f;
                if (_zhouMoveTicks >= ZhouMeteorLeapTicks)
                {
                    _zhouAction = ZhouAction.MeteorCrash;
                    _zhouMoveTicks = 0;
                }
                return;
            }

            if (_zhouAction == ZhouAction.MeteorCrash)
            {
                State = EnemyState.Lunge;
                _zhouMoveTicks++;
                float t = Math.Min(1f, _zhouMoveTicks / (float)ZhouMeteorCrashTicks);
                float apexY = Math.Max(GameConstants.TileSize * 1.5f, _zhouMeteorGroundY - ZhouMeteorApexHeight);
                Y = apexY + (_zhouMeteorGroundY - apexY) * (t * t);
                Vx = 0f;
                Vy = 0f;
                Telegraph = 0f;
                if (_zhouMoveTicks >= ZhouMeteorCrashTicks)
                {
                    Y = _zhouMeteorGroundY;
                    if (ctx.Level != null) ApplyGroundPhysics(ctx);
                    float impactCx = X + W * 0.5f;
                    float impactCy = Y + H * 0.5f;
                    ZhouFireMeteorImpact(ctx, impactCx, impactCy);
                }
                return;
            }

            if (_zhouAction == ZhouAction.BoomerangWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouBoomerangWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                _zhouAction = ZhouAction.BoomerangThrow;
                _zhouMoveTicks = 0;
                State = EnemyState.Lunge;
                Telegraph = 0f;
                if (ctx.SpawnBullet != null)
                {
                    ctx.SpawnBullet(cx + Facing * 20f, cy - 2f, Facing * ZhouBoomerangSpeed, 0f, BulletOwner.Enemy, 10f);
                    ctx.SpawnBullet(cx + Facing * 20f, cy - 12f, Facing * (ZhouBoomerangSpeed * 0.78f), -55f, BulletOwner.Enemy, 7f);
                    // Queue return pendulum sweeping back from far reach
                    _zhouReturnBoomerangTicks = ZhouBoomerangReturnDelayTicks;
                    float farX = cx + Facing * 280f;
                    if (ctx.Level != null) farX = Math.Max(64f, Math.Min((ctx.Level.Width - 2) * GameConstants.TileSize, farX));
                    _zhouReturnBoomerangX = farX;
                    _zhouReturnBoomerangY = cy;
                    _zhouReturnBoomerangDir = Facing;
                }
                if (ctx.Events != null)
                    ctx.Events.Add(new GameEvent { Type = GameEventType.HammerSlam, Id = "boomerang", X = cx + Facing * 28f, Y = cy });
                return;
            }

            if (_zhouAction == ZhouAction.BoomerangThrow)
            {
                State = EnemyState.Lunge;
                _zhouMoveTicks++;
                ZhouApplyIdlePhysics(ctx);
                if (_zhouMoveTicks >= ZhouBoomerangThrowTicks)
                {
                    _zhouRecoveryPose = _zhouAction;
                    _zhouAction = ZhouAction.None;
                    _zhouMoveTicks = 0;
                    State = EnemyState.Recover;
                    _zhouRecoverTicks = ZhouBoomerangRecoverTicks;
                    _cooldownTicks = phase2 ? ZhouCooldownP2 : ZhouCooldownP1;
                    _zhouBoomerangCooldownTicks = ZhouBoomerangCooldownTicks;
                    _knightBeat++;
                }
                return;
            }

            if (_zhouAction == ZhouAction.LanternWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouLanternWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                _zhouAction = ZhouAction.LanternRain;
                _zhouMoveTicks = 0;
                State = EnemyState.Lunge;
                Telegraph = 0f;
                return;
            }

            if (_zhouAction == ZhouAction.LanternRain)
            {
                State = EnemyState.Lunge;
                _zhouMoveTicks++;
                ZhouApplyIdlePhysics(ctx);
                // Drop 6 angled amber lantern embers from the ceiling in 2 rhythmic waves
                if ((_zhouMoveTicks == 1 || _zhouMoveTicks == 24) && ctx.SpawnBullet != null)
                {
                    int wave = _zhouMoveTicks == 1 ? 0 : 1;
                    float topY = GameConstants.TileSize * 2.0f;
                    for (int k = -1; k <= 1; k++)
                    {
                        float dropX = HomeX + (k * 165f) + (wave == 0 ? -55f : 55f);
                        if (ctx.Level != null) dropX = Math.Max(96f, Math.Min((ctx.Level.Width - 3) * GameConstants.TileSize, dropX));
                        float vx = (wave == 0 ? 55f : -55f) + k * 25f;
                        ctx.SpawnBullet(dropX, topY, vx, 310f, BulletOwner.Enemy, 8f);
                    }
                    if (ctx.Events != null)
                        ctx.Events.Add(new GameEvent { Type = GameEventType.HammerSlam, Id = "lantern", X = cx, Y = cy });
                }
                if (_zhouMoveTicks >= ZhouLanternRainTicks)
                {
                    _zhouRecoveryPose = _zhouAction;
                    _zhouAction = ZhouAction.None;
                    _zhouMoveTicks = 0;
                    State = EnemyState.Recover;
                    _zhouRecoverTicks = ZhouLanternRecoverTicks;
                    _cooldownTicks = phase2 ? ZhouCooldownP2 : ZhouCooldownP1;
                    _zhouLanternCooldownTicks = ZhouLanternCooldownTicks;
                    _knightBeat++;
                }
                return;
            }

            if (_zhouAction == ZhouAction.TremorWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouTremorWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                _zhouAction = ZhouAction.TremorSlam;
                _zhouMoveTicks = 0;
                _zhouTremorStep = 0;
                State = EnemyState.Lunge;
                Telegraph = 0f;
                return;
            }

            if (_zhouAction == ZhouAction.TremorSlam)
            {
                State = EnemyState.Lunge;
                _zhouMoveTicks++;
                ZhouApplyIdlePhysics(ctx);
                if (_zhouMoveTicks % ZhouTremorBeatTicks == 1 && _zhouTremorStep < 3)
                {
                    _zhouTremorStep++;
                    float spd = _zhouTremorStep == 1 ? 290f : _zhouTremorStep == 2 ? 360f : 420f;
                    float wy = cy + (_zhouTremorStep == 2 ? -8f : ZhouFastWaveOffsetY);
                    if (ctx.SpawnBullet != null)
                    {
                        ctx.SpawnBullet(cx, wy, -spd, 0f, BulletOwner.Enemy, 8f);
                        ctx.SpawnBullet(cx, wy, spd, 0f, BulletOwner.Enemy, 8f);
                        if (_zhouTremorStep == 3)
                        {
                            ctx.SpawnBullet(cx, cy - 6f, -210f, -190f, BulletOwner.Enemy, 6f);
                            ctx.SpawnBullet(cx, cy - 6f, 210f, -190f, BulletOwner.Enemy, 6f);
                        }
                    }
                    if (ctx.Events != null)
                        ctx.Events.Add(new GameEvent { Type = GameEventType.HammerSlam, Id = "tremor", X = cx, Y = cy });
                }
                if (_zhouMoveTicks >= ZhouTremorBeatTicks * 3 + 6)
                {
                    _zhouRecoveryPose = _zhouAction;
                    _zhouAction = ZhouAction.None;
                    _zhouMoveTicks = 0;
                    _zhouTremorStep = 0;
                    State = EnemyState.Recover;
                    _zhouRecoverTicks = ZhouTremorRecoverTicks;
                    _cooldownTicks = phase2 ? ZhouCooldownP2 : ZhouCooldownP1;
                    _zhouTremorCooldownTicks = ZhouTremorCooldownTicks;
                    _knightBeat++;
                }
                return;
            }

            if (_zhouAction == ZhouAction.BullWindup)
            {
                State = EnemyState.Charge;
                _zhouMoveTicks++;
                Telegraph = _zhouMoveTicks / (float)ZhouBullWindupTicks;
                ZhouApplyIdlePhysics(ctx);
                if (Telegraph < 1f) return;

                _zhouAction = ZhouAction.BullCharge;
                _zhouMoveTicks = 0;
                State = EnemyState.Lunge;
                Telegraph = 0f;
                return;
            }

            if (_zhouAction == ZhouAction.BullCharge)
            {
                State = EnemyState.Lunge;
                _zhouMoveTicks++;
                bool blocked = ZhouStepHorizontal(ctx, Facing, ZhouBullChargeSpeed);
                // Leave vertical steam-ember mines behind during the bull charge
                if (_zhouMoveTicks % 10 == 0 && ctx.SpawnBullet != null)
                {
                    float trailX = X + W * 0.5f - Facing * 18f;
                    float trailY = Y + H - 8f;
                    ctx.SpawnBullet(trailX, trailY, 0f, -240f, BulletOwner.Enemy, 7f);
                }
                if (blocked || _zhouMoveTicks >= ZhouBullChargeTicks)
                {
                    _zhouRecoveryPose = _zhouAction;
                    _zhouAction = ZhouAction.None;
                    _zhouMoveTicks = 0;
                    State = EnemyState.Recover;
                    _zhouRecoverTicks = ZhouBullRecoverTicks;
                    _cooldownTicks = ZhouCooldownP2;
                    _zhouBullCooldownTicks = ZhouBullCooldownTicks;
                    _knightBeat++;
                    Vx = 0f;
                    if (ctx.Events != null)
                        ctx.Events.Add(new GameEvent { Type = GameEventType.HammerSlam, Id = "bull", X = X + W * 0.5f + Facing * 24f, Y = Y + H * 0.5f });
                    if (ctx.SpawnBullet != null)
                    {
                        ctx.SpawnBullet(X + W * 0.5f, Y + H * 0.5f + ZhouFastWaveOffsetY, Facing * ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, 9f);
                    }
                }
            }
        }

        private void ZhouFireCycloneImpact(EnemyUpdateContext ctx, float cx, float cy, bool phase2)
        {
            _zhouRecoveryPose = _zhouAction;
            _zhouAction = ZhouAction.None;
            _zhouMoveTicks = 0;
            Telegraph = 0f;
            State = EnemyState.Recover;
            _zhouRecoverTicks = phase2 ? ZhouCycloneRecoverTicksP2 : ZhouCycloneRecoverTicksP1;
            _cooldownTicks = phase2 ? ZhouCooldownP2 : ZhouCooldownP1;
            _zhouCycloneCooldownTicks = phase2 ? ZhouCycloneCooldownTicksP2 : ZhouCycloneCooldownTicksP1;
            _knightBeat++;
            Vx = 0f;

            if (ctx.Events != null)
            {
                ctx.Events.Add(new GameEvent
                {
                    Type = GameEventType.HammerSlam,
                    Id = "cyclone",
                    X = cx + Facing * 28f,
                    Y = cy,
                });
            }

            if (ctx.SpawnBullet != null)
            {
                float fastY = cy + ZhouFastWaveOffsetY;
                ctx.SpawnBullet(cx, fastY, -ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, ZhouFastWaveRadius);
                ctx.SpawnBullet(cx, fastY, ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, ZhouFastWaveRadius);
            }
        }

        private void ZhouFireMeteorImpact(EnemyUpdateContext ctx, float cx, float cy)
        {
            _zhouRecoveryPose = _zhouAction;
            _zhouAction = ZhouAction.None;
            _zhouMoveTicks = 0;
            Telegraph = 0f;
            State = EnemyState.Recover;
            _zhouRecoverTicks = ZhouMeteorRecoverTicks;
            _cooldownTicks = ZhouCooldownP2;
            _zhouMeteorCooldownTicks = ZhouMeteorCooldownTicks;
            _knightBeat++;
            Vx = 0f;

            if (ctx.Events != null)
            {
                ctx.Events.Add(new GameEvent
                {
                    Type = GameEventType.HammerSlam,
                    Id = "meteor",
                    X = cx,
                    Y = cy,
                });
            }

            if (ctx.SpawnBullet != null)
            {
                float fastY = cy + ZhouFastWaveOffsetY;
                // Dual fast ground shockwaves
                ctx.SpawnBullet(cx, fastY, -ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, ZhouFastWaveRadius);
                ctx.SpawnBullet(cx, fastY, ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, ZhouFastWaveRadius);
                // Diagonal upward golden bell-spark burst
                ctx.SpawnBullet(cx, cy - 8f, -265f, -175f, BulletOwner.Enemy, 7f);
                ctx.SpawnBullet(cx, cy - 8f, 265f, -175f, BulletOwner.Enemy, 7f);
            }

            _zhouPendingSlowWaveTicks = ZhouPhase2SlowWaveDelayTicks;
            _zhouPendingSlowWaveX = cx;
            _zhouPendingSlowWaveY = cy;
        }

        private void ZhouFireSlam(EnemyUpdateContext ctx, float cx, float cy, bool phase2)
        {
            _zhouRecoveryPose = _zhouAction;
            _zhouAction = ZhouAction.None;
            _zhouMoveTicks = 0;
            Telegraph = 0f;
            State = EnemyState.Recover;
            _zhouRecoverTicks = phase2 ? ZhouSlamRecoverTicksP2 : ZhouSlamRecoverTicksP1;
            _cooldownTicks = phase2 ? ZhouCooldownP2 : ZhouCooldownP1;

            HammerImpact(ctx);
            _knightBeat++;

            if (ctx.SpawnBullet != null)
            {
                float fastY = cy + ZhouFastWaveOffsetY;
                ctx.SpawnBullet(cx, fastY, -ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, ZhouFastWaveRadius);
                ctx.SpawnBullet(cx, fastY, ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, ZhouFastWaveRadius);
            }

            if (phase2)
            {
                _zhouPendingSlowWaveTicks = ZhouPhase2SlowWaveDelayTicks;
                _zhouPendingSlowWaveX = cx;
                _zhouPendingSlowWaveY = cy;
            }
        }

        private void ZhouFireSweep(EnemyUpdateContext ctx, float cx, float cy, bool phase2)
        {
            _zhouRecoveryPose = _zhouAction;
            _zhouAction = ZhouAction.None;
            _zhouMoveTicks = 0;
            Telegraph = 0f;
            State = EnemyState.Recover;
            _zhouRecoverTicks = phase2 ? ZhouSweepRecoverTicksP2 : ZhouSweepRecoverTicksP1;
            _cooldownTicks = phase2 ? ZhouCooldownP2 : ZhouCooldownP1;

            HammerImpact(ctx);
        }

        private void ZhouFireInterceptImpact(EnemyUpdateContext ctx, float cx, float cy, bool phase2)
        {
            _zhouRecoveryPose = _zhouAction;
            _zhouAction = ZhouAction.None;
            _zhouMoveTicks = 0;
            Telegraph = 0f;
            State = EnemyState.Recover;
            _zhouRecoverTicks = phase2 ? ZhouInterceptRecoverTicksP2 : ZhouInterceptRecoverTicksP1;
            _cooldownTicks = phase2 ? ZhouCooldownP2 : ZhouCooldownP1;
            _zhouInterceptCooldownTicks = ZhouInterceptCooldownTicks;
            _zhouMustReturnHome = true;
            _zhouPlayerRetreatTicks = 0;
            Vx = 0f;

            if (ctx.Events != null)
            {
                ctx.Events.Add(new GameEvent
                {
                    Type = GameEventType.HammerSlam,
                    Id = "intercept",
                    X = cx + Facing * 24f,
                    Y = cy,
                });
            }

            if (ctx.SpawnBullet != null)
            {
                float fastY = cy + ZhouFastWaveOffsetY;
                ctx.SpawnBullet(cx, fastY, -ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, ZhouFastWaveRadius);
                ctx.SpawnBullet(cx, fastY, ZhouFastWaveSpeed, 0f, BulletOwner.Enemy, ZhouFastWaveRadius);
            }
        }

        private void ZhouFireHighImpact(EnemyUpdateContext ctx, float cx, float cy, bool phase2)
        {
            _zhouRecoveryPose = _zhouAction;
            _zhouAction = ZhouAction.None;
            _zhouMoveTicks = 0;
            Telegraph = 0f;
            State = EnemyState.Recover;
            _zhouRecoverTicks = phase2 ? ZhouHighRecoverTicksP2 : ZhouHighRecoverTicksP1;
            _cooldownTicks = phase2 ? ZhouCooldownP2 : ZhouCooldownP1;
            _zhouHighCooldownTicks = phase2 ? ZhouHighCooldownTicksP2 : ZhouHighCooldownTicksP1;
            _zhouHighDwellTicks = 0;
            _zhouMustReturnHome = true;
            Vx = 0f;

            // Clamp rising hammer apex to actual polearm reach along the locked direction
            float targetDelta = (_zhouHighTargetX - cx) * Facing;
            float reach = Math.Max(0f, Math.Min(ZhouHighHammerReach, targetDelta));
            float hammerX = cx + Facing * reach;
            float hammerY = _zhouHighTargetY;
            float waveY = hammerY + ZhouHighWaveOffsetY;

            // Never hit through solid walls or closed gates
            if (!ZhouHasLineOfSight(ctx, cx, cy, hammerX, waveY))
            {
                return;
            }

            if (ctx.Events != null)
            {
                ctx.Events.Add(new GameEvent
                {
                    Type = GameEventType.HammerSlam,
                    Id = "high",
                    X = hammerX,
                    Y = hammerY,
                });
            }

            if (ctx.SpawnBullet != null)
            {
                float waveOriginX = cx + Facing * Math.Min(36f, reach);
                ctx.SpawnBullet(
                    waveOriginX,
                    waveY,
                    Facing * ZhouHighWaveSpeed,
                    0f,
                    BulletOwner.Enemy,
                    ZhouHighWaveRadius);
            }
        }

        private void ZhouTrackHighPlatformDwell(EnemyUpdateContext ctx, float px, float absDx, float dy)
        {
            if (!ctx.PlayerAlive)
            {
                _zhouHighDwellTicks = 0;
                return;
            }

            bool inDuelZone = absDx <= ZhouHighMaxRange && Math.Abs(px - HomeX) <= ZhouHighDuelZoneRadius;
            if (!inDuelZone || dy >= ZhouHighResetDy || dy < ZhouHighMinDy)
            {
                _zhouHighDwellTicks = 0;
                return;
            }

            if (dy <= ZhouHighMaxDy)
            {
                int weight = ZhouIsPlayerSupported(ctx) ? 2 : 1;
                _zhouHighDwellTicks = Math.Min(ZhouHighDwellMax, _zhouHighDwellTicks + weight);
            }
        }

        private bool ZhouShouldStartHighIntercept(
            EnemyUpdateContext ctx,
            float cx,
            float cy,
            float px,
            float py,
            float absDx,
            float dy)
        {
            if (_zhouHighCooldownTicks > 0) return false;
            if (_zhouHighDwellTicks < ZhouHighDwellThreshold) return false;
            if (dy < ZhouHighMinDy || dy > ZhouHighMaxDy) return false;
            if (absDx > ZhouHighMaxRange || Math.Abs(px - HomeX) > ZhouHighDuelZoneRadius) return false;
            return ZhouHasLineOfSight(ctx, cx, cy, px, py);
        }

        private static bool ZhouIsPlayerSupported(EnemyUpdateContext ctx)
        {
            if (ctx.Level == null) return true;
            const float tileSize = GameConstants.TileSize;
            float footY = ctx.PlayerRect.Y + ctx.PlayerRect.H + 4f;
            int ty = (int)Math.Floor((double)footY / tileSize);
            int leftTx = (int)Math.Floor((double)(ctx.PlayerRect.X + 2f) / tileSize);
            int rightTx = (int)Math.Floor((double)(ctx.PlayerRect.X + ctx.PlayerRect.W - 2f) / tileSize);
            for (int tx = leftTx; tx <= rightTx; tx++)
            {
                if (IsSupportTile(Physics2D.GetTile(ctx.Level, tx, ty)))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ZhouHasLineOfSight(EnemyUpdateContext ctx, float fromX, float fromY, float toX, float toY)
        {
            if (ctx.Level == null) return true;
            var solids = ctx.ExtraSolids ?? Array.Empty<SolidRect>();
            RaycastHit hit = Physics2D.RaycastWorld(ctx.Level, solids, fromX, fromY, toX, toY);
            return !hit.Hit;
        }

        private void ZhouTrackPlayerRetreat(float absDx, bool playerAlive)
        {
            if (!playerAlive)
            {
                _zhouHasPrevDx = false;
                _zhouPlayerRetreatTicks = Math.Max(0, _zhouPlayerRetreatTicks - 2);
                return;
            }

            if (!_zhouHasPrevDx)
            {
                _zhouPrevAbsDx = absDx;
                _zhouHasPrevDx = true;
                return;
            }

            bool movingAway = absDx > _zhouPrevAbsDx + 0.1f;
            bool movingCloser = absDx < _zhouPrevAbsDx - 0.1f;
            _zhouPrevAbsDx = absDx;

            if (movingAway && absDx > ZhouSlamRange * 0.85f && absDx <= ZhouInterceptMaxRange)
            {
                _zhouPlayerRetreatTicks = Math.Min(ZhouRetreatTriggerTicks + 12, _zhouPlayerRetreatTicks + 1);
            }
            else if (movingCloser || absDx <= ZhouSlamRange)
            {
                _zhouPlayerRetreatTicks = 0;
            }
            else if (_zhouPlayerRetreatTicks > 0)
            {
                _zhouPlayerRetreatTicks = Math.Max(0, _zhouPlayerRetreatTicks - 1);
            }
        }

        private void ZhouSealGuardLine(EnemyUpdateContext ctx, float cx, float dx, float absDx, bool phase2)
        {
            Telegraph = 0f;
            float targetRange = Sweeping ? ZhouSweepRange : ZhouSlamRange;
            if (absDx <= targetRange || _zhouCornerPauseTicks > 0)
            {
                State = EnemyState.Idle;
                ZhouApplyIdlePhysics(ctx);
                return;
            }

            float leash = phase2 ? Math.Max(ZhouPhase1GuardLeash, PatrolRangePx) : Math.Min(ZhouPhase1GuardLeash, Math.Max(32f, PatrolRangePx));
            int stepDir = dx > 0f ? 1 : -1;
            float nextDistFromHome = Math.Abs((cx + stepDir * ZhouMarchSpeed * GameConstants.FixedDtF) - HomeX);
            if (nextDistFromHome > leash)
            {
                State = EnemyState.Idle;
                ZhouApplyIdlePhysics(ctx);
                return;
            }

            State = EnemyState.Patrol;
            bool blocked = ZhouStepHorizontal(ctx, stepDir, ZhouMarchSpeed);
            if (blocked)
            {
                _zhouCornerPauseTicks = ZhouCornerPauseTicks;
                _zhouMustReturnHome = true;
                State = EnemyState.Idle;
            }
        }

        private void ZhouReturnTowardHome(EnemyUpdateContext ctx, float cx, bool phase2, bool playerAlive)
        {
            Telegraph = 0f;
            float homeDx = HomeX - cx;
            if (Math.Abs(homeDx) <= ZhouHomeSnapTolerance)
            {
                _zhouMustReturnHome = false;
                State = EnemyState.Idle;
                ZhouApplyIdlePhysics(ctx);
                return;
            }

            int dir = homeDx > 0f ? 1 : -1;
            Facing = dir;
            State = EnemyState.Patrol;
            bool blocked = ZhouStepHorizontal(ctx, dir, ZhouReturnSpeed);
            if (blocked)
            {
                // Cannot reach home due to wall or ledge edge; disengage cleanly instead of looping
                _zhouMustReturnHome = false;
                _zhouCornerPauseTicks = ZhouCornerPauseTicks;
                State = EnemyState.Idle;
            }
        }

        private bool ZhouStepHorizontal(EnemyUpdateContext ctx, int dir, float speed)
        {
            if (dir == 0)
            {
                ZhouApplyIdlePhysics(ctx);
                return false;
            }

            if (ctx.Level == null)
            {
                Vx = dir * speed;
                X += Vx * GameConstants.FixedDtF;
                return false;
            }

            if (!HasFloorAhead(ctx.Level, dir))
            {
                Vx = 0f;
                ApplyGroundPhysics(ctx);
                return true;
            }

            Vx = dir * speed;
            bool hitWall = ApplyGroundPhysics(ctx);
            if (hitWall)
            {
                Vx = 0f;
                return true;
            }
            return false;
        }

        private void ZhouApplyIdlePhysics(EnemyUpdateContext ctx)
        {
            Vx *= 0.8f;
            if (Math.Abs(Vx) < 1f) Vx = 0f;
            if (ctx.Level != null)
            {
                ApplyGroundPhysics(ctx);
            }
        }
    }
}
