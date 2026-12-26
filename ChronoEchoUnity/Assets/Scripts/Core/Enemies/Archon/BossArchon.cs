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
        TelegraphBlink = 8,
        BlinkStrike = 9,
        TelegraphOrbital = 10,
        OrbitalBarrage = 11,
        TelegraphSpiral = 12,
        SpiralNova = 13,
        TelegraphTriThrust = 14,
        TriThrust = 15,
        TelegraphSweep = 16,
        SweepBeam = 17,
        TelegraphMirage = 18,
        MirageConverge = 19,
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
    /// Deterministic Boss ARCHON-0 (48x64, 24 HP, Phase 1/2, two-phase decision table,
    /// corner recovery, lance lunge + parry, fan volley, 120-tick phase transition,
    /// Phase 2 Aegis &amp; stagger).
    /// </summary>
    public sealed class BossArchon
    {
        private enum BossMove
        {
            None = 0,
            Lance = 1,
            Volley = 2,
            Blink = 3,
            Orbital = 4,
            Spiral = 5,
            TriThrust = 6,
            Sweep = 7,
            Mirage = 8,
        }

        private enum IdleSubMode
        {
            Deciding = 0,
            CornerRetreat = 1,
            PhaseTransition = 2,
        }

        private const float BossW = 48f;
        private const float BossH = 64f;
        private const int BossMaxHp = 24;
        private int BossPhase2Hp => MaxHp / 2;

        private const float Gravity = 1050f;
        private const float MaxFallSpeed = 560f;

        // Timing constants (120Hz fixed ticks)
        private const int IntroTicks = 60; // 0.50s
        private const int PhaseTransitionTicks = 120; // 1.00s pause/telegraph, no stacked damage
        private const int IdleTicksP1 = 48; // 0.40s
        private const int IdleTicksP2 = 34; // ~0.28s

        private const int LanceTelegraphP1 = 62; // ~0.52s pull-back telegraph
        private const int LanceTelegraphP2 = 48; // 0.40s
        private const int LanceLungeTicksP1 = 48; // 0.40s
        private const int LanceLungeTicksP2 = 44; // ~0.37s
        private const int LanceRecoveryExtraEnhanced = 22; // extra punish window in chapter mode
        private const float LanceSpeedP1 = 540f;
        private const float LanceSpeedP2 = 640f;
        private const double LanceLockRatio = 0.65;

        private const int VolleyTelegraphP1 = 78; // 0.65s fan spread telegraph
        private const int VolleyTelegraphP2 = 60; // 0.50s
        private const int VolleyFireTicksP1 = 30; // 0.25s recovery after firing
        private const int VolleyFireTicksP2 = 24; // 0.20s recovery after firing
        private const float VolleySpeedP1 = 310f;
        private const float VolleySpeedP2 = 355f;
        private const double VolleyLockRatio = 0.70;

        // New Skill 1: Chrono Blink Cross-Slash (时序闪现十字斩)
        private const int BlinkTelegraphP1 = 52;
        private const int BlinkTelegraphP2 = 42;
        private const int BlinkStrikeTicksP1 = 30;
        private const int BlinkStrikeTicksP2 = 24;
        private const int BlinkCooldownP1 = 320;
        private const int BlinkCooldownP2 = 220;
        private const float BlinkStandoffPx = 112f;

        // New Skill 2: Sanctum Orbital Barrage (圣堂星轨光雨)
        private const int OrbitalTelegraphP1 = 68;
        private const int OrbitalTelegraphP2 = 56;
        private const int OrbitalWaveIntervalTicks = 10;
        private const int OrbitalColumnsP1 = 5;
        private const int OrbitalColumnsP2 = 7;
        private const int OrbitalCooldownP1 = 420;
        private const int OrbitalCooldownP2 = 380;
        private const float OrbitalDropSpeedP1 = 390f;
        private const float OrbitalDropSpeedP2 = 450f;

        // New Skill 3: Chrono Spiral Nova (时序螺旋星环)
        private const int SpiralTelegraphTicks = 50;
        private const int SpiralRingIntervalTicks = 16;
        private const int SpiralRingsCount = 3;
        private const float SpiralBoltSpeed = 295f;

        // New Skill 4: Phantom Triple-Thrust (极速三连影枪)
        private const int TriThrustTelegraphTicks = 44;
        private const int TriThrustSegmentTicks = 18;
        private const int TriThrustPauseTicks = 10;
        private const float TriThrustSpeed = 680f;

        // New Skill 5: Judgment Twin-Sweep (审判双扫光束)
        private const int SweepTelegraphTicks = 52;
        private const int SweepFireTicks = 45;
        private const float SweepBoltSpeed = 480f;

        // New Skill 6: Echo Mirage Convergence (时停回响分身阵)
        private const int MirageTelegraphTicks = 56;
        private const int MirageFireTicks = 34;
        private const float MirageBoltSpeed = 410f;

        // Corner recovery & spatial thresholds (px, 1 tile = 32px)
        private const float CornerMarginPx = 80f; // 2.5 tiles from arena edge triggers retreat
        private const float CornerSafePx = 128f; // 4.0 tiles clears corner recovery
        private const float EdgePinLanceThresholdPx = 28f; // avoid lunging straight into wall when pinned
        private const int CornerRetreatMaxTicks = 48; // 0.40s upper bound prevents corner loops
        private const float RetreatSpeedP1 = 190f;
        private const float RetreatSpeedP2 = 235f;

        private const float CloseRangePx = 176f; // 5.5 tiles
        private const float MidRangePx = 304f; // 9.5 tiles
        private const float HighAngleDyPx = 96f; // 3.0 tiles above boss center

        private const int StaggerTicksMax = 264; // 2.20s punish window
        private const int HitFlashMaxTicks = 12;
        private const int InvulnTicksNormal = 8;
        private const int ParryHitsToStagger = 2;

        private const float PiF = (float)Math.PI;
        private const float DegToRad = (float)(Math.PI / 180.0);
        private const float VolleyBiasAngleRad = 5f * DegToRad;

        private static readonly float[] VolleyAnglesP1 = new float[]
        {
            -14f * DegToRad,
            0f,
            14f * DegToRad,
        };

        private static readonly float[] VolleyAnglesP2 = new float[]
        {
            -28f * DegToRad,
            -14f * DegToRad,
            0f,
            14f * DegToRad,
            28f * DegToRad,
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

        public bool IsPhaseTransitioning
        {
            get { return _idleSubMode == IdleSubMode.PhaseTransition && _phaseTransitionTicks > 0; }
        }

        public bool IsCornerRetreating
        {
            get { return _idleSubMode == IdleSubMode.CornerRetreat; }
        }

        public int PhaseTransitionTicksRemaining
        {
            get { return _phaseTransitionTicks; }
        }

        public string LastMoveName
        {
            get { return MoveToString(_lastMove1); }
        }

        public string SecondLastMoveName
        {
            get { return MoveToString(_lastMove2); }
        }

        public float EdgeDistanceLeft
        {
            get { return _edgeDistLeft; }
        }

        public float EdgeDistanceRight
        {
            get { return _edgeDistRight; }
        }

        public float MinEdgeDistance
        {
            get { return Math.Min(_edgeDistLeft, _edgeDistRight); }
        }

        public bool IsDirectionLocked
        {
            get { return _lockedFacing; }
        }

        private int _stateTicks;
        private int _patternIndex;
        private int _aegisParryHits;
        private bool _volleyFired;
        private float _aimAngle = PiF;

        // Two-phase decision table & spatial awareness state (all hashed in HashInto)
        private BossMove _lastMove1 = BossMove.None;
        private BossMove _lastMove2 = BossMove.None;
        private IdleSubMode _idleSubMode = IdleSubMode.Deciding;
        private int _phaseTransitionTicks;
        private int _cornerRetreatTicks;
        private int _retreatDir;
        private bool _justRetreated;
        private bool _lockedFacing;
        private int _volleyCount;
        private float _edgeDistLeft;
        private float _edgeDistRight;
        private int _recoveryTicks;
        private int _blinkCooldownTicks;
        private int _orbitalCooldownTicks;
        private float _blinkTargetX;
        private bool _blinkStruck;
        private int _orbitalDir = 1;
        private int _orbitalFiredCount;
        private int _specialCycle;
        private int _skillStep;
        private float _sweepAngle;
        private float _mirageTargetX;
        private float _mirageTargetY;

        public BossArchon(BossDef def, bool pro = false)
        {
            if (pro) MaxHp = Hp = BossMaxHp * 20;
            const float tileSize = GameConstants.TileSize;
            Id = def.Id;
            ArenaLeftPx = def.ArenaLeftTx * tileSize;
            ArenaRightPx = (def.ArenaRightTx + 1) * tileSize;
            X = def.Tx * tileSize + (tileSize - W) * 0.5f;
            Y = (def.Ty + 1) * tileSize - H;
            ClampToArena();
            UpdateEdgeDistances();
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

        // The thrust is horizontal. A player above or below the shaft can pass it.
        public RectF LanceBlade()
        {
            float x = X + W/2;
            return new RectF(Facing > 0 ? x : x-82, Y+H/2-10, 82, 13);
        }

        public bool IsLanceLunging()
        {
            return Alive && (State == BossState.LanceLunge || State == BossState.TriThrust);
        }

        public bool IsHazardousContact()
        {
            if (!Alive || State == BossState.Intro || State == BossState.Stagger || State == BossState.Dead)
            {
                return false;
            }
            if (IsPhaseTransitioning)
            {
                return false;
            }
            return State == BossState.LanceLunge || State == BossState.TriThrust;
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
            if (_blinkCooldownTicks > 0)
            {
                _blinkCooldownTicks--;
            }
            if (_orbitalCooldownTicks > 0)
            {
                _orbitalCooldownTicks--;
            }

            // Priority 1: Dead
            if (!Alive)
            {
                State = BossState.Dead;
                Active = false;
                Vx = 0f;
                Vy = 0f;
                Telegraph = 0f;
                _phaseTransitionTicks = 0;
                _idleSubMode = IdleSubMode.Deciding;
                _lockedFacing = false;
                return;
            }

            UpdateEdgeDistances();

            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;
            float dx = px - cx;
            float dy = py - cy;

            // Priority 2: Controlled / Stagger
            if (State == BossState.Stagger)
            {
                Vx *= 0.84f;
                if (Math.Abs(Vx) < 2f)
                {
                    Vx = 0f;
                }
                Telegraph = 0f;
                ShieldActive = false;
                _lockedFacing = false;
                _idleSubMode = IdleSubMode.Deciding;
                StaggerTicks = Math.Max(0, StaggerTicks - 1);
                LanceAngle = Facing == 1 ? 0.55f : PiF - 0.55f;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                if (StaggerTicks <= 0)
                {
                    _aegisParryHits = 0;
                    ShieldActive = Phase == 2;
                    State = BossState.Idle;
                    _stateTicks = 0;
                    _recoveryTicks = 0;
                }
                return;
            }

            // Priority 3: Phase transition pause/telegraph (120 ticks, invulnerable, no stacked damage)
            if (_idleSubMode == IdleSubMode.PhaseTransition)
            {
                State = BossState.Idle;
                Vx = 0f;
                _lockedFacing = false;
                ShieldActive = true;
                if (ctx.PlayerAlive && Math.Abs(dx) > 6f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }
                LanceAngle = Facing == 1 ? -0.35f : PiF + 0.35f;
                _phaseTransitionTicks = Math.Max(0, _phaseTransitionTicks - 1);
                Telegraph = Math.Min(1f, 1f - (float)_phaseTransitionTicks / PhaseTransitionTicks);
                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                if (_phaseTransitionTicks <= 0)
                {
                    _idleSubMode = IdleSubMode.Deciding;
                    _stateTicks = 0;
                    _recoveryTicks = 0;
                    _cornerRetreatTicks = 0;
                    _justRetreated = false;
                    Telegraph = 0f;
                    LanceAngle = Facing == 1 ? 0f : PiF;
                }
                return;
            }

            // Priority 4: Committed intro & attack states
            if (State == BossState.Intro)
            {
                Vx = 0f;
                Telegraph = 0f;
                _lockedFacing = false;
                if (Math.Abs(dx) > 4f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }
                LanceAngle = Facing == 1 ? 0f : PiF;
                _stateTicks++;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                if (_stateTicks >= IntroTicks)
                {
                    State = BossState.Idle;
                    _stateTicks = 0;
                    _recoveryTicks = 0;
                }
                return;
            }

            if (State == BossState.TelegraphLance)
            {
                Vx = 0f;
                _stateTicks++;
                int duration = Phase == 1 ? LanceTelegraphP1 : LanceTelegraphP2;
                int lockTick = (int)Math.Floor(duration * LanceLockRatio);
                Telegraph = Math.Min(1f, (float)_stateTicks / duration);

                // Track player during pull-back window, then lock direction before lunge
                if (_stateTicks <= lockTick)
                {
                    _lockedFacing = false;
                    if (ctx.PlayerAlive && Math.Abs(dx) > 4f)
                    {
                        Facing = dx >= 0f ? 1 : -1;
                    }
                }
                else
                {
                    _lockedFacing = true;
                }
                LanceAngle = Facing == 1 ? 0f : PiF;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                if (_stateTicks >= duration)
                {
                    State = BossState.LanceLunge;
                    _stateTicks = 0;
                    _lockedFacing = true;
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
                UpdateEdgeDistances();
                bool hitArenaEdge =
                    (Facing == -1 && _edgeDistLeft <= 1f) ||
                    (Facing == 1 && _edgeDistRight <= 1f);

                if (hitWall || hitArenaEdge || _stateTicks >= maxTicks)
                {
                    Vx = 0f;
                    State = BossState.Idle;
                    _idleSubMode = IdleSubMode.Deciding;
                    _stateTicks = 0;
                    _recoveryTicks = Enhanced ? LanceRecoveryExtraEnhanced : 0;
                    _lockedFacing = false;
                    _justRetreated = false;
                    _cornerRetreatTicks = 0;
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
                int lockTick = (int)Math.Floor(duration * VolleyLockRatio);
                Telegraph = Math.Min(1f, (float)_stateTicks / duration);

                // Track & aim during first 70% of fan expansion, then lock angle before fire
                if (_stateTicks <= lockTick)
                {
                    _lockedFacing = false;
                    if (ctx.PlayerAlive)
                    {
                        if (Math.Abs(dx) > 4f)
                        {
                            Facing = dx >= 0f ? 1 : -1;
                        }
                        _aimAngle = (float)Math.Atan2(dy, dx);
                    }
                }
                else
                {
                    _lockedFacing = true;
                }
                LanceAngle = _aimAngle;

                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                if (_stateTicks >= duration)
                {
                    State = BossState.VolleyFire;
                    _stateTicks = 0;
                    _volleyFired = false;
                    _lockedFacing = true;
                }
                return;
            }

            if (State == BossState.VolleyFire)
            {
                Vx = 0f;
                Telegraph = 0f;
                if (!_volleyFired)
                {
                    FireVolley(ctx);
                    _volleyFired = true;
                }
                _stateTicks++;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                int fireTicks = Phase == 1 ? VolleyFireTicksP1 : VolleyFireTicksP2;
                if (_stateTicks >= fireTicks)
                {
                    State = BossState.Idle;
                    _idleSubMode = IdleSubMode.Deciding;
                    _stateTicks = 0;
                    _recoveryTicks = 0;
                    _lockedFacing = false;
                    _justRetreated = false;
                    _cornerRetreatTicks = 0;
                }
                return;
            }

            if (State == BossState.TelegraphBlink)
            {
                Vx = 0f;
                _stateTicks++;
                int duration = Phase == 1 ? BlinkTelegraphP1 : BlinkTelegraphP2;
                Telegraph = Math.Min(1f, (float)_stateTicks / duration);
                int lockTick = (int)Math.Floor(duration * 0.65);
                if (_stateTicks <= lockTick && ctx.PlayerAlive)
                {
                    _lockedFacing = false;
                    float desiredSide = px >= (ArenaLeftPx + ArenaRightPx) * 0.5f ? -1f : 1f;
                    float maxX = Math.Max(ArenaLeftPx, ArenaRightPx - W);
                    _blinkTargetX = Math.Max(ArenaLeftPx + 32f, Math.Min(maxX - 32f, px + desiredSide * BlinkStandoffPx - W * 0.5f));
                    if (Math.Abs(dx) > 4f) Facing = dx >= 0f ? 1 : -1;
                }
                else
                {
                    _lockedFacing = true;
                }
                LanceAngle = Facing == 1 ? -0.25f : PiF + 0.25f;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                if (_stateTicks >= duration)
                {
                    // Chrono-blink to target flank and fire cross-slash burst
                    X = _blinkTargetX;
                    PrevX = X;
                    ClampToArena();
                    UpdateEdgeDistances();
                    float newDx = px - (X + W * 0.5f);
                    if (Math.Abs(newDx) > 4f) Facing = newDx >= 0f ? 1 : -1;
                    LanceAngle = Facing == 1 ? 0f : PiF;
                    State = BossState.BlinkStrike;
                    _stateTicks = 0;
                    _blinkStruck = false;
                    _lockedFacing = true;
                    Telegraph = 0f;
                }
                return;
            }

            if (State == BossState.BlinkStrike)
            {
                Vx = 0f;
                Telegraph = 0f;
                if (!_blinkStruck)
                {
                    FireBlinkCrossSlash(ctx);
                    _blinkStruck = true;
                }
                _stateTicks++;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                int strikeTicks = Phase == 1 ? BlinkStrikeTicksP1 : BlinkStrikeTicksP2;
                if (_stateTicks >= strikeTicks)
                {
                    _blinkCooldownTicks = Phase == 1 ? BlinkCooldownP1 : BlinkCooldownP2;
                    State = BossState.Idle;
                    _idleSubMode = IdleSubMode.Deciding;
                    _stateTicks = 0;
                    _recoveryTicks = Enhanced ? 16 : 0;
                    _lockedFacing = false;
                    _justRetreated = false;
                    _cornerRetreatTicks = 0;
                }
                return;
            }

            if (State == BossState.TelegraphOrbital)
            {
                Vx = 0f;
                _stateTicks++;
                int duration = Phase == 1 ? OrbitalTelegraphP1 : OrbitalTelegraphP2;
                Telegraph = Math.Min(1f, (float)_stateTicks / duration);
                _lockedFacing = true;
                LanceAngle = -PiF * 0.5f; // Point lance skyward to summon orbital spears
                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                if (_stateTicks >= duration)
                {
                    State = BossState.OrbitalBarrage;
                    _stateTicks = 0;
                    _orbitalFiredCount = 0;
                    Telegraph = 0f;
                }
                return;
            }

            if (State == BossState.OrbitalBarrage)
            {
                Vx = 0f;
                Telegraph = 0f;
                LanceAngle = -PiF * 0.5f;
                int cols = Phase == 1 ? OrbitalColumnsP1 : OrbitalColumnsP2;
                if (_orbitalFiredCount < cols && _stateTicks % OrbitalWaveIntervalTicks == 0)
                {
                    FireOrbitalColumn(ctx, _orbitalFiredCount, cols);
                    _orbitalFiredCount++;
                }
                _stateTicks++;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();

                int totalTicks = cols * OrbitalWaveIntervalTicks + 18;
                if (_stateTicks >= totalTicks)
                {
                    _orbitalCooldownTicks = Phase == 1 ? OrbitalCooldownP1 : OrbitalCooldownP2;
                    State = BossState.Idle;
                    _idleSubMode = IdleSubMode.Deciding;
                    _stateTicks = 0;
                    _recoveryTicks = Enhanced ? 20 : 0;
                    _lockedFacing = false;
                    _justRetreated = false;
                    _cornerRetreatTicks = 0;
                }
                return;
            }

            // New Skill 3: Chrono Spiral Nova (时序螺旋星环)
            if (State == BossState.TelegraphSpiral)
            {
                Vx = 0f;
                _stateTicks++;
                Telegraph = Math.Min(1f, (float)_stateTicks / SpiralTelegraphTicks);
                LanceAngle = -PiF * 0.5f;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                if (_stateTicks >= SpiralTelegraphTicks)
                {
                    State = BossState.SpiralNova;
                    _stateTicks = 0;
                    _skillStep = 0;
                    Telegraph = 0f;
                }
                return;
            }

            if (State == BossState.SpiralNova)
            {
                Vx = 0f;
                Telegraph = 0f;
                if (_skillStep < SpiralRingsCount && _stateTicks % SpiralRingIntervalTicks == 0)
                {
                    FireSpiralRing(ctx, _skillStep);
                    _skillStep++;
                }
                _stateTicks++;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                if (_stateTicks >= SpiralRingsCount * SpiralRingIntervalTicks + 16)
                {
                    FinishSpecialMove(Enhanced ? 18 : 0);
                }
                return;
            }

            // New Skill 4: Phantom Triple-Thrust (极速三连影枪)
            if (State == BossState.TelegraphTriThrust)
            {
                Vx = 0f;
                _stateTicks++;
                Telegraph = Math.Min(1f, (float)_stateTicks / TriThrustTelegraphTicks);
                if (ctx.PlayerAlive && Math.Abs(dx) > 4f) Facing = dx >= 0f ? 1 : -1;
                LanceAngle = Facing == 1 ? 0f : PiF;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                if (_stateTicks >= TriThrustTelegraphTicks)
                {
                    State = BossState.TriThrust;
                    _stateTicks = 0;
                    _skillStep = 0;
                    Telegraph = 0f;
                }
                return;
            }

            if (State == BossState.TriThrust)
            {
                int cycleLen = TriThrustSegmentTicks + TriThrustPauseTicks;
                int seg = _stateTicks / cycleLen;
                int inSeg = _stateTicks % cycleLen;
                if (seg >= 3)
                {
                    Vx = 0f;
                    FinishSpecialMove(Enhanced ? 22 : 0);
                    return;
                }
                if (inSeg == 0)
                {
                    if (ctx.PlayerAlive && Math.Abs(dx) > 4f) Facing = dx >= 0f ? 1 : -1;
                    if (Facing == -1 && _edgeDistLeft < EdgePinLanceThresholdPx) Facing = 1;
                    else if (Facing == 1 && _edgeDistRight < EdgePinLanceThresholdPx) Facing = -1;
                }
                bool activeThrust = inSeg < TriThrustSegmentTicks;
                Vx = activeThrust ? Facing * TriThrustSpeed : 0f;
                LanceAngle = Facing == 1 ? 0f : PiF;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                // Final thrust releases a twin trailing blade wave
                if (seg == 2 && inSeg == TriThrustSegmentTicks - 1)
                {
                    float bCx = X + W * 0.5f;
                    float bCy = Y + H * 0.45f;
                    ctx.SpawnBullet(bCx, bCy, Facing * 400f, -60f, BulletOwner.Enemy, 7f);
                    ctx.SpawnBullet(bCx, bCy, Facing * 400f, 60f, BulletOwner.Enemy, 7f);
                    ctx.Events.Add(new GameEvent { Type = GameEventType.BulletFire, Id = "tri_thrust", X = bCx, Y = bCy, Owner = BulletOwner.Enemy });
                }
                _stateTicks++;
                return;
            }

            // New Skill 5: Judgment Twin-Sweep (审判双扫光束)
            if (State == BossState.TelegraphSweep)
            {
                Vx = 0f;
                _stateTicks++;
                Telegraph = Math.Min(1f, (float)_stateTicks / SweepTelegraphTicks);
                if (_stateTicks <= SweepTelegraphTicks / 2 && ctx.PlayerAlive && Math.Abs(dx) > 4f)
                    Facing = dx >= 0f ? 1 : -1;
                _sweepAngle = Facing == 1 ? -55f * DegToRad : PiF + 55f * DegToRad;
                LanceAngle = _sweepAngle;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                if (_stateTicks >= SweepTelegraphTicks)
                {
                    State = BossState.SweepBeam;
                    _stateTicks = 0;
                    Telegraph = 0f;
                }
                return;
            }

            if (State == BossState.SweepBeam)
            {
                Vx = 0f;
                Telegraph = 0f;
                float t = Math.Min(1f, (float)_stateTicks / SweepFireTicks);
                float deg = -55f + 60f * t; // Sweeps from 55 deg upward down to slightly below horizontal
                _sweepAngle = Facing == 1 ? deg * DegToRad : PiF - deg * DegToRad;
                LanceAngle = _sweepAngle;
                if (_stateTicks % 7 == 0)
                {
                    float bCx = X + W * 0.5f + Facing * 18f;
                    float bCy = Y + H * 0.40f;
                    float bvx = (float)Math.Cos(_sweepAngle) * SweepBoltSpeed;
                    float bvy = (float)Math.Sin(_sweepAngle) * SweepBoltSpeed;
                    ctx.SpawnBullet(bCx, bCy, bvx, bvy, BulletOwner.Enemy, 7f);
                    if (_stateTicks == 0)
                        ctx.Events.Add(new GameEvent { Type = GameEventType.BulletFire, Id = "sweep_beam", X = bCx, Y = bCy, Owner = BulletOwner.Enemy });
                }
                _stateTicks++;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                if (_stateTicks >= SweepFireTicks)
                {
                    FinishSpecialMove(Enhanced ? 18 : 0);
                }
                return;
            }

            // New Skill 6: Echo Mirage Convergence (时停回响分身阵)
            if (State == BossState.TelegraphMirage)
            {
                Vx = 0f;
                _stateTicks++;
                Telegraph = Math.Min(1f, (float)_stateTicks / MirageTelegraphTicks);
                if (_stateTicks <= (int)(MirageTelegraphTicks * 0.7f) && ctx.PlayerAlive)
                {
                    _mirageTargetX = px;
                    _mirageTargetY = py;
                    if (Math.Abs(dx) > 4f) Facing = dx >= 0f ? 1 : -1;
                }
                LanceAngle = (float)Math.Atan2(_mirageTargetY - cy, _mirageTargetX - cx);
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                if (_stateTicks >= MirageTelegraphTicks)
                {
                    State = BossState.MirageConverge;
                    _stateTicks = 0;
                    _skillStep = 0;
                    Telegraph = 0f;
                }
                return;
            }

            if (State == BossState.MirageConverge)
            {
                Vx = 0f;
                Telegraph = 0f;
                if (_skillStep == 0)
                {
                    FireMirageSalvo(ctx);
                    _skillStep = 1;
                }
                _stateTicks++;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                if (_stateTicks >= MirageFireTicks)
                {
                    FinishSpecialMove(Enhanced ? 20 : 0);
                }
                return;
            }

            // Priority 5: Idle -> recovery pause, corner retreat toward mid-axis, then two-phase decision table
            UpdateIdleDecision(ctx, dx, dy);
        }

        private void UpdateIdleDecision(BossUpdateContext ctx, float dx, float dy)
        {
            Telegraph = 0f;
            _lockedFacing = false;

            if (ctx.PlayerAlive && Math.Abs(dx) > 6f)
            {
                Facing = dx >= 0f ? 1 : -1;
            }
            LanceAngle = Facing == 1 ? 0f : PiF;

            // Finish any explicit post-move recovery window before retreating or choosing a new move
            if (_recoveryTicks > 0)
            {
                Vx *= 0.82f;
                if (Math.Abs(Vx) < 2f)
                {
                    Vx = 0f;
                }
                _recoveryTicks--;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                return;
            }

            float maxX = Math.Max(ArenaLeftPx, ArenaRightPx - W);
            float midX = (ArenaLeftPx + maxX) * 0.5f;
            float minEdge = Math.Min(_edgeDistLeft, _edgeDistRight);

            // Corner recovery step: bounded retreat toward arena mid-axis before committing to a new move
            if (_idleSubMode == IdleSubMode.CornerRetreat)
            {
                float retreatSpeed = Phase == 1 ? RetreatSpeedP1 : RetreatSpeedP2;
                Vx = _retreatDir * retreatSpeed;
                _cornerRetreatTicks++;
                bool hitWall = ApplyPhysics(ctx);
                UpdateEdgeDistances();
                minEdge = Math.Min(_edgeDistLeft, _edgeDistRight);
                bool reachedMid = (_retreatDir > 0 && X >= midX - 8f) || (_retreatDir < 0 && X <= midX + 8f);

                if (hitWall || minEdge >= CornerSafePx || reachedMid || _cornerRetreatTicks >= CornerRetreatMaxTicks)
                {
                    Vx = 0f;
                    _idleSubMode = IdleSubMode.Deciding;
                    _justRetreated = true;
                    _cornerRetreatTicks = 0;
                    _stateTicks = Math.Max(_stateTicks, 12);
                }
                return;
            }

            if (ctx.PlayerAlive && minEdge < CornerMarginPx && !_justRetreated && Math.Abs(X - midX) > 12f)
            {
                _idleSubMode = IdleSubMode.CornerRetreat;
                _retreatDir = X <= midX ? 1 : -1;
                _cornerRetreatTicks = 0;
                float retreatSpeed = Phase == 1 ? RetreatSpeedP1 : RetreatSpeedP2;
                Vx = _retreatDir * retreatSpeed;
                ApplyPhysics(ctx);
                UpdateEdgeDistances();
                return;
            }

            Vx *= 0.82f;
            if (Math.Abs(Vx) < 2f)
            {
                Vx = 0f;
            }
            _stateTicks++;
            ApplyPhysics(ctx);
            UpdateEdgeDistances();

            int idleDuration = Phase == 1 ? IdleTicksP1 : IdleTicksP2;
            if (_stateTicks >= idleDuration && ctx.PlayerAlive)
            {
                BossMove nextMove = ChooseNextMove(dx, dy);
                StartMove(nextMove, dx, dy);
            }
        }

        private BossMove ChooseNextMove(float dx, float dy)
        {
            float absDx = Math.Abs(dx);
            bool playerAbove = dy < -HighAngleDyPx;
            bool playerInFront = (Facing == 1 && dx >= 0f) || (Facing == -1 && dx <= 0f);
            bool facingWall =
                (dx < 0f && _edgeDistLeft < EdgePinLanceThresholdPx) ||
                (dx >= 0f && _edgeDistRight < EdgePinLanceThresholdPx);
            bool repeatedLance = _lastMove1 == BossMove.Lance && _lastMove2 == BossMove.Lance;
            bool repeatedVolley = _lastMove1 == BossMove.Volley && _lastMove2 == BossMove.Volley;

            // Avoid lunging straight into a wall when pinned against the arena edge
            if (facingWall)
            {
                return BossMove.Volley;
            }

            // Hard anti-repetition rule: never repeat the exact same move 3 times in a row
            if (repeatedLance)
            {
                return BossMove.Volley;
            }
            if (repeatedVolley)
            {
                return BossMove.Lance;
            }

            if (Phase == 1)
            {
                // Phase 1 decision table: teach one clear threat at a time, punish distance/elevation
                if (_lastMove1 == BossMove.None)
                {
                    return BossMove.Lance;
                }
                if (absDx > MidRangePx)
                {
                    return _lastMove1 != BossMove.Volley ? BossMove.Volley : BossMove.Lance;
                }
                if (playerAbove)
                {
                    return _lastMove1 != BossMove.Volley ? BossMove.Volley : BossMove.Lance;
                }
                return _lastMove1 == BossMove.Lance ? BossMove.Volley : BossMove.Lance;
            }

            // Phase 2 decision table: cycles all 6 signature skills cleanly after Volley
            if (_lastMove1 == BossMove.None)
            {
                return (absDx > CloseRangePx || playerAbove) ? BossMove.Volley : BossMove.Lance;
            }
            if (_lastMove1 == BossMove.Volley && _patternIndex >= 3)
            {
                BossMove[] p2Specials = new[]
                {
                    BossMove.Orbital,
                    BossMove.Blink,
                    BossMove.Spiral,
                    BossMove.TriThrust,
                    BossMove.Sweep,
                    BossMove.Mirage,
                };
                BossMove pick = p2Specials[_specialCycle % p2Specials.Length];
                _specialCycle++;
                return pick;
            }
            if (absDx > MidRangePx)
            {
                return _lastMove1 != BossMove.Volley ? BossMove.Volley : BossMove.Lance;
            }
            if (!playerInFront && absDx <= CloseRangePx)
            {
                return _lastMove1 != BossMove.Lance ? BossMove.Lance : BossMove.Volley;
            }
            if (playerAbove)
            {
                return _lastMove1 != BossMove.Volley ? BossMove.Volley : BossMove.Lance;
            }
            return _lastMove1 == BossMove.Lance ? BossMove.Volley : BossMove.Lance;
        }

        private void StartMove(BossMove move, float dx, float dy)
        {
            _lastMove2 = _lastMove1;
            _lastMove1 = move;
            _patternIndex++;
            _stateTicks = 0;
            _recoveryTicks = 0;
            _lockedFacing = false;
            _idleSubMode = IdleSubMode.Deciding;
            _justRetreated = false;
            _cornerRetreatTicks = 0;
            Telegraph = 0f;

            if (move == BossMove.Lance)
            {
                if (Math.Abs(dx) > 4f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }
                // If somehow pressed right against the target wall, turn inward for a clean side-switch
                if (Facing == -1 && _edgeDistLeft < EdgePinLanceThresholdPx)
                {
                    Facing = 1;
                }
                else if (Facing == 1 && _edgeDistRight < EdgePinLanceThresholdPx)
                {
                    Facing = -1;
                }
                LanceAngle = Facing == 1 ? 0f : PiF;
                State = BossState.TelegraphLance;
            }
            else if (move == BossMove.Blink)
            {
                _blinkStruck = false;
                if (Math.Abs(dx) > 4f) Facing = dx >= 0f ? 1 : -1;
                LanceAngle = Facing == 1 ? -0.25f : PiF + 0.25f;
                State = BossState.TelegraphBlink;
            }
            else if (move == BossMove.Orbital)
            {
                _orbitalFiredCount = 0;
                _orbitalDir = (_patternIndex % 2 == 0) ? 1 : -1;
                LanceAngle = -PiF * 0.5f;
                State = BossState.TelegraphOrbital;
            }
            else if (move == BossMove.Spiral)
            {
                _skillStep = 0;
                LanceAngle = -PiF * 0.5f;
                State = BossState.TelegraphSpiral;
            }
            else if (move == BossMove.TriThrust)
            {
                _skillStep = 0;
                if (Math.Abs(dx) > 4f) Facing = dx >= 0f ? 1 : -1;
                LanceAngle = Facing == 1 ? 0f : PiF;
                State = BossState.TelegraphTriThrust;
            }
            else if (move == BossMove.Sweep)
            {
                if (Math.Abs(dx) > 4f) Facing = dx >= 0f ? 1 : -1;
                _sweepAngle = Facing == 1 ? -55f * DegToRad : PiF + 55f * DegToRad;
                LanceAngle = _sweepAngle;
                State = BossState.TelegraphSweep;
            }
            else if (move == BossMove.Mirage)
            {
                _skillStep = 0;
                _mirageTargetX = X + W * 0.5f + dx;
                _mirageTargetY = Y + H * 0.5f + dy;
                State = BossState.TelegraphMirage;
            }
            else
            {
                _volleyFired = false;
                if (Math.Abs(dx) > 4f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }
                _aimAngle = (float)Math.Atan2(dy, dx);
                LanceAngle = _aimAngle;
                State = BossState.TelegraphVolley;
            }
        }

        /// <summary>
        /// Called when player or Echo parries ARCHON-0 mid-lance-lunge.
        /// </summary>
        public bool ParryLance(List<GameEvent> events)
        {
            if (!Alive || (State != BossState.LanceLunge && State != BossState.TriThrust))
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

            // Phase transition pause: strictly invulnerable to normal hits, echo sync, and parried bolts (no stacked damage)
            if (IsPhaseTransitioning)
            {
                HitFlashTicks = Math.Max(HitFlashTicks, 4);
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

            int rawDamage = isParriedBullet ? Math.Max(2, amount) : amount;
            int prevHp = Hp;
            bool crossingPhase2 =
                Phase == 1 &&
                prevHp > BossPhase2Hp &&
                (prevHp - rawDamage) <= BossPhase2Hp &&
                (prevHp - rawDamage) > 0;
            int newHp = crossingPhase2 ? BossPhase2Hp : Math.Max(0, prevHp - rawDamage);
            int effectiveDamage = prevHp - newHp;
            Hp = newHp;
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
                _phaseTransitionTicks = 0;
                _idleSubMode = IdleSubMode.Deciding;
                _lockedFacing = false;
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
                // 120-tick phase transition pause/telegraph with full invulnerability so hits cannot stack
                _phaseTransitionTicks = PhaseTransitionTicks;
                InvulnTicks = PhaseTransitionTicks;
                ShieldActive = true;
                StaggerTicks = 0;
                _aegisParryHits = 0;
                State = BossState.Idle;
                _idleSubMode = IdleSubMode.PhaseTransition;
                _stateTicks = 0;
                _recoveryTicks = 0;
                _patternIndex = 0;
                _lastMove1 = BossMove.None;
                _lastMove2 = BossMove.None;
                _cornerRetreatTicks = 0;
                _justRetreated = false;
                _lockedFacing = false;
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
                .Bool(Enhanced)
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
                .Float(_aimAngle)
                .Int((int)_lastMove1)
                .Int((int)_lastMove2)
                .Int((int)_idleSubMode)
                .Int(_phaseTransitionTicks)
                .Int(_cornerRetreatTicks)
                .Int(_retreatDir)
                .Bool(_justRetreated)
                .Bool(_lockedFacing)
                .Int(_volleyCount)
                .Float(_edgeDistLeft)
                .Float(_edgeDistRight)
                .Int(_recoveryTicks)
                .Int(_blinkCooldownTicks)
                .Int(_orbitalCooldownTicks)
                .Float(_blinkTargetX)
                .Bool(_blinkStruck)
                .Int(_orbitalDir)
                .Int(_orbitalFiredCount)
                .Int(_specialCycle)
                .Int(_skillStep)
                .Float(_sweepAngle)
                .Float(_mirageTargetX)
                .Float(_mirageTargetY);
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
                LanceAngle = LanceAngle, LanceTicks = _stateTicks, Blade = IsLanceLunging() ? LanceBlade() : default,
                Alive = Alive,
            };
        }

        private void EnterStagger(List<GameEvent> events)
        {
            State = BossState.Stagger;
            _idleSubMode = IdleSubMode.Deciding;
            _stateTicks = 0;
            _recoveryTicks = 0;
            _lockedFacing = false;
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
            // Phase 2 alternates a deterministic +/-5° fan bias to vary volley rhythm and angles
            float rhythmBias = Phase == 2 ? ((_volleyCount % 2 == 0 ? 1f : -1f) * VolleyBiasAngleRad) : 0f;
            _volleyCount++;

            for (int i = 0; i < angles.Length; i++)
            {
                float offset = angles[i] + rhythmBias;
                double angle = _aimAngle + offset;
                // Phase 2 criss-cross slight velocity stagger between outer/inner bolts
                float speedMul = (Phase == 2 && (i % 2) == 1) ? 0.90f : 1.0f;
                float vx = (float)(Math.Cos(angle) * speed * speedMul);
                float vy = (float)(Math.Sin(angle) * speed * speedMul);
                bool ring = Enhanced && i == angles.Length / 2;
                ctx.SpawnBullet(cx, cy, vx, vy, BulletOwner.Enemy, ring ? 9f : 6f);
                if (ring && Phase == 2)
                    ctx.SpawnBullet(cx, cy, vx * 0.6f, vy * 0.6f, BulletOwner.Enemy, 9f);
            }

            ctx.Events.Add(new GameEvent
            {
                Type = GameEventType.BulletFire,
                X = cx,
                Y = cy,
                Owner = BulletOwner.Enemy,
            });
        }

        private void UpdateEdgeDistances()
        {
            float maxX = Math.Max(ArenaLeftPx, ArenaRightPx - W);
            _edgeDistLeft = Math.Max(0f, X - ArenaLeftPx);
            _edgeDistRight = Math.Max(0f, maxX - X);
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

        private void FireBlinkCrossSlash(BossUpdateContext ctx)
        {
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.45f;
            float speedH = Phase == 1 ? 370f : 420f;
            float speedD = Phase == 1 ? 275f : 315f;
            // Forward & backward razor lance wave + X-cross diagonal blades
            ctx.SpawnBullet(cx + Facing * 20f, cy, Facing * speedH, 0f, BulletOwner.Enemy, 8f);
            ctx.SpawnBullet(cx - Facing * 16f, cy, -Facing * speedH * 0.85f, 0f, BulletOwner.Enemy, 7f);
            ctx.SpawnBullet(cx, cy, Facing * speedD, -speedD * 0.65f, BulletOwner.Enemy, 6f);
            ctx.SpawnBullet(cx, cy, Facing * speedD, speedD * 0.55f, BulletOwner.Enemy, 6f);
            if (Phase == 2)
            {
                ctx.SpawnBullet(cx, cy, -Facing * speedD, -speedD * 0.65f, BulletOwner.Enemy, 6f);
                ctx.SpawnBullet(cx, cy, -Facing * speedD, speedD * 0.55f, BulletOwner.Enemy, 6f);
            }
            ctx.Events.Add(new GameEvent
            {
                Type = GameEventType.BulletFire,
                Id = "blink_cross",
                X = cx,
                Y = cy,
                Owner = BulletOwner.Enemy,
            });
        }

        private void FireOrbitalColumn(BossUpdateContext ctx, int index, int totalColumns)
        {
            float span = Math.Max(128f, (ArenaRightPx - ArenaLeftPx) - 128f);
            int lane = _orbitalDir > 0 ? index : (totalColumns - 1 - index);
            float frac = totalColumns > 1 ? (float)lane / (totalColumns - 1) : 0.5f;
            float colX = ArenaLeftPx + 64f + span * frac;
            float spawnY = GameConstants.TileSize * 1.5f;
            float dropSpeed = Phase == 1 ? OrbitalDropSpeedP1 : OrbitalDropSpeedP2;

            ctx.SpawnBullet(colX, spawnY, 0f, dropSpeed, BulletOwner.Enemy, 8f);
            if (Phase == 2)
            {
                // Trailing twin echo spear slightly slower for dramatic orbital ribbon feel
                ctx.SpawnBullet(colX, spawnY + 18f, 0f, dropSpeed * 0.78f, BulletOwner.Enemy, 6f);
            }
            ctx.Events.Add(new GameEvent
            {
                Type = GameEventType.BulletFire,
                Id = "orbital",
                X = colX,
                Y = spawnY,
                Owner = BulletOwner.Enemy,
            });
        }

        private void FinishSpecialMove(int recoveryTicks)
        {
            Vx = 0f;
            State = BossState.Idle;
            _idleSubMode = IdleSubMode.Deciding;
            _stateTicks = 0;
            _recoveryTicks = recoveryTicks;
            _lockedFacing = false;
            _justRetreated = false;
            _cornerRetreatTicks = 0;
        }

        private void FireSpiralRing(BossUpdateContext ctx, int ringIndex)
        {
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.42f;
            const int spokes = 6;
            float baseAngle = ringIndex * (20f * DegToRad);
            for (int i = 0; i < spokes; i++)
            {
                double ang = baseAngle + i * (2.0 * Math.PI / spokes);
                float vx = (float)(Math.Cos(ang) * SpiralBoltSpeed);
                float vy = (float)(Math.Sin(ang) * SpiralBoltSpeed);
                ctx.SpawnBullet(cx, cy, vx, vy, BulletOwner.Enemy, 7f);
            }
            ctx.Events.Add(new GameEvent { Type = GameEventType.BulletFire, Id = "spiral_nova", X = cx, Y = cy, Owner = BulletOwner.Enemy });
        }

        private void FireMirageSalvo(BossUpdateContext ctx)
        {
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.42f;
            float leftMirageX = ArenaLeftPx + 72f;
            float rightMirageX = ArenaRightPx - 72f;
            float mirageY = Y + H * 0.25f;

            float[] originsX = new[] { cx, leftMirageX, rightMirageX };
            float[] originsY = new[] { cy, mirageY, mirageY };
            for (int i = 0; i < 3; i++)
            {
                double ang = Math.Atan2(_mirageTargetY - originsY[i], _mirageTargetX - originsX[i]);
                float vx = (float)(Math.Cos(ang) * MirageBoltSpeed);
                float vy = (float)(Math.Sin(ang) * MirageBoltSpeed);
                ctx.SpawnBullet(originsX[i], originsY[i], vx, vy, BulletOwner.Enemy, i == 0 ? 8f : 7f);
            }
            ctx.Events.Add(new GameEvent { Type = GameEventType.BulletFire, Id = "mirage_converge", X = _mirageTargetX, Y = _mirageTargetY, Owner = BulletOwner.Enemy });
        }

        private static string MoveToString(BossMove move)
        {
            switch (move)
            {
                case BossMove.Lance: return "lance";
                case BossMove.Volley: return "volley";
                case BossMove.Blink: return "blink";
                case BossMove.Orbital: return "orbital";
                case BossMove.Spiral: return "spiral";
                case BossMove.TriThrust: return "tri_thrust";
                case BossMove.Sweep: return "sweep";
                case BossMove.Mirage: return "mirage";
                default: return "none";
            }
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
                case BossState.TelegraphBlink: return "telegraph_blink";
                case BossState.BlinkStrike: return "blink_strike";
                case BossState.TelegraphOrbital: return "telegraph_orbital";
                case BossState.OrbitalBarrage: return "orbital_barrage";
                case BossState.TelegraphSpiral: return "telegraph_spiral";
                case BossState.SpiralNova: return "spiral_nova";
                case BossState.TelegraphTriThrust: return "telegraph_tri_thrust";
                case BossState.TriThrust: return "tri_thrust";
                case BossState.TelegraphSweep: return "telegraph_sweep";
                case BossState.SweepBeam: return "sweep_beam";
                case BossState.TelegraphMirage: return "telegraph_mirage";
                case BossState.MirageConverge: return "mirage_converge";
                default: return "idle";
            }
        }
    }
}
