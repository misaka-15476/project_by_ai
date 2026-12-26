using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_skylineTests
    {
        private const float Tile = GameConstants.TileSize;

        private static TileType TileAt(LevelData level, int tx, int ty)
        {
            return (TileType)level.Grid[ty * level.Width + tx];
        }

        private static float CenterX(PlayerView p)
        {
            return (p.X + p.W * 0.5f) / Tile;
        }

        private static float CenterY(PlayerView p)
        {
            return (p.Y + p.H * 0.5f) / Tile;
        }

        private static float FootY(PlayerView p)
        {
            return (p.Y + p.H) / Tile;
        }

        private static float DistPx(float axTiles, float ayTiles, float bxTiles, float byTiles)
        {
            float dx = (axTiles - bxTiles) * Tile;
            float dy = (ayTiles - byTiles) * Tile;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("skyline");
            Assert.IsTrue(level.Chapter, "skyline must run with Chapter=true so TrialReady enforces >=2 echo bounces.");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        private static InputFrame Step(GameEngine engine, InputFrame input, List<InputFrame> log, List<GameEvent> events)
        {
            if (log != null) log.Add(input);
            EngineTickResult res = engine.Tick(GameConstants.FixedDt, _ => input);
            if (events != null && res.Events != null)
            {
                for (int i = 0; i < res.Events.Count; i++)
                {
                    events.Add(res.Events[i]);
                }
            }
            return input;
        }

        private static void WaitTicks(GameEngine engine, List<InputFrame> log, List<GameEvent> events, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
        }

        private static void ToggleEcho(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            InputFrame f = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            f.EchoPressed = true;
            Step(engine, f, log, events);
        }

        private static void CancelEcho(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            InputFrame f = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            f.CancelEcho = true;
            Step(engine, f, log, events);
        }

        private static void MoveToX(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float targetX,
            int maxTicks,
            float tolerance = 0.25f)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                float cx = CenterX(v.Player);
                if (Math.Abs(cx - targetX) <= tolerance && v.Player.Grounded)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx < targetX ? 1f : -1f;
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "MoveToX({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}, deaths={5}",
                targetX, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive, end.DeathCount));
        }

        private static void JumpAndLand(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float moveX,
            float minTargetX,
            float maxTargetX,
            int surfaceRow,
            int maxTicks,
            string label,
            bool holdJump = true,
            int dashAtTick = -1,
            float dashMoveX = 1f,
            float dashMoveY = 0f,
            bool centerSteer = false)
        {
            float targetCenter = (minTargetX + maxTargetX) * 0.5f;
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = CenterX(p);
                float fy = FootY(p);

                if (i > 4 &&
                    p.Grounded &&
                    cx >= minTargetX &&
                    cx <= maxTargetX &&
                    Math.Abs(fy - surfaceRow) < 0.15f)
                {
                    return;
                }

                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i == 0)
                {
                    input.MoveX = moveX;
                    input.JumpPressed = true;
                    input.JumpHeld = holdJump;
                }
                else if (i == dashAtTick)
                {
                    input.MoveX = dashMoveX;
                    input.MoveY = dashMoveY;
                    input.DashPressed = true;
                }
                else
                {
                    if (centerSteer)
                    {
                        input.MoveX = Math.Abs(cx - targetCenter) < 0.25f ? 0f : (cx < targetCenter ? 1f : -1f);
                    }
                    else
                    {
                        input.MoveX = moveX;
                    }
                    input.JumpHeld = holdJump && p.Vy < 0f;
                }

                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "{0} timed out at x={1:F2}, footY={2:F2}, grounded={3}, vy={4:F1}, deaths={5}",
                label, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Vy, end.DeathCount));
        }

        private static void DropThroughOneWay(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            int maxTicks,
            float targetFootRow)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (i > 4 && v.Player.Grounded && Math.Abs(FootY(v.Player) - targetFootRow) < 0.15f)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i < 4)
                {
                    input.MoveY = 1f;
                    input.JumpPressed = i == 0;
                    input.JumpHeld = i == 0;
                }
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "DropThroughOneWay({0:F1}) timed out at x={1:F2}, footY={2:F2}, grounded={3}",
                targetFootRow, CenterX(end.Player), FootY(end.Player), end.Player.Grounded));
        }

        private static void EchoBounceToSurface(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float echoStandX,
            float moveAfterBounceX,
            float minTargetX,
            float maxTargetX,
            int targetSurfaceRow,
            string label,
            int dashAtBounceTick = -1,
            float dashDirX = 1f,
            float dashDirY = 0f)
        {
            int bouncesBefore = engine.GetWorldView().EchoBounceCount;
            MoveToX(engine, log, events, echoStandX, 240, 0.25f);
            // Record stationary anchor echo (10 ticks >= min 6 ticks).
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 10);
            ToggleEcho(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().Echo.Active, label + ": echo must be active after toggle.");

            // Small vertical hop straight up to land onto the echo head (Vy > 0).
            bool bounced = false;
            int sinceBounce = 0;
            for (int i = 0; i < 160; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = CenterX(p);
                float fy = FootY(p);

                if (v.EchoBounceCount > bouncesBefore)
                {
                    bounced = true;
                    sinceBounce++;
                }

                if (bounced &&
                    p.Grounded &&
                    cx >= minTargetX &&
                    cx <= maxTargetX &&
                    Math.Abs(fy - targetSurfaceRow) < 0.15f)
                {
                    return;
                }

                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i == 0)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else if (!bounced)
                {
                    input.JumpHeld = p.Vy < 0f && i < 20;
                    if (Math.Abs(cx - echoStandX) > 0.18f)
                    {
                        input.MoveX = cx < echoStandX ? 1f : -1f;
                    }
                }
                else
                {
                    if (sinceBounce == dashAtBounceTick)
                    {
                        input.DashPressed = true;
                        input.MoveX = dashDirX;
                        input.MoveY = dashDirY;
                    }
                    else
                    {
                        float targetCenter = (minTargetX + maxTargetX) * 0.5f;
                        input.MoveX = (moveAfterBounceX != 0f && cx < minTargetX + 0.5f)
                            ? moveAfterBounceX
                            : (Math.Abs(cx - targetCenter) < 0.35f ? 0f : (cx < targetCenter ? 1f : -1f));
                    }
                    input.JumpHeld = false;
                }

                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "{0} timed out: bounced={1}, bounces={2}->{3}, x={4:F2}, footY={5:F2}, grounded={6}, deaths={7}",
                label, bounced, bouncesBefore, end.EchoBounceCount, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.DeathCount));
        }

        private static bool HasCheckpointActivated(WorldView v, string id)
        {
            for (int i = 0; i < v.Checkpoints.Count; i++)
            {
                if (v.Checkpoints[i].Id == id) return v.Checkpoints[i].Activated;
            }
            return false;
        }

        private static bool IsCrystalCollected(WorldView v, string id)
        {
            for (int i = 0; i < v.Crystals.Count; i++)
            {
                if (v.Crystals[i].Id == id) return !v.Crystals[i].Active;
            }
            return false;
        }

        private static bool IsEnemyAlive(WorldView v, string id)
        {
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                if (v.Enemies[i].Id == id) return v.Enemies[i].Alive;
            }
            return false;
        }

        private static void ClimbFromSpawnToDemoDeck(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 5.8f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 7.0f, 10.5f, 10, 90, "Spawn->R10(7..10)");
            JumpAndLand(engine, log, events, 1f, 11.2f, 15.2f, 8, 90, "R10->DemoDeckR08(11..15)");
        }

        private static void ClimbSafe54ToPreRingBeam(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 53.6f, 180, 0.3f);
            JumpAndLand(engine, log, events, -1f, 50.2f, 52.8f, 10, 90, "safe54->R10(50..52)", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 50.2f, 53.4f, 8, 90, "R10->PreRingR08(50..53)", true, -1, 1f, 0f, true);
        }

        private static void RunAcrossBottomToGoal(GameEngine engine, List<InputFrame> log, List<GameEvent> events, int maxTicks)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = CenterX(v.Player) > 92.6f ? -1f : 1f;
                Step(engine, input, log, events);
            }
        }

        [Test]
        public void StructureAnchorsValidatorAndJammerGeometry()
        {
            LevelData level = MapLibrary.Build("skyline");
            LevelData second = MapLibrary.Build("skyline");
            Assert.AreNotSame(level.Grid, second.Grid, "Each Build() call must allocate a fresh Grid.");

            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, "LevelValidator failed: " + validated.Error);

            Assert.AreEqual("skyline", level.Id);
            Assert.AreEqual(96, level.Width);
            Assert.AreEqual(14, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(11, level.Spawn.Ty);
            Assert.AreEqual(92, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(0, level.Plates.Count);
            Assert.AreEqual(0, level.Gates.Count);
            Assert.AreEqual(1, level.Enemies.Count);

            EnemyDef drone = level.Enemies[0];
            Assert.AreEqual("dojo-drone", drone.Id);
            Assert.AreEqual(EnemyKind.Turret, drone.Kind);
            Assert.AreEqual(58, drone.Tx);
            Assert.AreEqual(8, drone.Ty);
            Assert.AreEqual(1, drone.PatrolRange);
            Assert.AreEqual(-1, drone.Facing);

            // Checkpoints preserved with safe non-spike surroundings
            string[] expectedCp = { "safe28", "safe54", "safe81" };
            int[] expectedCpX = { 28, 54, 81 };
            Assert.AreEqual(3, level.Checkpoints.Count);
            for (int i = 0; i < 3; i++)
            {
                CheckpointDef cp = level.Checkpoints[i];
                Assert.AreEqual(expectedCp[i], cp.Id);
                Assert.AreEqual(expectedCpX[i], cp.Tx);
                Assert.AreEqual(11, cp.Ty);
                Assert.AreEqual(TileType.Solid, TileAt(level, cp.Tx, 12));
                Assert.AreNotEqual(TileType.Spike, TileAt(level, cp.Tx, 11));
            }

            // Single goal tile
            int goalCount = 0;
            int spikeCount = 0;
            for (int ty = 0; ty < level.Height; ty++)
            {
                for (int tx = 0; tx < level.Width; tx++)
                {
                    TileType t = TileAt(level, tx, ty);
                    if (t == TileType.Goal) goalCount++;
                    if (t == TileType.Spike) spikeCount++;
                }
            }
            Assert.AreEqual(1, goalCount);
            Assert.LessOrEqual(spikeCount, 16, "Focused hazard spikes should remain compact, not monolithic carpets.");

            // Act 1 safe demo zone has zero spikes beneath R08(11..15)..R04(18..24)
            for (int x = 1; x <= 29; x++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(level, x, 11), "Act 1 low line must remain spike-free at x=" + x);
            }

            // Crystals preserved (optional collectibles)
            Assert.AreEqual(3, level.Crystals.Count);
            Assert.AreEqual("cell20", level.Crystals[0].Id);
            Assert.AreEqual("cell46", level.Crystals[1].Id);
            Assert.AreEqual("cell73", level.Crystals[2].Id);

            // Jammer geometry contract: safe54 & pre-ring launch beam are OUTSIDE JamRadius (135px),
            // while safe54 is INSIDE trigger distance (260px) so player sees the ring pulse before jumping.
            float droneCx = 58.5f;
            float droneCy = 8.5f;
            float safe54Dist = DistPx(54.5f, 11.5f, droneCx, droneCy);
            Assert.Greater(safe54Dist, GameWorld.JamRadius, "safe54 must be outside JamRadius.");
            Assert.Less(Math.Abs(54.5f - droneCx) * Tile, 260f, "safe54 must be inside JamLock trigger range.");

            float preRingDist = DistPx(53.0f, 7.5f, droneCx, droneCy);
            Assert.Greater(preRingDist, GameWorld.JamRadius, "Pre-ring launch beam R08(50..53) must be outside JamRadius.");

            float highOverpassDist = DistPx(58.5f, 3.5f, droneCx, droneCy);
            Assert.Greater(highOverpassDist, GameWorld.JamRadius, "High overpass R04(55..61) must sit cleanly above JamRadius.");

            float eastPierDist = DistPx(63.5f, 6.5f, droneCx, droneCy);
            Assert.Greater(eastPierDist, GameWorld.JamRadius, "East landing pier R07(63..68) must be outside JamRadius.");

            // TrialReady rule verification
            Assert.IsFalse(ChapterRun.TrialReady(3, 0, 0, 1));
            Assert.IsFalse(ChapterRun.TrialReady(3, 1, 0, 1));
            Assert.IsTrue(ChapterRun.TrialReady(3, 2, 0, 1));
            Assert.IsTrue(ChapterRun.TrialReady(3, 2, 0, 0));
        }

        [Test]
        public void AntiCheeseGoalBlockedWithoutTwoEchoBouncesAndActiveEchoPersistsWhenJammed()
        {
            // Part A: Chapter mode blocks Goal with 0 echo bounces (even standing directly on G)
            LevelData level = MapLibrary.Build("skyline");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Traverse cleanly without ANY echo bounces via dash/jumps along low reset line & R09 pier
            MoveToX(engine, log, events, 29.4f, 520, 0.35f);
            JumpAndLand(engine, log, events, 1f, 31.1f, 33.8f, 9, 90, "ApproachPier->R09");
            // Dash right across focused chasm & continue to safe54 (0 bounces)
            MoveToX(engine, log, events, 33.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 39.2f, 44.5f, 10, 120, "PierDashOverSpikes->R10", true, 32, 1f, 0f);
            DropThroughOneWay(engine, log, events, 90, 12f);
            MoveToX(engine, log, events, 44.4f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 49.0f, 55.5f, 12, 120, "SkipAct2Spikes->safe54", true, 24, 1f, 0f);
            MoveToX(engine, log, events, 56.2f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 61.2f, 68.5f, 12, 140, "DashPastDronePit->R12", true, 28, 1f, 0f);
            MoveToX(engine, log, events, 69.2f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 74.2f, 82.0f, 12, 140, "SkipAct3Spikes->safe81", true, 28, 1f, 0f);
            RunAcrossBottomToGoal(engine, log, events, 260);

            WorldView afterZero = engine.GetWorldView();
            Assert.AreEqual(0, afterZero.EchoBounceCount);
            Assert.IsFalse(afterZero.GoalReady, "Goal must NOT unlock with 0 echo bounces.");
            Assert.IsFalse(afterZero.Cleared, "Stage must NOT clear with 0 echo bounces.");

            // Do exactly 1 bounce near Goal and verify Goal still locked
            EchoBounceToSurface(engine, log, events, 82.8f, 1f, 84.5f, 87.5f, 10, "SingleBounceNearGoal");
            DropThroughOneWay(engine, log, events, 90, 12f);
            RunAcrossBottomToGoal(engine, log, events, 200);
            WorldView afterOne = engine.GetWorldView();
            Assert.AreEqual(1, afterOne.EchoBounceCount);
            Assert.IsFalse(afterOne.GoalReady, "Goal must NOT unlock with only 1 echo bounce.");
            Assert.IsFalse(afterOne.Cleared, "Stage must NOT clear with only 1 echo bounce.");

            // Part B: Jammer blocks NEW recording while ALREADY-ACTIVE echo continues!
            GameEngine jamEngine = CreateEngine(out _);
            List<InputFrame> jamLog = new List<InputFrame>();
            List<GameEvent> jamEvents = new List<GameEvent>();

            MoveToX(jamEngine, jamLog, jamEvents, 29.4f, 520, 0.35f);
            JumpAndLand(jamEngine, jamLog, jamEvents, 1f, 31.1f, 33.8f, 9, 90, "JamTest->Pier");
            MoveToX(jamEngine, jamLog, jamEvents, 33.3f, 120, 0.25f);
            JumpAndLand(jamEngine, jamLog, jamEvents, 1f, 39.2f, 44.5f, 10, 120, "JamTest->R10a", true, 32, 1f, 0f);
            DropThroughOneWay(jamEngine, jamLog, jamEvents, 90, 12f);
            MoveToX(jamEngine, jamLog, jamEvents, 44.4f, 120, 0.3f);
            JumpAndLand(jamEngine, jamLog, jamEvents, 1f, 52.5f, 55.2f, 12, 120, "JamTest->safe54", true, 24, 1f, 0f);
            ClimbSafe54ToPreRingBeam(jamEngine, jamLog, jamEvents);

            // Pre-record echo running right from outside the jam circle (R08 50..53)
            MoveToX(jamEngine, jamLog, jamEvents, 52.8f, 120, 0.3f);
            ToggleEcho(jamEngine, jamLog, jamEvents);
            JumpAndLand(jamEngine, jamLog, jamEvents, 1f, 56.2f, 59.5f, 9, 180, "PreRecordIntoRing->R09");
            WaitTicks(jamEngine, jamLog, jamEvents, 6);
            ToggleEcho(jamEngine, jamLog, jamEvents);
            Assert.IsTrue(jamEngine.GetWorldView().Echo.Active, "Pre-recorded echo must spawn and stay active.");

            // Wait inside the violet jam circle until dojo-drone fires and applies JamTicks
            bool sawJamLock = false;
            bool sawJamFire = false;
            bool sawJammedWhileEchoActive = false;
            bool blockedNewEcho = false;

            for (int i = 0; i < 240; i++)
            {
                int prevCount = jamEvents.Count;
                WorldView v = jamEngine.GetWorldView();
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                // Keep player standing safely on R09(56..59) inside JamRadius
                float cx = CenterX(v.Player);
                if (cx < 57.0f) input.MoveX = 1f;
                else if (cx > 58.6f) input.MoveX = -1f;

                if (v.Player.JamTicks > 0 && v.Echo.Active && !sawJammedWhileEchoActive)
                {
                    sawJammedWhileEchoActive = true;
                    // Attempt to press Q while jammed — must NOT start a new recording or clear active echo
                    input.EchoPressed = true;
                    Step(jamEngine, input, jamLog, jamEvents);
                    WorldView post = jamEngine.GetWorldView();
                    blockedNewEcho = post.Player.EchoState != EchoState.Recording && post.Echo.Active;
                    break;
                }

                Step(jamEngine, input, jamLog, jamEvents);
                for (int e = prevCount; e < jamEvents.Count; e++)
                {
                    if (jamEvents[e].Type == GameEventType.JamLock) sawJamLock = true;
                    if (jamEvents[e].Type == GameEventType.JamFire) sawJamFire = true;
                }
            }

            Assert.IsTrue(sawJamLock, "Expected JamLock event when approaching/entering jam circle.");
            Assert.IsTrue(sawJamFire, "Expected JamFire event inside jam circle.");
            Assert.IsTrue(sawJammedWhileEchoActive, "Expected Player.JamTicks > 0 while active echo persists.");
            Assert.IsTrue(blockedNewEcho, "Expected Q press while jammed to be blocked without killing active echo.");
        }

        [Test]
        public void MainlinePreRecordJammerCrossingClearsStage()
        {
            GameEngine engine = CreateEngine(out _);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Act 1: Zero-risk demo — vertical echo bounce onto solid launch beam R04(18..24)
            ClimbFromSpawnToDemoDeck(engine, log, events);
            EchoBounceToSurface(engine, log, events, 15.1f, 1f, 18.0f, 24.5f, 4, "Act1_BounceToBeamR04");
            MoveToX(engine, log, events, 24.3f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 25.0f, 28.8f, 7, 140, "Act1_Beam->StepR07");
            DropThroughOneWay(engine, log, events, 90, 12f);
            MoveToX(engine, log, events, 28.2f, 120, 0.35f);
            Assert.IsTrue(HasCheckpointActivated(engine.GetWorldView(), "safe28"), "safe28 should activate.");

            // Act 2: Horizontal cliff-relay from solid launch pier R09(31..33) across 6-tile chasm
            MoveToX(engine, log, events, 29.4f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 31.1f, 33.8f, 9, 90, "Act2_safe28->PierR09");
            EchoBounceToSurface(engine, log, events, 33.2f, 1f, 40.0f, 44.8f, 8, "Act2_RelayBounce->DeckR08", 44, 1f, 0f);
            // Hop to observation deck R08(50..53) outside jam ring
            MoveToX(engine, log, events, 44.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 50.2f, 53.8f, 8, 120, "Act2_Deck->PreRingObsR08", true, 28, 1f, 0f);

            // Act 3: Pre-record outside jam circle, enter jam circle, bounce off active echo WITHOUT killing drone
            MoveToX(engine, log, events, 51.2f, 120, 0.3f);
            ToggleEcho(engine, log, events);
            JumpAndLand(engine, log, events, 1f, 56.2f, 59.5f, 9, 120, "Act3_PreRecord->RingR09");
            WaitTicks(engine, log, events, 10);
            ToggleEcho(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().Echo.Active, "Pre-recorded echo must be active for ring relay.");

            // Wait for the pre-recorded echo to finish crossing into R09(56..59) and hold steady as a relay anchor.
            for (int w = 0; w < 180; w++)
            {
                WorldView v = engine.GetWorldView();
                float ex = (v.Echo.X + v.Echo.W * 0.5f) / Tile;
                if (v.Echo.Active && v.Echo.PlaybackRemainingTicks == 0 && ex >= 56.0f) break;
                InputFrame hold = InputFrame.CreateEmpty(v.Tick);
                float cx = CenterX(v.Player);
                if (cx < 56.5f) hold.MoveX = 1f;
                else if (cx > 59.0f) hold.MoveX = -1f;
                Step(engine, hold, log, events);
            }
            WorldView ready = engine.GetWorldView();
            Assert.IsTrue(ready.Echo.Active, "Pre-recorded echo must still be active upon entering hold pose inside ring.");
            float anchorX = (ready.Echo.X + ready.Echo.W * 0.5f) / Tile;
            MoveToX(engine, log, events, anchorX, 120, 0.2f);

            // Bounce off the active echo on R09(56..59) onto east landing pier R07(63..68)
            int preBounces = engine.GetWorldView().EchoBounceCount;
            bool bounced = false;
            int sinceBounce = 0;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                if (v.EchoBounceCount > preBounces)
                {
                    bounced = true;
                    sinceBounce++;
                }
                if (bounced && p.Grounded && CenterX(p) >= 63.0f && CenterX(p) <= 68.8f && Math.Abs(FootY(p) - 7f) < 0.15f)
                {
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i == 0)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else if (!bounced)
                {
                    float cx = CenterX(p);
                    if (Math.Abs(cx - anchorX) > 0.18f) input.MoveX = cx < anchorX ? 1f : -1f;
                    input.JumpHeld = p.Vy < 0f && i < 20;
                }
                else
                {
                    input.MoveX = 1f;
                    if (sinceBounce == 30)
                    {
                        input.DashPressed = true;
                        input.MoveX = 1f;
                        input.MoveY = 0f;
                    }
                }
                Step(engine, input, log, events);
            }
            Assert.IsTrue(bounced, "Act3 must bounce off active echo inside jam circle.");

            // Broken bridge reconnect R07(63..68) -> R06(74..78) -> R10(79..81) -> safe81(81,11) -> Goal(92,11)
            MoveToX(engine, log, events, 68.3f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 74.0f, 78.8f, 6, 120, "Act3_Reconnect->R06", true, 32, 1f, 0f);
            JumpAndLand(engine, log, events, 1f, 79.0f, 82.5f, 10, 120, "Act3_R06->R10");
            // Wait: if player jumped directly to R12 safe zone, skip DropThrough
            if (Math.Abs(FootY(engine.GetWorldView().Player) - 12f) > 0.2f)
            {
                DropThroughOneWay(engine, log, events, 90, 12f);
            }
            MoveToX(engine, log, events, 81.2f, 120, 0.35f);
            Assert.IsTrue(HasCheckpointActivated(engine.GetWorldView(), "safe81"), "safe81 should activate.");

            RunAcrossBottomToGoal(engine, log, events, 260);
            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, "Mainline must clear skyline.");
            Assert.GreaterOrEqual(end.EchoBounceCount, 2, "Mainline must satisfy >=2 echo bounces.");
            Assert.AreEqual(0, end.DeathCount, "Mainline should achieve 0 deaths.");
            Assert.IsTrue(IsEnemyAlive(end, "dojo-drone"), "Mainline clears without destroying dojo-drone.");
            TestContext.WriteLine(string.Format(
                "Mainline CLEAR: ticks={0}, elapsed={1:F2}s, bounces={2}, deaths={3}, rank={4}",
                end.Tick, end.ElapsedSec, end.EchoBounceCount, end.DeathCount, end.Rank));
        }

        [Test]
        public void AlternateOverRingNoCombatSpeedrunAndCrystalsClearsStage()
        {
            GameEngine engine = CreateEngine(out _);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Act 1: Vertical echo bounce onto R04(18..24) + collect cell20(20,3)
            ClimbFromSpawnToDemoDeck(engine, log, events);
            EchoBounceToSurface(engine, log, events, 15.1f, 1f, 18.0f, 24.5f, 4, "Alt_BounceToBeamR04");
            MoveToX(engine, log, events, 20.5f, 120, 0.3f);
            Assert.IsTrue(IsCrystalCollected(engine.GetWorldView(), "cell20"), "Optional crystal cell20 should be collected.");
            CancelEcho(engine, log, events);

            // Descend through R07(25..28) -> safe28
            MoveToX(engine, log, events, 24.3f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 25.0f, 28.8f, 7, 140, "Alt_R04->R07");
            DropThroughOneWay(engine, log, events, 90, 12f);
            MoveToX(engine, log, events, 28.2f, 120, 0.35f);

            // Act 2: Jump Pier -> dash/bounce to R08(40..44) -> optional crystal island R06(45..48) cell46(46,5)
            MoveToX(engine, log, events, 29.4f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 31.1f, 33.8f, 9, 90, "Alt_Pier");
            MoveToX(engine, log, events, 33.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 40.0f, 44.5f, 10, 120, "Alt_DashToR10", true, 32, 1f, 0f);
            JumpAndLand(engine, log, events, 0f, 40.0f, 44.5f, 8, 90, "Alt_R10->R08", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 1f, 45.2f, 48.6f, 6, 100, "Alt_R08->CrystalIslandR06");
            MoveToX(engine, log, events, 46.5f, 100, 0.3f);
            Assert.IsTrue(IsCrystalCollected(engine.GetWorldView(), "cell46"), "Optional crystal cell46 should be collected.");

            // Step to pre-ring beam R08(50..53), OUTSIDE jam circle
            JumpAndLand(engine, log, events, 1f, 50.2f, 53.6f, 8, 100, "Alt_R06->PreRingR08");

            // Over-ring non-combat speedrun: Echo Bounce #2 from R08(50..53) -> High Overpass R04(55..61) ABOVE jam ring!
            EchoBounceToSurface(engine, log, events, 53.2f, 1f, 55.2f, 61.5f, 4, "Alt_BounceToHighOverpassR04");
            MoveToX(engine, log, events, 60.8f, 120, 0.3f);
            // Verify never jammed on upper overpass
            Assert.AreEqual(0, engine.GetWorldView().Player.JamTicks, "High overpass route stays outside JamRadius.");

            // Drop/jump to East Pier R07(63..68) -> grab cell73(73,5) -> land R06(74..78) -> safe81 -> Goal
            JumpAndLand(engine, log, events, 1f, 63.0f, 68.5f, 7, 110, "Alt_Overpass->EastPierR07");
            MoveToX(engine, log, events, 68.3f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 74.0f, 78.8f, 6, 120, "Alt_GrabCell73->R06", true, 32, 1f, 0f);
            Assert.IsTrue(IsCrystalCollected(engine.GetWorldView(), "cell73"), "Optional crystal cell73 should be collected.");

            // Drop to safe81 & clear
            MoveToX(engine, log, events, 78.2f, 100, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 12f);
            MoveToX(engine, log, events, 81.2f, 120, 0.35f);
            RunAcrossBottomToGoal(engine, log, events, 260);

            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, "Alternate over-ring route must clear skyline.");
            Assert.GreaterOrEqual(end.EchoBounceCount, 2);
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsTrue(IsEnemyAlive(end, "dojo-drone"), "No-combat speedrun keeps dojo-drone alive.");
            TestContext.WriteLine(string.Format(
                "Alternate OVER-RING CLEAR: ticks={0}, elapsed={1:F2}s, bounces={2}, crystals=3/3, deaths={3}, rank={4}",
                end.Tick, end.ElapsedSec, end.EchoBounceCount, end.DeathCount, end.Rank));
        }

        [Test]
        public void DeliberateFailureLowLineResetAndDeathRecoveryClearsStage()
        {
            GameEngine engine = CreateEngine(out _);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Failure A: Miss Act 1 high beam without echo -> safe zero-death landing on low reset line R12
            ClimbFromSpawnToDemoDeck(engine, log, events);
            JumpAndLand(engine, log, events, 1f, 16.0f, 22.0f, 12, 160, "FailA_MissBeamToSafeFloor");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount, "Low reset line must catch Act 1 miss with 0 deaths.");

            // Recover back to Act 1 deck and complete Bounce #1
            MoveToX(engine, log, events, 5.8f, 360, 0.35f);
            JumpAndLand(engine, log, events, 1f, 7.0f, 10.5f, 10, 90, "RecoverA->R10");
            JumpAndLand(engine, log, events, 1f, 11.2f, 15.2f, 8, 90, "RecoverA->R08");
            EchoBounceToSurface(engine, log, events, 15.1f, 1f, 18.0f, 24.5f, 4, "RecoverA_BounceToR04");

            // Advance to checkpoint safe54(54,11)
            MoveToX(engine, log, events, 24.3f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 25.0f, 28.8f, 7, 140, "Rec->R07");
            DropThroughOneWay(engine, log, events, 90, 12f);
            MoveToX(engine, log, events, 29.4f, 120, 0.35f);
            JumpAndLand(engine, log, events, 1f, 31.1f, 33.8f, 9, 90, "Rec->Pier");
            MoveToX(engine, log, events, 33.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 39.2f, 44.5f, 10, 120, "Rec->R10a", true, 32, 1f, 0f);
            DropThroughOneWay(engine, log, events, 90, 12f);
            MoveToX(engine, log, events, 44.4f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 52.5f, 55.2f, 12, 120, "Rec->safe54", true, 24, 1f, 0f);
            MoveToX(engine, log, events, 54.4f, 120, 0.25f);
            Assert.IsTrue(HasCheckpointActivated(engine.GetWorldView(), "safe54"), "safe54 must be active before Failure B.");

            // Failure B: Deliberately walk into focused spikes ^^^^ at x=57..60 under dojo-drone
            int deathsBefore = engine.GetWorldView().DeathCount;
            bool respawnedAtSafe54 = false;
            for (int i = 0; i < 160; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount > deathsBefore && v.Player.Alive && v.Player.Grounded && Math.Abs(CenterX(v.Player) - 54.5f) < 0.6f)
                {
                    respawnedAtSafe54 = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (v.DeathCount == deathsBefore && v.Player.Alive)
                {
                    input.MoveX = 1f;
                }
                Step(engine, input, log, events);
            }
            Assert.IsTrue(respawnedAtSafe54, "Player must die on spikes x=57..60 and respawn cleanly at safe54.");
            Assert.AreEqual(1, engine.GetWorldView().DeathCount);

            // Recover from safe54 via R10(50..52) -> R08(50..53) -> High Overpass R04(55..61) (Bounce #2) -> Goal
            ClimbSafe54ToPreRingBeam(engine, log, events);
            EchoBounceToSurface(engine, log, events, 53.2f, 1f, 55.2f, 61.5f, 4, "RecoverB_OverpassR04");
            MoveToX(engine, log, events, 60.8f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 63.0f, 68.5f, 7, 150, "RecoverB->R07");
            DropThroughOneWay(engine, log, events, 90, 10f);
            DropThroughOneWay(engine, log, events, 90, 12f);
            MoveToX(engine, log, events, 69.2f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 74.2f, 82.0f, 12, 140, "RecoverB->safe81", true, 28, 1f, 0f);
            RunAcrossBottomToGoal(engine, log, events, 260);

            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, "Recovery route after deliberate failure must clear skyline.");
            Assert.AreEqual(1, end.DeathCount);
            Assert.GreaterOrEqual(end.EchoBounceCount, 2);
            TestContext.WriteLine(string.Format(
                "Failure+Recovery CLEAR: ticks={0}, elapsed={1:F2}s, bounces={2}, deaths={3}, rank={4}",
                end.Tick, end.ElapsedSec, end.EchoBounceCount, end.DeathCount, end.Rank));
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            const int totalTicks = 480;
            InputFrame[] script = new InputFrame[totalTicks];
            for (int t = 0; t < totalTicks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 110) f.MoveX = 1f;
                else if (t < 200) f.MoveX = -0.5f;
                else if (t < 360) f.MoveX = 1f;
                else f.MoveX = 0.25f;

                if (t == 40 || t == 145 || t == 250 || t == 320) f.JumpPressed = true;
                f.JumpHeld = (t >= 40 && t < 68) || (t >= 145 && t < 170) || (t >= 250 && t < 275) || (t >= 320 && t < 345);
                if (t == 95 || t == 280) f.DashPressed = true;
                if (t == 120 || t == 165) f.EchoPressed = true;
                if (t == 380) f.CancelEcho = true;
                script[t] = f;
            }

            uint RunAtHz(double hz)
            {
                GameEngine engine = CreateEngine(out _);
                double stepDt = 1.0 / hz;
                double simBudget = totalTicks * GameConstants.FixedDt;
                double acc = 0.0;
                int cursor = 0;
                while (engine.GetWorldView().Tick < totalTicks && acc < simBudget + 1.0)
                {
                    acc += stepDt;
                    engine.Tick(stepDt, tick => script[Math.Min(Math.Max(tick, 0), totalTicks - 1)]);
                    cursor++;
                    if (cursor > totalTicks * 4) break;
                }
                Assert.AreEqual(totalTicks, engine.GetWorldView().Tick, "Did not reach exact tick count at " + hz + "Hz");
                return engine.GetWorldView().StateHash;
            }

            uint h30 = RunAtHz(30.0);
            uint h60 = RunAtHz(60.0);
            uint h144 = RunAtHz(144.0);

            Assert.AreEqual(h30, h60, "30Hz and 60Hz hashes must match identically.");
            Assert.AreEqual(h60, h144, "60Hz and 144Hz hashes must match identically.");
            TestContext.WriteLine(string.Format("Determinism OK: ticks={0}, hash=0x{1:X8}", totalTicks, h60));
        }
    }
}
