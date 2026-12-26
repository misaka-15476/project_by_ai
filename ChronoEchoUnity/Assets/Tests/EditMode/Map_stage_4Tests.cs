using System;
using System.Collections.Generic;
using System.IO;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_stage_4Tests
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

        private static bool NearAnchor(PlayerView p, float anchorX, float anchorY)
        {
            return Math.Abs((p.X + p.W * 0.5f) / Tile - anchorX) < 2.6f &&
                   Math.Abs((p.Y + p.H) / Tile - anchorY) < 3.5f;
        }

        private static void Step(GameEngine engine, InputFrame input, List<GameEvent> allEvents)
        {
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
                Step(engine, input, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "MoveToX({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}",
                targetX, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive));
        }

        private static void JumpAndLand(
            GameEngine engine,
            List<GameEvent> events,
            float moveX,
            float minTargetX,
            float maxTargetX,
            int surfaceRow,
            int maxTicks,
            string label,
            int dashAtTick = -1,
            float dashMoveX = 1f,
            float dashMoveY = 0f)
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
                float targetCenter = (minTargetX + maxTargetX) * 0.5f;
                if (i == 0)
                {
                    input.MoveX = moveX;
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else
                {
                    if (dashAtTick >= 0 && i == dashAtTick)
                    {
                        input.DashPressed = true;
                        input.MoveX = dashMoveX;
                        input.MoveY = dashMoveY;
                    }
                    else if (cx >= minTargetX + 0.15f && cx <= maxTargetX - 0.15f)
                    {
                        input.MoveX = Math.Abs(cx - targetCenter) > 0.25f ? (cx < targetCenter ? 0.5f : -0.5f) : 0f;
                    }
                    else
                    {
                        input.MoveX = cx < minTargetX + 0.15f ? 1f : -1f;
                    }
                    input.JumpHeld = p.Vy < 0f;
                }
                Step(engine, input, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "{0}: failed to land x=[{1:F1},{2:F1}] row={3} (ended x={4:F2}, footY={5:F2}, grounded={6})",
                label, minTargetX, maxTargetX, surfaceRow, CenterX(end.Player), FootY(end.Player), end.Player.Grounded));
        }

        private static InputFrame DecideBossFightInput(
            WorldView v,
            int stepIndex,
            ref int lastSlashTick,
            ref int phase2FlankDoneTick,
            ref bool sawShieldBlock)
        {
            InputFrame input = InputFrame.CreateEmpty(v.Tick);
            PlayerView p = v.Player;
            BossView b = v.Boss;
            if (b == null || !b.Alive || !p.Alive)
            {
                return input;
            }

            float pcx = p.X + p.W * 0.5f;
            float pcy = p.Y + p.H * 0.5f;
            float bcx = b.X + b.W * 0.5f;
            float dx = bcx - pcx;
            float absDx = Math.Abs(dx);

            // Check if any enemy bullet is close and parryable
            bool bulletClose = false;
            float bulletDirX = dx >= 0f ? 1f : -1f;
            for (int i = 0; i < v.Bullets.Count; i++)
            {
                BulletView bv = v.Bullets[i];
                if (!bv.Active || bv.Owner != BulletOwner.Enemy) continue;
                float bdx = bv.X - pcx;
                float bdy = bv.Y - pcy;
                if (bdx * bdx + bdy * bdy < 58f * 58f)
                {
                    bulletClose = true;
                    bulletDirX = bdx >= 0f ? 1f : -1f;
                    break;
                }
            }

            if (bulletClose && p.SlashTimer <= 0f && v.Tick - lastSlashTick >= 24)
            {
                input.SlashPressed = true;
                input.MoveX = bulletDirX;
                input.AimX = bulletDirX;
                input.AimY = 0f;
                lastSlashTick = v.Tick;
                return input;
            }

            // Dodge or jump cleanly over lance lunge
            if (b.State == "telegraph_lance" && b.Telegraph > 0.72f && absDx < 220f && p.Grounded)
            {
                input.JumpPressed = true;
                input.JumpHeld = true;
                input.MoveX = dx >= 0f ? 1f : -1f;
                return input;
            }
            if (b.State == "lance_lunge")
            {
                if (p.Grounded && absDx < 190f)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else if (!p.Grounded && p.Vy < 0f)
                {
                    input.JumpHeld = true;
                }
                input.MoveX = dx >= 0f ? 1f : -1f;
                if (absDx < 96f && p.DashReady && p.Y + p.H < b.Y + 24f)
                {
                    input.DashPressed = true;
                }
                return input;
            }

            // Phase 2 Aegis shield: once we've demonstrated one frontal block (or if shield is active), flank behind boss
            if (b.ShieldActive)
            {
                float behindX = bcx - b.Facing * 44f;
                bool playerInFront = (b.Facing == 1 && pcx >= bcx) || (b.Facing == -1 && pcx <= bcx);

                if (playerInFront && !sawShieldBlock && absDx <= 58f && p.Grounded)
                {
                    // Intentionally test one frontal slash to verify ShieldBlock feedback
                    input.MoveX = dx >= 0f ? 1f : -1f;
                    input.AimX = input.MoveX;
                    if (v.Tick - lastSlashTick >= 26)
                    {
                        input.SlashPressed = true;
                        lastSlashTick = v.Tick;
                    }
                    return input;
                }

                if (playerInFront)
                {
                    // Jump & dash over Boss to get behind its shield
                    input.MoveX = dx >= 0f ? 1f : -1f;
                    if (p.Grounded && absDx < 150f)
                    {
                        input.JumpPressed = true;
                        input.JumpHeld = true;
                    }
                    else if (!p.Grounded && absDx < 85f && p.DashReady && p.Y + p.H < b.Y + 26f)
                    {
                        input.DashPressed = true;
                    }
                    else if (!p.Grounded && p.Vy < 0f)
                    {
                        input.JumpHeld = true;
                    }
                    return input;
                }

                // Behind Boss! Close in and shatter shield
                input.MoveX = pcx < behindX ? 1f : (pcx > behindX ? -1f : (dx >= 0f ? 1f : -1f));
                if (absDx < 58f && v.Tick - lastSlashTick >= 24)
                {
                    input.MoveX = dx >= 0f ? 1f : -1f;
                    input.AimX = input.MoveX;
                    input.SlashPressed = true;
                    lastSlashTick = v.Tick;
                    phase2FlankDoneTick = v.Tick;
                }
                return input;
            }

            // Unshielded (Phase 1 or Stagger): close distance and slash
            if (b.State == "telegraph_volley" && absDx < 160f)
            {
                input.MoveX = dx >= 0f ? 1f : -1f;
            }
            else if (absDx > 48f)
            {
                input.MoveX = dx >= 0f ? 1f : -1f;
                if (p.DashReady && absDx > 140f && absDx < 320f && b.State != "telegraph_lance" && stepIndex % 90 == 0)
                {
                    input.DashPressed = true;
                }
            }
            else
            {
                input.MoveX = dx >= 0f ? 1f : -1f;
            }

            if (absDx <= 62f && Math.Abs(p.Y + p.H - (b.Y + b.H)) < 48f && v.Tick - lastSlashTick >= 25)
            {
                input.SlashPressed = true;
                input.AimX = dx >= 0f ? 1f : -1f;
                input.AimY = 0f;
                lastSlashTick = v.Tick;
            }

            return input;
        }

        [Test]
        public void StructureAnchorsAndLegacyBaselineValid()
        {
            LevelData level = MapLibrary.Build("stage-4");
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, validated.Error);

            Assert.AreEqual("stage-4", level.Id);
            Assert.AreEqual(40, level.Width);
            Assert.AreEqual(16, level.Height);
            Assert.AreEqual(4, level.Spawn.Tx);
            Assert.AreEqual(13, level.Spawn.Ty);
            Assert.AreEqual(36, level.Goal.Tx);
            Assert.AreEqual(13, level.Goal.Ty);
            Assert.IsTrue(level.Chapter, "MapLibrary.Build('stage-4') must enable Chapter mode.");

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

            // Checkpoint & Boss IDs/bounds preserved
            Assert.AreEqual(1, level.Checkpoints.Count);
            Assert.AreEqual("s4-cp1", level.Checkpoints[0].Id);
            Assert.AreEqual(4, level.Checkpoints[0].Tx);
            Assert.AreEqual(13, level.Checkpoints[0].Ty);
            Assert.AreEqual(0, level.Enemies.Count);
            Assert.IsNotNull(level.Boss);
            Assert.AreEqual("archon-0", level.Boss.Id);
            Assert.AreEqual(22, level.Boss.Tx);
            Assert.AreEqual(13, level.Boss.Ty);
            Assert.AreEqual(2, level.Boss.ArenaLeftTx);
            Assert.AreEqual(37, level.Boss.ArenaRightTx);

            // EastRing story anchors: floor row 14 completely solid, clear headroom, zero spikes inside arena
            for (int x = 1; x <= 38; x++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, x, 14), "Sanctum floor row 14 must stay solid at x=" + x);
                for (int y = 1; y <= 13; y++)
                {
                    TileType t = TileAt(level, x, y);
                    Assert.AreNotEqual(TileType.Solid, t, "No interior solid tile allowed to block lance/volley at (" + x + "," + y + ")");
                    Assert.AreNotEqual(TileType.Spike, t, "No floor/air spike allowed inside boss arena at (" + x + "," + y + ")");
                }
            }

            // Central calibration nave (x=17..22, y=7..13) completely open for Socket(20,14), Archon(18,14), Boss(22,13)
            for (int x = 17; x <= 22; x++)
            {
                for (int y = 7; y <= 13; y++)
                {
                    Assert.AreEqual(TileType.Empty, TileAt(level, x, y), "Central nave must stay clear at (" + x + "," + y + ")");
                }
            }

            // Post-battle east well (x=34..38, y=1..12) completely open above Tube/Letter(34,14) and Goal(36,13)
            for (int x = 34; x <= 38; x++)
            {
                for (int y = 1; y <= 12; y++)
                {
                    Assert.AreEqual(TileType.Empty, TileAt(level, x, y), "Post-battle exit shaft must stay clear at (" + x + "," + y + ")");
                }
            }

            // Symmetric wing evasion bands
            for (int x = 6; x <= 11; x++) Assert.AreEqual(TileType.OneWay, TileAt(level, x, 11));
            for (int x = 28; x <= 33; x++) Assert.AreEqual(TileType.OneWay, TileAt(level, x, 11));
            for (int x = 10; x <= 16; x++) Assert.AreEqual(TileType.OneWay, TileAt(level, x, 8));
            for (int x = 23; x <= 29; x++) Assert.AreEqual(TileType.OneWay, TileAt(level, x, 8));

            // Clear ground sightlines across the entire sanctum
            RaycastHit sightline = Physics2D.RaycastWorld(
                level, Array.Empty<SolidRect>(), 4.5f * Tile, 13.0f * Tile, 36.5f * Tile, 13.0f * Tile);
            Assert.IsFalse(sightline.Hit, "Spawn must have unobstructed sightline to Socket, Boss, Letter, and Goal.");

            // Build() returns independent copies
            LevelData copy = MapLibrary.Build("stage-4");
            Assert.AreNotSame(level.Grid, copy.Grid);
            Assert.AreNotSame(level.Crystals, copy.Crystals);
            copy.Grid[5 * copy.Width + 5] = (int)TileType.Solid;
            Assert.AreEqual(TileType.Empty, TileAt(level, 5, 5));

            // EnemyLibrary.Arena("Archon") points to stage-4
            LevelData arena = EnemyLibrary.Arena("Archon");
            Assert.AreEqual("stage-4", arena.Id);
            Assert.AreEqual(3, arena.Crystals.Count);

            // BuiltinLevels original stage-4 stays untouched
            LevelData legacy = BuiltinLevels.GetStageById("stage-4");
            Assert.IsNotNull(legacy);
            Assert.AreEqual(2, legacy.Crystals.Count);
            Assert.AreEqual(TileType.OneWay, TileAt(legacy, 5, 11));
            Assert.AreEqual(TileType.Empty, TileAt(legacy, 12, 8));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 12, 8));
        }

        [Test]
        public void WingPlatformsAndUpperNaveCrossWork()
        {
            // Pure geometry reachability check (Boss cleared/removed on cloned copy only)
            LevelData level = MapLibrary.Build("stage-4");
            level.Boss = null;
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<GameEvent> events = new List<GameEvent>();

            // Climb west lower wing (6..11,11) -> west upper wing (10..15,8)
            MoveToX(engine, events, 5.2f, 120);
            JumpAndLand(engine, events, 1f, 6.2f, 10.8f, 11, 120, "Floor->WestLower");

            MoveToX(engine, events, 10.5f, 120);
            JumpAndLand(engine, events, 1f, 10.2f, 15.8f, 8, 120, "WestLower->WestUpper");

            // Jump + dash across open central nave (17..22) over Socket(20,14) to east upper wing (23..29,8)
            MoveToX(engine, events, 16.2f, 140, 0.25f);
            JumpAndLand(engine, events, 1f, 23.1f, 28.9f, 8, 160, "WestUpper->EastUpper", 30, 1f, 0f);

            bool touchedCrestCrystal = false;
            bool touchedFloorCrystal = false;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == GameEventType.CrystalPickup && events[i].Id == "s4-c3") touchedCrestCrystal = true;
            }
            TestContext.Out.WriteLine("[Geometry] crossed nave, touchedCrestCrystal(s4-c3)=" + touchedCrestCrystal);
            Assert.IsTrue(touchedCrestCrystal, "Crest crystal s4-c3(20,5) should be picked up cleanly when dashing across the upper nave.");

            // Drop through east upper wing (↓+跳) onto east lower wing (28..33,11)
            MoveToX(engine, events, 28.5f, 120, 0.2f);
            InputFrame drop1 = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            drop1.MoveY = 1f;
            drop1.JumpPressed = true;
            drop1.JumpHeld = true;
            Step(engine, drop1, events);
            for (int i = 0; i < 60; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), events);
            }
            Assert.IsTrue(engine.GetWorldView().Player.Grounded);
            Assert.AreEqual(11f, FootY(engine.GetWorldView().Player), 0.15f, "Down+Jump on EastUpper should land cleanly on EastLower.");

            // Drop through east lower wing onto sanctum floor near Tube/Letter(34,14)
            InputFrame drop2 = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            drop2.MoveY = 1f;
            drop2.JumpPressed = true;
            drop2.JumpHeld = true;
            Step(engine, drop2, events);
            for (int i = 0; i < 60; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), events);
            }
            Assert.IsTrue(engine.GetWorldView().Player.Grounded);
            Assert.AreEqual(14f, FootY(engine.GetWorldView().Player), 0.15f, "Down+Jump on EastLower should drop to floor row 14.");

            // Verify side crystal s4-c1(13,9) can be collected from floor jump, plus Echo record & V cancel
            MoveToX(engine, events, 13.5f, 360);
            InputFrame jumpC1 = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            jumpC1.JumpPressed = true;
            jumpC1.JumpHeld = true;
            Step(engine, jumpC1, events);
            for (int i = 0; i < 50; i++)
            {
                InputFrame hold = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
                hold.JumpHeld = engine.GetWorldView().Player.Vy < 0f;
                Step(engine, hold, events);
            }
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == GameEventType.CrystalPickup && events[i].Id == "s4-c1") touchedFloorCrystal = true;
            }
            Assert.IsTrue(touchedFloorCrystal, "Crystal s4-c1(13,9) should be reachable from floor jump.");

            // Echo + CancelEcho check
            InputFrame echoStart = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            echoStart.EchoPressed = true;
            Step(engine, echoStart, events);
            for (int i = 0; i < 16; i++) Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), events);
            InputFrame echoSpawn = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            echoSpawn.EchoPressed = true;
            Step(engine, echoSpawn, events);
            Assert.IsTrue(engine.GetWorldView().Echo.Active);
            InputFrame cancel = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            cancel.CancelEcho = true;
            Step(engine, cancel, events);
            Assert.IsFalse(engine.GetWorldView().Echo.Active);

            // Walk to Socket(20,14) and Letter(34,14) and Goal(36,13)
            MoveToX(engine, events, 20f, 180);
            Assert.IsTrue(NearAnchor(engine.GetWorldView().Player, 20f, 14f), "Socket(20,14) must be reachable on floor.");
            MoveToX(engine, events, 34f, 240);
            Assert.IsTrue(NearAnchor(engine.GetWorldView().Player, 34f, 14f), "Letter/Tube(34,14) must be reachable on floor.");
        }

        [Test]
        public void HighPlatformCannotCheeseBossLanceOrVolley()
        {
            LevelData level = MapLibrary.Build("stage-4");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<GameEvent> events = new List<GameEvent>();

            // Climb immediately to the HIGHEST platform (WestUpper x=10..15, row 8)
            MoveToX(engine, events, 5.2f, 120);
            JumpAndLand(engine, events, 1f, 6.2f, 10.8f, 11, 120, "CheeseTest->WestLower");
            MoveToX(engine, events, 10.5f, 120);
            JumpAndLand(engine, events, 1f, 10.2f, 14.2f, 8, 120, "CheeseTest->WestUpper");

            int hpOnArrival = engine.GetWorldView().Player.Hp;
            bool sawLancePassUnderneath = false;
            bool sawVolleyFire = false;
            bool tookVolleyHitOnHighPlatform = false;
            float minBossX = float.MaxValue;
            float maxBossX = float.MinValue;

            for (int i = 0; i < 650; i++)
            {
                WorldView v = engine.GetWorldView();
                int before = events.Count;
                Step(engine, InputFrame.CreateEmpty(v.Tick), events);
                WorldView after = engine.GetWorldView();

                if (after.Boss != null)
                {
                    float bcx = (after.Boss.X + after.Boss.W * 0.5f) / Tile;
                    if (bcx < minBossX) minBossX = bcx;
                    if (bcx > maxBossX) maxBossX = bcx;
                    if (after.Boss.State == "lance_lunge" && Math.Abs(bcx - CenterX(after.Player)) < 2f)
                    {
                        sawLancePassUnderneath = true;
                    }
                }
                for (int e = before; e < events.Count; e++)
                {
                    if (events[e].Type == GameEventType.BulletFire) sawVolleyFire = true;
                    if (events[e].Type == GameEventType.PlayerHit && events[e].Source == DamageSource.Projectile)
                    {
                        tookVolleyHitOnHighPlatform = true;
                    }
                }
                if (sawVolleyFire && tookVolleyHitOnHighPlatform && sawLancePassUnderneath) break;
            }

            TestContext.Out.WriteLine(string.Format(
                "[NoCheese] lanceUnder={0} bossX=[{1:F1},{2:F1}] volleyFired={3} hitOnHighPlatform={4} hpBefore={5} hpAfter={6}",
                sawLancePassUnderneath, minBossX, maxBossX, sawVolleyFire, tookVolleyHitOnHighPlatform,
                hpOnArrival, engine.GetWorldView().Player.Hp));

            Assert.IsTrue(sawLancePassUnderneath, "Boss lance must pass cleanly underneath WestLower/WestUpper without stalling on solid blocks.");
            Assert.IsTrue(sawVolleyFire, "Boss must fire aimed volley up toward the highest wing platform.");
            Assert.IsTrue(tookVolleyHitOnHighPlatform, "Highest wing platform (row 8) must NOT block Boss aimed volley bullets.");
        }

        [Test]
        public void BossPhase1ParryPhase2FlankAndCalibrationGateWork()
        {
            LevelData level = new ChapterRun { Index = 4, Extension = 0 }.BuildRoom();
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            GameWorld world = engine.GetWorld();
            world.AwaitCalibration = true; // Matches Campaign mode in GameBootstrap.EastRing.SyncRing()
            List<GameEvent> events = new List<GameEvent>();

            bool sawPhase2 = false;
            bool sawShieldBlock = false;
            bool sawShieldBreak = false;
            bool sawBossDie = false;
            int lastSlashTick = -100;
            int phase2FlankDoneTick = -1;
            int phase2Tick = -1;
            int killTick = -1;

            for (int step = 0; step < 3600; step++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Boss == null || !v.Boss.Alive)
                {
                    sawBossDie = true;
                    killTick = v.Tick;
                    break;
                }
                if (v.DeathCount > 0)
                {
                    Assert.Fail("Fight bot died unexpectedly at tick=" + v.Tick + " bossHp=" + v.Boss.Hp + " phase=" + v.Boss.Phase);
                }

                InputFrame input = DecideBossFightInput(v, step, ref lastSlashTick, ref phase2FlankDoneTick, ref sawShieldBlock);
                int before = events.Count;
                Step(engine, input, events);
                for (int e = before; e < events.Count; e++)
                {
                    if (events[e].Type == GameEventType.BossPhase2) { sawPhase2 = true; phase2Tick = v.Tick; }
                    if (events[e].Type == GameEventType.ShieldBlock) sawShieldBlock = true;
                    if (events[e].Type == GameEventType.ShieldBreak) sawShieldBreak = true;
                    if (events[e].Type == GameEventType.BossDie) sawBossDie = true;
                }
            }

            WorldView afterKill = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[BossFight] died={0} phase2Tick={1} killTick={2} sec={3:F2}s hp={4}/{5} parries={6} shieldBlock={7} shieldBreak={8}",
                sawBossDie, phase2Tick, killTick, afterKill.ElapsedSec,
                afterKill.Player.Hp, afterKill.Player.MaxHp, afterKill.ParryCount,
                sawShieldBlock, sawShieldBreak));

            Assert.IsTrue(sawBossDie, "Boss ARCHON-0 must be defeatable cleanly with standard player controls.");
            Assert.IsTrue(sawPhase2, "Boss must transition into Phase 2 at half HP.");
            Assert.IsTrue(sawShieldBlock, "Phase 2 frontal Aegis must block frontal slash.");
            Assert.IsTrue(sawShieldBreak, "Flanking behind Phase 2 Boss must break Aegis shield.");

            // Verify AwaitCalibration blocks Goal even after Boss is defeated
            MoveToX(engine, events, 36.2f, 660, 0.25f);
            Assert.IsFalse(engine.GetWorldView().GoalReady, "Goal must stay locked while AwaitCalibration is true.");
            Assert.IsFalse(engine.GetWorldView().Cleared, "Stage must NOT clear before manual Socket calibration.");

            // Walk to Socket(20,14) and verify SceneClock abort / skip / completion
            MoveToX(engine, events, 20f, 480, 0.25f);
            Assert.IsTrue(NearAnchor(engine.GetWorldView().Player, 20f, 14f), "Player must reach Socket(20,14) cleanly.");

            StoryProgress story = new StoryProgress();
            story.Set(EastRing.Boss, 1);

            SceneClock aborted = new SceneClock();
            aborted.Start(18, () => EastRing.Calibrate(story));
            aborted.Advance(3, false);
            aborted.Cancel();
            Assert.AreEqual(0, story.Read(EastRing.Done));

            // Skip cutscene -> finishes immediately and unlocks exit shaft & Letter
            SceneClock skipped = new SceneClock();
            skipped.Start(18, () => EastRing.Calibrate(story));
            skipped.Advance(1, true);
            Assert.AreEqual(1, story.Read(EastRing.Done));
            Assert.AreEqual(1, story.Read("facility.ESCAPE_SHAFT"));
            Assert.AreEqual(1, story.Read("item.ITM-002"));
            Assert.AreEqual(17, story.Read("facility.LOST_17"));
            Assert.IsFalse(EastRing.Calibrate(story), "Calibration must only trigger once.");

            // Release AwaitCalibration gate as SyncRing() does after cutscene
            world.AwaitCalibration = false;
            Assert.IsTrue(engine.GetWorldView().GoalReady, "Goal must unlock once calibration finishes.");

            // Verify Letter/Tube(34,14) is reachable on the way to Goal(36,13)
            MoveToX(engine, events, 34f, 300, 0.25f);
            Assert.IsTrue(NearAnchor(engine.GetWorldView().Player, 34f, 14f), "Letter/Tube(34,14) must be reachable post-calibration.");

            // Walk into Goal(36,13) and clear chapter!
            bool cleared = false;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) { cleared = true; break; }
                InputFrame moveRight = InputFrame.CreateEmpty(v.Tick);
                moveRight.MoveX = 1f;
                Step(engine, moveRight, events);
            }
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[PostBoss] cleared={0} totalTicks={1} sec={2:F2}s rank={3} deaths={4}",
                cleared, end.Tick, end.ElapsedSec, end.Rank, end.DeathCount));
            Assert.IsTrue(cleared, "Player must clear stage-4 after calibration and reaching Goal(36,13).");
        }

        [Test]
        public void DeliberateDeathResetsBossAndRecoversToClear()
        {
            LevelData level = MapLibrary.Build("stage-4");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<GameEvent> events = new List<GameEvent>();

            // 1. Deliberately walk toward Boss and eat attacks until death
            bool respawned = false;
            for (int i = 0; i < 1800; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount >= 1 && v.Player.Alive && v.Player.Grounded)
                {
                    respawned = true;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (v.Boss != null && v.DeathCount == 0)
                {
                    float pcx = v.Player.X + v.Player.W * 0.5f;
                    float bcx = v.Boss.X + v.Boss.W * 0.5f;
                    input.MoveX = pcx < bcx ? 1f : -1f;
                }
                Step(engine, input, events);
            }

            WorldView afterDeath = engine.GetWorldView();
            Assert.IsTrue(respawned, "Deliberately eating Boss attacks must trigger death and checkpoint respawn.");
            Assert.AreEqual(1, afterDeath.DeathCount);
            Assert.AreEqual(4.5f, CenterX(afterDeath.Player), 0.7f, "Should respawn at s4-cp1(4,13).");
            Assert.AreEqual(14f, FootY(afterDeath.Player), 0.2f);
            Assert.AreEqual(afterDeath.Player.MaxHp, afterDeath.Player.Hp);
            Assert.IsNotNull(afterDeath.Boss);
            Assert.IsTrue(afterDeath.Boss.Alive);
            Assert.AreEqual(afterDeath.Boss.MaxHp, afterDeath.Boss.Hp, "Boss HP must reset cleanly after checkpoint respawn.");
            Assert.AreEqual(1, afterDeath.Boss.Phase);
            Assert.IsFalse(afterDeath.Boss.ShieldActive);

            // 2. Recover cleanly: defeat Boss and clear Goal(36,13)
            int lastSlashTick = -100;
            int phase2FlankDoneTick = -1;
            bool sawShieldBlock = false;
            for (int step = 0; step < 3600; step++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Boss == null || !v.Boss.Alive) break;
                InputFrame input = DecideBossFightInput(v, step, ref lastSlashTick, ref phase2FlankDoneTick, ref sawShieldBlock);
                int before = events.Count;
                Step(engine, input, events);
                for (int e = before; e < events.Count; e++)
                {
                    if (events[e].Type == GameEventType.ShieldBlock) sawShieldBlock = true;
                }
            }
            Assert.IsFalse(engine.GetWorldView().Boss.Alive, "Must defeat reset Boss after recovery.");

            bool cleared = false;
            for (int i = 0; i < 660; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) { cleared = true; break; }
                InputFrame move = InputFrame.CreateEmpty(v.Tick);
                move.MoveX = CenterX(v.Player) < 36.2f ? 1f : -1f;
                Step(engine, move, events);
            }
            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Player.Hp, end.Player.MaxHp));
            Assert.IsTrue(cleared, "Must recover from death and clear stage-4.");
            Assert.AreEqual(1, end.DeathCount);
        }

        [Test]
        public void OldChapterRouteReplayStatusCheck()
        {
            string routePath = Path.Combine(TestContext.CurrentContext.TestDirectory, "Routes", "route_stage-4.txt");
            if (!File.Exists(routePath))
            {
                Assert.Inconclusive("route_stage-4.txt not present in test output directory.");
                return;
            }

            LevelData level = MapLibrary.Build("stage-4");
            GameWorld w = new GameWorld(level);
            int lineNum = 0;
            foreach (string row in File.ReadLines(routePath))
            {
                lineNum++;
                string[] data = row.Split(',');
                InputFrame input = InputFrame.CreateEmpty(w.Tick);
                input.MoveX = int.Parse(data[0]);
                input.MoveY = int.Parse(data[1]);
                input.JumpHeld = true;
                input.JumpPressed = data[2] == "1";
                input.DashPressed = data[3] == "1";
                input.SlashPressed = data[4] == "1";
                input.EchoPressed = data[5] == "1";
                input.Freeze = data.Length > 6 && data[6] == "1";
                input.AttackHeld = data.Length > 7 && data[7] == "1";
                w.Step(input);
                if (w.Cleared) break;
            }

            TestContext.Out.WriteLine(string.Format(
                "[OldReplay] linesConsumed={0} cleared={1} deaths={2} bossAlive={3} bossHp={4} playerX={5:F1} elapsed={6:F2}s",
                lineNum, w.Cleared, w.DeathCount, w.Boss != null && w.Boss.Alive,
                w.Boss != null ? w.Boss.Hp : 0, w.Player.X, w.ElapsedSec));

            // Compare frame-by-frame against original BuiltinLevels stage-4
            LevelData legacy = BuiltinLevels.GetStageById("stage-4");
            GameWorld wLegacy = new GameWorld(legacy);
            GameWorld wNew = new GameWorld(MapLibrary.Build("stage-4"));
            int firstDivergeTick = -1;
            int tick = 0;
            foreach (string row in File.ReadLines(routePath))
            {
                tick++;
                string[] data = row.Split(',');
                InputFrame input = InputFrame.CreateEmpty(wLegacy.Tick);
                input.MoveX = int.Parse(data[0]);
                input.MoveY = int.Parse(data[1]);
                input.JumpHeld = true;
                input.JumpPressed = data[2] == "1";
                input.DashPressed = data[3] == "1";
                input.SlashPressed = data[4] == "1";
                input.EchoPressed = data[5] == "1";
                input.Freeze = data.Length > 6 && data[6] == "1";
                input.AttackHeld = data.Length > 7 && data[7] == "1";
                wLegacy.Step(input);
                wNew.Step(input);
                if (firstDivergeTick < 0 && wLegacy.ComputeWorldHash() != wNew.ComputeWorldHash())
                {
                    firstDivergeTick = tick;
                }
                if (wLegacy.Cleared && wNew.Cleared) break;
            }
            TestContext.Out.WriteLine(string.Format(
                "[OldReplayCompare] firstDivergeTick={0} legacyCleared={1} newCleared={2}",
                firstDivergeTick, wLegacy.Cleared, wNew.Cleared));
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("stage-4");
            const int ticks = 480;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 150) f.MoveX = 1f;
                else if (t < 280) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 40 || t == 110 || t == 210 || t == 320) f.JumpPressed = true;
                if ((t >= 40 && t < 65) || (t >= 110 && t < 135) || (t >= 210 && t < 235) || (t >= 320 && t < 345))
                {
                    f.JumpHeld = true;
                }
                if (t == 75 || t == 240 || t == 360) f.DashPressed = true;
                if (t == 90 || t == 180 || t == 290 || t == 400) f.SlashPressed = true;
                if (t == 25 || t == 100) f.EchoPressed = true;
                if (t == 195) f.CancelEcho = true;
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
