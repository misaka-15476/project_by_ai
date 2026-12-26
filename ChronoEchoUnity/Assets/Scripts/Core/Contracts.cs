#nullable enable
using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    /// <summary>
    /// Frozen simulation constants for CHRONO-ECHO // 时序回响.
    /// </summary>
    public static class GameConstants
    {
        public const float TileSize = 32f;
        public const int TileSizeInt = 32;
        public const double FixedDt = 1.0 / 120.0;
        public const float FixedDtF = 1f / 120f;
        public const double FixedStepEps = 1e-9;
        public const double MaxFrameDt = 0.05;
        public const int MaxSubsteps = 6;
        public const int EchoMaxFrames = 360;

        public const float PlayerW = 20f;
        public const float PlayerH = 30f;
        public const float EchoW = 20f;
        public const float EchoH = 30f;

        public const int CoyoteTicks = 12;
        public const int JumpBufferTicks = 14;
        public const int HitstopParryTicks = 6;
        public const int HitstopKillTicks = 4;

        public const int MaxLevelWidth = 120;
        public const int MinLevelWidth = 20;
        public const int MaxLevelHeight = 40;
        public const int MinLevelHeight = 12;

        public const uint DefaultSeed = 0xC4E02026u;

        public static int GetRankOrder(RankGrade grade)
        {
            switch (grade)
            {
                case RankGrade.S: return 4;
                case RankGrade.A: return 3;
                case RankGrade.B: return 2;
                case RankGrade.C: return 1;
                default: return 1;
            }
        }
    }

    public enum TileType
    {
        Empty = 0,
        Solid = 1,
        Spike = 2,
        OneWay = 3,
        Goal = 4,
    }

    public readonly struct Result<T>
    {
        public readonly bool Ok;
        public readonly T Value;
        public readonly string? Error;

        private Result(bool ok, T value, string? error)
        {
            Ok = ok;
            Value = value;
            Error = error;
        }

        public static Result<T> Success(T value)
        {
            return new Result<T>(true, value, null);
        }

        public static Result<T> Fail(string error)
        {
            return new Result<T>(false, default!, error ?? string.Empty);
        }
    }

    [Serializable]
    public readonly struct Vec2
    {
        public static readonly Vec2 Zero = new Vec2(0f, 0f);

        public readonly float X;
        public readonly float Y;

        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    [Serializable]
    public readonly struct RectF
    {
        public readonly float X;
        public readonly float Y;
        public readonly float W;
        public readonly float H;

        public RectF(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public float Left => X;
        public float Right => X + W;
        public float Top => Y;
        public float Bottom => Y + H;
    }

    [Serializable]
    public struct GridPos
    {
        public int Tx;
        public int Ty;

        public GridPos(int tx, int ty)
        {
            Tx = tx;
            Ty = ty;
        }
    }

    public enum StrikeKind
    {
        None, First, Second, Finisher, Air, Rising, Plunge, Dash, Charged, Riposte, Execute
    }

    [Serializable]
    public struct InputFrame
    {
        public int Tick;
        public float MoveX;
        public float MoveY;
        public bool JumpHeld;
        public bool JumpPressed;
        public bool DashPressed;
        public bool SlashPressed;
        public bool EchoPressed, CancelEcho, Freeze;
        public bool RetryCheckpoint;
        public bool AttackHeld;
        public float AimX;
        public float AimY;

        public static InputFrame CreateEmpty(int tick)
        {
            return new InputFrame
            {
                Tick = tick,
                MoveX = 0f,
                MoveY = 0f,
                JumpHeld = false,
                JumpPressed = false,
                DashPressed = false,
                SlashPressed = false,
                EchoPressed = false,
                AimX = 1f,
                AimY = 0f,
            };
        }
    }

    // -----------------------------------------------------------------------
    // Level Data Types
    // -----------------------------------------------------------------------

    public enum PuzzleNodeKind
    {
        LeverToggle = 0,
        LeverTimed = 1,
        PrismTarget = 2,
        ChimeBell = 3,
    }

    [Serializable]
    public class PuzzleNodeDef
    {
        public string Id = string.Empty;
        public PuzzleNodeKind Kind;
        public int Tx;
        public int Ty;
        public int DurationTicks;
        public int Order;
    }

    [Serializable]
    public class PlateDef
    {
        public string Id = string.Empty;
        public int Tx;
        public int Ty;
        public int WidthTiles;
    }

    [Serializable]
    public class GateDef
    {
        public string Id = string.Empty;
        public int Tx;
        public int Ty;
        public int HeightTiles;
        public string PlateId = string.Empty;
        public bool Inverted;
    }

    [Serializable]
    public class CrystalDef
    {
        public string Id = string.Empty;
        public int Tx;
        public int Ty;
    }

    [Serializable]
    public class CheckpointDef
    {
        public string Id = string.Empty;
        public int Tx;
        public int Ty;
    }

    public enum EnemyKind
    {
        Turret = 0,
        Shield = 1,
        Stalker = 2,
    }

    [Serializable]
    public class EnemyDef
    {
        public string Id = string.Empty;
        public EnemyKind Kind;
        public int Tx;
        public int Ty;
        public int? PatrolRange;
        // Single, longer tells for traversal and parry lanes.
        public bool SingleShot;
        public int? Facing;
    }

    [Serializable]
    public class BossDef
    {
        public string Id = string.Empty;
        public int Tx;
        public int Ty;
        public int ArenaLeftTx;
        public int ArenaRightTx;
    }

    [Serializable]
    public class HintDef
    {
        public int Tx;
        public int Ty;
        public string Text = string.Empty;
    }

    [Serializable]
    public class LevelData
    {
        public bool Chapter { get; internal set; }
        public int Version = 1;
        public string Id = string.Empty;
        public string Name = string.Empty;
        public string Subtitle = string.Empty;
        public int Width;
        public int Height;
        public int[] Grid = Array.Empty<int>();
        public GridPos Spawn;
        public GridPos Goal;
        public List<PlateDef> Plates = new List<PlateDef>();
        public List<GateDef> Gates = new List<GateDef>();
        public List<PuzzleNodeDef> PuzzleNodes = new List<PuzzleNodeDef>();
        public List<CrystalDef> Crystals = new List<CrystalDef>();
        public List<CheckpointDef> Checkpoints = new List<CheckpointDef>();
        public List<EnemyDef> Enemies = new List<EnemyDef>();
        public BossDef? Boss;
        public List<HintDef> Hints = new List<HintDef>();
        public float ParTimeSec;

        public LevelData Clone()
        {
            int[] clonedGrid = Grid != null ? (int[])Grid.Clone() : Array.Empty<int>();

            List<PlateDef> clonedPlates = new List<PlateDef>(Plates != null ? Plates.Count : 0);
            if (Plates != null)
            {
                for (int i = 0; i < Plates.Count; i++)
                {
                    PlateDef p = Plates[i];
                    clonedPlates.Add(new PlateDef
                    {
                        Id = p.Id,
                        Tx = p.Tx,
                        Ty = p.Ty,
                        WidthTiles = p.WidthTiles,
                    });
                }
            }

            List<GateDef> clonedGates = new List<GateDef>(Gates != null ? Gates.Count : 0);
            if (Gates != null)
            {
                for (int i = 0; i < Gates.Count; i++)
                {
                    GateDef g = Gates[i];
                    clonedGates.Add(new GateDef
                    {
                        Id = g.Id,
                        Tx = g.Tx,
                        Ty = g.Ty,
                        HeightTiles = g.HeightTiles,
                        PlateId = g.PlateId,
                        Inverted = g.Inverted,
                    });
                }
            }

            List<PuzzleNodeDef> clonedNodes = new List<PuzzleNodeDef>(PuzzleNodes != null ? PuzzleNodes.Count : 0);
            if (PuzzleNodes != null)
            {
                for (int i = 0; i < PuzzleNodes.Count; i++)
                {
                    PuzzleNodeDef n = PuzzleNodes[i];
                    clonedNodes.Add(new PuzzleNodeDef
                    {
                        Id = n.Id,
                        Kind = n.Kind,
                        Tx = n.Tx,
                        Ty = n.Ty,
                        DurationTicks = n.DurationTicks,
                        Order = n.Order,
                    });
                }
            }

            List<CrystalDef> clonedCrystals = new List<CrystalDef>(Crystals != null ? Crystals.Count : 0);
            if (Crystals != null)
            {
                for (int i = 0; i < Crystals.Count; i++)
                {
                    CrystalDef c = Crystals[i];
                    clonedCrystals.Add(new CrystalDef
                    {
                        Id = c.Id,
                        Tx = c.Tx,
                        Ty = c.Ty,
                    });
                }
            }

            List<CheckpointDef> clonedCheckpoints = new List<CheckpointDef>(Checkpoints != null ? Checkpoints.Count : 0);
            if (Checkpoints != null)
            {
                for (int i = 0; i < Checkpoints.Count; i++)
                {
                    CheckpointDef cp = Checkpoints[i];
                    clonedCheckpoints.Add(new CheckpointDef
                    {
                        Id = cp.Id,
                        Tx = cp.Tx,
                        Ty = cp.Ty,
                    });
                }
            }

            List<EnemyDef> clonedEnemies = new List<EnemyDef>(Enemies != null ? Enemies.Count : 0);
            if (Enemies != null)
            {
                for (int i = 0; i < Enemies.Count; i++)
                {
                    EnemyDef e = Enemies[i];
                    clonedEnemies.Add(new EnemyDef
                    {
                        Id = e.Id,
                        Kind = e.Kind,
                        Tx = e.Tx,
                        Ty = e.Ty,
                        PatrolRange = e.PatrolRange, SingleShot = e.SingleShot,
                        Facing = e.Facing,
                    });
                }
            }

            BossDef? clonedBoss = Boss != null
                ? new BossDef
                {
                    Id = Boss.Id,
                    Tx = Boss.Tx,
                    Ty = Boss.Ty,
                    ArenaLeftTx = Boss.ArenaLeftTx,
                    ArenaRightTx = Boss.ArenaRightTx,
                }
                : null;

            List<HintDef> clonedHints = new List<HintDef>(Hints != null ? Hints.Count : 0);
            if (Hints != null)
            {
                for (int i = 0; i < Hints.Count; i++)
                {
                    HintDef h = Hints[i];
                    clonedHints.Add(new HintDef
                    {
                        Tx = h.Tx,
                        Ty = h.Ty,
                        Text = h.Text,
                    });
                }
            }

            return new LevelData
            {
                Version = Version,
                Chapter = Chapter,
                Id = Id,
                Name = Name,
                Subtitle = Subtitle,
                Width = Width,
                Height = Height,
                Grid = clonedGrid,
                Spawn = new GridPos(Spawn.Tx, Spawn.Ty),
                Goal = new GridPos(Goal.Tx, Goal.Ty),
                Plates = clonedPlates,
                Gates = clonedGates,
                PuzzleNodes = clonedNodes,
                Crystals = clonedCrystals,
                Checkpoints = clonedCheckpoints,
                Enemies = clonedEnemies,
                Boss = clonedBoss,
                Hints = clonedHints,
                ParTimeSec = ParTimeSec,
            };
        }
    }

    // -----------------------------------------------------------------------
    // View / Snapshot Types (Renderer & UI)
    // -----------------------------------------------------------------------

    public enum PlayerAnimState
    {
        Idle = 0,
        Run = 1,
        Jump = 2,
        Fall = 3,
        Wall = 4,
        Dash = 5,
        Slash = 6,
        Dead = 7,
    }

    public enum EchoState
    {
        Idle = 0,
        Recording = 1,
        Active = 2,
    }

    public enum BulletOwner
    {
        Enemy = 0,
        Player = 1,
        Echo = 2,
    }

    public enum RankGrade
    {
        C = 1,
        B = 2,
        A = 3,
        S = 4,
    }

    public enum StyleRank { D, C, B, A, S, SS }
    public enum ChallengeModifier { Standard, GlassCannon, Turbo }

    public enum GameMode
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        Victory = 3,
        Editor = 4,
    }

    public class PlayerView
    {
        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public float W;
        public float H;
        public int Facing;
        public PlayerAnimState Anim;
        public int Hp;
        public int MaxHp;
        public bool Grounded;
        public int OnWall;
        public bool DashReady;
        public bool Dashing;
        public float DashDirX;
        public float DashDirY;
        public int ChargeTicks, CounterTicks, JamTicks;
        public float SlashTimer;
        public StrikeKind Strike;
        public float SlashDirX;
        public float SlashDirY;
        public float SlashAngle;
        public float InvulnTimer;
        public bool Alive;
        public EchoState EchoState;
        public int EchoRecordTicks;
        public int EchoMaxTicks;
        public int CoyoteTicks;
        public int JumpBufferTicks;
        public float SquashX;
        public float SquashY;
    }

    public class EchoView
    {
        public bool Grounded;
        public bool Active;
        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public float W;
        public float H;
        public int Facing;
        public PlayerAnimState Anim;
        public bool SlashActive;
        public StrikeKind Strike;
        public float SlashDirX;
        public float SlashDirY;
        public float Progress;
        public int PlaybackRemainingTicks;
        public int HoldRemainingTicks;
        public IReadOnlyList<Vec2> RecordingPath = Array.Empty<Vec2>();
    }

    public class EnemyView
    {
        public RectF HitArea;
        public int AttackTicks;
        public float DangerX, DangerY;
        public HunterMove HunterAction;
        public EnemyEntity.ZhouAction Zhou, ZhouRecovery;
        public EnemyEntity.HammerMoveKind Hammer;
        public EnemyEntity.JammerPhase Jammer;
        public EnemyEntity.TurretPhase Cannon;
        public RelayPhase Relay;
        public ShieldMove Guard;
        public bool HammerAir, HammerImpact, Linked;
        public bool Reinforced;
        public bool Sweeping;
        public int Poise;
        public string Id = string.Empty;
        public EnemyKind Kind;
        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public float W;
        public float H;
        public int Facing;
        public int Hp;
        public int MaxHp;
        public string State = string.Empty;
        public float Telegraph;
        public bool ShieldActive;
        public bool Stunned;
        public bool Alive;
        public float HitFlash;
    }

    public class BossView
    {
        public bool Active;
        public string Id = string.Empty;
        public string Name = string.Empty;
        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public float W;
        public float H;
        public int Facing;
        public int Hp;
        public int MaxHp;
        public int Phase;
        public string State = string.Empty;
        public float Telegraph;
        public bool ShieldActive;
        public float StaggerTimer;
        public float HitFlash;
        public float LanceAngle;
        public RectF Blade;
        public int LanceTicks;
        public bool Alive;
    }

    public class BulletView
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
    }

    public class PuzzleNodeView
    {
        public string Id = string.Empty;
        public PuzzleNodeKind Kind;
        public float X;
        public float Y;
        public float W;
        public float H;
        public bool Active;
        public float TimerRatio;
        public int Order;
        public int ChimeProgress;
    }

    public class PlateView
    {
        public string Id = string.Empty;
        public float X;
        public float Y;
        public float W;
        public float H;
        public bool Pressed;
    }

    public class GateView
    {
        public string Id = string.Empty;
        public float X;
        public float Y;
        public float W;
        public float H;
        public string PlateId = string.Empty;
        public bool Open;
        public float OpenAmount;
    }

    public class CrystalView
    {
        public string Id = string.Empty;
        public float X;
        public float Y;
        public bool Active;
        public float RespawnRatio;
    }

    public class CheckpointView
    {
        public string Id = string.Empty;
        public float X;
        public float Y;
        public bool Activated;
    }

    public class RayDebug
    {
        public float X1;
        public float Y1;
        public float X2;
        public float Y2;
        public bool Hit;
        public string Label = string.Empty;
    }

    public class WorldView
    {
        public ChallengeModifier Challenge;
        public int StylePoints;
        public int StyleCombo;
        public int StyleDecayTicks;
        public int PeakStyleCombo;
        public StyleRank DynamicStyleRank;

        public LevelData Level = new LevelData();
        public int Tick;
        public float ElapsedSec;
        public GameMode Mode;
        public int HitstopTicks;
        public float SlowMoTimer;
        public int DeathCount;
        public int ParryCount;
        public int EchoBounceCount;
        public int EnemiesKilled;
        public PlayerView Player = new PlayerView();
        public EchoView Echo = new EchoView();
        public EchoView? Partner;
        public int Energy, FreezeTicks;
        public bool CacheOpen, MemoryTaken;
        public IReadOnlyList<EnemyView> Enemies = Array.Empty<EnemyView>();
        public BossView? Boss;
        public IReadOnlyList<BulletView> Bullets = Array.Empty<BulletView>();
        public IReadOnlyList<PlateView> Plates = Array.Empty<PlateView>();
        public IReadOnlyList<GateView> Gates = Array.Empty<GateView>();
        public IReadOnlyList<PuzzleNodeView> PuzzleNodes = Array.Empty<PuzzleNodeView>();
        public IReadOnlyList<CrystalView> Crystals = Array.Empty<CrystalView>();
        public IReadOnlyList<CheckpointView> Checkpoints = Array.Empty<CheckpointView>();
        public IReadOnlyList<RayDebug> Rays = Array.Empty<RayDebug>();
        public uint StateHash;
        public int BulletPoolActive;
        public int BulletPoolPeak;
        public int BulletPoolCap;
        public bool Cleared;
        public RankGrade Rank;
        public Vec2 SpawnWorld;
        public bool GoalReady;
        public Vec2 GoalWorld;
    }

    // -----------------------------------------------------------------------
    // Simulation Events (Sim -> Audio / VFX / Telemetry)
    // -----------------------------------------------------------------------

    public enum GameEventType
    {
        Jump = 0,
        Land = 1,
        WallJump = 2,
        Dash = 3,
        Slash = 4,
        Parry = 5,
        EchoRecordStart = 6,
        EchoSpawn = 7,
        EchoClear = 8,
        EchoBounce = 9,
        PlateToggle = 10,
        CrystalPickup = 11,
        EnemyHit = 12,
        EnemyDie = 13,
        ShieldBlock = 14,
        ShieldBreak = 15,
        BossPhase2 = 16,
        BossStagger = 17,
        BossDie = 18,
        PlayerHit = 19,
        PlayerDie = 20,
        StageClear = 21,
        Checkpoint = 22,
        BulletFire = 23, ChargeStart, ChargeReady, PerfectDodge, PoiseBreak, Cross, Pogo,
        HammerWarn, HammerSlam, JamLock, JamFire, Execute, DummyReset, TrainingClear,
    }

    public enum DamageSource { Unknown, Spike, Fall, Enemy, Boss, Projectile }

    public struct GameEvent
    {
        public DamageSource Source;
        public StrikeKind Strike;
        public GameEventType Type;
        public float X;
        public float Y;
        public float DirX;
        public float DirY;
        public int WallDir;
        public float Intensity;
        public bool Pressed;
        public RankGrade Rank;
        public string? Id;
        public EnemyKind Kind;
        public BulletOwner Owner;
        public bool FromEcho;
        public int Frames;
        public float ElapsedSec;
    }

    // -----------------------------------------------------------------------
    // Editor, Telemetry, Replay, Determinism & Persistence
    // -----------------------------------------------------------------------

    public enum EditorTool
    {
        Solid = 0,
        OneWay = 1,
        Spike = 2,
        Erase = 3,
        Plate = 4,
        Gate = 5,
        Crystal = 6,
        Turret = 7,
        Shield = 8,
        Stalker = 9,
        Spawn = 10,
        Goal = 11,
    }

    public enum EditorCommandType
    {
        SetTile = 0,
        PlaceEntity = 1,
        EraseAt = 2,
        LoadLevel = 3,
        ResetLevel = 4,
    }

    public class EditorCommand
    {
        public EditorCommandType Type;
        public int Tx;
        public int Ty;
        public TileType Tile;
        public EditorTool Tool;
        public LevelData? Level;

        public static EditorCommand SetTile(int tx, int ty, TileType tile)
        {
            return new EditorCommand
            {
                Type = EditorCommandType.SetTile,
                Tx = tx,
                Ty = ty,
                Tile = tile,
            };
        }

        public static EditorCommand PlaceEntity(EditorTool tool, int tx, int ty)
        {
            return new EditorCommand
            {
                Type = EditorCommandType.PlaceEntity,
                Tool = tool,
                Tx = tx,
                Ty = ty,
            };
        }

        public static EditorCommand EraseAt(int tx, int ty)
        {
            return new EditorCommand
            {
                Type = EditorCommandType.EraseAt,
                Tx = tx,
                Ty = ty,
            };
        }

        public static EditorCommand LoadLevel(LevelData level)
        {
            return new EditorCommand
            {
                Type = EditorCommandType.LoadLevel,
                Level = level,
            };
        }

        public static EditorCommand ResetLevel()
        {
            return new EditorCommand
            {
                Type = EditorCommandType.ResetLevel,
            };
        }
    }

    public class TelemetrySnapshot
    {
        public float Fps;
        public float FrameP50Ms;
        public float FrameP99Ms;
        public int FixedStepsLastFrame;
        public int Tick;
        public uint StateHash;
        public int BulletPoolActive;
        public int BulletPoolPeak;
        public int BulletPoolCap;
        public int ParticlePoolActive;
        public int ParticlePoolPeak;
        public int ParticlePoolCap;
        public int EntityCount;
        public EchoState EchoState;
        public int EchoFrames;
    }

    [Serializable]
    public class ReplayData
    {
        public ChallengeModifier Challenge;

        public string LevelId = string.Empty;
        public uint Seed;
        public int Ticks;
        public List<InputFrame> Inputs = new List<InputFrame>();
        public uint FinalHash;
        public bool Truncated;
    }

    public enum DeterminismSource
    {
        Recorded = 0,
        Showcase = 1,
    }

    [Serializable]
    public class DeterminismHashes
    {
        public string Hz30 = string.Empty;
        public string Hz60 = string.Empty;
        public string Hz144 = string.Empty;
    }

    [Serializable]
    public class DeterminismReport
    {
        public bool Passed;
        public string LevelId = string.Empty;
        public int TicksVerified;
        public int? FirstDivergenceTick;
        public DeterminismHashes Hashes = new DeterminismHashes();
        public double StepP99Ms;
        public bool CadenceConsistent;
        public bool? MatchesRecording;
        public bool Truncated;
        public DeterminismSource Source;
        public string? Error;
    }

    [Serializable]
    public class StageRecord
    {
        public float BestTimeSec;
        public RankGrade BestRank = RankGrade.C;
        public bool Deathless;
        public int BestParries;
    }

    [Serializable]
    public class SaveData
    {
        public int Version = 1;
        public bool Muted;
        public float Volume = 1f;
        public Dictionary<string, StageRecord> Stages = new Dictionary<string, StageRecord>();
        public List<LevelData> CustomLevels = new List<LevelData>();
    }
}
