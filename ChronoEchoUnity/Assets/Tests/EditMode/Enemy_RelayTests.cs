using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Enemy_RelayTests
    {
        private const float Tile = GameConstants.TileSize;
        private const float SupportThreshold = 0.75f;

        private sealed class Harness
        {
            public readonly EnemyEntity Relay;
            public readonly LevelData Level;
            public readonly List<SolidRect> ExtraSolids = new List<SolidRect>();
            public readonly List<GameEvent> Events = new List<GameEvent>();
            public readonly List<RayDebug> Rays = new List<RayDebug>();
            public readonly List<Vec2> FiredBullets = new List<Vec2>();
            public int BulletCount;
            public int Tick;

            public Harness(int tier = 0, int tx = 15, int ty = 6, int facing = -1)
            {
                Level = BuildOpenArena(30, 14);
                Relay = new EnemyEntity(new EnemyDef
                {
                    Id = "relay",
                    Kind = EnemyKind.Turret,
                    Tx = tx,
                    Ty = ty,
                    Facing = facing,
                }, tier);
            }

            public void Step(RectF playerRect, bool playerAlive = true)
            {
                EnemyUpdateContext ctx = new EnemyUpdateContext
                {
                    Level = Level,
                    ExtraSolids = ExtraSolids,
                    PlayerRect = playerRect,
                    PlayerAlive = playerAlive,
                    Events = Events,
                    Rays = Rays,
                    SpawnBullet = (x, y, vx, vy, owner, radius) =>
                    {
                        BulletCount++;
                        FiredBullets.Add(new Vec2(x, y));
                    },
                };
                Relay.Update(ctx);
                Tick++;
            }

            public void DrainInitialCooldown(RectF hiddenPlayer)
            {
                for (int i = 0; i < 60; i++)
                {
                    Step(hiddenPlayer, false);
                }
            }
        }

        private static LevelData BuildOpenArena(int width, int height)
        {
            int[] grid = new int[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool border = x == 0 || y == 0 || x == width - 1 || y == height - 1;
                    grid[y * width + x] = border ? (int)TileType.Solid : (int)TileType.Empty;
                }
            }
            return new LevelData
            {
                Id = "relay-test-arena",
                Name = "Relay Test Arena",
                Width = width,
                Height = height,
                Grid = grid,
                Spawn = new GridPos(3, height - 2),
                Goal = new GridPos(width - 3, height - 2),
            };
        }

        private static RectF PlayerAtTile(float tx, float ty)
        {
            return new RectF(
                tx * Tile - GameConstants.PlayerW * 0.5f,
                ty * Tile - GameConstants.PlayerH * 0.5f,
                GameConstants.PlayerW,
                GameConstants.PlayerH);
        }

        [Test]
        public void MaxHp_AndKind_Preserved()
        {
            Harness h = new Harness(tier: 0);
            Assert.AreEqual("relay", h.Relay.Id);
            Assert.AreEqual(EnemyKind.Turret, h.Relay.Kind);
            Assert.AreEqual(5, h.Relay.MaxHp);
            Assert.AreEqual(5, h.Relay.Hp);
            Assert.IsTrue(h.Relay.Alive);
            Assert.AreEqual(RelayPhase.Idle, h.Relay.RelayCurrentPhase);
        }

        [Test]
        public void AmberPulse72_And_OverloadBlackout96_PreventContinuousShield()
        {
            Harness h = new Harness(tier: 0);
            h.Relay.SetRelayAllySnapshot(true, 160f);
            RectF player = PlayerAtTile(9f, 6.5f);
            h.DrainInitialCooldown(player);

            // Entry tick starts AmberPulse
            h.Step(player, true);
            Assert.AreEqual(RelayPhase.AmberPulse, h.Relay.RelayCurrentPhase);
            Assert.AreEqual(EnemyState.Charge, h.Relay.State);
            Assert.AreEqual(0f, h.Relay.Telegraph);
            Assert.IsTrue(h.Relay.RelayIsLinked);

            int pulseTicks = 1;
            int supportTicks = 0;
            while (h.Relay.RelayCurrentPhase == RelayPhase.AmberPulse && pulseTicks < 200)
            {
                h.Step(player, true);
                if (h.Relay.RelayCurrentPhase == RelayPhase.AmberPulse)
                {
                    pulseTicks++;
                    if (h.Relay.Telegraph > SupportThreshold) supportTicks++;
                }
            }

            Assert.AreEqual(72, pulseTicks, "amber pulse must last exactly 72 ticks");
            Assert.AreEqual(17, supportTicks, "Telegraph > 0.75f occurs only near peak (ticks 55..71)");
            Assert.AreEqual(0, h.BulletCount, "pure amber pulse must not fire a bullet");
            Assert.AreEqual(RelayPhase.OverloadBlackout, h.Relay.RelayCurrentPhase);
            Assert.AreEqual(EnemyState.Recover, h.Relay.State);
            Assert.AreEqual(0f, h.Relay.Telegraph);
            Assert.IsFalse(h.Relay.RelayIsLinked);

            // Verify mandatory 96-tick blackout with Telegraph strictly 0f
            int blackoutTicks = 1;
            while (h.Relay.RelayCurrentPhase == RelayPhase.OverloadBlackout && blackoutTicks < 200)
            {
                Assert.AreEqual(0f, h.Relay.Telegraph, "blackout must keep Telegraph at 0f");
                Assert.IsFalse(h.Relay.RelayIsLinked, "blackout must not stay linked");
                h.Step(player, true);
                if (h.Relay.RelayCurrentPhase == RelayPhase.OverloadBlackout)
                {
                    blackoutTicks++;
                }
            }

            Assert.AreEqual(96, blackoutTicks, "overload blackout must last exactly 96 ticks");
            Assert.AreEqual(RelayPhase.Idle, h.Relay.RelayCurrentPhase);
            Assert.AreEqual(0f, h.Relay.Telegraph);
        }

        [Test]
        public void SupportPulse_And_BulletFiring_AreStrictlyStaggered()
        {
            // Verify both with ally snapshot wired and default (legacy) mode
            Harness wired = new Harness(tier: 0);
            wired.Relay.SetRelayAllySnapshot(true, 180f);
            RectF player = PlayerAtTile(9f, 6.5f);
            wired.DrainInitialCooldown(player);

            int prevBullets = 0;
            bool sawSupport = false;
            bool sawDefenseShot = false;
            for (int i = 0; i < 600; i++)
            {
                wired.Step(player, true);
                if (wired.Relay.Telegraph > SupportThreshold)
                {
                    sawSupport = true;
                    Assert.AreEqual(prevBullets, wired.BulletCount, "bullet must NEVER fire while Telegraph > 0.75f");
                }
                if (wired.BulletCount > prevBullets)
                {
                    sawDefenseShot = true;
                    Assert.AreEqual(0f, wired.Relay.Telegraph, "Telegraph must be 0f on the exact firing tick");
                    Assert.AreEqual(RelayPhase.DefenseRecover, wired.Relay.RelayCurrentPhase);
                    prevBullets = wired.BulletCount;
                }
            }

            Assert.IsTrue(sawSupport, "must observe amber support pulse");
            Assert.IsTrue(sawDefenseShot, "must observe staggered self-defense shot");

            // Also verify default (no ally snapshot) mode never fires on a Telegraph > 0.75f tick
            Harness legacy = new Harness(tier: 0);
            legacy.DrainInitialCooldown(player);
            int legacyPrevBullets = 0;
            bool legacySawSupport = false;
            bool legacySawShot = false;
            for (int i = 0; i < 600; i++)
            {
                legacy.Step(player, true);
                if (legacy.Relay.Telegraph > SupportThreshold)
                {
                    legacySawSupport = true;
                    Assert.AreEqual(legacyPrevBullets, legacy.BulletCount, "legacy mode must not emit bullet while Telegraph > 0.75f");
                }
                if (legacy.BulletCount > legacyPrevBullets)
                {
                    legacySawShot = true;
                    Assert.AreEqual(0f, legacy.Relay.Telegraph, "Telegraph must already be cleared when bullet emits");
                    legacyPrevBullets = legacy.BulletCount;
                }
            }
            Assert.IsTrue(legacySawSupport);
            Assert.IsTrue(legacySawShot);
        }

        [Test]
        public void KillRelayFirst_ClearsTelegraphAndLinkImmediately()
        {
            Harness h = new Harness(tier: 0);
            h.Relay.SetRelayAllySnapshot(true, 160f);
            RectF player = PlayerAtTile(9f, 6.5f);
            h.DrainInitialCooldown(player);

            // Advance until Relay is mid-peak amber pulse (Telegraph > 0.75f)
            for (int i = 0; i < 70; i++)
            {
                h.Step(player, true);
                if (h.Relay.Telegraph > SupportThreshold) break;
            }
            Assert.Greater(h.Relay.Telegraph, SupportThreshold);
            Assert.IsTrue(h.Relay.RelayIsLinked);

            EnemyDamageResult res = h.Relay.Damage(h.Relay.MaxHp, h.Events, 0f, false);
            Assert.IsTrue(res.Killed);
            Assert.IsFalse(h.Relay.Alive);
            Assert.AreEqual(EnemyState.Dead, h.Relay.State);
            Assert.AreEqual(0f, h.Relay.Telegraph);

            h.Step(player, true);
            Assert.AreEqual(EnemyState.Dead, h.Relay.State);
            Assert.AreEqual(0f, h.Relay.Telegraph);
            Assert.IsFalse(h.Relay.RelayIsLinked);
            Assert.AreEqual(RelayPhase.Idle, h.Relay.RelayCurrentPhase);
        }

        [Test]
        public void AllyGoneSnapshot_BreaksLinkImmediately_AndSwitchesToSelfDefense()
        {
            Harness h = new Harness(tier: 0);
            h.Relay.SetRelayAllySnapshot(true, 140f);
            RectF player = PlayerAtTile(9f, 6.5f);
            h.DrainInitialCooldown(player);

            for (int i = 0; i < 65; i++)
            {
                h.Step(player, true);
                if (h.Relay.Telegraph > SupportThreshold) break;
            }
            Assert.Greater(h.Relay.Telegraph, SupportThreshold);
            Assert.AreEqual(RelayPhase.AmberPulse, h.Relay.RelayCurrentPhase);

            // Ally dies: snapshot immediately breaks link and clears Telegraph
            h.Relay.SetRelayAllySnapshot(false, 0f);
            Assert.IsFalse(h.Relay.RelayIsLinked);
            Assert.AreEqual(0f, h.Relay.Telegraph);
            Assert.AreEqual(RelayPhase.Idle, h.Relay.RelayCurrentPhase);
            Assert.AreEqual(EnemyState.Idle, h.Relay.State);

            // Next ticks must switch to DefenseCharge and never emit Telegraph > 0.75f
            bool fired = false;
            for (int i = 0; i < 120; i++)
            {
                h.Step(player, true);
                Assert.LessOrEqual(h.Relay.Telegraph, SupportThreshold, "solo relay must never signal amber support");
                Assert.IsFalse(h.Relay.RelayIsLinked);
                if (h.BulletCount > 0)
                {
                    fired = true;
                    break;
                }
            }
            Assert.IsTrue(fired, "solo relay must fire self-defense shot cleanly");
        }

        [Test]
        public void SameFrame_KillAndLinkBreak_IsSafeAndClean()
        {
            Harness h = new Harness(tier: 1);
            h.Relay.SetRelayAllySnapshot(true, 120f);
            RectF player = PlayerAtTile(9f, 6.5f);
            h.DrainInitialCooldown(player);

            for (int i = 0; i < 65; i++) h.Step(player, true);

            // Order A: kill then break link on same frame
            h.Relay.Damage(99, h.Events, 0f, false);
            h.Relay.SetRelayAllySnapshot(false, float.NaN);
            h.Relay.RelayBreakLink();
            h.Step(player, true);
            Assert.IsFalse(h.Relay.Alive);
            Assert.AreEqual(EnemyState.Dead, h.Relay.State);
            Assert.AreEqual(0f, h.Relay.Telegraph);
            Assert.IsFalse(h.Relay.RelayIsLinked);

            // Order B: break link then kill on same frame
            Harness h2 = new Harness(tier: 2);
            h2.Relay.SetRelayAllySnapshot(true, 120f);
            h2.DrainInitialCooldown(player);
            for (int i = 0; i < 65; i++) h2.Step(player, true);

            h2.Relay.SetRelayAllySnapshot(false, -10f);
            h2.Relay.Damage(99, h2.Events, 0f, false);
            h2.Step(player, true);
            Assert.IsFalse(h2.Relay.Alive);
            Assert.AreEqual(EnemyState.Dead, h2.Relay.State);
            Assert.AreEqual(0f, h2.Relay.Telegraph);
            Assert.IsFalse(h2.Relay.RelayIsLinked);
        }

        [Test]
        public void StunRecovery_ResetsInternalRelayPhaseCleanly()
        {
            Harness h = new Harness(tier: 0);
            h.Relay.SetRelayAllySnapshot(true, 160f);
            RectF player = PlayerAtTile(9f, 6.5f);
            h.DrainInitialCooldown(player);

            // Enter AmberPulse
            h.Step(player, true);
            Assert.AreEqual(RelayPhase.AmberPulse, h.Relay.RelayCurrentPhase);

            // BreakPoise stuns Relay for 96 ticks
            h.Relay.BreakPoise();
            Assert.IsTrue(h.Relay.Stunned);
            Assert.AreEqual(0f, h.Relay.Telegraph);

            for (int i = 0; i < 110; i++) h.Step(player, true);
            Assert.IsFalse(h.Relay.Stunned);
            Assert.AreEqual(EnemyState.Idle, h.Relay.State);
            Assert.AreEqual(RelayPhase.Idle, h.Relay.RelayCurrentPhase);
            Assert.AreEqual(0f, h.Relay.Telegraph);
        }

        [Test]
        public void TierProgression_AdjustsDefenseTiming_AndKeepsMandatoryBlackout()
        {
            int[] defenseShotTicks = new int[5];
            for (int tier = 0; tier <= 4; tier++)
            {
                Harness h = new Harness(tier: tier);
                h.Relay.SetRelayAllySnapshot(false, -1f);
                RectF player = PlayerAtTile(9f, 6.5f);
                h.DrainInitialCooldown(player);

                int firedAt = -1;
                for (int i = 0; i < 120; i++)
                {
                    h.Step(player, true);
                    Assert.LessOrEqual(h.Relay.Telegraph, SupportThreshold);
                    if (h.BulletCount > 0)
                    {
                        firedAt = i + 1;
                        break;
                    }
                }
                Assert.Greater(firedAt, 0, "tier " + tier + " must fire self-defense shot");
                defenseShotTicks[tier] = firedAt;
            }

            Assert.Less(defenseShotTicks[4], defenseShotTicks[0], "high tier should acquire self-defense shot faster than low tier");

            // Even at tier 4, AmberPulse stays 72 ticks and OverloadBlackout stays 96 ticks
            Harness high = new Harness(tier: 4);
            high.Relay.SetRelayAllySnapshot(true, 150f);
            RectF p = PlayerAtTile(9f, 6.5f);
            high.DrainInitialCooldown(p);
            high.Step(p, true);
            int pulse = 1;
            while (high.Relay.RelayCurrentPhase == RelayPhase.AmberPulse && pulse < 150)
            {
                high.Step(p, true);
                if (high.Relay.RelayCurrentPhase == RelayPhase.AmberPulse) pulse++;
            }
            int blackout = 1;
            while (high.Relay.RelayCurrentPhase == RelayPhase.OverloadBlackout && blackout < 150)
            {
                Assert.AreEqual(0f, high.Relay.Telegraph);
                high.Step(p, true);
                if (high.Relay.RelayCurrentPhase == RelayPhase.OverloadBlackout) blackout++;
            }
            Assert.AreEqual(72, pulse);
            Assert.AreEqual(96, blackout);
        }

        [Test]
        public void CoTest_ForgeAndCastingRooms_HaveValidRelaySetup()
        {
            string[] rooms = { "forge", "casting" };
            for (int r = 0; r < rooms.Length; r++)
            {
                LevelData level = MapLibrary.Build(rooms[r]);
                GameWorld world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
                EnemyEntity relay = world.Enemies.Find(e => e.Id == "relay");
                Assert.IsNotNull(relay, rooms[r] + " must contain relay");
                Assert.AreEqual(EnemyKind.Turret, relay.Kind);
                Assert.AreEqual(5, relay.MaxHp);

                // Step idle 120 ticks to confirm zero exceptions and clean initial behavior
                for (int i = 0; i < 120; i++)
                {
                    world.Step(InputFrame.CreateEmpty(world.Tick));
                }
                Assert.IsTrue(relay.Alive);
                Assert.AreEqual(0f, relay.Telegraph, rooms[r] + " relay must stay calm when player is out of LOS at spawn");
            }
        }

        [Test]
        public void Trajectories_FourStandardCases_NoInfiniteLoopsOrInvalidState()
        {
            // 1. Stationary in LOS
            {
                Harness h = new Harness(tier: 0);
                h.Relay.SetRelayAllySnapshot(true, 160f);
                RectF p = PlayerAtTile(9f, 6.5f);
                int maxSupportRun = 0, supportRun = 0;
                int pulses = 0, shots = 0;
                RelayPhase prev = RelayPhase.Idle;
                for (int i = 0; i < 1200; i++)
                {
                    h.Step(p, true);
                    AssertValidRelay(h.Relay);
                    if (h.Relay.Telegraph > SupportThreshold)
                    {
                        supportRun++;
                        if (supportRun > maxSupportRun) maxSupportRun = supportRun;
                    }
                    else supportRun = 0;

                    if (prev != RelayPhase.OverloadBlackout && h.Relay.RelayCurrentPhase == RelayPhase.OverloadBlackout) pulses++;
                    prev = h.Relay.RelayCurrentPhase;
                }
                shots = h.BulletCount;
                Assert.LessOrEqual(maxSupportRun, 20, "support window must never chain continuously");
                Assert.GreaterOrEqual(pulses, 2);
                Assert.GreaterOrEqual(shots, 2);
            }

            // 2. Continuous retreat beyond TurretRange (420px)
            {
                Harness h = new Harness(tier: 0);
                h.Relay.SetRelayAllySnapshot(true, 160f);
                h.DrainInitialCooldown(PlayerAtTile(1f, 6.5f));
                int bulletsBeforeFar = 0;
                bool leftRange = false;
                for (int i = 0; i < 600; i++)
                {
                    float tx = 10f - i * 0.04f; // drifts well past 420px range
                    if (tx < 1.5f) tx = 1.5f;
                    RectF p = PlayerAtTile(tx, 6.5f);
                    h.Step(p, true);
                    AssertValidRelay(h.Relay);
                    float distPx = (15.5f - tx) * Tile;
                    if (!leftRange && distPx > 425f && h.Relay.RelayCurrentPhase == RelayPhase.Idle)
                    {
                        leftRange = true;
                        bulletsBeforeFar = h.BulletCount;
                    }
                }
                Assert.IsTrue(leftRange, "relay must return to Idle when player retreats out of range");
                Assert.AreEqual(bulletsBeforeFar, h.BulletCount, "relay must not re-fire while player stays out of range");
            }

            // 3. Jump overhead across dx == 0
            {
                Harness h = new Harness(tier: 1);
                h.Relay.SetRelayAllySnapshot(true, 160f);
                h.DrainInitialCooldown(PlayerAtTile(1f, 6.5f));
                for (int i = 0; i < 480; i++)
                {
                    float phase = i / 480f;
                    float tx = 11.5f + phase * 8f; // crosses directly over x=15.5
                    float ty = 6.5f - (float)Math.Sin(phase * Math.PI) * 3.5f;
                    h.Step(PlayerAtTile(tx, ty), true);
                    AssertValidRelay(h.Relay);
                }
                Assert.IsTrue(h.Relay.Alive);
            }

            // 4. Repeated edge hugging (oscillating around 420px boundary)
            {
                Harness h = new Harness(tier: 2);
                h.Relay.SetRelayAllySnapshot(true, 160f);
                h.DrainInitialCooldown(PlayerAtTile(1f, 6.5f));
                int maxSupportRun = 0, supportRun = 0;
                for (int i = 0; i < 720; i++)
                {
                    // Relay center x = 15.5 tiles (496px); 420px left is ~2.375 tiles
                    float tx = (i % 6 < 3) ? 2.1f : 2.7f;
                    h.Step(PlayerAtTile(tx, 6.5f), true);
                    AssertValidRelay(h.Relay);
                    if (h.Relay.Telegraph > SupportThreshold)
                    {
                        supportRun++;
                        if (supportRun > maxSupportRun) maxSupportRun = supportRun;
                    }
                    else supportRun = 0;
                }
                Assert.LessOrEqual(maxSupportRun, 20, "edge hugging must not cause infinite charge or seamless support");
            }
        }

        [Test]
        public void HashRelayInto_IsDeterministicAcrossIdenticalRuns()
        {
            Harness a = new Harness(tier: 2);
            Harness b = new Harness(tier: 2);
            a.Relay.SetRelayAllySnapshot(true, 180f);
            b.Relay.SetRelayAllySnapshot(true, 180f);
            RectF player = PlayerAtTile(9f, 6.5f);

            for (int i = 0; i < 360; i++)
            {
                a.Step(player, true);
                b.Step(player, true);
                Fnv1aHasher ha = new Fnv1aHasher();
                Fnv1aHasher hb = new Fnv1aHasher();
                a.Relay.HashInto(ha);
                a.Relay.HashRelayInto(ha);
                b.Relay.HashInto(hb);
                b.Relay.HashRelayInto(hb);
                Assert.AreEqual(ha.Digest(), hb.Digest(), "Relay hash diverged at tick " + i);
            }
        }

        [Test]
        public void WiredSnapshot_OverloadBlackout_HasZeroReinforcedAndLinkedTicks()
        {
            Harness h = new Harness(tier: 0);
            h.Relay.SetRelayAllySnapshot(true, 160f);
            RectF player = PlayerAtTile(9f, 6.5f);
            h.DrainInitialCooldown(player);

            int supportTicks = 0;
            int blackoutTicks = 0;
            int blackoutLinkedTicks = 0;
            int blackoutTelegraphTicks = 0;
            int blackoutReinforcedTicks = 0;
            int supportReinforcedTicks = 0;

            for (int i = 0; i < 600; i++)
            {
                h.Step(player, true);

                // Exact wired GameWorld support rule:
                // clear immediately on death, stun, unlink, overload blackout, or invalid/out-of-range ally.
                if (!h.Relay.Alive || h.Relay.Stunned || !h.Relay.RelayIsLinked ||
                    h.Relay.RelayBlackoutRemainingTicks > 0 || !h.Relay.RelayAllyAlive ||
                    h.Relay.RelayAllyDistance < 0f || h.Relay.RelayAllyDistance > 480f)
                {
                    supportTicks = 0;
                }
                else if (h.Relay.Telegraph > SupportThreshold)
                {
                    supportTicks = 120;
                }

                if (supportTicks > 0) supportTicks--;
                bool reinforced = h.Relay.Alive && supportTicks > 0;

                if (h.Relay.RelayBlackoutRemainingTicks > 0)
                {
                    blackoutTicks++;
                    if (h.Relay.RelayIsLinked) blackoutLinkedTicks++;
                    if (h.Relay.Telegraph != 0f) blackoutTelegraphTicks++;
                    if (reinforced) blackoutReinforcedTicks++;
                }
                else if (reinforced)
                {
                    supportReinforcedTicks++;
                }
            }

            Assert.AreEqual(192, blackoutTicks, "two full 96-tick overload blackouts occur in 600 ticks after initial cooldown");
            Assert.AreEqual(0, blackoutLinkedTicks, "RelayIsLinked must be false on every blackout tick");
            Assert.AreEqual(0, blackoutTelegraphTicks, "Telegraph must be strictly 0f on every blackout tick");
            Assert.AreEqual(0, blackoutReinforcedTicks, "wired GameWorld must yield 0 reinforced ticks during overload blackout");
            Assert.Greater(supportReinforcedTicks, 0, "support must still reinforce during AmberPulse peak");
        }

        [Test]
        public void WiredSnapshot_NoLiveAlly_Distance999_HasZeroLinkedTicks()
        {
            Harness solo = new Harness(tier: 0);
            solo.Relay.SetRelayAllySnapshot(false, 999f);
            Assert.IsFalse(solo.Relay.RelayIsLinked);

            RectF player = PlayerAtTile(9f, 6.5f);
            int linkedTicks = 0;
            int overThresholdTicks = 0;
            for (int i = 0; i < 600; i++)
            {
                solo.Step(player, true);
                if (solo.Relay.RelayIsLinked) linkedTicks++;
                if (solo.Relay.Telegraph > SupportThreshold) overThresholdTicks++;
            }

            Assert.AreEqual(0, linkedTicks, "no-live-ally snapshot must yield 0 linked ticks");
            Assert.AreEqual(0, overThresholdTicks, "solo relay must never exceed support threshold 0.75f");
            Assert.GreaterOrEqual(solo.BulletCount, 2, "solo relay must continue firing self-defense shots");

            // Also verify immediate unlink when called mid-AmberPulse peak
            Harness midPulse = new Harness(tier: 0);
            midPulse.Relay.SetRelayAllySnapshot(true, 160f);
            midPulse.DrainInitialCooldown(player);
            for (int i = 0; i < 70; i++)
            {
                midPulse.Step(player, true);
                if (midPulse.Relay.Telegraph > SupportThreshold) break;
            }
            Assert.IsTrue(midPulse.Relay.RelayIsLinked);
            Assert.Greater(midPulse.Relay.Telegraph, SupportThreshold);

            midPulse.Relay.SetRelayAllySnapshot(false, 999f);
            Assert.IsFalse(midPulse.Relay.RelayIsLinked, "SetRelayAllySnapshot(false, 999f) must unlink immediately");
            Assert.AreEqual(0f, midPulse.Relay.Telegraph, "Telegraph must clear immediately on unlink");
            Assert.AreEqual(RelayPhase.Idle, midPulse.Relay.RelayCurrentPhase);
        }

        [Test]
        public void WiredSnapshot_OutOfRangeLiveAlly_UnlinksAndSwitchesToSelfDefense()
        {
            Harness h = new Harness(tier: 0);
            h.Relay.SetRelayAllySnapshot(true, 480f);
            RectF player = PlayerAtTile(9f, 6.5f);
            h.DrainInitialCooldown(player);

            // Exactly 480f (link range boundary) stays linked during AmberPulse
            h.Step(player, true);
            Assert.AreEqual(RelayPhase.AmberPulse, h.Relay.RelayCurrentPhase);
            Assert.IsTrue(h.Relay.RelayIsLinked, "ally at exact 480f boundary must remain linkable");

            // Moving past 480f immediately breaks link and clears Telegraph
            h.Relay.SetRelayAllySnapshot(true, 480.1f);
            Assert.IsFalse(h.Relay.RelayIsLinked, "out-of-range live ally (>480f) must unlink immediately");
            Assert.AreEqual(0f, h.Relay.Telegraph);
            Assert.AreEqual(RelayPhase.Idle, h.Relay.RelayCurrentPhase);

            // Verify continued out-of-range ally stays unlinked and switches to self-defense firing
            h.Relay.SetRelayAllySnapshot(true, 600f);
            int linkedTicks = 0;
            for (int i = 0; i < 360; i++)
            {
                h.Step(player, true);
                if (h.Relay.RelayIsLinked) linkedTicks++;
                Assert.LessOrEqual(h.Relay.Telegraph, SupportThreshold, "out-of-range relay must never emit support pulse");
            }
            Assert.AreEqual(0, linkedTicks, "out-of-range live ally must yield 0 linked ticks");
            Assert.GreaterOrEqual(h.BulletCount, 1, "out-of-range relay must switch to self-defense shots");
        }

        [Test]
        public void WiredSnapshot_PoiseBreak_ClearsLinkAndBlackoutExitsCleanlyOnRecovery()
        {
            RectF player = PlayerAtTile(9f, 6.5f);

            // Case A: BreakPoise mid-AmberPulse clears link and Telegraph immediately
            Harness pulseBreak = new Harness(tier: 0);
            pulseBreak.Relay.SetRelayAllySnapshot(true, 160f);
            pulseBreak.DrainInitialCooldown(player);
            for (int i = 0; i < 70; i++)
            {
                pulseBreak.Step(player, true);
                if (pulseBreak.Relay.Telegraph > SupportThreshold) break;
            }
            Assert.IsTrue(pulseBreak.Relay.RelayIsLinked);

            pulseBreak.Relay.BreakPoise();
            Assert.IsTrue(pulseBreak.Relay.Stunned);
            Assert.IsFalse(pulseBreak.Relay.RelayIsLinked);
            Assert.AreEqual(0f, pulseBreak.Relay.Telegraph);
            Assert.AreEqual(0, pulseBreak.Relay.RelayBlackoutRemainingTicks);

            for (int i = 0; i < 97; i++)
            {
                pulseBreak.Step(player, true);
                Assert.IsFalse(pulseBreak.Relay.RelayIsLinked);
                Assert.AreEqual(0f, pulseBreak.Relay.Telegraph);
            }
            Assert.IsFalse(pulseBreak.Relay.Stunned);
            Assert.AreEqual(EnemyState.Idle, pulseBreak.Relay.State);
            Assert.AreEqual(RelayPhase.Idle, pulseBreak.Relay.RelayCurrentPhase);

            // Case B: BreakPoise mid-OverloadBlackout clears blackout during stun, resyncs cleanly on recovery,
            // and never chains straight into a fresh AmberPulse
            Harness blackoutBreak = new Harness(tier: 0);
            blackoutBreak.Relay.SetRelayAllySnapshot(true, 160f);
            blackoutBreak.DrainInitialCooldown(player);
            for (int i = 0; i < 90; i++)
            {
                blackoutBreak.Step(player, true);
                if (blackoutBreak.Relay.RelayBlackoutRemainingTicks > 0) break;
            }
            Assert.Greater(blackoutBreak.Relay.RelayBlackoutRemainingTicks, 0);
            Assert.IsFalse(blackoutBreak.Relay.RelayIsLinked);

            blackoutBreak.Relay.BreakPoise();
            Assert.IsTrue(blackoutBreak.Relay.Stunned);
            Assert.IsFalse(blackoutBreak.Relay.RelayIsLinked);
            Assert.AreEqual(0f, blackoutBreak.Relay.Telegraph);
            Assert.AreEqual(0, blackoutBreak.Relay.RelayBlackoutRemainingTicks);

            for (int i = 0; i < 96; i++)
            {
                blackoutBreak.Step(player, true);
                Assert.IsFalse(blackoutBreak.Relay.RelayIsLinked);
                Assert.AreEqual(0f, blackoutBreak.Relay.Telegraph);
            }
            Assert.IsFalse(blackoutBreak.Relay.Stunned);

            // Tick 97 runs UpdateRelay and resyncs phase cleanly to Idle
            blackoutBreak.Step(player, true);
            Assert.AreEqual(RelayPhase.Idle, blackoutBreak.Relay.RelayCurrentPhase);
            Assert.AreEqual(0, blackoutBreak.Relay.RelayBlackoutRemainingTicks);
            Assert.IsFalse(blackoutBreak.Relay.RelayIsLinked);
            Assert.AreEqual(0f, blackoutBreak.Relay.Telegraph);

            // Following recovery cooldown, Relay must stagger into DefenseCharge rather than re-pulsing immediately
            bool enteredDefense = false;
            bool enteredPulse = false;
            for (int i = 0; i < 60; i++)
            {
                blackoutBreak.Step(player, true);
                if (blackoutBreak.Relay.RelayCurrentPhase == RelayPhase.DefenseCharge)
                {
                    enteredDefense = true;
                    break;
                }
                if (blackoutBreak.Relay.RelayCurrentPhase == RelayPhase.AmberPulse)
                {
                    enteredPulse = true;
                    break;
                }
            }
            Assert.IsTrue(enteredDefense, "post-blackout stun recovery must stagger into DefenseCharge");
            Assert.IsFalse(enteredPulse, "post-blackout stun recovery must not chain straight into AmberPulse");
        }

        private static void AssertValidRelay(EnemyEntity relay)
        {
            Assert.IsFalse(float.IsNaN(relay.Telegraph) || float.IsInfinity(relay.Telegraph), "Telegraph must be finite");
            Assert.GreaterOrEqual(relay.Telegraph, 0f);
            Assert.LessOrEqual(relay.Telegraph, 1f);
            Assert.IsFalse(float.IsNaN(relay.X) || float.IsNaN(relay.Y));
            Assert.IsTrue(relay.Facing == 1 || relay.Facing == -1);
        }
    }
}
