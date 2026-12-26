using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_vestryTests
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

        private static void CrossEntrySpikesToPlate(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 32.5f, 900, 0.35f);
            JumpAndLand(engine, log, events, 1f, 36.2f, 40.2f, 12, 90, "HopEntrySpikes->PlateDeck");
        }

        private static void RecordEchoOnPlateAndCrossSeal(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            out bool sawGateOpen)
        {
            sawGateOpen = false;
            MoveToX(engine, log, events, 41.5f, 420, 0.35f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240); // 2.0s hold -> ample window to cross seal0
            ToggleEcho(engine, log, events);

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
            JumpAndLand(engine, log, events, 1f, 52.0f, 56.5f, 12, 90, "HopOverSill->ObservatorySlot");
        }

        private static bool ClearPostGateViaUpperRouteToGoal(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            // From Observatory Slot (x=55..58, R12) climb to R09(55..62) overlooking bell & watch
            MoveToX(engine, log, events, 56.5f, 240, 0.35f);
            JumpAndLand(engine, log, events, 0f, 55.2f, 61.5f, 9, 90, "Observatory->R09", true, -1, 1f, 0f, true);

            // Walk to east end of R09, hop onto Bell-Tongue Top R07(65..73)
            MoveToX(engine, log, events, 62.2f, 240, 0.35f);
            JumpAndLand(engine, log, events, 1f, 65.2f, 72.5f, 7, 100, "R09->BellTongueR07");

            // Jump + dash east across Bell-Tongue Top onto the relay deck R10(77..81), bypassing forge-guard below
            MoveToX(engine, log, events, 72.8f, 240, 0.35f);
            JumpAndLand(engine, log, events, 1f, 77.2f, 81.8f, 10, 110, "BellTongue->RelayDeckR10", true, 12, 1f, 0f);

            // Advance east off the relay deck straight to the Sanctum gate G(84,11)
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return true;
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                float cx = CenterX(v.Player);
                f.MoveX = cx < 84.5f ? 1f : -1f;
                Step(engine, f, log, events);
            }
            return engine.GetWorldView().Cleared;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("vestry");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("vestry");
            LevelData b = MapLibrary.Build("vestry");

            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Plates, b.Plates);
            Assert.AreNotSame(a.Gates, b.Gates);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Enemies, b.Enemies);
            Assert.AreNotSame(a.Hints, b.Hints);

            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract: MUST stay 88x18 for EastRingTests
            Assert.AreEqual("vestry", a.Id);
            Assert.AreEqual(88, a.Width);
            Assert.AreEqual(18, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(84, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 84, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 84, 12));

            // Keep Gate(84,12) and four EastRing return pipes (79+i*2, 7) unobstructed
            Assert.AreNotEqual(TileType.Solid, TileAt(a, 84, 10));
            for (int i = 0; i < 4; i++)
            {
                int px = 79 + i * 2;
                Assert.AreEqual(TileType.Empty, TileAt(a, px, 6), "Return pipe tile must remain visually clear at R06.");
            }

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
            Assert.AreEqual(10, a.Gates[0].HeightTiles, "Gate seal0 HeightTiles must satisfy LevelValidator (1..10).");
            Assert.AreEqual("valve0", a.Gates[0].PlateId);
            Assert.IsFalse(a.Gates[0].Inverted);
            Assert.AreEqual(TileType.Solid, TileAt(a, 51, 0), "Ceiling above seal0 must be solid.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 51, 11), "Solid sill under seal0 prevents bottom gap cheese.");

            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest44" && c.Tx == 44 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "rest72" && c.Tx == 72 && c.Ty == 11));

            // Special enemy IDs contract
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "watch" && e.Kind == EnemyKind.Turret && e.Tx == 69 && e.Ty == 6));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "forge-guard" && e.Kind == EnemyKind.Stalker && e.Tx == 75 && e.Ty == 11));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "relay" && e.Kind == EnemyKind.Turret && e.Tx == 79 && e.Ty == 9));
            Assert.IsTrue(a.Enemies.Exists(e => e.Id == "bell" && e.Kind == EnemyKind.Turret && e.Tx == 67 && e.Ty == 11));

            // Copper vault synchronized with MapLibrary.Copper(9) and sealed on all non-slash sides
            GridPos copper = MapLibrary.Copper(9);
            Assert.AreEqual(26, copper.Tx);
            Assert.AreEqual(5, copper.Ty);
            Assert.AreEqual(copper.Tx, ChapterRun.CacheAnchor(9).Tx);
            Assert.AreEqual(copper.Ty, ChapterRun.CacheAnchor(9).Ty);
            for (int tx = 26; tx <= 33; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 4), "Vault ceiling must seal Copper chamber.");
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 7), "Vault floor must be solid so player cannot jump up from below.");
            }
            Assert.AreEqual(TileType.Solid, TileAt(a, 33, 5));
            Assert.AreEqual(TileType.Solid, TileAt(a, 33, 6));

            // Sightlines & damage-free observatory cover
            RaycastHit plateToSeal = Physics2D.RaycastWorld(a, null, 41.5f * Tile, 11.2f * Tile, 51.0f * Tile, 6.0f * Tile);
            Assert.IsFalse(plateToSeal.Hit, "Standing on valve0 must have clear sightline to seal0.");

            RaycastHit bellToSlot = Physics2D.RaycastWorld(a, null, 67.5f * Tile, 11.5f * Tile, 56.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(bellToSlot.Hit, "Observatory pillar(59,10..11) must block bell's horizontal bell-orb shot.");

            RaycastHit watchToSlot = Physics2D.RaycastWorld(a, null, 69.5f * Tile, 6.5f * Tile, 56.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(watchToSlot.Hit, "Observatory pillar(59,10..11) must block watch's elevated shot into the safe slot.");

            RaycastHit watchToOverlook = Physics2D.RaycastWorld(a, null, 69.5f * Tile, 6.5f * Tile, 57.5f * Tile, 8.5f * Tile);
            Assert.IsFalse(watchToOverlook.Hit, "Upper overlook R09 must open a direct sightline to watch.");
        }

        [Test]
        public void AntiCheeseCannotBypassClosedGateWithoutEcho()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            CrossEntrySpikesToPlate(engine, log, events);
            MoveToX(engine, log, events, 49.5f, 300, 0.35f);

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
            Assert.Less(maxDeckX, 51.0f, "Closed seal0 + sill must block run, jump, and dash.");

            // Step on valve0 WITHOUT Echo, then race east with jump + dash
            MoveToX(engine, log, events, 41.5f, 240, 0.35f);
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
        public void BellOrbAndNormalBulletAreDistinctAndSafeSlotBlocksBoth()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Verify special enemy HP overrides from EnemyEntity
            WorldView init = engine.GetWorldView();
            EnemyView relayView = default(EnemyView);
            EnemyView guardView = default(EnemyView);
            for (int i = 0; i < init.Enemies.Count; i++)
            {
                if (init.Enemies[i].Id == "relay") relayView = init.Enemies[i];
                if (init.Enemies[i].Id == "forge-guard") guardView = init.Enemies[i];
            }
            Assert.AreEqual(5, relayView.MaxHp, "relay must retain special MaxHp=5.");
            Assert.AreEqual(5, guardView.MaxHp, "forge-guard must retain special MaxHp=5.");

            // Cross into damage-free observatory slot (x=55..58, R12) and observe without taking damage
            CrossEntrySpikesToPlate(engine, log, events);
            bool sawGateOpen;
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
            MoveToX(engine, log, events, 56.5f, 180, 0.35f);
            int hpBefore = engine.GetWorldView().Player.Hp;

            WaitTicks(engine, log, events, 240);
            WorldView afterSafeWait = engine.GetWorldView();
            Assert.AreEqual(hpBefore, afterSafeWait.Player.Hp, "Standing in observatory slot(56.5,12) must remain completely damage-free.");

            // Step onto upper overlook R09 to draw live fire from both bell(r=9) and watch(r=5)
            JumpAndLand(engine, log, events, 0f, 55.2f, 61.5f, 9, 90, "SafeSlot->OverlookR09", true, -1, 1f, 0f, true);
            MoveToX(engine, log, events, 60.5f, 180, 0.35f);

            bool sawBellOrb = false;
            bool sawNormalBolt = false;
            for (int i = 0; i < 360; i++)
            {
                WorldView v = engine.GetWorldView();
                foreach (BulletView b in v.Bullets)
                {
                    if (b.Owner == BulletOwner.Enemy)
                    {
                        if (Math.Abs(b.Radius - 9f) < 0.01f) sawBellOrb = true;
                        if (Math.Abs(b.Radius - 5f) < 0.01f) sawNormalBolt = true;
                    }
                }
                if (sawBellOrb && sawNormalBolt) break;
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
            }

            TestContext.Out.WriteLine(string.Format(
                "[BulletDistinction] sawBellOrb(r=9)={0} sawNormalBolt(r=5)={1} safeSlotHp={2}->{3}",
                sawBellOrb, sawNormalBolt, hpBefore, afterSafeWait.Player.Hp));
            Assert.IsTrue(sawBellOrb, "bell turret must fire large radius=9 bell orb.");
            Assert.IsTrue(sawNormalBolt, "watch turret must fire standard radius=5 bolt.");
        }

        [Test]
        public void PrayerTroughIsEnterableAndEscapable()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Descend west side of prayer trough grating (R12 -> R14 -> R16 solid floor)
            MoveToX(engine, log, events, 13.5f, 300, 0.35f);
            int hpStart = engine.GetWorldView().Player.Hp;
            DropThroughOneWay(engine, log, events, 90, 14f);
            DropThroughOneWay(engine, log, events, 90, 16f);

            // Walk across safe trough bottom to east climb-out (zero spikes)
            MoveToX(engine, log, events, 31.5f, 480, 0.35f);
            Assert.AreEqual(hpStart, engine.GetWorldView().Player.Hp, "Prayer trough bottom must be spike-free and safe.");

            // Climb back up east end R16 -> R14 -> R12
            JumpAndLand(engine, log, events, 0f, 30.2f, 33.8f, 14, 90, "TroughEast->R14", true, -1, 1f, 0f, true);
            JumpAndLand(engine, log, events, 0f, 30.2f, 33.8f, 12, 90, "TroughEast->R12", true, -1, 1f, 0f, true);

            WorldView back = engine.GetWorldView();
            Assert.AreEqual(12f, FootY(back.Player), 0.2f);
            Assert.AreEqual(hpStart, back.Player.Hp);
        }

        [Test]
        public void MainlineSkipCopperAndClearStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            CrossEntrySpikesToPlate(engine, log, events);
            bool sawGateOpen;
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must activate.");

            bool cleared = ClearPostGateViaUpperRouteToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline-SkipCopper] cleared={0} ticks={1} sec={2:F2}s deaths={3} gateOpen={4} memTaken={5} rank={6}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, sawGateOpen, end.MemoryTaken, end.Rank));

            Assert.IsTrue(sawGateOpen);
            Assert.IsTrue(cleared, string.Format("Mainline failed to clear (x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(end.MemoryTaken, "Skipping Copper vault must leave MemoryTaken=false.");
        }

        [Test]
        public void UpperCopperVaultOpensAndGrantsRelicThenClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Ascend to Copper approach: R12 -> R09(11..18) -> R07(18..25)
            MoveToX(engine, log, events, 10.2f, 240, 0.35f);
            JumpAndLand(engine, log, events, 1f, 11.2f, 18.2f, 9, 90, "Entry->R09");
            MoveToX(engine, log, events, 17.0f, 180, 0.35f);
            JumpAndLand(engine, log, events, 1f, 18.2f, 24.8f, 7, 90, "R09->CopperApproach");

            // Approach Copper seal(26,5) and verify sealed state
            MoveToX(engine, log, events, 25.0f, 180, 0.25f);
            Assert.IsFalse(engine.GetWorldView().CacheOpen);
            Assert.IsFalse(engine.GetWorldView().MemoryTaken);

            // Slash right to shatter Copper(26,5..6), then step inside to collect final memory page
            SlashRight(engine, log, events);
            Assert.IsTrue(engine.GetWorldView().CacheOpen, "Slashing Copper(26,5) must open the vault.");

            MoveToX(engine, log, events, 28.6f, 180, 0.3f);
            Assert.IsTrue(engine.GetWorldView().MemoryTaken, "Stepping into opened vault must collect the memory relic.");

            // Retreat left and drop down through approach grate(18..25,7) back to R12 grating
            MoveToX(engine, log, events, 22.0f, 180, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 12f);

            // Complete mainline after collecting Copper relic
            CrossEntrySpikesToPlate(engine, log, events);
            bool sawGateOpen;
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
            bool cleared = ClearPostGateViaUpperRouteToGoal(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[CopperRoute] cleared={0} ticks={1} sec={2:F2}s deaths={3} memTaken={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.MemoryTaken, end.Rank));

            Assert.IsTrue(cleared);
            Assert.IsTrue(end.MemoryTaken);
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void DeliberateFailureAtSpikesRespawnsAndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            CrossEntrySpikesToPlate(engine, log, events);
            bool sawGateOpen;
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint rest44 must be active before failure.");

            // Hop over observatory pillar(59,10..11) and deliberately stay on spikes(62..63,11) until dead
            MoveToX(engine, log, events, 57.8f, 180, 0.35f);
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
                if (i == 0)
                {
                    f.MoveX = 1f;
                    f.JumpPressed = true;
                    f.JumpHeld = true;
                }
                else if (i < 22 && v.Player.Vy < 0f)
                {
                    f.MoveX = 1f;
                    f.JumpHeld = true;
                }
                else if (cx < 62.6f) f.MoveX = 1f;
                else if (cx > 63.4f) f.MoveX = -1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Walking into spikes(62..63,11) must cause a real death.");

            // Wait for respawn at checkpoint rest44
            WaitTicks(engine, log, events, 90);
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive, "Player must respawn alive.");
            Assert.GreaterOrEqual(CenterX(respawned.Player), 43.0f, "Respawn must occur at rest44.");
            Assert.LessOrEqual(CenterX(respawned.Player), 45.5f);

            // Recover cleanly and clear stage
            RecordEchoOnPlateAndCrossSeal(engine, log, events, out sawGateOpen);
            bool cleared = ClearPostGateViaUpperRouteToGoal(engine, log, events);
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
            LevelData level = MapLibrary.Build("vestry");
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
