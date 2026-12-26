using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_canalTests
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

        private static void RecordEchoOnPlateAndCrossSeal(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            out bool sawGateOpen)
        {
            sawGateOpen = false;
            MoveToX(engine, log, events, 41.5f, 720, 0.35f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240); // 2.0s hold -> 4.5s active window
            ToggleEcho(engine, log, events);

            // Wait until gate rises visibly and run east to hop over sill(51,11)
            MoveToX(engine, log, events, 49.5f, 180, 0.35f);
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
            JumpAndLand(engine, log, events, 1f, 52.0f, 55.8f, 12, 90, "HopOverSill->EastBay");
        }

        private static bool ClearPostGateToGoal(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            // Hop first sump at x=57..59
            MoveToX(engine, log, events, 55.8f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 60.2f, 65.0f, 12, 90, "HopSump1->MidBay");

            // Reach checkpoint rest72(72,11) and verify activation
            MoveToX(engine, log, events, 74.5f, 360, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated, "Checkpoint rest72 must activate.");

            // Hop second sump at x=76..78 (naturally flows onto rooftop-preview step R09 or deck R12)
            JumpAndLand(engine, log, events, 1f, 79.3f, 84.5f, 9, 90, "HopSump2->RoofsStep");

            // Run straight east off the rooftop-preview step to Goal(92,11)
            for (int i = 0; i < 300; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return true;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 92.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }
            return engine.GetWorldView().Cleared;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("canal");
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
            LevelData a = MapLibrary.Build("canal");
            LevelData b = MapLibrary.Build("canal");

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

            // Route contract: MUST stay 96x20 for EastRingTests
            Assert.AreEqual("canal", a.Id);
            Assert.AreEqual(96, a.Width);
            Assert.AreEqual(20, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(92, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 92, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 92, 12));

            // Story anchors unburied (Chen(6,12), Valve(22,18))
            Assert.AreNotEqual(TileType.Solid, TileAt(a, 6, 11), "Chen(6,12) standing space must be open.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 6, 12), "Chen(6,12) floor must be solid.");
            Assert.AreNotEqual(TileType.Solid, TileAt(a, 22, 17), "Valve(22,18) standing space must be open.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 22, 18), "Valve(22,18) pit floor must be solid.");

            // Plate, Gate, Checkpoints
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

            // Enemies contract
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "sluice-guard" && e.Kind == EnemyKind.Shield && e.Tx == 25 && e.Ty == 17));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "sluice-watch" && e.Kind == EnemyKind.Turret && e.Tx == 28 && e.Ty == 15));

            // Copper vault synchronized with MapLibrary.Copper(0) and sealed on all non-slash sides
            GridPos copper = MapLibrary.Copper(0);
            Assert.AreEqual(21, copper.Tx);
            Assert.AreEqual(5, copper.Ty);
            Assert.AreEqual(copper.Tx, ChapterRun.CacheAnchor(0).Tx);
            Assert.AreEqual(copper.Ty, ChapterRun.CacheAnchor(0).Ty);
            for (int tx = 21; tx <= 28; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 4), "Vault ceiling must seal Copper chamber.");
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 7), "Vault floor must be solid so player cannot jump through from below.");
            }
            Assert.AreEqual(TileType.Solid, TileAt(a, 28, 5));
            Assert.AreEqual(TileType.Solid, TileAt(a, 28, 6));

            // Sightlines & tactical cover
            RaycastHit grateToValve = Physics2D.RaycastWorld(a, null, 22.5f * Tile, 11.2f * Tile, 22.5f * Tile, 17.5f * Tile);
            Assert.IsFalse(grateToValve.Hit, "Mid-level grating must provide clear sightline down to Valve(22,18).");

            RaycastHit plateToSeal = Physics2D.RaycastWorld(a, null, 41.5f * Tile, 11.2f * Tile, 51.0f * Tile, 6.0f * Tile);
            Assert.IsFalse(plateToSeal.Hit, "Standing on valve0 must have clear sightline to seal0.");

            RaycastHit turretToWestCover = Physics2D.RaycastWorld(a, null, 28.5f * Tile, 15.5f * Tile, 17.5f * Tile, 17.5f * Tile);
            Assert.IsTrue(turretToWestCover.Hit, "Bulkhead cover (19,17) must block sluice-watch fire to the west shaft landing.");
        }

        [Test]
        public void AntiCheeseCannotBypassClosedGateWithoutEcho()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Walk to seal0 and try running/jumping/dashing straight through the closed gate & sill
            MoveToX(engine, log, events, 49.5f, 900, 0.35f);
            float maxDeckX = 0f;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                maxDeckX = Math.Max(maxDeckX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 40 || i == 110 || i == 170) { f.JumpPressed = true; f.JumpHeld = true; }
                else if ((i > 40 && i < 65) || (i > 110 && i < 135) || (i > 170 && i < 195)) { f.JumpHeld = true; }
                if (i == 52 || i == 122) { f.DashPressed = true; }
                Step(engine, f, log, events);
            }
            Assert.Less(maxDeckX, 51.0f, "Closed seal0 + sill must completely block run, jump, and dash.");

            // 2. Step on valve0 WITHOUT Echo, then race east with jump + dash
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
                Assert.Less(CenterX(v.Player), 51.0f, "Stepping on valve0 without an Echo must NOT allow racing past closing seal0.");
            }
        }

        [Test]
        public void MainlineSkipValveAndCopperClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Verify Chen(6,12) story proximity along spawn walkway
            MoveToX(engine, log, events, 6.0f, 120, 0.3f);
            Assert.IsTrue(NearStoryAnchor(engine.GetWorldView().Player, 6f, 12f), "Chen(6,12) must be reachable on entry walkway.");

            // Skip Valve pit and Copper seal completely -> walk right across mid-level grating
            bool sawGateOpen;
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must activate.");

            bool cleared = ClearPostGateToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline-SkipOptional] cleared={0} ticks={1} sec={2:F2}s deaths={3} gateOpen={4} memTaken={5} rank={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, sawGateOpen, end.MemoryTaken, end.Rank));

            Assert.IsTrue(sawGateOpen);
            Assert.IsTrue(cleared, string.Format("Mainline failed to clear (x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(end.MemoryTaken, "Skipping Copper vault must leave MemoryTaken=false.");
        }

        [Test]
        public void ValvePitLoopIsEnterableAndEscapableToMidDeck()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Walk to west side-shaft grating and descend cleanly into the valve pit
            MoveToX(engine, log, events, 17.0f, 300, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 14f);
            DropThroughOneWay(engine, log, events, 90, 16f);
            DropThroughOneWay(engine, log, events, 90, 18f);

            // Confirm player reached bottom west landing safely behind cover(19,17)
            WorldView coverView = engine.GetWorldView();
            Assert.AreEqual(18f, FootY(coverView.Player), 0.2f);
            Assert.IsTrue(coverView.Player.Alive);

            // Hop bulkhead cover(19,17) into Valve(22,18) interaction circle
            bool reachedValve = false;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (NearStoryAnchor(v.Player, 22f, 18f))
                {
                    reachedValve = true;
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 0 || (i % 50 == 0 && v.Player.Grounded)) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (v.Player.Vy < 0f) { f.JumpHeld = true; }
                Step(engine, f, log, events);
            }
            Assert.IsTrue(reachedValve, "Player must be able to reach Valve(22,18) interaction circle inside the pit.");

            // Escape pit back west to the left side-shaft ladder and climb out to Row 12 grating
            bool climbedWest = false;
            // Hop back over cover(19,17) onto west shaft landing (15..18, 18) or west mid platform (15..18, 16)
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && FootY(v.Player) <= 16.2f && CenterX(v.Player) <= 18.8f)
                {
                    climbedWest = true;
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 16.8f ? -1f : 0f;
                if (v.Player.Grounded) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (v.Player.Vy < 0f) { f.JumpHeld = true; }
                Step(engine, f, log, events);
            }
            Assert.IsTrue(climbedWest, "Player must be able to retreat onto the west side-shaft platform (Row 16).");

            // Climb west side-shaft: Row 16 -> Row 14 -> Row 12 mid-level grating
            JumpAndLand(engine, log, events, 0f, 15.1f, 18.9f, 14, 90, "WestShaft->R14", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 15.1f, 19.5f, 12, 90, "WestShaft->R12", true, -1, 1f, 0f, true);

            WorldView escaped = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[ValvePitLoop] escaped=True x={0:F2} footY={1:F2} hp={2} deaths={3}",
                CenterX(escaped.Player), FootY(escaped.Player), escaped.Player.Hp, escaped.DeathCount));
            Assert.AreEqual(12f, FootY(escaped.Player), 0.2f);
            Assert.IsTrue(escaped.Player.Alive);
        }

        [Test]
        public void UpperRingCopperVaultOpensAndGrantsRelicThenClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Ascend entry stair to Upper Maintenance Ring
            MoveToX(engine, log, events, 9.5f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 11.2f, 16.5f, 9, 90, "Entry->R09");
            JumpAndLand(engine, log, events, 1f, 16.2f, 20.4f, 7, 90, "R09->CopperApproach");

            // Approach Copper seal(21,5) and verify player cannot pass while closed
            MoveToX(engine, log, events, 20.0f, 120, 0.25f);
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);

            // Slash right to shatter Copper seal(21,5..6), then step inside to claim memory relic
            SlashRight(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().CacheOpen, "Slashing Copper(21,5) must shatter the seal.");

            MoveToX(engine, log, events, 23.5f, 150, 0.3f);
            Assert.IsTrue(engine.GetWorldView().MemoryTaken, "Stepping into the opened vault must collect the memory relic.");

            // Retreat left and drop down through approach grate(16..20,7) back to mid-level grating
            MoveToX(engine, log, events, 18.0f, 150, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 12f);

            // Complete mainline to exit after collecting Copper relic
            bool sawGateOpen;
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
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

            bool sawGateOpen;
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must be active before failure.");

            // Deliberately walk into post-gate sump spikes at x=57..59 until player dies and respawns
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
                if (cx < 58.0f) f.MoveX = 1f;
                else if (cx > 58.5f) f.MoveX = -1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Walking into sump spikes(57..59,11) must cause a real death.");

            // Wait for respawn delay (<= 0.5s) at checkpoint rest44
            WaitTicks(engine, log, events, 90);
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive, "Player must respawn alive after death.");
            Assert.GreaterOrEqual(CenterX(respawned.Player), 43.0f, "Player should respawn at checkpoint rest44.");
            Assert.LessOrEqual(CenterX(respawned.Player), 45.5f);

            // Recover cleanly: re-record Echo on valve0, cross seal0, reach Goal(92,11)
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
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
            LevelData level = MapLibrary.Build("canal");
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

        private sealed class SegmentStats
        {
            public string Name = string.Empty;
            public int StartTick;
            public int EndTick;
            public float StartX;
            public float EndX;
            public int JumpPresses;
            public int DashPresses;
            public int PauseTicks;
            public int Deaths;
            public bool Cleared;
            public bool Rest72Activated;
            public bool HitR08;
            public bool HitR09;
            public bool HitR07;
            public List<string> CrystalsPicked = new List<string>();
            public List<string> PauseNotes = new List<string>();
            public string Rank = string.Empty;
        }

        private static void TrackStep(
            GameEngine engine,
            InputFrame input,
            List<InputFrame> log,
            List<GameEvent> events,
            SegmentStats stats,
            ref int pauseRun,
            ref float pauseStartX)
        {
            WorldView before = engine.GetWorldView();
            if (input.JumpPressed) stats.JumpPresses++;
            if (input.DashPressed) stats.DashPresses++;

            bool paused = before.Player.Grounded &&
                          Math.Abs(input.MoveX) < 0.01f &&
                          !input.JumpPressed &&
                          !input.DashPressed;
            if (paused)
            {
                if (pauseRun == 0) pauseStartX = CenterX(before.Player);
                pauseRun++;
                stats.PauseTicks++;
            }
            else if (pauseRun > 0)
            {
                if (pauseRun >= 6)
                {
                    stats.PauseNotes.Add(string.Format(CultureInfo.InvariantCulture, "x={0:F2}({1}t)", pauseStartX, pauseRun));
                }
                pauseRun = 0;
            }

            int evStart = events.Count;
            Step(engine, input, log, events);
            for (int i = evStart; i < events.Count; i++)
            {
                GameEvent ev = events[i];
                if (ev.Type == GameEventType.CrystalPickup && !string.IsNullOrEmpty(ev.Id))
                {
                    stats.CrystalsPicked.Add(ev.Id);
                }
            }

            WorldView after = engine.GetWorldView();
            if (after.Player.Grounded)
            {
                float cx = CenterX(after.Player);
                float fy = FootY(after.Player);
                if (Math.Abs(fy - 8f) < 0.2f && cx >= 55.5f && cx <= 64.0f) stats.HitR08 = true;
                if (Math.Abs(fy - 9f) < 0.2f && cx >= 76.5f && cx <= 82.0f) stats.HitR09 = true;
                if (Math.Abs(fy - 7f) < 0.2f && cx >= 83.5f && cx <= 90.0f) stats.HitR07 = true;
            }
        }

        private static void RecordRouteJump(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            SegmentStats stats,
            ref int pauseRun,
            ref float pauseStartX,
            float moveX,
            float minTargetX,
            float maxTargetX,
            int surfaceRow,
            int maxTicks,
            string label,
            int holdJumpTicks = 30,
            int dashAtTick = -1,
            float dashMoveX = 1f,
            float dashMoveY = 0f,
            bool requireGrounded = true)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = CenterX(p);
                float fy = FootY(p);

                if (v.Cleared) return;
                if (i > 4 &&
                    (!requireGrounded || p.Grounded) &&
                    cx >= minTargetX &&
                    cx <= maxTargetX &&
                    Math.Abs(fy - surfaceRow) < 0.35f)
                {
                    return;
                }

                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = moveX;
                if (i == 0)
                {
                    f.JumpPressed = true;
                    f.JumpHeld = true;
                }
                else
                {
                    if (dashAtTick >= 0 && i == dashAtTick)
                    {
                        f.DashPressed = true;
                        f.MoveX = dashMoveX;
                        f.MoveY = dashMoveY;
                    }
                    f.JumpHeld = i < holdJumpTicks && p.Vy < 0f;
                }
                TrackStep(engine, f, log, events, stats, ref pauseRun, ref pauseStartX);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                CultureInfo.InvariantCulture,
                "{0} timed out at x={1:F2}, footY={2:F2}, grounded={3}, vy={4:F1}, alive={5}",
                label, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Vy, end.Player.Alive));
        }

        private static string FindCanalFile(string fileName)
        {
            string[] roots =
            {
                Environment.GetEnvironmentVariable("CHRONO_ECHO_PROJECT"),
                Directory.GetCurrentDirectory(),
                TestContext.CurrentContext.TestDirectory,
                AppDomain.CurrentDomain.BaseDirectory,
            };
            foreach (string start in roots)
            {
                if (string.IsNullOrEmpty(start)) continue;
                DirectoryInfo dir = new DirectoryInfo(start);
                for (int i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
                {
                    string candidate = Path.Combine(dir.FullName, "Assets", "Scripts", "Core", "Maps", "canal", fileName);
                    if (File.Exists(candidate)) return candidate;
                    string candidate2 = Path.Combine(dir.FullName, "ChronoEchoUnity", "Assets", "Scripts", "Core", "Maps", "canal", fileName);
                    if (File.Exists(candidate2)) return candidate2;
                }
            }
            return null;
        }

        private static void MoveToXTracked(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            SegmentStats stats,
            ref int pauseRun,
            ref float pauseStartX,
            float targetX,
            int maxTicks,
            float tolerance = 0.25f)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return;
                float cx = CenterX(v.Player);
                if (Math.Abs(cx - targetX) <= tolerance && v.Player.Grounded)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx < targetX ? 1f : -1f;
                TrackStep(engine, input, log, events, stats, ref pauseRun, ref pauseStartX);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                CultureInfo.InvariantCulture,
                "MoveToXTracked({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}",
                targetX, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive));
        }

        private static string FormatStats(SegmentStats s)
        {
            int dt = s.EndTick - s.StartTick;
            float sec = (float)(dt * GameConstants.FixedDt);
            string crystals = s.CrystalsPicked.Count == 0 ? "none" : string.Join(",", s.CrystalsPicked);
            string pauses = s.PauseNotes.Count == 0 ? "none" : string.Join(",", s.PauseNotes);
            return string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] cleared={1} ticks={2}({3:F2}s) x={4:F2}->{5:F2} jumps={6} dashes={7} crystals={8} R08={9} R09={10} R07={11} rest72={12} pauseTicks={13}({14}) deaths={15} rank={16}",
                s.Name, s.Cleared, dt, sec, s.StartX, s.EndX,
                s.JumpPresses, s.DashPresses, crystals,
                s.HitR08, s.HitR09, s.HitR07, s.Rest72Activated,
                s.PauseTicks, pauses, s.Deaths, s.Rank);
        }

        [Test]
        public void HintsHaveNoInternalRoomIdsAndWarnAboutValveNoReturn()
        {
            LevelData level = MapLibrary.Build("canal");
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            string[] internalRoomIds =
            {
                "prologue-home", "aqueduct", "canal", "roofs", "sluice-run",
                "sync", "stacks", "pendulums", "counterpoint", "forge",
                "casting", "knight", "red-shift", "rift", "shards",
                "mirror", "skyline", "stairs", "vestry", "resonance",
                "stage-1", "stage-2", "stage-3", "stage-4", "stage-5",
            };

            Assert.GreaterOrEqual(level.Hints.Count, 5);
            foreach (HintDef hint in level.Hints)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(hint.Text), "Hint text must not be empty.");
                Assert.LessOrEqual(hint.Text.Length, 80, string.Format("Hint exceeds 80 chars: {0}", hint.Text));
                foreach (string roomId in internalRoomIds)
                {
                    Regex tokenRe = new Regex(@"(?<![A-Za-z0-9-])" + Regex.Escape(roomId) + @"(?![A-Za-z0-9-])", RegexOptions.IgnoreCase);
                    Assert.IsFalse(
                        tokenRe.IsMatch(hint.Text),
                        string.Format("Hint at ({0},{1}) leaks internal room id '{2}': {3}", hint.Tx, hint.Ty, roomId, hint.Text));
                }
            }

            HintDef preGateHint = level.Hints.Find(h => h.Tx >= 35 && h.Tx <= 50);
            Assert.IsNotNull(preGateHint, "Pre-gate HintDef near valve0/seal0 is required.");
            Assert.IsTrue(
                preGateHint.Text.Contains("过闸") && (preGateHint.Text.Contains("无法返回") || preGateHint.Text.Contains("不可回返") || preGateHint.Text.Contains("回不来")),
                "Pre-gate hint must warn that crossing the gate is one-way: " + preGateHint.Text);
            Assert.IsTrue(
                preGateHint.Text.Contains("下层") && preGateHint.Text.Contains("阀"),
                "Pre-gate hint must explicitly mention the lower valve: " + preGateHint.Text);

            HintDef exitHint = level.Hints.Find(h => h.Tx >= 80);
            Assert.IsNotNull(exitHint, "Exit HintDef near G(92,11) is required.");
            Assert.IsFalse(exitHint.Text.ToLowerInvariant().Contains("roofs"), "Exit hint must not leak 'roofs'.");
            Assert.IsTrue(
                exitHint.Text.Contains("雨幕屋脊") || exitHint.Text.Contains("上层屋脊"),
                "Exit hint should use natural Chinese landmark: " + exitHint.Text);
        }

        [Test]
        public void PostGateHighAndLowRoutesPacingComparison()
        {
            // 1. High route: R08 pipe bridge -> lift56(64,6) dash -> R09(77..81) -> R07(84..89) + lift79(87,6) -> dash to G(92,11)
            LevelData highLevel;
            GameEngine highEngine = CreateEngine(out highLevel);
            List<InputFrame> highLog = new List<InputFrame>();
            List<GameEvent> highEvents = new List<GameEvent>();
            bool highGateOpen;
            RecordEchoOnPlateAndCrossSeal(highEngine, highLog, highEvents, out highGateOpen);
            Assert.IsTrue(highGateOpen);

            WorldView hStart = highEngine.GetWorldView();
            SegmentStats highStats = new SegmentStats
            {
                Name = "HighRoute-PipeAndRoof",
                StartTick = hStart.Tick,
                StartX = CenterX(hStart.Player),
            };
            int hPause = 0;
            float hPauseX = 0f;

            // Measure max normal jump apex from R12 toward R08(56..63, row 8) and climb R08 via jump + up-right dash if needed
            MoveToXTracked(highEngine, highLog, highEvents, highStats, ref hPause, ref hPauseX, 55.2f, 120, 0.25f);
            RecordRouteJump(highEngine, highLog, highEvents, highStats, ref hPause, ref hPauseX, 1f, 56.3f, 61.5f, 8, 90, "High->R08", 36, 14, 1f, -1f);

            // Run across pipe bridge toward lift56(64,6), short-hop through the crystal, then air-dash east
            MoveToXTracked(highEngine, highLog, highEvents, highStats, ref hPause, ref hPauseX, 62.6f, 120, 0.2f);
            bool pickedLift56 = false;
            int dashCooldown = 0;
            for (int i = 0; i < 120; i++)
            {
                WorldView v = highEngine.GetWorldView();
                float cx = CenterX(v.Player);
                float fy = FootY(v.Player);
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 0) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (v.Player.Vy < 0f && i < 4) { f.JumpHeld = true; }

                if (!pickedLift56 && highStats.CrystalsPicked.Contains("lift56"))
                {
                    pickedLift56 = true;
                    dashCooldown = 2; // dash immediately after crystal refreshes dash
                }
                if (dashCooldown > 0)
                {
                    dashCooldown--;
                    if (dashCooldown == 0)
                    {
                        f.DashPressed = true;
                        f.MoveX = 1f;
                        f.MoveY = 0f;
                    }
                }

                TrackStep(highEngine, f, highLog, highEvents, highStats, ref hPause, ref hPauseX);
                if (i > 12 && v.Player.Grounded && Math.Abs(fy - 12f) < 0.2f && cx >= 69.0f) break;
            }
            Assert.IsTrue(highStats.HitR08, "High route must traverse pipe bridge R08(56..63).");
            Assert.IsTrue(highStats.CrystalsPicked.Contains("lift56"), "High route must collect dash crystal lift56(64,6).");

            // From landing after lift56 dash, run east (touching rest72 if on floor) and climb R09(77..81) -> R07(84..89) -> lift79(87,6) -> G
            MoveToXTracked(highEngine, highLog, highEvents, highStats, ref hPause, ref hPauseX, 75.0f, 180, 0.35f);
            RecordRouteJump(highEngine, highLog, highEvents, highStats, ref hPause, ref hPauseX, 1f, 77.2f, 81.5f, 9, 90, "High->R09", 36);
            MoveToXTracked(highEngine, highLog, highEvents, highStats, ref hPause, ref hPauseX, 81.2f, 90, 0.25f);
            RecordRouteJump(highEngine, highLog, highEvents, highStats, ref hPause, ref hPauseX, 1f, 84.3f, 86.8f, 7, 90, "High->R07", 36);

            // Walk through lift79(87,6) and dash right into Goal(92,11)
            bool dashedAfter79 = false;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = highEngine.GetWorldView();
                if (v.Cleared) break;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 92.6f ? -1f : 1f;
                if (!dashedAfter79 && highStats.CrystalsPicked.Contains("lift79"))
                {
                    f.DashPressed = true;
                    f.MoveX = 1f;
                    f.MoveY = 0f;
                    dashedAfter79 = true;
                }
                TrackStep(highEngine, f, highLog, highEvents, highStats, ref hPause, ref hPauseX);
            }
            if (hPause >= 6) highStats.PauseNotes.Add(string.Format(CultureInfo.InvariantCulture, "x={0:F2}({1}t)", hPauseX, hPause));

            WorldView hEnd = highEngine.GetWorldView();
            highStats.EndTick = hEnd.Tick;
            highStats.EndX = CenterX(hEnd.Player);
            highStats.Cleared = hEnd.Cleared;
            highStats.Rest72Activated = hEnd.Checkpoints[1].Activated;
            highStats.Deaths = hEnd.DeathCount;
            highStats.Rank = hEnd.Rank.ToString();

            // 2. Low route: floor sprint over ^^^(57..59) -> rest72 -> short-hop ^^^(76..78) staying on R12 -> G(92,11)
            LevelData lowLevel;
            GameEngine lowEngine = CreateEngine(out lowLevel);
            List<InputFrame> lowLog = new List<InputFrame>();
            List<GameEvent> lowEvents = new List<GameEvent>();
            bool lowGateOpen;
            RecordEchoOnPlateAndCrossSeal(lowEngine, lowLog, lowEvents, out lowGateOpen);
            Assert.IsTrue(lowGateOpen);

            WorldView lStart = lowEngine.GetWorldView();
            SegmentStats lowStats = new SegmentStats
            {
                Name = "LowRoute-FloorSprint",
                StartTick = lStart.Tick,
                StartX = CenterX(lStart.Player),
            };
            int lPause = 0;
            float lPauseX = 0f;

            // Full jump over sump 1 (57..59) naturally stays below R08(y=8)
            MoveToXTracked(lowEngine, lowLog, lowEvents, lowStats, ref lPause, ref lPauseX, 55.8f, 120, 0.3f);
            RecordRouteJump(lowEngine, lowLog, lowEvents, lowStats, ref lPause, ref lPauseX, 1f, 60.2f, 65.5f, 12, 90, "Low->Sump1", 60);

            // Sprint straight through rest72(72,11)
            MoveToXTracked(lowEngine, lowLog, lowEvents, lowStats, ref lPause, ref lPauseX, 74.8f, 240, 0.25f);
            Assert.IsTrue(lowEngine.GetWorldView().Checkpoints[1].Activated, "Low route must activate rest72.");

            // Low jump + horizontal dash over sump 2 (76..78) staying on R12 floor instead of climbing R09(y=9)
            RecordRouteJump(lowEngine, lowLog, lowEvents, lowStats, ref lPause, ref lPauseX, 1f, 79.2f, 86.5f, 12, 90, "Low->Sump2", 14, 14, 1f, 0f);

            // Sprint straight along R12 into G(92,11)
            for (int i = 0; i < 240; i++)
            {
                WorldView v = lowEngine.GetWorldView();
                if (v.Cleared) break;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 92.6f ? -1f : 1f;
                TrackStep(lowEngine, f, lowLog, lowEvents, lowStats, ref lPause, ref lPauseX);
            }
            if (lPause >= 6) lowStats.PauseNotes.Add(string.Format(CultureInfo.InvariantCulture, "x={0:F2}({1}t)", lPauseX, lPause));

            WorldView lEnd = lowEngine.GetWorldView();
            lowStats.EndTick = lEnd.Tick;
            lowStats.EndX = CenterX(lEnd.Player);
            lowStats.Cleared = lEnd.Cleared;
            lowStats.Rest72Activated = lEnd.Checkpoints[1].Activated;
            lowStats.Deaths = lEnd.DeathCount;
            lowStats.Rank = lEnd.Rank.ToString();

            // 3. Also measure high-route crystal-dash skip over rest72 (does dashing higher skip rest72?)
            LevelData skipCheckLevel;
            GameEngine skipCheckEngine = CreateEngine(out skipCheckLevel);
            List<InputFrame> sLog = new List<InputFrame>();
            List<GameEvent> sEvents = new List<GameEvent>();
            bool sGateOpen;
            RecordEchoOnPlateAndCrossSeal(skipCheckEngine, sLog, sEvents, out sGateOpen);
            SegmentStats sStats = new SegmentStats { Name = "HighSkipCheck" };
            int sPause = 0;
            float sPauseX = 0f;
            MoveToXTracked(skipCheckEngine, sLog, sEvents, sStats, ref sPause, ref sPauseX, 55.2f, 120, 0.25f);
            RecordRouteJump(skipCheckEngine, sLog, sEvents, sStats, ref sPause, ref sPauseX, 1f, 56.3f, 61.5f, 8, 90, "SkipCheck->R08", 36, 14, 1f, -1f);
            MoveToXTracked(skipCheckEngine, sLog, sEvents, sStats, ref sPause, ref sPauseX, 62.6f, 120, 0.2f);
            bool sPicked = false;
            int sDashCd = 0;
            float landingX = 0f;
            for (int i = 0; i < 160; i++)
            {
                WorldView v = skipCheckEngine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 0) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (v.Player.Vy < 0f && i < 4) { f.JumpHeld = true; }
                if (!sPicked && sStats.CrystalsPicked.Contains("lift56")) { sPicked = true; sDashCd = 1; }
                if (sDashCd > 0) { sDashCd--; if (sDashCd == 0) { f.DashPressed = true; f.MoveX = 1f; f.MoveY = 0f; } }
                TrackStep(skipCheckEngine, f, sLog, sEvents, sStats, ref sPause, ref sPauseX);
                if (i > 12 && skipCheckEngine.GetWorldView().Player.Grounded && Math.Abs(FootY(skipCheckEngine.GetWorldView().Player) - 12f) < 0.2f)
                {
                    landingX = CenterX(skipCheckEngine.GetWorldView().Player);
                    break;
                }
            }
            bool passedRest72BeforeLanding = landingX >= 73.0f;

            // 4. Mistake penalty measurement: die on sump 2 (^^^76..78) AFTER activating rest72
            LevelData p2Level;
            GameEngine p2Engine = CreateEngine(out p2Level);
            List<InputFrame> p2Log = new List<InputFrame>();
            List<GameEvent> p2Events = new List<GameEvent>();
            bool p2Gate;
            RecordEchoOnPlateAndCrossSeal(p2Engine, p2Log, p2Events, out p2Gate);
            MoveToX(p2Engine, p2Log, p2Events, 55.8f, 180, 0.3f);
            JumpAndLand(p2Engine, p2Log, p2Events, 1f, 60.2f, 65.0f, 12, 90, "P2->Sump1");
            MoveToX(p2Engine, p2Log, p2Events, 74.5f, 360, 0.35f);
            Assert.IsTrue(p2Engine.GetWorldView().Checkpoints[1].Activated);
            for (int i = 0; i < 600 && p2Engine.GetWorldView().DeathCount < 1; i++)
            {
                WorldView v = p2Engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                float cx = CenterX(v.Player);
                f.MoveX = cx < 77.0f ? 1f : (cx > 77.5f ? -1f : 0f);
                Step(p2Engine, f, p2Log, p2Events);
            }
            Assert.GreaterOrEqual(p2Engine.GetWorldView().DeathCount, 1);
            WaitTicks(p2Engine, p2Log, p2Events, 90);
            float sump2RespawnX = CenterX(p2Engine.GetWorldView().Player);

            TestContext.Out.WriteLine(FormatStats(highStats));
            TestContext.Out.WriteLine(FormatStats(lowStats));
            TestContext.Out.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "[HighDashLanding] landingX={0:F2} passedRest72BeforeLanding={1} sump2RespawnX={2:F2}",
                landingX, passedRest72BeforeLanding, sump2RespawnX));

            Assert.IsTrue(highStats.Cleared, "High route must clear canal.");
            Assert.IsTrue(highStats.HitR08 && highStats.HitR09 && highStats.HitR07, "High route must visit R08, R09, and R07.");
            Assert.IsTrue(highStats.CrystalsPicked.Contains("lift56") && highStats.CrystalsPicked.Contains("lift79"));
            Assert.AreEqual(0, highStats.Deaths);

            Assert.IsTrue(lowStats.Cleared, "Low route must clear canal.");
            Assert.IsFalse(lowStats.HitR08 || lowStats.HitR09 || lowStats.HitR07, "Low route must stay on R12 floor.");
            Assert.AreEqual(0, lowStats.CrystalsPicked.Count, "Low route must not collect lift56/lift79.");
            Assert.IsTrue(lowStats.Rest72Activated);
            Assert.AreEqual(0, lowStats.Deaths);

            Assert.GreaterOrEqual(sump2RespawnX, 71.5f);
            Assert.LessOrEqual(sump2RespawnX, 73.5f);
        }

        [Test]
        public void RouteCanalR3FileReplaysAndClears()
        {
            string routePath = FindCanalFile("route_canal_R3.txt");
            Assert.IsNotNull(routePath, "route_canal_R3.txt must exist under Maps/canal/.");

            LevelData level = MapLibrary.Build("canal");
            GameWorld world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            int steps = 0;
            bool sawStartComment = false;
            foreach (string raw in File.ReadLines(routePath))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    if (line.Contains("canal")) sawStartComment = true;
                    continue;
                }
                string[] parts = line.Split(',');
                Assert.AreEqual(8, parts.Length, "Each route line must have 8 CSV columns.");
                InputFrame f = InputFrame.CreateEmpty(world.Tick);
                f.MoveX = int.Parse(parts[0], CultureInfo.InvariantCulture);
                f.MoveY = int.Parse(parts[1], CultureInfo.InvariantCulture);
                f.JumpPressed = parts[2] == "1";
                f.JumpHeld = true;
                f.DashPressed = parts[3] == "1";
                f.SlashPressed = parts[4] == "1";
                f.EchoPressed = parts[5] == "1";
                f.Freeze = parts[6] == "1";
                f.AttackHeld = parts[7] == "1";
                world.Step(f);
                steps++;
                if (world.Cleared) break;
            }

            TestContext.Out.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "[RouteCanalR3] cleared={0} steps={1} sec={2:F2}s deaths={3} x={4:F2}",
                world.Cleared, steps, steps * GameConstants.FixedDt, world.DeathCount, (world.Player.X + world.Player.W * 0.5f) / Tile));

            Assert.IsTrue(sawStartComment, "route_canal_R3.txt header must specify starting room 'canal'.");
            Assert.IsTrue(world.Cleared, "route_canal_R3.txt must clear canal.");
            Assert.AreEqual(0, world.DeathCount, "route_canal_R3.txt should be a 0-death clear.");
        }
    }
}
