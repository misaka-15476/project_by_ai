using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Enemy_ZhouTests
    {
        private const float Tile = GameConstants.TileSize;

        private struct SpawnedBullet
        {
            public int Tick;
            public float X;
            public float Y;
            public float Vx;
            public float Vy;
            public BulletOwner Owner;
            public float Radius;
        }

        private static EnemyEntity CreateKnight(int tx = 25, int ty = 13, int facing = -1, int patrolRange = 10)
        {
            return new EnemyEntity(new EnemyDef
            {
                Id = "knight",
                Kind = EnemyKind.Stalker,
                Tx = tx,
                Ty = ty,
                Facing = facing,
                PatrolRange = patrolRange,
            });
        }

        private static EnemyUpdateContext MakeContext(
            LevelData level,
            RectF playerRect,
            bool playerAlive,
            List<GameEvent> events,
            List<SpawnedBullet> bullets,
            int currentTick)
        {
            return new EnemyUpdateContext
            {
                Level = level,
                ExtraSolids = Array.Empty<SolidRect>(),
                PlayerRect = playerRect,
                PlayerAlive = playerAlive,
                Events = events,
                Rays = new List<RayDebug>(),
                SpawnBullet = (x, y, vx, vy, owner, radius) =>
                {
                    if (bullets != null)
                    {
                        bullets.Add(new SpawnedBullet
                        {
                            Tick = currentTick,
                            X = x,
                            Y = y,
                            Vx = vx,
                            Vy = vy,
                            Owner = owner,
                            Radius = radius,
                        });
                    }
                },
            };
        }

        [Test]
        public void PoiseBreakInterruptsChargeAndPreventsGhostAttack()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();

            // Player inside slam range to trigger windup
            RectF player = new RectF(zhou.X - 90f, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);

            int chargeTick = -1;
            for (int t = 0; t < 100; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                if (zhou.State == EnemyState.Charge)
                {
                    chargeTick = t;
                    break;
                }
            }
            Assert.GreaterOrEqual(chargeTick, 0, "Zhou must enter Charge state when player is in range.");

            // Advance partway through the 78-tick windup
            for (int t = chargeTick + 1; t < chargeTick + 30; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
            }
            Assert.Greater(zhou.Telegraph, 0.3f);

            // Break poise mid-charge
            zhou.BreakPoise();
            Assert.IsTrue(zhou.Stunned);
            Assert.AreEqual(EnemyState.Stunned, zhou.State);
            Assert.AreEqual(0f, zhou.Telegraph);

            // Update through the entire 96-tick stun window
            for (int t = 0; t < 96; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, 200 + t));
            }
            Assert.IsEmpty(events.FindAll(e => e.Type == GameEventType.HammerSlam),
                "Poise break must cancel the interrupted slam.");
            Assert.IsEmpty(bullets, "Interrupted slam must not spawn shockwaves.");
            Assert.IsFalse(zhou.Stunned, "Stun must recover after 96 ticks.");
            Assert.AreEqual(EnemyState.Idle, zhou.State);
        }

        [Test]
        public void VerticalSlam78SpawnsBidirectionalFastWaves()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(zhou.X - 100f, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);

            int warnTick = -1;
            int slamTick = -1;
            for (int t = 0; t < 180; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                if (warnTick < 0 && events.Exists(e => e.Type == GameEventType.HammerWarn)) warnTick = t;
                if (slamTick < 0 && events.Exists(e => e.Type == GameEventType.HammerSlam)) slamTick = t;
                if (slamTick >= 0) break;
            }

            Assert.GreaterOrEqual(warnTick, 0);
            Assert.GreaterOrEqual(slamTick, 0);
            Assert.AreEqual(59, slamTick - warnTick, "60-tick windup: warn on tick 1, impact on tick 60.");
            Assert.AreEqual(2, bullets.Count, "Phase 1 slam must emit exactly 2 bidirectional fast waves.");
            Assert.IsTrue(bullets.Exists(b => b.Vx == -338f && b.Radius == 8f && b.Owner == BulletOwner.Enemy));
            Assert.IsTrue(bullets.Exists(b => b.Vx == 338f && b.Radius == 8f && b.Owner == BulletOwner.Enemy));
        }

        [Test]
        public void Phase2SlamStaggersSlowWaveWithJumpableGap()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            zhou.Hp = 6; // Phase 2 threshold (half of 12)
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(zhou.X - 80f, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);

            int slamTick = -1;
            for (int t = 0; t < 200; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                if (slamTick < 0 && events.Exists(e => e.Type == GameEventType.HammerSlam))
                {
                    slamTick = t;
                    // On impact tick, only fast waves should have spawned
                    Assert.AreEqual(2, bullets.Count, "Slow waves must be staggered after fast waves.");
                }
                if (slamTick >= 0 && t == slamTick + 30) break;
            }

            Assert.GreaterOrEqual(slamTick, 0);
            Assert.AreEqual(4, bullets.Count, "Phase 2 slam must emit 2 fast + 2 staggered slow waves.");

            SpawnedBullet fastRight = bullets.Find(b => b.Vx == 338f);
            SpawnedBullet slowRight = bullets.Find(b => b.Vx == 227.5f);
            int delay = slowRight.Tick - fastRight.Tick;
            Assert.AreEqual(24, delay, "Slow wave must spawn 24 ticks after fast wave.");

            float fastPosAtSlowSpawn = fastRight.Vx * (delay / 120f);
            float surfaceGap = fastPosAtSlowSpawn - fastRight.Radius - slowRight.Radius;
            Assert.Greater(surfaceGap, GameConstants.PlayerW * 2f,
                "Fast/slow shockwave gap must fit a jump landing (> 2x player width).");
            Assert.AreEqual(9f, slowRight.Radius);
        }

        [Test]
        public void Phase2PoiseBreakCancelsPendingSlowWave()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            zhou.Hp = 6;
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(zhou.X - 80f, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);

            int slamTick = -1;
            for (int t = 0; t < 180; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                if (events.Exists(e => e.Type == GameEventType.HammerSlam))
                {
                    slamTick = t;
                    break;
                }
            }
            Assert.GreaterOrEqual(slamTick, 0);
            Assert.AreEqual(2, bullets.Count);

            // Break poise 10 ticks after impact while slow wave is still pending
            for (int t = 1; t <= 10; t++)
                zhou.Update(MakeContext(level, player, true, events, bullets, slamTick + t));

            zhou.BreakPoise();
            for (int t = 0; t < 140; t++)
                zhou.Update(MakeContext(level, player, true, events, bullets, slamTick + 20 + t));

            Assert.AreEqual(2, bullets.Count,
                "Poise break during recovery must cancel pending Phase 2 slow waves.");
        }

        [Test]
        public void Sweep54EmitsHammerSlamSweepId()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(zhou.X - 80f, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);

            int sweepWarnTick = -1;
            int sweepHitTick = -1;
            for (int t = 0; t < 400; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                if (sweepWarnTick < 0)
                {
                    int idx = events.FindIndex(e => e.Type == GameEventType.HammerWarn && e.Id == "sweep");
                    if (idx >= 0) sweepWarnTick = t;
                }
                if (sweepHitTick < 0)
                {
                    int idx = events.FindIndex(e => e.Type == GameEventType.HammerSlam && e.Id == "sweep");
                    if (idx >= 0) sweepHitTick = t;
                }
                if (sweepHitTick >= 0) break;
            }

            Assert.GreaterOrEqual(sweepWarnTick, 0, "Second beat must warn for sweep.");
            Assert.GreaterOrEqual(sweepHitTick, 0, "Second beat must emit HammerSlam with Id=\"sweep\".");
            Assert.AreEqual(41, sweepHitTick - sweepWarnTick, "42-tick windup: warn on tick 1, impact on tick 42.");
            Assert.AreEqual(2, bullets.Count, "Only the preceding vertical slam spawns bullets; sweep does not.");
        }

        [Test]
        public void ContinuousRetreatTriggersSingleStepInterceptThenReturnsHome()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();

            // Start player just past slam range and continuously retreat leftward
            float playerX = zhou.X - 150f;
            float initialHomeX = zhou.HomeX;
            bool sawInterceptWarn = false;
            int interceptWarnTick = -1;
            int interceptSlamTick = -1;
            int interceptCount = 0;
            float maxDistAtIntercept = 0f;
            float minDistAfterIntercept = float.MaxValue;

            for (int t = 0; t < 500; t++)
            {
                if (t < 120) playerX -= 1.0f; // active continuous retreat
                RectF player = new RectF(playerX, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);
                int prevSlams = events.FindAll(e => e.Type == GameEventType.HammerSlam && e.Id == "intercept").Count;
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                int nowSlams = events.FindAll(e => e.Type == GameEventType.HammerSlam && e.Id == "intercept").Count;

                float distFromHome = Math.Abs((zhou.X + zhou.W * 0.5f) - initialHomeX);
                if (!sawInterceptWarn && events.Exists(e => e.Type == GameEventType.HammerWarn && e.Id == "intercept"))
                {
                    sawInterceptWarn = true;
                    interceptWarnTick = t;
                }
                if (nowSlams > prevSlams)
                {
                    interceptCount += (nowSlams - prevSlams);
                    if (interceptSlamTick < 0)
                    {
                        interceptSlamTick = t;
                        maxDistAtIntercept = distFromHome;
                    }
                }
                if (interceptSlamTick >= 0 && t > interceptSlamTick)
                {
                    if (distFromHome < minDistAfterIntercept) minDistAfterIntercept = distFromHome;
                }
            }

            Assert.IsTrue(sawInterceptWarn, "Continuous retreat must trigger step-intercept warning.");
            Assert.AreEqual(1, interceptCount, "Intercept must fire once and return home, not chain infinitely.");
            Assert.GreaterOrEqual(interceptSlamTick - interceptWarnTick, 56,
                "Step-intercept must wait for its 56-tick windup plus forward lunge before impact.");
            Assert.Greater(maxDistAtIntercept, 40f,
                "Step-intercept lunge must advance decisively toward retreating player.");
            Assert.LessOrEqual(minDistAfterIntercept, 12f,
                "After intercept, Zhou must return all the way to his guard anchor (HomeX) before resuming patrol.");
            Assert.LessOrEqual(Math.Abs((zhou.X + zhou.W * 0.5f) - initialHomeX), 241f,
                "After returning home and resuming march, Zhou must stay inside his Phase 1 guard leash.");
        }

        [Test]
        public void CornerWallDisengagesCleanlyWithoutLooping()
        {
            LevelData level = MapLibrary.Build("knight");
            // Spawn Zhou directly next to the left wall (tile 1) facing the wall
            EnemyEntity zhou = CreateKnight(tx: 1, ty: 13, facing: -1, patrolRange: 4);
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(Tile * 0.5f, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);

            for (int t = 0; t < 240; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                Assert.GreaterOrEqual(zhou.X, Tile - 0.5f, "Zhou must not clip into the left arena wall.");
                Assert.IsFalse(float.IsNaN(zhou.X) || float.IsNaN(zhou.Y));
            }
            Assert.IsTrue(zhou.Alive);
        }

        [Test]
        public void CoTestKnightRoomStructureAndTwelveLampIntact()
        {
            LevelData level = MapLibrary.Build("knight");
            Assert.AreEqual("knight", level.Id);
            Assert.AreEqual(1, level.Enemies.Count);
            Assert.AreEqual("knight", level.Enemies[0].Id);
            Assert.AreEqual(EnemyKind.Stalker, level.Enemies[0].Kind);
            Assert.AreEqual(12, new EnemyEntity(level.Enemies[0]).MaxHp);

            // Verify EastRing twelve-lamp double-click protection contract remains intact
            var story = new StoryProgress();
            story.Set(EastRing.Knight, 1);
            Assert.IsTrue(EastRing.Act(story, "Pipe"));
            Assert.AreEqual(1, story.Read(EastRing.Knight), "First pipe interaction must warn, not break lamps.");
            Assert.IsTrue(EastRing.Act(story, "Pipe"));
            Assert.AreEqual(2, story.Read(EastRing.Knight), "Second pipe interaction breaks copper feed / extinguishes 12 lamps.");
        }

        [Test]
        public void FourTrajectories_NoInfiniteLoopOrInvalidState()
        {
            // 1. Stationary player at mid-range
            {
                LevelData level = MapLibrary.Build("knight");
                EnemyEntity zhou = CreateKnight();
                var events = new List<GameEvent>();
                var bullets = new List<SpawnedBullet>();
                RectF player = new RectF(zhou.X - 180f, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);

                for (int t = 0; t < 600; t++)
                {
                    zhou.Update(MakeContext(level, player, true, events, bullets, t));
                    Assert.IsFalse(float.IsNaN(zhou.X) || float.IsInfinity(zhou.X));
                }
                Assert.AreEqual(0, events.FindAll(e => e.Type == GameEventType.HammerWarn && e.Id == "intercept").Count,
                    "Stationary player must not trigger retreat intercept spam.");
            }

            // 2. Continuous retreat player
            {
                LevelData level = MapLibrary.Build("knight");
                EnemyEntity zhou = CreateKnight();
                var events = new List<GameEvent>();
                var bullets = new List<SpawnedBullet>();
                float px = zhou.X - 160f;

                for (int t = 0; t < 600; t++)
                {
                    px = Math.Max(Tile * 2f, px - 1.2f);
                    RectF player = new RectF(px, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);
                    zhou.Update(MakeContext(level, player, true, events, bullets, t));
                }
                int intercepts = events.FindAll(e => e.Type == GameEventType.HammerSlam && e.Id == "intercept").Count;
                Assert.LessOrEqual(intercepts, 2, "Retreat trajectory must not infinitely chain step-intercepts.");
            }

            // 3. Jump overhead crossing back and forth
            {
                LevelData level = MapLibrary.Build("knight");
                EnemyEntity zhou = CreateKnight();
                var events = new List<GameEvent>();
                var bullets = new List<SpawnedBullet>();
                int facingFlips = 0;
                int prevFacing = zhou.Facing;

                for (int t = 0; t < 360; t++)
                {
                    float offset = (float)Math.Sin(t * 0.08) * 18f;
                    RectF player = new RectF(zhou.X + offset, zhou.Y - 64f, GameConstants.PlayerW, GameConstants.PlayerH);
                    zhou.Update(MakeContext(level, player, true, events, bullets, t));
                    if (zhou.Facing != prevFacing)
                    {
                        facingFlips++;
                        prevFacing = zhou.Facing;
                    }
                }
                Assert.LessOrEqual(facingFlips, 12, "Overhead jumps must not cause per-tick facing jitter.");
            }

            // 4. Repeated edge/corner hugging
            {
                LevelData level = MapLibrary.Build("knight");
                EnemyEntity zhou = CreateKnight(tx: 2, ty: 11, facing: -1, patrolRange: 2);
                var events = new List<GameEvent>();
                var bullets = new List<SpawnedBullet>();

                for (int t = 0; t < 480; t++)
                {
                    float px = (t % 120 < 60) ? Tile * 1.1f : Tile * 33f;
                    RectF player = new RectF(px, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);
                    zhou.Update(MakeContext(level, player, true, events, bullets, t));
                    Assert.GreaterOrEqual(zhou.X, Tile - 0.5f);
                    Assert.LessOrEqual(zhou.X + zhou.W, Tile * (level.Width - 1) + 0.5f);
                }
            }
        }

        // ---------------------------------------------------------------------
        // R2 P0: Anti-platform rising high-line intercept & safety tests
        // ---------------------------------------------------------------------

        [TestCase(12, 17.0f, true)]
        [TestCase(12, 18.5f, true)]
        [TestCase(12, 18.84f, true)]
        [TestCase(12, 31.5f, false)]
        [TestCase(12, 32.0f, false)]
        [TestCase(6, 17.0f, true)]
        [TestCase(6, 18.5f, true)]
        [TestCase(6, 18.84f, true)]
        [TestCase(6, 31.5f, false)]
        [TestCase(6, 32.0f, false)]
        public void R2_DuelPlatformCampingIsNotPermanentlySafe(int initialHp, float targetTileX, bool walkAndJumpLeft)
        {
            LevelData level = MapLibrary.Build("knight");
            var world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            world.Enemies[0].Hp = initialHp;

            if (!walkAndJumpLeft)
            {
                world.Player.X = targetTileX * Tile - world.Player.W * 0.5f;
                world.Player.Y = 11f * Tile - world.Player.H;
                world.Player.Vx = 0f;
                world.Player.Vy = 0f;
                world.Player.Grounded = true;
            }

            bool parked = !walkAndJumpLeft;
            bool jumped = false;
            int jumpHoldTicks = 0;

            int firstHighWarnTick = -1;
            int firstHighSlamTick = -1;
            int firstHitTick = -1;
            int hitCount = 0;
            int totalDamage = 0;

            for (int t = 0; t < 3000; t++)
            {
                var input = InputFrame.CreateEmpty(world.Tick);

                if (!parked)
                {
                    float cx = (world.Player.X + world.Player.W * 0.5f) / Tile;
                    float footY = (world.Player.Y + world.Player.H) / Tile;

                    if (!jumped)
                    {
                        input.MoveX = 1f;
                        if (cx >= 12.8f)
                        {
                            input.JumpPressed = true;
                            input.JumpHeld = true;
                            jumped = true;
                            jumpHoldTicks = 28;
                        }
                    }
                    else
                    {
                        if (jumpHoldTicks > 0)
                        {
                            input.JumpHeld = true;
                            jumpHoldTicks--;
                        }

                        if (world.Player.Grounded && footY <= 11.15f)
                        {
                            if (cx < targetTileX - 0.06f) input.MoveX = 1f;
                            else if (cx > targetTileX + 0.06f) input.MoveX = -1f;
                            else parked = true;
                        }
                        else if (cx < targetTileX)
                        {
                            input.MoveX = 1f;
                        }
                    }
                }

                int prevHp = world.Player.Hp;
                bool prevAlive = world.Player.Alive;
                List<GameEvent> evts = world.Step(input);

                for (int i = 0; i < evts.Count; i++)
                {
                    GameEvent e = evts[i];
                    if (firstHighWarnTick < 0 && e.Type == GameEventType.HammerWarn && e.Id == "high")
                    {
                        firstHighWarnTick = t;
                    }
                    if (firstHighSlamTick < 0 && e.Type == GameEventType.HammerSlam && e.Id == "high")
                    {
                        firstHighSlamTick = t;
                    }
                }

                if (prevAlive && world.Player.Hp < prevHp)
                {
                    int delta = prevHp - world.Player.Hp;
                    totalDamage += delta;
                    hitCount++;
                    if (firstHitTick < 0) firstHitTick = t;
                }
            }

            TestContext.Out.WriteLine(string.Format(
                "[R2 Camp] hp={0} side={1} targetX={2:F2} parked={3} highWarn={4} highSlam={5} firstHit={6} hits={7} dmg={8} deaths={9}",
                initialHp,
                walkAndJumpLeft ? "L" : "R",
                targetTileX,
                parked,
                firstHighWarnTick,
                firstHighSlamTick,
                firstHitTick,
                hitCount,
                totalDamage,
                world.DeathCount));

            Assert.IsTrue(parked, "Test route must reach and stand on the target y=10 duel platform.");
            Assert.GreaterOrEqual(firstHighWarnTick, 0, "Zhou must telegraph anti-platform attack against stationary camper.");
            Assert.GreaterOrEqual(firstHighSlamTick, 0, "Zhou must execute anti-platform rising hammer intercept.");
            Assert.GreaterOrEqual(firstHighSlamTick - firstHighWarnTick, 52,
                "Rising intercept must respect its windup + lunge telegraph before impact.");
            Assert.GreaterOrEqual(firstHitTick, 0, "Stationary camper must take real damage (no zero-hit safe platform).");
            Assert.GreaterOrEqual(hitCount, 1, "At least one hit must connect within 3000 ticks.");
            Assert.GreaterOrEqual(totalDamage, 1, "Total damage dealt must be positive.");
        }

        [TestCase(12)]
        [TestCase(6)]
        public void R2_ObservationLedgeRemainsSafe(int initialHp)
        {
            LevelData level = MapLibrary.Build("knight");
            var world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            world.Enemies[0].Hp = initialHp;

            // Place player on the far observation ledge (x=8.5, row 10 OneWay)
            world.Player.X = 8.5f * Tile - world.Player.W * 0.5f;
            world.Player.Y = 10f * Tile - world.Player.H;
            world.Player.Vx = 0f;
            world.Player.Vy = 0f;
            world.Player.Grounded = true;

            int highWarns = 0;
            int highSlams = 0;
            int hits = 0;

            for (int t = 0; t < 1200; t++)
            {
                int prevHp = world.Player.Hp;
                List<GameEvent> evts = world.Step(InputFrame.CreateEmpty(world.Tick));
                for (int i = 0; i < evts.Count; i++)
                {
                    if (evts[i].Type == GameEventType.HammerWarn && evts[i].Id == "high") highWarns++;
                    if (evts[i].Type == GameEventType.HammerSlam && evts[i].Id == "high") highSlams++;
                }
                if (world.Player.Hp < prevHp) hits++;
            }

            Assert.AreEqual(0, highWarns, "Far observation ledge (x=7..10) must never trigger high-platform warn.");
            Assert.AreEqual(0, highSlams, "Far observation ledge (x=7..10) must never trigger high-platform slam.");
            Assert.AreEqual(0, hits, "Far observation ledge (x=7..10) must remain completely safe.");
        }

        [Test]
        public void R2_BriefHopOverWaveDoesNotTriggerHighIntercept()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();

            // Simulate repeated brief 40-tick hops with floor landings between hops
            for (int t = 0; t < 600; t++)
            {
                int cycle = t % 120;
                float yOffset = cycle < 40 ? -64f : 0f;
                RectF player = new RectF(zhou.X - 110f, zhou.Y + yOffset, GameConstants.PlayerW, GameConstants.PlayerH);
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
            }

            Assert.IsEmpty(events.FindAll(e => e.Type == GameEventType.HammerWarn && e.Id == "high"),
                "Brief hop-over-wave dodging must not trigger the anti-platform attack.");
        }

        [Test]
        public void R2_DropThroughAfterHighWarnEscapesCleanly()
        {
            LevelData level = MapLibrary.Build("knight");
            var world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);

            // Start player stationary on left duel platform x=17, foot y=11
            world.Player.X = 17.0f * Tile - world.Player.W * 0.5f;
            world.Player.Y = 11f * Tile - world.Player.H;
            world.Player.Vx = 0f;
            world.Player.Vy = 0f;
            world.Player.Grounded = true;

            bool sawHighWarn = false;
            bool dropSent = false;
            int dropDelay = 0;
            int highSlams = 0;
            int startHp = world.Player.Hp;

            for (int t = 0; t < 600; t++)
            {
                var input = InputFrame.CreateEmpty(world.Tick);
                if (sawHighWarn && !dropSent)
                {
                    // Simulate realistic human reaction (~20 ticks after telegraph)
                    dropDelay++;
                    if (dropDelay >= 20)
                    {
                        input.MoveY = 1f;
                        input.JumpPressed = true;
                        dropSent = true;
                    }
                }

                List<GameEvent> evts = world.Step(input);
                for (int i = 0; i < evts.Count; i++)
                {
                    if (evts[i].Type == GameEventType.HammerWarn && evts[i].Id == "high") sawHighWarn = true;
                    if (evts[i].Type == GameEventType.HammerSlam && evts[i].Id == "high") highSlams++;
                }

                if (highSlams > 0 && t > 380) break;
            }

            Assert.IsTrue(sawHighWarn, "Must see high-platform warning before dropping.");
            Assert.IsTrue(dropSent, "Must execute drop-through escape input.");
            Assert.GreaterOrEqual(highSlams, 1, "Zhou must commit and swing at the locked empty platform.");
            Assert.GreaterOrEqual((world.Player.Y + world.Player.H) / Tile, 13.9f,
                "Drop-through must place player safely on the duel floor y=14.");
            Assert.AreEqual(startHp, world.Player.Hp, "Dropping through after telegraph must escape with zero damage.");
        }

        [Test]
        public void R2_DashAwayAfterHighWarnEscapesCleanly()
        {
            LevelData level = MapLibrary.Build("knight");
            var world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);

            world.Player.X = 31.0f * Tile - world.Player.W * 0.5f;
            world.Player.Y = 11f * Tile - world.Player.H;
            world.Player.Vx = 0f;
            world.Player.Vy = 0f;
            world.Player.Grounded = true;

            bool sawHighWarn = false;
            bool dashSent = false;
            int reactTicks = 0;
            int highSlams = 0;
            int startHp = world.Player.Hp;

            for (int t = 0; t < 600; t++)
            {
                var input = InputFrame.CreateEmpty(world.Tick);
                if (sawHighWarn)
                {
                    reactTicks++;
                    if (reactTicks >= 16)
                    {
                        input.MoveX = 1f;
                        if (!dashSent)
                        {
                            input.DashPressed = true;
                            dashSent = true;
                        }
                    }
                }

                List<GameEvent> evts = world.Step(input);
                for (int i = 0; i < evts.Count; i++)
                {
                    if (evts[i].Type == GameEventType.HammerWarn && evts[i].Id == "high") sawHighWarn = true;
                    if (evts[i].Type == GameEventType.HammerSlam && evts[i].Id == "high") highSlams++;
                }

                if (highSlams > 0 && t > 380) break;
            }

            Assert.IsTrue(sawHighWarn, "Must see high-platform warning before dashing.");
            Assert.IsTrue(dashSent, "Must dash away from the locked platform.");
            Assert.GreaterOrEqual(highSlams, 1, "Zhou must commit and whiff at the locked target.");
            Assert.AreEqual(startHp, world.Player.Hp, "Dashing out during telegraph must escape with zero damage.");
        }

        [Test]
        public void R2_HighInterceptCannotTriggerOrHitThroughSolidWall()
        {
            LevelData level = MapLibrary.Build("knight");
            // Insert a solid vertical wall at x=21 separating Zhou (25) from left platform (17)
            for (int ty = 1; ty <= 13; ty++)
            {
                level.Grid[ty * level.Width + 21] = (int)TileType.Solid;
            }

            EnemyEntity zhou = CreateKnight();
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(17.0f * Tile - GameConstants.PlayerW * 0.5f, 11f * Tile - GameConstants.PlayerH,
                GameConstants.PlayerW, GameConstants.PlayerH);

            for (int t = 0; t < 600; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
            }

            Assert.IsEmpty(events.FindAll(e => e.Type == GameEventType.HammerWarn && e.Id == "high"),
                "Solid wall must prevent high-platform intercept telegraph.");
            Assert.IsEmpty(events.FindAll(e => e.Type == GameEventType.HammerSlam && e.Id == "high"),
                "Solid wall must prevent high-platform intercept hit.");
            Assert.IsEmpty(bullets.FindAll(b => b.Y < 370f),
                "Solid wall must prevent high-band wave spawn.");
        }

        [Test]
        public void R2_PoiseBreakCancelsHighInterceptWindup()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(17.0f * Tile - GameConstants.PlayerW * 0.5f, 11f * Tile - GameConstants.PlayerH,
                GameConstants.PlayerW, GameConstants.PlayerH);

            int highWarnTick = -1;
            for (int t = 0; t < 400; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                if (events.Exists(e => e.Type == GameEventType.HammerWarn && e.Id == "high"))
                {
                    highWarnTick = t;
                    break;
                }
            }
            Assert.GreaterOrEqual(highWarnTick, 0, "Must trigger high-platform windup.");

            // Advance partway through windup then break poise
            for (int t = 1; t <= 20; t++)
                zhou.Update(MakeContext(level, player, true, events, bullets, highWarnTick + t));

            int bulletsBeforeBreak = bullets.Count;
            zhou.BreakPoise();
            Assert.IsTrue(zhou.Stunned);
            Assert.AreEqual(0f, zhou.Telegraph);

            for (int t = 0; t < 96; t++)
                zhou.Update(MakeContext(level, player, true, events, bullets, highWarnTick + 30 + t));

            Assert.IsEmpty(events.FindAll(e => e.Type == GameEventType.HammerSlam && e.Id == "high"),
                "Poise break must cancel pending high-platform slam.");
            Assert.AreEqual(bulletsBeforeBreak, bullets.Count,
                "Poise break must prevent high-band arc wave from spawning.");
            Assert.IsFalse(zhou.Stunned);
            Assert.AreEqual(EnemyState.Idle, zhou.State);
        }

        [Test]
        public void R2_DeathDuringHighInterceptCeasesFireCleanly()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(17.0f * Tile - GameConstants.PlayerW * 0.5f, 11f * Tile - GameConstants.PlayerH,
                GameConstants.PlayerW, GameConstants.PlayerH);

            int highWarnTick = -1;
            for (int t = 0; t < 400; t++)
            {
                zhou.Update(MakeContext(level, player, true, events, bullets, t));
                if (events.Exists(e => e.Type == GameEventType.HammerWarn && e.Id == "high"))
                {
                    highWarnTick = t;
                    break;
                }
            }
            Assert.GreaterOrEqual(highWarnTick, 0);

            int bulletsBeforeDeath = bullets.Count;
            zhou.Damage(999, events, zhou.X - 20f, false);
            Assert.IsFalse(zhou.Alive);

            for (int t = 0; t < 180; t++)
                zhou.Update(MakeContext(level, player, true, events, bullets, highWarnTick + 10 + t));

            Assert.AreEqual(EnemyState.Dead, zhou.State);
            Assert.AreEqual(0f, zhou.Telegraph);
            Assert.AreEqual(0f, zhou.Vx);
            Assert.AreEqual(0f, zhou.Vy);
            Assert.IsEmpty(events.FindAll(e => e.Type == GameEventType.HammerSlam && e.Id == "high"));
            Assert.AreEqual(bulletsBeforeDeath, bullets.Count);
        }

        [Test]
        public void NewSkills_CycloneAndMeteorTriggerCleanly()
        {
            LevelData level = MapLibrary.Build("knight");
            EnemyEntity zhou = CreateKnight();
            zhou.Hp = 6; // Phase 2 unlocks Twelve-Lamp Meteor Slam + Pendulum Cyclone Charge
            var events = new List<GameEvent>();
            var bullets = new List<SpawnedBullet>();
            RectF player = new RectF(zhou.X - 240f, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);

            bool sawMeteor = false;
            bool sawCyclone = false;
            bool sawBoomerang = false;
            bool sawLantern = false;
            bool sawTremor = false;
            bool sawBull = false;
            for (int t = 0; t < 2600; t++)
            {
                float targetPx = zhou.X >= zhou.HomeX ? zhou.HomeX - 200f : zhou.HomeX + 200f;
                RectF curPlayer = new RectF(targetPx, zhou.Y, GameConstants.PlayerW, GameConstants.PlayerH);
                zhou.Update(MakeContext(level, curPlayer, true, events, bullets, t));
                if (events.Exists(e => e.Type == GameEventType.HammerSlam && e.Id == "meteor")) sawMeteor = true;
                if (events.Exists(e => e.Type == GameEventType.HammerSlam && e.Id == "cyclone")) sawCyclone = true;
                if (events.Exists(e => e.Type == GameEventType.HammerSlam && e.Id == "boomerang")) sawBoomerang = true;
                if (events.Exists(e => e.Type == GameEventType.HammerSlam && e.Id == "lantern")) sawLantern = true;
                if (events.Exists(e => e.Type == GameEventType.HammerSlam && e.Id == "tremor")) sawTremor = true;
                if (events.Exists(e => e.Type == GameEventType.HammerSlam && e.Id == "bull")) sawBull = true;
                if (sawMeteor && sawCyclone && sawBoomerang && sawLantern && sawTremor && sawBull) break;
            }

            Assert.IsTrue(sawMeteor, "Zhou Phase 2 must unleash Twelve-Lamp Meteor Slam.");
            Assert.IsTrue(sawCyclone, "Zhou must unleash Pendulum Cyclone Charge across the expanded hall.");
            Assert.IsTrue(sawBoomerang, "Zhou must unleash Brass Pendulum Boomerang.");
            Assert.IsTrue(sawLantern, "Zhou must unleash Twelve-Lamp Ember Rain.");
            Assert.IsTrue(sawTremor, "Zhou must unleash Tremor Triple-Cascade.");
            Assert.IsTrue(sawBull, "Zhou Phase 2 must unleash Ironclad Bull Rush.");
            Assert.GreaterOrEqual(bullets.Count, 20, "All 6 Zhou signature skills must spawn rich projectile patterns.");
        }
    }
}
