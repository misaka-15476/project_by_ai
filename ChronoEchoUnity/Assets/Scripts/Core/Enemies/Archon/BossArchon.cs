#nullable enable
using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    public enum BossState
    {
        Intro = 0,
        Idle = 1,
        TelegraphLance = 2,
        LanceLunge = 3,
        TelegraphVolley = 4,
        VolleyFire = 5,
        Stagger = 6,
        Dead = 7,
    }

    public readonly struct BossDamageResult
    {
        public readonly int Dealt;
        public readonly bool Blocked;
        public readonly bool ShieldBroken;
        public readonly bool Staggered;
        public readonly bool PhaseChanged;
        public readonly bool Killed;
        public readonly int KnockbackDir;

        public BossDamageResult(
            int dealt,
            bool blocked,
            bool shieldBroken,
            bool staggered,
            bool phaseChanged,
            bool killed,
            int knockbackDir)
        {
            Dealt = dealt;
            Blocked = blocked;
            ShieldBroken = shieldBroken;
            Staggered = staggered;
            PhaseChanged = phaseChanged;
            Killed = killed;
            KnockbackDir = knockbackDir;
        }
    }

    public struct BossUpdateContext
    {
        public LevelData Level;
        public IReadOnlyList<SolidRect> ExtraSolids;
        public RectF PlayerRect;
        public bool PlayerAlive;
        public List<GameEvent> Events;
        public SpawnBulletCallback SpawnBullet;
    }

    /// <summary>
    /// Deterministic Boss ARCHON-0 (48x64, 24 HP, Phase 1/2, lance lunge + parry, fan volley, Phase 2 Aegis &amp; stagger).
    /// Exact C# port of TypeScript src/game/boss.ts.
    /// </summary>
    public sealed class BossArchon
    {
        private const float BossW = 48f;
        private const float BossH = 64f;
        private const int BossMaxHp = 24;
        private const int BossPhase2Hp = 12;

        private const float Gravity = 1050f;
        private const float MaxFallSpeed = 560f;

        // Timing constants (120Hz fixed ticks)
        private const int IntroTicks = 60; // 0.50s
        private const int IdleTicksP1 = 54; // 0.45s
        private const int IdleTicksP2 = 38; // ~0.32s

        private const int LanceTelegraphP1 = 66; // 0.55s
        private const int LanceTelegraphP2 = 52; // ~0.43s
        private const int LanceLungeTicksP1 = 48; // 0.40s
        private const int LanceLungeTicksP2 = 44; // ~0.37s
        private const float LanceSpeedP1 = 540f;
        private const float LanceSpeedP2 = 640f;

        private const int VolleyTelegraphP1 = 54; // 0.45s
        private const int VolleyTelegraphP2 = 46; // ~0.38s
        private const int VolleyFireTicks = 28; // recovery pause after firing
        private const float VolleySpeedP1 = 310f;
        private const float VolleySpeedP2 = 350f;

        private const int StaggerTicksMax = 264; // 2.2s
        private const int HitFlashMaxTicks = 12;
        private const int InvulnTicksNormal = 8;
        private const int ParryHitsToStagger = 2;

        private const float PiF = (float)Math.PI;
        private const float DegToRad = (float)(Math.PI / 180.0);

        private static readonly float[] VolleyAnglesP1 = new float[]
        {
            -14f * DegToRad,
            0f,
            14f * DegToRad,
        };

        private static readonly float[] VolleyAnglesP2 = new float[]
        {
            -24f * DegToRad,
            -12f * DegToRad,
            0f,
            12f * DegToRad,
            24f * DegToRad,
        };

        public readonly string Id;
        public readonly string Name = "ARCHON-0 // 墨骸执行者";
        public readonly float W = BossW;
        public readonly float H = BossH;
        public readonly int MaxHp = BossMaxHp;
        public readonly float ArenaLeftPx;
        public readonly float ArenaRightPx;

        public bool Active = true;
        public bool Alive = true;
        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public int Facing = -1;
        public int Hp = BossMaxHp;
        public int Phase = 1;
        public bool Enhanced;
        public BossState State = BossState.Intro;
        public float Telegraph;
        public bool ShieldActive;
        public int StaggerTicks;
        public int HitFlashTicks;
        public int InvulnTicks;
        public float LanceAngle = PiF;

        private int _stateTicks;
        private int _patternIndex;
        private int _aegisParryHits;
        private bool _volleyFired;
        private float _aimAngle = PiF;

        public BossArchon(BossDef def)
        {
            const float tileSize = GameConstants.TileSize;
            Id = def.Id;
            ArenaLeftPx = def.ArenaLeftTx * tileSize;
            ArenaRightPx = (def.ArenaRightTx + 1) * tileSize;
            X = def.Tx * tileSize + (tileSize - W) * 0.5f;
            Y = (def.Ty + 1) * tileSize - H;
            ClampToArena();
            PrevX = X;
            PrevY = Y;
        }

        public RectF GetRect()
        {
            return new RectF(X, Y, W, H);
        }

        public Vec2 GetCenter()
        {
            return new Vec2(X + W * 0.5f, Y + H * 0.5f);
        }

        public bool IsLanceLunging()
        {
            return Alive && State == BossState.LanceLunge;
        }

        public bool IsHazardousContact()
        {
            if (!Alive || State == BossState.Intro || State == BossState.Stagger || State == BossState.Dead)
            {
                return false;
            }
            return State == BossState.LanceLunge;
        }

        public void Update(BossUpdateContext ctx)
        {
            PrevX = X;
            PrevY = Y;

            if (HitFlashTicks > 0)
            {
                HitFlashTicks--;
            }
            if (InvulnTicks > 0)
            {
                InvulnTicks--;
            }

            if (!Alive)
            {
                State = BossState.Dead;
                Active = false;
                Vx = 0f;
                Vy = 0f;
                Telegraph = 0f;
                return;
            }

            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;
            float dx = px - cx;
            float dy = py - cy;

            if (State == BossState.Intro)
            {
                Vx = 0f;
                Telegraph = 0f;
                if (Math.Abs(dx) > 4f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }
                LanceAngle = Facing == 1 ? 0f : PiF;
                _stateTicks++;
                ApplyPhysics(ctx);
                if (_stateTicks >= IntroTicks)
                {
                    State = BossState.Idle;
                    _stateTicks = 0;
                }
                return;
            }

            if (State == BossState.Stagger)
            {
                Vx *= 0.84f;
                if (Math.Abs(Vx) < 2f)
                {
                    Vx = 0f;
                }
                Telegraph = 0f;
                ShieldActive = false;
                StaggerTicks = Math.Max(0, StaggerTicks - 1);
                LanceAngle = Facing == 1 ? 0.55f : PiF - 0.55f;
                ApplyPhysics(ctx);

                if (StaggerTicks <= 0)
                {
                    _aegisParryHits = 0;
                    ShieldActive = Phase == 2;
                    State = BossState.Idle;
                    _stateTicks = 0;
                }
                return;
            }

            if (State == BossState.Idle)
            {
                Vx *= 0.82f;
                if (Math.Abs(Vx) < 2f)
                {
                    Vx = 0f;
                }
                Telegraph = 0f;
                if ((!Enhanced || _stateTicks >= 0) && ctx.PlayerAlive && Math.Abs(dx) > 6f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }
                LanceAngle = Facing == 1 ? 0f : PiF;
                _stateTicks++;
                ApplyPhysics(ctx);

                int idleDuration = Phase == 1 ? IdleTicksP1 : IdleTicksP2;
                if (_stateTicks >= idleDuration && ctx.PlayerAlive)
                {
                    bool doLance = (_patternIndex % 2) == 0;
                    _patternIndex++;
                    _stateTicks = 0;
                    _volleyFired = false;
                    State = doLance ? BossState.TelegraphLance : BossState.TelegraphVolley;
                }
                return;
            }

            if (State == BossState.TelegraphLance)
            {
                Vx = 0f;
                _stateTicks++;
                int duration = Phase == 1 ? LanceTelegraphP1 : LanceTelegraphP2;
                Telegraph = Math.Min(1f, (float)_stateTicks / duration);

                // Track player in first 65% of telegraph, then lock direction
                if (ctx.PlayerAlive && _stateTicks <= (int)Math.Floor(duration * 0.65) && Math.Abs(dx) > 4f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }
                LanceAngle = Facing == 1 ? 0f : PiF;
                ApplyPhysics(ctx);

                if (_stateTicks >= duration)
                {
                    State = BossState.LanceLunge;
                    _stateTicks = 0;
                    Telegraph = 1f;
                    Vx = Facing * (Phase == 1 ? LanceSpeedP1 : LanceSpeedP2);
                }
                return;
            }

            if (State == BossState.LanceLunge)
            {
                _stateTicks++;
                Telegraph = 0f;
                float speed = Phase == 1 ? LanceSpeedP1 : LanceSpeedP2;
                int maxTicks = Phase == 1 ? LanceLungeTicksP1 : LanceLungeTicksP2;
                Vx = Facing * speed;
                LanceAngle = Facing == 1 ? 0f : PiF;

                bool hitWall = ApplyPhysics(ctx);
                bool hitArenaEdge =
                    (Facing == -1 && X <= ArenaLeftPx + 1f) ||
                    (Facing == 1 && X >= ArenaRightPx - W - 1f);

                if (hitWall || hitArenaEdge || _stateTicks >= maxTicks)
                {
                    Vx = 0f;
                    State = BossState.Idle;
                    _stateTicks = Enhanced ? -22 : 0;
                }
                return;
            }

            if (State == BossState.TelegraphVolley)
            {
                Vx *= 0.85f;
                if (Math.Abs(Vx) < 2f)
                {
                    Vx = 0f;
                }
                _stateTicks++;
                int duration = Phase == 1 ? VolleyTelegraphP1 : VolleyTelegraphP2;
                Telegraph = Math.Min(1f, (float)_stateTicks / duration);

                if (ctx.PlayerAlive)
                {
                    if (Math.Abs(dx) > 4f)
                    {
                        Facing = dx >= 0f ? 1 : -1;
                    }
                    _aimAngle = (float)Math.Atan2(dy, dx);
                    LanceAngle = _aimAngle;
                }

                ApplyPhysics(ctx);

                if (_stateTicks >= duration)
                {
                    State = BossState.VolleyFire;
                    _stateTicks = 0;
                    _volleyFired = false;
                }
                return;
            }

            // VolleyFire
            Vx = 0f;
            Telegraph = 0f;
            if (!_volleyFired)
            {
                FireVolley(ctx);
                _volleyFired = true;
            }
            _stateTicks++;
            ApplyPhysics(ctx);

            if (_stateTicks >= VolleyFireTicks)
            {
                State = BossState.Idle;
                _stateTicks = 0;
            }
        }

        /// <summary>
        /// Called when player or Echo parries ARCHON-0 mid-lance-lunge.
        /// </summary>
        public bool ParryLance(List<GameEvent> events)
        {
            if (!Alive || State != BossState.LanceLunge)
            {
                return false;
            }
            EnterStagger(events);
            Vx = -Facing * 160f;
            return true;
        }

        public BossDamageResult Damage(
            int amount,
            float fromX,
            bool isParriedBullet,
            List<GameEvent> events)
        {
            if (!Alive || amount <= 0)
            {
                return new BossDamageResult(0, false, false, false, false, false, 0);
            }

            if (!isParriedBullet && InvulnTicks > 0 && State != BossState.Stagger)
            {
                return new BossDamageResult(0, false, false, false, false, false, 0);
            }

            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            bool shieldBroken = false;
            bool staggered = false;

            bool attackerInFront =
                (Facing == 1 && fromX >= cx) || (Facing == -1 && fromX <= cx);

            if (ShieldActive)
            {
                if (!isParriedBullet && attackerInFront)
                {
                    // Blocked by frontal Phase 2 energy aegis
                    HitFlashTicks = Math.Max(HitFlashTicks, 5);
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.ShieldBlock,
                        X = cx + Facing * (W * 0.5f),
                        Y = cy,
                        Id = Id,
                    });
                    return new BossDamageResult(0, true, false, false, false, false, Facing);
                }

                if (!isParriedBullet && !attackerInFront)
                {
                    // Flanked from behind (Chrono-Echo pincer or agile dash-through) -> shatter Aegis + stagger!
                    ShieldActive = false;
                    shieldBroken = true;
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.ShieldBreak,
                        X = cx,
                        Y = cy,
                        Id = Id,
                    });
                    EnterStagger(events);
                    staggered = true;
                }
                else if (isParriedBullet)
                {
                    _aegisParryHits++;
                    if (_aegisParryHits >= ParryHitsToStagger)
                    {
                        ShieldActive = false;
                        shieldBroken = true;
                        events.Add(new GameEvent
                        {
                            Type = GameEventType.ShieldBreak,
                            X = cx,
                            Y = cy,
                            Id = Id,
                        });
                        EnterStagger(events);
                        staggered = true;
                    }
                }
            }
            else if (isParriedBullet && State != BossState.Stagger)
            {
                // Phase 1 (or unshielded) parried bolts build stagger pressure cleanly
                _aegisParryHits++;
                if (_aegisParryHits >= ParryHitsToStagger)
                {
                    EnterStagger(events);
                    staggered = true;
                }
            }

            int effectiveDamage = isParriedBullet ? Math.Max(2, amount) : amount;
            Hp = Math.Max(0, Hp - effectiveDamage);
            HitFlashTicks = HitFlashMaxTicks;
            InvulnTicks = State == BossState.Stagger ? 2 : (isParriedBullet ? 4 : InvulnTicksNormal);

            events.Add(new GameEvent
            {
                Type = GameEventType.EnemyHit,
                X = cx,
                Y = cy,
                Id = Id,
                Intensity = (staggered || isParriedBullet) ? 1.5f : 1.0f,
            });

            if (Hp <= 0)
            {
                Alive = false;
                Active = false;
                State = BossState.Dead;
                ShieldActive = false;
                Telegraph = 0f;
                Vx = 0f;
                Vy = 0f;
                events.Add(new GameEvent
                {
                    Type = GameEventType.BossDie,
                    X = cx,
                    Y = cy,
                });
                return new BossDamageResult(effectiveDamage, false, shieldBroken, staggered, false, true, 0);
            }

            bool phaseChanged = false;
            if (Phase == 1 && Hp <= BossPhase2Hp)
            {
                Phase = 2;
                // Let the boss reacquire facing before a lingering melee hit can break the new shield.
                InvulnTicks = IdleTicksP2;
                ShieldActive = true;
                StaggerTicks = 0;
                _aegisParryHits = 0;
                State = BossState.Idle;
                _stateTicks = 0;
                _patternIndex = 0;
                Telegraph = 0f;
                Vx = 0f;
                phaseChanged = true;
                events.Add(new GameEvent
                {
                    Type = GameEventType.BossPhase2,
                    X = cx,
                    Y = cy,
                });
            }

            return new BossDamageResult(effectiveDamage, false, shieldBroken, staggered, phaseChanged, false, 0);
        }

        public void HashInto(Fnv1aHasher h)
        {
            h.String(Id)
                .Bool(Active)
                .Bool(Alive)
                .Float(X)
                .Float(Y)
                .Float(Vx)
                .Float(Vy)
                .Int(Facing)
                .Int(Hp)
                .Int(Phase)
                .String(StateToString(State))
                .Float(Telegraph)
                .Bool(ShieldActive)
                .Int(StaggerTicks)
                .Int(HitFlashTicks)
                .Int(InvulnTicks)
                .Float(LanceAngle)
                .Int(_stateTicks)
                .Int(_patternIndex)
                .Int(_aegisParryHits)
                .Bool(_volleyFired)
                .Float(_aimAngle);
        }

        public BossView ToView()
        {
            return new BossView
            {
                Active = Active,
                Id = Id,
                Name = Name,
                X = X,
                Y = Y,
                PrevX = PrevX,
                PrevY = PrevY,
                Vx = Vx,
                Vy = Vy,
                W = W,
                H = H,
                Facing = Facing,
                Hp = Hp,
                MaxHp = MaxHp,
                Phase = Phase,
                State = StateToString(State),
                Telegraph = Telegraph,
                ShieldActive = ShieldActive,
                StaggerTimer = StaggerTicks * GameConstants.FixedDtF,
                HitFlash = (float)HitFlashTicks / HitFlashMaxTicks,
                LanceAngle = LanceAngle,
                Alive = Alive,
            };
        }

        private void EnterStagger(List<GameEvent> events)
        {
            State = BossState.Stagger;
            _stateTicks = 0;
            StaggerTicks = StaggerTicksMax;
            ShieldActive = false;
            Telegraph = 0f;
            _aegisParryHits = 0;
            Vx = 0f;
            events.Add(new GameEvent
            {
                Type = GameEventType.BossStagger,
                X = X + W * 0.5f,
                Y = Y + H * 0.5f,
            });
        }

        private void FireVolley(BossUpdateContext ctx)
        {
            float cx = X + W * 0.5f + Facing * 18f;
            float cy = Y + H * 0.42f;
            float[] angles = Phase == 1 ? VolleyAnglesP1 : VolleyAnglesP2;
            float speed = Phase == 1 ? VolleySpeedP1 : VolleySpeedP2;

            for (int i = 0; i < angles.Length; i++)
            {
                float offset = angles[i];
                double angle = _aimAngle + offset;
                // Phase 2 criss-cross slight velocity stagger between outer/inner bolts
                float speedMul = (Phase == 2 && (i % 2) == 1) ? 0.92f : 1.0f;
                float vx = (float)(Math.Cos(angle) * speed * speedMul);
                float vy = (float)(Math.Sin(angle) * speed * speedMul);
                bool ring = Enhanced && i == angles.Length / 2;
                ctx.SpawnBullet(cx, cy, vx, vy, BulletOwner.Enemy, ring ? 9f : 6f);
                if (ring && Phase == 2)
                    ctx.SpawnBullet(cx, cy, vx * .6f, vy * .6f, BulletOwner.Enemy, 9f);
            }

            ctx.Events.Add(new GameEvent
            {
                Type = GameEventType.BulletFire,
                X = cx,
                Y = cy,
                Owner = BulletOwner.Enemy,
            });
        }

        private void ClampToArena()
        {
            float maxX = Math.Max(ArenaLeftPx, ArenaRightPx - W);
            if (X < ArenaLeftPx)
            {
                X = ArenaLeftPx;
            }
            else if (X > maxX)
            {
                X = maxX;
            }
        }

        private bool ApplyPhysics(BossUpdateContext ctx)
        {
            Vy = Math.Min(MaxFallSpeed, Vy + Gravity * GameConstants.FixedDtF);
            MoveResult res = Physics2D.MoveAndCollide(
                ctx.Level,
                ctx.ExtraSolids,
                new RectF(X, Y, W, H),
                Vx,
                Vy,
                GameConstants.FixedDtF,
                false);
            X = res.X;
            Y = res.Y;
            Vx = res.Vx;
            Vy = res.Vy;
            ClampToArena();
            return res.HitX;
        }

        private static string StateToString(BossState state)
        {
            switch (state)
            {
                case BossState.Intro: return "intro";
                case BossState.Idle: return "idle";
                case BossState.TelegraphLance: return "telegraph_lance";
                case BossState.LanceLunge: return "lance_lunge";
                case BossState.TelegraphVolley: return "telegraph_volley";
                case BossState.VolleyFire: return "volley_fire";
                case BossState.Stagger: return "stagger";
                case BossState.Dead: return "dead";
                default: return "idle";
            }
        }
    }
}
