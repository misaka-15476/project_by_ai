using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_stage_1Tests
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

        private static void ClimbFromSpawnToCheckpoint(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // Tier 1: low spawn floor (3,14) -> step (12..15,13) -> lookout ridge (17..20,12)
            MoveToX(engine, log, events, 11.2f, 180);
            JumpAndLand(engine, log, events, 1f, 12.2f, 15.2f, 13, 120, "LowFloor->Step1", true, -1, 1f, 0f, 1);

            MoveToX(engine, log, events, 14.8f, 120);
            JumpAndLand(engine, log, events, 1f, 17.2f, 20.2f, 12, 120, "Step1->LookoutRidge", true, -1, 1f, 0f, 1);

            // Tier 2: Reverse staircase (RIGHT -> LEFT)
            MoveToX(engine, log, events, 17.6f, 120);
            JumpAndLand(engine, log, events, -1f, 11.2f, 14.8f, 10, 120, "Lookout->ReverseR1", true, -1, -1f, 0f, 1);

            MoveToX(engine, log, events, 11.5f, 120);
            JumpAndLand(engine, log, events, -1f, 5.2f, 8.8f, 8, 120, "ReverseR1->ReverseR2", true, -1, -1f, 0f, 1);

            // Climb up to upper-left eave (2..14,6 -> solid launch deck 15..19,6)
            MoveToX(engine, log, events, 5.5f, 120);
            JumpAndLand(engine, log, events, -1f, 2.2f, 5.8f, 6, 120, "ReverseR2->EaveLeft", true, -1, -1f, 0f, 1);

            // Tier 3: Run east along eave and dash across central chasm to checkpoint s1-cp1(31,8)
            MoveToX(engine, log, events, 19.7f, 260, 0.25f);
            JumpAndLand(engine, log, events, 1f, 28.2f, 34.8f, 9, 180, "EaveDash->CheckpointTerrace", true, 38, 1f, 0f, 1);

            MoveToX(engine, log, events, 31.5f, 120, 0.3f);

            WorldView v = engine.GetWorldView();
            bool cpActivated = false;
            for (int i = 0; i < v.Checkpoints.Count; i++)
            {
                if (v.Checkpoints[i].Id == "s1-cp1" && v.Checkpoints[i].Activated)
                {
                    cpActivated = true;
                }
            }
            Assert.IsTrue(cpActivated, "Checkpoint s1-cp1 should be activated on arrival.");
        }

        [Test]
        public void StructureAndAnchorsAreValid()
        {
            LevelData level = MapLibrary.Build("stage-1");
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, validated.Error);

            Assert.AreEqual("stage-1", level.Id);
            Assert.AreEqual(56, level.Width);
            Assert.AreEqual(18, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(14, level.Spawn.Ty);
            Assert.AreEqual(53, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(TileType.Solid, TileAt(level, 3, 15));
            Assert.AreEqual(TileType.Goal, TileAt(level, 53, 11));
            Assert.AreEqual(TileType.Solid, TileAt(level, 53, 12));

            int goalCount = 0;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    if (TileAt(level, x, y) == TileType.Goal) goalCount++;
                }
            }
            Assert.AreEqual(1, goalCount);

            Assert.AreEqual(1, level.Checkpoints.Count);
            Assert.AreEqual("s1-cp1", level.Checkpoints[0].Id);
            Assert.AreEqual(31, level.Checkpoints[0].Tx);
            Assert.AreEqual(8, level.Checkpoints[0].Ty);
            Assert.AreEqual(TileType.Solid, TileAt(level, 31, 9));

            Assert.AreEqual(1, level.Enemies.Count);
            Assert.AreEqual("s1-t1", level.Enemies[0].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[0].Kind);
            Assert.AreEqual(49, level.Enemies[0].Tx);
            Assert.AreEqual(11, level.Enemies[0].Ty);
            Assert.AreEqual(-1, level.Enemies[0].Facing);

            // Cover parapet at (43,10..11) and rain eave solid roof blocking upward turret LOS
            Assert.AreEqual(TileType.Solid, TileAt(level, 43, 10));
            Assert.AreEqual(TileType.Solid, TileAt(level, 43, 11));
            for (int x = 44; x <= 51; x++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, x, 5), "Turret overhead rain eave should be solid at x=" + x);
            }

            // Build() must return independent data instances each call
            LevelData copy = MapLibrary.Build("stage-1");
            Assert.AreNotSame(level.Grid, copy.Grid);
            Assert.AreNotSame(level.Enemies, copy.Enemies);
            Assert.AreNotSame(level.Checkpoints, copy.Checkpoints);
            Assert.AreNotSame(level.Crystals, copy.Crystals);
            copy.Grid[3 * copy.Width + 3] = (int)TileType.Solid;
            Assert.AreEqual(TileType.Empty, TileAt(level, 3, 3));

            // Clear sightlines:
            // 1. Spawn frames the high checkpoint terrace through the gap between lookout ridge and upper eave
            RaycastHit spawnToCp = Physics2D.RaycastWorld(
                level,
                Array.Empty<SolidRect>(),
                3.5f * Tile,
                13.0f * Tile,
                31.5f * Tile,
                8.0f * Tile);
            Assert.IsFalse(spawnToCp.Hit, "Expected open sightline from spawn to high checkpoint terrace.");

            // 2. Upper eave launch deck reveals the entire route down to Goal(53,11)
            RaycastHit eaveToGoal = Physics2D.RaycastWorld(
                level,
                Array.Empty<SolidRect>(),
                19.5f * Tile,
                5.0f * Tile,
                53.5f * Tile,
                10.5f * Tile);
            Assert.IsFalse(eaveToGoal.Hit, "Expected open sightline from upper eave launch deck to Goal.");

            // 3. Checkpoint terrace sees straight over cover parapet to Goal(53,11)
            RaycastHit cpToGoal = Physics2D.RaycastWorld(
                level,
                Array.Empty<SolidRect>(),
                31.5f * Tile,
                8.0f * Tile,
                53.5f * Tile,
                10.5f * Tile);
            Assert.IsFalse(cpToGoal.Hit, "Expected open sightline from checkpoint terrace to Goal.");
            Assert.LessOrEqual(level.Goal.Ty, level.Spawn.Ty - 3);
            Assert.AreEqual(TileType.Empty, TileAt(level, 53, 10));

            // Turret distance at checkpoint launch edge (35,8) must exceed TurretRange (420px)
            float dx = (49.5f - 35.5f) * Tile;
            float dy = (11.5f - 8.5f) * Tile;
            Assert.Greater(Math.Sqrt(dx * dx + dy * dy), 420.0);

            // Original BuiltinLevels stage-1 stays untouched
            LevelData legacy = BuiltinLevels.GetStageById("stage-1");
            Assert.IsNotNull(legacy);
            Assert.AreEqual(TileType.Spike, TileAt(legacy, 10, 14));
            Assert.AreEqual(TileType.Empty, TileAt(level, 10, 14));
        }

        [Test]
        public void MainlineReverseStaircaseRouteClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-1");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            ClimbFromSpawnToCheckpoint(engine, log, events);

            // Teaching jump from checkpoint terrace (35,9) over gap (36..39) into sheltered zone behind cover (43,10..11)
            MoveToX(engine, log, events, 35.1f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 40.2f, 42.6f, 12, 140, "TeachingJump->CoverShelter", true, -1, 1f, 0f, 1);

            // Jump over cover parapet (43,10..11) and engage/parry or vault over turret s1-t1(49,11) to Goal(53,11)
            MoveToX(engine, log, events, 42.1f, 90, 0.2f);
            JumpAndLand(engine, log, events, 1f, 44.5f, 47.8f, 12, 140, "Shelter->CombatLane", true, -1, 1f, 0f, 1);

            // Clear past turret toward Goal(53,11), slashing any incoming bolt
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
                float cx = CenterX(v.Player);
                if (v.Player.Grounded && cx > 46.8f && cx < 49.0f)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else if (!v.Player.Grounded && v.Player.Vy < 0f)
                {
                    input.JumpHeld = true;
                }
                if (v.Bullets.Count > 0 && i % 8 == 0)
                {
                    input.SlashPressed = true;
                }
                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5} parries={6}",
                cleared,
                end.Tick,
                end.ElapsedSec,
                end.DeathCount,
                end.Player.Hp,
                end.Player.MaxHp,
                end.ParryCount));

            Assert.IsTrue(cleared, "Mainline reverse-staircase route must clear stage-1.");
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsTrue(end.ElapsedSec <= level.ParTimeSec);
        }

        [Test]
        public void AlternateRainEaveNoDamageBypassReachesGoal()
        {
            LevelData level = MapLibrary.Build("stage-1");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            ClimbFromSpawnToCheckpoint(engine, log, events);

            // Take rain-eave no-damage bypass right above checkpoint s1-cp1(31,8)
            MoveToX(engine, log, events, 32.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 32.2f, 35.8f, 7, 120, "Checkpoint->EaveStep", true, -1, 1f, 0f, 1);

            MoveToX(engine, log, events, 35.3f, 90, 0.2f);
            JumpAndLand(engine, log, events, 1f, 38.2f, 43.8f, 5, 120, "EaveStep->RainEave", true, -1, 1f, 0f, 1);

            // Run across solid rain eave (44..51,5) completely shielded from s1-t1(49,11) and drop into Goal(53,11)
            bool cleared = false;
            int shotsFiredOnEave = 0;
            for (int i = 0; i < 420; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    cleared = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = CenterX(v.Player) > 53.6f ? -1f : 1f;
                int before = events.Count;
                Step(engine, input, log, events);
                for (int e = before; e < events.Count; e++)
                {
                    if (events[e].Type == GameEventType.BulletFire && CenterX(v.Player) >= 44f)
                    {
                        shotsFiredOnEave++;
                    }
                }
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Bypass] cleared={0} endX={1:F2} endY={2:F2} ticks={3} sec={4:F2}s deaths={5} hp={6}/{7} shotsOnEave={8}",
                cleared,
                CenterX(end.Player),
                FootY(end.Player),
                end.Tick,
                end.ElapsedSec,
                end.DeathCount,
                end.Player.Hp,
                end.Player.MaxHp,
                shotsFiredOnEave));

            Assert.IsTrue(cleared, "Rain-eave bypass route must clear stage-1.");
            Assert.AreEqual(0, end.DeathCount);
            Assert.AreEqual(end.Player.MaxHp, end.Player.Hp, "Bypass must be no-damage.");
            Assert.AreEqual(0, shotsFiredOnEave, "Solid rain eave must block turret from firing on bypass runner.");
        }

        [Test]
        public void TeachingJumpIsSafeAndFirstShotHitsCover()
        {
            LevelData level = MapLibrary.Build("stage-1");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            ClimbFromSpawnToCheckpoint(engine, log, events);

            // 1. Teaching jump launch area (31..35, 8): stand right at the launch edge for 2s (240 ticks)
            MoveToX(engine, log, events, 35.15f, 120, 0.2f);
            int bulletsBeforeWait = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == GameEventType.BulletFire) bulletsBeforeWait++;
            }

            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
                for (int e = 0; e < v.Enemies.Count; e++)
                {
                    if (v.Enemies[e].Id == "s1-t1")
                    {
                        Assert.AreEqual("idle", v.Enemies[e].State.ToLowerInvariant(),
                            "Turret s1-t1 must remain idle while player lines up at teaching jump edge.");
                    }
                }
            }

            int bulletsAfterWait = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == GameEventType.BulletFire) bulletsAfterWait++;
            }
            Assert.AreEqual(bulletsBeforeWait, bulletsAfterWait, "No bullet may fire at the teaching jump launch edge.");
            Assert.AreEqual(engine.GetWorldView().Player.MaxHp, engine.GetWorldView().Player.Hp);

            // 2. Execute the teaching jump over gap (36..39) into landing shelter behind cover (43,10..11)
            JumpAndLand(engine, log, events, 1f, 40.2f, 42.6f, 12, 140, "TeachingJump->Shelter", true, -1, 1f, 0f, 1);

            bool sawFirstBullet = false;
            float minBulletX = float.MaxValue;
            float coverLeftPx = 43f * Tile;
            int shotsTotal = 0;

            for (int i = 0; i < 220; i++)
            {
                WorldView v = engine.GetWorldView();
                int before = events.Count;
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);

                for (int e = before; e < events.Count; e++)
                {
                    if (events[e].Type == GameEventType.BulletFire)
                    {
                        sawFirstBullet = true;
                        shotsTotal++;
                    }
                }

                for (int b = 0; b < v.Bullets.Count; b++)
                {
                    if (v.Bullets[b].Active && v.Bullets[b].Owner == BulletOwner.Enemy)
                    {
                        sawFirstBullet = true;
                        if (v.Bullets[b].X < minBulletX)
                        {
                            minBulletX = v.Bullets[b].X;
                        }
                        Assert.GreaterOrEqual(v.Bullets[b].X, coverLeftPx - 2f,
                            "First turret shot must be stopped by cover parapet at column 43.");
                    }
                }
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[CoverCheck] sawFirstBullet={0} shots={1} minBulletX={2:F1}px coverLeft={3:F1}px playerX={4:F1}px hp={5}/{6}",
                sawFirstBullet,
                shotsTotal,
                minBulletX,
                coverLeftPx,
                end.Player.X + end.Player.W * 0.5f,
                end.Player.Hp,
                end.Player.MaxHp));

            Assert.IsTrue(sawFirstBullet, "Turret should wake up during the landing arc and fire its first shot toward the landing shelter.");
            Assert.AreEqual(end.Player.MaxHp, end.Player.Hp, "Cover parapet must fully shield the player from the first shot.");
        }

        [Test]
        public void AntiCheeseDropThroughEchoAndCancelWork()
        {
            LevelData level = MapLibrary.Build("stage-1");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Climb to R1 (11..14,10) and verify down+jump drops safely back toward floor
            MoveToX(engine, log, events, 11.2f, 180);
            JumpAndLand(engine, log, events, 1f, 12.2f, 15.2f, 13, 120, "Floor->Step1", true, -1, 1f, 0f, 1);

            InputFrame drop = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            drop.MoveY = 1f;
            drop.JumpPressed = true;
            drop.JumpHeld = true;
            Step(engine, drop, log, events);
            for (int i = 0; i < 60; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            Assert.IsTrue(engine.GetWorldView().Player.Grounded);
            Assert.AreEqual(15f, FootY(engine.GetWorldView().Player), 0.15f, "Down+Jump on one-way platform should drop safely to spawn floor.");

            // 2. Test Echo record, summon, and V cancel (CancelEcho)
            InputFrame echoStart = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            echoStart.EchoPressed = true;
            Step(engine, echoStart, log, events);
            Assert.AreEqual(EchoState.Recording, engine.GetWorldView().Player.EchoState);

            for (int i = 0; i < 20; i++)
            {
                InputFrame move = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
                move.MoveX = -1f;
                Step(engine, move, log, events);
            }
            InputFrame echoSpawn = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            echoSpawn.EchoPressed = true;
            Step(engine, echoSpawn, log, events);
            Assert.IsTrue(engine.GetWorldView().Echo.Active);

            InputFrame echoCancel = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            echoCancel.CancelEcho = true;
            Step(engine, echoCancel, log, events);
            Assert.IsFalse(engine.GetWorldView().Echo.Active, "CancelEcho (V) must clear active echo cleanly.");

            // 3. Verify naive direct jump+dash from lookout ridge (20,12) does NOT trivially reach checkpoint top (28..35,9)
            GameEngine cheeseEngine = new GameEngine(MapLibrary.Build("stage-1"), GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> cheeseLog = new List<InputFrame>();
            List<GameEvent> cheeseEvents = new List<GameEvent>();
            MoveToX(cheeseEngine, cheeseLog, cheeseEvents, 11.2f, 180);
            JumpAndLand(cheeseEngine, cheeseLog, cheeseEvents, 1f, 12.2f, 15.2f, 13, 120, "Cheese->Step1", true, -1, 1f, 0f, 1);
            MoveToX(cheeseEngine, cheeseLog, cheeseEvents, 14.8f, 120);
            JumpAndLand(cheeseEngine, cheeseLog, cheeseEvents, 1f, 17.2f, 20.2f, 12, 120, "Cheese->Lookout", true, -1, 1f, 0f, 1);
            MoveToX(cheeseEngine, cheeseLog, cheeseEvents, 20.4f, 120, 0.25f);

            bool landedOnCheckpointTop = false;
            for (int i = 0; i < 120; i++)
            {
                WorldView v = cheeseEngine.GetWorldView();
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                if (i == 0)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else
                {
                    input.JumpHeld = v.Player.Vy < 0f;
                    if (i == 35)
                    {
                        input.DashPressed = true;
                        input.MoveX = 1f;
                        input.MoveY = 0f;
                    }
                }
                Step(cheeseEngine, input, cheeseLog, cheeseEvents);
                WorldView after = cheeseEngine.GetWorldView();
                if (after.Player.Grounded && CenterX(after.Player) >= 28f && FootY(after.Player) <= 9.2f)
                {
                    landedOnCheckpointTop = true;
                    break;
                }
            }
            Assert.IsFalse(landedOnCheckpointTop, "Naive direct jump+dash from lookout ridge should not skip the reverse staircase onto row 9.");
        }

        [Test]
        public void DeliberateFailureAndCheckpointRecoveryClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-1");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Activate checkpoint s1-cp1(31,8)
            ClimbFromSpawnToCheckpoint(engine, log, events);
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);

            // 2. Deliberately walk into spike pit at (36..39,16)
            int initialDeaths = engine.GetWorldView().DeathCount;
            bool respawned = false;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount > initialDeaths && v.Player.Alive && v.Player.Grounded)
                {
                    respawned = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = v.DeathCount == initialDeaths ? 1f : 0f;
                Step(engine, input, log, events);
            }

            WorldView afterDeath = engine.GetWorldView();
            Assert.IsTrue(respawned, string.Format(
                "Walking into spike pit (36..39,16) should kill and respawn player (ended x={0:F2}, y={1:F2}, deaths={2}, alive={3}).",
                CenterX(afterDeath.Player), FootY(afterDeath.Player), afterDeath.DeathCount, afterDeath.Player.Alive));
            Assert.AreEqual(1, afterDeath.DeathCount);
            Assert.AreEqual(31.5f, CenterX(afterDeath.Player), 0.7f, "Should respawn at checkpoint s1-cp1(31,8), not spawn(3,14).");
            Assert.AreEqual(9f, FootY(afterDeath.Player), 0.2f);

            // 3. Recover from checkpoint via rain eave bypass and reach Goal(53,11)
            MoveToX(engine, log, events, 32.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 32.2f, 35.8f, 7, 120, "Recover->EaveStep", true, -1, 1f, 0f, 1);
            MoveToX(engine, log, events, 35.3f, 90, 0.2f);
            JumpAndLand(engine, log, events, 1f, 38.2f, 43.8f, 5, 120, "Recover->RainEave", true, -1, 1f, 0f, 1);

            bool cleared = false;
            for (int i = 0; i < 420; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    cleared = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = CenterX(v.Player) > 53.6f ? -1f : 1f;
                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                cleared,
                end.Tick,
                end.ElapsedSec,
                end.DeathCount,
                end.Player.Hp,
                end.Player.MaxHp));

            Assert.IsTrue(cleared, "Must recover cleanly from checkpoint death to clear stage-1.");
            Assert.AreEqual(1, end.DeathCount);
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("stage-1");
            const int ticks = 360;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 110) f.MoveX = 1f;
                else if (t < 200) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 55 || t == 135 || t == 220) f.JumpPressed = true;
                if ((t >= 55 && t < 78) || (t >= 135 && t < 160) || (t >= 220 && t < 245)) f.JumpHeld = true;
                if (t == 150 || t == 255) f.DashPressed = true;
                if (t == 175 || t == 270) f.SlashPressed = true;
                if (t == 20 || t == 90) f.EchoPressed = true;
                if (t == 125) f.CancelEcho = true;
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
                report.Passed,
                report.Hashes.Hz60,
                report.StepP99Ms,
                report.TicksVerified));

            Assert.IsTrue(report.Passed);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(ticks, report.TicksVerified);
        }
    }
}
