using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_roofsTests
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

        private static float FootY(PlayerView p)
        {
            return (p.Y + p.H) / Tile;
        }

        private static void Step(GameEngine engine, InputFrame input, List<InputFrame> log, List<GameEvent> allEvents)
        {
            log.Add(input);
            EngineTickResult res = engine.Tick(GameConstants.FixedDt, _ => input);
            IReadOnlyList<GameEvent> ev = res.Events;
            if (allEvents != null && ev != null)
            {
                for (int i = 0; i < ev.Count; i++)
                {
                    allEvents.Add(ev[i]);
                }
            }
        }

        private static void WaitTicks(GameEngine engine, List<InputFrame> log, List<GameEvent> events, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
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
                "MoveToX({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}, hp={5}",
                targetX, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive, end.Player.Hp));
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
            bool centerSteer = false,
            int dashAtTick = -1,
            float dashMoveX = 1f,
            float dashMoveY = 0f)
        {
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
                else
                {
                    if (dashAtTick >= 0 && i == dashAtTick)
                    {
                        input.DashPressed = true;
                        input.MoveX = dashMoveX;
                        input.MoveY = dashMoveY;
                    }
                    else if (centerSteer)
                    {
                        float targetCenter = (minTargetX + maxTargetX) * 0.5f;
                        if (Math.Abs(cx - targetCenter) > 0.25f)
                        {
                            input.MoveX = cx < targetCenter ? 1f : -1f;
                        }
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
                "{0} timed out at x={1:F2}, footY={2:F2}, grounded={3}, vy={4:F1}, alive={5}, hp={6}",
                label, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Vy, end.Player.Alive, end.Player.Hp));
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
                if (i > 4 && v.Player.Grounded && Math.Abs(FootY(v.Player) - targetFootRow) < 0.2f)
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
                "DropThroughOneWay({0:F1}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}",
                targetFootRow, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive));
        }

        private static void SlashRight(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            InputFrame f = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            f.MoveX = 1f;
            f.SlashPressed = true;
            Step(engine, f, log, events);
            WaitTicks(engine, log, events, 18);
        }

        private static void HopGutter(GameEngine engine, List<InputFrame> log, List<GameEvent> events, float takeoffX, float minX, float maxX, string label)
        {
            MoveToX(engine, log, events, takeoffX, 360, 0.25f);
            JumpAndLand(engine, log, events, 1f, minX, maxX, 12, 90, label);
        }

        private static void HopGutter2(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 57.4f, 360, 0.25f);
            // Jumping gutter2 (x=58..60) naturally flows onto R09(60..65) counter-slope or R12 floor.
            for (int i = 0; i < 90; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = CenterX(p);
                float fy = FootY(p);
                if (i > 4 && p.Grounded && cx >= 61.2f && cx <= 66.0f && (Math.Abs(fy - 9f) < 0.15f || Math.Abs(fy - 12f) < 0.15f))
                {
                    if (Math.Abs(fy - 9f) < 0.15f)
                    {
                        MoveToX(engine, log, events, 64.5f, 150, 0.3f);
                        DropThroughOneWay(engine, log, events, 90, 12f);
                    }
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                if (i == 0) { input.JumpPressed = true; input.JumpHeld = true; }
                else { input.JumpHeld = p.Vy < 0f; }
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format("HopGutter2 timed out at x={0:F2}, footY={1:F2}, grounded={2}", CenterX(end.Player), FootY(end.Player), end.Player.Grounded));
        }

        private static bool ClimbEastChimneyToGoal(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 80.5f, 360, 0.35f);
            JumpAndLand(engine, log, events, 1f, 81.2f, 85.8f, 10, 90, "Chimney->R10");
            MoveToX(engine, log, events, 84.8f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 84.2f, 88.8f, 8, 90, "R10->R08");
            MoveToX(engine, log, events, 87.8f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 89.2f, 94.5f, 6, 90, "R08->LaunchDeckR06");

            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return true;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 96.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }
            return engine.GetWorldView().Cleared;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("roofs");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("roofs");
            LevelData b = MapLibrary.Build("roofs");

            // Independent instances
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Enemies, b.Enemies);
            Assert.AreNotSame(a.Hints, b.Hints);

            // LevelValidator strict validation
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract: MUST stay 100x22 for EastRingTests
            Assert.AreEqual("roofs", a.Id);
            Assert.AreEqual(100, a.Width);
            Assert.AreEqual(22, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(96, a.Goal.Tx);
            Assert.AreEqual(5, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 96, 5));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 96, 6));

            // Entry material continuity: zero spikes in the first landing stretch (x=1..14)
            for (int tx = 1; tx <= 14; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11), "First landings must be spike-free.");
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12));
            }

            // Story visual anchor Xiaozhou(31,6) from GameBootstrap.EastRing.cs
            Assert.AreEqual(TileType.OneWay, TileAt(a, 31, 6), "Xiaozhou(31,6) perch must stay supported.");
            Assert.AreEqual(TileType.Empty, TileAt(a, 31, 5));
            Assert.AreEqual(TileType.Empty, TileAt(a, 31, 4));

            // Checkpoints, Enemies, Crystals
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest44" && c.Tx == 44 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest72" && c.Tx == 72 && c.Ty == 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 44, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 72, 12));

            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "vanguard" && e.Kind == EnemyKind.Shield && e.Tx == 51 && e.Ty == 11));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "watch" && e.Kind == EnemyKind.Turret && e.Tx == 79 && e.Ty == 6));
            Assert.AreEqual(TileType.Empty, TileAt(a, 79, 6), "Turret watch(79,6) cell must be open.");

            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "lift14"));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "lift34"));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "lift54"));

            // Copper vault synchronized with MapLibrary.Copper(1) and sealed on all non-slash sides
            GridPos copper = MapLibrary.Copper(1);
            Assert.AreEqual(72, copper.Tx);
            Assert.AreEqual(3, copper.Ty);
            Assert.AreEqual(copper.Tx, ChapterRun.CacheAnchor(1).Tx);
            Assert.AreEqual(copper.Ty, ChapterRun.CacheAnchor(1).Ty);
            for (int tx = 68; tx <= 79; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 2), "Rain-shed ceiling must seal Copper vault top.");
            }
            for (int tx = 72; tx <= 79; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 5), "Rain-shed floor must be solid to prevent jump-through cheese.");
            }
            Assert.AreEqual(TileType.Solid, TileAt(a, 79, 3), "Back wall must seal Copper vault right.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 79, 4), "Back wall must seal Copper vault right.");

            // Two-lane anti-lock sightlines
            RaycastHit watchToUpper = Physics2D.RaycastWorld(a, null, 79.5f * Tile, 6.5f * Tile, 68.0f * Tile, 6.5f * Tile);
            Assert.IsFalse(watchToUpper.Hit, "Turret watch(79,6) must have clear fire sweeping the upper lane.");

            RaycastHit watchToRest72 = Physics2D.RaycastWorld(a, null, 79.5f * Tile, 6.5f * Tile, 72.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(watchToRest72.Hit, "Masonry bracket (78..80,7) must shelter rest72 and low lane from turret fire.");

            RaycastHit watchToPorch = Physics2D.RaycastWorld(a, null, 79.5f * Tile, 6.5f * Tile, 70.5f * Tile, 4.5f * Tile);
            Assert.IsTrue(watchToPorch.Hit, "Solid canopy floor must shelter player slashing Copper(72,3) from below-eave turret.");

            RaycastHit valleySightline = Physics2D.RaycastWorld(a, null, 29.5f * Tile, 11.5f * Tile, 29.5f * Tile, 17.5f * Tile);
            Assert.IsFalse(valleySightline.Hit, "Valley grating must show clear sightline down to the launch terrace.");
        }

        [Test]
        public void AntiCheeseCannotBypassCopperSealFromBelowOrBehind()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Reach R12 directly beneath the memory relic (x=74.5) via low road
            HopGutter(engine, log, events, 15.4f, 19.2f, 22.8f, "HopGutter1");
            MoveToX(engine, log, events, 47.0f, 540, 0.3f);
            JumpAndLand(engine, log, events, 1f, 52.5f, 56.5f, 12, 90, "VaultVanguard", true, false, 16, 1f, 0f);
            HopGutter2(engine, log, events);
            MoveToX(engine, log, events, 74.5f, 360, 0.35f);
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                if (v.Player.Grounded) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (v.Player.Vy < 0f) { f.JumpHeld = true; }
                Step(engine, f, log, events);
                Assert.IsFalse(v.CacheOpen, "Jumping below the solid canopy floor must not open Copper seal.");
                Assert.IsFalse(v.MemoryTaken, "Jumping below the solid canopy floor must not steal the relic.");
            }

            // Reach high beam R04(82..87) from launch deck R06(89..97) and try dashing west into vault back wall
            bool clearedReached = false;
            MoveToX(engine, log, events, 80.5f, 360, 0.35f);
            JumpAndLand(engine, log, events, 1f, 81.2f, 85.8f, 10, 90, "East->R10");
            MoveToX(engine, log, events, 84.8f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 84.2f, 88.8f, 8, 90, "R10->R08");
            MoveToX(engine, log, events, 87.8f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 89.2f, 93.0f, 6, 90, "R08->R06");
            MoveToX(engine, log, events, 89.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, -1f, 82.2f, 87.8f, 4, 90, "R06->HighBeamR04");

            for (int i = 0; i < 150; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = -1f;
                if (i == 10) { f.DashPressed = true; }
                if (i == 40) { f.SlashPressed = true; }
                Step(engine, f, log, events);
                if (v.Cleared) clearedReached = true;
                Assert.IsFalse(v.MemoryTaken, "Back wall x=79 must prevent claiming Copper relic from the east high beam.");
            }
            Assert.IsFalse(clearedReached);
        }

        [Test]
        public void MainlineLowRoadSkipValleyAndCopperClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Jump first gutter spike (x=16..18)
            HopGutter(engine, log, events, 15.4f, 19.2f, 22.8f, "HopGutter1");

            // Run across valley grating (x=23..38) to checkpoint rest44(44,11)
            MoveToX(engine, log, events, 44.5f, 480, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must activate.");

            // Pass vanguard(51,11) on low road by leaping cleanly over shield + corner
            MoveToX(engine, log, events, 47.0f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 52.5f, 56.5f, 12, 90, "VaultVanguard", true, false, 16, 1f, 0f);

            // Hop second gutter spike (x=58..60) -> reach rest72(72,11)
            HopGutter2(engine, log, events);
            MoveToX(engine, log, events, 72.5f, 300, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated, "Checkpoint rest72 must activate.");

            // Climb east chimney flank to launch deck and exit G(96,5)
            bool cleared = ClimbEastChimneyToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline-LowRoad] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4} memTaken={5} rank={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.MemoryTaken, end.Rank));

            Assert.IsTrue(cleared, string.Format("Mainline failed at x={0:F2}, footY={1:F2}", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(end.MemoryTaken);
        }

        [Test]
        public void ValleyDropThroughAndReverseChimneyClimbToXiaozhou()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Reach west side of valley grating
            HopGutter(engine, log, events, 15.4f, 19.2f, 22.8f, "HopGutter1");
            MoveToX(engine, log, events, 25.0f, 240, 0.3f);

            // Drop down through asymmetrical pitched valley to launch terrace R18(29..33)
            DropThroughOneWay(engine, log, events, 90, 14f);
            MoveToX(engine, log, events, 27.0f, 120, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 16f);
            MoveToX(engine, log, events, 29.8f, 120, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 18f);

            Assert.AreEqual(18f, FootY(engine.GetWorldView().Player), 0.2f);
            Assert.IsTrue(engine.GetWorldView().Player.Alive);

            // Reverse-climb east chimney flue: R18 -> R16 -> R14 -> R12 -> R10 -> R08 -> R06 (Xiaozhou)
            MoveToX(engine, log, events, 32.8f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 35.1f, 38.8f, 16, 90, "ValleyR18->R16");
            JumpAndLand(engine, log, events, 0f, 34.2f, 38.8f, 14, 90, "ValleyR16->R14", true, true);
            JumpAndLand(engine, log, events, 0f, 34.2f, 38.8f, 12, 90, "ValleyR14->R12", true, true);
            JumpAndLand(engine, log, events, 0f, 35.2f, 40.8f, 10, 90, "ValleyR12->R10", true, true);
            JumpAndLand(engine, log, events, -1f, 32.2f, 36.8f, 8, 90, "R10->R08");
            JumpAndLand(engine, log, events, -1f, 28.5f, 35.5f, 6, 90, "R08->XiaozhouR06");

            WorldView view = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[ValleyReverseClimb] x={0:F2} footY={1:F2} hp={2} deaths={3}",
                CenterX(view.Player), FootY(view.Player), view.Player.Hp, view.DeathCount));

            Assert.AreEqual(6f, FootY(view.Player), 0.2f);
            Assert.Less(Math.Abs(CenterX(view.Player) - 31f), 5f, "Must reach Xiaozhou dialogue proximity.");
            Assert.AreEqual(0, view.DeathCount);
        }

        [Test]
        public void UpperCounterSlopeAndCopperVaultGrantsRelicThenClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Climb entry upper road -> Xiaozhou -> High counter-slope R04 -> R07 (bypasses vanguard!)
            MoveToX(engine, log, events, 10.0f, 240, 0.3f);
            JumpAndLand(engine, log, events, 1f, 11.2f, 17.8f, 10, 90, "Entry->R10");
            MoveToX(engine, log, events, 16.8f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 20.2f, 25.8f, 8, 90, "R10->R08");
            MoveToX(engine, log, events, 24.8f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 28.2f, 35.8f, 6, 90, "R08->XiaozhouR06");
            MoveToX(engine, log, events, 34.5f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 36.2f, 42.8f, 4, 90, "R06->CounterSlopeTopR04");

            // Descend across R07(46..53) overhead of vanguard(51,11) -> R08(55..59) -> R09(60..65) -> R07(63..71)
            MoveToX(engine, log, events, 42.0f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 46.2f, 53.8f, 7, 110, "R04->R07OverVanguard", true);
            MoveToX(engine, log, events, 53.0f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 55.2f, 59.8f, 8, 90, "R07->R08", false);
            MoveToX(engine, log, events, 59.0f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 60.2f, 65.8f, 9, 90, "R08->R09", false);
            MoveToX(engine, log, events, 64.0f, 150, 0.3f);
            JumpAndLand(engine, log, events, 0f, 63.2f, 66.5f, 7, 90, "R09->R07CopperBase", true, true);

            // Hop from R07(63..66) up-right onto rain-shed porch R05(67..71 #)
            JumpAndLand(engine, log, events, 1f, 67.2f, 71.5f, 5, 90, "R07->CopperPorchR05");

            // Slash Copper(72,3) from left porch, then claim Memory Relic
            MoveToX(engine, log, events, 70.8f, 120, 0.25f);
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);

            SlashRight(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().CacheOpen, "Slashing Copper(72,3) must open the rain-shed vault.");

            MoveToX(engine, log, events, 74.6f, 150, 0.25f);
            Assert.IsTrue(engine.GetWorldView().MemoryTaken, "Entering opened rain-shed vault must grant the memory relic.");

            // Exit left off rain-shed porch, drop cleanly to rest72(72,11) safe low lane, climb east chimney to Goal
            MoveToX(engine, log, events, 66.2f, 240, 0.3f);
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && FootY(v.Player) >= 11.8f) break;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveY = 1f;
                f.JumpPressed = i % 15 == 0;
                f.JumpHeld = i % 15 == 0;
                Step(engine, f, log, events);
            }
            bool cleared = ClimbEastChimneyToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[UpperCopperRoute] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4} memTaken={5} rank={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.MemoryTaken, end.Rank));

            Assert.IsTrue(cleared);
            Assert.IsTrue(end.MemoryTaken);
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void DeliberateGutterFailureRespawnsAtRest72AndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Fast low road to rest72(72,11)
            HopGutter(engine, log, events, 15.4f, 19.2f, 22.8f, "HopGutter1");
            MoveToX(engine, log, events, 47.0f, 540, 0.3f);
            JumpAndLand(engine, log, events, 1f, 52.5f, 56.5f, 12, 90, "VaultVanguard", true, false, 16, 1f, 0f);
            HopGutter2(engine, log, events);
            MoveToX(engine, log, events, 72.5f, 300, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated, "Checkpoint rest72 must activate before failure.");

            // Deliberately walk into east gutter spikes (x=83..85) until real death
            bool died = false;
            for (int i = 0; i < 600; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount >= 1)
                {
                    died = true;
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                float cx = CenterX(v.Player);
                if (cx < 84.0f) f.MoveX = 1f;
                else if (cx > 84.5f) f.MoveX = -1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Walking into east gutter spikes(83..85,11) must cause a real death.");

            // Wait for respawn at rest72(72,11)
            WaitTicks(engine, log, events, 90);
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive);
            Assert.GreaterOrEqual(CenterX(respawned.Player), 70.5f);
            Assert.LessOrEqual(CenterX(respawned.Player), 73.5f);

            // Recover cleanly up east chimney to G(96,5)
            bool cleared = ClimbEastChimneyToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[FailureRecovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank));

            Assert.IsTrue(cleared);
            Assert.GreaterOrEqual(end.DeathCount, 1);
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("roofs");
            const int ticks = 480;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 180) f.MoveX = 1f;
                else if (t < 270) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 80 || t == 190 || t == 320) f.JumpPressed = true;
                if ((t >= 80 && t < 105) || (t >= 190 && t < 215) || (t >= 320 && t < 345)) f.JumpHeld = true;
                if (t == 140) f.SlashPressed = true;
                if (t == 210 || t == 360) f.DashPressed = true;
                if (t == 240) f.EchoPressed = true;
                if (t == 300) f.CancelEcho = true;
                inputs.Add(f);
            }

            ReplayData replay = new ReplayData
            {
                LevelId = level.Id,
                Seed = GameConstants.DefaultSeed,
                Ticks = inputs.Count,
                Inputs = inputs,
                FinalHash = 0u,
                Truncated = false,
            };

            DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(level, replay, DeterminismSource.Showcase);
            TestContext.Out.WriteLine(string.Format(
                "[Determinism] passed={0} hash={1} p99={2:F3}ms ticks={3}",
                report.Passed, report.Hashes.Hz60, report.StepP99Ms, report.TicksVerified));

            Assert.IsTrue(report.Passed);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(ticks, report.TicksVerified);
        }
    }
}
