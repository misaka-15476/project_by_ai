using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_riftTests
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
                "{0} timed out at x={1:F2}, footY={2:F2}, grounded={3}, vy={4:F1}, alive={5}, hp={6}",
                label,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Vy,
                end.Player.Alive,
                end.Player.Hp));
        }

        private static void WaitTicks(GameEngine engine, List<InputFrame> log, List<GameEvent> events, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
        }

        private static void WalkRightToGoal(GameEngine engine, List<InputFrame> log, List<GameEvent> events, int maxTicks)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = CenterX(v.Player) > 80.6f ? -1f : 1f;
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format("Failed to reach Goal (x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("rift");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        private static void CrossZone1MainlineNoDash(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            // Safe Spawn Island (x=1..8) -> Sleeper A R10(11..14) -> Sleeper B R09(18..21) -> Sleeper C R10(25..27) -> bridge-32 Island
            MoveToX(engine, log, events, 8.2f, 150, 0.25f);
            JumpAndLand(engine, log, events, 1f, 11.1f, 14.9f, 10, 150, "Island->SleeperA(R10)");
            MoveToX(engine, log, events, 14.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 18.1f, 21.9f, 9, 150, "SleeperA->SleeperB(R09)");
            MoveToX(engine, log, events, 21.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 25.1f, 27.9f, 10, 150, "SleeperB->SleeperC(R10)");
            MoveToX(engine, log, events, 27.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 29.5f, 34.5f, 12, 150, "SleeperC->bridge-32");
            MoveToX(engine, log, events, 32.5f, 150, 0.3f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated, "Checkpoint bridge-32 must activate.");
        }

        private static void CrossZone3MainlineNoDash(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            // bridge-62(62,11) -> R10(66..68) -> R08(71..74) -> Goal Island R12(76..82) -> G(80,11)
            MoveToX(engine, log, events, 64.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 66.1f, 68.9f, 10, 150, "bridge-62->Ascent1(R10)");
            MoveToX(engine, log, events, 68.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 71.1f, 74.9f, 8, 150, "Ascent1->Ascent2(R08)");
            MoveToX(engine, log, events, 74.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 76.1f, 81.5f, 12, 180, "Ascent2->GoalIsland", false);
            WalkRightToGoal(engine, log, events, 180);
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("rift");
            LevelData b = MapLibrary.Build("rift");

            // Independent instances
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Enemies, b.Enemies);
            Assert.AreNotSame(a.Hints, b.Hints);

            // Strict LevelValidator check
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract coordinates
            Assert.AreEqual("rift", a.Id);
            Assert.AreEqual(84, a.Width);
            Assert.AreEqual(14, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(80, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 80, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 80, 12));

            // No plates, no gates, no boss
            Assert.AreEqual(0, a.Plates.Count);
            Assert.AreEqual(0, a.Gates.Count);
            Assert.IsNull(a.Boss);

            // Checkpoints contract
            Assert.AreEqual(2, a.Checkpoints.Count);
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "bridge-32" && c.Tx == 32 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "bridge-62" && c.Tx == 62 && c.Ty == 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 32, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 62, 12));

            // Enemy contract
            Assert.AreEqual(1, a.Enemies.Count);
            Assert.AreEqual("rail-gun", a.Enemies[0].Id);
            Assert.AreEqual(EnemyKind.Turret, a.Enemies[0].Kind);
            Assert.AreEqual(49, a.Enemies[0].Tx);
            Assert.AreEqual(11, a.Enemies[0].Ty);
            Assert.AreEqual(-1, a.Enemies[0].Facing);
            Assert.AreEqual(TileType.Solid, TileAt(a, 49, 12));

            // Crystals preserved on no-dash reward route
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "charge-10"));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "charge-38"));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "charge-67"));

            // First landing area risk-free (no spikes on x=1..28)
            for (int tx = 1; tx <= 28; tx++)
            {
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 11));
                Assert.AreNotEqual(TileType.Spike, TileAt(a, tx, 12));
            }

            // Continuous lower rescue rail foundation (R13 solid across entire room)
            for (int tx = 0; tx < a.Width; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 13), "Lower rescue rail floor R13 must be solid.");
            }

            // Sightline verification: long ray only suppresses ONE combat segment; landing covers shield player
            float gunX = 49.5f * Tile;
            float gunY = 11.5f * Tile;

            // Exposed combat segment (R10 42..45) IS visible to rail-gun
            RaycastHit exposedSegment = Physics2D.RaycastWorld(a, null, gunX, gunY, 43.5f * Tile, 9.5f * Tile);
            Assert.IsFalse(exposedSegment.Hit, "rail-gun must cleanly suppress the exposed middle sleeper R10(42..45).");

            // West cover behind (39, 10..11) MUST block rail-gun
            RaycastHit westCover = Physics2D.RaycastWorld(a, null, gunX, gunY, 37.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(westCover.Hit, "West cover pier (39,10..11) must shield observation spot behind it.");

            // Rescue rail trough (41..45, 12.5) MUST be shielded by (46, 11)
            RaycastHit rescueTrough = Physics2D.RaycastWorld(a, null, gunX, gunY, 43.5f * Tile, 12.5f * Tile);
            Assert.IsTrue(rescueTrough.Hit, "Mid-trough shield pillar (46,11) must protect fallen players in the rescue rail.");

            // High viaduct no-dash bypass (R05 46..52) MUST be shielded by solid beam underside
            RaycastHit highViaduct = Physics2D.RaycastWorld(a, null, gunX, gunY, 49.0f * Tile, 4.5f * Tile);
            Assert.IsTrue(highViaduct.Hit, "High viaduct solid beam R05(46..52) must shield the upper no-dash bypass from rail-gun.");

            // Checkpoint bridge-62(62, 11) MUST be shielded by East cover pier (56, 10..11)
            RaycastHit eastCheckpoint = Physics2D.RaycastWorld(a, null, gunX, gunY, 62.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(eastCheckpoint.Hit, "East cover pier (56,10..11) must completely shield checkpoint bridge-62.");
        }

        [Test]
        public void AntiCheeseCoverAndNoSoftlockOnRescueRail()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Spawn observation point is completely risk-free for 2 full seconds
            WaitTicks(engine, log, events, 240);
            WorldView obs = engine.GetWorldView();
            Assert.AreEqual(3, obs.Player.Hp);
            Assert.AreEqual(0, obs.DeathCount);

            // 2. Deliberately drop into Zone 1 lower rescue rail (R13) and walk/hop right back onto West Island and bridge-32 Island
            MoveToX(engine, log, events, 12.0f, 180, 0.4f);
            WorldView drop1 = engine.GetWorldView();
            Assert.AreEqual(13f, FootY(drop1.Player), 0.15f, "Dropping in Zone 1 must land safely on lower rescue rail R13.");
            Assert.AreEqual(0, drop1.DeathCount);

            // Return left onto West Island (x=7)
            MoveToX(engine, log, events, 10.2f, 90, 0.35f);
            JumpAndLand(engine, log, events, -1f, 5.5f, 8.8f, 12, 90, "RescueRail->WestIsland");
            Assert.AreEqual(12f, FootY(engine.GetWorldView().Player), 0.15f);

            // Run across rescue rail east and hop up to bridge-32 Island (x=29)
            MoveToX(engine, log, events, 28.0f, 540, 0.35f);
            JumpAndLand(engine, log, events, 1f, 29.1f, 32.5f, 12, 150, "RescueRail->bridge-32Island");
            MoveToX(engine, log, events, 32.5f, 150, 0.3f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated);

            // 3. Rest behind West Cover Pier (37.5, 11) for 3 full seconds (longer than 2 turret firing cycles): MUST take zero damage!
            MoveToX(engine, log, events, 37.5f, 120, 0.25f);
            WaitTicks(engine, log, events, 360);
            WorldView coverView = engine.GetWorldView();
            Assert.AreEqual(3, coverView.Player.Hp, "Standing behind West Cover Pier must block all rail-gun fire.");
            Assert.AreEqual(0, coverView.DeathCount);

            // 4. Verify Zone 2 rescue trough (41..45) lets fallen player return left cleanly with zero softlock
            JumpAndLand(engine, log, events, 1f, 38.8f, 39.9f, 10, 120, "WestCoverTop", true, true);
            MoveToX(engine, log, events, 41.0f, 120, 0.4f);
            // Fall into trough (R13)
            for (int i = 0; i < 90; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Grounded && Math.Abs(FootY(v.Player) - 13f) < 0.15f) break;
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
            }
            Assert.AreEqual(13f, FootY(engine.GetWorldView().Player), 0.15f);
            WaitTicks(engine, log, events, 240); // shielded by (46, 11)
            Assert.AreEqual(3, engine.GetWorldView().Player.Hp, "Rescue rail trough behind (46,11) must shield fallen player from rail-gun.");

            // Escape back left up onto solid R12(29..40)
            MoveToX(engine, log, events, 41.2f, 90, 0.3f);
            JumpAndLand(engine, log, events, -1f, 34.0f, 40.9f, 12, 120, "Trough->WestCoverBase");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);
        }

        [Test]
        public void MainlineBrokenRailIslandRouteClearsStageNoDash()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Zone 1: Safe two-jump cadence (NO DASH)
            CrossZone1MainlineNoDash(engine, log, events);

            // Zone 2: Cover -> Observe rail-gun firing cycle -> Cross exposed sleeper R10(42..45) -> over-turret R09(48..51) -> East Cover (56,10) -> bridge-62
            MoveToX(engine, log, events, 37.5f, 120, 0.25f);
            // Wait safely behind West Cover Pier (39,10..11) for rail-gun sightline/cycle observation
            WaitTicks(engine, log, events, 18);
            JumpAndLand(engine, log, events, 1f, 38.8f, 39.9f, 10, 120, "Cover->WestPierTop", true, true);
            // Bait/observe until rail-gun starts recovering or just after firing so we cross cleanly in the gap
            for (int w = 0; w < 180; w++)
            {
                WorldView wv = engine.GetWorldView();
                if (wv.Enemies[0].State == "recover") break;
                Step(engine, InputFrame.CreateEmpty(wv.Tick), log, events);
            }
            JumpAndLand(engine, log, events, 1f, 42.1f, 45.9f, 10, 150, "WestPierTop->ExposedSleeper", true, true);
            MoveToX(engine, log, events, 45.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 48.1f, 51.9f, 9, 150, "ExposedSleeper->OverTurret", true, true);
            MoveToX(engine, log, events, 51.6f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 55.0f, 56.5f, 12, 150, "OverTurret->EastRescueLip", true, false);
            JumpAndLand(engine, log, events, 1f, 55.8f, 57.5f, 10, 120, "EastRescueLip->EastPierTop", true, true);
            MoveToX(engine, log, events, 62.5f, 180, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated, "Checkpoint bridge-62 must activate.");

            // Zone 3: Ascend broken sleepers toward shards -> Goal(80,11)
            CrossZone3MainlineNoDash(engine, log, events);

            WorldView end = engine.GetWorldView();
            bool anyDash = events.Exists(e => e.Type == GameEventType.Dash);
            bool anyCrystal = events.Exists(e => e.Type == GameEventType.CrystalPickup);
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4} dash={5} crystal={6} rank={7}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, anyDash, anyCrystal, end.Rank));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(anyDash, "Mainline must be clearable with zero dashes.");
            Assert.IsFalse(anyCrystal, "Mainline must not require any optional crystal.");
        }

        [Test]
        public void AlternateNoDashHighViaductCollectsAllCrystalsAndClears()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Zone 1: Collect charge-10(12,6) on high no-dash sleeper R07(11..14) directly above Sleeper A
            MoveToX(engine, log, events, 8.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 11.1f, 14.9f, 10, 90, "Island->SleeperA");
            MoveToX(engine, log, events, 12.8f, 90, 0.25f);
            JumpAndLand(engine, log, events, 0f, 11.1f, 14.9f, 7, 90, "SleeperA->HighSleeper1", true, true);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "charge-10"),
                "High no-dash sleeper must award charge-10.");

            // Jump cleanly right onto mainline Sleeper B -> C -> bridge-32
            MoveToX(engine, log, events, 14.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 18.1f, 21.9f, 9, 150, "HighSleeper1->SleeperB");
            MoveToX(engine, log, events, 21.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 25.1f, 27.9f, 10, 150, "SleeperB->SleeperC");
            MoveToX(engine, log, events, 27.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 29.5f, 34.5f, 12, 150, "SleeperC->bridge-32");
            MoveToX(engine, log, events, 32.5f, 150, 0.3f);

            // Zone 2: High viaduct bypass R09(33..36) -> R06(37..41) charge-38 -> R05(46..52 #) blast-shielded beam -> R07(55..58) -> bridge-62
            JumpAndLand(engine, log, events, 1f, 33.1f, 36.9f, 9, 90, "bridge-32->BypassEntry(R09)");
            MoveToX(engine, log, events, 36.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 37.1f, 41.9f, 6, 90, "BypassEntry->Charge38(R06)");
            MoveToX(engine, log, events, 41.2f, 90, 0.25f);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "charge-38"),
                "Upper bypass sleeper must award charge-38.");
            JumpAndLand(engine, log, events, 1f, 45.1f, 52.9f, 5, 150, "Charge38->ViaductBeam(R05)");
            MoveToX(engine, log, events, 52.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 55.1f, 58.9f, 7, 150, "ViaductBeam->Descent(R07)");
            // Walk off right to land safely behind East cover on bridge-62 Island
            MoveToX(engine, log, events, 62.5f, 180, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated);
            Assert.AreEqual(3, engine.GetWorldView().Player.Hp, "High viaduct bypass must avoid all rail-gun fire.");

            // Zone 3: High sleeper reward charge-67(67,6) -> R06(72..75) -> Goal(80,11)
            MoveToX(engine, log, events, 64.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 66.1f, 68.9f, 10, 150, "bridge-62->Ascent1(R10)");
            MoveToX(engine, log, events, 66.5f, 90, 0.25f);
            JumpAndLand(engine, log, events, 0f, 65.1f, 69.9f, 7, 150, "Ascent1->Charge67(R07)", true, true);
            MoveToX(engine, log, events, 69.2f, 90, 0.25f);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "charge-67"),
                "High Zone 3 sleeper must award charge-67.");
            JumpAndLand(engine, log, events, 1f, 72.1f, 75.9f, 6, 150, "Charge67->PreviewSleeper(R06)", true, true);
            MoveToX(engine, log, events, 75.2f, 90, 0.25f);
            WorldView pre = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format("[PrePreview] x={0:F2} footY={1:F2} grounded={2}", CenterX(pre.Player), FootY(pre.Player), pre.Player.Grounded));
            WalkRightToGoal(engine, log, events, 240);

            WorldView end = engine.GetWorldView();
            bool anyDash = events.Exists(e => e.Type == GameEventType.Dash);
            TestContext.Out.WriteLine(string.Format(
                "[NoDashReward] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4} dash={5} rank={6}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, anyDash, end.Rank));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(anyDash, "Full 3-crystal high viaduct reward route must require zero dashes.");
        }

        [Test]
        public void DeliberateSpikeFailureAtBridge62RespawnsAndRecovers()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            CrossZone1MainlineNoDash(engine, log, events);

            // Cross Zone 2 via high viaduct safely to activate bridge-62
            JumpAndLand(engine, log, events, 1f, 33.1f, 36.9f, 9, 90, "bridge-32->BypassEntry(R09)");
            MoveToX(engine, log, events, 36.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 37.1f, 41.9f, 6, 90, "BypassEntry->Charge38(R06)");
            MoveToX(engine, log, events, 41.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 45.1f, 52.9f, 5, 150, "Charge38->ViaductBeam(R05)");
            MoveToX(engine, log, events, 52.2f, 120, 0.25f);
            JumpAndLand(engine, log, events, 1f, 55.1f, 58.9f, 7, 150, "ViaductBeam->Descent(R07)");
            MoveToX(engine, log, events, 62.5f, 180, 0.35f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[1].Activated);

            // Deliberate failure: walk right off bridge-62 into the rail-shard spike bed (70..71, 12)
            bool died = false;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount >= 1) { died = true; break; }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(died, "Deliberately walking into rail-shard spike bed (70..71,12) should kill player.");

            // Wait for checkpoint respawn at bridge-62(62,11)
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Alive && v.Player.Grounded) break;
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
            }
            WorldView respawn = engine.GetWorldView();
            float rx = CenterX(respawn.Player);
            Assert.IsTrue(respawn.Player.Alive);
            Assert.GreaterOrEqual(rx, 60.5f);
            Assert.LessOrEqual(rx, 63.5f);
            Assert.AreEqual(3, respawn.Player.Hp);

            // Recover cleanly via mainline Zone 3 ascent
            CrossZone3MainlineNoDash(engine, log, events);
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} respawnX={4:F2} rank={5}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, rx, end.Rank));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(1, end.DeathCount);
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("rift");
            const int ticks = 480;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 180) f.MoveX = 1f;
                else if (t < 260) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 60 || t == 140 || t == 220 || t == 320) f.JumpPressed = true;
                if ((t >= 60 && t < 85) || (t >= 140 && t < 165) || (t >= 220 && t < 245) || (t >= 320 && t < 345)) f.JumpHeld = true;
                if (t == 155 || t == 340) f.DashPressed = true;
                if (t == 190 || t == 290) f.EchoPressed = true;
                if (t == 360) f.CancelEcho = true;
                if (t >= 390 && t < 430) f.Freeze = true;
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
    }
}
