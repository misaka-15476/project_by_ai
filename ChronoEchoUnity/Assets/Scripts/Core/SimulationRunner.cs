#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace ChronoEcho.Core
{
    public readonly struct EngineTickResult
    {
        public readonly float Alpha;
        public readonly int Steps;
        public readonly List<GameEvent> Events;

        public EngineTickResult(float alpha, int steps, List<GameEvent> events)
        {
            Alpha = alpha;
            Steps = steps;
            Events = events;
        }
    }

    public readonly struct ParticlePoolStats
    {
        public readonly int Active;
        public readonly int Peak;
        public readonly int Cap;

        public ParticlePoolStats(int active, int peak, int cap)
        {
            Active = active;
            Peak = peak;
            Cap = cap;
        }
    }

    /// <summary>
    /// Deterministic 120Hz fixed-timestep runner, frame-time telemetry aggregator,
    /// replay/determinism coordinator, and validated level editor command gate.
    /// Exact C# port of Astra-audited TypeScript src/game/engine.ts.
    /// </summary>
    public sealed class GameEngine
    {
        private const int FrameHistorySize = 120;
        private const int MinRecordedTicksForVerify = 60;
        private const int ShowcaseVerifyTicks = 360;

        private const int MaxEditorPlates = 16;
        private const int MaxEditorGates = 16;
        private const int MaxEditorCrystals = 24;
        private const int MaxEditorEnemies = 32;

        private readonly uint _seed;
        private LevelData _baseLevel;
        private LevelData _editableLevel;
        private readonly GameWorld _world;
        private readonly ReplayRecorder _recorder;

        private double _accumulator;
        private int _lastFixedSteps;
        private int _nextEditorEntitySeq = 1;

        // Rolling wall-clock frame duration buffer (ms) for real P50 / P99 / FPS telemetry.
        // Stopwatch is used strictly for telemetry and NEVER feeds into simulation state.
        private readonly double[] _frameTimesMs = new double[FrameHistorySize];
        private readonly double[] _sortScratch = new double[FrameHistorySize];
        private int _frameSampleIndex;
        private int _frameSampleCount;
        private long? _lastWallClockTicks;

        public GameEngine(
            LevelData initialLevel,
            uint seed = GameConstants.DefaultSeed,
            GameMode mode = GameMode.Title, ChallengeModifier challenge = ChallengeModifier.Standard)
        {
            _seed = seed;
            _baseLevel = initialLevel.Clone();
            _editableLevel = initialLevel.Clone();
            _world = new GameWorld(_editableLevel, _seed, mode, challenge);
            _recorder = new ReplayRecorder();
            _recorder.Reset(_editableLevel.Id, _seed, _world.Challenge);
        }

        public EngineTickResult Tick(double rawDtSec, Func<int, InputFrame> inputProvider)
        {
            RecordFrameTelemetry(rawDtSec);

            double safeDt =
                IsFinite(rawDtSec) && rawDtSec > 0.0
                    ? Math.Min(rawDtSec, GameConstants.MaxFrameDt)
                    : 0.0;

            if (_world.Mode != GameMode.Playing || _world.Cleared)
            {
                _accumulator = 0.0;
                _lastFixedSteps = 0;
                return new EngineTickResult(0f, 0, new List<GameEvent>());
            }

            _accumulator += safeDt * (_world.Challenge == ChallengeModifier.Turbo ? 1.25 : 1.0);
            List<GameEvent> events = new List<GameEvent>();
            int steps = 0;

            while (_accumulator + GameConstants.FixedStepEps >= GameConstants.FixedDt &&
                   steps < GameConstants.MaxSubsteps)
            {
                InputFrame input = inputProvider(_world.Tick);
                _recorder.Record(input);
                List<GameEvent> stepEvents = _world.Step(input);
                for (int i = 0; i < stepEvents.Count; i++)
                {
                    events.Add(stepEvents[i]);
                }
                _accumulator -= GameConstants.FixedDt;
                if (_accumulator < 0.0)
                {
                    _accumulator = 0.0;
                }
                steps++;

                if (_world.Cleared || _world.Mode != GameMode.Playing)
                {
                    _accumulator = 0.0;
                    break;
                }
            }

            // Prevent spiral of death if a frame hitch leaves excess backlog
            double maxRemainder = GameConstants.MaxSubsteps * GameConstants.FixedDt;
            if (_accumulator > maxRemainder)
            {
                _accumulator = maxRemainder;
            }

            _lastFixedSteps = steps;
            double alphaRaw = _accumulator / GameConstants.FixedDt;
            float alpha = (float)Math.Max(0.0, Math.Min(1.0, alphaRaw));

            return new EngineTickResult(alpha, steps, events);
        }

        public void HandleVisibilityPause()
        {
            _accumulator = 0.0;
            _lastFixedSteps = 0;
            _lastWallClockTicks = null;
            _world.ClearLatchedInputs();
            if (_world.Mode == GameMode.Playing)
            {
                _world.Mode = GameMode.Paused;
            }
        }

        public void LoadLevel(LevelData level, GameMode? mode = null)
        {
            _baseLevel = level.Clone();
            _editableLevel = level.Clone();
            _accumulator = 0.0;
            _lastFixedSteps = 0;
            _world.LoadLevel(_editableLevel, mode);
            _recorder.Reset(_editableLevel.Id, _seed, _world.Challenge);
        }

        public void Restart()
        {
            _accumulator = 0.0;
            _lastFixedSteps = 0;
            _world.Mode = GameMode.Playing;
            _world.RestartStage();
            _recorder.Reset(_editableLevel.Id, _seed, _world.Challenge);
        }

        public void SetMode(GameMode mode)
        {
            GameMode prevMode = _world.Mode;
            _accumulator = 0.0;
            _lastFixedSteps = 0;

            if (mode == GameMode.Editor)
            {
                _world.LoadLevel(_editableLevel, GameMode.Editor);
                _recorder.Reset(_editableLevel.Id, _seed, _world.Challenge);
                return;
            }

            if (mode == GameMode.Playing &&
                (prevMode == GameMode.Editor || prevMode == GameMode.Title || prevMode == GameMode.Victory))
            {
                _world.LoadLevel(_editableLevel, GameMode.Playing);
                _recorder.Reset(_editableLevel.Id, _seed, _world.Challenge);
                return;
            }

            _world.Mode = mode;
        }

        public bool ApplyEditorCommand(EditorCommand cmd)
        {
            if (cmd == null)
            {
                return false;
            }

            if (cmd.Type == EditorCommandType.LoadLevel)
            {
                if (cmd.Level == null)
                {
                    return false;
                }
                Result<LevelData> validatedLoad = LevelValidator.ValidateLevel(cmd.Level);
                if (!validatedLoad.Ok)
                {
                    return false;
                }
                _baseLevel = validatedLoad.Value.Clone();
                _editableLevel = validatedLoad.Value.Clone();
                RefreshWorldAfterEdit();
                return true;
            }

            if (cmd.Type == EditorCommandType.ResetLevel)
            {
                if (_world.Mode != GameMode.Editor)
                {
                    return false;
                }
                _editableLevel = _baseLevel.Clone();
                RefreshWorldAfterEdit();
                return true;
            }

            // Only allow tile/entity mutations while actively in editor mode
            if (_world.Mode != GameMode.Editor)
            {
                return false;
            }

            LevelData lvl = _editableLevel;
            int tx = cmd.Tx;
            int ty = cmd.Ty;
            if (tx < 0 || tx >= lvl.Width || ty < 0 || ty >= lvl.Height)
            {
                return false;
            }

            bool isBorder = tx == 0 || ty == 0 || tx == lvl.Width - 1 || ty == lvl.Height - 1;
            int idx = ty * lvl.Width + tx;
            LevelData candidate = lvl.Clone();

            if (cmd.Type == EditorCommandType.SetTile)
            {
                if (!IsValidEditorTile(cmd.Tile))
                {
                    return false;
                }
                if (isBorder && cmd.Tile != TileType.Solid)
                {
                    return false;
                }
                if (cmd.Tile == TileType.Goal)
                {
                    if (isBorder)
                    {
                        return false;
                    }
                    if (tx == candidate.Spawn.Tx && ty == candidate.Spawn.Ty)
                    {
                        return false;
                    }
                    SetGoalTile(candidate, tx, ty);
                }
                else
                {
                    // Avoid overwriting spawn, goal, or checkpoints with SOLID/SPIKE
                    bool onSpawn = tx == candidate.Spawn.Tx && ty == candidate.Spawn.Ty;
                    bool onGoal = tx == candidate.Goal.Tx && ty == candidate.Goal.Ty;
                    bool onCheckpoint = false;
                    for (int i = 0; i < candidate.Checkpoints.Count; i++)
                    {
                        CheckpointDef cp = candidate.Checkpoints[i];
                        if (cp.Tx == tx && cp.Ty == ty)
                        {
                            onCheckpoint = true;
                            break;
                        }
                    }

                    if ((onSpawn || onGoal || onCheckpoint) && cmd.Tile != TileType.Empty)
                    {
                        return false;
                    }
                    if (onGoal && cmd.Tile == TileType.Empty)
                    {
                        // Keep goal authoritative tile intact unless moved
                        return false;
                    }
                    candidate.Grid[idx] = (int)cmd.Tile;
                }
            }
            else if (cmd.Type == EditorCommandType.EraseAt)
            {
                if (!isBorder)
                {
                    bool isGoal = tx == candidate.Goal.Tx && ty == candidate.Goal.Ty;
                    if (!isGoal)
                    {
                        candidate.Grid[idx] = (int)TileType.Empty;
                    }
                }

                HashSet<string> removedPlateIds = new HashSet<string>(StringComparer.Ordinal);
                for (int i = candidate.Plates.Count - 1; i >= 0; i--)
                {
                    PlateDef p = candidate.Plates[i];
                    if (ty == p.Ty && tx >= p.Tx && tx < p.Tx + p.WidthTiles)
                    {
                        removedPlateIds.Add(p.Id);
                        candidate.Plates.RemoveAt(i);
                    }
                }

                for (int i = candidate.Gates.Count - 1; i >= 0; i--)
                {
                    GateDef g = candidate.Gates[i];
                    bool cascading = removedPlateIds.Contains(g.PlateId);
                    bool directHit = tx == g.Tx && ty >= g.Ty && ty < g.Ty + g.HeightTiles;
                    if (cascading || directHit)
                    {
                        candidate.Gates.RemoveAt(i);
                    }
                }

                for (int i = candidate.Crystals.Count - 1; i >= 0; i--)
                {
                    CrystalDef c = candidate.Crystals[i];
                    if (c.Tx == tx && c.Ty == ty)
                    {
                        candidate.Crystals.RemoveAt(i);
                    }
                }

                for (int i = candidate.Checkpoints.Count - 1; i >= 0; i--)
                {
                    CheckpointDef cp = candidate.Checkpoints[i];
                    if (cp.Tx == tx && cp.Ty == ty)
                    {
                        candidate.Checkpoints.RemoveAt(i);
                    }
                }

                for (int i = candidate.Enemies.Count - 1; i >= 0; i--)
                {
                    EnemyDef e = candidate.Enemies[i];
                    if (e.Tx == tx && e.Ty == ty)
                    {
                        candidate.Enemies.RemoveAt(i);
                    }
                }

                if (candidate.Boss != null && candidate.Boss.Tx == tx && candidate.Boss.Ty == ty)
                {
                    candidate.Boss = null;
                }
            }
            else if (cmd.Type == EditorCommandType.PlaceEntity)
            {
                if (isBorder || !IsValidEntityTool(cmd.Tool))
                {
                    return false;
                }

                TileType existingTile = (TileType)candidate.Grid[idx];
                bool isGoalTile = tx == candidate.Goal.Tx && ty == candidate.Goal.Ty;

                switch (cmd.Tool)
                {
                    case EditorTool.Spawn:
                    {
                        if (isGoalTile)
                        {
                            return false;
                        }
                        if (existingTile == TileType.Solid || existingTile == TileType.Spike)
                        {
                            return false;
                        }
                        candidate.Spawn = new GridPos(tx, ty);
                        break;
                    }
                    case EditorTool.Goal:
                    {
                        if (tx == candidate.Spawn.Tx && ty == candidate.Spawn.Ty)
                        {
                            return false;
                        }
                        if (existingTile == TileType.Solid || existingTile == TileType.Spike)
                        {
                            return false;
                        }
                        SetGoalTile(candidate, tx, ty);
                        break;
                    }
                    case EditorTool.Plate:
                    {
                        for (int i = candidate.Plates.Count - 1; i >= 0; i--)
                        {
                            if (candidate.Plates[i].Tx == tx && candidate.Plates[i].Ty == ty)
                            {
                                candidate.Plates.RemoveAt(i);
                            }
                        }
                        if (candidate.Plates.Count >= MaxEditorPlates)
                        {
                            return false;
                        }
                        int maxWidthTiles = Math.Max(1, Math.Min(2, candidate.Width - 1 - tx));
                        HashSet<string> existingIds = new HashSet<string>(StringComparer.Ordinal);
                        for (int i = 0; i < candidate.Plates.Count; i++)
                        {
                            existingIds.Add(candidate.Plates[i].Id);
                        }
                        string plateId = AllocateEditorId("ed-p", existingIds);
                        candidate.Plates.Add(new PlateDef
                        {
                            Id = plateId,
                            Tx = tx,
                            Ty = ty,
                            WidthTiles = maxWidthTiles,
                        });
                        if (!isGoalTile)
                        {
                            candidate.Grid[idx] = (int)TileType.Empty;
                        }
                        break;
                    }
                    case EditorTool.Gate:
                    {
                        if (candidate.Plates.Count == 0)
                        {
                            return false;
                        }
                        for (int i = candidate.Gates.Count - 1; i >= 0; i--)
                        {
                            if (candidate.Gates[i].Tx == tx && candidate.Gates[i].Ty == ty)
                            {
                                candidate.Gates.RemoveAt(i);
                            }
                        }
                        if (candidate.Gates.Count >= MaxEditorGates)
                        {
                            return false;
                        }
                        PlateDef lastPlate = candidate.Plates[candidate.Plates.Count - 1];
                        int maxHeightTiles = Math.Max(1, candidate.Height - 1 - ty);
                        int heightTiles = Math.Min(3, maxHeightTiles);
                        HashSet<string> existingIds = new HashSet<string>(StringComparer.Ordinal);
                        for (int i = 0; i < candidate.Gates.Count; i++)
                        {
                            existingIds.Add(candidate.Gates[i].Id);
                        }
                        string gateId = AllocateEditorId("ed-g", existingIds);
                        candidate.Gates.Add(new GateDef
                        {
                            Id = gateId,
                            Tx = tx,
                            Ty = ty,
                            HeightTiles = heightTiles,
                            PlateId = lastPlate.Id,
                            Inverted = false,
                        });
                        if (!isGoalTile)
                        {
                            candidate.Grid[idx] = (int)TileType.Empty;
                        }
                        break;
                    }
                    case EditorTool.Crystal:
                    {
                        for (int i = candidate.Crystals.Count - 1; i >= 0; i--)
                        {
                            if (candidate.Crystals[i].Tx == tx && candidate.Crystals[i].Ty == ty)
                            {
                                candidate.Crystals.RemoveAt(i);
                            }
                        }
                        if (candidate.Crystals.Count >= MaxEditorCrystals)
                        {
                            return false;
                        }
                        HashSet<string> existingIds = new HashSet<string>(StringComparer.Ordinal);
                        for (int i = 0; i < candidate.Crystals.Count; i++)
                        {
                            existingIds.Add(candidate.Crystals[i].Id);
                        }
                        string crystalId = AllocateEditorId("ed-c", existingIds);
                        candidate.Crystals.Add(new CrystalDef
                        {
                            Id = crystalId,
                            Tx = tx,
                            Ty = ty,
                        });
                        if (!isGoalTile)
                        {
                            candidate.Grid[idx] = (int)TileType.Empty;
                        }
                        break;
                    }
                    case EditorTool.Turret:
                    case EditorTool.Shield:
                    case EditorTool.Stalker:
                    {
                        for (int i = candidate.Enemies.Count - 1; i >= 0; i--)
                        {
                            if (candidate.Enemies[i].Tx == tx && candidate.Enemies[i].Ty == ty)
                            {
                                candidate.Enemies.RemoveAt(i);
                            }
                        }
                        if (candidate.Enemies.Count >= MaxEditorEnemies)
                        {
                            return false;
                        }
                        EnemyKind kind;
                        string prefix;
                        if (cmd.Tool == EditorTool.Turret)
                        {
                            kind = EnemyKind.Turret;
                            prefix = "ed-turret";
                        }
                        else if (cmd.Tool == EditorTool.Shield)
                        {
                            kind = EnemyKind.Shield;
                            prefix = "ed-shield";
                        }
                        else
                        {
                            kind = EnemyKind.Stalker;
                            prefix = "ed-stalker";
                        }
                        HashSet<string> existingIds = new HashSet<string>(StringComparer.Ordinal);
                        for (int i = 0; i < candidate.Enemies.Count; i++)
                        {
                            existingIds.Add(candidate.Enemies[i].Id);
                        }
                        string enemyId = AllocateEditorId(prefix, existingIds);
                        candidate.Enemies.Add(new EnemyDef
                        {
                            Id = enemyId,
                            Kind = kind,
                            Tx = tx,
                            Ty = ty,
                            PatrolRange = kind == EnemyKind.Shield ? (int?)3 : null,
                            Facing = -1,
                        });
                        if (!isGoalTile)
                        {
                            candidate.Grid[idx] = (int)TileType.Empty;
                        }
                        break;
                    }
                    default:
                        return false;
                }
            }
            else
            {
                return false;
            }

            Result<LevelData> validated = LevelValidator.ValidateLevel(candidate);
            if (!validated.Ok)
            {
                return false;
            }

            _editableLevel = validated.Value;
            RefreshWorldAfterEdit();
            return true;
        }

        public DeterminismReport VerifyDeterminism()
        {
            if (_recorder.GetTicks() >= MinRecordedTicksForVerify)
            {
                ReplayData recordedReplay = _recorder.Finalize(_world.ComputeWorldHash());
                return ReplayVerifier.VerifyMultiHzDeterminism(
                    _editableLevel,
                    recordedReplay,
                    DeterminismSource.Recorded);
            }

            List<InputFrame> showcaseInputs = ReplayVerifier.CreateShowcaseReplayInputs(ShowcaseVerifyTicks);
            ReplayData showcaseReplay = new ReplayData
            {
                LevelId = _editableLevel.Id,
                Seed = _seed,
                Challenge = _world.Challenge,
                Ticks = showcaseInputs.Count,
                Inputs = showcaseInputs,
                FinalHash = 0u,
                Truncated = false,
            };

            return ReplayVerifier.VerifyMultiHzDeterminism(
                _editableLevel,
                showcaseReplay,
                DeterminismSource.Showcase);
        }

        public TelemetrySnapshot GetTelemetry(ParticlePoolStats particleStats)
        {
            double frameP50Ms = 16.67;
            double frameP99Ms = 16.67;
            double fps = 60.0;

            if (_frameSampleCount > 0)
            {
                int count = _frameSampleCount;
                double sumMs = 0.0;
                for (int i = 0; i < count; i++)
                {
                    double sample = _frameTimesMs[i];
                    _sortScratch[i] = sample;
                    sumMs += sample;
                }
                Array.Sort(_sortScratch, 0, count);

                int p50Idx = (int)Math.Floor((count - 1) * 0.5);
                int p99Idx = (int)Math.Floor((count - 1) * 0.99);
                frameP50Ms = _sortScratch[p50Idx];
                frameP99Ms = _sortScratch[p99Idx];

                double avgMs = sumMs / count;
                fps = avgMs > 0.1 ? Math.Min(999.0, 1000.0 / avgMs) : 0.0;
            }

            return new TelemetrySnapshot
            {
                Fps = (float)Math.Round(fps, 1),
                FrameP50Ms = (float)Math.Round(frameP50Ms, 2),
                FrameP99Ms = (float)Math.Round(frameP99Ms, 2),
                FixedStepsLastFrame = _lastFixedSteps,
                Tick = _world.Tick,
                StateHash = _world.ComputeWorldHash(),
                BulletPoolActive = _world.Bullets.ActiveCount,
                BulletPoolPeak = _world.Bullets.PeakActive,
                BulletPoolCap = _world.Bullets.Capacity,
                ParticlePoolActive = particleStats.Active,
                ParticlePoolPeak = particleStats.Peak,
                ParticlePoolCap = particleStats.Cap,
                EntityCount = _world.GetEntityCount(),
                EchoState = _world.Echo.State,
                EchoFrames = _world.Echo.RecordCount,
            };
        }

        public WorldView GetWorldView()
        {
            return _world.ToWorldView();
        }

        public LevelData GetCurrentLevel()
        {
            return _editableLevel.Clone();
        }

        public uint GetSeed()
        {
            return _seed;
        }

        public GameWorld GetWorld()
        {
            return _world;
        }

        public ReplayRecorder GetRecorder()
        {
            return _recorder;
        }

        private string AllocateEditorId(string prefix, HashSet<string> existing)
        {
            string id = prefix + "-" + (_nextEditorEntitySeq++).ToString(CultureInfo.InvariantCulture);
            while (existing.Contains(id))
            {
                id = prefix + "-" + (_nextEditorEntitySeq++).ToString(CultureInfo.InvariantCulture);
            }
            return id;
        }

        private static void SetGoalTile(LevelData lvl, int tx, int ty)
        {
            for (int i = 0; i < lvl.Grid.Length; i++)
            {
                if (lvl.Grid[i] == (int)TileType.Goal)
                {
                    lvl.Grid[i] = (int)TileType.Empty;
                }
            }
            lvl.Goal = new GridPos(tx, ty);
            int newIdx = ty * lvl.Width + tx;
            if (newIdx >= 0 && newIdx < lvl.Grid.Length)
            {
                lvl.Grid[newIdx] = (int)TileType.Goal;
            }
        }

        private void RefreshWorldAfterEdit()
        {
            _accumulator = 0.0;
            _lastFixedSteps = 0;
            GameMode currentMode = _world.Mode;
            _world.LoadLevel(_editableLevel, currentMode);
            _recorder.Reset(_editableLevel.Id, _seed, _world.Challenge);
        }

        private void RecordFrameTelemetry(double rawDtSec)
        {
            double dtMs = 0.0;
            long nowTicks = Stopwatch.GetTimestamp();
            if (_lastWallClockTicks.HasValue)
            {
                double wallDeltaMs = (nowTicks - _lastWallClockTicks.Value) * (1000.0 / Stopwatch.Frequency);
                if (wallDeltaMs > 0.0 && wallDeltaMs < 500.0)
                {
                    dtMs = wallDeltaMs;
                }
            }
            _lastWallClockTicks = nowTicks;

            if (dtMs <= 0.0 && IsFinite(rawDtSec) && rawDtSec > 0.0)
            {
                dtMs = Math.Min(250.0, rawDtSec * 1000.0);
            }

            if (dtMs > 0.0)
            {
                _frameTimesMs[_frameSampleIndex] = dtMs;
                _frameSampleIndex = (_frameSampleIndex + 1) % FrameHistorySize;
                if (_frameSampleCount < FrameHistorySize)
                {
                    _frameSampleCount++;
                }
            }
        }

        private static bool IsFinite(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v);
        }

        private static bool IsValidEditorTile(TileType tile)
        {
            return tile == TileType.Empty ||
                   tile == TileType.Solid ||
                   tile == TileType.Spike ||
                   tile == TileType.OneWay ||
                   tile == TileType.Goal;
        }

        private static bool IsValidEntityTool(EditorTool tool)
        {
            return tool == EditorTool.Plate ||
                   tool == EditorTool.Gate ||
                   tool == EditorTool.Crystal ||
                   tool == EditorTool.Turret ||
                   tool == EditorTool.Shield ||
                   tool == EditorTool.Stalker ||
                   tool == EditorTool.Spawn ||
                   tool == EditorTool.Goal;
        }
    }
}
