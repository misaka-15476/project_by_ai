using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_prologue_homeTests
    {
        private const float Tile = GameConstants.TileSize;

        private static bool NearAnchor(WorldView view, float anchorX, float anchorY)
        {
            PlayerView p = view.Player;
            return Math.Abs((p.X + p.W * 0.5f) / Tile - anchorX) < 2.6f &&
                   Math.Abs((p.Y + p.H) / Tile - anchorY) < 3.5f;
        }

        private static TileType TileAt(LevelData level, int tx, int ty)
        {
            return (TileType)level.Grid[ty * level.Width + tx];
        }

        private static void AssertReachableLanding(
            GameEngine engine,
            List<InputFrame> log,
            float targetMinX,
            float targetMaxX,
            int surfaceRow,
            int maxTicks,
            string label,
            bool jumpFirst = true,
            bool holdJump = true,
            bool dropThrough = false)
        {
            int startTick = engine.GetWorld().Tick;
            bool jumped = false;

            for (int step = 0; step < maxTicks; step++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = (p.X + p.W * 0.5f) / Tile;
                float footY = (p.Y + p.H) / Tile;

                if (p.Grounded &&
                    cx >= targetMinX &&
                    cx <= targetMaxX &&
                    Math.Abs(footY - surfaceRow) < 0.15f)
                {
                    return;
                }

                if (v.Cleared)
                {
                    Assert.Fail(label + ": cleared level unexpectedly before reaching landing.");
                }

                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float targetCenter = (targetMinX + targetMaxX) * 0.5f;

                if (dropThrough && step == 0)
                {
                    input.MoveY = 1f;
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                    jumped = true;
                }
                else if (jumpFirst && !jumped && p.Grounded)
                {
                    bool closeEnough = Math.Abs(cx - targetCenter) < 4.5f;
                    if (!closeEnough && surfaceRow <= (int)Math.Round(footY))
                    {
                        input.MoveX = cx < targetCenter ? 1f : -1f;
                    }
                    else
                    {
                        input.MoveX = cx < targetCenter ? 1f : (cx > targetCenter ? -1f : 0f);
                        input.JumpPressed = true;
                        input.JumpHeld = holdJump;
                        jumped = true;
                    }
                }
                else
                {
                    if (cx < targetMinX + 0.1f)
                    {
                        input.MoveX = 1f;
                    }
                    else if (cx > targetMaxX - 0.1f)
                    {
                        input.MoveX = -1f;
                    }
                    else if (Math.Abs(cx - targetCenter) > 0.25f)
                    {
                        input.MoveX = cx < targetCenter ? 1f : -1f;
                    }
                    input.JumpHeld = holdJump && !p.Grounded && p.Vy < 0f;
                }

                log.Add(input);
                engine.Tick(GameConstants.FixedDt, _ => input);
            }

            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "{0}: failed to reach x=[{1:F1},{2:F1}] row={3} within {4} ticks (ended at tick={5}, x={6:F2}, footY={7:F2}, grounded={8}).",
                label,
                targetMinX,
                targetMaxX,
                surfaceRow,
                maxTicks,
                end.Tick - startTick,
                (end.Player.X + end.Player.W * 0.5f) / Tile,
                (end.Player.Y + end.Player.H) / Tile,
                end.Player.Grounded));
        }

        private static void RunRightUntilCleared(GameEngine engine, List<InputFrame> log, int maxTicks)
        {
            for (int step = 0; step < maxTicks && !engine.GetWorld().Cleared; step++)
            {
                InputFrame input = InputFrame.CreateEmpty(engine.GetWorld().Tick);
                input.MoveX = 1f;
                log.Add(input);
                engine.Tick(GameConstants.FixedDt, _ => input);
            }
        }

        [Test]
        public void StructureAndStoryAnchorsAreValid()
        {
            LevelData level = MapLibrary.Build("prologue-home");
            LevelData second = MapLibrary.Build("prologue-home");

            Result<LevelData> validation = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validation.Ok, validation.Error);

            Assert.AreEqual("prologue-home", level.Id);
            Assert.AreEqual(48, level.Width);
            Assert.AreEqual(14, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(11, level.Spawn.Ty);
            Assert.AreEqual(44, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(level, 44, 11));

            // Confirm Build() produces independent instances.
            Assert.AreNotSame(level, second);
            Assert.AreNotSame(level.Grid, second.Grid);
            Assert.AreNotSame(level.Crystals, second.Crystals);
            Assert.AreNotSame(level.Hints, second.Hints);

            // Confirm exactly one Goal tile exists.
            int goalCount = 0;
            for (int ty = 0; ty < level.Height; ty++)
            {
                for (int tx = 0; tx < level.Width; tx++)
                {
                    if (TileAt(level, tx, ty) == TileType.Goal)
                    {
                        goalCount++;
                    }
                }
            }
            Assert.AreEqual(1, goalCount);

            // Route contract: no plates, gates, checkpoints, enemies, or spikes.
            Assert.AreEqual(0, level.Plates.Count);
            Assert.AreEqual(0, level.Gates.Count);
            Assert.AreEqual(0, level.Checkpoints.Count);
            Assert.AreEqual(0, level.Enemies.Count);
            Assert.IsNull(level.Boss);

            for (int i = 0; i < level.Grid.Length; i++)
            {
                Assert.AreNotEqual((int)TileType.Spike, level.Grid[i]);
            }

            // Verify story anchors Kettle(10,12) and Asui(19,12) sit on solid floor with open headroom.
            for (int tx = 9; tx <= 11; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, tx, 12), "Kettle base must be solid.");
                Assert.AreEqual(TileType.Empty, TileAt(level, tx, 11), "Kettle row 11 must be open.");
                Assert.AreEqual(TileType.Empty, TileAt(level, tx, 10), "Kettle row 10 must be open.");
            }
            for (int tx = 18; tx <= 20; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, tx, 12), "Asui base must be solid.");
                Assert.AreEqual(TileType.Empty, TileAt(level, tx, 11), "Asui row 11 must be open.");
                Assert.AreEqual(TileType.Empty, TileAt(level, tx, 10), "Asui row 10 must be open.");
            }

            // Ground bypass corridor must stay completely clear from spawn to goal.
            for (int tx = 3; tx <= 44; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, tx, 12));
                Assert.AreNotEqual(TileType.Solid, TileAt(level, tx, 11));
            }
        }

        [Test]
        public void DirectSkipDialogueRouteClearsByHoldingRight()
        {
            LevelData level = MapLibrary.Build("prologue-home");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            bool passedKettle = false;
            bool passedAsui = false;

            for (int i = 0; i < 1200 && !engine.GetWorld().Cleared; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(engine.GetWorld().Tick);
                input.MoveX = 1f;
                log.Add(input);
                engine.Tick(GameConstants.FixedDt, _ => input);

                WorldView v = engine.GetWorldView();
                if (NearAnchor(v, 10f, 12f)) passedKettle = true;
                if (NearAnchor(v, 19f, 12f)) passedAsui = true;
            }

            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, "Holding right must reach the exit without forcing dialogue.");
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsTrue(passedKettle, "Direct walk should pass within Kettle interaction range.");
            Assert.IsTrue(passedAsui, "Direct walk should pass within Asui interaction range.");

            TestContext.Out.WriteLine(string.Format(
                "[DirectRoute] Cleared ticks={0}, elapsed={1:F2}s, deaths={2}",
                end.Tick, end.ElapsedSec, end.DeathCount));
        }

        [Test]
        public void AtticExplorationRouteClimbsToWindowCollectsToothboxAndExits()
        {
            LevelData level = MapLibrary.Build("prologue-home");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            bool pickedToothbox = false;
            bool nearKettleOnStoveShelf = false;

            // 1. Bedside -> step-stool (6..8, 10)
            AssertReachableLanding(engine, log, 6.2f, 8.8f, 10, 120, "Step-stool", jumpFirst: true);
            // 2. Step-stool -> stove hood mezzanine (9..13, 9) above Kettle
            AssertReachableLanding(engine, log, 9.5f, 13.5f, 9, 120, "Stove shelf", jumpFirst: true);
            nearKettleOnStoveShelf = NearAnchor(engine.GetWorldView(), 10f, 12f);
            // 3. Stove hood -> drying-rack rung 1 (15..17, 7)
            AssertReachableLanding(engine, log, 15.2f, 17.8f, 7, 120, "Rack rung 1", jumpFirst: true);
            // 4. Rack rung 1 -> drying-rack rung 2 (19..22, 5)
            AssertReachableLanding(engine, log, 19.2f, 22.8f, 5, 120, "Rack rung 2", jumpFirst: true);
            // 5. Rack rung 2 -> high loft beam (25..28, 5)
            AssertReachableLanding(engine, log, 25.2f, 28.8f, 5, 120, "Loft beam", jumpFirst: true);
            // 6. Loft beam -> window sill overlook (30..36, 6) & optional toothbox glint
            AssertReachableLanding(engine, log, 30.2f, 36.8f, 6, 120, "Window sill", jumpFirst: false, holdJump: false);

            // Walk across the window sill to collect optional toothbox crystal at (33,5).
            for (int step = 0; step < 120; step++)
            {
                WorldView v = engine.GetWorldView();
                float cx = (v.Player.X + v.Player.W * 0.5f) / Tile;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                log.Add(input);
                EngineTickResult res = engine.Tick(GameConstants.FixedDt, _ => input);
                for (int e = 0; e < res.Events.Count; e++)
                {
                    if (res.Events[e].Type == GameEventType.CrystalPickup)
                    {
                        pickedToothbox = true;
                    }
                }
                if (pickedToothbox && cx >= 35.5f) break;
            }

            // 7. Window sill -> exit preview landing (37..39, 8)
            AssertReachableLanding(engine, log, 37.2f, 39.8f, 8, 120, "Exit preview landing", jumpFirst: true, holdJump: false);
            // 8. Exit preview -> doorway step-down (39..41, 10)
            AssertReachableLanding(engine, log, 39.2f, 41.8f, 10, 120, "Doorway step-down", jumpFirst: false, holdJump: false);
            // 9. Drop right into exit G(44,11)
            RunRightUntilCleared(engine, log, 180);

            WorldView end = engine.GetWorldView();
            Assert.IsTrue(nearKettleOnStoveShelf, "Kettle should be inspectable from the stove half-layer.");
            Assert.IsTrue(pickedToothbox, "Optional milk-tooth box glint on the window sill should be reachable.");
            Assert.IsTrue(end.Cleared, "Window overlook route should loop cleanly to the exit.");
            Assert.AreEqual(0, end.DeathCount);

            TestContext.Out.WriteLine(string.Format(
                "[WindowRoute] Cleared ticks={0}, elapsed={1:F2}s, toothbox={2}, nearKettleOnShelf={3}, deaths={4}",
                end.Tick, end.ElapsedSec, pickedToothbox, nearKettleOnStoveShelf, end.DeathCount));
        }

        [Test]
        public void AlternateEastClimbReachesWindowSillFromFloor()
        {
            LevelData level = MapLibrary.Build("prologue-home");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();

            // Walk past Asui on the ground floor to approach the east climb base (22..25, 10).
            for (int step = 0; step < 600; step++)
            {
                WorldView v = engine.GetWorldView();
                float cx = (v.Player.X + v.Player.W * 0.5f) / Tile;
                if (cx >= 19.5f) break;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                log.Add(input);
                engine.Tick(GameConstants.FixedDt, _ => input);
            }

            AssertReachableLanding(engine, log, 22.2f, 25.8f, 10, 120, "East rack base", jumpFirst: true);
            AssertReachableLanding(engine, log, 25.2f, 28.8f, 8, 120, "East mid shelf", jumpFirst: true);
            AssertReachableLanding(engine, log, 30.2f, 36.8f, 6, 120, "Window sill (east climb)", jumpFirst: true);

            // Drop cleanly off the sill right to exit.
            RunRightUntilCleared(engine, log, 360);

            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, string.Format(
                "Alternate east climb should reach window sill and exit cleanly (ended x={0:F2}, footY={1:F2}, tick={2}).",
                (end.Player.X + end.Player.W * 0.5f) / Tile,
                (end.Player.Y + end.Player.H) / Tile,
                end.Tick));
            Assert.AreEqual(0, end.DeathCount);

            TestContext.Out.WriteLine(string.Format(
                "[EastClimb] Cleared ticks={0}, elapsed={1:F2}s, deaths={2}",
                end.Tick, end.ElapsedSec, end.DeathCount));
        }

        [Test]
        public void DeliberateDropMistakeAndOvershootRecoverToExit()
        {
            LevelData level = MapLibrary.Build("prologue-home");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();

            // Climb up to the stove half-layer (9..13, 9), then deliberately drop through (Down + Jump).
            AssertReachableLanding(engine, log, 6.2f, 8.8f, 10, 120, "Step-stool", jumpFirst: true);
            AssertReachableLanding(engine, log, 9.5f, 13.5f, 9, 120, "Stove shelf", jumpFirst: true);
            AssertReachableLanding(engine, log, 8.0f, 14.5f, 12, 120, "Drop-through recovery floor", jumpFirst: false, dropThrough: true);

            // Deliberately walk back left toward bedside alcove to simulate backtracking / hesitation.
            for (int step = 0; step < 90; step++)
            {
                InputFrame input = InputFrame.CreateEmpty(engine.GetWorld().Tick);
                input.MoveX = -1f;
                log.Add(input);
                engine.Tick(GameConstants.FixedDt, _ => input);
            }

            // Recover cleanly by heading back right to exit G(44,11).
            RunRightUntilCleared(engine, log, 1200);

            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, "Mistake drop-through and backtrack must recover cleanly to exit.");
            Assert.AreEqual(0, end.DeathCount);

            TestContext.Out.WriteLine(string.Format(
                "[MistakeRecovery] Cleared ticks={0}, elapsed={1:F2}s, deaths={2}",
                end.Tick, end.ElapsedSec, end.DeathCount));
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("prologue-home");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> inputs = new List<InputFrame>();

            // Record an authentic mixed sequence: climb, jump, drop-through, dash, run.
            for (int t = 0; t < 360; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                f.MoveX = t < 240 ? 1f : (t < 300 ? -1f : 1f);
                if (t == 30 || t == 85 || t == 145 || t == 200) f.JumpPressed = true;
                if ((t >= 30 && t < 55) || (t >= 85 && t < 110) || (t >= 145 && t < 170)) f.JumpHeld = true;
                if (t == 120 || t == 260) f.DashPressed = true;
                if (t == 225) { f.MoveY = 1f; f.JumpPressed = true; }
                inputs.Add(f);
                engine.Tick(GameConstants.FixedDt, _ => f);
            }

            ReplayData replay = new ReplayData
            {
                LevelId = level.Id,
                Seed = GameConstants.DefaultSeed,
                Ticks = inputs.Count,
                Inputs = inputs,
                FinalHash = engine.GetWorld().ComputeWorldHash(),
                Truncated = false,
            };

            DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(level, replay, DeterminismSource.Recorded);
            Assert.IsTrue(report.Passed, report.Error);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(true, report.MatchesRecording);

            TestContext.Out.WriteLine(string.Format(
                "[Determinism] Hash={0:X8}, ticks={1}, p99={2:F3}ms",
                report.Hashes.Hz60, report.TicksVerified, report.StepP99Ms));
        }
    }
}
