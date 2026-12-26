using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_stage_3Tests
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
                "MoveToX({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}, hp={5}",
                targetX,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Alive,
                end.Player.Hp));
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
            int stopMoveWhenInRange = 0,
            bool slashOnBullets = false)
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

                if (slashOnBullets && v.Bullets.Count > 0 && i % 6 == 0)
                {
                    input.SlashPressed = true;
                }

                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "{0}: failed to land x=[{1:F1},{2:F1}] row={3} (ended x={4:F2}, footY={5:F2}, grounded={6}, alive={7}, deaths={8}, hp={9})",
                label,
                minTargetX,
                maxTargetX,
                surfaceRow,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Alive,
                end.DeathCount,
                end.Player.Hp));
        }

        private static bool HasEnemy(LevelData level, string id, EnemyKind kind, int tx, int ty, int facing)
        {
            for (int i = 0; i < level.Enemies.Count; i++)
            {
                EnemyDef e = level.Enemies[i];
                if (e.Id == id && e.Kind == kind && e.Tx == tx && e.Ty == ty && e.Facing == facing)
                {
                    return true;
                }
            }
            return false;
        }

        private static void ClimbToFurnaceRoofBackline(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // Spawn(3,14) -> R13 step(4..7,13) -> R11 step(2..5,11) -> R09 bridge(7..12,9)
            MoveToX(engine, log, events, 3.6f, 120);
            JumpAndLand(engine, log, events, 1f, 4.2f, 7.6f, 13, 120, "Spawn->Step13", true, -1, 1f, 0f, 1);

            MoveToX(engine, log, events, 4.4f, 120);
            JumpAndLand(engine, log, events, -1f, 2.2f, 5.6f, 11, 120, "Step13->Step11", true, -1, -1f, 0f, 1);

            MoveToX(engine, log, events, 5.6f, 120);
            JumpAndLand(engine, log, events, 1f, 7.2f, 12.6f, 9, 120, "Step11->Bridge9", true, -1, 1f, 0f, 1);

            // Bridge9(7..12,9) -> Solid furnace hood(14..21,7) [blocks s3-t1!]
            MoveToX(engine, log, events, 12.2f, 120);
            JumpAndLand(engine, log, events, 1f, 14.3f, 21.5f, 7, 120, "Bridge9->FurnaceHood7", true, -1, 1f, 0f, 1);
        }

        private static void AdvanceRoofToUpperBastion(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // FurnaceHood7(14..21,7) -> RoofGantry(24..30,6)
            MoveToX(engine, log, events, 21.2f, 160);
            JumpAndLand(engine, log, events, 1f, 24.3f, 30.6f, 6, 140, "Hood7->Gantry6", true, -1, 1f, 0f, 1);

            // Gantry6(24..30,6) -> Solid upper flue pipe(33..39,4) [blocks s3-t2!]
            MoveToX(engine, log, events, 30.2f, 160);
            JumpAndLand(engine, log, events, 1f, 33.3f, 39.5f, 4, 140, "Gantry6->FluePipe4", true, -1, 1f, 0f, 1);

            // FluePipe4(33..39,4) -> HighCatwalkEast(42..47,6)
            MoveToX(engine, log, events, 39.2f, 160);
            JumpAndLand(engine, log, events, 1f, 42.3f, 47.6f, 6, 140, "FluePipe4->CatwalkEast6", true, -1, 1f, 0f, 1);

            // CatwalkEast6(42..47,6) -> HighCatwalkEnd(50..56,6)
            MoveToX(engine, log, events, 47.2f, 160);
            JumpAndLand(engine, log, events, 1f, 50.3f, 56.6f, 6, 140, "CatwalkEast6->CatwalkEnd6", true, -1, 1f, 0f, 1);
        }

        private static void DropFromFlueToCheckpoint(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events)
        {
            // From FluePipe4 (33..39, y=4), drop off its RIGHT edge at x=40.x onto CatwalkEast(42..47,6) or straight down past Slab(33..41,8)
            for (int i = 0; i < 360; i++)
            {
                WorldView v = engine.GetWorldView();
                float cx = CenterX(v.Player);
                float fy = FootY(v.Player);
                if (v.Player.Grounded && fy >= 14.8f)
                {
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (fy < 5.0f || (v.Player.Grounded && Math.Abs(fy - 8.0f) < 0.2f))
                {
                    // Walk off FluePipe4 (y=4) or solid Slab (33..41, y=8) to the right
                    input.MoveX = 1f;
                }
                else if (v.Player.Grounded && fy < 14.8f)
                {
                    // Drop through CatwalkEast (y=6) or DropSteps (y=10/12) onto floor 15
                    input.MoveY = 1f;
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else
                {
                    // Aim cleanly between slab right edge (42.0) and abyss edge (43.0)
                    input.MoveX = cx > 42.3f ? -1f : (cx < 41.6f ? 1f : 0f);
                }
                Step(engine, input, log, events);
            }
            MoveToX(engine, log, events, 39.5f, 120, 0.25f);
        }

        [Test]
        public void StructureAndAnchorsAreValid()
        {
            LevelData level = MapLibrary.Build("stage-3");
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, validated.Error);

            Assert.AreEqual("stage-3", level.Id);
            Assert.IsTrue(level.Chapter);
            Assert.AreEqual(64, level.Width);
            Assert.AreEqual(18, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(14, level.Spawn.Ty);
            Assert.AreEqual(61, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(0, level.Plates.Count);
            Assert.AreEqual(0, level.Gates.Count);

            // Unique goal tile
            int goalCount = 0;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    if (TileAt(level, x, y) == TileType.Goal) goalCount++;
                }
            }
            Assert.AreEqual(1, goalCount);
            Assert.AreEqual(TileType.Goal, TileAt(level, 61, 11));
            Assert.AreEqual(TileType.Solid, TileAt(level, 61, 12));
            Assert.AreEqual(TileType.Empty, TileAt(level, 61, 10));

            // Exact checkpoint contract
            Assert.AreEqual(1, level.Checkpoints.Count);
            Assert.AreEqual("s3-cp1", level.Checkpoints[0].Id);
            Assert.AreEqual(39, level.Checkpoints[0].Tx);
            Assert.AreEqual(14, level.Checkpoints[0].Ty);
            Assert.AreEqual(TileType.Solid, TileAt(level, 39, 15));

            // All 7 required enemy IDs and TASK.md coordinates preserved
            Assert.AreEqual(7, level.Enemies.Count);
            Assert.IsTrue(HasEnemy(level, "s3-e1", EnemyKind.Shield, 14, 14, -1));
            Assert.IsTrue(HasEnemy(level, "s3-t1", EnemyKind.Turret, 20, 11, -1));
            Assert.IsTrue(HasEnemy(level, "s3-e2", EnemyKind.Stalker, 30, 14, -1));
            Assert.IsTrue(HasEnemy(level, "s3-t2", EnemyKind.Turret, 35, 7, -1));
            Assert.IsTrue(HasEnemy(level, "s3-e3", EnemyKind.Shield, 55, 11, -1));
            Assert.IsTrue(HasEnemy(level, "s3-t3", EnemyKind.Turret, 59, 8, -1));
            Assert.IsTrue(HasEnemy(level, "dojo-hammer", EnemyKind.Stalker, 25, 14, -1));

            // Verify critical structural tiles match exact coordinates
            Assert.AreEqual(TileType.Solid, TileAt(level, 9, 13));
            Assert.AreEqual(TileType.Solid, TileAt(level, 9, 14));
            Assert.AreEqual(TileType.Solid, TileAt(level, 36, 13));
            Assert.AreEqual(TileType.Solid, TileAt(level, 36, 14));
            for (int x = 19; x <= 22; x++) Assert.AreEqual(TileType.Solid, TileAt(level, x, 12));
            for (int x = 14; x <= 21; x++) Assert.AreEqual(TileType.Solid, TileAt(level, x, 7));
            for (int x = 33; x <= 41; x++) Assert.AreEqual(TileType.Solid, TileAt(level, x, 8));
            for (int x = 33; x <= 39; x++) Assert.AreEqual(TileType.Solid, TileAt(level, x, 4));
            for (int x = 59; x <= 62; x++) Assert.AreEqual(TileType.Solid, TileAt(level, x, 9));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 2, 11));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 5, 11));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 7, 9));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 12, 9));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 11, 11));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 14, 11));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 25, 11));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 30, 11));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 45, 13));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 47, 13));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 40, 12));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 40, 10));

            // Critical LOS occlusion checks (never let turrets snipe spawn or checkpoint!)
            // 1. Parapet blocks s3-t1(20,11) -> behind cover (7,14) and (8,14)
            Assert.IsTrue(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 20.5f * Tile, 11.5f * Tile, 8.5f * Tile, 14.5f * Tile).Hit,
                "Parapet wall (9,13..14) must shield observation spot (8,14) from s3-t1.");
            Assert.IsTrue(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 20.5f * Tile, 11.5f * Tile, 7.5f * Tile, 14.5f * Tile).Hit,
                "Parapet wall (9,13..14) must shield observation spot (7,14) from s3-t1.");

            // 2. Solid furnace slab (33..41,8) blocks s3-t2(35,7) -> s3-cp1(39,14) AND dojo-hammer(25,14)
            Assert.IsTrue(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 35.5f * Tile, 7.5f * Tile, 39.5f * Tile, 14.5f * Tile).Hit,
                "Solid slab (33..41,8) must block s3-t2 from aiming at checkpoint s3-cp1.");
            Assert.IsTrue(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 35.5f * Tile, 7.5f * Tile, 25.5f * Tile, 14.5f * Tile).Hit,
                "Solid slab (33..41,8) must isolate dojo-hammer open court from s3-t2.");

            // 3. Solid flue pipe (33..39,4) shields upper backline from s3-t2(35,7)
            Assert.IsTrue(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 35.5f * Tile, 7.5f * Tile, 36.5f * Tile, 3.5f * Tile).Hit,
                "Solid flue pipe (33..39,4) must shield upper backline from s3-t2.");

            // 4. Bulkhead (36,13..14) blocks s3-e2(30,14) from seeing s3-cp1(39,14)
            Assert.IsTrue(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 30.5f * Tile, 14.5f * Tile, 39.5f * Tile, 14.5f * Tile).Hit,
                "Bulkhead (36,13..14) must block s3-e2 LOS to checkpoint s3-cp1.");

            // 5. Portal roof (59..62,9) shields Goal(61,11) from s3-t3(59,8)
            Assert.IsTrue(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 59.5f * Tile, 8.5f * Tile, 61.5f * Tile, 11.5f * Tile).Hit,
                "Portal roof (59..62,9) must shield Goal(61,11) from s3-t3.");

            // 6. Mid turret deck (19..22,12) isolates dojo-hammer court from s3-t1(20,11)
            Assert.IsTrue(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 20.5f * Tile, 11.5f * Tile, 25.5f * Tile, 14.5f * Tile).Hit,
                "Turret deck (19..22,12) must block s3-t1 downward line into hammer court.");

            // 7. Open ballistic gallery line: s3-t1(20,11) -> (13,10.5) & (27,10.5) for parry play
            Assert.IsFalse(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 20.5f * Tile, 11.5f * Tile, 13.5f * Tile, 10.5f * Tile).Hit,
                "Expected clear horizontal line along ballistic gallery west of s3-t1.");
            Assert.IsFalse(Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), 20.5f * Tile, 11.5f * Tile, 27.5f * Tile, 10.5f * Tile).Hit,
                "Expected clear horizontal line along ballistic gallery east of s3-t1.");

            // 8. Independent Build() instances
            LevelData copy = MapLibrary.Build("stage-3");
            Assert.AreNotSame(level.Grid, copy.Grid);
            Assert.AreNotSame(level.Enemies, copy.Enemies);
            Assert.AreNotSame(level.Checkpoints, copy.Checkpoints);
            Assert.AreNotSame(level.Crystals, copy.Crystals);
            copy.Grid[5 * copy.Width + 5] = (int)TileType.Solid;
            Assert.AreEqual(TileType.Empty, TileAt(level, 5, 5));

            // 9. Legacy BuiltinLevels stage-3 untouched (still 6 enemies, no dojo-hammer)
            LevelData legacy = BuiltinLevels.GetStageById("stage-3");
            Assert.IsNotNull(legacy);
            Assert.AreEqual(6, legacy.Enemies.Count);
        }

        [Test]
        public void SpawnAndCheckpointAreSafeFromAllTurrets()
        {
            LevelData level = MapLibrary.Build("stage-3");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Stand idle at spawn (3,14) for 240 ticks (2 seconds): ZERO turret shots, ZERO damage
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
                for (int e = 0; e < v.Enemies.Count; e++)
                {
                    EnemyView ev = v.Enemies[e];
                    if (ev.Kind == EnemyKind.Turret)
                    {
                        Assert.AreEqual("idle", ev.State.ToLowerInvariant(),
                            "Turret " + ev.Id + " must stay idle at spawn.");
                    }
                }
            }
            Assert.AreEqual(3, engine.GetWorldView().Player.Hp);

            // Walk right up behind parapet cover (8.0, 14) and observe for 240 ticks: STILL zero shots!
            MoveToX(engine, log, events, 7.9f, 120, 0.25f);
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
                for (int e = 0; e < v.Enemies.Count; e++)
                {
                    EnemyView ev = v.Enemies[e];
                    if (ev.Kind == EnemyKind.Turret)
                    {
                        Assert.AreEqual("idle", ev.State.ToLowerInvariant(),
                            "Turret " + ev.Id + " must stay idle while player observes behind parapet.");
                    }
                }
            }
            Assert.AreEqual(3, engine.GetWorldView().Player.Hp);

            // Also verify checkpoint s3-cp1(39,14) is safe from all 3 turrets for 240 ticks
            // Reach checkpoint safely via roof backline drop at x=39
            ClimbToFurnaceRoofBackline(engine, log, events);
            AdvanceRoofToUpperBastion(engine, log, events);

            // Test s3-cp1 directly in a fresh run via roof drop onto x=39.5, y=14
            GameEngine cpEngine = new GameEngine(MapLibrary.Build("stage-3"), GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> cpLog = new List<InputFrame>();
            List<GameEvent> cpEvents = new List<GameEvent>();
            ClimbToFurnaceRoofBackline(cpEngine, cpLog, cpEvents);
            MoveToX(cpEngine, cpLog, cpEvents, 21.2f, 160);
            JumpAndLand(cpEngine, cpLog, cpEvents, 1f, 24.3f, 30.6f, 6, 140, "Hood->Gantry", true, -1, 1f, 0f, 1);
            MoveToX(cpEngine, cpLog, cpEvents, 30.2f, 160);
            JumpAndLand(cpEngine, cpLog, cpEvents, 1f, 33.3f, 39.5f, 4, 140, "Gantry->Flue", true, -1, 1f, 0f, 1);
            // Drop east of slab (33..41,8) -> onto floor near s3-cp1(39,14)
            DropFromFlueToCheckpoint(cpEngine, cpLog, cpEvents);

            int hpBeforeCpWait = cpEngine.GetWorldView().Player.Hp;
            bool cpActive = false;
            for (int i = 0; i < cpEngine.GetWorldView().Checkpoints.Count; i++)
            {
                if (cpEngine.GetWorldView().Checkpoints[i].Id == "s3-cp1" && cpEngine.GetWorldView().Checkpoints[i].Activated)
                {
                    cpActive = true;
                }
            }
            Assert.IsTrue(cpActive, string.Format(
                "Checkpoint s3-cp1 must activate when reached (player x={0:F2} fy={1:F2} alive={2} hp={3} deaths={4}).",
                CenterX(cpEngine.GetWorldView().Player),
                FootY(cpEngine.GetWorldView().Player),
                cpEngine.GetWorldView().Player.Alive,
                cpEngine.GetWorldView().Player.Hp,
                cpEngine.GetWorldView().DeathCount));

            int bulletsFiredAtCp = 0;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = cpEngine.GetWorldView();
                int before = cpEvents.Count;
                Step(cpEngine, InputFrame.CreateEmpty(v.Tick), cpLog, cpEvents);
                for (int k = before; k < cpEvents.Count; k++)
                {
                    if (cpEvents[k].Type == GameEventType.BulletFire) bulletsFiredAtCp++;
                }
            }
            Assert.AreEqual(0, bulletsFiredAtCp, "Zero turrets may fire on player standing at checkpoint s3-cp1.");
            Assert.AreEqual(hpBeforeCpWait, cpEngine.GetWorldView().Player.Hp);
        }

        [Test]
        public void AlternateNoParryRoofBacklineClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-3");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Pure no-parry route: NEVER press Slash once!
            ClimbToFurnaceRoofBackline(engine, log, events);
            AdvanceRoofToUpperBastion(engine, log, events);

            // Drop off right end of high catwalk (56,6) behind s3-e3(55,11) and run into Goal(61,11)
            MoveToX(engine, log, events, 56.5f, 160, 0.25f);
            bool cleared = false;
            for (int i = 0; i < 360; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    cleared = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float cx = CenterX(v.Player);
                float fy = FootY(v.Player);
                if (fy < 10.5f && cx < 57.8f) input.MoveX = 1f;
                else if (fy < 10.5f && cx >= 57.8f) input.MoveX = 0f;
                else input.MoveX = cx < 61.5f ? 1f : -1f;
                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[NoParryRoof] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5} parries={6}",
                cleared,
                end.Tick,
                end.ElapsedSec,
                end.DeathCount,
                end.Player.Hp,
                end.Player.MaxHp,
                end.ParryCount));

            Assert.IsTrue(cleared, "No-parry furnace roof backline must clear stage-3.");
            Assert.AreEqual(0, end.DeathCount);
            Assert.AreEqual(0, end.ParryCount, "No-parry route must not rely on parry.");
            Assert.IsTrue(end.ElapsedSec <= level.ParTimeSec);
        }

        [Test]
        public void MainlineGroundAndGalleryRouteClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-3");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Layer 1: Observe behind parapet (9,13..14), then hop Step13 -> onto ballistic gallery (11..14,11)
            MoveToX(engine, log, events, 7.8f, 120, 0.25f);
            MoveToX(engine, log, events, 3.6f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 4.2f, 7.6f, 13, 120, "Spawn->Step13", true, -1, 1f, 0f, 1);
            MoveToX(engine, log, events, 7.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 10.9f, 14.5f, 11, 140, "Step13->GalleryWest", true, -1, 1f, 0f, 1);

            // Engage/cross s3-t1(20,11) turret deck (19..22,12) -> mid gallery (25..30,11) above dojo-hammer open court
            // Short hop + dash stays cleanly under furnace hood (14..21,7)
            MoveToX(engine, log, events, 14.4f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 19.2f, 22.7f, 12, 160, "GalleryWest->TurretDeck", false, 14, 1f, 0f, 1, true);
            MoveToX(engine, log, events, 22.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 25.3f, 30.6f, 11, 160, "TurretDeck->GalleryMid", true, -1, 1f, 0f, 1, true);

            // Drop off GalleryMid(30.3,11) cleanly to ground floor before bulkhead (36,13..14), then hop to s3-cp1(39,14)
            MoveToX(engine, log, events, 30.3f, 120, 0.25f);
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && FootY(v.Player) >= 14.8f) break;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = 1f;
                if (v.Bullets.Count > 0 && i % 6 == 0) input.SlashPressed = true;
                Step(engine, input, log, events);
            }
            MoveToX(engine, log, events, 35.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 37.2f, 41.5f, 15, 140, "BeforeBulkhead->CheckpointFloor", true, -1, 1f, 0f, 1);

            // Confirm checkpoint s3-cp1 activated
            MoveToX(engine, log, events, 39.5f, 120, 0.25f);
            bool cpActivated = false;
            for (int i = 0; i < engine.GetWorldView().Checkpoints.Count; i++)
            {
                if (engine.GetWorldView().Checkpoints[i].Id == "s3-cp1" && engine.GetWorldView().Checkpoints[i].Activated)
                {
                    cpActivated = true;
                }
            }
            Assert.IsTrue(cpActivated, "Mainline route must activate checkpoint s3-cp1.");

            // Cross abyss (43..50) using stepping platform (45..47,13) without needing crystals
            MoveToX(engine, log, events, 42.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 45.2f, 47.7f, 13, 140, "Edge->AbyssStep", true, -1, 1f, 0f, 1);

            MoveToX(engine, log, events, 47.4f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 51.2f, 52.8f, 12, 140, "AbyssStep->BastionWest", true, -1, 1f, 0f, 1, true);

            // Vault over s3-e3(55,11) and finish at Goal(61,11) under portal roof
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
                float cx = CenterX(v.Player);
                input.MoveX = cx < 61.5f ? 1f : -1f;
                if (v.Player.Grounded && cx >= 51.5f && cx <= 56.5f)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else if (!v.Player.Grounded && v.Player.Vy < 0f)
                {
                    input.JumpHeld = true;
                }
                if (v.Bullets.Count > 0 && i % 6 == 0)
                {
                    input.SlashPressed = true;
                }
                if (!v.Player.Grounded && cx >= 53.0f && cx <= 57.0f && v.Player.DashReady)
                {
                    input.DashPressed = true;
                    input.MoveX = 1f;
                    input.MoveY = 0f;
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

            Assert.IsTrue(cleared, "Mainline route must clear stage-3.");
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsTrue(end.ElapsedSec <= level.ParTimeSec);
        }

        [Test]
        public void DeliberateFailureAndCheckpointRecoveryClearsStage()
        {
            LevelData level = MapLibrary.Build("stage-3");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Reach and activate checkpoint s3-cp1(39,14) via upper backline drop
            ClimbToFurnaceRoofBackline(engine, log, events);
            MoveToX(engine, log, events, 21.2f, 160);
            JumpAndLand(engine, log, events, 1f, 24.3f, 30.6f, 6, 140, "Hood->Gantry", true, -1, 1f, 0f, 1);
            MoveToX(engine, log, events, 30.2f, 160);
            JumpAndLand(engine, log, events, 1f, 33.3f, 39.5f, 4, 140, "Gantry->Flue", true, -1, 1f, 0f, 1);
            DropFromFlueToCheckpoint(engine, log, events);

            // 2. Deliberately walk straight off the ledge into the spike abyss (43..50,16)
            int initialDeaths = engine.GetWorldView().DeathCount;
            bool respawned = false;
            for (int i = 0; i < 260; i++)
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
            Assert.IsTrue(respawned, "Walking into abyss spikes (43..50,16) must kill and respawn player.");
            Assert.AreEqual(1, afterDeath.DeathCount);
            Assert.AreEqual(39.5f, CenterX(afterDeath.Player), 0.7f, "Must respawn at checkpoint s3-cp1(39,14).");
            Assert.AreEqual(15f, FootY(afterDeath.Player), 0.2f);

            // 3. Recover cleanly via stepping platform (45..47,13) -> Bastion -> Goal(61,11)
            MoveToX(engine, log, events, 42.3f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 45.2f, 47.7f, 13, 140, "Recover->AbyssStep", true, -1, 1f, 0f, 1);
            MoveToX(engine, log, events, 47.4f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 51.2f, 52.8f, 12, 140, "Recover->BastionWest", true, -1, 1f, 0f, 1, true);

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
                float cx = CenterX(v.Player);
                input.MoveX = cx < 61.5f ? 1f : -1f;
                if (v.Player.Grounded && cx >= 51.5f && cx <= 56.5f)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else if (!v.Player.Grounded && v.Player.Vy < 0f)
                {
                    input.JumpHeld = true;
                }
                if (!v.Player.Grounded && cx >= 53.0f && cx <= 57.0f && v.Player.DashReady)
                {
                    input.DashPressed = true;
                    input.MoveX = 1f;
                    input.MoveY = 0f;
                }
                if (v.Bullets.Count > 0 && i % 6 == 0) input.SlashPressed = true;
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

            Assert.IsTrue(cleared, "Must recover from checkpoint death and clear stage-3.");
            Assert.AreEqual(1, end.DeathCount);
        }

        [Test]
        public void AntiCheeseDropThroughEchoCancelAndHammerCourtWork()
        {
            LevelData level = MapLibrary.Build("stage-3");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Climb to R13 step(4..7,13) and verify down+jump drops safely back to spawn floor
            MoveToX(engine, log, events, 3.6f, 120);
            JumpAndLand(engine, log, events, 1f, 4.2f, 7.6f, 13, 120, "Floor->Step13", true, -1, 1f, 0f, 1);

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
            Assert.AreEqual(15f, FootY(engine.GetWorldView().Player), 0.15f, "Down+Jump must drop safely to ground floor.");

            // 2. Verify Echo record, summon, and V cancel work
            InputFrame echoStart = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            echoStart.EchoPressed = true;
            Step(engine, echoStart, log, events);
            Assert.AreEqual(EchoState.Recording, engine.GetWorldView().Player.EchoState);

            for (int i = 0; i < 20; i++)
            {
                InputFrame move = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
                move.MoveX = 1f;
                Step(engine, move, log, events);
            }
            InputFrame echoSpawn = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            echoSpawn.EchoPressed = true;
            Step(engine, echoSpawn, log, events);
            Assert.IsTrue(engine.GetWorldView().Echo.Active);

            InputFrame echoCancel = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            echoCancel.CancelEcho = true;
            Step(engine, echoCancel, log, events);
            Assert.IsFalse(engine.GetWorldView().Echo.Active);

            // 3. Verify dojo-hammer entity runs Hammer AI (MaxHp = 9)
            bool foundHammer = false;
            WorldView v = engine.GetWorldView();
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                if (v.Enemies[i].Id == "dojo-hammer")
                {
                    foundHammer = true;
                    Assert.AreEqual(9, v.Enemies[i].MaxHp, "dojo-hammer must run Hammer AI with MaxHp=9.");
                }
            }
            Assert.IsTrue(foundHammer);

            // 4. Verify optional crystals s3-c1 and s3-c2 are reachable & not on solid/spike
            for (int i = 0; i < level.Crystals.Count; i++)
            {
                CrystalDef c = level.Crystals[i];
                Assert.AreEqual(TileType.Empty, TileAt(level, c.Tx, c.Ty), "Crystal " + c.Id + " must float in empty space.");
            }
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("stage-3");
            const int ticks = 360;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 110) f.MoveX = 1f;
                else if (t < 200) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 40 || t == 125 || t == 215) f.JumpPressed = true;
                if ((t >= 40 && t < 64) || (t >= 125 && t < 150) || (t >= 215 && t < 240)) f.JumpHeld = true;
                if (t == 145 || t == 250) f.DashPressed = true;
                if (t == 170 || t == 265) f.SlashPressed = true;
                if (t == 20 || t == 90) f.EchoPressed = true;
                if (t == 120) f.CancelEcho = true;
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
