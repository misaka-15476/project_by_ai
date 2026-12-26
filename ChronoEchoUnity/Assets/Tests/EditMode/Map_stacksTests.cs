using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_stacksTests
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
                    if (centerSteer)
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

        private static bool NearStoryAnchor(PlayerView p, float ax, float ay)
        {
            return Math.Abs((p.X + p.W * 0.5f) / Tile - ax) < 2.6f &&
                   Math.Abs((p.Y + p.H) / Tile - ay) < 3.5f;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("stacks");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        private static void CrossMidSpikesToPlateAndGate(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            out bool sawGateOpen)
        {
            // Hop pit at x=31..33
            MoveToX(engine, log, events, 29.8f, 600, 0.3f);
            JumpAndLand(engine, log, events, 1f, 34.2f, 39.0f, 12, 90, "HopPit1->ValveDeck");

            // Stand on valve0(40..42,11), record 2.0s Echo
            MoveToX(engine, log, events, 41.5f, 300, 0.35f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events);

            // Walk to gate and wait for full opening
            MoveToX(engine, log, events, 49.5f, 180, 0.35f);
            sawGateOpen = false;
            for (int i = 0; i < 60; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Gates[0].OpenAmount > 0.9f)
                {
                    sawGateOpen = true;
                    break;
                }
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
            }
            Assert.IsTrue(sawGateOpen, "seal0 must open while Echo holds valve0.");

            // Hop over solid sill(51,11) onto safe landing(52..54,12)
            JumpAndLand(engine, log, events, 1f, 52.0f, 54.6f, 12, 90, "HopSill->PostGateSafe");
        }

        private static void ReachRest72FromPostGate(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // Hop post-gate spike pit(55..56,11) onto solid lip(57) or west cellar grating(58..61)
            JumpAndLand(engine, log, events, 1f, 57.1f, 62.5f, 12, 90, "HopPit2->EastGrate");

            // Walk straight across reading grate(62..70) above scribe to rest72(72,11)
            MoveToX(engine, log, events, 72.5f, 360, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated, "Checkpoint rest72 must activate.");
        }

        private static bool RunToGoalFromEastHall(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            MoveToX(engine, log, events, 86.2f, 360, 0.3f);
            JumpAndLand(engine, log, events, 1f, 89.2f, 93.2f, 12, 90, "HopExitPit->Sanctuary");
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return true;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 94.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }
            return engine.GetWorldView().Cleared;
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("stacks");
            LevelData b = MapLibrary.Build("stacks");

            // Fresh independent instances
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Plates, b.Plates);
            Assert.AreNotSame(a.Gates, b.Gates);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Enemies, b.Enemies);
            Assert.AreNotSame(a.Hints, b.Hints);

            // Strict LevelValidator check
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract: MUST stay 98x20 for EastRingTests
            Assert.AreEqual("stacks", a.Id);
            Assert.AreEqual(98, a.Width);
            Assert.AreEqual(20, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(94, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 94, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 94, 12));

            // Entry safety (no spikes near Gu(6,12))
            for (int tx = 2; tx <= 15; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11), "Entry walkway and Gu zone must be spike-free.");
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12), "Entry walkway must have solid floor.");
            }
            Assert.AreNotEqual(TileType.Solid, TileAt(a, 6, 11), "Gu(6,12) standing space must be open.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 6, 12), "Gu(6,12) floor must be solid.");

            // Plate, Gate (HeightTiles <= 10 + solid sill), Checkpoints on solid floor
            Assert.AreEqual(1, a.Plates.Count);
            Assert.AreEqual("valve0", a.Plates[0].Id);
            Assert.AreEqual(40, a.Plates[0].Tx);
            Assert.AreEqual(11, a.Plates[0].Ty);
            Assert.AreEqual(3, a.Plates[0].WidthTiles);
            for (int tx = 40; tx < 43; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12), "Plate valve0 must rest on solid floor.");
            }

            Assert.AreEqual(1, a.Gates.Count);
            Assert.AreEqual("seal0", a.Gates[0].Id);
            Assert.AreEqual(51, a.Gates[0].Tx);
            Assert.AreEqual(1, a.Gates[0].Ty);
            Assert.AreEqual(10, a.Gates[0].HeightTiles, "Gate seal0 heightTiles must satisfy LevelValidator (<=10).");
            Assert.AreEqual("valve0", a.Gates[0].PlateId);
            Assert.IsFalse(a.Gates[0].Inverted);
            Assert.AreEqual(TileType.Solid, TileAt(a, 51, 0), "Ceiling above seal0 must be solid.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 51, 11), "Solid sill under seal0 prevents gap cheese.");

            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest44" && c.Tx == 44 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest72" && c.Tx == 72 && c.Ty == 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 44, 12), "rest44 must rest on solid floor.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 72, 12), "rest72 must rest on solid pier.");

            // Enemies contract
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "watch" && e.Kind == EnemyKind.Turret && e.Tx == 69 && e.Ty == 6));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "reader" && e.Kind == EnemyKind.Shield && e.Tx == 21 && e.Ty == 17));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "scribe" && e.Kind == EnemyKind.Shield && e.Tx == 66 && e.Ty == 17));

            // Copper vault synchronized with MapLibrary.Copper(2) and sealed on all non-slash sides
            GridPos copper = MapLibrary.Copper(2);
            Assert.AreEqual(87, copper.Tx);
            Assert.AreEqual(5, copper.Ty);
            Assert.AreEqual(copper.Tx, ChapterRun.CacheAnchor(2).Tx);
            Assert.AreEqual(copper.Ty, ChapterRun.CacheAnchor(2).Ty);
            for (int tx = 87; tx <= 94; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 4), "Vault ceiling must seal Copper chamber.");
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 7), "Vault floor must be solid so player cannot jump up from below.");
            }
            Assert.AreEqual(TileType.Solid, TileAt(a, 94, 5));
            Assert.AreEqual(TileType.Solid, TileAt(a, 94, 6));

            // Sightlines & bookshelf cover baffles
            RaycastHit westGrateToReader = Physics2D.RaycastWorld(a, null, 21.5f * Tile, 11.2f * Tile, 21.5f * Tile, 17.5f * Tile);
            Assert.IsFalse(westGrateToReader.Hit, "West reading grate must reveal reader(21,17) below.");

            RaycastHit eastGrateToScribe = Physics2D.RaycastWorld(a, null, 66.5f * Tile, 11.2f * Tile, 66.5f * Tile, 17.5f * Tile);
            Assert.IsFalse(eastGrateToScribe.Hit, "East reading grate must reveal scribe(66,17) below.");

            RaycastHit plateToSeal = Physics2D.RaycastWorld(a, null, 41.5f * Tile, 11.2f * Tile, 51.0f * Tile, 6.0f * Tile);
            Assert.IsFalse(plateToSeal.Hit, "valve0 must have unobstructed sightline to seal0.");

            RaycastHit hallToCopper = Physics2D.RaycastWorld(a, null, 78.5f * Tile, 11.2f * Tile, 87.0f * Tile, 5.5f * Tile);
            Assert.IsFalse(hallToCopper.Hit, "East reading hall must have clear preview sightline up to Copper(87,5).");

            // Bookshelf baffles break turret fire toward post-gate safe zone, west cellar drop, and rest72
            RaycastHit watchToPostGate = Physics2D.RaycastWorld(a, null, 69.5f * Tile, 6.5f * Tile, 53.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(watchToPostGate.Hit, "West bookshelf baffle must block watch turret fire to post-gate safe landing.");

            RaycastHit watchToWestDrop = Physics2D.RaycastWorld(a, null, 69.5f * Tile, 6.5f * Tile, 59.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(watchToWestDrop.Hit, "West bookshelf baffle must block watch turret fire to east cellar west shaft.");

            RaycastHit watchToRest72 = Physics2D.RaycastWorld(a, null, 69.5f * Tile, 6.5f * Tile, 72.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(watchToRest72.Hit, "East bookshelf baffle must block watch turret fire to checkpoint rest72.");

            // Gu(6,12) far outside watch turret range (420px = 13.125 tiles)
            float distGu = (float)Math.Sqrt((69.5 - 6.5) * (69.5 - 6.5) + (6.5 - 11.5) * (6.5 - 11.5)) * Tile;
            Assert.Greater(distGu, 420f * 2f, "Gu(6,12) must remain safely far outside watch turret crossfire.");
        }

        [Test]
        public void AntiCheeseCannotBypassClosedGateWithoutEcho()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            MoveToX(engine, log, events, 29.8f, 600, 0.3f);
            JumpAndLand(engine, log, events, 1f, 34.2f, 39.0f, 12, 90, "HopPit1->ValveDeck");
            MoveToX(engine, log, events, 49.5f, 360, 0.35f);

            // Try running, jumping, and dashing into closed seal0 + sill
            float maxX = 0f;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                maxX = Math.Max(maxX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 40 || i == 110 || i == 170) { f.JumpPressed = true; f.JumpHeld = true; }
                else if ((i > 40 && i < 65) || (i > 110 && i < 135) || (i > 170 && i < 195)) { f.JumpHeld = true; }
                if (i == 52 || i == 122) { f.DashPressed = true; }
                Step(engine, f, log, events);
            }
            Assert.Less(maxX, 51.0f, "Closed seal0 + sill must block run, jump, and dash.");

            // Step on valve0 WITHOUT Echo, then race east with jump + dash
            MoveToX(engine, log, events, 41.5f, 180, 0.35f);
            WaitTicks(engine, log, events, 15);
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 45) { f.JumpPressed = true; f.JumpHeld = true; }
                if (i >= 45 && i < 70) f.JumpHeld = true;
                if (i == 55) { f.DashPressed = true; f.MoveX = 1f; f.MoveY = 0f; }
                Step(engine, f, log, events);
                Assert.Less(CenterX(v.Player), 51.0f, "Stepping on valve0 without an Echo must NOT beat closing seal0.");
            }
        }

        [Test]
        public void MainlineSkipOptionalClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Visit Gu(6,12) safe observation zone
            MoveToX(engine, log, events, 6.0f, 120, 0.3f);
            Assert.IsTrue(NearStoryAnchor(engine.GetWorldView().Player, 6f, 12f), "Gu(6,12) must be reachable on safe entry walkway.");

            // Skip cellars and Copper vault -> mainline across reading grates
            bool sawGateOpen;
            CrossMidSpikesToPlateAndGate(engine, log, events, out sawGateOpen);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must activate.");

            ReachRest72FromPostGate(engine, log, events);
            bool cleared = RunToGoalFromEastHall(engine, log, events);
            WorldView end = engine.GetWorldView();

            TestContext.Out.WriteLine(string.Format(
                "[Mainline-SkipOptional] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4} gateOpen={5} memTaken={6} rank={7}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, sawGateOpen, end.MemoryTaken, end.Rank));

            Assert.IsTrue(sawGateOpen);
            Assert.IsTrue(cleared, string.Format("Mainline failed (x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(end.MemoryTaken, "Skipping Copper vault must leave MemoryTaken=false.");
        }

        [Test]
        public void CellarCartwayLoopsAreEnterableAndEscapable()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. West cellar loop under reader(21,17)
            MoveToX(engine, log, events, 17.5f, 360, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 14f);
            DropThroughOneWay(engine, log, events, 90, 16f);
            DropThroughOneWay(engine, log, events, 90, 18f);
            Assert.AreEqual(18f, FootY(engine.GetWorldView().Player), 0.2f);
            Assert.IsTrue(engine.GetWorldView().Player.Alive);

            // Climb back out west side ladder: R18 -> R16 -> R14 -> R12
            JumpAndLand(engine, log, events, 0f, 16.0f, 19.8f, 16, 90, "WestCellar->R16", true, true);
            JumpAndLand(engine, log, events, 0f, 16.0f, 19.8f, 14, 90, "WestCellar->R14", true, true);
            JumpAndLand(engine, log, events, 0f, 16.0f, 20.5f, 12, 90, "WestCellar->R12", true, true);
            Assert.AreEqual(12f, FootY(engine.GetWorldView().Player), 0.2f);

            // 2. Continue across gate and test east cellar drop(59) -> escape via east ladder(76)
            bool sawGateOpen;
            CrossMidSpikesToPlateAndGate(engine, log, events, out sawGateOpen);
            JumpAndLand(engine, log, events, 1f, 58.2f, 60.8f, 12, 90, "HopPit2->WestEastShaft");
            DropThroughOneWay(engine, log, events, 90, 14f);
            DropThroughOneWay(engine, log, events, 90, 16f);
            DropThroughOneWay(engine, log, events, 90, 18f);
            Assert.AreEqual(18f, FootY(engine.GetWorldView().Player), 0.2f);

            // Retreat to east ladder (x=74..78) jumping over scribe if encountered, and climb back up to R12
            bool reachedEastLadder = false;
            for (int i = 0; i < 360; i++)
            {
                WorldView v = engine.GetWorldView();
                float cx = CenterX(v.Player);
                if (cx >= 74.5f && v.Player.Grounded && Math.Abs(FootY(v.Player) - 18f) < 0.2f)
                {
                    reachedEastLadder = true;
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (v.Player.Grounded && cx > 62f && cx < 72f && i % 48 == 0)
                {
                    f.JumpPressed = true;
                    f.JumpHeld = true;
                }
                else if (v.Player.Vy < 0f)
                {
                    f.JumpHeld = true;
                }
                Step(engine, f, log, events);
            }
            Assert.IsTrue(reachedEastLadder, string.Format("Could not traverse east cellar to ladder (x={0:F2}).", CenterX(engine.GetWorldView().Player)));

            JumpAndLand(engine, log, events, 0f, 74.1f, 78.8f, 16, 90, "EastCellar->R16", true, true);
            JumpAndLand(engine, log, events, 0f, 74.1f, 78.8f, 14, 90, "EastCellar->R14", true, true);
            JumpAndLand(engine, log, events, 0f, 74.1f, 78.8f, 12, 90, "EastCellar->R12", true, true);

            WorldView escaped = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[CellarLoops] escapedBoth=True x={0:F2} footY={1:F2} hp={2} deaths={3}",
                CenterX(escaped.Player), FootY(escaped.Player), escaped.Player.Hp, escaped.DeathCount));
            Assert.AreEqual(12f, FootY(escaped.Player), 0.2f);
            Assert.IsTrue(escaped.Player.Alive);
        }

        [Test]
        public void CopperVaultOpensViaBackStairGrantsRelicThenClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            bool sawGateOpen;
            CrossMidSpikesToPlateAndGate(engine, log, events, out sawGateOpen);
            ReachRest72FromPostGate(engine, log, events);

            // Climb east bookshelf back-stair: R12(75) -> R09(76..81) -> R07(82..86)
            MoveToX(engine, log, events, 75.5f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 76.2f, 81.2f, 9, 90, "R12->R09BackStair");
            MoveToX(engine, log, events, 80.5f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 82.2f, 86.2f, 7, 90, "R09->CopperApproach");

            MoveToX(engine, log, events, 85.8f, 120, 0.25f);
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);

            // Slash right to break Copper(87,5..6), then claim relic inside sealed vault
            SlashRight(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().CacheOpen, "Slashing Copper(87,5) must shatter the seal.");

            MoveToX(engine, log, events, 89.8f, 150, 0.3f);
            Assert.IsTrue(engine.GetWorldView().MemoryTaken, "Entering opened vault must grant memory relic.");

            // Drop back down via approach grating(82..86,7) and finish stage
            MoveToX(engine, log, events, 84.5f, 150, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 12f);

            bool cleared = RunToGoalFromEastHall(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[CopperRoute] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4} memTaken={5} rank={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.MemoryTaken, end.Rank));

            Assert.IsTrue(cleared);
            Assert.IsTrue(end.MemoryTaken);
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void DeliberateSpikeFailureRespawnsAtRest72AndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            bool sawGateOpen;
            CrossMidSpikesToPlateAndGate(engine, log, events, out sawGateOpen);
            ReachRest72FromPostGate(engine, log, events);

            // Deliberately walk into final exit spike pit(87..88,11) until dead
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
                if (cx < 87.6f) f.MoveX = 1f;
                else if (cx > 88.2f) f.MoveX = -1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Walking into exit pit spikes(87..88,11) must cause a real death.");

            WaitTicks(engine, log, events, 90);
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive, "Player must respawn alive after death.");
            Assert.GreaterOrEqual(CenterX(respawned.Player), 71.0f, "Player must respawn at checkpoint rest72.");
            Assert.LessOrEqual(CenterX(respawned.Player), 73.8f);

            bool cleared = RunToGoalFromEastHall(engine, log, events);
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
            LevelData level = MapLibrary.Build("stacks");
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
