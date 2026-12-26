using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_stage_5Tests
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

        private static InputFrame Step(GameEngine engine, InputFrame input, List<InputFrame> log, List<GameEvent> allEvents)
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
            return input;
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
                "MoveToX({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}",
                targetX,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Alive));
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
            bool stopMoveInRange = true)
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

                if (v.Cleared)
                {
                    Assert.Fail(label + ": cleared unexpectedly before landing.");
                }

                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float targetCenter = (minTargetX + maxTargetX) * 0.5f;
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
                    else if (stopMoveInRange && cx >= minTargetX + 0.15f && cx <= maxTargetX - 0.15f)
                    {
                        input.MoveX = Math.Abs(cx - targetCenter) > 0.25f ? (cx < targetCenter ? 0.6f : -0.6f) : 0f;
                    }
                    else
                    {
                        input.MoveX = cx < minTargetX + 0.15f ? 1f : (cx > maxTargetX - 0.15f ? -1f : moveX);
                    }
                    input.JumpHeld = holdJump && p.Vy < 0f;
                }

                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "{0}: failed to land x=[{1:F1},{2:F1}] row={3} (ended x={4:F2}, footY={5:F2}, grounded={6}, alive={7}, deaths={8})",
                label,
                minTargetX,
                maxTargetX,
                surfaceRow,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Alive,
                end.DeathCount));
        }

        private static void RecordStationaryEcho(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            int recordTicks = 18)
        {
            InputFrame start = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            start.EchoPressed = true;
            Step(engine, start, log, events);
            WaitTicks(engine, log, events, recordTicks);
            InputFrame spawn = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            spawn.EchoPressed = true;
            Step(engine, spawn, log, events);
        }

        private static void BounceOntoEntryDeck(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // Signature teaching move: record stationary echo at (6,14) and bounce off its head to R11(5..11)
            RecordStationaryEcho(engine, log, events, 14);
            Assert.IsTrue(engine.GetWorldView().Echo.Active, "Echo should be active under R11(5..11).");

            bool landed = false;
            for (int i = 0; i < 160; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = CenterX(p);
                float fy = FootY(p);
                if (i > 12 && p.Grounded && Math.Abs(fy - 11f) < 0.15f && cx >= 5.0f && cx <= 11.9f)
                {
                    landed = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i == 0)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else
                {
                    input.JumpHeld = p.Vy < 0f || i < 45;
                    input.MoveX = p.Y < 10.6f * Tile ? 1f : 0f;
                }
                Step(engine, input, log, events);
            }
            Assert.IsTrue(landed, string.Format(
                "Echo head-bounce should land on R11(5..11), ended x={0:F2} footY={1:F2} bounces={2}.",
                CenterX(engine.GetWorldView().Player),
                FootY(engine.GetWorldView().Player),
                engine.GetWorldView().EchoBounceCount));
        }

        private static void PassTwinGatesToEntryCheckpoint(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            bool useDualEcho = false)
        {
            // Move onto plate echo(15..17,10) and leave Echo holding lock-a(26,1) open
            MoveToX(engine, log, events, 16.0f, 220, 0.25f);
            RecordStationaryEcho(engine, log, events, 45);
            Assert.IsTrue(engine.GetWorldView().Echo.Active, "Echo should hold plate 'echo'.");

            if (useDualEcho)
            {
                // Move to plate runner(22..28,10), record second echo (moves first echo to Partner!)
                MoveToX(engine, log, events, 23.5f, 180, 0.25f);
                RecordStationaryEcho(engine, log, events, 45);
                Assert.IsTrue(engine.GetWorldView().Echo.Active, "Second echo should hold plate 'runner'.");
                WaitTicks(engine, log, events, 35);
                // Both gates should be wide open before crossing x=26!
                Assert.AreEqual(0, engine.GetWorld().GetClosedGateSolids().Count,
                    "Dual-echo fast line must keep both lock-a and lock-b open simultaneously.");
            }
            else
            {
                // Wait briefly for lock-a to open while walking right across runner(22..28,10)
                WaitTicks(engine, log, events, 20);
            }

            // Cross both open gates into safe checkpoint entry(30,10)
            MoveToX(engine, log, events, 30.4f, 300, 0.3f);

            WorldView v = engine.GetWorldView();
            Assert.IsTrue(IsCheckpointActive(v, "entry"), "Checkpoint 'entry' must activate after passing twin gates.");
        }

        private static void ClimbToSolidBridgeAndDropToSprint(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // entry(30,10) -> R08(31..34,8) -> solid armored bridge R07(36..45,7) -> drop behind gun(45,10) onto sprint(48,10)
            MoveToX(engine, log, events, 30.6f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 31.2f, 34.4f, 8, 140, "Entry->StepR08", true);

            MoveToX(engine, log, events, 34.2f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 36.2f, 40.5f, 7, 140, "StepR08->SolidBridgeR07", true);

            // Walk east across solid bridge (shielded from gun below!) and drop behind gun to sprint(48,10)
            MoveToX(engine, log, events, 45.2f, 220, 0.25f);
            for (int i = 0; i < 160; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && FootY(v.Player) >= 10.85f && CenterX(v.Player) >= 47.5f)
                {
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = CenterX(v.Player) < 48.2f ? 1f : 0f;
                Step(engine, input, log, events);
            }

            Assert.IsTrue(IsCheckpointActive(engine.GetWorldView(), "sprint"),
                "Flanking behind gun(45,10) from solid bridge should activate checkpoint 'sprint'.");
        }

        private static void ClearTopStationViaUpperRail(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // sprint(48,10) -> R08(50..52,8) -> dash through relay(54,8) onto R06(56..62,6)
            MoveToX(engine, log, events, 49.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 50.1f, 52.8f, 8, 140, "Sprint->JumpDeckR08", true);

            MoveToX(engine, log, events, 52.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 56.1f, 61.8f, 6, 160, "R08->ObsRailR06", true, 16, 1f, 0f);

            // Verify ambush(59,10) stays asleep while observing from high rail R06(56..62)
            MoveToX(engine, log, events, 59.0f, 120, 0.3f);
            WaitTicks(engine, log, events, 30);
            AssertEnemyNotAttacking(engine.GetWorldView(), "ambush", "high observation rail R06(56..62)");

            // Cross spike pit (64..66) from R06(62) grabbing finish(66,8) onto machine-room deck R09(67..71)
            MoveToX(engine, log, events, 62.2f, 120, 0.25f);
            bool landedDeck = false;
            for (int i = 0; i < 160; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                if (v.Cleared) return;
                float cx = CenterX(p);
                float fy = FootY(p);
                if (i > 4 && p.Grounded && cx >= 67.0f && cx <= 71.9f && Math.Abs(fy - 9f) < 0.15f)
                {
                    landedDeck = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx < 69.0f ? 1f : 0f;
                if (i == 0)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else
                {
                    input.JumpHeld = p.Vy < 0f && i < 16;
                    if (i == 14)
                    {
                        input.DashPressed = true;
                        input.MoveX = 1f;
                        input.MoveY = 0f;
                    }
                }
                Step(engine, input, log, events);
            }
            Assert.IsTrue(landedDeck, string.Format(
                "Should land on machine-room deck R09(67..71), ended x={0:F2} footY={1:F2}.",
                CenterX(engine.GetWorldView().Player),
                FootY(engine.GetWorldView().Player)));

            // Slash/dash right across R09(67..71) onto exit preview balcony R08(73..76) and drop straight onto Goal(76,10)
            bool cleared = false;
            for (int i = 0; i < 320; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    cleared = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                if (i % 28 == 2) input.SlashPressed = true;
                if (i == 75)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else if (i > 75 && i < 95)
                {
                    input.JumpHeld = true;
                }
                if (i == 120)
                {
                    input.DashPressed = true;
                    input.MoveX = 1f;
                    input.MoveY = 0f;
                }
                // Drop through R08(73..76) once above Goal(76,10)
                if (CenterX(v.Player) >= 75.6f && FootY(v.Player) <= 8.2f && v.Player.Grounded)
                {
                    input.MoveX = 0f;
                    input.MoveY = 1f;
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                Step(engine, input, log, events);
            }
            Assert.IsTrue(cleared, string.Format(
                "Player should finish at Goal(76,10), ended x={0:F2} footY={1:F2} hp={2}/{3} deaths={4}.",
                CenterX(engine.GetWorldView().Player),
                FootY(engine.GetWorldView().Player),
                engine.GetWorldView().Player.Hp,
                engine.GetWorldView().Player.MaxHp,
                engine.GetWorldView().DeathCount));
        }

        [Test]
        public void StructureAndAnchorsAreValid()
        {
            LevelData level = MapLibrary.Build("stage-5");
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, validated.Error);

            Assert.AreEqual("stage-5", level.Id);
            Assert.IsTrue(level.Chapter, "MapLibrary.Build should enable Chapter mode.");
            Assert.AreEqual(80, level.Width);
            Assert.AreEqual(18, level.Height);
            Assert.AreEqual(6, level.Spawn.Tx);
            Assert.AreEqual(14, level.Spawn.Ty);
            Assert.AreEqual(76, level.Goal.Tx);
            Assert.AreEqual(10, level.Goal.Ty);
            Assert.AreEqual(TileType.Solid, TileAt(level, 6, 15));
            Assert.AreEqual(TileType.Goal, TileAt(level, 76, 10));
            Assert.AreEqual(TileType.Solid, TileAt(level, 76, 11));

            // Unique Goal check
            int goalCount = 0;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    if (TileAt(level, x, y) == TileType.Goal) goalCount++;
                }
            }
            Assert.AreEqual(1, goalCount);

            // Plates
            Assert.AreEqual(2, level.Plates.Count);
            Assert.AreEqual("echo", level.Plates[0].Id);
            Assert.AreEqual(15, level.Plates[0].Tx);
            Assert.AreEqual(10, level.Plates[0].Ty);
            Assert.AreEqual(3, level.Plates[0].WidthTiles);
            Assert.AreEqual("runner", level.Plates[1].Id);
            Assert.AreEqual(22, level.Plates[1].Tx);
            Assert.AreEqual(10, level.Plates[1].Ty);
            Assert.AreEqual(7, level.Plates[1].WidthTiles);

            // Gates (HeightTiles must stay in 1..10, sealed top & bottom by solid R00 and R11)
            Assert.AreEqual(2, level.Gates.Count);
            Assert.AreEqual("lock-a", level.Gates[0].Id);
            Assert.AreEqual(26, level.Gates[0].Tx);
            Assert.AreEqual(1, level.Gates[0].Ty);
            Assert.AreEqual(10, level.Gates[0].HeightTiles);
            Assert.AreEqual("echo", level.Gates[0].PlateId);
            Assert.IsFalse(level.Gates[0].Inverted);

            Assert.AreEqual("lock-b", level.Gates[1].Id);
            Assert.AreEqual(27, level.Gates[1].Tx);
            Assert.AreEqual(1, level.Gates[1].Ty);
            Assert.AreEqual(10, level.Gates[1].HeightTiles);
            Assert.AreEqual("runner", level.Gates[1].PlateId);
            Assert.IsFalse(level.Gates[1].Inverted);

            Assert.AreEqual(TileType.Solid, TileAt(level, 26, 0));
            Assert.AreEqual(TileType.Solid, TileAt(level, 27, 0));
            Assert.AreEqual(TileType.Solid, TileAt(level, 26, 11));
            Assert.AreEqual(TileType.Solid, TileAt(level, 27, 11));
            for (int y = 1; y <= 10; y++)
            {
                Assert.AreEqual(TileType.Empty, TileAt(level, 26, y), "lock-a doorway must be empty at y=" + y);
                Assert.AreEqual(TileType.Empty, TileAt(level, 27, y), "lock-b doorway must be empty at y=" + y);
            }

            // Checkpoints
            Assert.AreEqual(2, level.Checkpoints.Count);
            Assert.AreEqual("entry", level.Checkpoints[0].Id);
            Assert.AreEqual(30, level.Checkpoints[0].Tx);
            Assert.AreEqual(10, level.Checkpoints[0].Ty);
            Assert.AreEqual("sprint", level.Checkpoints[1].Id);
            Assert.AreEqual(48, level.Checkpoints[1].Tx);
            Assert.AreEqual(10, level.Checkpoints[1].Ty);

            // Crystals
            Assert.AreEqual(2, level.Crystals.Count);
            Assert.AreEqual("relay", level.Crystals[0].Id);
            Assert.AreEqual(54, level.Crystals[0].Tx);
            Assert.AreEqual(8, level.Crystals[0].Ty);
            Assert.AreEqual("finish", level.Crystals[1].Id);
            Assert.AreEqual(66, level.Crystals[1].Tx);
            Assert.AreEqual(8, level.Crystals[1].Ty);

            // Enemies & special IDs
            Assert.AreEqual(5, level.Enemies.Count);
            AssertEnemyDef(level.Enemies[0], "guard", EnemyKind.Shield, 39, 10, -1);
            AssertEnemyDef(level.Enemies[1], "gun", EnemyKind.Turret, 45, 10, -1);
            AssertEnemyDef(level.Enemies[2], "ambush", EnemyKind.Stalker, 59, 10, -1);
            AssertEnemyDef(level.Enemies[3], "pursuit", EnemyKind.Stalker, 71, 10, -1);
            AssertEnemyDef(level.Enemies[4], "dojo-drone", EnemyKind.Turret, 69, 8, -1);

            // Independent Build()
            LevelData copy = MapLibrary.Build("stage-5");
            Assert.AreNotSame(level.Grid, copy.Grid);
            Assert.AreNotSame(level.Plates, copy.Plates);
            Assert.AreNotSame(level.Gates, copy.Gates);
            Assert.AreNotSame(level.Enemies, copy.Enemies);
            copy.Grid[3 * copy.Width + 3] = (int)TileType.Solid;
            Assert.AreEqual(TileType.Empty, TileAt(level, 3, 3));

            // Critical sightline & separation checks:
            // 1. entry(30,10) is beyond gun(45,10) TurretRange (420px)
            Assert.Greater((45 - 30) * Tile, 420f);

            // 2. Solid bridge R07(36..45,7) blocks gun(45,10) upward LOS
            RaycastHit gunToMid = Physics2D.RaycastWorld(
                level, Array.Empty<SolidRect>(),
                45.5f * Tile, 10.5f * Tile,
                40.5f * Tile, 6.5f * Tile);
            Assert.IsTrue(gunToMid.Hit, "Solid girder R07(36..45) must block gun upward LOS.");

            RaycastHit gunToTop = Physics2D.RaycastWorld(
                level, Array.Empty<SolidRect>(),
                45.5f * Tile, 10.5f * Tile,
                45.5f * Tile, 6.5f * Tile);
            Assert.IsTrue(gunToTop.Hit, "Solid girder R07(36..45) must block gun vertical LOS directly above.");

            // 3. sprint(48,10) is beyond ambush(59,10) StalkerDetectX (280px) & dojo-drone(69,8) range (260px)
            Assert.Greater((59 - 48) * Tile, 280f);
            Assert.Greater((69 - 48) * Tile, 260f);

            // 4. ambush(59,10) and dojo-drone(69,8) are separated (> 260px Jammer range)
            Assert.Greater((69 - 59) * Tile, 260f);

            // 5. High observation rail R06(56..62) vertical delta from ambush(59,10) exceeds StalkerDetectY (112px)
            Assert.Greater((10.5f - 5.5f) * Tile, 112f);

            // 6. R08(73..76) preview balcony sits outside dojo-drone(69,8) JamRadius (135px)
            Assert.Greater((74.5f - 69.5f) * Tile, GameWorld.JamRadius);

            // Legacy BuiltinLevels stage-5 must remain untouched
            LevelData legacy = BuiltinLevels.GetStageById("stage-5");
            Assert.IsNotNull(legacy);
            Assert.AreEqual(4, legacy.Enemies.Count, "Legacy BuiltinLevels stage-5 must keep original 4 enemies.");
            Assert.AreEqual(TileType.Empty, TileAt(legacy, 40, 7), "Legacy BuiltinLevels stage-5 must keep original flat layout.");
            Assert.AreEqual(TileType.Solid, TileAt(level, 40, 7));
        }

        [Test]
        public void AntiCheeseClosedGatesCannotBeBypassed()
        {
            LevelData level = MapLibrary.Build("stage-5");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            BounceOntoEntryDeck(engine, log, events);

            // Verify retreat line: Down+Jump drops cleanly off R11(5..11) back to safe spawn floor R15
            InputFrame drop = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            drop.MoveY = 1f;
            drop.JumpPressed = true;
            drop.JumpHeld = true;
            Step(engine, drop, log, events);
            WaitTicks(engine, log, events, 55);
            Assert.IsTrue(engine.GetWorldView().Player.Grounded);
            Assert.AreEqual(15f, FootY(engine.GetWorldView().Player), 0.15f);

            // Climb back up and test V cancel (CancelEcho)
            BounceOntoEntryDeck(engine, log, events);
            InputFrame cancel = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            cancel.CancelEcho = true;
            Step(engine, cancel, log, events);
            Assert.IsFalse(engine.GetWorldView().Echo.Active, "CancelEcho (V) must clear active echo.");

            // Rush straight east, climb R08(14..19), jump/dash/wall-jump against closed lock-a(26,1)
            MoveToX(engine, log, events, 14.2f, 200, 0.25f);
            JumpAndLand(engine, log, events, 1f, 14.2f, 19.6f, 8, 140, "Deck->ObsRailR08", true);

            for (int t = 0; t < 420; t++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                if (t % 40 == 0) input.JumpPressed = true;
                input.JumpHeld = (t % 40) < 28;
                if (t % 55 == 18)
                {
                    input.DashPressed = true;
                    input.MoveX = 1f;
                    input.MoveY = -1f;
                }
                Step(engine, input, log, events);
                Assert.Less(CenterX(engine.GetWorldView().Player), 26.0f,
                    "Closed twin gates lock-a/lock-b must block all rush/jump/dash bypass attempts.");
            }
        }

        [Test]
        public void SafeObservationPointsAndEnemySeparation()
        {
            LevelData level = MapLibrary.Build("stage-5");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            BounceOntoEntryDeck(engine, log, events);
            PassTwinGatesToEntryCheckpoint(engine, log, events, useDualEcho: false);

            // 1. entry(30,10) stays completely safe for 2 seconds
            int shotsAtEntry = CountBullets(events);
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
                AssertEnemyIdle(v, "gun", "safe checkpoint entry(30,10)");
            }
            Assert.AreEqual(shotsAtEntry, CountBullets(events));

            // 2. Solid switchback bridge R07(36..45) shields observation stand at (41,6) for 2 seconds
            MoveToX(engine, log, events, 30.6f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 31.2f, 34.4f, 8, 140, "Entry->StepR08", true);
            MoveToX(engine, log, events, 34.2f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 36.2f, 41.5f, 7, 140, "StepR08->SolidBridge", true);
            MoveToX(engine, log, events, 41.0f, 120, 0.3f);
            // Allow any fire-cycle recovery triggered while climbing past x=33..34 to expire
            WaitTicks(engine, log, events, 120);

            int shotsAtBridge = CountBullets(events);
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
                AssertEnemyIdle(v, "gun", "solid observation bridge R07(36..45)");
            }
            Assert.AreEqual(shotsAtBridge, CountBullets(events));
            Assert.AreEqual(engine.GetWorldView().Player.MaxHp, engine.GetWorldView().Player.Hp);

            // 3. Drop behind gun onto sprint(48,10): verify ambush & dojo-drone remain unengaged
            MoveToX(engine, log, events, 45.2f, 220, 0.25f);
            for (int i = 0; i < 160; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && FootY(v.Player) >= 10.85f && CenterX(v.Player) >= 47.5f) break;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = CenterX(v.Player) < 48.2f ? 1f : 0f;
                Step(engine, input, log, events);
            }
            WaitTicks(engine, log, events, 120);
            // ambush(59,10) patrols left to x=57 (~272px from sprint 48.5), so it may spot player across the spike pit,
            // but must NEVER cross pit (52..54) to reach sprint(48,10); dojo-drone(69,8) must remain completely idle.
            Assert.GreaterOrEqual(GetEnemyX(engine.GetWorldView(), "ambush"), 54.5f,
                "Spike pit (52..54) must keep ambush separated from checkpoint sprint(48,10).");
            AssertEnemyIdle(engine.GetWorldView(), "dojo-drone", "sprint(48,10)");
        }

        [Test]
        public void MainlineSpiralTowerClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-5");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            BounceOntoEntryDeck(engine, log, events);
            PassTwinGatesToEntryCheckpoint(engine, log, events, useDualEcho: false);
            ClimbToSolidBridgeAndDropToSprint(engine, log, events);
            ClearTopStationViaUpperRail(engine, log, events);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5} bounces={6}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.Player.MaxHp, end.EchoBounceCount));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(0, end.DeathCount);
            Assert.GreaterOrEqual(end.EchoBounceCount, 1);
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec);
        }

        [Test]
        public void AlternateDualEchoFastLineClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-5");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            BounceOntoEntryDeck(engine, log, events);
            PassTwinGatesToEntryCheckpoint(engine, log, events, useDualEcho: true);
            ClimbToSolidBridgeAndDropToSprint(engine, log, events);
            ClearTopStationViaUpperRail(engine, log, events);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[DualEcho] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.Player.MaxHp));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(0, end.DeathCount);
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec);
        }

        [Test]
        public void AlternateLowerCombatRouteClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-5");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            BounceOntoEntryDeck(engine, log, events);
            PassTwinGatesToEntryCheckpoint(engine, log, events, useDualEcho: false);

            // Lower lane: dash/jump through guard(39,10) & gun(45,10) -> sprint(48,10) -> hop pits (52..54)/(64..66) -> run under R09 to Goal(76,10)
            bool cleared = false;
            for (int i = 0; i < 1600; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    cleared = true;
                    break;
                }
                float cx = CenterX(v.Player);
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx > 76.8f ? -1f : 1f;
                if (i % 24 == 0) input.SlashPressed = true;

                // Jump cleanly over guard(39), spike pit 1 (52..54), ambush(59), spike pit 2 (64..66), and pursuit(71)
                bool nearHazard =
                    (cx >= 36.2f && cx <= 37.5f) ||
                    (cx >= 43.2f && cx <= 44.3f) ||
                    (cx >= 50.6f && cx <= 52.0f) ||
                    (cx >= 57.5f && cx <= 58.6f) ||
                    (cx >= 62.6f && cx <= 64.0f) ||
                    (cx >= 69.2f && cx <= 70.2f);
                // Drop through R08(73..76) if player bounced onto the exit preview balcony above Goal(76,10)
                if (FootY(v.Player) <= 8.2f && v.Player.Grounded && cx >= 72.5f)
                {
                    if (cx >= 75.5f && cx <= 76.7f)
                    {
                        input.MoveX = 0f;
                        input.MoveY = 1f;
                        input.JumpPressed = true;
                        input.JumpHeld = true;
                    }
                    else
                    {
                        input.MoveX = cx < 76.0f ? 1f : -1f;
                    }
                }
                else if (cx >= 74.0f && FootY(v.Player) <= 10.5f && FootY(v.Player) >= 8.3f)
                {
                    input.MoveX = cx < 76.0f ? 1f : -1f;
                }
                else if (nearHazard && v.Player.Grounded)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else
                {
                    input.JumpHeld = v.Player.Vy < 0f;
                }
                if ((cx >= 51.8f && cx <= 52.6f) || (cx >= 63.8f && cx <= 64.6f))
                {
                    if (v.Player.DashReady && !v.Player.Dashing)
                    {
                        input.DashPressed = true;
                        input.MoveX = 1f;
                        input.MoveY = 0f;
                    }
                }
                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[LowerCombat] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5} killed={6} parries={7}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.Player.MaxHp, end.EnemiesKilled, end.ParryCount));

            Assert.IsTrue(cleared, string.Format(
                "Lower combat route should reach Goal(76,10), ended x={0:F2} footY={1:F2} hp={2}/{3} deaths={4}.",
                CenterX(end.Player), FootY(end.Player), end.Player.Hp, end.Player.MaxHp, end.DeathCount));
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec);
        }

        [Test]
        public void DeliberateFailureAndCheckpointRecoveryClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-5");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Reach and activate checkpoint sprint(48,10)
            BounceOntoEntryDeck(engine, log, events);
            PassTwinGatesToEntryCheckpoint(engine, log, events, useDualEcho: false);
            ClimbToSolidBridgeAndDropToSprint(engine, log, events);
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);

            // 2. Deliberately drop into spike pit (52..54, 12..14) until death
            bool respawned = false;
            for (int i = 0; i < 420; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount >= 1 && v.Player.Alive && v.Player.Grounded)
                {
                    respawned = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (v.DeathCount == 0)
                {
                    float cx = CenterX(v.Player);
                    input.MoveX = cx < 53.3f ? 1f : (cx > 53.8f ? -1f : 0f);
                }
                Step(engine, input, log, events);
            }

            WorldView afterDeath = engine.GetWorldView();
            Assert.IsTrue(respawned, string.Format(
                "Dropping into spike pit (52..54,12..14) should kill and respawn player (x={0:F2}, y={1:F2}, deaths={2}, hp={3}).",
                CenterX(afterDeath.Player), FootY(afterDeath.Player), afterDeath.DeathCount, afterDeath.Player.Hp));
            Assert.AreEqual(1, afterDeath.DeathCount);
            Assert.AreEqual(48.5f, CenterX(afterDeath.Player), 0.8f,
                "Should respawn at checkpoint 'sprint'(48,10), not 'entry'(30,10) or spawn(6,14).");
            Assert.AreEqual(11f, FootY(afterDeath.Player), 0.2f);

            // 3. Recover cleanly via upper rail to Goal(76,10)
            ClearTopStationViaUpperRail(engine, log, events);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.Player.MaxHp));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(1, end.DeathCount);
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("stage-5");
            const int ticks = 360;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 80) f.MoveX = 0f;
                else if (t < 240) f.MoveX = 1f;
                else f.MoveX = -1f;

                if (t == 1 || t == 16 || t == 180 || t == 205) f.EchoPressed = true;
                if (t == 17 || t == 130 || t == 250) f.JumpPressed = true;
                if ((t >= 17 && t < 55) || (t >= 130 && t < 155) || (t >= 250 && t < 275)) f.JumpHeld = true;
                if (t == 150 || t == 265) f.DashPressed = true;
                if (t == 170 || t == 280) f.SlashPressed = true;
                if (t == 300) f.CancelEcho = true;
                if (t == 315) f.Freeze = true;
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

        private static float GetEnemyX(WorldView v, string id)
        {
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                if (v.Enemies[i].Id == id) return (v.Enemies[i].X + v.Enemies[i].W * 0.5f) / Tile;
            }
            return -1f;
        }

        private static bool IsCheckpointActive(WorldView v, string id)
        {
            for (int i = 0; i < v.Checkpoints.Count; i++)
            {
                if (v.Checkpoints[i].Id == id && v.Checkpoints[i].Activated) return true;
            }
            return false;
        }

        private static int CountBullets(List<GameEvent> events)
        {
            int count = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == GameEventType.BulletFire) count++;
            }
            return count;
        }

        private static void AssertEnemyDef(EnemyDef e, string id, EnemyKind kind, int tx, int ty, int facing)
        {
            Assert.AreEqual(id, e.Id);
            Assert.AreEqual(kind, e.Kind);
            Assert.AreEqual(tx, e.Tx);
            Assert.AreEqual(ty, e.Ty);
            Assert.AreEqual(facing, e.Facing);
        }

        private static void AssertEnemyIdle(WorldView v, string id, string context)
        {
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                EnemyView e = v.Enemies[i];
                if (e.Id == id && e.Alive)
                {
                    Assert.AreEqual("idle", e.State, string.Format("Enemy {0} should be idle at {1}, was {2}.", id, context, e.State));
                }
            }
        }

        private static void AssertEnemyNotAttacking(WorldView v, string id, string context)
        {
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                EnemyView e = v.Enemies[i];
                if (e.Id == id && e.Alive)
                {
                    Assert.IsTrue(e.State == "idle" || e.State == "patrol",
                        string.Format("Enemy {0} should stay unaggroed at {1}, was {2}.", id, context, e.State));
                }
            }
        }
    }
}
