using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_mirrorTests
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

        private static void Idle(GameEngine engine, int ticks, List<InputFrame> log, List<GameEvent> events)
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

        private static void MoveToXAirAware(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float targetX,
            int maxTicks,
            float tolerance = 0.3f)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                float cx = CenterX(v.Player);
                if (Math.Abs(cx - targetX) <= tolerance)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx < targetX ? 1f : -1f;
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "MoveToXAirAware({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}, hp={5}",
                targetX, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive, end.Player.Hp));
        }

        private static void DropThroughOneWay(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            int targetSurfaceRow,
            int maxTicks,
            string label)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                if (i > 4 && p.Grounded && Math.Abs(FootY(p) - targetSurfaceRow) < 0.15f)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i < 10)
                {
                    input.MoveY = 1f;
                    input.JumpHeld = true;
                    input.JumpPressed = (i == 0);
                }
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "DropThrough({0}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}, hp={5}",
                label, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive, end.Player.Hp));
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
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                    input.MoveX = moveX;
                }
                else if (i == dashAtTick)
                {
                    input.DashPressed = true;
                    input.MoveX = dashMoveX;
                    input.MoveY = dashMoveY;
                    input.JumpHeld = holdJump;
                }
                else
                {
                    input.JumpHeld = holdJump && !p.Grounded;
                    if (centerSteer)
                    {
                        float mid = (minTargetX + maxTargetX) * 0.5f;
                        input.MoveX = cx < mid - 0.15f ? 1f : cx > mid + 0.15f ? -1f : 0f;
                    }
                    else
                    {
                        input.MoveX = moveX;
                    }
                }
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "JumpAndLand({0}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}, hp={5}",
                label, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive, end.Player.Hp));
        }

        private static bool BothGatesOpen(WorldView v)
        {
            if (v.Gates.Count < 2) return false;
            for (int i = 0; i < v.Gates.Count; i++)
            {
                if (!v.Gates[i].Open) return false;
            }
            return true;
        }

        private static void RecordDoubleEchoAndCrossTwinGates(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // Wait until Echo/Partner are clean if retrying after a respawn
            MoveToX(engine, log, events, 41.5f, 400, 0.2f);

            // Start recording Echo #1 on valve0 (x=40..42)
            InputFrame q = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            q.EchoPressed = true;
            Step(engine, q, log, events);
            Idle(engine, 240, log, events); // 2.0s hold on valve0

            // Stop recording Echo #1 -> becomes Active on valve0
            q = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            q.EchoPressed = true;
            Step(engine, q, log, events);

            // Move to valve1 (x=45..47)
            MoveToX(engine, log, events, 46.5f, 180, 0.2f);

            // Press Q: swaps Active Echo -> Partner (still holding valve0) and starts recording Echo #2 on valve1
            q = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            q.EchoPressed = true;
            Step(engine, q, log, events);
            Idle(engine, 20, log, events);

            // Stop recording Echo #2 -> becomes Active on valve1 while Partner holds valve0
            q = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            q.EchoPressed = true;
            Step(engine, q, log, events);

            // Wait briefly for both gates to finish opening fully
            int openWait = 0;
            while (openWait < 80)
            {
                WorldView wv = engine.GetWorldView();
                if (BothGatesOpen(wv) && wv.Gates[0].OpenAmount >= 0.99f && wv.Gates[1].OpenAmount >= 0.99f)
                {
                    break;
                }
                Idle(engine, 1, log, events);
                openWait++;
            }

            WorldView gateView = engine.GetWorldView();
            Assert.IsTrue(BothGatesOpen(gateView), string.Format(
                "Both twin gates should be open with double echo (echoActive={0}, partnerActive={1}, p0={2}, p1={3}, g0={4:F2}, g1={5:F2})",
                gateView.Echo.Active, gateView.Partner != null && gateView.Partner.Active,
                gateView.Plates[0].Pressed, gateView.Plates[1].Pressed,
                gateView.Gates[0].OpenAmount, gateView.Gates[1].OpenAmount));

            // Cross over the solid threshold (51..52, 11) through open seal0/seal1 onto x=54..55
            MoveToX(engine, log, events, 50.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 53.2f, 56.2f, 12, 160, "CrossOpenTwinGates", holdJump: true);
        }

        private static GameEngine CreateMirrorEngine()
        {
            return new GameEngine(MapLibrary.Build("mirror"), GameConstants.DefaultSeed, GameMode.Playing);
        }

        [Test]
        public void StructureAnchorsValidatorAndSightlinesAreValid()
        {
            LevelData level = MapLibrary.Build("mirror");
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, "LevelValidator failed: " + validated.Error);

            Assert.AreEqual("mirror", level.Id);
            Assert.AreEqual(98, level.Width);
            Assert.AreEqual(18, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(11, level.Spawn.Ty);
            Assert.AreEqual(94, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(level, 94, 11));

            // Plates & gates (HeightTiles <= 10 + solid # thresholds at R11)
            Assert.AreEqual(2, level.Plates.Count);
            Assert.AreEqual("valve0", level.Plates[0].Id);
            Assert.AreEqual(40, level.Plates[0].Tx);
            Assert.AreEqual(11, level.Plates[0].Ty);
            Assert.AreEqual("valve1", level.Plates[1].Id);
            Assert.AreEqual(45, level.Plates[1].Tx);
            Assert.AreEqual(11, level.Plates[1].Ty);

            Assert.AreEqual(2, level.Gates.Count);
            Assert.AreEqual("seal0", level.Gates[0].Id);
            Assert.AreEqual(51, level.Gates[0].Tx);
            Assert.AreEqual(10, level.Gates[0].HeightTiles);
            Assert.AreEqual("valve0", level.Gates[0].PlateId);
            Assert.AreEqual("seal1", level.Gates[1].Id);
            Assert.AreEqual(52, level.Gates[1].Tx);
            Assert.AreEqual(10, level.Gates[1].HeightTiles);
            Assert.AreEqual("valve1", level.Gates[1].PlateId);
            Assert.AreEqual(TileType.Solid, TileAt(level, 51, 11));
            Assert.AreEqual(TileType.Solid, TileAt(level, 52, 11));

            // Checkpoints & rest72 outside dojo-drone jam radius (135px)
            Assert.AreEqual(2, level.Checkpoints.Count);
            Assert.AreEqual("rest44", level.Checkpoints[0].Id);
            Assert.AreEqual(44, level.Checkpoints[0].Tx);
            Assert.AreEqual(11, level.Checkpoints[0].Ty);
            Assert.AreEqual("rest72", level.Checkpoints[1].Id);
            Assert.AreEqual(72, level.Checkpoints[1].Tx);
            Assert.AreEqual(11, level.Checkpoints[1].Ty);

            float dxJam = (72 - 68) * Tile;
            float dyJam = (11 - 8) * Tile;
            Assert.IsFalse(GameWorld.InsideJammer(dxJam, dyJam), "rest72 must lie outside dojo-drone jam radius");

            // Enemies preserved
            Assert.AreEqual(4, level.Enemies.Count);
            Assert.IsTrue(level.Enemies.Exists(e => e.Id == "dojo-drone" && e.Tx == 68 && e.Ty == 8));
            Assert.IsTrue(level.Enemies.Exists(e => e.Id == "watch" && e.Tx == 92 && e.Ty == 6));
            Assert.IsTrue(level.Enemies.Exists(e => e.Id == "forge-guard" && e.Tx == 77 && e.Ty == 11));
            Assert.IsTrue(level.Enemies.Exists(e => e.Id == "relay" && e.Tx == 81 && e.Ty == 9));

            // Copper vault sync & anti-cheese solid containment
            GridPos copper = MapLibrary.Copper(7);
            GridPos cacheAnchor = ChapterRun.CacheAnchor(7);
            Assert.AreEqual(74, copper.Tx);
            Assert.AreEqual(5, copper.Ty);
            Assert.AreEqual(copper.Tx, cacheAnchor.Tx);
            Assert.AreEqual(copper.Ty, cacheAnchor.Ty);
            for (int x = 74; x <= 81; x++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, x, 4), "Vault roof missing at x=" + x);
                Assert.AreEqual(TileType.Solid, TileAt(level, x, 7), "Vault floor must be solid to prevent underside cheese at x=" + x);
            }
            Assert.AreEqual(TileType.Solid, TileAt(level, 81, 5));
            Assert.AreEqual(TileType.Solid, TileAt(level, 81, 6));
            Assert.AreEqual(TileType.Empty, TileAt(level, 74, 5));
            Assert.AreEqual(TileType.Empty, TileAt(level, 74, 6));

            // Entry safety (first 20 tiles clear of spikes)
            for (int x = 1; x <= 22; x++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(level, x, 11), "Entry should be calm at x=" + x);
            }

            // Sightlines from west lookout and valve0 toward seal0 (no solid wall blocking view)
            RaycastHit lookoutRay = Physics2D.RaycastWorld(level, new List<SolidRect>(), 35.5f * Tile, 7.5f * Tile, 51.0f * Tile, 7.5f * Tile);
            Assert.IsFalse(lookoutRay.Hit, "West lookout R08(33..37) should have unobstructed sightline to seal0");

            RaycastHit plateRay = Physics2D.RaycastWorld(level, new List<SolidRect>(), 41.5f * Tile, 10.5f * Tile, 51.0f * Tile, 10.5f * Tile);
            Assert.IsFalse(plateRay.Hit, "valve0 should have unobstructed sightline to seal0");

            // Hints unique & within limit
            Assert.LessOrEqual(level.Hints.Count, LevelValidator.MaxHints);
            HashSet<string> hintCoords = new HashSet<string>();
            for (int i = 0; i < level.Hints.Count; i++)
            {
                string k = level.Hints[i].Tx + "," + level.Hints[i].Ty;
                Assert.IsTrue(hintCoords.Add(k), "Duplicate hint coordinate at " + k);
            }

            // Build() returns fresh instance each time
            LevelData level2 = MapLibrary.Build("mirror");
            Assert.AreNotSame(level, level2);
            Assert.AreNotSame(level.Grid, level2.Grid);
        }

        [Test]
        public void AntiCheeseCannotBypassClosedGatesOrSingleEchoOrVaultFloor()
        {
            // 1. Run, jump, and dash into closed gates without echoes
            GameEngine e1 = CreateMirrorEngine();
            List<InputFrame> log1 = new List<InputFrame>();
            List<GameEvent> ev1 = new List<GameEvent>();
            MoveToX(e1, log1, ev1, 22.0f, 300);
            JumpAndLand(e1, log1, ev1, 1f, 26.5f, 30.0f, 12, 160, "WestHop", holdJump: true);
            MoveToX(e1, log1, ev1, 49.5f, 400);
            for (int i = 0; i < 60; i++)
            {
                WorldView v = e1.GetWorldView();
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                input.JumpPressed = (i == 0);
                input.JumpHeld = i < 20;
                input.DashPressed = (i == 12);
                Step(e1, input, log1, ev1);
            }
            Assert.Less(CenterX(e1.GetWorldView().Player), 51.0f, "Player must not pass closed twin gates without echoes");

            // 2. Record only ONE echo on valve0, stand on valve1, then jump-dash toward seal0/seal1
            GameEngine e2 = CreateMirrorEngine();
            List<InputFrame> log2 = new List<InputFrame>();
            List<GameEvent> ev2 = new List<GameEvent>();
            MoveToX(e2, log2, ev2, 22.0f, 300);
            JumpAndLand(e2, log2, ev2, 1f, 26.5f, 30.0f, 12, 160, "WestHop2", holdJump: true);
            MoveToX(e2, log2, ev2, 41.5f, 400);

            InputFrame q = InputFrame.CreateEmpty(e2.GetWorldView().Tick);
            q.EchoPressed = true;
            Step(e2, q, log2, ev2);
            Idle(e2, 240, log2, ev2);
            q = InputFrame.CreateEmpty(e2.GetWorldView().Tick);
            q.EchoPressed = true;
            Step(e2, q, log2, ev2);

            MoveToX(e2, log2, ev2, 46.5f, 180);
            for (int i = 0; i < 90; i++)
            {
                WorldView v = e2.GetWorldView();
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                input.JumpPressed = (i == 22);
                input.JumpHeld = (i >= 22 && i < 42);
                input.DashPressed = (i == 10);
                Step(e2, input, log2, ev2);
            }
            Assert.Less(CenterX(e2.GetWorldView().Player), 52.0f, "Single echo must not allow dashing past closing seal1");
        }

        [Test]
        public void WestAndEastMirrorBackLoopsAreEnterableAndEscapable()
        {
            GameEngine engine = CreateMirrorEngine();
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // West mirror-back corridor: drop through R12(15..18) -> R15 -> climb back up R14(29..32) -> R12
            MoveToX(engine, log, events, 17.0f, 300);
            DropThroughOneWay(engine, log, events, 14, 80, "WestToR14");
            DropThroughOneWay(engine, log, events, 16, 80, "WestToR16");
            MoveToX(engine, log, events, 30.5f, 300);
            JumpAndLand(engine, log, events, 0f, 29.0f, 32.5f, 14, 120, "WestClimbR14");
            JumpAndLand(engine, log, events, 0f, 29.0f, 32.5f, 12, 120, "WestClimbR12");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);
            Assert.AreEqual(3, engine.GetWorldView().Player.Hp);

            // Cross central interlock with double echo
            RecordDoubleEchoAndCrossTwinGates(engine, log, events);

            // Bypass Beat 1 spikes via R09(56..60) and land on R12(65..67)
            MoveToX(engine, log, events, 54.8f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 56.5f, 60.2f, 9, 140, "Beat1ToR09", holdJump: true);
            MoveToX(engine, log, events, 60.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 65.2f, 67.8f, 12, 180, "Beat1ToEastGrate", holdJump: false);

            // East mirror-back corridor: drop through R12(65..68) underneath dojo-drone & forge-guard
            MoveToX(engine, log, events, 66.8f, 120, 0.2f);
            DropThroughOneWay(engine, log, events, 14, 80, "EastToR14");
            DropThroughOneWay(engine, log, events, 16, 80, "EastToR16");

            // Confirm player is NOT jammed deep in the east mirror-back corridor
            WorldView subView = engine.GetWorldView();
            Assert.AreEqual(0, subView.Player.JamTicks, "East mirror-back corridor must stay outside Jammer vertical range");

            MoveToX(engine, log, events, 80.5f, 300);
            JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 14, 120, "EastClimbR14");
            JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 12, 120, "EastClimbR12");

            WorldView emerged = engine.GetWorldView();
            Assert.GreaterOrEqual(CenterX(emerged.Player), 79.0f);
            Assert.AreEqual(12.0f, FootY(emerged.Player), 0.15f);
            Assert.AreEqual(0, emerged.DeathCount);
            TestContext.WriteLine(string.Format(
                "MirrorBackLoops OK: emerged x={0:F2}, footY={1:F2}, hp={2}, deaths={3}",
                CenterX(emerged.Player), FootY(emerged.Player), emerged.Player.Hp, emerged.DeathCount));
        }

        [Test]
        public void MainlineDoubleEchoSkipCopperClearsStage()
        {
            GameEngine engine = CreateMirrorEngine();
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Calm entry -> West mirror-back bypass -> Central interlock
            MoveToX(engine, log, events, 17.0f, 300);
            DropThroughOneWay(engine, log, events, 14, 80, "WestDrop1");
            DropThroughOneWay(engine, log, events, 16, 80, "WestDrop2");
            MoveToX(engine, log, events, 30.5f, 300);
            JumpAndLand(engine, log, events, 0f, 29.0f, 32.5f, 14, 120, "WestUp1");
            JumpAndLand(engine, log, events, 0f, 29.0f, 32.5f, 12, 120, "WestUp2");

            RecordDoubleEchoAndCrossTwinGates(engine, log, events);

            // Beat 1: skip Copper, ride R09(56..60) -> R12(65..67) -> East mirror-back bypass under stalker
            MoveToX(engine, log, events, 54.8f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 56.5f, 60.2f, 9, 140, "ToR09", holdJump: true);
            MoveToX(engine, log, events, 60.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 65.2f, 67.8f, 12, 180, "ToEastGrate", holdJump: false);
            MoveToX(engine, log, events, 66.8f, 120, 0.2f);
            DropThroughOneWay(engine, log, events, 14, 80, "EastDrop1");
            DropThroughOneWay(engine, log, events, 16, 80, "EastDrop2");
            MoveToX(engine, log, events, 80.5f, 300);
            JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 14, 120, "EastUp1");
            JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 12, 120, "EastUp2");

            // Cross SEAM-04 broken bridge (87..90) to Goal balcony (91..95)
            MoveToX(engine, log, events, 85.8f, 200, 0.25f);
            JumpAndLand(engine, log, events, 1f, 91.0f, 95.5f, 12, 160, "CrossBrokenBridge", holdJump: true, dashAtTick: 12);

            for (int i = 0; i < 120 && !engine.GetWorldView().Cleared; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
                input.MoveX = 1f;
                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, "Mainline should clear mirror! x=" + CenterX(end.Player) + " y=" + FootY(end.Player));
            Assert.IsFalse(end.MemoryTaken, "Optional Copper relic should be skipped on mainline");
            Assert.AreEqual(0, end.DeathCount);
            TestContext.WriteLine(string.Format(
                "Mainline OK: time={0:F2}s, ticks={1}, deaths={2}, rank={3}, memTaken={4}",
                end.ElapsedSec, end.Tick, end.DeathCount, end.Rank, end.MemoryTaken));
        }

        [Test]
        public void UpperCopperVaultOpensAndGrantsRelicThenClears()
        {
            GameEngine engine = CreateMirrorEngine();
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            MoveToX(engine, log, events, 22.0f, 300);
            JumpAndLand(engine, log, events, 1f, 26.5f, 30.0f, 12, 160, "WestJumpOverSpikes", holdJump: true);
            RecordDoubleEchoAndCrossTwinGates(engine, log, events);

            // Ascend R09(56..60) -> R07(62..73) directly in front of Copper(74, 5)
            MoveToX(engine, log, events, 54.8f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 56.5f, 60.2f, 9, 140, "CopperR09", holdJump: true);
            MoveToX(engine, log, events, 59.8f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 62.2f, 66.0f, 7, 160, "CopperR07", holdJump: true);
            MoveToX(engine, log, events, 73.2f, 240, 0.2f);

            // Slash right to break Copper(74, 5..6) seal
            InputFrame slash = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            slash.MoveX = 1f;
            slash.SlashPressed = true;
            Step(engine, slash, log, events);
            Idle(engine, 16, log, events);
            Assert.IsTrue(engine.GetWorldView().CacheOpen, "Copper(74,5) seal should open after right slash");

            // Step into sealed vault onto solid R07(74..81 #) to pick up relic at x=76..77.5
            MoveToX(engine, log, events, 77.0f, 160, 0.25f);
            Assert.IsTrue(engine.GetWorldView().MemoryTaken, "Relic inside Copper vault should be collected");

            // Return left, drop down to east mirror-back exit, cross SEAM-04 broken bridge to G(94, 11)
            MoveToX(engine, log, events, 73.2f, 160, 0.25f);
            DropThroughOneWay(engine, log, events, 12, 180, "VaultDropToR12");
            // Handle either side of stalker: head right safely across bridge
            if (CenterX(engine.GetWorldView().Player) < 82.0f)
            {
                if (FootY(engine.GetWorldView().Player) < 15.5f)
                {
                    DropThroughOneWay(engine, log, events, 16, 120, "PostVaultDropToR16");
                }
                MoveToX(engine, log, events, 80.5f, 300);
                JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 14, 120, "PostVaultUp1");
                JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 12, 120, "PostVaultUp2");
            }
            MoveToX(engine, log, events, 85.8f, 360, 0.25f);
            JumpAndLand(engine, log, events, 1f, 91.0f, 95.5f, 12, 160, "VaultCrossBridge", holdJump: true, dashAtTick: 12);

            for (int i = 0; i < 120 && !engine.GetWorldView().Cleared; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
                input.MoveX = 1f;
                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, "Copper vault route should clear mirror");
            Assert.IsTrue(end.MemoryTaken, "MemoryTaken must remain true at clear");
            TestContext.WriteLine(string.Format(
                "CopperVault OK: time={0:F2}s, ticks={1}, deaths={2}, rank={3}, memTaken={4}",
                end.ElapsedSec, end.Tick, end.DeathCount, end.Rank, end.MemoryTaken));
        }

        [Test]
        public void BrokenBridgeRecoveryLedgeCatchesFallAndReachesGoal()
        {
            GameEngine engine = CreateMirrorEngine();
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            MoveToX(engine, log, events, 17.0f, 300);
            DropThroughOneWay(engine, log, events, 14, 80, "W1");
            DropThroughOneWay(engine, log, events, 16, 80, "W2");
            MoveToX(engine, log, events, 30.5f, 300);
            JumpAndLand(engine, log, events, 0f, 29.0f, 32.5f, 14, 120, "WU1");
            JumpAndLand(engine, log, events, 0f, 29.0f, 32.5f, 12, 120, "WU2");
            RecordDoubleEchoAndCrossTwinGates(engine, log, events);

            MoveToX(engine, log, events, 54.8f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 56.5f, 60.2f, 9, 140, "R09B", holdJump: true);
            MoveToX(engine, log, events, 60.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 65.2f, 67.8f, 12, 180, "EG", holdJump: false);
            MoveToX(engine, log, events, 66.8f, 120, 0.2f);
            DropThroughOneWay(engine, log, events, 14, 80, "ED1");
            DropThroughOneWay(engine, log, events, 16, 80, "ED2");
            MoveToX(engine, log, events, 80.5f, 300);
            JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 14, 120, "EU1");
            JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 12, 120, "EU2");

            // Intentionally walk off broken bridge lip x=86 into gap x=87..90 -> caught by R14(86..92) safety truss!
            MoveToXAirAware(engine, log, events, 88.5f, 180, 0.3f);
            for (int i = 0; i < 60 && !engine.GetWorldView().Player.Grounded; i++)
            {
                Idle(engine, 1, log, events);
            }
            WorldView caught = engine.GetWorldView();
            Assert.AreEqual(14.0f, FootY(caught.Player), 0.15f, "Broken bridge gap must catch player on safety truss R14");
            Assert.AreEqual(0, caught.DeathCount, "Falling into broken bridge gap must not kill player");

            // Climb back up to east lip R12(91..92) and clear G(94, 11)
            MoveToX(engine, log, events, 91.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, 0f, 90.8f, 92.8f, 12, 120, "RecoverFromBridgeTruss");
            for (int i = 0; i < 120 && !engine.GetWorldView().Cleared; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
                input.MoveX = 1f;
                Step(engine, input, log, events);
            }
            Assert.IsTrue(engine.GetWorldView().Cleared, "Should clear after recovering from SEAM-04 broken bridge");
        }

        [Test]
        public void DeliberateSpikeFailureRespawnsAtCheckpointAndClears()
        {
            GameEngine engine = CreateMirrorEngine();
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Reach central interlock & activate rest44(44, 11)
            MoveToX(engine, log, events, 17.0f, 300);
            DropThroughOneWay(engine, log, events, 14, 80, "WF1");
            DropThroughOneWay(engine, log, events, 16, 80, "WF2");
            MoveToX(engine, log, events, 30.5f, 300);
            JumpAndLand(engine, log, events, 0f, 29.0f, 32.5f, 14, 120, "WFU1");
            JumpAndLand(engine, log, events, 0f, 29.0f, 32.5f, 12, 120, "WFU2");
            RecordDoubleEchoAndCrossTwinGates(engine, log, events);

            // Deliberately walk into Beat 1 spikes ^^^(57..59, 11) until dead (DeathCount == 1)
            int safety = 0;
            while (engine.GetWorldView().DeathCount == 0 && safety < 420)
            {
                WorldView wv = engine.GetWorldView();
                InputFrame input = InputFrame.CreateEmpty(wv.Tick);
                float cx = CenterX(wv.Player);
                input.MoveX = cx < 58.2f ? 1f : cx > 58.8f ? -1f : 0f;
                Step(engine, input, log, events);
                safety++;
            }
            Assert.AreEqual(1, engine.GetWorldView().DeathCount, "Deliberate spike walk should trigger death");

            // Wait for respawn at rest44(44, 11)
            int waitRespawn = 0;
            while (!engine.GetWorldView().Player.Alive && waitRespawn < 120)
            {
                Idle(engine, 1, log, events);
                waitRespawn++;
            }
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive, "Player should respawn alive");
            Assert.That(CenterX(respawned.Player), Is.InRange(43.0f, 46.0f), "Should respawn at checkpoint rest44(44,11)");

            // Recover: re-record double echo, cross gate, take upper bypass + east mirror-back + bridge -> G(94, 11)
            RecordDoubleEchoAndCrossTwinGates(engine, log, events);
            MoveToX(engine, log, events, 54.8f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 56.5f, 60.2f, 9, 140, "RecR09", holdJump: true);
            MoveToX(engine, log, events, 60.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 65.2f, 67.8f, 12, 180, "RecEG", holdJump: false);
            MoveToX(engine, log, events, 66.8f, 120, 0.2f);
            DropThroughOneWay(engine, log, events, 14, 80, "RecED1");
            DropThroughOneWay(engine, log, events, 16, 80, "RecED2");
            MoveToX(engine, log, events, 80.5f, 300);
            JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 14, 120, "RecEU1");
            JumpAndLand(engine, log, events, 0f, 79.0f, 82.5f, 12, 120, "RecEU2");
            MoveToX(engine, log, events, 85.8f, 200, 0.25f);
            JumpAndLand(engine, log, events, 1f, 91.0f, 95.5f, 12, 160, "RecBridge", holdJump: true, dashAtTick: 12);

            for (int i = 0; i < 120 && !engine.GetWorldView().Cleared; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
                input.MoveX = 1f;
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.IsTrue(end.Cleared, "Should clear after deliberate spike death and respawn recovery");
            Assert.AreEqual(1, end.DeathCount);
            TestContext.WriteLine(string.Format(
                "FailureRecovery OK: time={0:F2}s, ticks={1}, deaths={2}, rank={3}",
                end.ElapsedSec, end.Tick, end.DeathCount, end.Rank));
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("mirror");
            const int ticks = 480;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 120) f.MoveX = 1f;
                else if (t < 240) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 60 || t == 160 || t == 300) f.JumpPressed = true;
                if ((t >= 60 && t < 85) || (t >= 160 && t < 185) || (t >= 300 && t < 325)) f.JumpHeld = true;
                if (t == 140) f.SlashPressed = true;
                if (t == 220 || t == 350) f.DashPressed = true;
                if (t == 180 || t == 210 || t == 320 || t == 360) f.EchoPressed = true;
                if (t == 400) f.CancelEcho = true;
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
