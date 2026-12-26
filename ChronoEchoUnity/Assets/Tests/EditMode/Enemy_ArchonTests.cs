using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Enemy_ArchonTests
    {
        private struct SpawnedBullet
        {
            public float X;
            public float Y;
            public float Vx;
            public float Vy;
            public BulletOwner Owner;
            public float Radius;
        }

        private static BossUpdateContext MakeContext(
            LevelData level,
            float playerCenterX,
            float playerCenterY,
            bool playerAlive,
            List<GameEvent> events,
            List<SpawnedBullet> bullets)
        {
            const float pw = 18f;
            const float ph = 30f;
            return new BossUpdateContext
            {
                Level = level,
                ExtraSolids = Array.Empty<SolidRect>(),
                PlayerRect = new RectF(playerCenterX - pw * 0.5f, playerCenterY - ph * 0.5f, pw, ph),
                PlayerAlive = playerAlive,
                Events = events,
                SpawnBullet = (x, y, vx, vy, owner, radius) =>
                {
                    bullets.Add(new SpawnedBullet
                    {
                        X = x,
                        Y = y,
                        Vx = vx,
                        Vy = vy,
                        Owner = owner,
                        Radius = radius,
                    });
                },
            };
        }

        private static LevelData BuildStage4()
        {
            return MapLibrary.Build("stage-4");
        }

        private static BossArchon CreateStage4Boss(LevelData level, bool enhanced = false)
        {
            Assert.IsNotNull(level.Boss);
            return new BossArchon(level.Boss) { Enhanced = enhanced };
        }

        private static uint ComputeBossHash(BossArchon boss)
        {
            Fnv1aHasher h = new Fnv1aHasher();
            boss.HashInto(h);
            return h.Digest();
        }

        private static void StepBoss(
            BossArchon boss,
            LevelData level,
            float px,
            float py,
            List<GameEvent> events,
            List<SpawnedBullet> bullets,
            bool playerAlive = true)
        {
            boss.Update(MakeContext(level, px, py, playerAlive, events, bullets));
        }

        private static int AdvanceUntilState(
            BossArchon boss,
            LevelData level,
            BossState target,
            float px,
            float py,
            List<GameEvent> events,
            List<SpawnedBullet> bullets,
            int maxTicks = 600)
        {
            for (int t = 1; t <= maxTicks; t++)
            {
                StepBoss(boss, level, px, py, events, bullets);
                if (boss.State == target)
                {
                    return t;
                }
            }
            Assert.Fail("Boss did not reach state " + target + " within " + maxTicks + " ticks (current=" + boss.State + ").");
            return -1;
        }

        private static void EnterPhase2AndWaitTransition(
            BossArchon boss,
            LevelData level,
            float px,
            float py,
            List<GameEvent> events,
            List<SpawnedBullet> bullets)
        {
            // Advance past intro first so state transitions match combat
            AdvanceUntilState(boss, level, BossState.Idle, px, py, events, bullets, 120);

            BossDamageResult r1 = boss.Damage(10, boss.GetCenter().X - 40f, false, events);
            Assert.AreEqual(10, r1.Dealt);
            Assert.AreEqual(14, boss.Hp);
            Assert.IsFalse(r1.PhaseChanged);

            // Wait normal invuln (8 ticks)
            for (int i = 0; i < 8; i++)
            {
                StepBoss(boss, level, px, py, events, bullets);
            }

            BossDamageResult r2 = boss.Damage(2, boss.GetCenter().X - 40f, false, events);
            Assert.AreEqual(2, r2.Dealt);
            Assert.AreEqual(12, boss.Hp);
            Assert.IsTrue(r2.PhaseChanged);
            Assert.AreEqual(2, boss.Phase);
            Assert.IsTrue(boss.IsPhaseTransitioning);
            Assert.AreEqual(120, boss.PhaseTransitionTicksRemaining);
            Assert.IsTrue(boss.ShieldActive);

            for (int i = 0; i < 120; i++)
            {
                StepBoss(boss, level, px, py, events, bullets);
            }
            Assert.IsFalse(boss.IsPhaseTransitioning);
            Assert.IsTrue(boss.ShieldActive);
        }

        [Test]
        public void Stage4ArenaIntegrationAndPhase1TelegraphTimings()
        {
            LevelData level = BuildStage4();
            Assert.IsNotNull(level.Boss);
            Assert.AreEqual("archon-0", level.Boss.Id);
            Assert.AreEqual(2, level.Boss.ArenaLeftTx);
            Assert.AreEqual(37, level.Boss.ArenaRightTx);

            BossArchon boss = CreateStage4Boss(level);
            Assert.AreEqual(24, boss.MaxHp);
            Assert.AreEqual(24, boss.Hp);
            Assert.AreEqual(1, boss.Phase);
            Assert.AreEqual(64f, boss.ArenaLeftPx, 0.01f);
            Assert.AreEqual(1216f, boss.ArenaRightPx, 0.01f);
            Assert.AreEqual(BossState.Intro, boss.State);

            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            // Opening at mid-range (~240px left): Intro(60) -> Idle(48) -> TelegraphLance(62)
            float px = boss.GetCenter().X - 240f;
            float py = boss.GetCenter().Y + 12f;

            int introTicks = AdvanceUntilState(boss, level, BossState.Idle, px, py, events, bullets, 120);
            Assert.AreEqual(60, introTicks, "Intro should last 60 ticks.");

            AdvanceUntilState(boss, level, BossState.TelegraphLance, px, py, events, bullets, 120);
            Assert.AreEqual("lance", boss.LastMoveName);

            int lanceTelegraphTicks = 0;
            bool sawUnlocked = false;
            bool sawLocked = false;
            for (int t = 1; t <= 120; t++)
            {
                // Move player across Boss after tick 45 (past 65% lock point = tick 40)
                float currentPx = t <= 45 ? boss.GetCenter().X - 200f : boss.GetCenter().X + 200f;
                StepBoss(boss, level, currentPx, py, events, bullets);
                lanceTelegraphTicks++;
                if (boss.State == BossState.TelegraphLance)
                {
                    if (!boss.IsDirectionLocked) sawUnlocked = true;
                    else sawLocked = true;
                    if (t > 45)
                    {
                        Assert.AreEqual(-1, boss.Facing, "Lance facing must remain locked after 65% telegraph.");
                    }
                }
                if (boss.State == BossState.LanceLunge)
                {
                    break;
                }
            }
            Assert.AreEqual(BossState.LanceLunge, boss.State);
            Assert.AreEqual(62, lanceTelegraphTicks, "Phase 1 lance pull-back telegraph should be 62 ticks.");
            Assert.IsTrue(sawUnlocked && sawLocked);

            // Finish lance lunge -> Idle -> TelegraphVolley (78 ticks)
            AdvanceUntilState(boss, level, BossState.Idle, px, py, events, bullets, 120);
            AdvanceUntilState(boss, level, BossState.TelegraphVolley, boss.GetCenter().X - 240f, py, events, bullets, 120);
            Assert.AreEqual("volley", boss.LastMoveName);
            Assert.AreEqual("lance", boss.SecondLastMoveName);

            int volleyTelegraphTicks = 0;
            for (int t = 1; t <= 120; t++)
            {
                StepBoss(boss, level, boss.GetCenter().X - 240f, py, events, bullets);
                volleyTelegraphTicks++;
                if (boss.State == BossState.VolleyFire)
                {
                    break;
                }
            }
            Assert.AreEqual(BossState.VolleyFire, boss.State);
            Assert.AreEqual(78, volleyTelegraphTicks, "Phase 1 volley fan telegraph should be 78 ticks.");
            StepBoss(boss, level, boss.GetCenter().X - 240f, py, events, bullets);
            Assert.AreEqual(3, bullets.Count, "Phase 1 volley should emit 3 fan bolts.");
        }

        [Test]
        public void LanceParryTriggersStaggerAndPreventsDoubleParry()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            float px = boss.GetCenter().X - 220f;
            float py = boss.GetCenter().Y + 10f;
            AdvanceUntilState(boss, level, BossState.LanceLunge, px, py, events, bullets, 300);

            Assert.IsTrue(boss.IsLanceLunging());
            Assert.IsTrue(boss.IsHazardousContact());
            int preParryFacing = boss.Facing;

            // Cannot parry during non-lunge later; first parry succeeds
            Assert.IsTrue(boss.ParryLance(events));
            Assert.AreEqual(BossState.Stagger, boss.State);
            Assert.AreEqual(264, boss.StaggerTicks);
            Assert.IsFalse(boss.IsLanceLunging());
            Assert.IsFalse(boss.IsHazardousContact());
            Assert.AreEqual(-preParryFacing * 160f, boss.Vx, 0.01f);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.BossStagger));

            // Second immediate parry call returns false (no double stagger)
            int staggerEventsBefore = events.FindAll(e => e.Type == GameEventType.BossStagger).Count;
            Assert.IsFalse(boss.ParryLance(events));
            Assert.AreEqual(staggerEventsBefore, events.FindAll(e => e.Type == GameEventType.BossStagger).Count);

            // Stagger window completes cleanly after 264 ticks
            for (int i = 0; i < 264; i++)
            {
                StepBoss(boss, level, px, py, events, bullets);
            }
            Assert.AreEqual(BossState.Idle, boss.State);
            Assert.AreEqual(0, boss.StaggerTicks);
        }

        [Test]
        public void Phase2AegisBlocksFrontFlankBreaksAndRestoresAfterStagger()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            float px = boss.GetCenter().X - 200f;
            float py = boss.GetCenter().Y + 10f;
            EnterPhase2AndWaitTransition(boss, level, px, py, events, bullets);

            Assert.AreEqual(-1, boss.Facing);
            Assert.IsTrue(boss.ShieldActive);

            // Frontal slash blocked by Aegis
            BossDamageResult block = boss.Damage(1, boss.GetCenter().X - 60f, false, events);
            Assert.IsTrue(block.Blocked);
            Assert.AreEqual(0, block.Dealt);
            Assert.IsFalse(block.ShieldBroken);
            Assert.IsTrue(boss.ShieldActive);
            Assert.AreEqual(12, boss.Hp);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.ShieldBlock));

            // Flank / cross-behind hit shatters Aegis and grants full 264-tick stagger punish window
            BossDamageResult flank = boss.Damage(1, boss.GetCenter().X + 60f, false, events);
            Assert.IsFalse(flank.Blocked);
            Assert.IsTrue(flank.ShieldBroken);
            Assert.IsTrue(flank.Staggered);
            Assert.AreEqual(1, flank.Dealt);
            Assert.AreEqual(11, boss.Hp);
            Assert.IsFalse(boss.ShieldActive);
            Assert.AreEqual(BossState.Stagger, boss.State);
            Assert.AreEqual(264, boss.StaggerTicks);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.ShieldBreak));
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.BossStagger));

            // After stagger ends, Phase 2 Aegis restores
            for (int i = 0; i < 264; i++)
            {
                StepBoss(boss, level, px, py, events, bullets);
            }
            Assert.AreEqual(BossState.Idle, boss.State);
            Assert.IsTrue(boss.ShieldActive);
        }

        [Test]
        public void PhaseTransitionPause120TicksBlocksStackedAndEchoHits()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            float px = boss.GetCenter().X - 180f;
            float py = boss.GetCenter().Y + 10f;
            AdvanceUntilState(boss, level, BossState.Idle, px, py, events, bullets, 120);

            // Bring Hp to 13
            Assert.AreEqual(11, boss.Damage(11, boss.GetCenter().X - 40f, false, events).Dealt);
            for (int i = 0; i < 8; i++) StepBoss(boss, level, px, py, events, bullets);
            Assert.AreEqual(13, boss.Hp);

            // Charged 3-damage strike crossing threshold caps Hp at 12 (no phase overflow stacking)
            BossDamageResult trans = boss.Damage(3, boss.GetCenter().X - 40f, false, events);
            Assert.AreEqual(1, trans.Dealt, "Phase transition hit should cap overflow at Hp=12.");
            Assert.AreEqual(12, boss.Hp);
            Assert.AreEqual(2, boss.Phase);
            Assert.IsTrue(trans.PhaseChanged);
            Assert.IsTrue(boss.IsPhaseTransitioning);
            Assert.AreEqual(120, boss.PhaseTransitionTicksRemaining);
            Assert.IsTrue(boss.ShieldActive);

            // Same-tick rapid follow-up attacks: frontal, rear flank, and parried bullet / echo cross-strike
            BossDamageResult followFront = boss.Damage(2, boss.GetCenter().X - 40f, false, events);
            BossDamageResult followFlank = boss.Damage(2, boss.GetCenter().X + 40f, false, events);
            BossDamageResult followSync = boss.Damage(3, boss.GetCenter().X + 40f, true, events);

            Assert.AreEqual(0, followFront.Dealt);
            Assert.AreEqual(0, followFlank.Dealt);
            Assert.AreEqual(0, followSync.Dealt);
            Assert.IsFalse(followFlank.ShieldBroken);
            Assert.IsFalse(followSync.ShieldBroken);
            Assert.IsFalse(followSync.Staggered);
            Assert.AreEqual(12, boss.Hp);
            Assert.IsTrue(boss.ShieldActive);

            // Still protected at tick 119
            for (int i = 0; i < 119; i++)
            {
                StepBoss(boss, level, px, py, events, bullets);
            }
            Assert.IsTrue(boss.IsPhaseTransitioning);
            Assert.AreEqual(1, boss.PhaseTransitionTicksRemaining);
            Assert.IsFalse(boss.IsHazardousContact());
            Assert.AreEqual(0, boss.Damage(3, boss.GetCenter().X + 40f, true, events).Dealt);
            Assert.AreEqual(12, boss.Hp);

            // Tick 120 completes transition; shield now actively blocks frontal hits
            StepBoss(boss, level, px, py, events, bullets);
            Assert.IsFalse(boss.IsPhaseTransitioning);
            Assert.IsTrue(boss.ShieldActive);
            BossDamageResult postTransBlock = boss.Damage(1, boss.GetCenter().X - 40f, false, events);
            Assert.IsTrue(postTransBlock.Blocked);
            Assert.AreEqual(0, postTransBlock.Dealt);

            Assert.AreEqual(1, events.FindAll(e => e.Type == GameEventType.BossPhase2).Count);
        }

        [Test]
        public void RapidDoubleHitAndParriedBulletsDoNotDoubleBreakOrReStagger()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            float px = boss.GetCenter().X - 200f;
            float py = boss.GetCenter().Y + 10f;
            EnterPhase2AndWaitTransition(boss, level, px, py, events, bullets);

            // Two parried bullets break Aegis and enter stagger
            BossDamageResult p1 = boss.Damage(2, boss.GetCenter().X - 80f, true, events);
            Assert.IsFalse(p1.ShieldBroken);
            Assert.IsFalse(p1.Staggered);
            Assert.IsTrue(boss.ShieldActive);

            BossDamageResult p2 = boss.Damage(2, boss.GetCenter().X - 80f, true, events);
            Assert.IsTrue(p2.ShieldBroken);
            Assert.IsTrue(p2.Staggered);
            Assert.IsFalse(boss.ShieldActive);
            Assert.AreEqual(BossState.Stagger, boss.State);
            Assert.AreEqual(264, boss.StaggerTicks);

            // Step 40 ticks into stagger, then land rapid parried bullets: must NOT re-trigger stagger or reset timer
            for (int i = 0; i < 40; i++)
            {
                StepBoss(boss, level, px, py, events, bullets);
            }
            int remainingBefore = boss.StaggerTicks;
            BossDamageResult p3 = boss.Damage(2, boss.GetCenter().X + 60f, true, events);
            Assert.IsFalse(p3.ShieldBroken);
            Assert.IsFalse(p3.Staggered);
            Assert.AreEqual(remainingBefore, boss.StaggerTicks);
            Assert.AreEqual(1, events.FindAll(e => e.Type == GameEventType.ShieldBreak).Count);
            Assert.AreEqual(1, events.FindAll(e => e.Type == GameEventType.BossStagger).Count);
        }

        [Test]
        public void Phase2RhythmAndVolleySpreadDifferFromPhase1()
        {
            LevelData level = BuildStage4();
            BossArchon bossNormal = CreateStage4Boss(level, enhanced: false);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            // Far range on the right (+380px) encourages Volley first in P2 and avoids +/-pi atan2 wrap
            float px = bossNormal.GetCenter().X + 380f;
            float py = bossNormal.GetCenter().Y + 10f;
            EnterPhase2AndWaitTransition(bossNormal, level, px, py, events, bullets);

            // First P2 move at far range should be Volley with 60-tick telegraph and 5 bolts
            AdvanceUntilState(bossNormal, level, BossState.TelegraphVolley, px, py, events, bullets, 120);
            int p2VolleyTelegraph = 0;
            for (int t = 1; t <= 120; t++)
            {
                StepBoss(bossNormal, level, px, py, events, bullets);
                p2VolleyTelegraph++;
                if (bossNormal.State == BossState.VolleyFire) break;
            }
            Assert.AreEqual(60, p2VolleyTelegraph, "Phase 2 volley telegraph should be 60 ticks.");
            StepBoss(bossNormal, level, px, py, events, bullets);
            Assert.AreEqual(5, bullets.Count, "Phase 2 non-enhanced volley should fire 5 bolts.");

            // Record first P2 volley center bias relative to aim, then verify second P2 volley flips +/-5°
            float aim1 = (float)Math.Atan2(py - bossNormal.GetCenter().Y, px - bossNormal.GetCenter().X);
            float bias1 = (float)Math.Atan2(bullets[2].Vy, bullets[2].Vx) - aim1;
            bullets.Clear();

            AdvanceUntilState(bossNormal, level, BossState.Idle, px, py, events, bullets, 120);
            AdvanceUntilState(bossNormal, level, BossState.VolleyFire, px, py, events, bullets, 400);
            float aim2 = (float)Math.Atan2(py - bossNormal.GetCenter().Y, px - bossNormal.GetCenter().X);
            StepBoss(bossNormal, level, px, py, events, bullets);
            Assert.AreEqual(5, bullets.Count);
            float bias2 = (float)Math.Atan2(bullets[2].Vy, bullets[2].Vx) - aim2;
            Assert.AreEqual(5f * (float)(Math.PI / 180.0), bias1, 0.03f, "First P2 volley should apply +5 deg bias.");
            Assert.AreEqual(-5f * (float)(Math.PI / 180.0), bias2, 0.03f, "Second P2 volley should flip to -5 deg bias.");

            // Enhanced (Chapter) mode P2 spawns extra center ring bullet (6 total)
            BossArchon bossEnhanced = CreateStage4Boss(level, enhanced: true);
            List<GameEvent> evEnh = new List<GameEvent>();
            List<SpawnedBullet> bulEnh = new List<SpawnedBullet>();
            EnterPhase2AndWaitTransition(bossEnhanced, level, px, py, evEnh, bulEnh);
            AdvanceUntilState(bossEnhanced, level, BossState.VolleyFire, px, py, evEnh, bulEnh, 240);
            StepBoss(bossEnhanced, level, px, py, evEnh, bulEnh);
            Assert.AreEqual(6, bulEnh.Count, "Phase 2 Enhanced volley should include trailing ring bullet.");
        }

        [Test]
        public void ManualDefeatStateAndStage4CalibrationGateHold()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            BossDamageResult kill = boss.Damage(30, boss.GetCenter().X - 40f, false, events);
            Assert.IsTrue(kill.Killed);
            Assert.IsFalse(boss.Active);
            Assert.IsFalse(boss.Alive);
            Assert.AreEqual(BossState.Dead, boss.State);
            Assert.AreEqual(0, boss.Hp);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.BossDie));

            // Subsequent ticks keep dead state inert
            StepBoss(boss, level, 400f, 400f, events, bullets);
            Assert.IsFalse(boss.Active);
            Assert.IsFalse(boss.Alive);
            Assert.AreEqual(BossState.Dead, boss.State);
            Assert.AreEqual(0f, boss.Vx, 0.001f);
            Assert.AreEqual(0f, boss.Vy, 0.001f);

            // Stage-4 AwaitCalibration gate blocks goal clear even after boss dies
            GameEngine engine = new GameEngine(BuildStage4(), GameConstants.DefaultSeed, GameMode.Playing);
            GameWorld world = engine.GetWorld();
            world.AwaitCalibration = true;
            world.Boss.Damage(99, world.Boss.GetCenter().X - 30f, false, new List<GameEvent>());
            Assert.IsFalse(world.Boss.Alive);
            Assert.IsFalse(world.Boss.Active);
            Assert.IsFalse(world.ToWorldView().GoalReady, "Goal must stay locked until manual calibration finishes.");

            world.Player.Reset(36f * GameConstants.TileSize, 13f * GameConstants.TileSize);
            engine.Tick(GameConstants.FixedDt, _ => InputFrame.CreateEmpty(world.Tick));
            Assert.IsFalse(world.Cleared, "Reaching goal before manual calibration must NOT clear stage-4.");

            world.AwaitCalibration = false;
            Assert.IsTrue(world.ToWorldView().GoalReady, "Goal unlocks after manual calibration.");
        }

        [Test]
        public void DeterminismHashMatchesReplayAndTracksNewState()
        {
            uint RunScript(bool triggerCornerStart)
            {
                LevelData level = BuildStage4();
                BossArchon boss = CreateStage4Boss(level);
                if (triggerCornerStart)
                {
                    boss.X = boss.ArenaLeftPx + 8f;
                }
                List<GameEvent> events = new List<GameEvent>();
                List<SpawnedBullet> bullets = new List<SpawnedBullet>();

                for (int t = 0; t < 1200; t++)
                {
                    float px = 220f + (float)Math.Sin(t * 0.025) * 320f + 360f;
                    float py = boss.GetCenter().Y + (t % 300 < 90 ? -120f : 10f);
                    if (t == 200) boss.Damage(6, boss.GetCenter().X - 40f, false, events);
                    if (t == 320) boss.Damage(6, boss.GetCenter().X - 40f, false, events);
                    if (t == 600) boss.Damage(2, boss.GetCenter().X + 40f, false, events); // flank break in P2
                    if (boss.IsLanceLunging() && t % 200 == 0) boss.ParryLance(events);
                    StepBoss(boss, level, px, py, events, bullets);
                }
                return ComputeBossHash(boss);
            }

            uint h1 = RunScript(false);
            uint h2 = RunScript(false);
            uint hCorner = RunScript(true);

            Assert.AreEqual(h1, h2, "Identical replay must produce identical BossArchon FNV-1a hash.");
            Assert.AreNotEqual(h1, hCorner, "Different spatial/decision history must change BossArchon hash.");
        }

        [Test]
        public void Trajectory_StationaryPlayer_ProgressesCleanly()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            float px = 4.5f * GameConstants.TileSize; // spawn X
            float py = 13.0f * GameConstants.TileSize;
            AssertTrajectoryHealthy("Stationary", boss, level, 2400, t => (px, py), events, bullets);
        }

        [Test]
        public void Trajectory_ContinuousRetreat_RecoversAndPursues()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            AssertTrajectoryHealthy("ContinuousRetreat", boss, level, 2400, t =>
            {
                float px = Math.Max(boss.ArenaLeftPx + 20f, 800f - t * 0.6f);
                return (px, 13.0f * GameConstants.TileSize);
            }, events, bullets);
        }

        [Test]
        public void Trajectory_JumpOverhead_TracksLocksAndNeverLoops()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            int side = -1;
            AssertTrajectoryHealthy("JumpOverhead", boss, level, 2400, t =>
            {
                if (t % 90 == 0) side = -side;
                float phase = (t % 90) / 90f;
                float bcx = boss.GetCenter().X;
                float px = bcx + side * (phase * 180f - 90f);
                px = Math.Max(boss.ArenaLeftPx + 24f, Math.Min(boss.ArenaRightPx - 24f, px));
                float arc = (float)Math.Sin(phase * Math.PI) * 140f;
                float py = 13.0f * GameConstants.TileSize - arc;
                return (px, py);
            }, events, bullets);
        }

        [Test]
        public void Trajectory_RepeatedEdgeHugging_NoCornerInfiniteLoop()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            // Start right near left corner to stress corner recovery immediately
            boss.X = boss.ArenaLeftPx;
            AssertTrajectoryHealthy("RepeatedEdgeHugging", boss, level, 2400, t =>
            {
                bool leftEdge = ((t / 240) % 2) == 0;
                float px = leftEdge ? boss.ArenaLeftPx + 18f : boss.ArenaRightPx - 18f;
                return (px, 13.0f * GameConstants.TileSize);
            }, events, bullets);
        }

        private static void AssertTrajectoryHealthy(
            string label,
            BossArchon boss,
            LevelData level,
            int totalTicks,
            Func<int, (float px, float py)> playerPos,
            List<GameEvent> events,
            List<SpawnedBullet> bullets)
        {
            float maxX = boss.ArenaRightPx - boss.W;
            int lanceCount = 0;
            int volleyCount = 0;
            int retreatEntries = 0;
            int consecutiveRetreat = 0;
            int maxConsecutiveRetreat = 0;
            int consecutiveIdleNonRetreat = 0;
            int maxConsecutiveIdle = 0;
            int sameMoveRun = 0;
            string prevMove = "none";
            bool wasRetreating = false;
            BossState prevState = boss.State;
            float minSeenX = boss.X;
            float maxSeenX = boss.X;

            for (int t = 0; t < totalTicks; t++)
            {
                (float px, float py) = playerPos(t);
                StepBoss(boss, level, px, py, events, bullets);

                Assert.GreaterOrEqual(boss.X, boss.ArenaLeftPx - 0.01f, label + ": out of bounds left at tick " + t);
                Assert.LessOrEqual(boss.X, maxX + 0.01f, label + ": out of bounds right at tick " + t);
                if (boss.X < minSeenX) minSeenX = boss.X;
                if (boss.X > maxSeenX) maxSeenX = boss.X;

                if (boss.IsCornerRetreating)
                {
                    if (!wasRetreating) retreatEntries++;
                    consecutiveRetreat++;
                    if (consecutiveRetreat > maxConsecutiveRetreat) maxConsecutiveRetreat = consecutiveRetreat;
                    consecutiveIdleNonRetreat = 0;
                }
                else
                {
                    consecutiveRetreat = 0;
                    if (boss.State == BossState.Idle && !boss.IsPhaseTransitioning)
                    {
                        consecutiveIdleNonRetreat++;
                        if (consecutiveIdleNonRetreat > maxConsecutiveIdle) maxConsecutiveIdle = consecutiveIdleNonRetreat;
                    }
                    else
                    {
                        consecutiveIdleNonRetreat = 0;
                    }
                }
                wasRetreating = boss.IsCornerRetreating;

                if (boss.State != prevState)
                {
                    if (boss.State == BossState.LanceLunge)
                    {
                        lanceCount++;
                        sameMoveRun = prevMove == "lance" ? sameMoveRun + 1 : 1;
                        prevMove = "lance";
                        Assert.LessOrEqual(sameMoveRun, 2, label + ": repeated Lance 3 times in a row.");
                    }
                    else if (boss.State == BossState.VolleyFire)
                    {
                        volleyCount++;
                        sameMoveRun = prevMove == "volley" ? sameMoveRun + 1 : 1;
                        prevMove = "volley";
                        Assert.LessOrEqual(sameMoveRun, 2, label + ": repeated Volley 3 times in a row.");
                    }
                    prevState = boss.State;
                }
            }

            TestContext.Out.WriteLine(string.Format(
                "[Trajectory:{0}] lance={1} volley={2} bullets={3} retreats={4} maxRetreatTicks={5} maxIdleTicks={6} x=[{7:F1},{8:F1}] hash={9}",
                label, lanceCount, volleyCount, bullets.Count, retreatEntries,
                maxConsecutiveRetreat, maxConsecutiveIdle, minSeenX, maxSeenX,
                ComputeBossHash(boss).ToString("x8")));

            Assert.GreaterOrEqual(lanceCount + volleyCount, 8, label + ": Boss stalled or looped without attacking enough.");
            Assert.Greater(lanceCount, 0, label + ": expected at least one LanceLunge.");
            Assert.Greater(volleyCount, 0, label + ": expected at least one VolleyFire.");
            Assert.LessOrEqual(maxConsecutiveRetreat, 48, label + ": corner retreat exceeded bounded max ticks.");
            Assert.LessOrEqual(maxConsecutiveIdle, 180, label + ": Boss stayed idle too long (possible stall).");
        }

        [Test]
        public void LegacyVsEnhanced_DivergenceAndKeyframesMatchContract()
        {
            LevelData legacyLevel = BuiltinLevels.GetStageById("stage-4");
            LevelData chapterLevel = MapLibrary.Build("stage-4");
            Assert.IsNotNull(legacyLevel);
            Assert.IsNotNull(chapterLevel);
            Assert.IsFalse(legacyLevel.Chapter, "Legacy BuiltinLevels stage-4 must have Chapter=false.");
            Assert.IsTrue(chapterLevel.Chapter, "Chapter MapLibrary stage-4 must have Chapter=true.");

            BossArchon bLegacy = CreateStage4Boss(legacyLevel, enhanced: false);
            BossArchon bEnhanced = CreateStage4Boss(chapterLevel, enhanced: true);
            List<GameEvent> evL = new List<GameEvent>();
            List<GameEvent> evE = new List<GameEvent>();
            List<SpawnedBullet> bulL = new List<SpawnedBullet>();
            List<SpawnedBullet> bulE = new List<SpawnedBullet>();

            // Fixed mid/far player X on the left keeps Boss away from corner margin (80px) after first lunge
            float px = 244f;
            float py = bLegacy.GetCenter().Y + 12f;

            int legacyLanceStart = -1, enhancedLanceStart = -1;
            int legacyLockTick = -1, enhancedLockTick = -1;
            int legacyLungeStart = -1, enhancedLungeStart = -1;
            int legacyLungeEnd = -1, enhancedLungeEnd = -1;
            int legacyVolleyStart = -1, enhancedVolleyStart = -1;
            int legacyVolleyFireStart = -1, enhancedVolleyFireStart = -1;
            int firstStateDivergeTick = -1;

            BossState prevL = bLegacy.State;
            BossState prevE = bEnhanced.State;

            for (int t = 1; t <= 400; t++)
            {
                StepBoss(bLegacy, legacyLevel, px, py, evL, bulL);
                StepBoss(bEnhanced, chapterLevel, px, py, evE, bulE);

                if (firstStateDivergeTick < 0 && bLegacy.State != bEnhanced.State)
                {
                    firstStateDivergeTick = t;
                }

                if (prevL != BossState.TelegraphLance && bLegacy.State == BossState.TelegraphLance) legacyLanceStart = t;
                if (prevE != BossState.TelegraphLance && bEnhanced.State == BossState.TelegraphLance) enhancedLanceStart = t;

                if (legacyLockTick < 0 && bLegacy.State == BossState.TelegraphLance && bLegacy.IsDirectionLocked) legacyLockTick = t;
                if (enhancedLockTick < 0 && bEnhanced.State == BossState.TelegraphLance && bEnhanced.IsDirectionLocked) enhancedLockTick = t;

                if (prevL != BossState.LanceLunge && bLegacy.State == BossState.LanceLunge) legacyLungeStart = t;
                if (prevE != BossState.LanceLunge && bEnhanced.State == BossState.LanceLunge) enhancedLungeStart = t;

                if (prevL == BossState.LanceLunge && bLegacy.State == BossState.Idle) legacyLungeEnd = t;
                if (prevE == BossState.LanceLunge && bEnhanced.State == BossState.Idle) enhancedLungeEnd = t;

                if (prevL != BossState.TelegraphVolley && bLegacy.State == BossState.TelegraphVolley) legacyVolleyStart = t;
                if (prevE != BossState.TelegraphVolley && bEnhanced.State == BossState.TelegraphVolley) enhancedVolleyStart = t;

                if (prevL != BossState.VolleyFire && bLegacy.State == BossState.VolleyFire) legacyVolleyFireStart = t;
                if (prevE != BossState.VolleyFire && bEnhanced.State == BossState.VolleyFire) enhancedVolleyFireStart = t;

                prevL = bLegacy.State;
                prevE = bEnhanced.State;
            }

            // Phase 1 Lance timing & 65% lock-in match identically across legacy and chapter modes
            Assert.AreEqual(108, legacyLanceStart, "Intro(60) + Idle(48) starts TelegraphLance at tick 108.");
            Assert.AreEqual(legacyLanceStart, enhancedLanceStart);
            Assert.AreEqual(149, legacyLockTick, "P1 Lance locks after tick 40 of telegraph (global tick 149).");
            Assert.AreEqual(legacyLockTick, enhancedLockTick);
            Assert.AreEqual(170, legacyLungeStart, "P1 Lance telegraph is 62 ticks (enters lunge at tick 170).");
            Assert.AreEqual(legacyLungeStart, enhancedLungeStart);
            Assert.AreEqual(218, legacyLungeEnd, "P1 Lance lunge lasts 48 ticks (ends at tick 218).");
            Assert.AreEqual(legacyLungeEnd, enhancedLungeEnd);

            // First behavioral divergence: Enhanced adds +22 extra recovery ticks after LanceLunge
            Assert.AreEqual(266, firstStateDivergeTick, "First state divergence occurs when Enhanced=false exits Idle at tick 266.");
            Assert.AreEqual(266, legacyVolleyStart);
            Assert.AreEqual(288, enhancedVolleyStart, "Enhanced=true delays next TelegraphVolley by +22 recovery ticks.");
            Assert.AreEqual(22, enhancedVolleyStart - legacyVolleyStart);

            // Phase 1 Volley telegraph is 78 ticks in both; Enhanced enlarges center bolt radius (6 -> 9)
            Assert.AreEqual(78, legacyVolleyFireStart - legacyVolleyStart);
            Assert.AreEqual(78, enhancedVolleyFireStart - enhancedVolleyStart);
            Assert.AreEqual(3, bulL.Count);
            Assert.AreEqual(3, bulE.Count);
            Assert.AreEqual(6f, bulL[1].Radius, 0.01f, "Legacy P1 center bolt radius should be 6px.");
            Assert.AreEqual(9f, bulE[1].Radius, 0.01f, "Enhanced P1 center ring bolt radius should be 9px.");

            // Phase 2 keyframes: Lance telegraph = 48 (lock at 32), Volley telegraph = 60 (lock at 43)
            BossArchon bP2Lance = CreateStage4Boss(chapterLevel, enhanced: true);
            List<GameEvent> evP2L = new List<GameEvent>();
            List<SpawnedBullet> bulP2L = new List<SpawnedBullet>();
            float p2CloseX = bP2Lance.GetCenter().X - 140f;
            EnterPhase2AndWaitTransition(bP2Lance, chapterLevel, p2CloseX, py, evP2L, bulP2L);
            AdvanceUntilState(bP2Lance, chapterLevel, BossState.TelegraphLance, p2CloseX, py, evP2L, bulP2L, 120);
            int p2LanceTeleTicks = 0;
            int p2LanceLockLocalTick = -1;
            for (int t = 1; t <= 80; t++)
            {
                StepBoss(bP2Lance, chapterLevel, p2CloseX, py, evP2L, bulP2L);
                p2LanceTeleTicks++;
                if (p2LanceLockLocalTick < 0 && bP2Lance.IsDirectionLocked) p2LanceLockLocalTick = t;
                if (bP2Lance.State == BossState.LanceLunge) break;
            }
            Assert.AreEqual(48, p2LanceTeleTicks, "Phase 2 lance telegraph should be 48 ticks.");
            Assert.AreEqual(32, p2LanceLockLocalTick, "Phase 2 lance should lock after floor(48*0.65)=31 ticks.");

            BossArchon bP2VolleyLeg = CreateStage4Boss(legacyLevel, enhanced: false);
            BossArchon bP2VolleyEnh = CreateStage4Boss(chapterLevel, enhanced: true);
            List<GameEvent> evP2VL = new List<GameEvent>();
            List<GameEvent> evP2VE = new List<GameEvent>();
            List<SpawnedBullet> bulP2VL = new List<SpawnedBullet>();
            List<SpawnedBullet> bulP2VE = new List<SpawnedBullet>();
            float p2FarX = bP2VolleyLeg.GetCenter().X + 380f;
            EnterPhase2AndWaitTransition(bP2VolleyLeg, legacyLevel, p2FarX, py, evP2VL, bulP2VL);
            EnterPhase2AndWaitTransition(bP2VolleyEnh, chapterLevel, p2FarX, py, evP2VE, bulP2VE);
            AdvanceUntilState(bP2VolleyLeg, legacyLevel, BossState.TelegraphVolley, p2FarX, py, evP2VL, bulP2VL, 120);
            AdvanceUntilState(bP2VolleyEnh, chapterLevel, BossState.TelegraphVolley, p2FarX, py, evP2VE, bulP2VE, 120);
            int p2VolleyTeleTicks = 0;
            int p2VolleyLockLocalTick = -1;
            for (int t = 1; t <= 90; t++)
            {
                StepBoss(bP2VolleyLeg, legacyLevel, p2FarX, py, evP2VL, bulP2VL);
                StepBoss(bP2VolleyEnh, chapterLevel, p2FarX, py, evP2VE, bulP2VE);
                p2VolleyTeleTicks++;
                if (p2VolleyLockLocalTick < 0 && bP2VolleyLeg.IsDirectionLocked) p2VolleyLockLocalTick = t;
                if (bP2VolleyLeg.State == BossState.VolleyFire) break;
            }
            Assert.AreEqual(60, p2VolleyTeleTicks, "Phase 2 volley telegraph should be 60 ticks.");
            Assert.AreEqual(43, p2VolleyLockLocalTick, "Phase 2 volley should lock after floor(60*0.70)=42 ticks.");
            StepBoss(bP2VolleyLeg, legacyLevel, p2FarX, py, evP2VL, bulP2VL);
            StepBoss(bP2VolleyEnh, chapterLevel, p2FarX, py, evP2VE, bulP2VE);
            Assert.AreEqual(5, bulP2VL.Count, "Legacy P2 volley emits 5 bolts.");
            Assert.AreEqual(6, bulP2VE.Count, "Enhanced P2 volley emits 5 fan bolts + 1 trailing center ring bolt.");
        }

        [Test]
        public void StandaloneStage4_EnhancedFalseAndClearGateContract()
        {
            LevelData legacy = BuiltinLevels.GetStageById("stage-4");
            GameEngine engine = new GameEngine(legacy, GameConstants.DefaultSeed, GameMode.Playing);
            GameWorld world = engine.GetWorld();

            Assert.IsFalse(world.Level.Chapter);
            Assert.IsNotNull(world.Boss);
            Assert.IsFalse(world.Boss.Enhanced, "Standalone stage-4 must run with Enhanced=false.");
            Assert.AreEqual(24, world.Boss.MaxHp);
            Assert.AreEqual(64f, world.Boss.ArenaLeftPx, 0.01f);
            Assert.AreEqual(1216f, world.Boss.ArenaRightPx, 0.01f);

            List<GameEvent> events = new List<GameEvent>();
            // Half-HP triggers 120-tick invulnerable phase transition pause + Aegis
            BossDamageResult p2 = world.Boss.Damage(15, world.Boss.GetCenter().X - 40f, false, events);
            Assert.IsTrue(p2.PhaseChanged);
            Assert.AreEqual(12, world.Boss.Hp);
            Assert.IsTrue(world.Boss.IsPhaseTransitioning);
            Assert.AreEqual(120, world.Boss.PhaseTransitionTicksRemaining);
            Assert.AreEqual(0, world.Boss.Damage(3, world.Boss.GetCenter().X + 40f, true, events).Dealt);

            for (int i = 0; i < 120; i++)
            {
                engine.Tick(GameConstants.FixedDt, _ => InputFrame.CreateEmpty(world.Tick));
            }
            Assert.IsFalse(world.Boss.IsPhaseTransitioning);
            Assert.IsTrue(world.Boss.ShieldActive);

            // Rear flank breaks shield and opens 264-tick stagger window
            BossDamageResult brk = world.Boss.Damage(1, world.Boss.GetCenter().X + 60f, false, events);
            Assert.IsTrue(brk.ShieldBroken);
            Assert.IsTrue(brk.Staggered);
            Assert.AreEqual(BossState.Stagger, world.Boss.State);
            Assert.AreEqual(264, world.Boss.StaggerTicks);

            // Lethal hit completes boss defeat and unlocks standalone goal without calibration gate
            BossDamageResult kill = world.Boss.Damage(11, world.Boss.GetCenter().X + 60f, false, events);
            Assert.IsTrue(kill.Killed);
            Assert.IsFalse(world.Boss.Alive);
            Assert.IsFalse(world.Boss.Active);
            Assert.AreEqual(BossState.Dead, world.Boss.State);
            Assert.IsTrue(world.ToWorldView().GoalReady, "Standalone stage-4 goal unlocks after boss defeat.");

            world.Player.Reset(36f * GameConstants.TileSize, 13f * GameConstants.TileSize);
            engine.Tick(GameConstants.FixedDt, _ => InputFrame.CreateEmpty(world.Tick));
            Assert.IsTrue(world.Cleared, "Standalone stage-4 remains cleanly clearable.");
        }

        [Test]
        public void NewSkills_BlinkCrossSlashAndOrbitalBarrageTriggerCleanly()
        {
            LevelData level = BuildStage4();
            BossArchon boss = CreateStage4Boss(level, enhanced: true);
            List<GameEvent> events = new List<GameEvent>();
            List<SpawnedBullet> bullets = new List<SpawnedBullet>();

            float px = boss.GetCenter().X + 360f;
            float py = boss.GetCenter().Y + 8f;
            EnterPhase2AndWaitTransition(boss, level, px, py, events, bullets);

            bool sawBlink = false;
            bool sawOrbital = false;
            bool sawSpiral = false;
            bool sawTriThrust = false;
            bool sawSweep = false;
            bool sawMirage = false;
            for (int t = 0; t < 4800; t++)
            {
                StepBoss(boss, level, px, py, events, bullets);
                if (boss.State == BossState.BlinkStrike) sawBlink = true;
                if (boss.State == BossState.OrbitalBarrage) sawOrbital = true;
                if (boss.State == BossState.SpiralNova) sawSpiral = true;
                if (boss.State == BossState.TriThrust) sawTriThrust = true;
                if (boss.State == BossState.SweepBeam) sawSweep = true;
                if (boss.State == BossState.MirageConverge) sawMirage = true;
                if (sawBlink && sawOrbital && sawSpiral && sawTriThrust && sawSweep && sawMirage &&
                    events.Exists(e => e.Id == "mirage_converge")) break;
            }

            Assert.IsTrue(sawOrbital, "ARCHON-0 Phase 2 must unleash Sanctum Orbital Barrage.");
            Assert.IsTrue(sawBlink, "ARCHON-0 Phase 2 must unleash Chrono Blink Cross-Slash.");
            Assert.IsTrue(sawSpiral, "ARCHON-0 Phase 2 must unleash Chrono Spiral Nova.");
            Assert.IsTrue(sawTriThrust, "ARCHON-0 Phase 2 must unleash Phantom Triple-Thrust.");
            Assert.IsTrue(sawSweep, "ARCHON-0 Phase 2 must unleash Judgment Twin-Sweep.");
            Assert.IsTrue(sawMirage, "ARCHON-0 Phase 2 must unleash Echo Mirage Convergence.");
            Assert.IsTrue(events.Exists(e => e.Id == "orbital"));
            Assert.IsTrue(events.Exists(e => e.Id == "blink_cross"));
            Assert.IsTrue(events.Exists(e => e.Id == "spiral_nova"));
            Assert.IsTrue(events.Exists(e => e.Id == "tri_thrust"));
            Assert.IsTrue(events.Exists(e => e.Id == "sweep_beam"));
            Assert.IsTrue(events.Exists(e => e.Id == "mirage_converge"));
        }
    }
}
