using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Enemy_TurretTests
    {
        private const float Tile = GameConstants.TileSize;

        private static LevelData BuildArenaLevel(int tier, bool chapter)
        {
            LevelData blank = BuiltinLevels.CreateBlankEditableLevel();
            if (!chapter)
            {
                return blank;
            }

            // Build from an existing chapter room via MapLibrary.Build so LevelData.Chapter is true
            // without touching internal setters or using reflection (Unity EditMode asmdef CS0200 fix).
            int clampedTier = Math.Max(0, Math.Min(4, tier));
            string routeId = ChapterRun.Routes[2 * clampedTier];
            LevelData level = MapLibrary.Build(routeId);
            Assert.IsTrue(level.Chapter, "Chapter template room must carry Chapter=true: " + routeId);
            Assert.AreEqual(clampedTier, ChapterRun.Zone(level.Id), "Template room zone tier must match.");
            level.Version = blank.Version;
            level.Name = blank.Name;
            level.Subtitle = blank.Subtitle;
            level.Width = blank.Width;
            level.Height = blank.Height;
            level.Grid = (int[])blank.Grid.Clone();
            level.Spawn = new GridPos(blank.Spawn.Tx, blank.Spawn.Ty);
            level.Goal = new GridPos(blank.Goal.Tx, blank.Goal.Ty);
            level.Plates.Clear();
            level.Gates.Clear();
            level.Crystals.Clear();
            level.Checkpoints.Clear();
            level.Enemies.Clear();
            level.Boss = null;
            level.Hints.Clear();
            level.ParTimeSec = blank.ParTimeSec;
            return level;
        }

        private static GameWorld CreateArena(
            string turretId,
            int turretTx,
            int turretTy,
            int facing,
            int tier = 0,
            bool chapter = false)
        {
            LevelData level = BuildArenaLevel(tier, chapter);
            level.Enemies.Add(new EnemyDef
            {
                Id = turretId,
                Kind = EnemyKind.Turret,
                Tx = turretTx,
                Ty = turretTy,
                Facing = facing,
            });
            GameWorld world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            world.Player.MaxHp = 99;
            world.Player.Hp = 99;
            return world;
        }

        private static void PlacePlayer(GameWorld world, float centerX, float footY)
        {
            world.Player.Reset(centerX - world.Player.W * 0.5f, footY - world.Player.H);
            world.Player.MaxHp = 99;
            world.Player.Hp = 99;
            world.Player.Grounded = true;
        }

        private static int CountBulletFire(List<GameEvent> events)
        {
            int count = 0;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == GameEventType.BulletFire)
                {
                    count++;
                }
            }
            return count;
        }

        private static EnemyView FindEnemy(WorldView view, string id)
        {
            for (int i = 0; i < view.Enemies.Count; i++)
            {
                if (view.Enemies[i].Id == id)
                {
                    return view.Enemies[i];
                }
            }
            return null;
        }

        private static RayDebug FindRay(IReadOnlyList<RayDebug> rays, string label)
        {
            for (int i = 0; i < rays.Count; i++)
            {
                if (rays[i].Label == label)
                {
                    return rays[i];
                }
            }
            return null;
        }

        private static void AdvanceInitialCooldown(GameWorld world)
        {
            // EnemyEntity initializes _cooldownTicks = 42 for Turret.
            for (int i = 0; i < 42; i++)
            {
                world.Step(InputFrame.CreateEmpty(world.Tick));
            }
        }

        [Test]
        public void CoverBlocksLosRecordsRayAndAbortsAiming()
        {
            GameWorld world = CreateArena("watch", 12, 11, -1);
            // Place a solid pillar at column 8, rows 9..11 blocking turret LOS to spawn player.
            for (int ty = 9; ty <= 11; ty++)
            {
                world.Level.Grid[ty * world.Level.Width + 8] = (int)TileType.Solid;
            }

            PlacePlayer(world, 5.5f * Tile, 12f * Tile);
            int totalShots = 0;
            bool sawBlockedRay = false;

            for (int i = 0; i < 160; i++)
            {
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                totalShots += CountBulletFire(ev);
                RayDebug ray = FindRay(world.Rays, "watch:los");
                if (ray != null && ray.Hit)
                {
                    sawBlockedRay = true;
                }
                Assert.AreEqual("idle", world.ToWorldView().Enemies[0].State);
            }

            Assert.IsTrue(sawBlockedRay, "Turret must record watch:los ray with Hit=true when blocked by cover.");
            Assert.AreEqual(0, totalShots, "Turret must never fire through solid cover.");

            // Open cover briefly so turret enters early Charge, then re-seal before lock (tick 28).
            for (int ty = 9; ty <= 11; ty++)
            {
                world.Level.Grid[ty * world.Level.Width + 8] = (int)TileType.Empty;
            }
            world.Step(InputFrame.CreateEmpty(world.Tick)); // enters Charge
            Assert.AreEqual("charge", world.ToWorldView().Enemies[0].State);

            for (int i = 0; i < 12; i++)
            {
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                Assert.AreEqual(0, CountBulletFire(ev));
            }

            // Re-insert solid cover mid-charge (before 20-tick lock) -> must abort cleanly to idle.
            for (int ty = 9; ty <= 11; ty++)
            {
                world.Level.Grid[ty * world.Level.Width + 8] = (int)TileType.Solid;
            }
            List<GameEvent> abortEv = world.Step(InputFrame.CreateEmpty(world.Tick));
            Assert.AreEqual(0, CountBulletFire(abortEv));
            Assert.AreEqual("idle", world.ToWorldView().Enemies[0].State);

            // Confirm zero shot fires during remainder of window.
            for (int i = 0; i < 80; i++)
            {
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                Assert.AreEqual(0, CountBulletFire(ev));
            }
        }

        [Test]
        public void Final20TicksLockAimDirectionCannotBendShot()
        {
            GameWorld world = CreateArena("lock-t0", 12, 11, -1);
            PlacePlayer(world, 7.5f * Tile, 12f * Tile);
            AdvanceInitialCooldown(world);

            // Tick entering Charge
            world.Step(InputFrame.CreateEmpty(world.Tick));
            Assert.AreEqual("charge", world.ToWorldView().Enemies[0].State);

            // Run 29 charge ticks so we are strictly inside the final 20-tick lock window (ticks 29..48).
            for (int i = 0; i < 29; i++)
            {
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                Assert.AreEqual(0, CountBulletFire(ev), "Must not fire before full 48-tick charge.");
            }

            // Cross directly behind turret (to the right side).
            PlacePlayer(world, 17.5f * Tile, 12f * Tile);

            int remainingTicksToFire = 0;
            bool fired = false;
            for (int i = 0; i < 30; i++)
            {
                remainingTicksToFire++;
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                if (CountBulletFire(ev) > 0)
                {
                    fired = true;
                    break;
                }
            }

            Assert.IsTrue(fired, "Locked turret must finish firing committed shot.");
            Assert.AreEqual(48, 29 + remainingTicksToFire, "Tier 0 single-shot charge must take exactly 48 ticks.");

            WorldView view = world.ToWorldView();
            Assert.GreaterOrEqual(view.Bullets.Count, 1);
            Assert.Less(view.Bullets[0].Vx, -200f, "Locked shot must fire straight LEFT and must not bend behind turret.");
        }

        [Test]
        public void CloseRangeDoesNotInstantFire()
        {
            GameWorld world = CreateArena("close-t0", 12, 11, -1);
            // Place player very close (28px in front of turret center).
            PlacePlayer(world, 12.5f * Tile - 28f, 12f * Tile);
            AdvanceInitialCooldown(world);

            // Start Charge
            List<GameEvent> startEv = world.Step(InputFrame.CreateEmpty(world.Tick));
            Assert.AreEqual(0, CountBulletFire(startEv));
            Assert.AreEqual("charge", world.ToWorldView().Enemies[0].State);

            for (int t = 1; t <= 47; t++)
            {
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                Assert.AreEqual(0, CountBulletFire(ev), "Close-range target must not trigger instant fire (tick " + t + ").");
            }

            List<GameEvent> fireEv = world.Step(InputFrame.CreateEmpty(world.Tick));
            Assert.AreEqual(1, CountBulletFire(fireEv), "Tier 0 close-range shot must fire on tick 48 of charge.");
        }

        [Test]
        public void ThreeRoundsTrigger110TickOverheatVent()
        {
            GameWorld world = CreateArena("heat-t0", 12, 11, -1);
            PlacePlayer(world, 6.5f * Tile, 12f * Tile);

            List<int> fireTicks = new List<int>();
            int ventTicksObserved = 0;
            bool insideVent = false;

            for (int t = 0; t < 650; t++)
            {
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                int fired = CountBulletFire(ev);
                if (fired > 0)
                {
                    fireTicks.Add(world.Tick);
                    if (fireTicks.Count == 3)
                    {
                        insideVent = true;
                        ventTicksObserved = 0;
                    }
                    else if (fireTicks.Count == 4)
                    {
                        break;
                    }
                }
                else if (insideVent)
                {
                    ventTicksObserved++;
                    if (ventTicksObserved <= 110)
                    {
                        EnemyView view = world.ToWorldView().Enemies[0];
                        Assert.AreEqual("recover", view.State, "Turret must stay in recover throughout 110-tick overheat vent.");
                        Assert.AreEqual(0f, view.Telegraph, 0.0001f);
                    }
                    else
                    {
                        insideVent = false;
                    }
                }
            }

            Assert.AreEqual(4, fireTicks.Count, "Expected 3 rounds, a 110-tick vent, and a 4th shot resuming afterwards.");
            int gapAfterRound3 = fireTicks[3] - fireTicks[2];
            // 110 vent ticks + 1 acquisition tick + 48 windup ticks = 159 ticks minimum
            Assert.GreaterOrEqual(gapAfterRound3, 110 + 48, "Gap after 3rd round must include full 110-tick overheat vent + windup.");
        }

        [Test]
        public void BellVariantSpawnsRadius9AndStandardSpawnsRadius5()
        {
            GameWorld bellWorld = CreateArena("bell", 12, 11, -1);
            GameWorld stdWorld = CreateArena("watch", 12, 11, -1);
            PlacePlayer(bellWorld, 6.5f * Tile, 12f * Tile);
            PlacePlayer(stdWorld, 6.5f * Tile, 12f * Tile);

            Assert.AreEqual(2, bellWorld.Enemies[0].MaxHp);
            Assert.AreEqual(2, stdWorld.Enemies[0].MaxHp);

            BulletView bellBullet = null;
            BulletView stdBullet = null;

            for (int i = 0; i < 120; i++)
            {
                bellWorld.Step(InputFrame.CreateEmpty(bellWorld.Tick));
                stdWorld.Step(InputFrame.CreateEmpty(stdWorld.Tick));
                if (bellBullet == null && bellWorld.ToWorldView().Bullets.Count > 0)
                {
                    bellBullet = bellWorld.ToWorldView().Bullets[0];
                }
                if (stdBullet == null && stdWorld.ToWorldView().Bullets.Count > 0)
                {
                    stdBullet = stdWorld.ToWorldView().Bullets[0];
                }
                if (bellBullet != null && stdBullet != null)
                {
                    break;
                }
            }

            Assert.IsNotNull(bellBullet, "bell turret must fire a bullet.");
            Assert.IsNotNull(stdBullet, "standard turret must fire a bullet.");
            Assert.AreEqual(9f, bellBullet.Radius, 0.01f, "bell turret must preserve radius 9f.");
            Assert.AreEqual(5f, stdBullet.Radius, 0.01f, "standard turret must use radius 5f.");
        }

        [Test]
        public void TierProgressionSingleVsDoubleBurst36TickInterval()
        {
            // Tier 0: single shots only (round 2 waits > 60 ticks after round 1).
            List<int> t0Shots = CaptureShotTicks(0, 6.5f * Tile, 420);
            Assert.GreaterOrEqual(t0Shots.Count, 3);
            Assert.Greater(t0Shots[1] - t0Shots[0], 60, "Tier 0 must fire single shots only.");
            Assert.Greater(t0Shots[2] - t0Shots[1], 60, "Tier 0 must fire single shots only.");

            // Tier 2: round 1 is single, round 2 is a double-shot burst with exact 36-tick gap!
            List<int> t2Shots = CaptureShotTicks(2, 6.5f * Tile, 420);
            Assert.GreaterOrEqual(t2Shots.Count, 4, "Tier 2 should emit single + double burst + next round.");
            Assert.AreEqual(36, t2Shots[2] - t2Shots[1], "Tier 2 double-shot burst interval must be exactly 36 ticks.");

            // Tier 4: faster windup, higher bullet speed, double-shot burst with exact 36-tick gap!
            GameWorld t4World = CreateArena("tier4", 12, 11, -1, 4, true);
            PlacePlayer(t4World, 6.5f * Tile, 12f * Tile);
            List<int> t4Shots = new List<int>();
            float t4Speed = 0f;
            for (int i = 0; i < 420; i++)
            {
                List<GameEvent> ev = t4World.Step(InputFrame.CreateEmpty(t4World.Tick));
                if (CountBulletFire(ev) > 0)
                {
                    t4Shots.Add(t4World.Tick);
                    if (t4Speed == 0f && t4World.ToWorldView().Bullets.Count > 0)
                    {
                        BulletView b = t4World.ToWorldView().Bullets[0];
                        t4Speed = (float)Math.Sqrt((double)b.Vx * b.Vx + (double)b.Vy * b.Vy);
                    }
                }
            }
            Assert.GreaterOrEqual(t4Shots.Count, 4);
            Assert.Less(t4Shots[0], t0Shots[0], "Tier 4 must charge faster than Tier 0.");
            Assert.AreEqual(36, t4Shots[2] - t4Shots[1], "Tier 4 double-shot burst interval must be exactly 36 ticks.");
            Assert.AreEqual(392f, t4Speed, 1.5f, "Tier 4 must retain TurretBoltSpeed = 320 + 18 * 4 = 392.");
        }

        private static List<int> CaptureShotTicks(int tier, float playerCenterX, int maxTicks)
        {
            GameWorld world = CreateArena("tier" + tier, 12, 11, -1, tier, true);
            PlacePlayer(world, playerCenterX, 12f * Tile);
            List<int> ticks = new List<int>();
            for (int i = 0; i < maxTicks; i++)
            {
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                if (CountBulletFire(ev) > 0)
                {
                    ticks.Add(world.Tick);
                }
            }
            return ticks;
        }

        [Test]
        public void ParryReflectedBulletDamagesAndKillsTurret()
        {
            GameWorld world = CreateArena("parry-target", 12, 11, -1);
            // Position player facing turret at safe parry range.
            PlacePlayer(world, 7.0f * Tile, 12f * Tile);
            int initialHp = world.Enemies[0].Hp;
            Assert.AreEqual(2, initialHp);

            bool parried = false;
            bool damagedTurret = false;

            for (int i = 0; i < 240; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(world.Tick);
                WorldView v = world.ToWorldView();
                for (int b = 0; b < v.Bullets.Count; b++)
                {
                    BulletView bullet = v.Bullets[b];
                    if (bullet.Owner == BulletOwner.Enemy)
                    {
                        float dist = Math.Abs(bullet.X - (v.Player.X + v.Player.W * 0.5f));
                        if (dist <= 44f)
                        {
                            input.MoveX = 1f;
                            input.SlashPressed = true;
                        }
                    }
                }
                List<GameEvent> ev = world.Step(input);
                for (int e = 0; e < ev.Count; e++)
                {
                    if (ev[e].Type == GameEventType.Parry) parried = true;
                    if (ev[e].Type == GameEventType.EnemyHit || ev[e].Type == GameEventType.EnemyDie) damagedTurret = true;
                }
                if (parried && damagedTurret)
                {
                    break;
                }
            }

            Assert.IsTrue(parried, "Player must be able to parry incoming turret bolt.");
            Assert.GreaterOrEqual(world.ParryCount, 1);
            Assert.IsTrue(damagedTurret, "Parried bolt must reflect back and damage the turret.");
            Assert.Less(world.Enemies[0].Hp, initialHp);
        }

        [Test]
        public void RelayIsUnaffectedAndStillUsesFiringCycle()
        {
            LevelData level = BuildArenaLevel(0, true);
            level.Enemies.Add(new EnemyDef { Id = "relay", Kind = EnemyKind.Turret, Tx = 10, Ty = 11, Facing = -1 });
            level.Enemies.Add(new EnemyDef { Id = "forge-guard", Kind = EnemyKind.Stalker, Tx = 20, Ty = 11, Facing = -1 });
            GameWorld world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            world.Player.MaxHp = 99;
            world.Player.Hp = 99;

            int relayFireTick = -1;
            bool reinforced = false;

            for (int t = 0; t < 160; t++)
            {
                List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                if (FindEnemy(world.ToWorldView(), "forge-guard").Reinforced)
                {
                    reinforced = true;
                }
                if (relayFireTick < 0 && CountBulletFire(ev) > 0)
                {
                    relayFireTick = world.Tick;
                }
            }

            // Relay runs its own Brain.cs cycle (not Turret's 48-tick charge -> tick 91 at T0).
            // At T0 with Relay's 72-tick AmberPulse: 42 initial cooldown + 1 detect + 72 charge = 115 ticks.
            Assert.AreEqual(5, world.Enemies[0].MaxHp);
            Assert.AreNotEqual(91, relayFireTick, "Relay must not inherit Turret's 48-tick charge timing.");
            Assert.AreEqual(115, relayFireTick, "Relay must fire on its own Cycle 0 tick (115), unaffected by Turret.");
            Assert.IsTrue(reinforced, "Relay charge window must still grant Reinforced support to forge-guard.");
        }

        [Test]
        public void CoTestRoomsStage1AndVestrySanity()
        {
            // stage-1
            LevelData stage1 = MapLibrary.Build("stage-1");
            Assert.IsTrue(LevelValidator.ValidateLevel(stage1).Ok);
            GameWorld s1World = new GameWorld(stage1, GameConstants.DefaultSeed, GameMode.Playing);
            // Stand behind cover parapet (43,10..11)
            PlacePlayer(s1World, 41.5f * Tile, 12f * Tile);
            for (int i = 0; i < 160; i++)
            {
                List<GameEvent> ev = s1World.Step(InputFrame.CreateEmpty(s1World.Tick));
                Assert.AreEqual(0, CountBulletFire(ev), "s1-t1 must not fire through cover parapet (43,10..11).");
            }
            // Stand above solid rain eave (44..51,5)
            PlacePlayer(s1World, 48.5f * Tile, 5f * Tile);
            for (int i = 0; i < 160; i++)
            {
                List<GameEvent> ev = s1World.Step(InputFrame.CreateEmpty(s1World.Tick));
                Assert.AreEqual(0, CountBulletFire(ev), "s1-t1 must not fire through solid rain eave.");
            }

            // vestry
            LevelData vestry = MapLibrary.Build("vestry");
            Assert.IsTrue(LevelValidator.ValidateLevel(vestry).Ok);
            GameWorld vWorld = new GameWorld(vestry, GameConstants.DefaultSeed, GameMode.Playing);
            EnemyView bell = FindEnemy(vWorld.ToWorldView(), "bell");
            EnemyView watch = FindEnemy(vWorld.ToWorldView(), "watch");
            EnemyView relay = FindEnemy(vWorld.ToWorldView(), "relay");
            Assert.IsNotNull(bell);
            Assert.IsNotNull(watch);
            Assert.IsNotNull(relay);
            Assert.AreEqual(2, bell.MaxHp);
            Assert.AreEqual(2, watch.MaxHp);
            Assert.AreEqual(5, relay.MaxHp);

            // Safe observatory slot behind pillar (59,10..11)
            PlacePlayer(vWorld, 56.5f * Tile, 12f * Tile);
            int hpStart = vWorld.Player.Hp;
            for (int i = 0; i < 220; i++)
            {
                vWorld.Step(InputFrame.CreateEmpty(vWorld.Tick));
            }
            Assert.AreEqual(hpStart, vWorld.Player.Hp, "Observatory safe slot must remain damage-free.");
        }

        [Test]
        public void FourRequiredTrajectoriesNoInfiniteLoopOrWallShot()
        {
            // 1. Stationary trajectory: cycles cleanly through rounds and 110-tick overheat vent.
            GameWorld stationary = CreateArena("traj-static", 12, 11, -1);
            PlacePlayer(stationary, 6.5f * Tile, 12f * Tile);
            int staticShots = 0;
            for (int i = 0; i < 800; i++)
            {
                staticShots += CountBulletFire(stationary.Step(InputFrame.CreateEmpty(stationary.Tick)));
            }
            Assert.GreaterOrEqual(staticShots, 4, "Stationary target should cycle past overheat vent cleanly.");
            Assert.LessOrEqual(staticShots, 10, "Overheat vent must bound stationary fire rate.");

            // 2. Continuous retreat: backing out of TurretRange cleanly aborts early charge and returns to idle sweep.
            GameWorld retreat = CreateArena("traj-retreat", 18, 11, -1);
            PlacePlayer(retreat, 11.0f * Tile, 12f * Tile);
            AdvanceInitialCooldown(retreat);
            int retreatShots = 0;
            for (int i = 0; i < 240; i++)
            {
                float px = (11.0f - i * 0.08f) * Tile;
                if (px < 1.5f * Tile) px = 1.5f * Tile;
                PlacePlayer(retreat, px, 12f * Tile);
                retreatShots += CountBulletFire(retreat.Step(InputFrame.CreateEmpty(retreat.Tick)));
            }
            Assert.AreEqual("idle", retreat.ToWorldView().Enemies[0].State, "Out-of-range retreated target must return turret to idle sweep.");
            Assert.LessOrEqual(retreatShots, 1, "Retreating past TurretRange should stop subsequent firing.");

            // 3. Jump overhead: vaulting over turret to behind its fixed base never snaps backward.
            GameWorld jumpOver = CreateArena("traj-jump", 12, 11, -1);
            PlacePlayer(jumpOver, 8.5f * Tile, 12f * Tile);
            AdvanceInitialCooldown(jumpOver);
            bool firedBackward = false;
            for (int i = 0; i < 180; i++)
            {
                // Parabolic arc from x=8.5 over turret(12.5) to x=16.5
                float u = Math.Min(1f, i / 70f);
                float px = (8.5f + 8.0f * u) * Tile;
                float py = (12.0f - 4.0f * (float)Math.Sin(u * Math.PI)) * Tile;
                PlacePlayer(jumpOver, px, py);
                jumpOver.Step(InputFrame.CreateEmpty(jumpOver.Tick));
                WorldView v = jumpOver.ToWorldView();
                for (int b = 0; b < v.Bullets.Count; b++)
                {
                    if (v.Bullets[b].Owner == BulletOwner.Enemy && v.Bullets[b].Vx > 0f)
                    {
                        firedBackward = true;
                    }
                }
            }
            Assert.IsFalse(firedBackward, "Fixed-base sector turret must never snap backward to shoot a player behind it.");
            Assert.AreEqual("idle", jumpOver.ToWorldView().Enemies[0].State, "Once player stays behind base, turret must return to idle sweep.");

            // 4. Repeated cover/edge peeking: alternate behind wall and exposed every 18 ticks.
            GameWorld peek = CreateArena("traj-peek", 12, 11, -1);
            for (int ty = 9; ty <= 11; ty++)
            {
                peek.Level.Grid[ty * peek.Level.Width + 8] = (int)TileType.Solid;
            }
            int peekShots = 0;
            bool wallHitViolation = false;
            for (int i = 0; i < 360; i++)
            {
                bool hidden = (i / 18) % 2 == 0;
                if (hidden)
                {
                    PlacePlayer(peek, 5.5f * Tile, 12f * Tile);
                }
                else
                {
                    PlacePlayer(peek, 10.0f * Tile, 12f * Tile);
                }
                List<GameEvent> ev = peek.Step(InputFrame.CreateEmpty(peek.Tick));
                int fired = CountBulletFire(ev);
                if (fired > 0 && hidden)
                {
                    // Even if committed shot fired during hidden window, verify ray started on turret side (never spawns inside/past wall).
                    WorldView v = peek.ToWorldView();
                    for (int b = 0; b < v.Bullets.Count; b++)
                    {
                        if (v.Bullets[b].Owner == BulletOwner.Enemy && v.Bullets[b].X < 9f * Tile)
                        {
                            wallHitViolation = true;
                        }
                    }
                }
                peekShots += fired;
            }
            Assert.IsFalse(wallHitViolation, "Peek trajectory must never spawn bullets inside or behind cover.");
            Assert.AreEqual(0, peekShots, "Peeking for 18 ticks (< 28-tick lock start) must cleanly abort every charge with zero shots.");
        }
    }
}
