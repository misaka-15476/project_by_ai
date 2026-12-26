using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Enemy_JammerTests
    {
        private const float Tile = GameConstants.TileSize;

        private struct SpawnedBullet
        {
            public float X;
            public float Y;
            public float Vx;
            public float Vy;
            public BulletOwner Owner;
            public float Radius;
            public int Tick;
        }

        private static LevelData BuildOpenArena(int width = 30, int height = 14)
        {
            LevelData level = new LevelData
            {
                Id = "jammer-test-arena",
                Name = "JammerTest",
                Width = width,
                Height = height,
                Spawn = new GridPos(4, height - 3),
                Goal = new GridPos(width - 4, height - 3),
                Grid = new int[width * height],
            };
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool border = x == 0 || x == width - 1 || y == 0 || y >= height - 2;
                    level.Grid[y * width + x] = (int)(border ? TileType.Solid : TileType.Empty);
                }
            }
            return level;
        }

        private static void SetSolid(LevelData level, int tx, int ty)
        {
            level.Grid[ty * level.Width + tx] = (int)TileType.Solid;
        }

        private static EnemyEntity CreateDrone(int tx = 14, int ty = 8, int tier = 0, int facing = -1)
        {
            EnemyDef def = new EnemyDef
            {
                Id = "dojo-drone",
                Kind = EnemyKind.Turret,
                Tx = tx,
                Ty = ty,
                Facing = facing,
                PatrolRange = 2,
            };
            return new EnemyEntity(def, tier);
        }

        private static RectF PlayerAt(float centerX, float centerY)
        {
            return new RectF(
                centerX - GameConstants.PlayerW * 0.5f,
                centerY - GameConstants.PlayerH * 0.5f,
                GameConstants.PlayerW,
                GameConstants.PlayerH);
        }

        private static EnemyUpdateContext MakeContext(
            LevelData level,
            RectF playerRect,
            bool playerAlive,
            List<GameEvent> events,
            List<RayDebug> rays,
            List<SpawnedBullet> bullets,
            int tick)
        {
            return new EnemyUpdateContext
            {
                Level = level,
                ExtraSolids = Array.Empty<SolidRect>(),
                PlayerRect = playerRect,
                PlayerAlive = playerAlive,
                Events = events,
                Rays = rays,
                SpawnBullet = (bx, by, vx, vy, owner, radius) =>
                {
                    bullets.Add(new SpawnedBullet
                    {
                        X = bx,
                        Y = by,
                        Vx = vx,
                        Vy = vy,
                        Owner = owner,
                        Radius = radius,
                        Tick = tick,
                    });
                },
            };
        }

        [Test]
        public void LowTierCharge60FiresBulletAndExposes80Ticks()
        {
            LevelData level = BuildOpenArena();
            EnemyEntity drone = CreateDrone(14, 8, tier: 0);
            Assert.AreEqual(4, drone.MaxHp, "Jammer must preserve original MaxHp = 4.");
            Assert.AreEqual(EnemyKind.Turret, drone.Kind);
            Assert.IsTrue(drone.Drone);

            List<GameEvent> events = new List<GameEvent>();
            List<RayDebug> rays = new List<RayDebug>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            RectF player = PlayerAt(drone.HomeX - 150f, drone.HomeY);
            int lockTick = -1;
            int fireTick = -1;
            int exposeTicks = 0;
            bool enteredExpose = false;
            bool leftExpose = false;

            for (int t = 1; t <= 240; t++)
            {
                int prevEvents = events.Count;
                EnemyUpdateContext ctx = MakeContext(level, player, true, events, rays, bullets, t);
                drone.Update(ctx);

                for (int i = prevEvents; i < events.Count; i++)
                {
                    if (events[i].Type == GameEventType.JamLock && lockTick < 0) lockTick = t;
                    if (events[i].Type == GameEventType.JamFire && fireTick < 0) fireTick = t;
                }

                if (fireTick > 0 && !leftExpose)
                {
                    if (drone.State == EnemyState.Recover)
                    {
                        enteredExpose = true;
                        exposeTicks++;
                    }
                    else if (enteredExpose)
                    {
                        leftExpose = true;
                    }
                }
            }

            Assert.Greater(lockTick, 0, "Expected JamLock event.");
            Assert.AreEqual(lockTick + 59, fireTick, "Charge must take exactly 60 ticks from JamLock tick to JamFire tick.");
            Assert.GreaterOrEqual(bullets.Count, 1, "Expected aimed bullet spawned on JamFire.");
            Assert.AreEqual(BulletOwner.Enemy, bullets[0].Owner);
            Assert.AreEqual(5f, bullets[0].Radius, 0.001f);
            float speed = (float)Math.Sqrt(bullets[0].Vx * bullets[0].Vx + bullets[0].Vy * bullets[0].Vy);
            Assert.AreEqual(190f, speed, 0.5f, "Base Jammer bullet speed must be 190f.");
            Assert.Less(bullets[0].Vx, 0f, "Bullet must aim left toward player.");

            Assert.IsTrue(enteredExpose, "Expected Recover/Expose phase right after JamFire at tier 0.");
            Assert.AreEqual(80, exposeTicks, "Expose recovery must last exactly 80 ticks.");
            Assert.AreEqual(drone.HomeX, drone.GetCenter().X, 0.5f, "Low tier Jammer must stay anchored.");
            Assert.AreEqual(drone.HomeY, drone.GetCenter().Y, 0.5f, "Low tier Jammer must stay anchored vertically.");
        }

        [Test]
        public void HighTierRepositionAndFiringAreMutuallyExclusiveAndLast42Ticks()
        {
            LevelData level = BuildOpenArena();
            EnemyEntity drone = CreateDrone(14, 8, tier: 4);

            List<GameEvent> events = new List<GameEvent>();
            List<RayDebug> rays = new List<RayDebug>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            // Keep player at mid distance (150px) so Jammer charges -> fires -> repositions (42) -> exposes (80).
            RectF player = PlayerAt(drone.HomeX - 150f, drone.HomeY);
            int fireTick = -1;
            int repoTicks = 0;
            int exposeTicks = 0;
            float maxDriftFromHomeX = 0f;
            bool leftRepo = false;
            bool leftExpose = false;

            for (int t = 1; t <= 320; t++)
            {
                int prevEvents = events.Count;
                int prevBullets = bullets.Count;
                float prevX = drone.X;
                float prevY = drone.Y;
                EnemyState prevState = drone.State;

                drone.Update(MakeContext(level, player, true, events, rays, bullets, t));

                bool moved = Math.Abs(drone.X - prevX) > 0.01f || Math.Abs(drone.Y - prevY) > 0.01f;
                bool fired = bullets.Count > prevBullets;
                bool locked = false;
                for (int i = prevEvents; i < events.Count; i++)
                {
                    if (events[i].Type == GameEventType.JamLock) locked = true;
                    if (events[i].Type == GameEventType.JamFire && fireTick < 0) fireTick = t;
                }

                // Mutual exclusivity invariants across every single tick:
                Assert.IsFalse(moved && (fired || locked || prevState == EnemyState.Charge || drone.State == EnemyState.Charge),
                    "Tick " + t + ": Jammer must NEVER move and charge/fire simultaneously.");
                Assert.IsFalse(prevState == EnemyState.Patrol && (fired || locked || drone.Telegraph > 0f),
                    "Tick " + t + ": Reposition state must not charge/lock/fire.");

                if (fireTick > 0 && !leftRepo)
                {
                    if (drone.State == EnemyState.Patrol)
                    {
                        repoTicks++;
                        maxDriftFromHomeX = Math.Max(maxDriftFromHomeX, Math.Abs(drone.GetCenter().X - drone.HomeX));
                    }
                    else if (repoTicks > 0)
                    {
                        leftRepo = true;
                    }
                }
                if (leftRepo && !leftExpose)
                {
                    if (drone.State == EnemyState.Recover) exposeTicks++;
                    else if (exposeTicks > 0) leftExpose = true;
                }
            }

            Assert.Greater(fireTick, 0, "Expected JamFire at tier 4.");
            Assert.AreEqual(42, repoTicks, "High-tier lateral reposition + brake must last 42 ticks.");
            Assert.Greater(maxDriftFromHomeX, 12f, "High-tier reposition must actually shift laterally.");
            Assert.LessOrEqual(maxDriftFromHomeX, 56.5f, "Reposition must stay inside anchor tether.");
            Assert.AreEqual(80, exposeTicks, "High-tier reposition must be followed by 80-tick expose window.");
        }

        [Test]
        public void MidTierRetreatsOnceCannotKiteInfinitelyAndRespectsCeilingAndWalls()
        {
            // Part A: Open arena -> single diagonal retreat on close approach, then cannot kite infinitely.
            LevelData open = BuildOpenArena();
            EnemyEntity drone = CreateDrone(14, 8, tier: 2);
            List<GameEvent> events = new List<GameEvent>();
            List<RayDebug> rays = new List<RayDebug>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            int evadeEntries = 0;
            bool wasEvading = false;
            float maxXDrift = 0f;
            float maxUpDrift = 0f;

            for (int t = 1; t <= 420; t++)
            {
                // Keep player relentlessly pressing 64px to the left of the drone (trying to kite it forever).
                RectF player = PlayerAt(drone.GetCenter().X - 64f, drone.GetCenter().Y);
                drone.Update(MakeContext(open, player, true, events, rays, bullets, t));

                bool isEvading = drone.State == EnemyState.Alert;
                if (isEvading && !wasEvading) evadeEntries++;
                wasEvading = isEvading;

                maxXDrift = Math.Max(maxXDrift, Math.Abs(drone.GetCenter().X - drone.HomeX));
                maxUpDrift = Math.Max(maxUpDrift, drone.HomeY - drone.GetCenter().Y);
            }

            Assert.AreEqual(1, evadeEntries, "Close approach must trigger only ONE diagonal retreat (no infinite kiting).");
            Assert.Greater(maxXDrift, 10f, "Single diagonal retreat must displace horizontally.");
            Assert.Greater(maxUpDrift, 4f, "Single diagonal retreat must displace diagonally upward in open space.");
            Assert.LessOrEqual(maxXDrift, 56.5f, "Horizontal drift must remain tethered to HomeX.");
            Assert.LessOrEqual(maxUpDrift, 16.5f, "Upward drift must remain tightly capped.");

            // Part B: Narrow walled corridor + low ceiling directly above -> clamped cleanly, stays reachable.
            LevelData corridor = BuildOpenArena();
            SetSolid(corridor, 14, 7); // Ceiling right above drone (14,8)
            SetSolid(corridor, 15, 8); // Wall right behind drone (14,8)
            EnemyEntity boxed = CreateDrone(14, 8, tier: 2);
            List<GameEvent> evB = new List<GameEvent>();
            List<RayDebug> rayB = new List<RayDebug>();
            List<SpawnedBullet> bulB = new List<SpawnedBullet>();

            for (int t = 1; t <= 180; t++)
            {
                RectF player = PlayerAt(boxed.HomeX - 48f, boxed.HomeY);
                boxed.Update(MakeContext(corridor, player, true, evB, rayB, bulB, t));
                Assert.IsFalse(
                    Physics2D.OverlapsAnySolid(corridor, Array.Empty<SolidRect>(), boxed.X, boxed.Y, boxed.W, boxed.H),
                    "Drone must never clip into ceiling or wall in narrow corridor.");
            }
            Assert.LessOrEqual(Math.Abs(boxed.GetCenter().X - boxed.HomeX), 8f, "Wall-backed drone must remain reachable.");
            Assert.GreaterOrEqual(boxed.Y, 8 * Tile - 0.1f, "Low ceiling must prevent upward clipping.");
        }

        [Test]
        public void DeathAndPoiseBreakImmediatelyStopJammingAndClearTelegraph()
        {
            LevelData level = BuildOpenArena();
            EnemyEntity drone = CreateDrone(14, 8, tier: 3);
            List<GameEvent> events = new List<GameEvent>();
            List<RayDebug> rays = new List<RayDebug>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();
            RectF player = PlayerAt(drone.HomeX - 150f, drone.HomeY);

            // Advance until mid-charge (Telegraph > 0).
            for (int t = 1; t <= 80 && drone.State != EnemyState.Charge; t++)
            {
                drone.Update(MakeContext(level, player, true, events, rays, bullets, t));
            }
            Assert.AreEqual(EnemyState.Charge, drone.State);
            drone.Update(MakeContext(level, player, true, events, rays, bullets, 81));
            Assert.Greater(drone.Telegraph, 0f);

            // Poise break interrupts charge cleanly.
            drone.BreakPoise();
            Assert.IsTrue(drone.Stunned);
            Assert.AreEqual(0f, drone.Telegraph, 0.0001f);

            // Advance until stun ends, ensure no JamFire fired during stun.
            int firesBefore = events.FindAll(e => e.Type == GameEventType.JamFire).Count;
            for (int t = 82; t <= 160; t++)
            {
                drone.Update(MakeContext(level, player, true, events, rays, bullets, t));
            }
            Assert.AreEqual(firesBefore, events.FindAll(e => e.Type == GameEventType.JamFire).Count,
                "Stunned Jammer must not emit JamFire.");

            // Kill Jammer mid-cycle -> Telegraph cleared, zero further JamLock/JamFire/bullets.
            EnemyDamageResult kill = drone.Damage(10, events, drone.HomeX - 20f, isParriedBullet: true);
            Assert.IsTrue(kill.Killed);
            Assert.IsFalse(drone.Alive);
            Assert.AreEqual(EnemyState.Dead, drone.State);
            Assert.AreEqual(0f, drone.Telegraph, 0.0001f);

            int eventsAfterKill = events.Count;
            int bulletsAfterKill = bullets.Count;
            for (int t = 161; t <= 320; t++)
            {
                drone.Update(MakeContext(level, player, true, events, rays, bullets, t));
                Assert.AreEqual(EnemyState.Dead, drone.State);
                Assert.AreEqual(0f, drone.Telegraph, 0.0001f);
            }
            Assert.AreEqual(eventsAfterKill, events.Count, "Dead Jammer must emit zero events.");
            Assert.AreEqual(bulletsAfterKill, bullets.Count, "Dead Jammer must spawn zero bullets.");
        }

        [Test]
        public void FourTrajectoriesTerminateCleanlyWithoutInfiniteLoopsOrDrift()
        {
            LevelData level = BuildOpenArena();

            // 1. Stationary player
            {
                EnemyEntity drone = CreateDrone(14, 8, tier: 3);
                List<GameEvent> ev = new List<GameEvent>();
                List<RayDebug> rays = new List<RayDebug>();
                List<SpawnedBullet> bul = new List<SpawnedBullet>();
                RectF player = PlayerAt(drone.HomeX - 160f, drone.HomeY);
                for (int t = 1; t <= 600; t++)
                {
                    drone.Update(MakeContext(level, player, true, ev, rays, bul, t));
                    Assert.LessOrEqual(Math.Abs(drone.GetCenter().X - drone.HomeX), 56.5f);
                }
                Assert.GreaterOrEqual(ev.FindAll(e => e.Type == GameEventType.JamFire).Count, 2);
            }

            // 2. Continuous retreat past detection range
            {
                EnemyEntity drone = CreateDrone(14, 8, tier: 3);
                List<GameEvent> ev = new List<GameEvent>();
                List<RayDebug> rays = new List<RayDebug>();
                List<SpawnedBullet> bul = new List<SpawnedBullet>();
                for (int t = 1; t <= 600; t++)
                {
                    float px = drone.HomeX - 140f - t * 1.2f;
                    drone.Update(MakeContext(level, PlayerAt(px, drone.HomeY), true, ev, rays, bul, t));
                }
                Assert.AreEqual(EnemyState.Idle, drone.State, "Jammer must return to Idle when player retreats out of range.");
                Assert.AreEqual(drone.HomeX, drone.GetCenter().X, 1.0f, "Jammer must cruise back near anchor.");
            }

            // 3. Jump overhead (aim locks at tick 46 so jumping behind dodges the shot)
            {
                EnemyEntity drone = CreateDrone(14, 8, tier: 0);
                List<GameEvent> ev = new List<GameEvent>();
                List<RayDebug> rays = new List<RayDebug>();
                List<SpawnedBullet> bul = new List<SpawnedBullet>();
                int lockTick = -1;
                for (int t = 1; t <= 200; t++)
                {
                    // Start left of drone; jump to the RIGHT side after aim lock tick (tick >= lockTick + 48).
                    bool crossed = lockTick > 0 && t >= lockTick + 48;
                    float px = crossed ? drone.HomeX + 120f : drone.HomeX - 120f;
                    float py = crossed ? drone.HomeY - 60f : drone.HomeY;
                    int prev = ev.Count;
                    drone.Update(MakeContext(level, PlayerAt(px, py), true, ev, rays, bul, t));
                    for (int i = prev; i < ev.Count; i++)
                    {
                        if (ev[i].Type == GameEventType.JamLock && lockTick < 0) lockTick = t;
                    }
                }
                Assert.GreaterOrEqual(bul.Count, 1);
                Assert.Less(bul[0].Vx, 0f, "Aim locked before overhead cross must still fire left (dodgeable).");
            }

            // 4. Repeated boundary crossing (250px <-> 280px) & edge hugging near 96px
            {
                EnemyEntity drone = CreateDrone(14, 8, tier: 3);
                List<GameEvent> ev = new List<GameEvent>();
                List<RayDebug> rays = new List<RayDebug>();
                List<SpawnedBullet> bul = new List<SpawnedBullet>();
                for (int t = 1; t <= 600; t++)
                {
                    float offset = (t % 20 < 10) ? 248f : 282f;
                    drone.Update(MakeContext(level, PlayerAt(drone.HomeX - offset, drone.HomeY), true, ev, rays, bul, t));
                    Assert.LessOrEqual(Math.Abs(drone.GetCenter().X - drone.HomeX), 56.5f);
                }
                int locks = ev.FindAll(e => e.Type == GameEventType.JamLock).Count;
                Assert.GreaterOrEqual(locks, 1);
                Assert.LessOrEqual(locks, 5, "Boundary crossing must not spam JamLock faster than full cycle.");
            }
        }

        [Test]
        public void TierProgressionDistinguishesLowMidHigh()
        {
            LevelData level = BuildOpenArena();

            // Tier 0: never evades, never repositions laterally after firing.
            EnemyEntity low = CreateDrone(14, 8, tier: 0);
            // Tier 2: evades once when close, no post-fire reposition (Patrol).
            EnemyEntity mid = CreateDrone(14, 8, tier: 2);
            // Tier 4: evades when close AND performs post-fire lateral reposition (Patrol).
            EnemyEntity high = CreateDrone(14, 8, tier: 4);

            bool lowSawEvade = false, lowSawRepo = false;
            bool midSawEvade = false, midSawRepo = false;
            bool highSawEvade = false, highSawRepo = false;

            List<GameEvent> ev = new List<GameEvent>();
            List<RayDebug> rays = new List<RayDebug>();
            List<SpawnedBullet> bul = new List<SpawnedBullet>();

            for (int t = 1; t <= 320; t++)
            {
                low.Update(MakeContext(level, PlayerAt(low.HomeX - 70f, low.HomeY), true, ev, rays, bul, t));
                if (low.State == EnemyState.Alert) lowSawEvade = true;
                if (low.State == EnemyState.Patrol) lowSawRepo = true;

                mid.Update(MakeContext(level, PlayerAt(mid.HomeX - 70f, mid.HomeY), true, ev, rays, bul, t));
                if (mid.State == EnemyState.Alert) midSawEvade = true;
                if (mid.State == EnemyState.Patrol) midSawRepo = true;

                high.Update(MakeContext(level, PlayerAt(high.HomeX - 70f, high.HomeY), true, ev, rays, bul, t));
                if (high.State == EnemyState.Alert) highSawEvade = true;
                if (high.State == EnemyState.Patrol) highSawRepo = true;
            }

            Assert.IsFalse(lowSawEvade, "Tier 0 teaches a single threat: no evade.");
            Assert.IsFalse(lowSawRepo, "Tier 0 must not laterally reposition.");
            Assert.IsTrue(midSawEvade, "Tier 2 must introduce single close-range evade.");
            Assert.IsFalse(midSawRepo, "Tier 2 must not use high-tier lateral reposition.");
            Assert.IsTrue(highSawEvade, "Tier 4 must support close-range evade.");
            Assert.IsTrue(highSawRepo, "Tier 4 must perform post-fire lateral reposition + brake.");
        }

        [Test]
        public void CoTestRoomsShardsAndSkylineKeepJammerValidAndBounded()
        {
            string[] rooms = { "shards", "skyline" };
            for (int r = 0; r < rooms.Length; r++)
            {
                LevelData level = MapLibrary.Build(rooms[r]);
                Assert.IsTrue(LevelValidator.ValidateLevel(level).Ok, rooms[r] + " validation failed.");
                GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
                WorldView start = engine.GetWorldView();
                EnemyView drone = null;
                for (int i = 0; i < start.Enemies.Count; i++)
                {
                    if (start.Enemies[i].Id == "dojo-drone") drone = start.Enemies[i];
                }
                Assert.NotNull(drone, rooms[r] + " must contain dojo-drone.");
                Assert.AreEqual(4, drone.MaxHp);
                Assert.AreEqual(EnemyKind.Turret, drone.Kind);

                // Step idle frames and confirm determinism + bounded drift.
                for (int t = 0; t < 180; t++)
                {
                    engine.Tick(GameConstants.FixedDt, _ => InputFrame.CreateEmpty(t));
                }
                WorldView end = engine.GetWorldView();
                EnemyView endDrone = null;
                for (int i = 0; i < end.Enemies.Count; i++)
                {
                    if (end.Enemies[i].Id == "dojo-drone") endDrone = end.Enemies[i];
                }
                Assert.NotNull(endDrone);
                Assert.IsTrue(endDrone.Alive);
                Assert.LessOrEqual(Math.Abs(endDrone.X - drone.X), 56.5f);
                Assert.LessOrEqual(Math.Abs(endDrone.Y - drone.Y), 16.5f);
            }
        }

        private static EnemyEntity FindEntity(GameWorld world, string id)
        {
            for (int i = 0; i < world.Enemies.Count; i++)
            {
                if (world.Enemies[i].Id == id) return world.Enemies[i];
            }
            return null;
        }

        private static float DistPx(float ax, float ay, float bx, float by)
        {
            float dx = ax - bx;
            float dy = ay - by;
            return (float)Math.Sqrt((double)dx * dx + (double)dy * dy);
        }

        private static void AssertOutsideJamAtAllTetherCorners(
            float homeX,
            float homeY,
            float anchorTileX,
            float anchorTileY,
            string label)
        {
            float ax = anchorTileX * Tile;
            float ay = anchorTileY * Tile;
            float[] dxs = { -24f, 0f, 24f };
            float[] dys = { -12f, 0f, 8f };
            for (int i = 0; i < dxs.Length; i++)
            {
                for (int j = 0; j < dys.Length; j++)
                {
                    float cx = homeX + dxs[i];
                    float cy = homeY + dys[j];
                    Assert.IsFalse(
                        GameWorld.InsideJammer(ax - cx, ay - cy),
                        string.Format(
                            "{0} must stay outside JamRadius ({1:F0}px) at tether corner ({2:+0;-0;0},{3:+0;-0;0}); dist={4:F1}px.",
                            label, GameWorld.JamRadius, dxs[i], dys[j], DistPx(ax, ay, cx, cy)));
                }
            }
        }

        [Test]
        public void R2_TetherKeepsAllFiveRoomsSafePerchesOutsideJamRadius()
        {
            string[] rooms = { "mirror", "shards", "skyline", "stage-5", "stairs" };
            for (int r = 0; r < rooms.Length; r++)
            {
                string id = rooms[r];
                LevelData level = MapLibrary.Build(id);
                Assert.IsTrue(level.Chapter, id + " must run in Chapter mode.");
                int tier = ChapterRun.Zone(id);
                Assert.GreaterOrEqual(tier, 3, id + " must test high-tier Jammer behavior.");

                GameWorld world = new GameWorld(level, GameConstants.DefaultSeed);
                EnemyEntity drone = FindEntity(world, "dojo-drone");
                Assert.NotNull(drone, id + " must contain dojo-drone.");

                // Worst-case tether corners must never push JamRadius onto room safe perches.
                if (id == "skyline")
                {
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 54.5f, 11.5f, "skyline safe54");
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 53.5f, 7.5f, "skyline PreRing R08");
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 58.5f, 3.5f, "skyline HighOverpass R04");
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 63.5f, 6.5f, "skyline EastPier R07");
                    Assert.Greater(Math.Abs(68.3f * Tile - (drone.HomeX + 24f)), 260f,
                        "skyline EastPier jump edge (68.3) must remain outside detect range at max +24px tether.");
                }
                else if (id == "mirror")
                {
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 72.5f, 11.5f, "mirror rest72");
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 73.2f, 6.5f, "mirror Copper doorway");
                }
                else if (id == "shards")
                {
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 72.5f, 11.5f, "shards rest72");
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 63.5f, 9.5f, "shards R10 launch edge");
                }
                else if (id == "stage-5")
                {
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 74.5f, 7.5f, "stage-5 R08 preview balcony");
                }
                else if (id == "stairs")
                {
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 82.0f, 6.5f, "stairs BelfryCover");
                }

                // Drive actual high-tier AI inside the real room for 480 ticks (mid + close pressure).
                List<GameEvent> ev = new List<GameEvent>();
                List<RayDebug> rays = new List<RayDebug>();
                List<SpawnedBullet> bul = new List<SpawnedBullet>();
                for (int t = 1; t <= 480; t++)
                {
                    float offset = (t <= 240) ? -140f : -56f;
                    RectF player = PlayerAt(drone.HomeX + offset, drone.HomeY);
                    int prevEv = ev.Count;
                    int prevBul = bul.Count;
                    float prevX = drone.X;
                    float prevY = drone.Y;
                    EnemyState prevState = drone.State;

                    drone.Update(MakeContext(level, player, true, ev, rays, bul, t));

                    bool moved = Math.Abs(drone.X - prevX) > 0.01f || Math.Abs(drone.Y - prevY) > 0.01f;
                    bool fired = bul.Count > prevBul;
                    bool locked = false;
                    for (int i = prevEv; i < ev.Count; i++)
                    {
                        if (ev[i].Type == GameEventType.JamLock) locked = true;
                    }

                    Assert.IsFalse(moved && (fired || locked || prevState == EnemyState.Charge || drone.State == EnemyState.Charge),
                        id + " tick " + t + ": Jammer must not move and charge/fire simultaneously.");
                    Assert.IsFalse(
                        Physics2D.OverlapsAnySolid(level, Array.Empty<SolidRect>(), drone.X, drone.Y, drone.W, drone.H),
                        id + " tick " + t + ": Jammer must never clip into solid tiles.");

                    Vec2 c = drone.GetCenter();
                    Assert.LessOrEqual(Math.Abs(c.X - drone.HomeX), 24.5f, id + " horizontal tether exceeded.");
                    Assert.LessOrEqual(drone.HomeY - c.Y, 12.5f, id + " upward tether exceeded.");
                    Assert.LessOrEqual(c.Y - drone.HomeY, 12.5f, id + " downward tether exceeded.");
                }
            }
        }

        [Test]
        public void R2_Stage5AndMirrorPreRecordEchoOutsideJamAndPersistAcrossZone()
        {
            string[] rooms = { "stage-5", "mirror" };
            for (int r = 0; r < rooms.Length; r++)
            {
                string id = rooms[r];
                LevelData level = MapLibrary.Build(id);
                Assert.AreEqual(3, ChapterRun.Zone(id));
                GameWorld world = new GameWorld(level, GameConstants.DefaultSeed);
                EnemyEntity drone = FindEntity(world, "dojo-drone");
                Assert.NotNull(drone);
                Assert.AreEqual(4, drone.MaxHp);

                // Gate/plate triggers must remain completely outside worst-case jam circle.
                for (int i = 0; i < level.Plates.Count; i++)
                {
                    PlateDef plate = level.Plates[i];
                    float px = plate.Tx + plate.WidthTiles * 0.5f;
                    float py = plate.Ty + 0.5f;
                    AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, px, py, id + " plate " + plate.Id);
                }

                // Step 1: Place player outside JamRadius, record and spawn an active Echo.
                world.Player.MaxHp = 99;
                world.Player.Hp = 99;
                float safeTileX = (id == "stage-5") ? 74.5f : 72.5f;
                float safeFootRow = (id == "stage-5") ? 8f : 12f;
                world.Player.X = safeTileX * Tile - world.Player.W * 0.5f;
                world.Player.Y = safeFootRow * Tile - world.Player.H;
                world.Player.Vx = 0f;
                world.Player.Vy = 0f;

                InputFrame recStart = InputFrame.CreateEmpty(world.Tick);
                recStart.EchoPressed = true;
                world.Step(recStart);
                Assert.AreEqual(EchoState.Recording, world.Echo.State, id + ": recording must succeed outside jam circle.");

                for (int t = 0; t < 10; t++)
                {
                    world.Step(InputFrame.CreateEmpty(world.Tick));
                }
                InputFrame recStop = InputFrame.CreateEmpty(world.Tick);
                recStop.EchoPressed = true;
                world.Step(recStop);
                Assert.AreEqual(EchoState.Active, world.Echo.State, id + ": pre-recorded echo must become Active.");

                // Step 2: Cross into JamRadius beneath dojo-drone; verify JamFire jams player but preserves Active echo.
                float insideTileX = (id == "stage-5") ? 69.5f : 68.5f;
                float insideFootRow = (id == "stage-5") ? 9f : 12f;
                world.Player.X = insideTileX * Tile - world.Player.W * 0.5f;
                world.Player.Y = insideFootRow * Tile - world.Player.H;
                world.Player.Vx = 0f;
                world.Player.Vy = 0f;

                bool sawJamFire = false;
                bool sawJammedWhileEchoActive = false;
                bool blockedNewEcho = false;

                for (int t = 0; t < 360; t++)
                {
                    InputFrame f = InputFrame.CreateEmpty(world.Tick);
                    if (world.Player.JamTicks > 0 && world.Echo.State == EchoState.Active && !sawJammedWhileEchoActive)
                    {
                        sawJammedWhileEchoActive = true;
                        f.EchoPressed = true;
                        world.Step(f);
                        blockedNewEcho = world.Echo.State == EchoState.Active;
                        break;
                    }
                    // Keep player centered inside jam circle against bullet knockback.
                    world.Player.X = insideTileX * Tile - world.Player.W * 0.5f;
                    world.Player.Vx = 0f;
                    List<GameEvent> ev = world.Step(f);
                    for (int e = 0; e < ev.Count; e++)
                    {
                        if (ev[e].Type == GameEventType.JamFire) sawJamFire = true;
                    }
                }

                Assert.IsTrue(sawJamFire, id + ": expected tier-3 JamFire while player stands in zone.");
                Assert.IsTrue(sawJammedWhileEchoActive, id + ": expected JamTicks > 0 while pre-recorded echo persists.");
                Assert.IsTrue(blockedNewEcho, id + ": pressing Echo while jammed must not kill or overwrite Active echo.");

                // Step 3: Killing dojo-drone immediately stops Telegraph & future JamLock/JamFire.
                List<GameEvent> killEv = new List<GameEvent>();
                EnemyDamageResult killed = drone.Damage(10, killEv, drone.HomeX - 16f, isParriedBullet: true);
                Assert.IsTrue(killed.Killed);
                Assert.IsFalse(drone.Alive);
                Assert.AreEqual(EnemyState.Dead, drone.State);
                Assert.AreEqual(0f, drone.Telegraph, 0.0001f);

                for (int t = 0; t < 200; t++)
                {
                    List<GameEvent> ev = world.Step(InputFrame.CreateEmpty(world.Tick));
                    for (int e = 0; e < ev.Count; e++)
                    {
                        Assert.AreNotEqual(GameEventType.JamLock, ev[e].Type, id + ": dead drone must not emit JamLock.");
                        Assert.AreNotEqual(GameEventType.JamFire, ev[e].Type, id + ": dead drone must not emit JamFire.");
                    }
                }
            }
        }

        [Test]
        public void R2_SkylineHighTierTwoEchoBouncesRemainFeasible()
        {
            LevelData level = MapLibrary.Build("skyline");
            Assert.IsTrue(level.Chapter);
            Assert.AreEqual(3, ChapterRun.Zone("skyline"));
            Assert.IsFalse(ChapterRun.TrialReady(3, 1, 0, 1));
            Assert.IsTrue(ChapterRun.TrialReady(3, 2, 0, 1));

            GameWorld world = new GameWorld(level, GameConstants.DefaultSeed);
            EnemyEntity drone = FindEntity(world, "dojo-drone");
            Assert.NotNull(drone);

            // Launch beams and high overpass stay strictly outside JamRadius during full tier-3 combat cycles.
            AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 53.0f, 7.5f, "skyline launch beam R08");
            AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 58.5f, 3.5f, "skyline high overpass R04");
            AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 63.5f, 6.5f, "skyline east pier R07");

            // Stand on PreRing R08(53.0, 7.5) for 2 full cycles; must never receive JamTicks.
            world.Player.MaxHp = 99;
            world.Player.Hp = 99;
            int exposeTicksObserved = 0;
            bool sawReposition = false;
            for (int t = 0; t < 420; t++)
            {
                world.Player.X = 53.0f * Tile - world.Player.W * 0.5f;
                world.Player.Y = 8f * Tile - world.Player.H;
                world.Player.Vx = 0f;
                world.Player.Vy = 0f;
                world.Step(InputFrame.CreateEmpty(world.Tick));
                Assert.AreEqual(0, world.Player.JamTicks, "skyline pre-record beam R08(53.0,7.5) must never be jammed.");
                if (drone.State == EnemyState.Recover) exposeTicksObserved++;
                if (drone.State == EnemyState.Patrol) sawReposition = true;
            }
            Assert.IsTrue(sawReposition, "skyline tier-3 drone must execute post-fire reposition.");
            Assert.GreaterOrEqual(exposeTicksObserved, 80, "skyline tier-3 drone must leave >= 80-tick expose recovery window.");
        }

        [Test]
        public void R2_ShardsHighTierKillOrdersBothLeaveDroneReachableAndClearJam()
        {
            // Order A: Kill dojo-drone first while outrider remains alive.
            {
                LevelData level = MapLibrary.Build("shards");
                Assert.AreEqual(3, ChapterRun.Zone("shards"));
                GameWorld world = new GameWorld(level, GameConstants.DefaultSeed);
                EnemyEntity drone = FindEntity(world, "dojo-drone");
                EnemyEntity outrider = FindEntity(world, "outrider");
                Assert.NotNull(drone);
                Assert.NotNull(outrider);

                List<GameEvent> ev = new List<GameEvent>();
                List<RayDebug> rays = new List<RayDebug>();
                List<SpawnedBullet> bul = new List<SpawnedBullet>();
                for (int t = 1; t <= 240; t++)
                {
                    RectF player = PlayerAt(drone.HomeX - 48f, drone.HomeY);
                    drone.Update(MakeContext(level, player, true, ev, rays, bul, t));
                    float cxTiles = drone.GetCenter().X / Tile;
                    Assert.That(cxTiles, Is.InRange(65.5f, 70.5f), "shards drone must stay over R09(65..70) melee deck.");
                    Assert.IsFalse(Physics2D.OverlapsAnySolid(level, Array.Empty<SolidRect>(), drone.X, drone.Y, drone.W, drone.H));
                }

                EnemyDamageResult kill = drone.Damage(10, ev, drone.HomeX - 16f, isParriedBullet: true);
                Assert.IsTrue(kill.Killed);
                Assert.IsFalse(drone.Alive);
                Assert.AreEqual(0f, drone.Telegraph, 0.0001f);
                Assert.IsTrue(outrider.Alive, "Order A must leave outrider alive when drone falls first.");
            }

            // Order B: Kill outrider first, then verify tier-3 drone remains reachable, bounded, and staggerable.
            {
                LevelData level = MapLibrary.Build("shards");
                GameWorld world = new GameWorld(level, GameConstants.DefaultSeed);
                EnemyEntity drone = FindEntity(world, "dojo-drone");
                EnemyEntity outrider = FindEntity(world, "outrider");
                Assert.NotNull(drone);
                Assert.NotNull(outrider);

                List<GameEvent> ev = new List<GameEvent>();
                outrider.Damage(10, ev, outrider.HomeX - 16f, isParriedBullet: true);
                Assert.IsFalse(outrider.Alive);
                Assert.IsTrue(drone.Alive, "Order B must keep drone alive after outrider falls.");

                List<RayDebug> rays = new List<RayDebug>();
                List<SpawnedBullet> bul = new List<SpawnedBullet>();
                int evades = 0;
                bool wasEvading = false;
                for (int t = 1; t <= 240; t++)
                {
                    RectF player = PlayerAt(drone.GetCenter().X - 52f, drone.GetCenter().Y);
                    drone.Update(MakeContext(level, player, true, ev, rays, bul, t));
                    if (drone.State == EnemyState.Alert && !wasEvading) evades++;
                    wasEvading = drone.State == EnemyState.Alert;
                    Assert.LessOrEqual(Math.Abs(drone.GetCenter().X - drone.HomeX), 24.5f);
                    Assert.IsFalse(Physics2D.OverlapsAnySolid(level, Array.Empty<SolidRect>(), drone.X, drone.Y, drone.W, drone.H));
                }
                Assert.LessOrEqual(evades, 1, "Order B: drone must not infinitely retreat when approached.");

                drone.BreakPoise();
                Assert.IsTrue(drone.Stunned);
                Assert.AreEqual(0f, drone.Telegraph, 0.0001f);
                Assert.IsTrue(drone.Damage(10, ev, drone.HomeX - 16f, isParriedBullet: true).Killed);
            }
        }

        [Test]
        public void R2_StairsTier4ReachabilityAndHammerJammerLayerSwitchWindow()
        {
            LevelData level = MapLibrary.Build("stairs");
            Assert.AreEqual(4, ChapterRun.Zone("stairs"));
            GameWorld world = new GameWorld(level, GameConstants.DefaultSeed);
            EnemyEntity drone = FindEntity(world, "dojo-drone");
            EnemyEntity hammer = FindEntity(world, "dojo-hammer");
            Assert.NotNull(drone);
            Assert.NotNull(hammer);

            // Solid R09(74..80) slab blocks simultaneous line of sight between drone and lower hammer/rest72 corridor.
            Assert.IsTrue(
                Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), drone.HomeX, drone.HomeY, 72.5f * Tile, 11.5f * Tile).Hit,
                "Solid R09 slab must isolate rest72 from dojo-drone.");
            Assert.IsTrue(
                Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(), drone.HomeX, drone.HomeY, hammer.HomeX, hammer.HomeY).Hit,
                "Solid R09 slab must isolate dojo-hammer from dojo-drone for safe layer switching.");
            AssertOutsideJamAtAllTetherCorners(drone.HomeX, drone.HomeY, 82.0f, 6.5f, "stairs BelfryCover");

            // Tier-4 drone on R09 stays melee-reachable, alternates 42-tick reposition + 80-tick expose, no overlap.
            List<GameEvent> ev = new List<GameEvent>();
            List<RayDebug> rays = new List<RayDebug>();
            List<SpawnedBullet> bul = new List<SpawnedBullet>();
            int repoCount = 0;
            int exposeTicks = 0;
            bool inRepo = false;
            int evades = 0;
            bool wasEvading = false;

            for (int t = 1; t <= 480; t++)
            {
                RectF player = PlayerAt(drone.HomeX - 110f, drone.HomeY);
                if (t > 240) player = PlayerAt(drone.GetCenter().X - 50f, drone.GetCenter().Y);

                int prevEv = ev.Count;
                int prevBul = bul.Count;
                float prevX = drone.X;
                float prevY = drone.Y;
                EnemyState prevState = drone.State;

                drone.Update(MakeContext(level, player, true, ev, rays, bul, t));

                bool moved = Math.Abs(drone.X - prevX) > 0.01f || Math.Abs(drone.Y - prevY) > 0.01f;
                bool fired = bul.Count > prevBul;
                bool locked = false;
                for (int i = prevEv; i < ev.Count; i++)
                {
                    if (ev[i].Type == GameEventType.JamLock) locked = true;
                }
                Assert.IsFalse(moved && (fired || locked || prevState == EnemyState.Charge || drone.State == EnemyState.Charge));
                Assert.IsFalse(Physics2D.OverlapsAnySolid(level, Array.Empty<SolidRect>(), drone.X, drone.Y, drone.W, drone.H));

                if (drone.State == EnemyState.Patrol && !inRepo) repoCount++;
                inRepo = drone.State == EnemyState.Patrol;
                if (drone.State == EnemyState.Recover) exposeTicks++;
                if (drone.State == EnemyState.Alert && !wasEvading) evades++;
                wasEvading = drone.State == EnemyState.Alert;

                float cxTiles = drone.GetCenter().X / Tile;
                Assert.That(cxTiles, Is.InRange(75.5f, 77.5f), "stairs tier-4 drone must remain centered on R09 melee deck.");
                Assert.LessOrEqual(Math.Abs(drone.GetCenter().Y - drone.HomeY), 12.5f,
                    "stairs tier-4 drone vertical drift must remain reachable by R09 melee swings.");
            }
            Assert.GreaterOrEqual(repoCount, 1, "Expected tier-4 reposition on stairs R09.");
            Assert.GreaterOrEqual(exposeTicks, 80, "Expected full 80-tick expose window on stairs R09.");
            Assert.LessOrEqual(evades, 1, "No infinite retreat under close melee pressure.");
        }

        [Test]
        public void R2_HighTierEvadeAndRepositionNeverOverlapOrClipOrInfiniteRetreat()
        {
            int[] tiers = { 2, 3, 4 };
            for (int k = 0; k < tiers.Length; k++)
            {
                int tier = tiers[k];
                LevelData boxed = BuildOpenArena();
                SetSolid(boxed, 14, 7); // Ceiling right above drone
                SetSolid(boxed, 12, 8); // Left wall leaving open melee approach lane in tile 13
                SetSolid(boxed, 15, 8); // Right wall directly behind drone

                EnemyEntity drone = CreateDrone(14, 8, tier);
                List<GameEvent> ev = new List<GameEvent>();
                List<RayDebug> rays = new List<RayDebug>();
                List<SpawnedBullet> bul = new List<SpawnedBullet>();

                int evadesInWindow = 0;
                bool wasEvading = false;
                bool hitBreakMidAction = false;

                for (int t = 1; t <= 480; t++)
                {
                    // Stay inside empty tile 13 with clear LOS and < 80px distance.
                    RectF player = PlayerAt(drone.HomeX - 40f, drone.HomeY);
                    int prevEv = ev.Count;
                    int prevBul = bul.Count;
                    float prevX = drone.X;
                    float prevY = drone.Y;
                    EnemyState prevState = drone.State;

                    drone.Update(MakeContext(boxed, player, true, ev, rays, bul, t));

                    bool moved = Math.Abs(drone.X - prevX) > 0.01f || Math.Abs(drone.Y - prevY) > 0.01f;
                    bool fired = bul.Count > prevBul;
                    bool locked = false;
                    for (int i = prevEv; i < ev.Count; i++)
                    {
                        if (ev[i].Type == GameEventType.JamLock) locked = true;
                    }
                    Assert.IsFalse(moved && (fired || locked || prevState == EnemyState.Charge || drone.State == EnemyState.Charge));
                    Assert.IsFalse(Physics2D.OverlapsAnySolid(boxed, Array.Empty<SolidRect>(), drone.X, drone.Y, drone.W, drone.H));
                    Assert.LessOrEqual(Math.Abs(drone.GetCenter().X - drone.HomeX), 24.5f);
                    Assert.LessOrEqual(drone.HomeY - drone.GetCenter().Y, 12.5f);
                    Assert.LessOrEqual(drone.GetCenter().Y - drone.HomeY, 12.5f);

                    if (t <= 240 && drone.State == EnemyState.Alert && !wasEvading) evadesInWindow++;
                    wasEvading = drone.State == EnemyState.Alert;

                    if (!hitBreakMidAction && t >= 260 && (drone.State == EnemyState.Charge || drone.State == EnemyState.Patrol))
                    {
                        hitBreakMidAction = true;
                        drone.BreakPoise();
                        Assert.IsTrue(drone.Stunned);
                        Assert.AreEqual(0f, drone.Telegraph, 0.0001f);
                    }
                }
                Assert.LessOrEqual(evadesInWindow, 1, "Tier " + tier + " must not evade more than once in 240 ticks under constant pressure.");
            }
        }
    }
}
