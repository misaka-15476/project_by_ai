using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_stairsTests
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

        private static void FightEnemyUntilDead(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            string enemyId,
            int maxTicks)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                EnemyView e = FindEnemy(v, enemyId);
                if (e == null || !e.Alive) return;

                float px = CenterX(v.Player);
                float ex = (e.X + e.W * 0.5f) / Tile;
                float dir = ex >= px ? 1f : -1f;

                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                if (Math.Abs(ex - px) > 1.0f) f.MoveX = dir;
                else f.AimX = dir;
                if (i % 26 == 0 && Math.Abs(ex - px) < 1.85f)
                {
                    f.SlashPressed = true;
                    f.MoveX = dir;
                }
                Step(engine, f, log, events);
            }
            EnemyView endE = FindEnemy(engine.GetWorldView(), enemyId);
            Assert.Fail(string.Format(
                "FightEnemyUntilDead({0}) timed out hp={1}/{2} alive={3}",
                enemyId, endE != null ? endE.Hp : -1, endE != null ? endE.MaxHp : -1, endE != null && endE.Alive));
        }

        private static bool ClimbFromRest44HighRoadAndClear(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            bool dismantleDrone)
        {
            // From rest44(44,11) climb switchback stair R10(45..49) -> R08(51..56) -> R07(58..64 #) overlook
            MoveToX(engine, log, events, 44.5f, 360, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must activate.");

            JumpAndLand(engine, log, events, 1f, 45.2f, 49.8f, 10, 90, "Rest44->R10");
            MoveToX(engine, log, events, 48.8f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 51.2f, 56.8f, 8, 90, "R10->R08");
            MoveToX(engine, log, events, 55.8f, 120, 0.3f);
            JumpAndLand(engine, log, events, 1f, 58.2f, 64.8f, 7, 90, "R08->R07Overlook");

            // Jump across to R07(66..71 =) then drop right onto R09(74..80 #) behind/beside dojo-drone(76,8)
            MoveToX(engine, log, events, 63.8f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 66.2f, 71.8f, 7, 90, "R07Overlook->R07Grate");
            MoveToX(engine, log, events, 70.8f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 74.2f, 79.8f, 9, 100, "R07Grate->R09DroneSlab");

            if (dismantleDrone)
            {
                EnemyView hammerBefore = FindEnemy(engine.GetWorldView(), "dojo-hammer");
                Assert.IsTrue(hammerBefore != null && hammerBefore.Alive, "dojo-hammer should still be alive when dismantling drone first.");
                FightEnemyUntilDead(engine, log, events, "dojo-drone", 480);
                Assert.IsFalse(FindEnemy(engine.GetWorldView(), "dojo-drone").Alive);
            }

            // Ascend to Under-Bell slab R07(82..95 #) behind parapet (84,6 #) (start at 78.2 to land cleanly behind cover)
            MoveToX(engine, log, events, 78.2f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 82.0f, 83.9f, 7, 90, "R09->BelfryCover", true, -1, 1f, 0f, true);

            // Jump straight up to R05(79..83 =) then leap right to R04(86..93) -> Goal(91,3)
            JumpAndLand(engine, log, events, -0.3f, 79.2f, 83.8f, 5, 90, "BelfryCover->R05", true, -1, 1f, 0f, true);
            MoveToX(engine, log, events, 83.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 86.2f, 90.8f, 4, 100, "R05->GoalDeck");

            // Walk east into Goal(91,3)
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return true;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            return engine.GetWorldView().Cleared;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("stairs");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("stairs");
            LevelData b = MapLibrary.Build("stairs");

            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Enemies, b.Enemies);
            Assert.AreNotSame(a.Hints, b.Hints);

            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract: MUST remain 96x22 for EastRingTests
            Assert.AreEqual("stairs", a.Id);
            Assert.AreEqual(96, a.Width);
            Assert.AreEqual(22, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(91, a.Goal.Tx);
            Assert.AreEqual(3, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 91, 3));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 91, 4));
            Assert.AreEqual(0, a.Plates.Count);
            Assert.AreEqual(0, a.Gates.Count);

            // Story anchor Gate(6,12) safe & flat
            for (int tx = 3; tx <= 10; tx++)
            {
                Assert.AreEqual(TileType.Empty, TileAt(a, tx, 11), "Broadcast vestibule must be clear of spikes/walls.");
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12), "Broadcast vestibule floor must be solid.");
            }

            // Checkpoints, crystals, enemies contract
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest44" && c.Tx == 44 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest72" && c.Tx == 72 && c.Ty == 11));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "lift34" && c.Tx == 42 && c.Ty == 6));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "lift59" && c.Tx == 67 && c.Ty == 6));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "lift77" && c.Tx == 85 && c.Ty == 6));
            for (int i = 0; i < a.Crystals.Count; i++)
            {
                Assert.AreNotEqual(TileType.Solid, TileAt(a, a.Crystals[i].Tx, a.Crystals[i].Ty));
            }

            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "vanguard" && e.Kind == EnemyKind.Shield && e.Tx == 51 && e.Ty == 11));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "dojo-hammer" && e.Kind == EnemyKind.Stalker && e.Tx == 70 && e.Ty == 11));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "watch" && e.Kind == EnemyKind.Turret && e.Tx == 88 && e.Ty == 6));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "dojo-drone" && e.Kind == EnemyKind.Turret && e.Tx == 76 && e.Ty == 8));

            // Copper vault synchronized with MapLibrary.Copper(8) & sealed on ceiling/floor/backwall
            GridPos copper = MapLibrary.Copper(8);
            Assert.AreEqual(27, copper.Tx);
            Assert.AreEqual(3, copper.Ty);
            Assert.AreEqual(copper.Tx, ChapterRun.CacheAnchor(8).Tx);
            Assert.AreEqual(copper.Ty, ChapterRun.CacheAnchor(8).Ty);
            for (int tx = 22; tx <= 33; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 2), "Copper vault ceiling must be solid.");
            }
            for (int tx = 27; tx <= 33; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 5), "Copper vault floor must be solid to prevent jump-through cheese.");
            }
            Assert.AreEqual(TileType.Solid, TileAt(a, 33, 3));
            Assert.AreEqual(TileType.Solid, TileAt(a, 33, 4));

            // Vertical ray isolation: NO turret/drone line of sight crosses two floors!
            Assert.IsTrue(
                Physics2D.RaycastWorld(a, null, 88.5f * Tile, 6.5f * Tile, 88.5f * Tile, 11.5f * Tile).Hit,
                "Solid belfry slab R07(82..95) must block watch downward ray.");
            Assert.IsTrue(
                Physics2D.RaycastWorld(a, null, 88.5f * Tile, 6.5f * Tile, 82.5f * Tile, 11.5f * Tile).Hit,
                "Solid belfry slab R07(82..95) must block watch diagonal ray to lower corridor.");
            Assert.IsTrue(
                Physics2D.RaycastWorld(a, null, 88.5f * Tile, 6.5f * Tile, 76.5f * Tile, 8.5f * Tile).Hit,
                "Solid belfry slab R07(82..95) must block watch ray down to dojo-drone deck.");
            Assert.IsTrue(
                Physics2D.RaycastWorld(a, null, 88.5f * Tile, 6.5f * Tile, 82.5f * Tile, 6.5f * Tile).Hit,
                "Belfry parapet (84,6) must shield western landing (82..83,6) from watch.");

            Assert.IsTrue(
                Physics2D.RaycastWorld(a, null, 76.5f * Tile, 8.5f * Tile, 76.5f * Tile, 11.5f * Tile).Hit,
                "Solid R09(74..80) slab must block dojo-drone vertical ray.");
            Assert.IsTrue(
                Physics2D.RaycastWorld(a, null, 76.5f * Tile, 8.5f * Tile, 72.5f * Tile, 11.5f * Tile).Hit,
                "Solid R09(74..80) slab must block dojo-drone diagonal ray to rest72.");
            Assert.IsTrue(
                Physics2D.RaycastWorld(a, null, 76.5f * Tile, 8.5f * Tile, 70.5f * Tile, 11.5f * Tile).Hit,
                "Solid R09(74..80) slab must block dojo-drone diagonal ray to dojo-hammer.");
            Assert.IsTrue(
                Physics2D.RaycastWorld(a, null, 76.5f * Tile, 8.5f * Tile, 81.5f * Tile, 11.5f * Tile).Hit,
                "Solid R09(74..80) slab must block dojo-drone diagonal ray to east lower stairs.");

            // Landmark sightline from vestibule broadcast Gate(6,12) up-right toward Copper(27,3)
            Assert.IsFalse(
                Physics2D.RaycastWorld(a, null, 6.5f * Tile, 11.2f * Tile, 26.8f * Tile, 4.2f * Tile).Hit,
                "Entry broadcast should have a clear diagonal sightline to the Copper seal landmark.");
        }

        [Test]
        public void BroadcastAtGateIsSafeToLingerAndShaftLoopsCleanly()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            MoveToX(engine, log, events, 6.0f, 180, 0.25f);
            Assert.IsTrue(NearStoryAnchor(engine.GetWorldView().Player, 6f, 12f));

            // Linger at Gate(6,12) broadcast for 3.0s
            WaitTicks(engine, log, events, 360);
            WorldView lingered = engine.GetWorldView();
            Assert.IsTrue(lingered.Player.Alive);
            Assert.AreEqual(3, lingered.Player.Hp);
            Assert.AreEqual(0, lingered.DeathCount);
            Assert.AreEqual(0, lingered.Bullets.Count);

            // Drop into maintenance shaft (13..24) and climb back out cleanly
            MoveToX(engine, log, events, 14.5f, 240, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 14f);
            DropThroughOneWay(engine, log, events, 90, 16f);
            DropThroughOneWay(engine, log, events, 90, 18f);
            DropThroughOneWay(engine, log, events, 90, 20f);
            Assert.IsTrue(engine.GetWorldView().Player.Alive);

            JumpAndLand(engine, log, events, 0f, 13.1f, 16.9f, 18, 90, "Shaft->R18", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 13.1f, 16.9f, 16, 90, "Shaft->R16", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 13.1f, 16.9f, 14, 90, "Shaft->R14", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 13.1f, 16.9f, 12, 90, "Shaft->R12", true, -1, 1f, 0f, true);
            Assert.AreEqual(12f, FootY(engine.GetWorldView().Player), 0.2f);
            Assert.AreEqual(3, engine.GetWorldView().Player.Hp);
        }

        [Test]
        public void AntiCheesePreventsCopperFloorBypassAndChimneyClimb()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Try jumping up underneath Copper vault floor (30..33,5) -> strictly blocked
            MoveToX(engine, log, events, 26.0f, 480, 0.3f);
            JumpAndLand(engine, log, events, 1f, 30.2f, 33.5f, 12, 90, "HopVestibuleSpikes");
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                Assert.IsFalse(v.CacheOpen, "Copper must stay sealed when approached from underneath.");
                Assert.IsFalse(v.MemoryTaken, "Must not collect relic from below Copper vault.");
                Assert.Greater(FootY(v.Player), 5.0f, "Solid floor R05(27..33) must block jump-through.");
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 33.0f ? -1f : (CenterX(v.Player) < 30.8f ? 1f : 0f);
                if (v.Player.Grounded || i % 60 == 0) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (v.Player.Vy < 0f) f.JumpHeld = true;
                Step(engine, f, log, events);
            }

            // 2. Verify vanguard stays behind cover #(47,11) while player lingers at rest44(44,11)
            MoveToX(engine, log, events, 44.5f, 480, 0.35f);
            WaitTicks(engine, log, events, 240);
            EnemyView vanguard = FindEnemy(engine.GetWorldView(), "vanguard");
            Assert.Greater(vanguard.X / Tile, 47.0f, "Cover #(47,11) must prevent vanguard from crossing into rest44.");

            // 3. Solid belfry slab R07(82..95 #) seals right wall chimney against bypass
            for (int tx = 82; tx <= 95; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, tx, 7), "Under-bell slab must seal right chimney.");
            }
            for (int tx = 90; tx <= 95; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, tx, 4), "Goal deck must seal right upper edge.");
            }
        }

        [Test]
        public void MainlineHighRoadDismantlesDroneFirstSkipCopperAndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Jump vestibule spikes -> rest44 -> high switchback -> dismantle dojo-drone -> Belfry -> Goal
            MoveToX(engine, log, events, 26.0f, 480, 0.3f);
            JumpAndLand(engine, log, events, 1f, 30.2f, 34.0f, 12, 90, "HopVestibuleSpikes");

            bool cleared = ClimbFromRest44HighRoadAndClear(engine, log, events, true);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[MainlineHighRoad] cleared={0} ticks={1} sec={2:F2}s deaths={3} memTaken={4} rank={5} hp={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.MemoryTaken, end.Rank, end.Player.Hp));

            Assert.IsTrue(cleared, string.Format("High road failed to clear at x={0:F2}, footY={1:F2}.", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(end.MemoryTaken);
        }

        [Test]
        public void OuterWallCopperRouteOpensVaultAndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Climb Outer-Wall Switchback: R12 -> R10(12..17) -> R08(6..11) -> R06(15..19) -> R05(22..26)
            MoveToX(engine, log, events, 10.5f, 240, 0.3f);
            JumpAndLand(engine, log, events, 1f, 12.2f, 17.8f, 10, 90, "Vestibule->R10");
            MoveToX(engine, log, events, 12.8f, 120, 0.25f);
            JumpAndLand(engine, log, events, -1f, 6.2f, 11.8f, 8, 90, "R10->R08Overlook");
            MoveToX(engine, log, events, 11.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 15.2f, 19.8f, 6, 90, "R08->R06");
            MoveToX(engine, log, events, 19.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 22.1f, 26.8f, 5, 110, "R06->CopperApproachR05");

            // Confirm Copper(27,3) blocks entry before slashing
            MoveToX(engine, log, events, 26.2f, 120, 0.25f);
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);

            // Slash right to shatter Copper(27,3..4) and claim Memory relic
            SlashRight(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().CacheOpen, "Slashing Copper(27,3) must open the seal.");
            MoveToX(engine, log, events, 29.8f, 180, 0.25f);
            Assert.IsTrue(engine.GetWorldView().MemoryTaken, "Stepping into opened vault must collect the memory relic.");

            // Retreat left and drop down outer buttress to safe ground R12(30..44) via R09(32..37)
            MoveToX(engine, log, events, 24.5f, 180, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 7f); // lands on R07(19..24)
            MoveToX(engine, log, events, 22.5f, 120, 0.25f);
            DropThroughOneWay(engine, log, events, 90, 9f); // lands on R09(21..25)
            DropThroughOneWay(engine, log, events, 90, 12f); // lands safely on R12(13..24 =)

            // Hop vestibule spikes and clear mainline
            MoveToX(engine, log, events, 26.0f, 180, 0.3f);
            JumpAndLand(engine, log, events, 1f, 30.2f, 34.0f, 12, 90, "HopVestibuleSpikes");
            bool cleared = ClimbFromRest44HighRoadAndClear(engine, log, events, true);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[CopperRoute] cleared={0} ticks={1} sec={2:F2}s deaths={3} memTaken={4} rank={5} hp={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.MemoryTaken, end.Rank, end.Player.Hp));

            Assert.IsTrue(cleared);
            Assert.IsTrue(end.MemoryTaken);
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void LowGroundSwitchbackPassesHammerAndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Vestibule -> hop spikes -> rest44
            MoveToX(engine, log, events, 26.0f, 480, 0.3f);
            JumpAndLand(engine, log, events, 1f, 30.2f, 34.0f, 12, 90, "HopVestibuleSpikes");
            MoveToX(engine, log, events, 44.5f, 360, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated);

            // Hop cover #(47,11) & jump/dash past vanguard(51,11) onto ground east of shield
            MoveToX(engine, log, events, 46.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 53.2f, 58.2f, 12, 100, "VaultCoverAndVanguard", true, 24, 1f, 0f);

            // Hop spikes(59..61) onto ground before dojo-hammer(70,11)
            MoveToX(engine, log, events, 58.1f, 150, 0.25f);
            JumpAndLand(engine, log, events, 1f, 62.2f, 66.2f, 12, 90, "HopMidSpikes", true, 16, 1f, 0f);

            // Dash past dojo-hammer(70,11) straight to rest72(72,11) and under-bell safety corridor
            bool reachedEastCorridor = false;
            for (int i = 0; i < 360; i++)
            {
                WorldView v = engine.GetWorldView();
                float cx = CenterX(v.Player);
                if (cx >= 82.0f && v.Player.Grounded)
                {
                    reachedEastCorridor = true;
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (cx >= 66.5f && cx <= 71.0f && v.Player.DashReady)
                {
                    f.DashPressed = true;
                }
                Step(engine, f, log, events);
            }
            WorldView corView = engine.GetWorldView();
            Assert.IsTrue(
                reachedEastCorridor,
                string.Format("Failed to reach under-bell corridor: x={0:F2} footY={1:F2} alive={2} hp={3} deaths={4}",
                    CenterX(corView.Player), FootY(corView.Player), corView.Player.Alive, corView.Player.Hp, corView.DeathCount));
            Assert.IsTrue(corView.Checkpoints[1].Activated, "Checkpoint rest72 must activate on ground route.");

            // Switchback climb: R12(82..88) -> R10(81..88) -> LEFT to R09(74..80) -> RIGHT to R07(82..95) -> R05 -> R04 -> Goal
            MoveToX(engine, log, events, 84.5f, 120, 0.35f);
            JumpAndLand(engine, log, events, 0f, 81.1f, 88.8f, 10, 90, "Corridor->R10", true, -1, 1f, 0f, true);
            // Turn left onto R09(74..80), dismantle dojo-drone, then climb to Belfry cover -> Goal
            MoveToX(engine, log, events, 81.6f, 120, 0.3f);
            JumpAndLand(engine, log, events, -1f, 75.0f, 80.5f, 9, 130, "R10->LeftSwitchbackR09", true);
            FightEnemyUntilDead(engine, log, events, "dojo-drone", 480);

            MoveToX(engine, log, events, 78.2f, 150, 0.3f);
            JumpAndLand(engine, log, events, 1f, 82.0f, 83.9f, 7, 90, "R09->BelfryCover", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, -0.3f, 79.2f, 83.8f, 5, 90, "BelfryCover->R05", true, -1, 1f, 0f, true);
            MoveToX(engine, log, events, 83.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 86.2f, 90.8f, 4, 100, "R05->GoalDeck");

            bool cleared = false;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) { cleared = true; break; }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (v.Player.DashReady && i == 0) f.DashPressed = true;
                Step(engine, f, log, events);
            }
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[LowGroundSwitchback] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4} hp={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank, end.Player.Hp));
            Assert.IsTrue(cleared);
        }

        [Test]
        public void DeliberateSpikeFailureRespawnsAtRest44AndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Activate rest44(44,11)
            MoveToX(engine, log, events, 26.0f, 480, 0.3f);
            JumpAndLand(engine, log, events, 1f, 30.2f, 34.0f, 12, 90, "HopVestibuleSpikes");
            MoveToX(engine, log, events, 44.5f, 360, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "rest44 must activate before failure.");

            // Vault over cover & vanguard, then deliberately walk into spikes(59..61,11) until dead
            MoveToX(engine, log, events, 46.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 53.2f, 58.2f, 12, 100, "VaultVanguardForFailure", true, 24, 1f, 0f);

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
                if (cx < 59.8f) f.MoveX = 1f;
                else if (cx > 60.5f) f.MoveX = -1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Walking into mid-court spikes(59..61,11) must cause a real death.");

            // Wait for respawn delay at rest44(44,11)
            WaitTicks(engine, log, events, 90);
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive);
            Assert.GreaterOrEqual(CenterX(respawned.Player), 43.0f);
            Assert.LessOrEqual(CenterX(respawned.Player), 45.5f);

            // Recover cleanly via high switchback road and clear
            bool cleared = ClimbFromRest44HighRoadAndClear(engine, log, events, true);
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
            LevelData level = MapLibrary.Build("stairs");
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
