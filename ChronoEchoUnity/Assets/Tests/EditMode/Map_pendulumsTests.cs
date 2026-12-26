using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_pendulumsTests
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
                "{0} timed out at x={1:F2}, footY={2:F2}, grounded={3}, vy={4:F1}, alive={5}",
                label, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Vy, end.Player.Alive));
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
                if (i > 4 && v.Player.Grounded && Math.Abs(FootY(v.Player) - targetFootRow) < 0.25f)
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

        private static void SlashRight(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            InputFrame f = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            f.MoveX = 1f;
            f.SlashPressed = true;
            Step(engine, f, log, events);
            WaitTicks(engine, log, events, 18);
        }

        private static void WalkAcrossGroundToPlates(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 17.3f, 480, 0.25f);
            JumpAndLand(engine, log, events, 1f, 21.5f, 26.5f, 12, 90, "HopSpikes1");
            MoveToX(engine, log, events, 30.2f, 300, 0.25f);
            JumpAndLand(engine, log, events, 1f, 34.5f, 39.5f, 12, 90, "HopSpikes2");
        }

        private static void SolveTwinGatesWithTwoEchoes(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            out bool bothGatesOpen)
        {
            bothGatesOpen = false;

            // Echo #1 (will become Partner) holds valve0(40..42, 11)
            MoveToX(engine, log, events, 41.5f, 360, 0.35f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 300); // 2.5s record -> 5.0s total active window
            ToggleEcho(engine, log, events);

            // Walk across rest44(44,11) to valve1(45..47, 11)
            MoveToX(engine, log, events, 46.5f, 240, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must activate.");

            // Echo #2 shifts Echo #1 into Partner and holds valve1(45..47, 11)
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 150); // 1.25s record -> 3.75s total active window
            ToggleEcho(engine, log, events);

            // Run east to sill edge and wait until both gates are wide open
            MoveToX(engine, log, events, 49.8f, 180, 0.35f);
            for (int i = 0; i < 60; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Gates[0].OpenAmount > 0.9f && v.Gates[1].OpenAmount > 0.9f)
                {
                    bothGatesOpen = true;
                    break;
                }
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
            }
            Assert.IsTrue(bothGatesOpen, "Both seal0 and seal1 must open simultaneously under Partner + Echo.");

            // Hop over the 2-tile solid sill (51..52, 11) into safe Elder bay
            JumpAndLand(engine, log, events, 1f, 53.1f, 58.0f, 12, 90, "HopSills->ElderBay");
        }

        private static bool ClearPostGateToGoal(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 57.0f, 240, 0.35f);
            Assert.IsTrue(NearStoryAnchor(engine.GetWorldView().Player, 57f, 12f), "Elder(57,12) must be reachable.");

            // Hop small hazard at R11(62..63)
            MoveToX(engine, log, events, 60.5f, 240, 0.3f);
            JumpAndLand(engine, log, events, 1f, 64.5f, 71.0f, 12, 90, "HopBridgeGap->RightShaftTop");

            // Reach solid checkpoint pier rest72(72,11)
            MoveToX(engine, log, events, 73.5f, 240, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated, "Checkpoint rest72 must activate.");

            // Run straight east across exit deck to Goal(88,11)
            for (int i = 0; i < 420; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return true;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 88.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }
            return engine.GetWorldView().Cleared;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("pendulums");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        private static bool NearStoryAnchor(PlayerView p, float ax, float ay)
        {
            return Math.Abs((p.X + p.W * 0.5f) / Tile - ax) < 2.6f &&
                   Math.Abs((p.Y + p.H) / Tile - ay) < 3.5f;
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("pendulums");
            LevelData b = MapLibrary.Build("pendulums");

            // Independent instances
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Plates, b.Plates);
            Assert.AreNotSame(a.Gates, b.Gates);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Enemies, b.Enemies);
            Assert.AreNotSame(a.Hints, b.Hints);

            // LevelValidator strict validation (catches HeightTiles > 10, stray goals, unsafe spawns)
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract: MUST stay 92x22 for EastRingTests
            Assert.AreEqual("pendulums", a.Id);
            Assert.AreEqual(92, a.Width);
            Assert.AreEqual(22, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(88, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 88, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 88, 12));

            // Entry & Exit safety continuity (no early spikes near spawn, calm exit deck)
            for (int tx = 1; tx <= 12; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11), "First landing zone must be spike-free.");
            }
            for (int tx = 82; tx <= 89; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11), "Exit safe deck must be spike-free.");
            }

            // Story anchors unburied (Elder(57,12), Tube(75,20))
            Assert.AreNotEqual(TileType.Solid, TileAt(a, 57, 11), "Elder(57,12) standing space must be open.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 57, 12), "Elder(57,12) floor must be solid.");
            for (int tx = 54; tx <= 60; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11), "Elder interaction bay must be spike-free.");
            }
            Assert.AreNotEqual(TileType.Solid, TileAt(a, 75, 19), "Tube(75,20) standing space must be open.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 75, 20), "Tube(75,20) pit floor must be solid.");
            Assert.AreEqual(TileType.Empty, TileAt(a, 74, 19));
            Assert.AreEqual(TileType.Empty, TileAt(a, 76, 19));

            // Plates
            Assert.AreEqual(2, a.Plates.Count);
            Assert.IsTrue(a.Plates.Exists(p => p.Id == "valve0" && p.Tx == 40 && p.Ty == 11 && p.WidthTiles == 3));
            Assert.IsTrue(a.Plates.Exists(p => p.Id == "valve1" && p.Tx == 45 && p.Ty == 11 && p.WidthTiles == 3));
            for (int tx = 40; tx < 48; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12), "Both plates must sit on solid floor.");
            }

            // Gates (HeightTiles = 10 + solid ceiling & sill to eliminate gap cheese)
            Assert.AreEqual(2, a.Gates.Count);
            GateDef seal0 = a.Gates.Find(g => g.Id == "seal0");
            GateDef seal1 = a.Gates.Find(g => g.Id == "seal1");
            Assert.IsNotNull(seal0);
            Assert.IsNotNull(seal1);
            Assert.AreEqual(51, seal0.Tx);
            Assert.AreEqual(1, seal0.Ty);
            Assert.AreEqual(10, seal0.HeightTiles);
            Assert.AreEqual("valve0", seal0.PlateId);
            Assert.IsFalse(seal0.Inverted);
            Assert.AreEqual(52, seal1.Tx);
            Assert.AreEqual(1, seal1.Ty);
            Assert.AreEqual(10, seal1.HeightTiles);
            Assert.AreEqual("valve1", seal1.PlateId);
            Assert.IsFalse(seal1.Inverted);
            Assert.AreEqual(TileType.Solid, TileAt(a, 51, 0));
            Assert.AreEqual(TileType.Solid, TileAt(a, 52, 0));
            Assert.AreEqual(TileType.Solid, TileAt(a, 51, 11), "Solid sill under seal0 prevents bottom gap cheese.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 52, 11), "Solid sill under seal1 prevents bottom gap cheese.");

            // Checkpoints (rest72 sits on solid pier)
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest44" && c.Tx == 44 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest72" && c.Tx == 72 && c.Ty == 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 72, 12), "rest72 should rest on a solid stone pier.");

            // Enemies & Crystals contract
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "shaft-guard" && e.Kind == EnemyKind.Shield && e.Tx == 71 && e.Ty == 19 && e.PatrolRange == 1));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "shaft-watch" && e.Kind == EnemyKind.Turret && e.Tx == 80 && e.Ty == 17));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "lift57" && c.Tx == 65 && c.Ty == 6));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "lift75" && c.Tx == 83 && c.Ty == 6));

            // Copper vault synchronized with MapLibrary.Copper(3) and sealed on top, floor, and back
            GridPos copper = MapLibrary.Copper(3);
            Assert.AreEqual(30, copper.Tx);
            Assert.AreEqual(3, copper.Ty);
            Assert.AreEqual(copper.Tx, ChapterRun.CacheAnchor(3).Tx);
            Assert.AreEqual(copper.Ty, ChapterRun.CacheAnchor(3).Ty);
            for (int tx = 30; tx <= 36; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 2), "Copper vault ceiling must be solid.");
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 5), "Copper vault floor must be solid to prevent jump-from-below cheese.");
            }
            Assert.AreEqual(TileType.Solid, TileAt(a, 36, 3));
            Assert.AreEqual(TileType.Solid, TileAt(a, 36, 4));

            // Sightlines & Tactical Protection
            RaycastHit bridgeToPlate = Physics2D.RaycastWorld(a, null, 35.5f * Tile, 6.5f * Tile, 41.5f * Tile, 11.2f * Tile);
            Assert.IsFalse(bridgeToPlate.Hit, "Mid-section observation bridge must see valve0 cleanly.");

            RaycastHit bridgeToSeal = Physics2D.RaycastWorld(a, null, 35.5f * Tile, 6.5f * Tile, 51.0f * Tile, 6.0f * Tile);
            Assert.IsFalse(bridgeToSeal.Hit, "Mid-section observation bridge must see twin gates cleanly.");

            RaycastHit topToTube = Physics2D.RaycastWorld(a, null, 75.5f * Tile, 11.2f * Tile, 75.5f * Tile, 19.5f * Tile);
            Assert.IsFalse(topToTube.Hit, "Right-shaft center grate must provide clear sightline down to Tube(75,20).");

            RaycastHit turretToTube = Physics2D.RaycastWorld(a, null, 80.41f * Tile, 17.59f * Tile, 75.0f * Tile, 19.53f * Tile);
            Assert.IsTrue(turretToTube.Hit, "Baffle block (77,18) must shield Tube(75,20) from shaft-watch direct fire.");

            RaycastHit turretToRest72 = Physics2D.RaycastWorld(a, null, 80.41f * Tile, 17.59f * Tile, 72.5f * Tile, 11.53f * Tile);
            Assert.IsTrue(turretToRest72.Hit, "Solid pier (72,12) must block upward shaft-watch fire to rest72.");

            Assert.AreEqual(TileType.Solid, TileAt(a, 73, 19), "Curb (73,19) separates shaft-guard from Tube(75,20).");
        }

        [Test]
        public void AntiCheeseCannotBypassClosedTwinGatesWithoutBothEchoes()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            WalkAcrossGroundToPlates(engine, log, events);

            // 1. Closed twin gates block run, jump, and dash
            MoveToX(engine, log, events, 49.5f, 360, 0.35f);
            float maxX = 0f;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                maxX = Math.Max(maxX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 40 || i == 110 || i == 170) { f.JumpPressed = true; f.JumpHeld = true; }
                else if ((i > 40 && i < 65) || (i > 110 && i < 135) || (i > 170 && i < 195)) { f.JumpHeld = true; }
                if (i == 52 || i == 122) f.DashPressed = true;
                Step(engine, f, log, events);
            }
            Assert.Less(maxX, 51.0f, "Closed twin gates + sills must block run, jump, and dash.");

            // 2. Only ONE Echo holding valve0 -> racing off valve1 without Echo #2 must fail at seal1
            MoveToX(engine, log, events, 41.5f, 240, 0.35f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 300);
            ToggleEcho(engine, log, events);

            MoveToX(engine, log, events, 46.5f, 240, 0.35f);
            WaitTicks(engine, log, events, 35); // Wait until seal0 & seal1 are both open while player stands on valve1
            Assert.Greater(engine.GetWorldView().Gates[0].OpenAmount, 0.8f);
            Assert.Greater(engine.GetWorldView().Gates[1].OpenAmount, 0.8f);

            float maxSingleEchoX = 0f;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                maxSingleEchoX = Math.Max(maxSingleEchoX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 22) { f.JumpPressed = true; f.JumpHeld = true; }
                if (i >= 22 && i < 45) f.JumpHeld = true;
                if (i == 28) { f.DashPressed = true; f.MoveX = 1f; f.MoveY = 0f; }
                Step(engine, f, log, events);
            }
            Assert.Less(maxSingleEchoX, 52.0f, "A single Echo on valve0 must NOT allow racing past closing seal1.");
        }

        [Test]
        public void MainlineTwinEchoSkipOptionalClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            WalkAcrossGroundToPlates(engine, log, events);

            bool bothOpen;
            SolveTwinGatesWithTwoEchoes(engine, log, events, out bothOpen);
            bool cleared = ClearPostGateToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();

            TestContext.Out.WriteLine(string.Format(
                "[Mainline-SkipOptional] cleared={0} ticks={1} sec={2:F2}s deaths={3} bothOpen={4} memTaken={5} rank={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, bothOpen, end.MemoryTaken, end.Rank));

            Assert.IsTrue(bothOpen);
            Assert.IsTrue(cleared, string.Format("Mainline failed to clear (x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(end.MemoryTaken, "Skipping Copper vault must leave MemoryTaken=false.");
        }

        [Test]
        public void RightShaftDescentTubeProtectionAndEscapeToTop()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            WalkAcrossGroundToPlates(engine, log, events);
            bool bothOpen;
            SolveTwinGatesWithTwoEchoes(engine, log, events, out bothOpen);
            MoveToX(engine, log, events, 60.5f, 240, 0.3f);
            JumpAndLand(engine, log, events, 1f, 64.5f, 71.0f, 12, 90, "HopBridgeGap");
            MoveToX(engine, log, events, 75.2f, 240, 0.25f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated);

            // Drop straight down the open middle chute R12(74..76) onto Tube(75,20)
            DropThroughOneWay(engine, log, events, 120, 20f);
            WorldView atTube = engine.GetWorldView();
            Assert.IsTrue(NearStoryAnchor(atTube.Player, 75f, 20f), "Player must land inside Tube(75,20) interaction circle.");
            int hpAtLanding = atTube.Player.Hp;
            Assert.AreEqual(3, hpAtLanding, "Landing at Tube(75,20) must be completely unharmed.");

            // Wait 2.0s right at Tube(75,20): verify guard never crosses curb(73,19) and turret never snipes Tube
            // Wait 2.0s right at Tube(75,20): verify guard never enters Tube bay (x=74..77) and turret never snipes Tube
            float maxGuardX = 0f;
            for (int i = 0; i < 240; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
                WorldView v = engine.GetWorldView();
                foreach (EnemyView e in v.Enemies)
                {
                    if (e.Id == "shaft-guard")
                    {
                        float right = (e.X + e.W) / Tile;
                        if (right > maxGuardX) maxGuardX = right;
                    }
                }
            }
            WorldView afterWait = engine.GetWorldView();
            Assert.AreEqual(hpAtLanding, afterWait.Player.Hp, "Standing at Tube(75,20) for 2s must remain shielded from shaft-watch and shaft-guard.");
            Assert.Less(maxGuardX, 74.0f, "shaft-guard must never enter the Tube(75,20) pedestal bay (x=74..77).");

            // Escape Tube(75,20) east under baffle(77,18) into the east ladder bay, then climb R18 -> R16 -> R14 -> R12
            MoveToX(engine, log, events, 79.5f, 240, 0.35f);
            JumpAndLand(engine, log, events, 0f, 78.1f, 81.5f, 18, 90, "EastBay->R18", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 78.1f, 81.5f, 16, 90, "EastLadder->R16", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 78.1f, 81.5f, 14, 90, "EastLadder->R14", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 78.1f, 81.5f, 12, 120, "EastLadder->R12", true, -1, 1f, 0f, true);

            WorldView escaped = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[RightShaftTubeLoop] escaped=True x={0:F2} footY={1:F2} hp={2} maxGuardX={3:F2} deaths={4}",
                CenterX(escaped.Player), FootY(escaped.Player), escaped.Player.Hp, maxGuardX, escaped.DeathCount));
            Assert.AreEqual(12f, FootY(escaped.Player), 0.25f);
            Assert.IsTrue(escaped.Player.Alive);
            Assert.AreEqual(0, escaped.DeathCount);
        }

        [Test]
        public void WestShaftDropHasSafeLandingAndReactionMargin()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            WalkAcrossGroundToPlates(engine, log, events);
            bool bothOpen;
            SolveTwinGatesWithTwoEchoes(engine, log, events, out bothOpen);
            MoveToX(engine, log, events, 60.5f, 240, 0.3f);
            JumpAndLand(engine, log, events, 1f, 64.5f, 69.0f, 12, 90, "HopBridgeGap->WestGrate");
            MoveToX(engine, log, events, 66.8f, 180, 0.3f);

            DropThroughOneWay(engine, log, events, 90, 14f);
            DropThroughOneWay(engine, log, events, 90, 16f);
            DropThroughOneWay(engine, log, events, 90, 18f);
            DropThroughOneWay(engine, log, events, 90, 20f);

            WorldView landed = engine.GetWorldView();
            Assert.IsTrue(landed.Player.Alive);
            Assert.AreEqual(3, landed.Player.Hp, "West shaft drop must land unharmed with full reaction margin.");
            Assert.AreEqual(20f, FootY(landed.Player), 0.25f);
        }

        [Test]
        public void LeftWellCopperVaultOpensAndGrantsRelicThenClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Climb left pendulum well: R11 -> R09(13..18) -> R07(19..24) -> R05(24..29)
            MoveToX(engine, log, events, 11.5f, 240, 0.3f);
            JumpAndLand(engine, log, events, 1f, 13.3f, 18.5f, 9, 90, "Entry->LeftWellR09");
            MoveToX(engine, log, events, 17.5f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 19.3f, 24.5f, 7, 90, "R09->LeftWellR07");
            MoveToX(engine, log, events, 23.0f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 24.3f, 29.5f, 5, 90, "R07->CopperApproachR05");

            // Confirm Copper(30,3) blocks before slash
            MoveToX(engine, log, events, 29.0f, 180, 0.25f);
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);

            // Slash right to shatter Copper(30,3..4) and walk inside to collect relic
            SlashRight(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().CacheOpen, "Slashing Copper(30,3) must open the vault.");
            MoveToX(engine, log, events, 33.0f, 180, 0.3f);
            Assert.IsTrue(engine.GetWorldView().MemoryTaken, "Stepping into the opened vault must collect the memory relic.");

            // Retreat left and drop straight back onto safe main deck (x=25..28, R12)
            MoveToX(engine, log, events, 26.5f, 180, 0.3f);
            DropThroughOneWay(engine, log, events, 120, 12f);
            Assert.AreEqual(3, engine.GetWorldView().Player.Hp);

            // Hop spike trough at 31..33, solve twin gates with dual echoes, clear room
            MoveToX(engine, log, events, 29.8f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 34.5f, 39.5f, 12, 90, "HopSpikes2AfterCopper");
            bool bothOpen;
            SolveTwinGatesWithTwoEchoes(engine, log, events, out bothOpen);
            bool cleared = ClearPostGateToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();

            TestContext.Out.WriteLine(string.Format(
                "[CopperRoute] cleared={0} ticks={1} sec={2:F2}s deaths={3} memTaken={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.MemoryTaken, end.Rank));

            Assert.IsTrue(cleared);
            Assert.IsTrue(end.MemoryTaken);
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void DeliberateSpikeFailureRespawnsAtCheckpointAndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            WalkAcrossGroundToPlates(engine, log, events);
            bool bothOpen;
            SolveTwinGatesWithTwoEchoes(engine, log, events, out bothOpen);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must be active before failure.");

            // Deliberately walk into bridge gap spikes at R11(62..63) until death
            bool died = false;
            for (int i = 0; i < 720; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount >= 1)
                {
                    died = true;
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                float cx = CenterX(v.Player);
                if (cx < 62.6f) f.MoveX = 1f;
                else if (cx > 63.2f) f.MoveX = -1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Walking into bridge gap spikes(62..63,11) must cause a real death.");

            // Wait for respawn at checkpoint rest44(44,11)
            WaitTicks(engine, log, events, 90);
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive);
            Assert.GreaterOrEqual(CenterX(respawned.Player), 43.0f);
            Assert.LessOrEqual(CenterX(respawned.Player), 45.5f);

            // Recover cleanly: re-record BOTH echoes, cross twin gates, reach Goal(88,11)
            SolveTwinGatesWithTwoEchoes(engine, log, events, out bothOpen);
            bool cleared = ClearPostGateToGoal(engine, log, events);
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
            LevelData level = MapLibrary.Build("pendulums");
            const int ticks = 540;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 180) f.MoveX = 1f;
                else if (t < 270) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 60 || t == 190 || t == 320 || t == 450) f.JumpPressed = true;
                if ((t >= 60 && t < 85) || (t >= 190 && t < 215) || (t >= 320 && t < 345) || (t >= 450 && t < 475)) f.JumpHeld = true;
                if (t == 140) f.SlashPressed = true;
                if (t == 210 || t == 360) f.DashPressed = true;
                if (t == 240 || t == 310 || t == 400) f.EchoPressed = true;
                if (t == 480) f.CancelEcho = true;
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
