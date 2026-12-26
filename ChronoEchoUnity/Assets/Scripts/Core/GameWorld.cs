#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChronoEcho.Core
{
    public sealed class BulletEntity
    {
        public int Id;
        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public float Radius;
        public BulletOwner Owner;
        public bool Parried;
        public bool Active;
        public int LifeTicks;
    }

    /// <summary>
    /// Deterministic 120Hz fixed-tick game world coordinating player, Chrono-Echo, enemies,
    /// Boss ARCHON-0, pooled CCD bullets, plates/gates, crystals, checkpoints, hitstop, slow-mo,
    /// and bit-exact FNV-1a state hashing.
    /// Exact C# port of Astra-audited TypeScript src/game/world.ts.
    /// </summary>
    public sealed partial class GameWorld
    {
        private sealed class PlateRuntime
        {
            public readonly string Id;
            public readonly float X;
            public readonly float Y;
            public readonly float W;
            public readonly float H;
            public bool Pressed;

            public PlateRuntime(string id, float x, float y, float w, float h)
            {
                Id = id;
                X = x;
                Y = y;
                W = w;
                H = h;
                Pressed = false;
            }
        }

        private sealed class GateRuntime
        {
            public readonly string Id;
            public readonly float X;
            public readonly float Y;
            public readonly float W;
            public readonly float H;
            public readonly string PlateId;
            public readonly bool Inverted;
            public bool Open;
            public float OpenAmount;

            public GateRuntime(
                string id,
                float x,
                float y,
                float w,
                float h,
                string plateId,
                bool inverted)
            {
                Id = id;
                X = x;
                Y = y;
                W = w;
                H = h;
                PlateId = plateId;
                Inverted = inverted;
                Open = inverted;
                OpenAmount = inverted ? 1f : 0f;
            }
        }

        private sealed class CrystalRuntime
        {
            public readonly string Id;
            public readonly float X;
            public readonly float Y;
            public bool Active;
            public int RespawnTicks;

            public CrystalRuntime(string id, float x, float y)
            {
                Id = id;
                X = x;
                Y = y;
                Active = true;
                RespawnTicks = 0;
            }
        }

        private sealed class CheckpointRuntime
        {
            public readonly string Id;
            public readonly int Tx;
            public readonly int Ty;
            public readonly float X;
            public readonly float Y;
            public bool Activated;

            public CheckpointRuntime(string id, int tx, int ty, float x, float y)
            {
                Id = id;
                Tx = tx;
                Ty = ty;
                X = x;
                Y = y;
                Activated = false;
            }
        }

        private const int BulletPoolCapacity = 128;
        private const int BulletMaxLifeTicks = 480; // 4.0s
        private const int CrystalRespawnTicks = 300; // 2.5s
        private const int RespawnDelayTicksMax = 42; // 0.35s
        private const int ParrySlowMoTicks = 18; // 0.15s
        private const float GateSpeedPerSec = 4.5f;
        private const float PlateHeightPx = 8f;

        private static readonly Comparison<BulletEntity> BulletIdComparison = CompareBulletsById;

        public LevelData Level;
        public readonly uint Seed;
        public readonly Mulberry32 Prng;
        public readonly PlayerController Player;
        public ChronoEchoSystem Echo { get; private set; }
        public ChronoEchoSystem Partner { get; private set; } = new ChronoEchoSystem();
        private bool _cacheOpen, _memoryTaken;
        private int Cache => Level.Chapter ? Array.IndexOf(ChapterRun.Routes,Level.Id) : -1;
        private RectF Cover
        {
            get
            {
                var anchor = ChapterRun.CacheAnchor(Cache);
                return new RectF(anchor.Tx*32,anchor.Ty*32,32,64);
            }
        }
        public int Energy { get; private set; }
        public int FreezeTicks { get; private set; }
        private int _bossCrossTick;
        public const float JamRadius = 135f;
        public static bool InsideJammer(float dx, float dy) => dx*dx + dy*dy < JamRadius*JamRadius;

        private bool RelayTarget(EnemyEntity unit) =>
            unit.Alive && (unit.Id=="forge-guard" || (Level.Id=="casting" && unit.Id=="dojo-hammer"));

        private static float LinkDistance(EnemyEntity a, EnemyEntity b)
        {
            float x=a.X-b.X+(a.W-b.W)*.5f, y=a.Y-b.Y+(a.H-b.H)*.5f;
            return (float)Math.Sqrt(x*x+y*y);
        }

        private void RefreshLinks()
        {
            foreach (var lamp in Enemies)
            {
                if (lamp.Id!="relay" || !lamp.Alive) continue;
                float nearest=float.MaxValue;
                foreach (var unit in Enemies)
                    if (RelayTarget(unit)) nearest=Math.Min(nearest,LinkDistance(lamp,unit));
                lamp.SetRelayAllySnapshot(nearest<float.MaxValue,nearest);
            }
        }

        private bool HasRelaySupport(EnemyEntity enemy)
        {
            if (!RelayTarget(enemy)) return false;
            foreach (var lamp in Enemies)
                if (lamp.Id=="relay" && lamp.RelayIsLinked && lamp.Telegraph>.75f &&
                    LinkDistance(lamp,enemy)<=EnemyEntity.RelayLinkRange) return true;
            return false;
        }
        private bool _bossFromEcho;
        private ChronoEchoSystem? _attackingEcho;
        private ChronoEchoSystem Attacker => _attackingEcho ?? Echo;
        private void ResetTime()
        {
            Echo.Reset();
            Partner.Reset();
            Energy = 600;
            FreezeTicks = 0;
            _bossCrossTick = -100;
            _bossFromEcho = false;
        }
        public readonly ObjectPool<BulletEntity> Bullets;

        public List<EnemyEntity> Enemies = new List<EnemyEntity>();
        public BossArchon? Boss;
        public List<RayDebug> Rays = new List<RayDebug>();

        public int Tick;
        public float ElapsedSec;
        public ChallengeModifier Challenge;
        public int StylePoints;
        public int StyleCombo;
        public int StyleDecayTicks;
        public int PeakStyleCombo;
        public StyleRank DynamicStyleRank => StyleCombo switch
        {
            >= 10 => StyleRank.SS,
            >= 7 => StyleRank.S,
            >= 5 => StyleRank.A,
            >= 3 => StyleRank.B,
            > 0 => StyleRank.C,
            _ => StyleRank.D,
        };

        public GameMode Mode;
        public int HitstopTicks;
        public int SlowMoTicks;
        public int DeathCount;
        public int ParryCount;
        public int EchoBounceCount;
        public int EnemiesKilled;
        public bool Cleared;
        public RankGrade Rank = RankGrade.C;

        private readonly List<PlateRuntime> _plates = new List<PlateRuntime>();
        private readonly List<GateRuntime> _gates = new List<GateRuntime>();
        private readonly List<CrystalRuntime> _crystals = new List<CrystalRuntime>();
        private readonly List<CheckpointRuntime> _checkpoints = new List<CheckpointRuntime>();

        private float _respawnX;
        private float _respawnY;
        private int _respawnDelayTicks;
        private int _nextBulletId = 1;
        private readonly HashSet<string> _playerSlashHits = new HashSet<string>();
        private int _lastPlayerSlashEventId;
        private readonly Fnv1aHasher _hasher = new Fnv1aHasher();
        private readonly List<BulletEntity> _sortedBulletsScratch = new List<BulletEntity>(BulletPoolCapacity);
        private readonly SpawnBulletCallback _spawnBulletDelegate;

        // Deterministic latched edge inputs preserved across hitstop & slow-mo skip ticks
        private bool _latchedJump;
        private bool _latchedDash;
        private bool _latchedSlash;
        private bool _latchedEcho, _latchedCancel, _latchedFreeze;
        private float _latchedDashDirX;
        private float _latchedDashDirY;
        private bool _hasLatchedDashDir;
        private float _latchedSlashMoveX;
        private float _latchedSlashMoveY;
        private bool _hasLatchedSlashDir;
        private float _latchedAimX;
        private float _latchedAimY;
        private bool _hasLatchedAim;

        public GameWorld(
            LevelData level,
            uint seed = GameConstants.DefaultSeed,
            GameMode mode = GameMode.Playing, ChallengeModifier challenge = ChallengeModifier.Standard)
        {
            RoadCleared=false;
            AwaitCalibration=false;
            Level = level.Clone();
            Seed = seed;
            Mode = mode;
            Prng = new Mulberry32(Seed);

            Vec2 startPos = SpawnPosForTile(Level.Spawn.Tx, Level.Spawn.Ty);
            _respawnX = startPos.X;
            _respawnY = startPos.Y;

            Challenge = challenge;
            Player = new PlayerController(startPos.X, startPos.Y, challenge);
            Echo = new ChronoEchoSystem();
            ResetTime();
            Bullets = new ObjectPool<BulletEntity>(
                CreateBlankBullet,
                ResetBullet,
                BulletPoolCapacity);
            _spawnBulletDelegate = SpawnBulletInternal;

            RebuildWorldEntities();
        }

        public void LoadLevel(LevelData level, GameMode? mode = null)
        {
            RoadCleared=false;
            AwaitCalibration=false;
            Level = level.Clone();
            if (mode.HasValue)
            {
                Mode = mode.Value;
            }
            RestartStage();
        }

        public void RestartStage()
        {
            _cacheOpen = _memoryTaken = false;
            Prng.Reset(Seed);
            StylePoints = StyleCombo = StyleDecayTicks = PeakStyleCombo = 0;
            Player.MaxHp = Challenge == ChallengeModifier.GlassCannon ? 1 : 3;
            Tick = 0;
            ElapsedSec = 0f;
            HitstopTicks = 0;
            SlowMoTicks = 0;
            DeathCount = 0;
            ParryCount = 0;
            EchoBounceCount = 0;
            EnemiesKilled = 0;
            Cleared = false;
            Rank = RankGrade.C;
            _respawnDelayTicks = 0;
            _nextBulletId = 1;
            _playerSlashHits.Clear();
            _lastPlayerSlashEventId = 0;
            ClearLatchedInputs();
            Rays.Clear();

            Bullets.ReleaseAll();
            Bullets.ResetPeak();

            Vec2 startPos = SpawnPosForTile(Level.Spawn.Tx, Level.Spawn.Ty);
            _respawnX = startPos.X;
            _respawnY = startPos.Y;

            Player.Reset(startPos.X, startPos.Y);
            ResetTime();
            RebuildWorldEntities();
        }

        public void RespawnAtCheckpoint()
        {
            _respawnDelayTicks = 0;
            HitstopTicks = 0;
            SlowMoTicks = 0;
            _playerSlashHits.Clear();
            _lastPlayerSlashEventId = 0;
            ClearLatchedInputs();

            ResetTime();
            Bullets.ReleaseAll();

            List<SolidRect> closedGates = GetClosedGateSolids();
            if (!IsSpawnPosSafe(_respawnX, _respawnY, closedGates))
            {
                Vec2 fallback = SpawnPosForTile(Level.Spawn.Tx, Level.Spawn.Ty);
                _respawnX = fallback.X;
                _respawnY = fallback.Y;
                if (!IsSpawnPosSafe(_respawnX, _respawnY, closedGates))
                {
                    ResetPlatesAndGatesToInitial();
                }
            }

            Player.Reset(_respawnX, _respawnY);
            if(Pro) ReadyPro();

            // Refresh dash crystals so recovery paths are always ready
            for (int i = 0; i < _crystals.Count; i++)
            {
                CrystalRuntime c = _crystals[i];
                c.Active = true;
                c.RespawnTicks = 0;
            }

            // Retry the duel from spawn, but preserve a completed duel and its story state.
            for (int i = 0; i < Enemies.Count; i++)
            {
                if (Enemies[i].Id != "knight" || !Enemies[i].Alive) continue;
                var spawn = Level.Enemies.Find(def => def.Id == "knight");
                if (spawn != null)
                    Enemies[i] = new EnemyEntity(spawn, Level.Chapter ? ChapterRun.Zone(Level.Id) : 0, CombatDepth);
            }

            // Reset boss cleanly on checkpoint respawn so boss arena is fair
            if (Level.Boss != null)
            {
                Boss = new BossArchon(Level.Boss, Pro) { Enhanced = Level.Chapter };
            }
        }

        public List<SolidRect> GetClosedGateSolids()
        {
            List<SolidRect> solids = new List<SolidRect>(_gates.Count);
            for (int i = 0; i < _gates.Count; i++)
            {
                GateRuntime g = _gates[i];
                float closedH = g.H * (1f - g.OpenAmount);
                if (closedH >= 4f)
                {
                    solids.Add(new SolidRect(g.X, g.Y, g.W, closedH));
                }
            }
            if (Cache>=0 && !_cacheOpen)
            {
                var c=Cover;
                solids.Add(new SolidRect(c.X,c.Y,c.W,c.H));
            }
            return solids;
        }

        public List<GameEvent> Step(InputFrame input)
        {
            List<GameEvent> events = new List<GameEvent>();

            if (Mode != GameMode.Playing || Cleared)
            {
                return events;
            }

            if (StyleDecayTicks > 0 && --StyleDecayTicks == 0) StyleCombo = 0;
            Tick++;
            ElapsedSec = (float)(Tick * GameConstants.FixedDt);

            // A manual retry costs one death and never rewinds the stage timer.
            if (input.RetryCheckpoint && Player.Alive)
            {
                DeathCount++;
                StyleCombo = StyleDecayTicks = 0;
                RespawnAtCheckpoint();
                events.Add(new GameEvent { Type = GameEventType.Checkpoint, X = Player.X, Y = Player.Y });
                SyncPrevPositions();
                return events;
            }

            // Hitstop freeze frame (deterministic tick countdown)
            if (HitstopTicks > 0)
            {
                LatchEdgeInputs(input);
                HitstopTicks--;
                SyncPrevPositions();
                return events;
            }

            // Deterministic parry slow-mo: skip odd ticks cleanly inside fixed simulation
            if (SlowMoTicks > 0)
            {
                bool skipTick = (SlowMoTicks & 1) == 1;
                SlowMoTicks--;
                if (skipTick)
                {
                    LatchEdgeInputs(input);
                    SyncPrevPositions();
                    return events;
                }
            }

            Rays.Clear();

            // Handle pending death respawn timer
            if (!Player.Alive)
            {
                ClearLatchedInputs();
                if (_respawnDelayTicks > 0)
                {
                    _respawnDelayTicks--;
                    if (_respawnDelayTicks == 0)
                    {
                        RespawnAtCheckpoint();
                    }
                }
                return events;
            }

            // Merge any edge inputs latched during hitstop or slow-mo skipped ticks
            bool hasLatched = _latchedJump || _latchedDash || _latchedSlash || _latchedEcho || _latchedCancel || _latchedFreeze;
            bool useLatchedDashDir = !input.DashPressed && _latchedDash && _hasLatchedDashDir;
            bool useLatchedSlashDir = !input.SlashPressed && _latchedSlash && _hasLatchedSlashDir;
            bool useLatchedSlashAim = !input.SlashPressed && _latchedSlash && _hasLatchedAim;

            InputFrame effectiveInput = hasLatched
                ? new InputFrame
                {
                    Tick = input.Tick,
                    MoveX = input.MoveX,
                    MoveY = input.MoveY,
                    JumpHeld = input.JumpHeld,
                    JumpPressed = input.JumpPressed || _latchedJump,
                    DashPressed = input.DashPressed || _latchedDash,
                    SlashPressed = input.SlashPressed || _latchedSlash,
                    EchoPressed = input.EchoPressed || _latchedEcho,
                    CancelEcho = input.CancelEcho || _latchedCancel,
                    Freeze = input.Freeze || _latchedFreeze,
                    AttackHeld = input.AttackHeld,
                    AimX = useLatchedSlashAim ? _latchedAimX : input.AimX,
                    AimY = useLatchedSlashAim ? _latchedAimY : input.AimY,
                }
                : input;

            PlayerDirectionOverrides? directionOverrides = null;
            if (useLatchedDashDir || useLatchedSlashDir)
            {
                directionOverrides = new PlayerDirectionOverrides
                {
                    DashMoveX = useLatchedDashDir ? _latchedDashDirX : (float?)null,
                    DashMoveY = useLatchedDashDir ? _latchedDashDirY : (float?)null,
                    SlashMoveX = useLatchedSlashDir ? _latchedSlashMoveX : (float?)null,
                    SlashMoveY = useLatchedSlashDir ? _latchedSlashMoveY : (float?)null,
                };
            }

            if (hasLatched)
            {
                ClearLatchedInputs();
            }

            // ---------------------------------------------------------------------
            // 1. Player input, physics, Chrono-Echo record/playback, Echo head-bounce
            // ---------------------------------------------------------------------
            if(Pro) ProStep(ref effectiveInput,events);
            if ((Level.Chapter || Level.Id == "dojo") && effectiveInput.Freeze && Energy == 600 && Player.JamTicks == 0 && Player.Alive)
            {
                FreezeTicks = 120;
                Energy = 0;
            }
            bool frozen = FreezeTicks > 0;
            if (frozen) FreezeTicks--;
            else Energy = Math.Min(600, Energy+1);
            if (effectiveInput.CancelEcho) { Echo.Reset(events); Partner.Reset(events); }
            else if (effectiveInput.EchoPressed && Player.JamTicks == 0)
            {
                if (Echo.State == EchoState.Active && (Level.Chapter || Level.Id == "dojo"))
                {
                    Partner.Reset(events);
                    (Partner, Echo) = (Echo, Partner);
                }
                Echo.HandleToggle(Player, events);
            }

            List<SolidRect> closedGates = GetClosedGateSolids();
            Player.Step(effectiveInput, Level, closedGates, events, 1f, directionOverrides);

            if (Player.SlashEventId != _lastPlayerSlashEventId)
            {
                _lastPlayerSlashEventId = Player.SlashEventId;
                _playerSlashHits.Clear();
            }

            Echo.RecordFrame(Player, events);
            Echo.StepPlayback(events);
            Partner.StepPlayback(events);

            if (Echo.CheckHeadBounce(Player, events) || Partner.CheckHeadBounce(Player, events))
            {
                EchoBounceCount++;
            }

            // ---------------------------------------------------------------------
            // 2. Plates, Gates, Crystals, Checkpoints
            // ---------------------------------------------------------------------
            UpdatePuzzleNodes(frozen, events);
            UpdatePlatesAndGates(events);
            closedGates = GetClosedGateSolids();
            UpdateCrystals(events);
            UpdateCheckpoints(events);

            // ---------------------------------------------------------------------
            // 3. Enemies, Boss, Slashes, Parry, Bullets (CCD)
            // ---------------------------------------------------------------------
            RectF playerRect = Player.GetRect();
            EnemyUpdateContext enemyCtx = new EnemyUpdateContext
            {
                Level = Level,
                ExtraSolids = closedGates,
                PlayerRect = playerRect,
                PlayerAlive = Player.Alive,
                Events = events,
                Rays = Rays,
                SpawnBullet = _spawnBulletDelegate,
            };

            RefreshLinks();
            for (int i = 0; i < Enemies.Count; i++)
            {
                var enemy = Enemies[i];
                if (frozen)
                {
                    enemy.PrevX = enemy.X;
                    enemy.PrevY = enemy.Y;
                    if (enemy.InvulnTicks > 0) enemy.InvulnTicks--;
                    if (enemy.HitFlashTicks > 0) enemy.HitFlashTicks--;
                    continue;
                }
                // Limit simultaneous windups in the chapter, without interrupting recovery.
                enemyCtx.PlayerAlive = Player.Alive;
                if (Level.Chapter && enemy.State == EnemyState.Idle)
                {
                    int threats = 0;
                    foreach (var other in Enemies)
                        if (other.Alive && (other.State == EnemyState.Charge || other.State == EnemyState.Telegraph)) threats++;
                    enemyCtx.PlayerAlive &= threats < (Pro?6:2) && Math.Abs(enemy.X - Player.X) < 390;
                }
                enemy.Update(enemyCtx);
                if(Pro && enemy.Alive) enemy.Update(enemyCtx);
            }


            if (frozen && Boss != null)
            {
                Boss.PrevX = Boss.X;
                Boss.PrevY = Boss.Y;
                if (Boss.InvulnTicks > 0) Boss.InvulnTicks--;
                if (Boss.HitFlashTicks > 0) Boss.HitFlashTicks--;
            }
            if (!frozen && Boss != null)
            {
                for(int beat=0;beat<(Pro?2:1);beat++) Boss.Update(new BossUpdateContext
                {
                    Level = Level,
                    ExtraSolids = closedGates,
                    PlayerRect = playerRect,
                    PlayerAlive = Player.Alive,
                    Events = events,
                    SpawnBullet = _spawnBulletDelegate,
                });
            }

            if (Level.Id == "dojo")
            {
                for (int i = 0; i < Enemies.Count; i++)
                    if (Enemies[i].Dummy && !Enemies[i].Alive && Tick - Enemies[i].LastStrikeTick > 120)
                    {
                        Enemies[i] = new EnemyEntity(Level.Enemies[i]);
                        events.Add(new GameEvent { Type=GameEventType.DummyReset });
                    }
            }
            int attacks = events.Count;
            for (int i = 0; i < attacks; i++)
            {
                var attack = events[i];
                float range = Math.Abs(Player.X + Player.W / 2 - attack.X);
                if (attack.Type == GameEventType.HammerSlam && HammerZone.Hits(Player.GetRect(),attack.X,attack.Y,attack.Id=="sweep") && !Player.Dodge(events))
                    Player.Damage(2, events, Player.X - attack.X, DamageSource.Enemy);
                if (attack.Type == GameEventType.JamFire &&
                    InsideJammer(range, Player.Y + Player.H / 2 - attack.Y) && !Player.Dodge(events))
                    Player.JamTicks = 90;
            }
            ResolveSlashesAndParries(events);
            if (_cacheOpen && !_memoryTaken && Player.Alive)
            {
                var c=Cover;
                if (Physics2D.RectOverlap(Player.GetRect(),new RectF(c.X+64,c.Y+20,48,44)))
                {
                    _memoryTaken=true;
                    events.Add(new GameEvent{Type=GameEventType.CrystalPickup,X=c.X+80,Y=c.Y+32});
                }
            }
            // The sanctuary keeps sending reflectable rings if the sentries die early.
            if (!frozen && Level.Chapter && Level.Id=="resonance" && ParryCount<3 &&
                !Enemies.Exists(e=>e.Alive) && Tick%180==0)
            {
                int side = Player.X < Level.Width*16 ? 1 : -1;
                SpawnBulletInternal(Player.X+side*280,Player.Y+Player.H/2,-side*240,0,BulletOwner.Enemy,9);
            }
            if (!frozen) UpdateBullets(closedGates, events);

            // ---------------------------------------------------------------------
            // 4. Hazards: spikes, out-of-world pit, enemy/boss contact
            // ---------------------------------------------------------------------
            if (Player.Alive)
            {
                // Keep player strictly inside horizontal & top room bounds so edges/gates never clip out of window
                // or embed inside a solid Row 0 ceiling.
                float maxPlayerX = Math.Max(0f, Level.Width * GameConstants.TileSize - Player.W);
                if (Player.X < 0f) { Player.X = 0f; if (Player.Vx < 0f) Player.Vx = 0f; }
                else if (Player.X > maxPlayerX) { Player.X = maxPlayerX; if (Player.Vx > 0f) Player.Vx = 0f; }
                int topTxL = Math.Max(0, Math.Min(Level.Width - 1, (int)Math.Floor((Player.X + 1f) / GameConstants.TileSize)));
                int topTxR = Math.Max(0, Math.Min(Level.Width - 1, (int)Math.Floor((Player.X + Player.W - 1f) / GameConstants.TileSize)));
                bool solidRow0 = Physics2D.IsSolidTile(Physics2D.GetTile(Level, topTxL, 0)) ||
                                 Physics2D.IsSolidTile(Physics2D.GetTile(Level, topTxR, 0));
                float minSafeY = solidRow0 ? GameConstants.TileSize : 0f;
                if (Player.Y < minSafeY)
                {
                    Player.Y = minSafeY;
                    if (Player.Vy < 0f) Player.Vy = 0f;
                }
                if (Physics2D.OverlapsAnySolid(Level, null, Player.X, Player.Y, Player.W, Player.H))
                {
                    for (int push = 4; push <= 96; push += 4)
                    {
                        if (!Physics2D.OverlapsAnySolid(Level, null, Player.X, Player.Y + push, Player.W, Player.H))
                        {
                            Player.Y += push;
                            if (Player.Vy < 0f) Player.Vy = 0f;
                            break;
                        }
                    }
                }

                RectF latestPlayerRect = Player.GetRect();
                float fallLimitY = Level.Height * GameConstants.TileSize + 96f;

                if (Physics2D.IsPointOrRectOnSpike(Level, latestPlayerRect) ||
                    latestPlayerRect.Y > fallLimitY)
                {
                    Player.Kill(events, latestPlayerRect.Y > fallLimitY ? DamageSource.Fall : DamageSource.Spike);
                }
                else
                {
                    float playerCenterX = latestPlayerRect.X + latestPlayerRect.W * 0.5f;
                    bool tookContact = false;

                    for (int i = 0; i < Enemies.Count; i++)
                    {
                        EnemyEntity enemy = Enemies[i];
                        if (frozen || !enemy.IsHazardousContact())
                        {
                            continue;
                        }
                        RectF eRect = enemy.AttackContact();
                        if (Physics2D.RectOverlap(latestPlayerRect, eRect) &&
                            (enemy.Kind!=EnemyKind.Shield || !Physics2D.RaycastWorld(Level,closedGates,
                                enemy.X+enemy.W/2,enemy.Y+enemy.H/2,playerCenterX,Player.Y+Player.H/2).Hit))
                        {
                            float enemyCenterX = eRect.X + eRect.W * 0.5f;
                            float knockX = playerCenterX >= enemyCenterX ? 1f : -1f;
                            if (!Player.Dodge(events)) Player.Damage(1, events, knockX, DamageSource.Enemy);
                            tookContact = true;
                            break;
                        }
                    }

                    if (!frozen && !tookContact && Boss != null && Boss.IsHazardousContact())
                    {
                        RectF bRect = Boss.GetRect();
                        if (Physics2D.RectOverlap(latestPlayerRect, bRect) || Physics2D.RectOverlap(latestPlayerRect, Boss.LanceBlade()))
                        {
                            float bossCenterX = bRect.X + bRect.W * 0.5f;
                            float knockX = playerCenterX >= bossCenterX ? 1f : -1f;
                            if (!Player.Dodge(events)) Player.Damage(1, events, knockX, DamageSource.Boss);
                        }
                    }
                }
            }

            // ---------------------------------------------------------------------
            RefreshLinks();
            UpdateStyle(events);

            // 5. Same-frame Death Priority Rule: NEVER clear stage if dead this tick
            // ---------------------------------------------------------------------
            if (!Player.Alive)
            {
                if (_respawnDelayTicks == 0)
                {
                    DeathCount++;
                    Echo.Reset(events);
                    Partner.Reset(events);
                    _respawnDelayTicks = RespawnDelayTicksMax;
                }
                return events;
            }

            // ---------------------------------------------------------------------
            // 6. Goal Clear Check (only if alive AND boss defeated / absent)
            // ---------------------------------------------------------------------
            if (CanExit() && Physics2D.IsRectTouchingGoal(Level, Player.GetRect()))
            {
                if (Level.Id == "dojo") events.Add(new GameEvent { Type=GameEventType.TrainingClear });
                Cleared = true;
                Rank = ComputeRank();
                Mode = GameMode.Victory;
                events.Add(new GameEvent
                {
                    Type = GameEventType.StageClear,
                    X = Player.X + Player.W * 0.5f,
                    Y = Player.Y + Player.H * 0.5f,
                    Rank = Rank,
                    ElapsedSec = ElapsedSec,
                });
            }

            return events;
        }

        private void UpdateStyle(List<GameEvent> events)
        {
            bool interrupted = !Player.Alive;
            foreach (GameEvent evt in events)
            {
                interrupted |= evt.Type == GameEventType.PlayerHit;
                int points = evt.Type switch
                {
                    GameEventType.Parry => 300,
                    GameEventType.ShieldBreak => 250,
                    GameEventType.EchoBounce or GameEventType.EnemyDie or GameEventType.BossDie => 150,
                    GameEventType.BossStagger => 400,
                    _ => 0,
                };
                if (points == 0) continue;
                StylePoints += points;
                PeakStyleCombo = Math.Max(++StyleCombo, PeakStyleCombo);
                StyleDecayTicks = 540;
            }
            if (interrupted) StyleCombo = StyleDecayTicks = 0;
        }

        public uint ComputeWorldHash()
        {
            Fnv1aHasher h = _hasher.Reset();
            h.Int(Tick)
                .String(Challenge == ChallengeModifier.GlassCannon ? "glass_cannon" :
                    Challenge == ChallengeModifier.Turbo ? "turbo" : "standard")
                .Int(StylePoints).Int(StyleCombo).Int(StyleDecayTicks)
                .Int(PeakStyleCombo).String(DynamicStyleRank.ToString())
                .UInt(Prng.GetState())
                .Int(HitstopTicks)
                .Int(SlowMoTicks)
                .Int(_respawnDelayTicks)
                .Int(DeathCount)
                .Int(ParryCount)
                .Int(EchoBounceCount)
                .Int(EnemiesKilled)
                .Bool(Cleared)
                .String(RankToString(Rank))
                .Int(_nextBulletId)
                .Float(_respawnX)
                .Float(_respawnY)
                .Bool(_latchedJump)
                .Bool(_latchedDash)
                .Bool(_latchedSlash)
                .Bool(_latchedEcho).Bool(_latchedCancel)
                .Bool(_hasLatchedDashDir)
                .Float(_latchedDashDirX)
                .Float(_latchedDashDirY)
                .Bool(_hasLatchedSlashDir)
                .Float(_latchedSlashMoveX)
                .Float(_latchedSlashMoveY)
                .Bool(_hasLatchedAim)
                .Float(_latchedAimX)
                .Float(_latchedAimY);

            Player.HashInto(h);
            Echo.HashInto(h);
            Partner.HashInto(h);
            if (RoadCleared) h.String("road-open");
            h.Bool(_cacheOpen).Bool(_memoryTaken).Int(Energy).Int(FreezeTicks).Bool(_latchedFreeze)
                .Int(_bossCrossTick).Bool(_bossFromEcho).Bool(Level.Chapter);

            h.Int(Enemies.Count);
            for (int i = 0; i < Enemies.Count; i++)
            {
                Enemies[i].HashInto(h);
            }

            h.Bool(Boss != null);
            if (Boss != null)
            {
                Boss.HashInto(h);
            }

            List<BulletEntity> sortedBullets = GetSortedActiveBullets();
            h.Int(sortedBullets.Count);
            for (int i = 0; i < sortedBullets.Count; i++)
            {
                BulletEntity b = sortedBullets[i];
                h.Int(b.Id)
                    .Float(b.X)
                    .Float(b.Y)
                    .Float(b.Vx)
                    .Float(b.Vy)
                    .Float(b.Radius)
                    .String(BulletOwnerToString(b.Owner))
                    .Bool(b.Parried)
                    .Int(b.LifeTicks);
            }

            h.Int(_plates.Count);
            for (int i = 0; i < _plates.Count; i++)
            {
                PlateRuntime p = _plates[i];
                h.String(p.Id).Bool(p.Pressed);
            }

            h.Int(_gates.Count);
            for (int i = 0; i < _gates.Count; i++)
            {
                GateRuntime g = _gates[i];
                h.String(g.Id).Bool(g.Open).Float(g.OpenAmount);
            }
            HashPuzzleNodesInto(h);

            h.Int(_crystals.Count);
            for (int i = 0; i < _crystals.Count; i++)
            {
                CrystalRuntime c = _crystals[i];
                h.String(c.Id).Bool(c.Active).Int(c.RespawnTicks);
            }

            h.Int(_checkpoints.Count);
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                CheckpointRuntime cp = _checkpoints[i];
                h.String(cp.Id).Bool(cp.Activated);
            }

            return h.Digest();
        }

        public bool AwaitCalibration;
        private bool CanExit()
        {
            if (CityExitBlocked || OldCity.Side(Level.Id) || AwaitCalibration) return false;
            bool bossCleared = Boss == null || !Boss.Alive;
            if (Level.Id == "dojo")
                bossCleared = !Enemies.Exists(e => e.Alive && (e.Hammer || e.Drone));
            if (Level.Id == "forge" || Level.Id=="knight" || Level.Id=="hunt-yard") bossCleared = !Enemies.Exists(e => e.Alive);
            int trial = Level.Chapter ? Array.IndexOf(ChapterRun.Trials, Level.Id) : -1;
            if (trial >= 0)
                bossCleared = ChapterRun.TrialReady(trial, EchoBounceCount, ParryCount, Enemies.Exists(e=>e.Alive) ? 1 : 0);
            return bossCleared;
        }

        public WorldView ToWorldView()
        {
            List<BulletEntity> sortedBullets = GetSortedActiveBullets();
            BulletView[] bulletViews = new BulletView[sortedBullets.Count];
            for (int i = 0; i < sortedBullets.Count; i++)
            {
                BulletEntity b = sortedBullets[i];
                bulletViews[i] = new BulletView
                {
                    Id = b.Id,
                    X = b.X,
                    Y = b.Y,
                    PrevX = b.PrevX,
                    PrevY = b.PrevY,
                    Vx = b.Vx,
                    Vy = b.Vy,
                    Radius = b.Radius,
                    Owner = b.Owner,
                    Parried = b.Parried,
                    Active = b.Active,
                };
            }

            PlateView[] plateViews = new PlateView[_plates.Count];
            for (int i = 0; i < _plates.Count; i++)
            {
                PlateRuntime p = _plates[i];
                plateViews[i] = new PlateView
                {
                    Id = p.Id,
                    X = p.X,
                    Y = p.Y,
                    W = p.W,
                    H = p.H,
                    Pressed = p.Pressed,
                };
            }

            GateView[] gateViews = new GateView[_gates.Count];
            for (int i = 0; i < _gates.Count; i++)
            {
                GateRuntime g = _gates[i];
                gateViews[i] = new GateView
                {
                    Id = g.Id,
                    X = g.X,
                    Y = g.Y,
                    W = g.W,
                    H = g.H,
                    PlateId = g.PlateId,
                    Open = g.Open,
                    OpenAmount = g.OpenAmount,
                };
            }

            CrystalView[] crystalViews = new CrystalView[_crystals.Count];
            for (int i = 0; i < _crystals.Count; i++)
            {
                CrystalRuntime c = _crystals[i];
                crystalViews[i] = new CrystalView
                {
                    Id = c.Id,
                    X = c.X,
                    Y = c.Y,
                    Active = c.Active,
                    RespawnRatio = c.Active ? 1f : 1f - (float)c.RespawnTicks / CrystalRespawnTicks,
                };
            }

            CheckpointView[] checkpointViews = new CheckpointView[_checkpoints.Count];
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                CheckpointRuntime cp = _checkpoints[i];
                checkpointViews[i] = new CheckpointView
                {
                    Id = cp.Id,
                    X = cp.X,
                    Y = cp.Y,
                    Activated = cp.Activated,
                };
            }

            EnemyView[] enemyViews = new EnemyView[Enemies.Count];
            for (int i = 0; i < Enemies.Count; i++)
            {
                enemyViews[i] = Enemies[i].ToView();
                enemyViews[i].Reinforced = HasRelaySupport(Enemies[i]);
            }

            RayDebug[] rayCopies = new RayDebug[Rays.Count];
            for (int i = 0; i < Rays.Count; i++)
            {
                RayDebug r = Rays[i];
                rayCopies[i] = new RayDebug
                {
                    X1 = r.X1,
                    Y1 = r.Y1,
                    X2 = r.X2,
                    Y2 = r.Y2,
                    Hit = r.Hit,
                    Label = r.Label,
                };
            }

            const float tileSize = GameConstants.TileSize;

            return new WorldView
            {
                Level = Level,
                Challenge = Challenge,
                StylePoints = StylePoints,
                StyleCombo = StyleCombo,
                StyleDecayTicks = StyleDecayTicks,
                PeakStyleCombo = PeakStyleCombo,
                DynamicStyleRank = DynamicStyleRank,
                Tick = Tick,
                ElapsedSec = ElapsedSec,
                Mode = Mode,
                HitstopTicks = HitstopTicks,
                SlowMoTimer = SlowMoTicks * GameConstants.FixedDtF,
                DeathCount = DeathCount,
                ParryCount = ParryCount,
                EchoBounceCount = EchoBounceCount,
                EnemiesKilled = EnemiesKilled,
                Player = Player.ToView(Echo.State, Echo.RecordCount),
                Echo = Echo.ToView(),
                Partner = Partner.State == EchoState.Active ? Partner.ToView() : null,
                Energy = Energy, FreezeTicks = FreezeTicks, CacheOpen=_cacheOpen, MemoryTaken=_memoryTaken,
                Enemies = enemyViews,
                Boss = Boss != null ? Boss.ToView() : null,
                Bullets = bulletViews,
                Plates = plateViews,
                Gates = gateViews,
                PuzzleNodes = BuildPuzzleNodeViews(),
                Crystals = crystalViews,
                Checkpoints = checkpointViews,
                Rays = rayCopies,
                StateHash = ComputeWorldHash(),
                BulletPoolActive = Bullets.ActiveCount,
                BulletPoolPeak = Bullets.PeakActive,
                BulletPoolCap = Bullets.Capacity,
                Cleared = Cleared,
                Rank = Rank,
                SpawnWorld = new Vec2(
                    Level.Spawn.Tx * tileSize + tileSize * 0.5f,
                    Level.Spawn.Ty * tileSize + tileSize * 0.5f),
                GoalReady = CanExit(),
                GoalWorld = new Vec2(
                    Level.Goal.Tx * tileSize + tileSize * 0.5f,
                    Level.Goal.Ty * tileSize + tileSize * 0.5f),
            };
        }

        public int GetEntityCount()
        {
            int count = 1; // player
            if (Echo.State == EchoState.Active)
            {
                count++;
            }
            for (int i = 0; i < Enemies.Count; i++)
            {
                if (Enemies[i].Alive)
                {
                    count++;
                }
            }
            if (Boss != null && Boss.Alive)
            {
                count++;
            }
            count += Bullets.ActiveCount;
            count += _plates.Count + _gates.Count + _crystals.Count;
            return count;
        }

        private void RebuildWorldEntities()
        {
            const float tileSize = GameConstants.TileSize;

            Enemies.Clear();
            if (Level.Enemies != null)
            {
                for (int i = 0; i < Level.Enemies.Count; i++)
                {
                    Enemies.Add(new EnemyEntity(Level.Enemies[i], Level.Chapter ? ChapterRun.Zone(Level.Id) : 0, CombatDepth));
                }
            }

            Boss = Level.Boss != null ? new BossArchon(Level.Boss, Pro) { Enhanced = Level.Chapter } : null;

            _plates.Clear();
            if (Level.Plates != null)
            {
                for (int i = 0; i < Level.Plates.Count; i++)
                {
                    PlateDef p = Level.Plates[i];
                    _plates.Add(new PlateRuntime(
                        p.Id,
                        p.Tx * tileSize,
                        (p.Ty + 1) * tileSize - PlateHeightPx,
                        Math.Max(1, p.WidthTiles) * tileSize,
                        PlateHeightPx));
                }
            }

            _gates.Clear();
            if (Level.Gates != null)
            {
                for (int i = 0; i < Level.Gates.Count; i++)
                {
                    GateDef g = Level.Gates[i];
                    _gates.Add(new GateRuntime(
                        g.Id,
                        g.Tx * tileSize,
                        g.Ty * tileSize,
                        tileSize,
                        Math.Max(1, g.HeightTiles) * tileSize,
                        g.PlateId,
                        g.Inverted));
                }
            }
            InitPuzzleNodes();

            _crystals.Clear();
            if (Level.Crystals != null)
            {
                for (int i = 0; i < Level.Crystals.Count; i++)
                {
                    CrystalDef c = Level.Crystals[i];
                    _crystals.Add(new CrystalRuntime(
                        c.Id,
                        c.Tx * tileSize + tileSize * 0.5f,
                        c.Ty * tileSize + tileSize * 0.5f));
                }
            }

            _checkpoints.Clear();
            if (Level.Checkpoints != null)
            {
                for (int i = 0; i < Level.Checkpoints.Count; i++)
                {
                    CheckpointDef cp = Level.Checkpoints[i];
                    _checkpoints.Add(new CheckpointRuntime(
                        cp.Id,
                        cp.Tx,
                        cp.Ty,
                        cp.Tx * tileSize + tileSize * 0.5f,
                        cp.Ty * tileSize + tileSize * 0.5f));
                }
            }
        }

        private void SyncPrevPositions()
        {
            Player.PrevX = Player.X;
            Player.PrevY = Player.Y;
            Partner.PrevX = Partner.X; Partner.PrevY = Partner.Y;
            Echo.PrevX = Echo.X;
            Echo.PrevY = Echo.Y;
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyEntity e = Enemies[i];
                e.PrevX = e.X;
                e.PrevY = e.Y;
            }
            if (Boss != null)
            {
                Boss.PrevX = Boss.X;
                Boss.PrevY = Boss.Y;
            }
            IReadOnlyList<BulletEntity> activeBullets = Bullets.GetActiveItems();
            for (int i = 0; i < activeBullets.Count; i++)
            {
                BulletEntity b = activeBullets[i];
                b.PrevX = b.X;
                b.PrevY = b.Y;
            }
        }

        private void SpawnBulletInternal(
            float x,
            float y,
            float vx,
            float vy,
            BulletOwner owner,
            float radius = 5f)
        {
            if(Pro && owner==BulletOwner.Enemy)
            {
                radius*=1.65f;
                for(int n=-1;n<=1;n++)
                {
                    float a=n*.17f,c=(float)Math.Cos(a),s=(float)Math.Sin(a);
                    EmitRound(x,y,2*(vx*c-vy*s),2*(vx*s+vy*c),owner,radius);
                }
                return;
            }
            EmitRound(x,y,vx,vy,owner,radius);
        }

        private void EmitRound(float x,float y,float vx,float vy,BulletOwner owner,float radius)
        {
            BulletEntity? b = Bullets.Acquire();
            if (b == null)
            {
                return;
            }
            b.Id = _nextBulletId++;
            b.X = x;
            b.Y = y;
            b.PrevX = x;
            b.PrevY = y;
            b.Vx = vx;
            b.Vy = vy;
            b.Radius = radius;
            b.Owner = owner;
            b.Parried = false;
            b.Active = true;
            b.LifeTicks = BulletMaxLifeTicks;
        }

        private void UpdatePlatesAndGates(List<GameEvent> events)
        {
            RectF pRect = Player.GetRect();
            bool echoActive = Echo.State == EchoState.Active;
            RectF eRect = echoActive ? Echo.GetRect() : default;

            for (int i = 0; i < _plates.Count; i++)
            {
                PlateRuntime plate = _plates[i];
                RectF sensor = new RectF(plate.X, plate.Y - 8f, plate.W, plate.H + 10f);
                bool nowPressed =
                    (Player.Alive && Physics2D.RectOverlap(pRect, sensor)) ||
                    (echoActive && Physics2D.RectOverlap(eRect, sensor)) ||
                    (Partner.State == EchoState.Active && Physics2D.RectOverlap(Partner.GetRect(), sensor));

                if (nowPressed != plate.Pressed)
                {
                    plate.Pressed = nowPressed;
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.PlateToggle,
                        X = plate.X + plate.W * 0.5f,
                        Y = plate.Y,
                        Id = plate.Id,
                        Pressed = nowPressed,
                    });
                }
            }

            float delta = GateSpeedPerSec * GameConstants.FixedDtF;
            for (int i = 0; i < _gates.Count; i++)
            {
                GateRuntime gate = _gates[i];
                bool signalOn = EvaluateGateSignal(gate.PlateId);

                bool shouldBeOpen = RoadCleared || (gate.Inverted ? !signalOn : signalOn);
                gate.Open = shouldBeOpen;
                if (shouldBeOpen)
                {
                    gate.OpenAmount = Math.Min(1f, gate.OpenAmount + delta);
                }
                else
                {
                    gate.OpenAmount = Math.Max(0f, gate.OpenAmount - delta);
                }
            }
        }

        private void UpdateCrystals(List<GameEvent> events)
        {
            RectF pRect = Player.GetRect();
            for (int i = 0; i < _crystals.Count; i++)
            {
                CrystalRuntime c = _crystals[i];
                if (!c.Active)
                {
                    c.RespawnTicks--;
                    if (c.RespawnTicks <= 0)
                    {
                        c.Active = true;
                        c.RespawnTicks = 0;
                    }
                    continue;
                }

                RectF cRect = new RectF(c.X - 12f, c.Y - 12f, 24f, 24f);
                if (Player.Alive && Physics2D.RectOverlap(pRect, cRect))
                {
                    c.Active = false;
                    c.RespawnTicks = CrystalRespawnTicks;
                    Player.RefreshDash();
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.CrystalPickup,
                        X = c.X,
                        Y = c.Y,
                        Id = c.Id,
                    });
                }
            }
        }

        private void UpdateCheckpoints(List<GameEvent> events)
        {
            const float tileSize = GameConstants.TileSize;
            RectF pRect = Player.GetRect();
            List<SolidRect> closedGates = GetClosedGateSolids();
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                CheckpointRuntime cp = _checkpoints[i];
                if (cp.Activated)
                {
                    continue;
                }
                RectF cpRect = new RectF(
                    cp.Tx * tileSize,
                    cp.Ty * tileSize - 16f,
                    tileSize,
                    tileSize + 16f);
                if (Player.Alive && Physics2D.RectOverlap(pRect, cpRect))
                {
                    Vec2 pos = SpawnPosForTile(cp.Tx, cp.Ty);
                    if (IsSpawnPosSafe(pos.X, pos.Y, closedGates))
                    {
                        cp.Activated = true;
                        _respawnX = pos.X;
                        _respawnY = pos.Y;
                        events.Add(new GameEvent
                        {
                            Type = GameEventType.Checkpoint,
                            X = cp.X,
                            Y = cp.Y,
                            Id = cp.Id,
                        });
                    }
                    else
                    {
                        Vec2 fallback = SpawnPosForTile(Level.Spawn.Tx, Level.Spawn.Ty);
                        _respawnX = fallback.X;
                        _respawnY = fallback.Y;
                    }
                }
            }
        }

        private bool IsSpawnPosSafe(float x, float y, IReadOnlyList<SolidRect> closedGates)
        {
            RectF rect = new RectF(x, y, GameConstants.PlayerW, GameConstants.PlayerH);
            if (Physics2D.OverlapsAnySolid(Level, closedGates, x, y, GameConstants.PlayerW, GameConstants.PlayerH))
            {
                return false;
            }
            if (Physics2D.IsPointOrRectOnSpike(Level, rect))
            {
                return false;
            }
            return true;
        }

        private void ResetPlatesAndGatesToInitial()
        {
            for (int i = 0; i < _plates.Count; i++)
            {
                _plates[i].Pressed = false;
            }
            for (int i = 0; i < _gates.Count; i++)
            {
                GateRuntime g = _gates[i];
                g.Open = g.Inverted;
                g.OpenAmount = g.Inverted ? 1f : 0f;
            }
            ResetPuzzleNodesToInitial();
        }

        public void ClearLatchedInputs()
        {
            _latchedJump = false;
            _latchedDash = false;
            _latchedSlash = false;
            _latchedEcho = _latchedCancel = _latchedFreeze = false;
            _latchedDashDirX = 0f;
            _latchedDashDirY = 0f;
            _hasLatchedDashDir = false;
            _latchedSlashMoveX = 0f;
            _latchedSlashMoveY = 0f;
            _hasLatchedSlashDir = false;
            _latchedAimX = 0f;
            _latchedAimY = 0f;
            _hasLatchedAim = false;
        }

        private void LatchEdgeInputs(InputFrame input)
        {
            if (input.JumpPressed)
            {
                _latchedJump = true;
            }
            if (input.DashPressed)
            {
                _latchedDash = true;
                _latchedDashDirX = input.MoveX;
                _latchedDashDirY = input.MoveY;
                _hasLatchedDashDir = true;
            }
            if (input.SlashPressed)
            {
                _latchedSlash = true;
                _latchedSlashMoveX = input.MoveX;
                _latchedSlashMoveY = input.MoveY;
                _hasLatchedSlashDir = true;
                _latchedAimX = input.AimX;
                _latchedAimY = input.AimY;
                _hasLatchedAim = true;
            }
            _latchedCancel |= input.CancelEcho;
            _latchedFreeze |= input.Freeze;
            if (input.EchoPressed)
            {
                _latchedEcho = true;
            }
        }

        private void ResolveSlashesAndParries(List<GameEvent> events)
        {
            SlashHitbox playerSlash = Player.GetSlashHitbox();
            if (playerSlash.Active)
            {
                if (Cache>=0 && !_cacheOpen && Physics2D.RectOverlap(playerSlash.Rect,Cover))
                {
                    _cacheOpen=true;
                    events.Add(new GameEvent{Type=GameEventType.ShieldBreak,X=Cover.X+16,Y=Cover.Y+32});
                }
                ApplySlash(
                    BulletOwner.Player,
                    playerSlash.EventId,
                    playerSlash.Rect,
                    playerSlash.DirX,
                    playerSlash.DirY,
                    Player.X + Player.W * 0.5f,
                    events);
            }

            ResolveEcho(Echo, events);
            ResolveEcho(Partner, events);
        }

        private void ResolveEcho(ChronoEchoSystem source, List<GameEvent> events)
        {
            EchoSlashHitbox echoSlash = source.GetSlashHitbox();
            if (echoSlash.Active)
            {
                _attackingEcho = source;
                ApplySlash(
                    BulletOwner.Echo,
                    echoSlash.EventId,
                    echoSlash.Rect,
                    echoSlash.DirX,
                    echoSlash.DirY,
                    source.X + source.W * 0.5f,
                    events);
                _attackingEcho = null;
            }
        }

        private bool CanSlashHit(BulletOwner owner, int eventId, string targetKey)
        {
            if (owner == BulletOwner.Player)
            {
                return !_playerSlashHits.Contains(MakeSlashKey(eventId, targetKey));
            }
            return Attacker.CanHitTarget(eventId, targetKey);
        }

        private void MarkSlashHit(BulletOwner owner, int eventId, string targetKey)
        {
            if (owner == BulletOwner.Player)
            {
                _playerSlashHits.Add(MakeSlashKey(eventId, targetKey));
            }
            else
            {
                Attacker.MarkTargetHit(eventId, targetKey);
            }
        }

        private void ApplySlash(
            BulletOwner owner,
            int eventId,
            RectF slashRect,
            float dirX,
            float dirY,
            float attackerX,
            List<GameEvent> events)
        {
            TriggerPuzzleNodesBySlash(slashRect, events);
            // 1. Parry incoming enemy bullets overlapping slash rect
            List<BulletEntity> sortedBullets = GetSortedActiveBullets();
            for (int i = 0; i < sortedBullets.Count; i++)
            {
                BulletEntity b = sortedBullets[i];
                if (!b.Active || b.Owner != BulletOwner.Enemy)
                {
                    continue;
                }
                RectF bRect = new RectF(
                    b.X - b.Radius - 4f,
                    b.Y - b.Radius - 4f,
                    (b.Radius + 4f) * 2f,
                    (b.Radius + 4f) * 2f);
                if (!Physics2D.RectOverlap(slashRect, bRect))
                {
                    continue;
                }

                string key = "bullet:" + b.Id.ToString(CultureInfo.InvariantCulture);
                if (!CanSlashHit(owner, eventId, key))
                {
                    continue;
                }
                MarkSlashHit(owner, eventId, key);

                float prevSpeed = (float)Math.Sqrt((double)b.Vx * b.Vx + (double)b.Vy * b.Vy);
                float newSpeed = Math.Max(460f, prevSpeed * 1.8f);
                Vec2 aim = FindParryReflectDir(b.X, b.Y, dirX, dirY, b.Vx, b.Vy);

                b.Owner = owner;
                b.Parried = true;
                b.Vx = aim.X * newSpeed;
                b.Vy = aim.Y * newSpeed;
                b.LifeTicks = 360;

                ParryCount++;
                HitstopTicks = Math.Max(HitstopTicks, GameConstants.HitstopParryTicks);
                SlowMoTicks = Math.Max(SlowMoTicks, ParrySlowMoTicks);
                if (owner == BulletOwner.Player)
                {
                    Player.RefreshDash();
                }

                events.Add(new GameEvent
                {
                    Type = GameEventType.Parry,
                    X = b.X,
                    Y = b.Y,
                    Intensity = 1f,
                });
            }

            // 2. Melee hits on enemies
            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyEntity enemy = Enemies[i];
                if (!enemy.Alive)
                {
                    continue;
                }
                if (!Physics2D.RectOverlap(slashRect, enemy.GetRect()))
                {
                    continue;
                }

                string key = "enemy:" + enemy.Id;
                if (!CanSlashHit(owner, eventId, key))
                {
                    continue;
                }
                MarkSlashHit(owner, eventId, key);

                StrikeKind strike = owner == BulletOwner.Echo ? Attacker.Strike : Player.Strike;
                bool fromEcho = owner == BulletOwner.Echo;
                bool cross = enemy.LastEcho != fromEcho && Tick - enemy.LastStrikeTick <= 24;
                bool heavy = strike == StrikeKind.Charged;
                bool execute = heavy && (enemy.Hammer || enemy.Drone) && enemy.Stunned && !fromEcho;
                int power = execute ? (enemy.Id=="knight" ? 6 : enemy.Hp) : heavy ? 3 : strike == StrikeKind.Riposte || cross ? 2 : 1;
                // The relay gives its partner temporary poise against light strikes.
                bool reinforced = !heavy && !cross && HasRelaySupport(enemy);
                if (enemy.Id=="knight" && !heavy && !cross && !enemy.Stunned && (attackerX-enemy.X-enemy.W/2)*enemy.Facing>0)
                {
                    events.Add(new GameEvent{Type=GameEventType.ShieldBlock,X=enemy.X,Y=enemy.Y});
                    continue;
                }
                EnemyDamageResult res = enemy.Damage(power, events, attackerX, heavy || cross, fromEcho);
                if (res.Dealt > 0)
                {
                    enemy.LastEcho = fromEcho;
                    enemy.LastStrikeTick = Tick;
                    void Signal(GameEventType type) => events.Add(new GameEvent { Type=type, X=enemy.X+enemy.W/2, Y=enemy.Y+enemy.H/2 });
                    if (cross) Signal(GameEventType.Cross);
                    if (execute) Signal(GameEventType.Execute);
                    if (!fromEcho && strike == StrikeKind.Plunge) Signal(GameEventType.Pogo);
                    if (enemy.Alive && !enemy.Stunned && !enemy.Dummy && (enemy.Hammer || enemy.Drone || enemy.Kind != EnemyKind.Turret))
                    {
                        enemy.Poise -= heavy ? 3 : strike == StrikeKind.Finisher ? 2 : 1;
                        if (enemy.Poise <= 0) { enemy.BreakPoise(); Signal(GameEventType.PoiseBreak); }
                    }
                    if (!reinforced) enemy.ApplyImpact(strike, attackerX);
                    if (owner == BulletOwner.Player) Player.OnStrikeDamage();
                }
                if (res.Blocked && owner == BulletOwner.Player && res.KnockbackDir != 0)
                {
                    Player.Vx = res.KnockbackDir * 190f;
                }
                if (res.ShieldBroken)
                {
                    HitstopTicks = Math.Max(HitstopTicks, GameConstants.HitstopKillTicks);
                }
                if (res.Killed)
                {
                    EnemiesKilled++;
                    HitstopTicks = Math.Max(HitstopTicks, GameConstants.HitstopKillTicks);
                }
            }

            // 3. Melee hits (and lance parry!) on Boss
            if (Boss != null && Boss.Alive && (Physics2D.RectOverlap(slashRect, Boss.GetRect()) ||
                (Boss.IsLanceLunging() && Physics2D.RectOverlap(slashRect, Boss.LanceBlade()))))
            {
                string key = "boss:" + Boss.Id;
                if (CanSlashHit(owner, eventId, key))
                {
                    MarkSlashHit(owner, eventId, key);

                    if (Boss.IsLanceLunging())
                    {
                        if ((owner == BulletOwner.Echo ? Attacker.CanCounterLance : Player.CanCounterLance) && Boss.ParryLance(events))
                        {
                            ParryCount++;
                            HitstopTicks = Math.Max(HitstopTicks, GameConstants.HitstopParryTicks);
                            SlowMoTicks = Math.Max(SlowMoTicks, ParrySlowMoTicks);
                            if (owner == BulletOwner.Player)
                            {
                                Player.RefreshDash();
                            }
                            events.Add(new GameEvent
                            {
                                Type = GameEventType.Parry,
                                X = Boss.X + Boss.W * 0.5f,
                                Y = Boss.Y + Boss.H * 0.5f,
                                Intensity = 1.3f,
                            });
                        }
                    }
                    else
                    {
                        var bossStrike = owner == BulletOwner.Player ? Player.Strike : Attacker.Strike;
                        int damage = bossStrike == StrikeKind.Charged ? 3 : bossStrike == StrikeKind.Riposte ? 2 : 1;
                        bool spectral = owner == BulletOwner.Echo;
                        bool sync = Level.Chapter && spectral != _bossFromEcho && Tick - _bossCrossTick <= 24;
                        BossDamageResult res = Boss.Damage(sync ? damage + 1 : damage, attackerX, sync, events);
                        if (res.Dealt > 0 || res.Blocked)
                        {
                            _bossCrossTick = Tick;
                            _bossFromEcho = spectral;
                        }
                        if (res.Dealt > 0 && owner == BulletOwner.Player) Player.OnStrikeDamage();
                        if (res.Blocked && owner == BulletOwner.Player && res.KnockbackDir != 0)
                        {
                            Player.Vx = res.KnockbackDir * 210f;
                        }
                        if (res.Killed || res.Staggered || res.PhaseChanged)
                        {
                            HitstopTicks = Math.Max(HitstopTicks, GameConstants.HitstopParryTicks);
                        }
                    }
                }
            }
        }

        private Vec2 FindParryReflectDir(
            float bx,
            float by,
            float slashDirX,
            float slashDirY,
            float oldVx,
            float oldVy)
        {
            float bestX = 0f;
            float bestY = 0f;
            float bestDistSq = 560f * 560f;
            bool found = false;

            // Prioritize unpowered PrismTarget receivers in the player's slash direction
            for (int i = 0; i < _puzzleNodes.Count; i++)
            {
                PuzzleNodeRuntime n = _puzzleNodes[i];
                if (n.Kind != PuzzleNodeKind.PrismTarget || n.Active) continue;
                float nx = n.X + n.W * 0.5f;
                float ny = n.Y + n.H * 0.5f;
                float dx = nx - bx;
                float dy = ny - by;
                float dSq = dx * dx + dy * dy;
                if (dSq > 1f && dSq < bestDistSq)
                {
                    RaycastHit sight = Physics2D.RaycastWorld(Level, GetClosedGateSolids(), bx, by, nx, ny);
                    if (!sight.Hit)
                    {
                        bestDistSq = dSq;
                        bestX = dx;
                        bestY = dy;
                        found = true;
                    }
                }
            }
            if (found)
            {
                float len = (float)Math.Sqrt((double)bestX * bestX + (double)bestY * bestY);
                if (len > 1e-4f) return new Vec2(bestX / len, bestY / len);
            }

            for (int i = 0; i < Enemies.Count; i++)
            {
                EnemyEntity e = Enemies[i];
                if (!e.Alive)
                {
                    continue;
                }
                float dx = (e.X + e.W * 0.5f) - bx;
                float dy = (e.Y + e.H * 0.5f) - by;
                float dSq = dx * dx + dy * dy;
                if (dSq > 1f && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestX = dx;
                    bestY = dy;
                    found = true;
                }
            }

            if (Boss != null && Boss.Alive)
            {
                float dx = (Boss.X + Boss.W * 0.5f) - bx;
                float dy = (Boss.Y + Boss.H * 0.5f) - by;
                float dSq = dx * dx + dy * dy;
                if (dSq > 1f && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestX = dx;
                    bestY = dy;
                    found = true;
                }
            }

            if (found)
            {
                float len = (float)Math.Sqrt((double)bestX * bestX + (double)bestY * bestY);
                if (len > 1e-4f)
                {
                    return new Vec2(bestX / len, bestY / len);
                }
            }

            float slashLen = (float)Math.Sqrt((double)slashDirX * slashDirX + (double)slashDirY * slashDirY);
            if (slashLen > 1e-4f)
            {
                return new Vec2(slashDirX / slashLen, slashDirY / slashLen);
            }

            float oldLen = (float)Math.Sqrt((double)oldVx * oldVx + (double)oldVy * oldVy);
            if (oldLen > 1e-4f)
            {
                return new Vec2(-oldVx / oldLen, -oldVy / oldLen);
            }

            return new Vec2(1f, 0f);
        }

        private void UpdateBullets(IReadOnlyList<SolidRect> closedGates, List<GameEvent> events)
        {
            List<BulletEntity> sorted = GetSortedActiveBullets();
            float worldMaxX = Level.Width * GameConstants.TileSize + 128f;
            float worldMaxY = Level.Height * GameConstants.TileSize + 128f;
            RectF pRect = Player.GetRect();

            for (int i = 0; i < sorted.Count; i++)
            {
                BulletEntity b = sorted[i];
                if (!b.Active)
                {
                    continue;
                }

                b.PrevX = b.X;
                b.PrevY = b.Y;
                float nextX = b.X + b.Vx * GameConstants.FixedDtF;
                float nextY = b.Y + b.Vy * GameConstants.FixedDtF;

                // Bullet CCD raycast against solid tiles + closed gates (zero tunneling, radius-aware)
                RaycastHit wallHit = Physics2D.RaycastWorld(
                    Level,
                    closedGates,
                    b.PrevX,
                    b.PrevY,
                    nextX,
                    nextY,
                    b.Radius);
                float endX = wallHit.Hit ? wallHit.X : nextX;
                float endY = wallHit.Hit ? wallHit.Y : nextY;

                if (b.Parried)
                {
                    Rays.Add(new RayDebug
                    {
                        X1 = b.PrevX,
                        Y1 = b.PrevY,
                        X2 = endX,
                        Y2 = endY,
                        Hit = wallHit.Hit,
                        Label = "parry-ccd:" + b.Id.ToString(CultureInfo.InvariantCulture),
                    });
                }

                bool consumed = false;

                if (b.Owner == BulletOwner.Enemy)
                {
                    if (Player.Alive &&
                        SegmentIntersectsRect(b.PrevX, b.PrevY, endX, endY, pRect, b.Radius))
                    {
                        if (!Player.Dodge(events)) Player.Damage(1, events, b.Vx, DamageSource.Projectile);
                        consumed = true;
                    }
                }
                else
                {
                    // Player or Echo reflected bullet damages enemies & boss!
                    for (int j = 0; j < Enemies.Count; j++)
                    {
                        EnemyEntity enemy = Enemies[j];
                        if (!enemy.Alive)
                        {
                            continue;
                        }
                        if (SegmentIntersectsRect(b.PrevX, b.PrevY, endX, endY, enemy.GetRect(), b.Radius))
                        {
                            EnemyDamageResult res = enemy.Damage(2, events, b.PrevX, b.Parried);
                            if (res.ShieldBroken || res.Killed)
                            {
                                HitstopTicks = Math.Max(HitstopTicks, GameConstants.HitstopKillTicks);
                            }
                            if (res.Killed)
                            {
                                EnemiesKilled++;
                            }
                            consumed = true;
                            break;
                        }
                    }

                    if (!consumed && TriggerPuzzleNodesByBullet(b.PrevX, b.PrevY, endX, endY, b.Radius, b.Parried, events))
                    {
                        consumed = true;
                    }

                    if (!consumed &&
                        Boss != null &&
                        Boss.Alive &&
                        SegmentIntersectsRect(b.PrevX, b.PrevY, endX, endY, Boss.GetRect(), b.Radius))
                    {
                        BossDamageResult res = Boss.Damage(3, b.PrevX, b.Parried, events);
                        if (res.Staggered || res.Killed || res.PhaseChanged || res.ShieldBroken)
                        {
                            HitstopTicks = Math.Max(HitstopTicks, GameConstants.HitstopParryTicks);
                        }
                        consumed = true;
                    }
                }

                if (consumed || wallHit.Hit)
                {
                    Bullets.Release(b);
                    continue;
                }

                b.X = nextX;
                b.Y = nextY;
                b.LifeTicks--;

                if (b.LifeTicks <= 0 ||
                    b.X < -128f ||
                    b.X > worldMaxX ||
                    b.Y < -128f ||
                    b.Y > worldMaxY)
                {
                    Bullets.Release(b);
                }
            }
        }

        private List<BulletEntity> GetSortedActiveBullets()
        {
            IReadOnlyList<BulletEntity> active = Bullets.GetActiveItems();
            _sortedBulletsScratch.Clear();
            for (int i = 0; i < active.Count; i++)
            {
                BulletEntity b = active[i];
                if (b.Active)
                {
                    _sortedBulletsScratch.Add(b);
                }
            }
            _sortedBulletsScratch.Sort(BulletIdComparison);
            return _sortedBulletsScratch;
        }

        private RankGrade ComputeRank()
        {
            float par = Math.Max(5f, Level.ParTimeSec);
            if (DeathCount == 0 &&
                (ElapsedSec <= par * 1.15f || (ElapsedSec <= par * 1.35f && ParryCount >= 2)))
            {
                return RankGrade.S;
            }
            if (DeathCount <= 1 && ElapsedSec <= par * 1.5f)
            {
                return RankGrade.A;
            }
            if (DeathCount <= 3 && ElapsedSec <= par * 2.2f)
            {
                return RankGrade.B;
            }
            return RankGrade.C;
        }

        private static BulletEntity CreateBlankBullet()
        {
            return new BulletEntity
            {
                Id = 0,
                X = 0f,
                Y = 0f,
                PrevX = 0f,
                PrevY = 0f,
                Vx = 0f,
                Vy = 0f,
                Radius = 5f,
                Owner = BulletOwner.Enemy,
                Parried = false,
                Active = false,
                LifeTicks = 0,
            };
        }

        private static void ResetBullet(BulletEntity b)
        {
            b.Id = 0;
            b.X = 0f;
            b.Y = 0f;
            b.PrevX = 0f;
            b.PrevY = 0f;
            b.Vx = 0f;
            b.Vy = 0f;
            b.Radius = 5f;
            b.Owner = BulletOwner.Enemy;
            b.Parried = false;
            b.Active = false;
            b.LifeTicks = 0;
        }

        private static int CompareBulletsById(BulletEntity a, BulletEntity b)
        {
            return a.Id.CompareTo(b.Id);
        }

        private static bool SegmentIntersectsRect(
            float x1,
            float y1,
            float x2,
            float y2,
            RectF r,
            float pad)
        {
            float minX = r.X - pad;
            float maxX = r.X + r.W + pad;
            float minY = r.Y - pad;
            float maxY = r.Y + r.H + pad;

            float dx = x2 - x1;
            float dy = y2 - y1;
            float t0 = 0f;
            float t1 = 1f;

            if (dx == 0f)
            {
                if (x1 < minX || x1 > maxX)
                {
                    return false;
                }
            }
            else
            {
                float invDx = 1f / dx;
                float tx1 = (minX - x1) * invDx;
                float tx2 = (maxX - x1) * invDx;
                if (tx1 > tx2)
                {
                    float tmp = tx1;
                    tx1 = tx2;
                    tx2 = tmp;
                }
                if (tx1 > t0) t0 = tx1;
                if (tx2 < t1) t1 = tx2;
                if (t0 > t1) return false;
            }

            if (dy == 0f)
            {
                if (y1 < minY || y1 > maxY)
                {
                    return false;
                }
            }
            else
            {
                float invDy = 1f / dy;
                float ty1 = (minY - y1) * invDy;
                float ty2 = (maxY - y1) * invDy;
                if (ty1 > ty2)
                {
                    float tmp = ty1;
                    ty1 = ty2;
                    ty2 = tmp;
                }
                if (ty1 > t0) t0 = ty1;
                if (ty2 < t1) t1 = ty2;
                if (t0 > t1) return false;
            }

            return t0 <= t1 && t1 >= 0f && t0 <= 1f;
        }

        private static Vec2 SpawnPosForTile(int tx, int ty)
        {
            const float tileSize = GameConstants.TileSize;
            return new Vec2(
                tx * tileSize + (tileSize - GameConstants.PlayerW) * 0.5f,
                (ty + 1) * tileSize - GameConstants.PlayerH);
        }

        private static string MakeSlashKey(int eventId, string targetKey)
        {
            return eventId.ToString(CultureInfo.InvariantCulture) + ":" + targetKey;
        }

        private static string RankToString(RankGrade rank)
        {
            switch (rank)
            {
                case RankGrade.S: return "S";
                case RankGrade.A: return "A";
                case RankGrade.B: return "B";
                case RankGrade.C: return "C";
                default: return "C";
            }
        }

        private static string BulletOwnerToString(BulletOwner owner)
        {
            switch (owner)
            {
                case BulletOwner.Enemy: return "enemy";
                case BulletOwner.Player: return "player";
                case BulletOwner.Echo: return "echo";
                default: return "enemy";
            }
        }
    }
}
