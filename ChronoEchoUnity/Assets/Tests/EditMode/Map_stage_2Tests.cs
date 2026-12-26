using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_stage_2Tests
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
            int stopMoveWhenInRange = 0)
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
                    else if (stopMoveWhenInRange == 1 && cx >= minTargetX + 0.15f && cx <= maxTargetX - 0.15f)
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
            int recordTicks = 20)
        {
            InputFrame start = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            start.EchoPressed = true;
            Step(engine, start, log, events);
            WaitTicks(engine, log, events, recordTicks);
            InputFrame spawn = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            spawn.EchoPressed = true;
            Step(engine, spawn, log, events);
        }

        private static void PassGate1ToCheckpoint(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // Move onto plate s2-p1(9..10,14) and leave a stationary echo holding it
            MoveToX(engine, log, events, 10.0f, 180, 0.2f);
            RecordStationaryEcho(engine, log, events, 18);
            Assert.IsTrue(engine.GetWorldView().Echo.Active, "Echo should be active on s2-p1.");

            // Walk & dash through gate s2-g1(16,11..14) once it opens to checkpoint s2-cp1(20,14)
            WaitTicks(engine, log, events, 30);
            MoveToX(engine, log, events, 20.4f, 240, 0.25f);

            WorldView v = engine.GetWorldView();
            bool cpActivated = false;
            for (int i = 0; i < v.Checkpoints.Count; i++)
            {
                if (v.Checkpoints[i].Id == "s2-cp1" && v.Checkpoints[i].Activated)
                {
                    cpActivated = true;
                }
            }
            Assert.IsTrue(cpActivated, "Checkpoint s2-cp1 should be activated after passing s2-g1.");
        }

        private static void ClimbToCentralBridge(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // s2-cp1(20,14) -> R13(18..20,13) -> R11(21..24,11) -> R09(24..26,9) -> R07 solid bridge(28..36,7)
            MoveToX(engine, log, events, 19.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, 0f, 18.2f, 20.8f, 13, 120, "CP->BridgeStep1", true, -1, 1f, 0f, 1);

            MoveToX(engine, log, events, 20.3f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 21.2f, 24.4f, 11, 120, "Step1->BridgeStep2", true, -1, 1f, 0f, 1);

            MoveToX(engine, log, events, 23.6f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 24.2f, 26.8f, 9, 120, "Step2->BridgeStep3", true, -1, 1f, 0f, 1);

            MoveToX(engine, log, events, 26.2f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 28.4f, 34.5f, 7, 140, "Step3->CentralObservationBridge", true, -1, 1f, 0f, 1);
        }

        private static void OpenGate2AndClear(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            MoveToX(engine, log, events, 49.0f, 260, 0.25f);
            RecordStationaryEcho(engine, log, events, 18);
            WaitTicks(engine, log, events, 30);

            bool cleared = false;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    cleared = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                Step(engine, input, log, events);
            }
            Assert.IsTrue(cleared, "Player should pass through opened s2-g2 and reach Goal(57,14).");
        }

        [Test]
        public void StructureAndAnchorsAreValid()
        {
            LevelData level = MapLibrary.Build("stage-2");
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, validated.Error);

            Assert.AreEqual("stage-2", level.Id);
            Assert.IsTrue(level.Chapter, "MapLibrary.Build should enable Chapter mode for dual-echo.");
            Assert.AreEqual(60, level.Width);
            Assert.AreEqual(18, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(14, level.Spawn.Ty);
            Assert.AreEqual(57, level.Goal.Tx);
            Assert.AreEqual(14, level.Goal.Ty);
            Assert.AreEqual(TileType.Solid, TileAt(level, 3, 15));
            Assert.AreEqual(TileType.Goal, TileAt(level, 57, 14));
            Assert.AreEqual(TileType.Solid, TileAt(level, 57, 15));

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
            Assert.AreEqual("s2-p1", level.Plates[0].Id);
            Assert.AreEqual(9, level.Plates[0].Tx);
            Assert.AreEqual(14, level.Plates[0].Ty);
            Assert.AreEqual(2, level.Plates[0].WidthTiles);
            Assert.AreEqual("s2-p2", level.Plates[1].Id);
            Assert.AreEqual(48, level.Plates[1].Tx);
            Assert.AreEqual(14, level.Plates[1].Ty);
            Assert.AreEqual(2, level.Plates[1].WidthTiles);

            // Gates (HeightTiles must be within 1..10, lintel y=1..10 must be solid '#')
            Assert.AreEqual(2, level.Gates.Count);
            Assert.AreEqual("s2-g1", level.Gates[0].Id);
            Assert.AreEqual(16, level.Gates[0].Tx);
            Assert.AreEqual(11, level.Gates[0].Ty);
            Assert.AreEqual(4, level.Gates[0].HeightTiles);
            Assert.AreEqual("s2-p1", level.Gates[0].PlateId);
            Assert.IsFalse(level.Gates[0].Inverted);

            Assert.AreEqual("s2-g2", level.Gates[1].Id);
            Assert.AreEqual(54, level.Gates[1].Tx);
            Assert.AreEqual(11, level.Gates[1].Ty);
            Assert.AreEqual(4, level.Gates[1].HeightTiles);
            Assert.AreEqual("s2-p2", level.Gates[1].PlateId);
            Assert.IsFalse(level.Gates[1].Inverted);

            for (int y = 1; y <= 10; y++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, 16, y), "s2-g1 upper lintel must be solid at y=" + y);
                Assert.AreEqual(TileType.Solid, TileAt(level, 54, y), "s2-g2 upper lintel must be solid at y=" + y);
            }
            for (int y = 11; y <= 14; y++)
            {
                Assert.AreEqual(TileType.Empty, TileAt(level, 16, y), "s2-g1 doorway must be empty at y=" + y);
                Assert.AreEqual(TileType.Empty, TileAt(level, 54, y), "s2-g2 doorway must be empty at y=" + y);
            }

            // Checkpoint
            Assert.AreEqual(1, level.Checkpoints.Count);
            Assert.AreEqual("s2-cp1", level.Checkpoints[0].Id);
            Assert.AreEqual(20, level.Checkpoints[0].Tx);
            Assert.AreEqual(14, level.Checkpoints[0].Ty);

            // Enemies
            Assert.AreEqual(3, level.Enemies.Count);
            Assert.AreEqual("s2-t1", level.Enemies[0].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[0].Kind);
            Assert.AreEqual(32, level.Enemies[0].Tx);
            Assert.AreEqual(14, level.Enemies[0].Ty);
            Assert.AreEqual(-1, level.Enemies[0].Facing);

            Assert.AreEqual("s2-t2", level.Enemies[1].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[1].Kind);
            Assert.AreEqual(41, level.Enemies[1].Tx);
            Assert.AreEqual(14, level.Enemies[1].Ty);
            Assert.AreEqual(-1, level.Enemies[1].Facing);

            Assert.AreEqual("s2-t3", level.Enemies[2].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[2].Kind);
            Assert.AreEqual(51, level.Enemies[2].Tx);
            Assert.AreEqual(9, level.Enemies[2].Ty);
            Assert.AreEqual(-1, level.Enemies[2].Facing);

            // Independent Build()
            LevelData copy = MapLibrary.Build("stage-2");
            Assert.AreNotSame(level.Grid, copy.Grid);
            Assert.AreNotSame(level.Plates, copy.Plates);
            Assert.AreNotSame(level.Gates, copy.Gates);
            Assert.AreNotSame(level.Enemies, copy.Enemies);
            copy.Grid[5 * copy.Width + 5] = (int)TileType.Solid;
            Assert.AreEqual(TileType.Empty, TileAt(level, 5, 5));

            // Critical sightline & safety checks:
            // 1. Cover parapet (24,13..14) blocks s2-t1(32,14) from shooting checkpoint s2-cp1(20,14)
            RaycastHit t1ToCp = Physics2D.RaycastWorld(
                level, Array.Empty<SolidRect>(),
                32.5f * Tile, 14.5f * Tile,
                20.5f * Tile, 14.5f * Tile);
            Assert.IsTrue(t1ToCp.Hit, "Cover parapet at x=24 must block s2-t1 LOS to checkpoint s2-cp1.");

            // 2. Mid divider (35,13..14) decouples s2-t1 and s2-t2 firing phases
            RaycastHit t1ToT2 = Physics2D.RaycastWorld(
                level, Array.Empty<SolidRect>(),
                32.5f * Tile, 14.5f * Tile,
                41.5f * Tile, 14.5f * Tile);
            Assert.IsTrue(t1ToT2.Hit, "Mid divider at x=35 must separate s2-t1 and s2-t2 fire lanes.");

            // 3. Solid central observation bridge (28..36,7) blocks both t1 and t2 from firing at bridge center (32,6)
            RaycastHit t1ToBridge = Physics2D.RaycastWorld(
                level, Array.Empty<SolidRect>(),
                32.5f * Tile, 14.5f * Tile,
                32.5f * Tile, 6.5f * Tile);
            Assert.IsTrue(t1ToBridge.Hit, "Solid central bridge must block s2-t1 upward LOS.");

            RaycastHit t2ToBridge = Physics2D.RaycastWorld(
                level, Array.Empty<SolidRect>(),
                41.5f * Tile, 14.5f * Tile,
                32.5f * Tile, 6.5f * Tile);
            Assert.IsTrue(t2ToBridge.Hit, "Solid central bridge must block s2-t2 diagonal LOS to observation point.");

            // 4. Bridge observation point (35,6) is outside s2-t3 range (420px)
            float dx3 = (51.5f - 35.5f) * Tile;
            float dy3 = (9.5f - 6.5f) * Tile;
            Assert.Greater(Math.Sqrt(dx3 * dx3 + dy3 * dy3), 420.0, "Central bridge must lie beyond s2-t3 TurretRange.");

            // 5. Pedestal (51..53,10) shields plate s2-p2(48..49,14) from vertical ambushes by s2-t3(51,9)
            RaycastHit t3ToP2 = Physics2D.RaycastWorld(
                level, Array.Empty<SolidRect>(),
                51.5f * Tile, 9.5f * Tile,
                48.5f * Tile, 14.53f * Tile);
            Assert.IsTrue(t3ToP2.Hit, "Turret pedestal (51..53,10) must shield plate s2-p2 during echo recording.");

            // Legacy BuiltinLevels stage-2 must stay untouched (lintel gap at y=1..3 in legacy)
            LevelData legacy = BuiltinLevels.GetStageById("stage-2");
            Assert.IsNotNull(legacy);
            Assert.AreEqual(TileType.Empty, TileAt(legacy, 16, 2));
            Assert.AreEqual(TileType.Solid, TileAt(level, 16, 2));
        }

        [Test]
        public void AntiCheeseClosedGatesCannotBeBypassed()
        {
            LevelData level = MapLibrary.Build("stage-2");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Try rushing, jumping, wall-jumping, and dashing straight through closed gate s2-g1(16,11..14)
            for (int t = 0; t < 480; t++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                if (t % 42 == 0)
                {
                    input.JumpPressed = true;
                }
                input.JumpHeld = (t % 42) < 28;
                if (t % 55 == 20)
                {
                    input.DashPressed = true;
                    input.MoveX = 1f;
                    input.MoveY = -1f;
                }
                Step(engine, input, log, events);
                Assert.Less(CenterX(engine.GetWorldView().Player), 16.0f,
                    "Closed gate s2-g1 and solid lintel must block all bypass attempts.");
            }

            // 2. Verify Down+Jump drops safely off inner-ring one-way step (4..6,13)
            MoveToX(engine, log, events, 5.0f, 180, 0.25f);
            JumpAndLand(engine, log, events, 0f, 4.1f, 6.9f, 13, 120, "Floor->InnerStep", true, -1, 1f, 0f, 1);
            InputFrame drop = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            drop.MoveY = 1f;
            drop.JumpPressed = true;
            drop.JumpHeld = true;
            Step(engine, drop, log, events);
            WaitTicks(engine, log, events, 50);
            Assert.IsTrue(engine.GetWorldView().Player.Grounded);
            Assert.AreEqual(15f, FootY(engine.GetWorldView().Player), 0.15f);

            // 3. Verify dual-echo (Partner + Echo) swap and V cancel (CancelEcho clears both)
            RecordStationaryEcho(engine, log, events, 14);
            Assert.IsTrue(engine.GetWorldView().Echo.Active);

            MoveToX(engine, log, events, 7.5f, 120, 0.25f);
            RecordStationaryEcho(engine, log, events, 14);
            Assert.IsTrue(engine.GetWorldView().Echo.Active, "Second echo should be active.");

            InputFrame cancel = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            cancel.CancelEcho = true;
            Step(engine, cancel, log, events);
            Assert.IsFalse(engine.GetWorldView().Echo.Active, "CancelEcho (V) must clear active echo.");

            // 4. Verify closed gate s2-g2(54,11..14) cannot be bypassed either
            GameEngine g2Engine = new GameEngine(MapLibrary.Build("stage-2"), GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> g2Log = new List<InputFrame>();
            List<GameEvent> g2Events = new List<GameEvent>();
            PassGate1ToCheckpoint(g2Engine, g2Log, g2Events);
            ClimbToCentralBridge(g2Engine, g2Log, g2Events);

            // Fly/run straight east toward closed s2-g2 without touching s2-p2
            MoveToX(g2Engine, g2Log, g2Events, 35.8f, 120, 0.2f);
            JumpAndLand(g2Engine, g2Log, g2Events, 1f, 39.2f, 42.8f, 9, 140, "Bridge->EastStep", true, -1, 1f, 0f, 1);
            MoveToX(g2Engine, g2Log, g2Events, 42.0f, 120, 0.25f);
            JumpAndLand(g2Engine, g2Log, g2Events, 1f, 44.1f, 47.9f, 8, 120, "EastStep->OuterHigh", true, -1, 1f, 0f, 1);

            for (int t = 0; t < 240; t++)
            {
                WorldView v = g2Engine.GetWorldView();
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                if (t % 42 == 0) input.JumpPressed = true;
                input.JumpHeld = (t % 42) < 28;
                if (t % 55 == 20)
                {
                    input.DashPressed = true;
                    input.MoveX = 1f;
                    input.MoveY = -1f;
                }
                Step(g2Engine, input, g2Log, g2Events);
                Assert.Less(CenterX(g2Engine.GetWorldView().Player), 54.0f,
                    "Closed gate s2-g2 and solid lintel must block all bypass attempts.");
            }
        }

        [Test]
        public void CentralObservationBridgeIsCompletelySafe()
        {
            LevelData level = MapLibrary.Build("stage-2");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            PassGate1ToCheckpoint(engine, log, events);

            // Stand quietly at checkpoint s2-cp1(20,14) for 2s -> s2-t1 must remain idle
            int shotsBefore = CountBullets(events);
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
                AssertTurretIdle(v, "s2-t1", "checkpoint s2-cp1");
            }
            Assert.AreEqual(shotsBefore, CountBullets(events), "No bullet may fire at safe checkpoint s2-cp1.");

            // Climb onto solid central observation bridge (28..36,7) and stand 2s at center (32,6)
            ClimbToCentralBridge(engine, log, events);
            MoveToX(engine, log, events, 32.0f, 120, 0.3f);

            int bridgeShotsBefore = CountBullets(events);
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
                AssertTurretIdle(v, "s2-t1", "central observation bridge");
                AssertTurretIdle(v, "s2-t2", "central observation bridge");
                AssertTurretIdle(v, "s2-t3", "central observation bridge");
            }
            Assert.AreEqual(bridgeShotsBefore, CountBullets(events), "No turret may fire at the central observation bridge.");
            Assert.AreEqual(engine.GetWorldView().Player.MaxHp, engine.GetWorldView().Player.Hp);
        }

        [Test]
        public void MainlineDualLoopWithEchoClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-2");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Inner ring: record echo on s2-p1(9..10,14) and cross s2-g1(16,11..14) to s2-cp1(20,14)
            PassGate1ToCheckpoint(engine, log, events);

            // Central observation bridge: observe dual rings & staggered turrets safely
            ClimbToCentralBridge(engine, log, events);

            // Descend east onto outer ring, pass s2-t3 pedestal safely, leave echo on s2-p2(48..49,14)
            MoveToX(engine, log, events, 35.8f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 39.2f, 42.8f, 9, 140, "Bridge->EastStep", true, -1, 1f, 0f, 1);

            // Walk off east step to outer ring floor (44..47,14)
            MoveToX(engine, log, events, 42.5f, 120, 0.2f);
            for (int i = 0; i < 90; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && FootY(v.Player) >= 14.8f) break;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                Step(engine, input, log, events);
            }

            OpenGate2AndClear(engine, log, events);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.Player.MaxHp));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(0, end.DeathCount);
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec);
        }

        [Test]
        public void AlternateAirSpeedrunRouteClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-2");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            PassGate1ToCheckpoint(engine, log, events);
            ClimbToCentralBridge(engine, log, events);

            // Speedrun line: jump + dash from bridge right edge (36,6) through crystal s2-c2(40,5) onto R08(44..47,8)
            // First dash grabs s2-c2 to refresh DashReady, then second dash lands straight on R08 bypassing t1, t2, and both spike pits!
            MoveToX(engine, log, events, 36.2f, 120, 0.25f);
            bool landedR08 = false;
            bool pickedCrystal = false;
            bool didSecondDash = false;
            for (int i = 0; i < 160; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = CenterX(p);
                float fy = FootY(p);
                if (i > 4 && p.Grounded && cx >= 44.1f && cx <= 47.9f && Math.Abs(fy - 8f) < 0.15f)
                {
                    landedR08 = true;
                    break;
                }
                for (int c = 0; c < v.Crystals.Count; c++)
                {
                    if (v.Crystals[c].Id == "s2-c2" && !v.Crystals[c].Active) pickedCrystal = true;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx > 47.2f ? -1f : 1f;
                if (i == 0)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else
                {
                    input.JumpHeld = p.Vy < 0f && i < 20;
                    if (i == 18)
                    {
                        input.DashPressed = true;
                        input.MoveX = 1f;
                        input.MoveY = 0f;
                    }
                    else if (pickedCrystal && !didSecondDash && p.DashReady && !p.Dashing && i >= 38)
                    {
                        didSecondDash = true;
                        input.DashPressed = true;
                        input.MoveX = 1f;
                        input.MoveY = 0f;
                    }
                }
                Step(engine, input, log, events);
            }
            WorldView afterDash = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[AirDash] picked={0} secondDash={1} landedR08={2} x={3:F2} footY={4:F2}",
                pickedCrystal, didSecondDash, landedR08, CenterX(afterDash.Player), FootY(afterDash.Player)));
            Assert.IsTrue(pickedCrystal, "Air speedrun line should pick crystal s2-c2(40,5).");
            Assert.IsTrue(landedR08, string.Format(
                "Double-dash speedrun via s2-c2 should land on R08(44..47,8), ended x={0:F2} footY={1:F2} grounded={2}.",
                CenterX(afterDash.Player), FootY(afterDash.Player), afterDash.Player.Grounded));

            // Drop directly past s2-t3 to s2-p2(48..49,14) and open s2-g2
            MoveToX(engine, log, events, 47.5f, 120, 0.2f);
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && FootY(v.Player) >= 14.8f) break;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = CenterX(v.Player) < 48.8f ? 1f : 0f;
                Step(engine, input, log, events);
            }

            OpenGate2AndClear(engine, log, events);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[AirSpeedrun] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.Player.MaxHp));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(0, end.DeathCount);
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec);
        }

        [Test]
        public void AlternateLowerCombatRouteClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-2");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            PassGate1ToCheckpoint(engine, log, events);

            // Vault parapet (24,13..14) -> jump over spikes (27..28,14) -> push past s2-t1(32,14) to mid divider (35,13..14)
            MoveToX(engine, log, events, 23.2f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 24.0f, 25.0f, 13, 120, "Lower->Parapet1", true, -1, 1f, 0f, 1);
            JumpAndLand(engine, log, events, 1f, 29.2f, 31.8f, 15, 140, "Parapet1->T1Lane", true, -1, 1f, 0f, 1);

            // Confirm s2-t2(41,14) stays blocked behind mid divider (35,13..14) while player fights at x=30..31
            WorldView mid = engine.GetWorldView();
            AssertTurretIdle(mid, "s2-t2", "west of mid divider x=35");

            // Jump onto mid divider (35,13..14), slash any incoming shot, then leap spikes (38..39,14) into outer ring
            MoveToX(engine, log, events, 34.0f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 35.0f, 36.0f, 13, 140, "T1Lane->MidDivider", true, -1, 1f, 0f, 1);
            JumpAndLand(engine, log, events, 1f, 40.2f, 43.8f, 15, 140, "MidDivider->T2Lane", true, -1, 1f, 0f, 1);

            OpenGate2AndClear(engine, log, events);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[LowerCombat] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.Player.MaxHp));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(0, end.DeathCount);
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec);
        }

        [Test]
        public void DeliberateFailureAndCheckpointRecoveryClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-2");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Activate checkpoint s2-cp1(20,14)
            PassGate1ToCheckpoint(engine, log, events);
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);

            // 2. Deliberately vault parapet (24,13..14) and step into spikes at (27..28,14) until death
            MoveToX(engine, log, events, 23.2f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 24.0f, 25.0f, 13, 120, "Vault->ParapetTop", true, -1, 1f, 0f, 1);

            bool respawned = false;
            for (int i = 0; i < 360; i++)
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
                    input.MoveX = CenterX(v.Player) < 27.6f ? 1f : (CenterX(v.Player) > 28.4f ? -1f : 0f);
                }
                Step(engine, input, log, events);
            }

            WorldView afterDeath = engine.GetWorldView();
            Assert.IsTrue(respawned, string.Format(
                "Stepping into spike pit (27..28,14) should kill and respawn player (x={0:F2}, y={1:F2}, deaths={2}, hp={3}).",
                CenterX(afterDeath.Player), FootY(afterDeath.Player), afterDeath.DeathCount, afterDeath.Player.Hp));
            Assert.AreEqual(1, afterDeath.DeathCount);
            Assert.AreEqual(20.5f, CenterX(afterDeath.Player), 0.8f, "Should respawn at checkpoint s2-cp1(20,14), not spawn(3,14).");
            Assert.AreEqual(15f, FootY(afterDeath.Player), 0.2f);

            // 3. Recover cleanly via central bridge & air speedrun to Goal(57,14)
            ClimbToCentralBridge(engine, log, events);
            MoveToX(engine, log, events, 35.8f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 39.2f, 42.8f, 9, 140, "Recover->EastStep", true, -1, 1f, 0f, 1);
            MoveToX(engine, log, events, 42.5f, 120, 0.2f);
            for (int i = 0; i < 90; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && FootY(v.Player) >= 14.8f) break;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                Step(engine, input, log, events);
            }
            OpenGate2AndClear(engine, log, events);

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
            LevelData level = MapLibrary.Build("stage-2");
            const int ticks = 360;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 110) f.MoveX = 1f;
                else if (t < 180) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 45 || t == 140 || t == 220) f.JumpPressed = true;
                if ((t >= 45 && t < 68) || (t >= 140 && t < 164) || (t >= 220 && t < 245)) f.JumpHeld = true;
                if (t == 150 || t == 255) f.DashPressed = true;
                if (t == 175 || t == 270) f.SlashPressed = true;
                if (t == 105 || t == 125 || t == 210) f.EchoPressed = true;
                if (t == 290) f.CancelEcho = true;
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

        private static int CountBullets(List<GameEvent> events)
        {
            int count = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == GameEventType.BulletFire) count++;
            }
            return count;
        }

        private static void AssertTurretIdle(WorldView v, string id, string contextLabel)
        {
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                if (v.Enemies[i].Id == id)
                {
                    Assert.AreEqual("idle", v.Enemies[i].State.ToLowerInvariant(),
                        string.Format("Turret {0} must remain idle at {1}.", id, contextLabel));
                }
            }
        }
    }
}
