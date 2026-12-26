using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_sluice_runTests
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
                "{0} timed out at x={1:F2}, footY={2:F2}, grounded={3}, vy={4:F1}, deaths={5}",
                label, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Vy, end.DeathCount));
        }

        private static bool RunThroughGateToX(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            string gateId,
            float targetX,
            int maxTicks,
            out bool sawGateOpen)
        {
            sawGateOpen = false;
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                for (int g = 0; g < v.Gates.Count; g++)
                {
                    if (v.Gates[g].Id == gateId && v.Gates[g].OpenAmount > 0.9f)
                    {
                        sawGateOpen = true;
                    }
                }
                if (CenterX(v.Player) >= targetX && v.Player.Grounded)
                {
                    return true;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            return false;
        }

        private static void CrossSegment1(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            int holdTicks,
            bool grabCell25,
            out bool sawLock14Open)
        {
            // Move to key7(7..9,11) and record HOLD Echo
            MoveToX(engine, log, events, 8.5f, 180, 0.3f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, holdTicks);
            ToggleEcho(engine, log, events);

            // Hop up onto weir pier (11..13, 9..11; top surface R09)
            MoveToX(engine, log, events, 10.35f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 11.2f, 13.8f, 9, 90, "Seg1->WeirPier");

            // Sprint through open lock14(14,1..10) across threshold (14,9)= to landing deck (15..18,9)=
            bool crossed = RunThroughGateToX(engine, log, events, "lock14", 17.8f, 240, out sawLock14Open);
            Assert.IsTrue(crossed, string.Format("Failed to cross lock14 (x={0:F2}, y={1:F2}).",
                CenterX(engine.GetWorldView().Player), FootY(engine.GetWorldView().Player)));

            if (grabCell25)
            {
                // Jump across spikes (19..21,11) onto optional high grate (22..25,9)= and collect cell25(25,8)
                JumpAndLand(engine, log, events, 1f, 22.2f, 25.6f, 9, 100, "Seg1->Cell25Grate");
                MoveToX(engine, log, events, 25.5f, 120, 0.25f);
                // Drop off east edge to safe27(27,11)
                MoveToX(engine, log, events, 27.5f, 180, 0.35f);
            }
            else
            {
                // Main route (no optional crystal): drop onto safe takeoff preview (16.2,11), run up and jump over spikes (19..21,11)
                MoveToX(engine, log, events, 16.2f, 90, 0.25f);
                for (int i = 0; i < 90; i++)
                {
                    WorldView v = engine.GetWorldView();
                    if (i > 4 && v.Player.Grounded && Math.Abs(FootY(v.Player) - 12f) < 0.15f) break;
                    InputFrame f = InputFrame.CreateEmpty(v.Tick);
                    if (i < 4) { f.MoveY = 1f; f.JumpPressed = i == 0; f.JumpHeld = i == 0; }
                    Step(engine, f, log, events);
                }
                // Run forward across preview runway to takeoff edge x=18.3 before jumping
                for (int i = 0; i < 60; i++)
                {
                    WorldView v = engine.GetWorldView();
                    if (CenterX(v.Player) >= 18.2f) break;
                    InputFrame f = InputFrame.CreateEmpty(v.Tick);
                    f.MoveX = 1f;
                    Step(engine, f, log, events);
                }
                // Low fast jump + horizontal dash underneath optional cell25 grate -> lands cleanly on ground past spikes!
                JumpAndLand(engine, log, events, 1f, 22.2f, 26.8f, 12, 120, "Seg1->PastSpikes", true, 12, 1f, 0f);
                MoveToX(engine, log, events, 27.5f, 150, 0.3f);
            }
        }

        private static void CrossSegment2(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            bool useDelayedStart,
            bool grabCell50,
            out bool sawLock40Open)
        {
            if (useDelayedStart)
            {
                // Delayed-start echo: start recording at safe27(27.5), run onto key30(30..32,11), stop ON plate!
                MoveToX(engine, log, events, 27.5f, 120, 0.3f);
                ToggleEcho(engine, log, events);
                MoveToX(engine, log, events, 31.5f, 150, 0.3f);
                WaitTicks(engine, log, events, 120);
                ToggleEcho(engine, log, events);
            }
            else
            {
                MoveToX(engine, log, events, 31.5f, 150, 0.3f);
                ToggleEcho(engine, log, events);
                WaitTicks(engine, log, events, 180);
                ToggleEcho(engine, log, events);
            }

            // Cross staggered grate (34..36,9)= over spikes (34..37,11) -> solid pier (38..39,10..11) or straight through open lock40
            MoveToX(engine, log, events, 33.1f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 34.2f, 36.6f, 9, 90, "Seg2->MidGrate");
            JumpAndLand(engine, log, events, 1f, 37.9f, 43.8f, 10, 90, "Seg2->Pier38OrLock40");

            // Sprint through open lock40(40,1..10) across threshold (40,10)= to landing deck (41..44,10)=
            bool crossed = RunThroughGateToX(engine, log, events, "lock40", 43.8f, 240, out sawLock40Open);
            Assert.IsTrue(crossed, string.Format("Failed to cross lock40 (x={0:F2}, y={1:F2}).",
                CenterX(engine.GetWorldView().Player), FootY(engine.GetWorldView().Player)));

            if (grabCell50)
            {
                // Jump across spikes (45..48,11) onto optional grate (47..52,9)= and collect cell50(50,8)
                JumpAndLand(engine, log, events, 1f, 47.2f, 51.5f, 9, 100, "Seg2->Cell50Grate");
                MoveToX(engine, log, events, 51.8f, 150, 0.3f);
                MoveToX(engine, log, events, 55.5f, 180, 0.35f);
            }
            else
            {
                // Main route (no optional crystal): drop onto safe takeoff preview (41.8,11), run up and jump over spikes (45..48,11)
                MoveToX(engine, log, events, 41.8f, 90, 0.25f);
                for (int i = 0; i < 90; i++)
                {
                    WorldView v = engine.GetWorldView();
                    if (i > 4 && v.Player.Grounded && Math.Abs(FootY(v.Player) - 12f) < 0.15f) break;
                    InputFrame f = InputFrame.CreateEmpty(v.Tick);
                    if (i < 4) { f.MoveY = 1f; f.JumpPressed = i == 0; f.JumpHeld = i == 0; }
                    Step(engine, f, log, events);
                }
                for (int i = 0; i < 40; i++)
                {
                    WorldView v = engine.GetWorldView();
                    if (CenterX(v.Player) >= 44.3f) break;
                    InputFrame f = InputFrame.CreateEmpty(v.Tick);
                    f.MoveX = 1f;
                    Step(engine, f, log, events);
                }
                // Low fast jump + apex horizontal dash underneath optional cell50 grate -> clears all 4 spikes cleanly!
                JumpAndLand(engine, log, events, 1f, 49.2f, 54.5f, 12, 120, "Seg2->PastSpikes", true, 22, 1f, 0f);
                MoveToX(engine, log, events, 55.5f, 150, 0.3f);
            }
        }

        private static bool CrossSegment3ToGoal(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            int holdTicks,
            out bool sawLock70Open)
        {
            // Record Echo on key58(58..60,11)
            MoveToX(engine, log, events, 59.5f, 150, 0.3f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, holdTicks);
            ToggleEcho(engine, log, events);

            // Climb staggered launch grate (61..63,9)= -> upper viaduct (65..67,7)= -> drop onto landing continuation (68..69,10)=
            MoveToX(engine, log, events, 60.4f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 61.2f, 63.6f, 9, 90, "Seg3->LaunchGrate");
            JumpAndLand(engine, log, events, 1f, 65.1f, 67.6f, 7, 90, "Seg3->Viaduct", true, -1, 1f, 0f, true);

            // Landing continuation: drop straight through open lock70(70,1..10) onto (71..73,10)=
            sawLock70Open = false;
            bool landedPostGate = false;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                for (int g = 0; g < v.Gates.Count; g++)
                {
                    if (v.Gates[g].Id == "lock70" && v.Gates[g].OpenAmount > 0.9f)
                    {
                        sawLock70Open = true;
                    }
                }
                if (CenterX(v.Player) >= 72.8f && v.Player.Grounded && Math.Abs(FootY(v.Player) - 10f) < 0.2f)
                {
                    landedPostGate = true;
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(landedPostGate, string.Format("Failed landing continuation through lock70 (x={0:F2}, y={1:F2}).",
                CenterX(engine.GetWorldView().Player), FootY(engine.GetWorldView().Player)));

            // Final sprint jump across spikes (74..77,11) onto goal terrace (78..84,12) -> G(82,11)
            JumpAndLand(engine, log, events, 1f, 78.2f, 84.0f, 12, 120, "Seg3->GoalTerrace");
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return true;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 82.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }
            return engine.GetWorldView().Cleared;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("sluice-run");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("sluice-run");
            LevelData b = MapLibrary.Build("sluice-run");

            // Fresh independent instances
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Plates, b.Plates);
            Assert.AreNotSame(a.Gates, b.Gates);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Hints, b.Hints);

            // LevelValidator strict validation (catches HeightTiles > 10, stray goals, unsafe spawns)
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract
            Assert.AreEqual("sluice-run", a.Id);
            Assert.AreEqual(86, a.Width);
            Assert.AreEqual(14, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(82, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 82, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 82, 12));
            Assert.AreEqual(0, a.Enemies.Count);
            Assert.IsNull(a.Boss);

            // Verify ChapterRun.TrialReady contract for sluice-run (index 0)
            Assert.IsTrue(ChapterRun.TrialReady(0, 0, 0, 0));
            Assert.AreEqual(0, Array.IndexOf(ChapterRun.Trials, "sluice-run"));

            // Plates
            Assert.AreEqual(3, a.Plates.Count);
            Assert.IsTrue(a.Plates.Exists(p => p.Id == "key7" && p.Tx == 7 && p.Ty == 11 && p.WidthTiles == 3));
            Assert.IsTrue(a.Plates.Exists(p => p.Id == "key30" && p.Tx == 30 && p.Ty == 11 && p.WidthTiles == 3));
            Assert.IsTrue(a.Plates.Exists(p => p.Id == "key58" && p.Tx == 58 && p.Ty == 11 && p.WidthTiles == 3));

            // Gates (all HeightTiles == 10, solid ceiling R00, solid sill R11)
            Assert.AreEqual(3, a.Gates.Count);
            Assert.IsTrue(a.Gates.Exists(g => g.Id == "lock14" && g.Tx == 14 && g.Ty == 1 && g.HeightTiles == 10 && g.PlateId == "key7" && !g.Inverted));
            Assert.IsTrue(a.Gates.Exists(g => g.Id == "lock40" && g.Tx == 40 && g.Ty == 1 && g.HeightTiles == 10 && g.PlateId == "key30" && !g.Inverted));
            Assert.IsTrue(a.Gates.Exists(g => g.Id == "lock70" && g.Tx == 70 && g.Ty == 1 && g.HeightTiles == 10 && g.PlateId == "key58" && !g.Inverted));
            foreach (int gx in new[] { 14, 40, 70 })
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, gx, 0), "Gate ceiling must be solid at x=" + gx);
                Assert.AreEqual(TileType.Solid, TileAt(a, gx, 11), "Solid sill under gate prevents gap cheese at x=" + gx);
            }

            // Checkpoints
            Assert.AreEqual(2, a.Checkpoints.Count);
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "safe27" && c.Tx == 27 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "safe55" && c.Tx == 55 && c.Ty == 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 27, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 55, 12));

            // Optional crystals
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "cell25" && c.Tx == 25 && c.Ty == 8));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "cell50" && c.Tx == 50 && c.Ty == 8));

            // Spike takeoff previews: no spike directly adjacent to spawn, plates, or checkpoints
            Assert.AreEqual(TileType.Empty, TileAt(a, 6, 11));
            Assert.AreEqual(TileType.Empty, TileAt(a, 10, 11));
            Assert.AreEqual(TileType.Empty, TileAt(a, 26, 11));
            Assert.AreEqual(TileType.Empty, TileAt(a, 29, 11));
            Assert.AreEqual(TileType.Empty, TileAt(a, 33, 11));
            Assert.AreEqual(TileType.Empty, TileAt(a, 54, 11));
            Assert.AreEqual(TileType.Empty, TileAt(a, 57, 11));
            Assert.AreEqual(TileType.Empty, TileAt(a, 61, 11));
            Assert.AreEqual(TileType.Empty, TileAt(a, 78, 11));

            // Sightline rays from each plate to its corresponding gate (solids only)
            Assert.IsFalse(Physics2D.RaycastWorld(a, null, 8.5f * Tile, 11.2f * Tile, 14.0f * Tile, 5.0f * Tile).Hit,
                "key7 must have unobstructed sightline to lock14.");
            Assert.IsFalse(Physics2D.RaycastWorld(a, null, 31.5f * Tile, 11.2f * Tile, 40.0f * Tile, 5.0f * Tile).Hit,
                "key30 must have unobstructed sightline to lock40.");
            Assert.IsFalse(Physics2D.RaycastWorld(a, null, 59.5f * Tile, 11.2f * Tile, 70.0f * Tile, 5.0f * Tile).Hit,
                "key58 must have unobstructed sightline to lock70.");
        }

        [Test]
        public void AntiCheeseCannotBypassClosedGateWithoutEcho()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Climb weir pier (11..13, 9) and try running, jumping, and dashing straight through closed lock14
            MoveToX(engine, log, events, 10.35f, 180, 0.25f);
            JumpAndLand(engine, log, events, 1f, 11.2f, 13.5f, 9, 90, "AntiCheese->Weir");
            float maxDeckX = 0f;
            for (int i = 0; i < 200; i++)
            {
                WorldView v = engine.GetWorldView();
                maxDeckX = Math.Max(maxDeckX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 60 || i == 120) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (i > 60 && i < 85) f.JumpHeld = true;
                if (i == 75) f.DashPressed = true;
                Step(engine, f, log, events);
            }
            Assert.Less(maxDeckX, 14.0f, "Closed lock14 must completely block running, jumping, and dashing.");

            // 2. Step on key7 WITHOUT Echo and immediately jump + right-dash to try racing the closing gate
            MoveToX(engine, log, events, 9.4f, 180, 0.25f);
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 8) { f.JumpPressed = true; f.JumpHeld = true; }
                if (i >= 8 && i < 32) f.JumpHeld = true;
                if (i == 22) { f.DashPressed = true; f.MoveX = 1f; f.MoveY = 0f; }
                Step(engine, f, log, events);
                Assert.Less(CenterX(v.Player), 14.0f, "Racing lock14 without an Echo must NOT bypass the gate.");
            }

            // 3. Test V cancel echo cleanly closes lock14 with no softlock
            MoveToX(engine, log, events, 8.5f, 180, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 20);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 10);
            Assert.IsTrue(engine.GetWorldView().Gates[0].Open, "Echo on key7 must open lock14.");
            MoveToX(engine, log, events, 5.5f, 120, 0.25f);
            InputFrame cancel = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            cancel.CancelEcho = true;
            Step(engine, cancel, log, events);
            WaitTicks(engine, log, events, 45);
            Assert.IsFalse(engine.GetWorldView().Gates[0].Open, "V cancel must cleanly close lock14.");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);
        }

        [Test]
        public void MainlineThreeGateRouteClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            bool saw14, saw40, saw70;
            CrossSegment1(engine, log, events, 150, false, out saw14);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint safe27 must activate.");

            CrossSegment2(engine, log, events, true, false, out saw40);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated, "Checkpoint safe55 must activate.");

            bool cleared = CrossSegment3ToGoal(engine, log, events, 150, out saw70);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4} gates=({5},{6},{7})",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank, saw14, saw40, saw70));

            Assert.IsTrue(saw14 && saw40 && saw70, "All three sluice gates must open via Echo.");
            Assert.IsTrue(cleared, "Mainline must reach G(82,11).");
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(events.Exists(e => e.Type == GameEventType.CrystalPickup), "Mainline must be clearable without optional crystals.");
        }

        [Test]
        public void AlternateCrystalCollectionRouteClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            bool saw14, saw40, saw70;
            CrossSegment1(engine, log, events, 150, true, out saw14);
            CrossSegment2(engine, log, events, false, true, out saw40);
            bool cleared = CrossSegment3ToGoal(engine, log, events, 150, out saw70);

            bool got25 = events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "cell25");
            bool got50 = events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "cell50");

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[AlternateCrystals] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4} cell25={5} cell50={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank, got25, got50));

            Assert.IsTrue(cleared);
            Assert.IsTrue(got25, "Alternate route must pick up optional cell25.");
            Assert.IsTrue(got50, "Alternate route must pick up optional cell50.");
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void DeliberateSpikeFailureAndCheckpointRecoveryClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            bool saw14, saw40, saw70;
            // Clear segment 1 and activate safe27(27,11)
            CrossSegment1(engine, log, events, 150, false, out saw14);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "safe27 must be active before deliberate failure.");

            // Deliberate failure: walk right straight into Segment 2 spikes (34..37,11)
            int initialDeaths = engine.GetWorldView().DeathCount;
            bool died = false;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount > initialDeaths)
                {
                    died = true;
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Walking into Segment 2 spikes must trigger a death.");

            // Wait for respawn at safe27(27,11)
            WaitTicks(engine, log, events, 60);
            WorldView respawnView = engine.GetWorldView();
            Assert.IsTrue(respawnView.Player.Alive, "Player must respawn cleanly.");
            Assert.That(CenterX(respawnView.Player), Is.InRange(26.0f, 28.5f), "Must respawn at checkpoint safe27(27,11), only retrying Segment 2.");

            // Recover cleanly and finish segments 2 & 3
            CrossSegment2(engine, log, events, true, false, out saw40);
            bool cleared = CrossSegment3ToGoal(engine, log, events, 150, out saw70);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} respawnX={4:F2} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, CenterX(respawnView.Player), end.Rank));

            Assert.IsTrue(cleared);
            Assert.AreEqual(1, end.DeathCount, "Only the deliberate spike failure should count as a death.");
            Assert.IsTrue(saw14 && saw40 && saw70);
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("sluice-run");
            const int ticks = 420;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 160) f.MoveX = 1f;
                else if (t < 240) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 70 || t == 175 || t == 290) f.JumpPressed = true;
                if ((t >= 70 && t < 95) || (t >= 175 && t < 200) || (t >= 290 && t < 315)) f.JumpHeld = true;
                if (t == 185 || t == 320) f.DashPressed = true;
                if (t == 110 || t == 210) f.EchoPressed = true;
                if (t == 270) f.CancelEcho = true;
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
                "[Determinism] passed={0} hash=0x{1:X8} p99={2:F3}ms ticks={3}",
                report.Passed, report.Hashes.Hz60, report.StepP99Ms, report.TicksVerified));

            Assert.IsTrue(report.Passed);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(ticks, report.TicksVerified);
        }
    }
}
