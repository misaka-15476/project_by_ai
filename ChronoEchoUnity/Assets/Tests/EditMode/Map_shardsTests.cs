using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_shardsTests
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

        private static bool NearStoryAnchor(PlayerView p, float ax, float ay)
        {
            return Math.Abs((p.X + p.W * 0.5f) / Tile - ax) < 2.6f &&
                   Math.Abs((p.Y + p.H) / Tile - ay) < 3.5f;
        }

        private static EnemyView FindEnemy(WorldView v, string id)
        {
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                if (v.Enemies[i].Id == id) return v.Enemies[i];
            }
            return null;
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
            float startRow = FootY(engine.GetWorldView().Player);
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (i > 4 && v.Player.Grounded && Math.Abs(FootY(v.Player) - targetFootRow) < 0.2f)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                bool stillOnStart = Math.Abs(FootY(v.Player) - startRow) < 0.2f;
                if (i < 4 || (stillOnStart && i % 16 < 3))
                {
                    input.MoveY = 1f;
                    input.JumpPressed = (i == 0) || (stillOnStart && i % 16 == 0);
                    input.JumpHeld = input.JumpPressed;
                }
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "DropThroughOneWay({0:F1}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}",
                targetFootRow, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive));
        }

        private static void SlashDir(GameEngine engine, List<InputFrame> log, List<GameEvent> events, float mx, float my, int waitAfter = 18)
        {
            InputFrame f = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            f.MoveX = mx;
            f.MoveY = my;
            f.SlashPressed = true;
            Step(engine, f, log, events);
            WaitTicks(engine, log, events, waitAfter);
        }

        private static void AdvanceToObservationDeck(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            // Entry safe walkway -> hop Trench 1 (11..13)
            MoveToX(engine, log, events, 10.4f, 300, 0.25f);
            JumpAndLand(engine, log, events, 1f, 14.2f, 20.8f, 12, 150, "HopTrench1->Pier1");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount, "Must not die on Trench 1.");

            // Hop Trench 2 (22..25)
            MoveToX(engine, log, events, 21.4f, 240, 0.25f);
            JumpAndLand(engine, log, events, 1f, 26.2f, 28.0f, 12, 150, "HopTrench2->Pier2");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount, "Must not die on Trench 2.");

            // Hop straight up onto splinter rail R09(27..32) above the raised kerb
            MoveToX(engine, log, events, 26.8f, 180, 0.25f);
            JumpAndLand(engine, log, events, 1f, 27.2f, 32.8f, 9, 120, "Pier2->SplinterR09", true, -1, 1f, 0f, true);

            // Sail right over Trench 3 (35..36) onto observation deck (37..49)
            MoveToX(engine, log, events, 32.5f, 180, 0.25f);
            JumpAndLand(engine, log, events, 1f, 37.2f, 43.0f, 12, 150, "R09->ObsDeck");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount, "Must not die on Trench 3.");

            // Activate checkpoint rest44(44,11)
            MoveToX(engine, log, events, 44.5f, 240, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must activate.");
        }

        private static void RunUnderBridgeAndClimbToXiaozhou(GameEngine engine, List<InputFrame> log, List<GameEvent> events, out bool sawJamZero)
        {
            sawJamZero = true;
            // Drop through west fault shaft (50..55) to rescue alcove floor R18
            MoveToX(engine, log, events, 52.5f, 240, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 14f);
            DropThroughOneWay(engine, log, events, 90, 16f);
            DropThroughOneWay(engine, log, events, 90, 18f);

            // Walk safely under solid bridge slab R12(64..75) to east shaft (76..80)
            for (int i = 0; i < 600; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.JamTicks > 0) sawJamZero = false;
                if (CenterX(v.Player) >= 77.7f && v.Player.Grounded) break;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.GreaterOrEqual(CenterX(engine.GetWorldView().Player), 77.0f, "Must reach east rescue shaft on R18.");
            Assert.AreEqual(18f, FootY(engine.GetWorldView().Player), 0.2f);

            // Climb east shaft: R18 -> R16 -> R14 -> R12 (Xiaozhou(78,12))
            JumpAndLand(engine, log, events, 0f, 76.1f, 80.9f, 16, 90, "EastShaft->R16", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 76.1f, 80.9f, 14, 90, "EastShaft->R14", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 76.1f, 80.9f, 12, 90, "EastShaft->R12(Xiaozhou)", true, -1, 1f, 0f, true);
        }

        private static bool RunEastToGoal(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            for (int i = 0; i < 600; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return true;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 94.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }
            return engine.GetWorldView().Cleared;
        }

        private static void FightEnemyUntilDead(GameEngine engine, List<InputFrame> log, List<GameEvent> events, string enemyId, int maxTicks, float preferRangeX = 1.0f)
        {
            int lastSlash = -100;
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                EnemyView e = FindEnemy(v, enemyId);
                Assert.NotNull(e, "Enemy missing: " + enemyId);
                if (!e.Alive) return;

                float px = CenterX(v.Player);
                float py = (v.Player.Y + v.Player.H * 0.5f) / Tile;
                float ex = (e.X + e.W * 0.5f) / Tile;
                float ey = (e.Y + e.H * 0.5f) / Tile;
                float dx = ex - px;
                float dy = ey - py;

                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                if (Math.Abs(dx) > preferRangeX)
                {
                    f.MoveX = dx > 0f ? 1f : -1f;
                }
                else
                {
                    // Face target and slash when close
                    f.MoveX = dx >= 0f ? 1f : -1f;
                    if (dy < -0.6f)
                    {
                        f.MoveY = -1f;
                        if (Math.Abs(dy) > 1.2f && v.Player.Grounded)
                        {
                            f.JumpPressed = true;
                            f.JumpHeld = true;
                        }
                    }
                    if (Math.Abs(dx) <= 1.8f && Math.Abs(dy) <= 1.6f && v.Player.SlashTimer <= 0f && i - lastSlash >= 26)
                    {
                        f.SlashPressed = true;
                        lastSlash = i;
                    }
                }
                if (v.Player.Hp == 1 && !v.Player.Alive)
                {
                    Assert.Fail("Player died while fighting " + enemyId);
                }
                Step(engine, f, log, events);
            }
            WorldView end = engine.GetWorldView();
            EnemyView ee = FindEnemy(end, enemyId);
            Assert.Fail(string.Format(
                "FightEnemyUntilDead({0}) timed out: enemyAlive={1} hp={2} pos=({3:F2},{4:F2}) player=({5:F2},{6:F2}) hp={7}",
                enemyId, ee.Alive, ee.Hp, (ee.X + ee.W * 0.5f) / Tile, (ee.Y + ee.H * 0.5f) / Tile,
                CenterX(end.Player), FootY(end.Player), end.Player.Hp));
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("shards");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("shards");
            LevelData b = MapLibrary.Build("shards");

            // Fresh independent instances
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Enemies, b.Enemies);
            Assert.AreNotSame(a.Hints, b.Hints);

            // Strict LevelValidator check
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract: MUST stay 98x20 for EastRingTests
            Assert.AreEqual("shards", a.Id);
            Assert.AreEqual(98, a.Width);
            Assert.AreEqual(20, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(94, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 94, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 94, 12));

            // Entry (x=1..10) & exit runway (x=81..95) free of spikes
            for (int tx = 1; tx <= 10; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11));
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 12));
            }
            for (int tx = 81; tx <= 95; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11));
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 12));
            }

            // Story anchor Xiaozhou(78,12) unburied and spike-free
            for (int tx = 76; tx <= 80; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11), "Xiaozhou zone must have no spikes.");
                Assert.AreNotEqual(TileType.Solid, TileAt(a, tx, 11), "Xiaozhou standing headroom must be open.");
                Assert.AreEqual(TileType.OneWay, TileAt(a, tx, 12), "Xiaozhou stands on climbable east rescue shaft grate.");
            }

            // Plates / Gates contract: none
            Assert.AreEqual(0, a.Plates.Count);
            Assert.AreEqual(0, a.Gates.Count);

            // Checkpoints on solid R12
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest44" && c.Tx == 44 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest72" && c.Tx == 72 && c.Ty == 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 44, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 72, 12), "rest72 must sit on solid floor.");

            // Enemies contract
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "dojo-drone" && e.Kind == EnemyKind.Turret && e.Tx == 68 && e.Ty == 8));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "watch" && e.Kind == EnemyKind.Turret && e.Tx == 77 && e.Ty == 6));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "outrider" && e.Kind == EnemyKind.Stalker && e.Tx == 70 && e.Ty == 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 70, 12), "outrider must spawn on solid floor.");

            // Copper vault synchronized with MapLibrary.Copper(6) and sealed on top, back, and bottom
            GridPos copper = MapLibrary.Copper(6);
            Assert.AreEqual(86, copper.Tx);
            Assert.AreEqual(3, copper.Ty);
            Assert.AreEqual(copper.Tx, ChapterRun.CacheAnchor(6).Tx);
            Assert.AreEqual(copper.Ty, ChapterRun.CacheAnchor(6).Ty);
            for (int tx = 86; tx <= 93; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 2), "Copper vault ceiling must be solid.");
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 5), "Copper vault floor must be solid to prevent jump-through cheese.");
            }
            Assert.AreEqual(TileType.Solid, TileAt(a, 93, 3));
            Assert.AreEqual(TileType.Solid, TileAt(a, 93, 4));
            Assert.AreEqual(TileType.Empty, TileAt(a, 86, 3));
            Assert.AreEqual(TileType.Empty, TileAt(a, 86, 4));

            // Sightlines, shield slabs & jammer coverage
            RaycastHit lookoutToDrone = Physics2D.RaycastWorld(a, null, 54.5f * Tile, 7.5f * Tile, 68.5f * Tile, 8.5f * Tile);
            Assert.IsFalse(lookoutToDrone.Hit, "High lookout(54,7) must have clear sightline to dojo-drone(68,8).");
            Assert.IsFalse(GameWorld.InsideJammer((54.5f - 68.5f) * Tile, (7.5f - 8.5f) * Tile), "Lookout must stay outside jam radius.");

            Assert.IsTrue(GameWorld.InsideJammer(0f, (11.5f - 8.5f) * Tile), "Main bridge R11 beneath drone is inside jam radius.");
            Assert.IsFalse(GameWorld.InsideJammer(0f, (17.5f - 8.5f) * Tile), "Under-bridge floor R18 must be outside jam radius.");
            Assert.IsFalse(GameWorld.InsideJammer(0f, (15.5f - 8.5f) * Tile), "Under-bridge bunk R16 must be outside jam radius.");

            RaycastHit droneToAlcove = Physics2D.RaycastWorld(a, null, 68.5f * Tile, 8.5f * Tile, 68.5f * Tile, 17.5f * Tile);
            Assert.IsTrue(droneToAlcove.Hit, "Solid center slab R12(64..75) must shield rescue alcove from dojo-drone.");

            RaycastHit watchToXiaozhou = Physics2D.RaycastWorld(a, null, 77.5f * Tile, 6.5f * Tile, 78.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(watchToXiaozhou.Hit, "Solid deck R08(75..78) must shield Xiaozhou from watch.");

            RaycastHit watchToRest72 = Physics2D.RaycastWorld(a, null, 77.5f * Tile, 6.5f * Tile, 72.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(watchToRest72.Hit, "Solid deck R08(75..78) must shield checkpoint rest72 from watch.");
        }

        [Test]
        public void AntiCheeseCannotEnterCopperVaultWithoutSlashingSeal()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Teleport-free real traversal to exit runway directly underneath Copper vault
            AdvanceToObservationDeck(engine, log, events);
            bool sawJamZero;
            RunUnderBridgeAndClimbToXiaozhou(engine, log, events, out sawJamZero);

            // 1. Try jumping upward through solid R05(86..93) floor underneath vault
            MoveToX(engine, log, events, 88.5f, 240, 0.3f);
            float minFootY = FootY(engine.GetWorldView().Player);
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                if (i == 0 || i == 60) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (v.Player.Vy < 0f) { f.JumpHeld = true; }
                Step(engine, f, log, events);
                minFootY = Math.Min(minFootY, FootY(engine.GetWorldView().Player));
            }
            Assert.Greater(minFootY, 6.0f, "Solid vault floor R05(86..93) must block jump-through from below.");
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);

            // 2. Climb east flank stair up to R05(82..85) and try running/dashing past closed Copper(86,3)
            MoveToX(engine, log, events, 83.0f, 180, 0.3f);
            JumpAndLand(engine, log, events, 0f, 80.2f, 85.8f, 10, 120, "R12->R10", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 80.2f, 84.8f, 8, 120, "R10->R08", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, -1f, 79.2f, 82.8f, 6, 120, "R08->R06", true, -1, -1f, 0f, true);
            JumpAndLand(engine, log, events, 1f, 82.2f, 85.2f, 5, 120, "R06->CopperApproachR05", true, -1, 1f, 0f, true);

            float maxX = 0f;
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 30) { f.JumpPressed = true; f.JumpHeld = true; }
                if (i == 42) { f.DashPressed = true; f.MoveX = 1f; }
                Step(engine, f, log, events);
                maxX = Math.Max(maxX, CenterX(engine.GetWorldView().Player));
            }
            Assert.Less(maxX, 86.0f, "Closed Copper(86,3) must block running, jumping, and dashing into the vault.");
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);
        }

        [Test]
        public void MainlineSkipXiaozhouEnemiesAndCopperClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            AdvanceToObservationDeck(engine, log, events);

            // Visit the risk-free upper lookout perch R08(51..57) to observe jammer range
            MoveToX(engine, log, events, 48.0f, 180, 0.3f);
            JumpAndLand(engine, log, events, 0f, 46.2f, 50.8f, 10, 90, "ObsDeck->R10", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 1f, 51.2f, 56.5f, 8, 90, "R10->LookoutR08");
            Assert.AreEqual(0, engine.GetWorldView().Player.JamTicks, "Lookout perch must never be jammed.");

            // Drop back down onto west drop grating R12(50..55)
            DropThroughOneWay(engine, log, events, 90, 12f);

            // Bypass jammer + outrider via under-bridge rescue alcove and emerge at Xiaozhou(78,12)
            bool sawJamZero;
            RunUnderBridgeAndClimbToXiaozhou(engine, log, events, out sawJamZero);
            Assert.IsTrue(sawJamZero, "Under-bridge rescue route must never suffer jam pulse.");
            Assert.IsTrue(NearStoryAnchor(engine.GetWorldView().Player, 78f, 12f), "Must reach Xiaozhou(78,12) proximity.");

            // Skip Xiaozhou, skip combat, skip Copper vault -> straight to Goal(94,11)
            bool cleared = RunEastToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline-SkipAll] cleared={0} ticks={1} sec={2:F2}s deaths={3} memTaken={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.MemoryTaken, end.Rank));

            Assert.IsTrue(cleared, string.Format("Mainline failed to clear (x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(end.MemoryTaken);
        }

        [Test]
        public void CombatRouteKillJammerFirstThenOutrider()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            AdvanceToObservationDeck(engine, log, events);
            bool sawJamZero;
            RunUnderBridgeAndClimbToXiaozhou(engine, log, events, out sawJamZero);

            // Climb east flank up to signal tower deck R08(75..78) behind dojo-drone(68,8)
            MoveToX(engine, log, events, 82.0f, 180, 0.3f);
            JumpAndLand(engine, log, events, 0f, 80.2f, 85.8f, 10, 120, "Flank->R10", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 80.2f, 84.8f, 8, 120, "Flank->R08", true, -1, 1f, 0f, true);
            // Hop west across 1-tile gap onto solid shield deck R08(75..78)
            MoveToX(engine, log, events, 80.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, -1f, 75.2f, 78.8f, 8, 120, "R08East->ShieldDeck");
            // Step up onto R07(71..74) then down onto R09(65..70) right behind dojo-drone(68,8)
            JumpAndLand(engine, log, events, -1f, 71.2f, 74.8f, 7, 130, "ShieldDeck->R07", true, -1, -1f, 0f, true);
            JumpAndLand(engine, log, events, -1f, 65.2f, 70.8f, 9, 130, "R07->DroneDeckR09", true, -1, -1f, 0f, true);

            // Dismantle dojo-drone FIRST while outrider is still alive
            Assert.IsTrue(FindEnemy(engine.GetWorldView(), "outrider").Alive, "outrider must still be alive before killing dojo-drone.");
            FightEnemyUntilDead(engine, log, events, "dojo-drone", 600, 1.0f);
            Assert.IsFalse(FindEnemy(engine.GetWorldView(), "dojo-drone").Alive);
            Assert.IsTrue(FindEnemy(engine.GetWorldView(), "outrider").Alive, "Kill-jammer-first route must keep outrider alive when drone falls.");

            // Now drop to central slab R12(64..75) and defeat outrider
            WaitTicks(engine, log, events, 20);
            DropThroughOneWay(engine, log, events, 180, 12f);
            FightEnemyUntilDead(engine, log, events, "outrider", 600, 1.0f);
            Assert.IsFalse(FindEnemy(engine.GetWorldView(), "outrider").Alive);

            // Both blocking enemies for Xiaozhou are now eliminated -> proceed to exit
            bool cleared = RunEastToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Combat-JammerFirst] cleared={0} ticks={1} sec={2:F2}s deaths={3} killed={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.EnemiesKilled, end.Rank));
            Assert.IsTrue(cleared);
            Assert.GreaterOrEqual(end.EnemiesKilled, 2);
        }

        [Test]
        public void CombatRouteKillOutriderFirstThenJammer()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            AdvanceToObservationDeck(engine, log, events);

            // Jump straight across the 4-tile fault gap (56..59) onto main bridge R12(60..63) -> R12(64..75)
            MoveToX(engine, log, events, 55.2f, 240, 0.3f);
            JumpAndLand(engine, log, events, 1f, 60.2f, 64.5f, 12, 100, "FaultJump->Bridge", true, 12, 1f, 0f, false);

            // Fight and kill outrider FIRST while dojo-drone is still alive
            Assert.IsTrue(FindEnemy(engine.GetWorldView(), "dojo-drone").Alive, "dojo-drone must still be alive before killing outrider.");
            FightEnemyUntilDead(engine, log, events, "outrider", 600, 1.0f);
            Assert.IsFalse(FindEnemy(engine.GetWorldView(), "outrider").Alive);
            Assert.IsTrue(FindEnemy(engine.GetWorldView(), "dojo-drone").Alive, "Kill-outrider-first route must keep drone alive when outrider falls.");

            // Climb west step R10(60..63) -> step to right edge x=63.2 to clear dojo-drone's aimed shot -> R09(65..70)
            MoveToX(engine, log, events, 62.0f, 360, 0.35f);
            JumpAndLand(engine, log, events, 0f, 60.2f, 63.8f, 10, 90, "Bridge->R10", true, -1, 1f, 0f, true);
            MoveToX(engine, log, events, 63.2f, 60, 0.15f);
            JumpAndLand(engine, log, events, 1f, 65.2f, 70.5f, 9, 90, "R10->DroneDeckR09");

            FightEnemyUntilDead(engine, log, events, "dojo-drone", 600, 1.0f);
            Assert.IsFalse(FindEnemy(engine.GetWorldView(), "dojo-drone").Alive);

            // Drop back down and clear Goal(94,11)
            WaitTicks(engine, log, events, 30);
            MoveToX(engine, log, events, 68.0f, 120, 0.4f);
            DropThroughOneWay(engine, log, events, 120, 12f);
            bool cleared = RunEastToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Combat-OutriderFirst] cleared={0} ticks={1} sec={2:F2}s deaths={3} killed={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.EnemiesKilled, end.Rank));
            Assert.IsTrue(cleared);
            Assert.GreaterOrEqual(end.EnemiesKilled, 2);
        }

        [Test]
        public void UpperTowerCopperVaultOpensAndGrantsRelicThenClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            AdvanceToObservationDeck(engine, log, events);
            bool sawJamZero;
            RunUnderBridgeAndClimbToXiaozhou(engine, log, events, out sawJamZero);

            // Ascend east flank stair to Copper vault approach R05(82..85)
            MoveToX(engine, log, events, 82.0f, 180, 0.3f);
            JumpAndLand(engine, log, events, 0f, 80.2f, 85.8f, 10, 120, "ExitDeck->R10", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 80.2f, 84.8f, 8, 120, "R10->R08", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, -1f, 79.2f, 82.8f, 6, 120, "R08->R06", true, -1, -1f, 0f, true);
            JumpAndLand(engine, log, events, 1f, 82.2f, 85.2f, 5, 120, "R06->CopperApproachR05", true, -1, 1f, 0f, true);

            // Stand next to closed Copper(86,3) and slash right
            MoveToX(engine, log, events, 85.0f, 150, 0.25f);
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);

            SlashDir(engine, log, events, 1f, 0f, 18);
            Assert.IsTrue(engine.GetWorldView().CacheOpen, "Slashing Copper(86,3) must shatter the seal.");

            // Walk into opened vault on solid floor R05(86..93) and pick up relic
            MoveToX(engine, log, events, 88.8f, 150, 0.3f);
            Assert.IsTrue(engine.GetWorldView().MemoryTaken, "Stepping into opened vault must grant memory relic.");

            // Retreat left away from Copper solid edge (86) and drop down R05 -> R06 -> R08 -> R10 -> R12 -> Goal(94,11)
            MoveToX(engine, log, events, 83.2f, 150, 0.3f);
            DropThroughOneWay(engine, log, events, 120, 6f);
            DropThroughOneWay(engine, log, events, 120, 8f);
            DropThroughOneWay(engine, log, events, 120, 10f);
            DropThroughOneWay(engine, log, events, 120, 12f);

            bool cleared = RunEastToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[CopperRoute] cleared={0} ticks={1} sec={2:F2}s deaths={3} memTaken={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.MemoryTaken, end.Rank));
            Assert.IsTrue(cleared);
            Assert.IsTrue(end.MemoryTaken);
        }

        [Test]
        public void DeliberateSpikeFailureRespawnsAtCheckpointAndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            AdvanceToObservationDeck(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must be active.");

            // Deliberately walk west into Trench 3 spikes R12(35..36) until death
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
                if (cx > 36.2f) f.MoveX = -1f;
                else if (cx < 35.6f) f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Walking into Trench 3 spikes(35..36,12) must kill the player.");

            // Wait for checkpoint respawn at rest44(44,11)
            WaitTicks(engine, log, events, 90);
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive, "Player must respawn alive.");
            Assert.GreaterOrEqual(CenterX(respawned.Player), 43.0f);
            Assert.LessOrEqual(CenterX(respawned.Player), 45.5f);

            // Recover cleanly via under-bridge rescue alcove and clear stage
            bool sawJamZero;
            RunUnderBridgeAndClimbToXiaozhou(engine, log, events, out sawJamZero);
            bool cleared = RunEastToGoal(engine, log, events);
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
            LevelData level = MapLibrary.Build("shards");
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

        [Test]
        public void RouteShardsR3FileReplaysOutriderFirstAndClears()
        {
            string routePath = null;
            string[] candidates = new[]
            {
                System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "Assets", "Scripts", "Core", "Maps", "shards", "route_shards_R3.txt"),
                System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "ChronoEchoUnity", "Assets", "Scripts", "Core", "Maps", "shards", "route_shards_R3.txt"),
                System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Assets", "Scripts", "Core", "Maps", "shards", "route_shards_R3.txt"),
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                string full = System.IO.Path.GetFullPath(candidates[i]);
                if (System.IO.File.Exists(full))
                {
                    routePath = full;
                    break;
                }
            }
            Assert.IsNotNull(routePath, "route_shards_R3.txt not found.");

            string[] rawLines = System.IO.File.ReadAllLines(routePath);
            bool hasStartRoom = false;
            List<string> frameLines = new List<string>(rawLines.Length);
            for (int i = 0; i < rawLines.Length; i++)
            {
                string line = rawLines[i].Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#"))
                {
                    if (line.Contains("start_room=shards")) hasStartRoom = true;
                    continue;
                }
                frameLines.Add(line);
            }
            Assert.IsTrue(hasStartRoom, "route_shards_R3.txt header must declare start_room=shards.");
            Assert.Greater(frameLines.Count, 0, "route_shards_R3.txt must contain input frames.");

            LevelData level = MapLibrary.Build("shards");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            int outriderDieTick = -1;
            int droneDieTick = -1;
            for (int t = 0; t < frameLines.Count; t++)
            {
                string[] parts = frameLines[t].Split(',');
                Assert.GreaterOrEqual(parts.Length, 6, "Invalid CSV frame at index " + t);
                InputFrame f = InputFrame.CreateEmpty(t);
                f.MoveX = int.Parse(parts[0]);
                f.MoveY = int.Parse(parts[1]);
                f.JumpPressed = parts[2] == "1";
                f.JumpHeld = true; // Matches GameBootstrap.RingCheck.cs playback semantics
                f.DashPressed = parts[3] == "1";
                f.SlashPressed = parts[4] == "1";
                f.EchoPressed = parts[5] == "1";
                f.Freeze = parts.Length > 6 && parts[6] == "1";
                f.AttackHeld = parts.Length > 7 && parts[7] == "1";
                engine.Tick(GameConstants.FixedDt, _ => f);

                WorldView v = engine.GetWorldView();
                EnemyView outrider = FindEnemy(v, "outrider");
                EnemyView drone = FindEnemy(v, "dojo-drone");
                if (outriderDieTick < 0 && outrider != null && !outrider.Alive) outriderDieTick = v.Tick;
                if (droneDieTick < 0 && drone != null && !drone.Alive) droneDieTick = v.Tick;
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[RouteR3Replay] cleared={0} ticks={1} sec={2:F2}s oDie={3} dDie={4} deaths={5} killed={6} hp={7} rank={8}",
                end.Cleared, end.Tick, end.ElapsedSec, outriderDieTick, droneDieTick, end.DeathCount, end.EnemiesKilled, end.Player.Hp, end.Rank));

            Assert.IsTrue(end.Cleared, "route_shards_R3.txt must clear shards.");
            Assert.AreEqual(0, end.DeathCount, "route_shards_R3.txt must have zero deaths.");
            Assert.GreaterOrEqual(end.EnemiesKilled, 2, "route_shards_R3.txt must defeat both outrider and dojo-drone.");
            Assert.Greater(outriderDieTick, 0, "outrider must be defeated.");
            Assert.Greater(droneDieTick, outriderDieTick, "outrider must fall before dojo-drone.");
        }
    }
}
