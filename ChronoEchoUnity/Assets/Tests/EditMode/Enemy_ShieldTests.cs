using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Enemy_ShieldTests
    {
        private const float Tile = GameConstants.TileSize;
        private const float PlayerW = GameConstants.PlayerW;
        private const float PlayerH = GameConstants.PlayerH;

        private static EnemyEntity CreateShield(int tx = 10, int ty = 11, int facing = 1, int patrolRange = 3, int tier = 0)
        {
            return new EnemyEntity(
                new EnemyDef
                {
                    Id = "test-shield",
                    Kind = EnemyKind.Shield,
                    Tx = tx,
                    Ty = ty,
                    Facing = facing,
                    PatrolRange = patrolRange,
                },
                tier);
        }

        private static EnemyUpdateContext CreateContext(LevelData level = null)
        {
            return new EnemyUpdateContext
            {
                Level = level ?? BuiltinLevels.CreateBlankEditableLevel(),
                ExtraSolids = Array.Empty<SolidRect>(),
                PlayerAlive = true,
                Events = new List<GameEvent>(),
                Rays = new List<RayDebug>(),
                SpawnBullet = delegate { },
            };
        }

        private static void StepWithOffset(EnemyEntity s, ref EnemyUpdateContext ctx, float dx, float dy = 0f)
        {
            float cx = s.X + s.W * 0.5f + dx;
            float footY = s.Y + s.H + dy;
            ctx.PlayerRect = new RectF(cx - PlayerW * 0.5f, footY - PlayerH, PlayerW, PlayerH);
            s.Update(ctx);
        }

        private static void StepWithWorldCenter(EnemyEntity s, ref EnemyUpdateContext ctx, float px, float pyFoot)
        {
            ctx.PlayerRect = new RectF(px - PlayerW * 0.5f, pyFoot - PlayerH, PlayerW, PlayerH);
            s.Update(ctx);
        }

        [Test]
        public void LowTierUsesOnlyBashWith42TickWindupAndLockedFacing()
        {
            EnemyEntity s = CreateShield(tier: 0);
            EnemyUpdateContext ctx = CreateContext();
            Assert.AreEqual(3, s.MaxHp);
            Assert.IsTrue(s.ShieldActive);

            // Mid-range player at low tier must NOT trigger Charge.
            for (int i = 0; i < 180; i++)
            {
                StepWithOffset(s, ref ctx, 120f);
                Assert.AreNotEqual(ShieldMove.Charge, s.ShieldAction, "Low tier must not charge.");
                Assert.LessOrEqual(s.X + s.W * 0.5f, s.HomeX + s.PatrolRangePx + 16.5f);
            }

            // Fresh close-range bash verification (42-tick windup + locked facing).
            s = CreateShield(tier: 0);
            ctx = CreateContext();
            int startWait = 0;
            while (s.State != EnemyState.Telegraph && startWait < 30)
            {
                StepWithOffset(s, ref ctx, 48f);
                startWait++;
            }
            Assert.AreEqual(EnemyState.Telegraph, s.State);
            Assert.AreEqual(ShieldMove.Bash, s.ShieldAction);
            int lockedFacing = s.Facing;

            // Player crosses behind during windup: windup must take 42 ticks and never flip facing.
            int windupTicks = 0;
            while (s.State == EnemyState.Telegraph && windupTicks < 80)
            {
                StepWithOffset(s, ref ctx, -60f);
                windupTicks++;
                Assert.AreEqual(lockedFacing, s.Facing, "Facing must stay locked during bash windup.");
            }
            Assert.AreEqual(42, windupTicks, "Bash windup must be exactly 42 ticks.");
            Assert.AreEqual(EnemyState.Lunge, s.State);

            int lungeTicks = 0;
            while (s.State == EnemyState.Lunge && lungeTicks < 40)
            {
                StepWithOffset(s, ref ctx, -60f);
                lungeTicks++;
                Assert.AreEqual(lockedFacing, s.Facing, "Facing must stay locked during bash lunge.");
            }
            Assert.AreEqual(EnemyState.Recover, s.State);

            int recoverTicks = 0;
            while (s.State == EnemyState.Recover && recoverTicks < 80)
            {
                StepWithOffset(s, ref ctx, -60f);
                recoverTicks++;
                Assert.AreEqual(lockedFacing, s.Facing, "Facing must stay locked during bash recovery.");
            }
            Assert.AreEqual(44, recoverTicks, "Low-tier bash recovery must leave a clear 44-tick punish window.");
        }

        [Test]
        public void MidTierCharge66TicksHitsWallFor80TickStaggerAndIsPunishable()
        {
            LevelData level = BuiltinLevels.CreateBlankEditableLevel();
            // Place a solid wall at tile (14, 11) -> left face at x = 448 (inside guard limit 336 + 112 = 448).
            level.Grid[11 * level.Width + 14] = (int)TileType.Solid;

            EnemyEntity s = CreateShield(tx: 10, ty: 11, facing: 1, patrolRange: 3, tier: 1);
            EnemyUpdateContext ctx = CreateContext(level);

            // Player stands in front of the wall at x = 424 (dx = +88 from HomeX = 336).
            int wait = 0;
            while (s.State != EnemyState.Telegraph && wait < 30)
            {
                StepWithWorldCenter(s, ref ctx, 424f, 12f * Tile);
                wait++;
            }
            Assert.AreEqual(EnemyState.Telegraph, s.State);
            Assert.AreEqual(ShieldMove.Charge, s.ShieldAction);
            int lockedFacing = s.Facing;

            // Bait charge: cross behind during windup.
            int windupTicks = 0;
            while (s.State == EnemyState.Telegraph && windupTicks < 100)
            {
                StepWithOffset(s, ref ctx, -60f);
                windupTicks++;
                Assert.AreEqual(lockedFacing, s.Facing, "Facing must stay locked during charge windup.");
            }
            Assert.AreEqual(66, windupTicks, "Charge windup must be exactly 66 ticks.");
            Assert.AreEqual(EnemyState.Lunge, s.State);

            // Rush straight into wall -> triggers 80-tick Wall-Slam Stagger.
            int rushTicks = 0;
            while (s.State == EnemyState.Lunge && rushTicks < 60)
            {
                StepWithOffset(s, ref ctx, -60f);
                rushTicks++;
                Assert.AreEqual(lockedFacing, s.Facing, "Facing must stay locked during charge rush.");
            }
            Assert.AreEqual(EnemyState.Stunned, s.State);
            Assert.AreEqual(ShieldMove.WallRecoil, s.ShieldAction);
            Assert.IsTrue(s.Stunned);
            Assert.IsFalse(s.ShieldActive, "Wall-slam stagger must drop shield guard.");
            Assert.IsFalse(s.IsHazardousContact(), "Wall-slam stagger must not deal contact damage.");

            // Punish hit from the FRONT during stagger deals 2x damage without blocking.
            EnemyDamageResult punish = s.Damage(1, ctx.Events, s.X + s.W + 12f, false);
            Assert.IsFalse(punish.Blocked);
            Assert.AreEqual(2, punish.Dealt);
            Assert.AreEqual(1, s.Hp);

            // Exact 80-tick stagger duration.
            int staggerTicks = 0;
            while (s.Stunned && staggerTicks < 120)
            {
                StepWithOffset(s, ref ctx, 60f);
                staggerTicks++;
            }
            Assert.AreEqual(80, staggerTicks, "Wall-slam stagger must last exactly 80 ticks.");
            Assert.IsFalse(s.Stunned);
            Assert.IsTrue(s.ShieldActive, "Shield must restore after stagger expires.");
            Assert.AreEqual(ShieldMove.None, s.ShieldAction);
        }

        [Test]
        public void BackstabAndParriedBulletBreakShieldFor240TickStun()
        {
            // Case 1: Frontal non-parried blocked; Echo backstab breaks shield -> 240-tick stun.
            EnemyEntity s = CreateShield(tier: 1);
            EnemyUpdateContext ctx = CreateContext();
            float frontX = s.X + s.W + 12f;
            float backX = s.X - 12f;

            EnemyDamageResult blocked = s.Damage(1, ctx.Events, frontX, false);
            Assert.IsTrue(blocked.Blocked);
            Assert.AreEqual(0, blocked.Dealt);
            Assert.IsTrue(s.ShieldActive);
            Assert.AreEqual(3, s.Hp);
            Assert.IsTrue(ctx.Events.Exists(e => e.Type == GameEventType.ShieldBlock));

            EnemyDamageResult backstab = s.Damage(1, ctx.Events, backX, false, fromEcho: true);
            Assert.IsTrue(backstab.ShieldBroken);
            Assert.AreEqual(2, backstab.Dealt);
            Assert.AreEqual(1, s.Hp);
            Assert.IsTrue(s.Stunned);
            Assert.IsFalse(s.ShieldActive);
            Assert.IsFalse(s.IsHazardousContact());
            Assert.IsTrue(ctx.Events.Exists(e => e.Type == GameEventType.ShieldBreak));

            int stunTicks = 0;
            while (s.Stunned && stunTicks < 300)
            {
                StepWithOffset(s, ref ctx, 80f);
                stunTicks++;
            }
            Assert.AreEqual(240, stunTicks, "Backstab shield break must stun for 240 ticks.");
            Assert.IsTrue(s.ShieldActive);

            // Case 2: Frontal parried bullet breaks shield -> 240-tick stun.
            EnemyEntity s2 = CreateShield(tier: 2);
            EnemyUpdateContext ctx2 = CreateContext();
            EnemyDamageResult parried = s2.Damage(1, ctx2.Events, s2.X + s2.W + 12f, isParriedBullet: true);
            Assert.IsTrue(parried.ShieldBroken);
            Assert.AreEqual(2, parried.Dealt);
            Assert.IsTrue(s2.Stunned);
            Assert.IsFalse(s2.ShieldActive);

            int stunTicks2 = 0;
            while (s2.Stunned && stunTicks2 < 300)
            {
                StepWithOffset(s2, ref ctx2, 80f);
                stunTicks2++;
            }
            Assert.AreEqual(240, stunTicks2, "Parried bullet shield break must stun for 240 ticks.");
            Assert.IsTrue(s2.ShieldActive);
        }

        [Test]
        public void LedgeStopDuringPatrolAlertAdvanceAndCharge()
        {
            // 1. Patrol stops at ledge (remove floor tiles tx >= 12).
            LevelData patrolLevel = BuiltinLevels.CreateBlankEditableLevel();
            for (int tx = 12; tx <= 15; tx++)
            {
                patrolLevel.Grid[12 * patrolLevel.Width + tx] = (int)TileType.Empty;
            }
            EnemyEntity patrol = CreateShield(tx: 10, ty: 11, facing: 1, patrolRange: 4, tier: 0);
            EnemyUpdateContext pCtx = CreateContext(patrolLevel);
            pCtx.PlayerAlive = false;
            for (int i = 0; i < 300; i++)
            {
                StepWithOffset(patrol, ref pCtx, 180f);
                Assert.AreEqual(12f * Tile, patrol.Y + patrol.H, 0.5f, "Patrol must not fall off ledge.");
                Assert.LessOrEqual(patrol.X + patrol.W, 12f * Tile + 1f, "Patrol must turn before ledge.");
            }

            // 2. Alert advance stops cleanly at ledge.
            EnemyEntity alert = CreateShield(tx: 10, ty: 11, facing: 1, patrolRange: 4, tier: 0);
            EnemyUpdateContext aCtx = CreateContext(patrolLevel);
            for (int i = 0; i < 240; i++)
            {
                StepWithWorldCenter(alert, ref aCtx, 14.5f * Tile, 12f * Tile);
                Assert.AreEqual(12f * Tile, alert.Y + alert.H, 0.5f, "Alert advance must not walk off ledge.");
                Assert.LessOrEqual(alert.X + alert.W, 12f * Tile + 1f);
            }

            // 3. Charge stops cleanly at ledge (remove floor tiles tx >= 13).
            LevelData chargeLevel = BuiltinLevels.CreateBlankEditableLevel();
            for (int tx = 13; tx <= 17; tx++)
            {
                chargeLevel.Grid[12 * chargeLevel.Width + tx] = (int)TileType.Empty;
            }
            EnemyEntity charger = CreateShield(tx: 9, ty: 11, facing: 1, patrolRange: 4, tier: 2);
            EnemyUpdateContext cCtx = CreateContext(chargeLevel);
            bool sawCharge = false;
            for (int i = 0; i < 240; i++)
            {
                StepWithWorldCenter(charger, ref cCtx, 13.8f * Tile, 12f * Tile);
                if (charger.ShieldAction == ShieldMove.Charge)
                {
                    sawCharge = true;
                }
                Assert.AreEqual(12f * Tile, charger.Y + charger.H, 0.5f, "Charge must stop at ledge without falling.");
                Assert.LessOrEqual(charger.X + charger.W, 13f * Tile + 1f, "Charge must never overshoot cliff edge.");
            }
            Assert.IsTrue(sawCharge, "Expected mid-tier Shield to initiate a charge toward player across pit.");

            // 4. Single-tile island: stands safely with zero facing jitter.
            LevelData island = BuiltinLevels.CreateBlankEditableLevel();
            island.Grid[12 * island.Width + 9] = (int)TileType.Empty;
            island.Grid[12 * island.Width + 11] = (int)TileType.Empty;
            EnemyEntity stranded = CreateShield(tx: 10, ty: 11, facing: 1, patrolRange: 3, tier: 0);
            EnemyUpdateContext iCtx = CreateContext(island);
            iCtx.PlayerAlive = false;
            int flips = 0;
            for (int i = 0; i < 120; i++)
            {
                int prev = stranded.Facing;
                StepWithOffset(stranded, ref iCtx, 0f);
                if (stranded.Facing != prev) flips++;
                Assert.AreEqual(12f * Tile, stranded.Y + stranded.H, 0.5f);
            }
            Assert.AreEqual(0, flips, "Single-tile island must not cause facing flip jitter.");
        }

        [TestCase(0, 30)]
        [TestCase(4, 14)]
        public void DelayedRearTurnPreventsFacingJitter(int tier, int expectedDelayTicks)
        {
            // 1. Rapid rear/front crossing (5 ticks behind, 5 ticks front) must NEVER flip facing.
            EnemyEntity s = CreateShield(facing: 1, tier: tier);
            EnemyUpdateContext ctx = CreateContext();
            int flips = 0;
            for (int i = 0; i < 200; i++)
            {
                int prev = s.Facing;
                float dx = (i / 5) % 2 == 0 ? -60f : 120f;
                StepWithOffset(s, ref ctx, dx, -64f); // keep slightly elevated so no attack commits
                if (s.Facing != prev) flips++;
            }
            Assert.AreEqual(0, flips, "Rapid crossing behind must not cause facing jitter.");

            // 2. Overhead oscillation inside deadzone must NEVER flip facing.
            s = CreateShield(facing: 1, tier: tier);
            ctx = CreateContext();
            flips = 0;
            for (int i = 0; i < 120; i++)
            {
                int prev = s.Facing;
                float dx = i % 2 == 0 ? -8f : 8f;
                StepWithOffset(s, ref ctx, dx, -60f);
                if (s.Facing != prev) flips++;
            }
            Assert.AreEqual(0, flips, "Overhead center oscillation must not cause facing jitter.");

            // 3. Sustained rear threat turns cleanly only after expectedDelayTicks.
            s = CreateShield(facing: 1, tier: tier);
            ctx = CreateContext();
            int ticksUntilTurn = 0;
            while (s.Facing == 1 && ticksUntilTurn < expectedDelayTicks + 20)
            {
                StepWithOffset(s, ref ctx, -60f, -64f);
                ticksUntilTurn++;
            }
            Assert.AreEqual(expectedDelayTicks, ticksUntilTurn, "Delayed turn duration mismatch for tier " + tier);
            Assert.AreEqual(-1, s.Facing);
        }

        [Test]
        public void HighTierConditionalChainStillKeepsRecoverWindow()
        {
            EnemyEntity s = CreateShield(facing: 1, tier: 4);
            EnemyUpdateContext ctx = CreateContext();

            // Prime grounded state and start Bash.
            int wait = 0;
            while (s.State != EnemyState.Telegraph && wait < 30)
            {
                StepWithOffset(s, ref ctx, 48f);
                wait++;
            }
            Assert.AreEqual(ShieldMove.Bash, s.ShieldAction);

            // Finish windup + lunge.
            int step = 0;
            while (s.State != EnemyState.Recover && step < 100)
            {
                StepWithOffset(s, ref ctx, 48f);
                step++;
            }
            Assert.AreEqual(EnemyState.Recover, s.State);

            // Player backs into mid-range during recovery.
            int recoverTicks = 0;
            while (s.State == EnemyState.Recover && recoverTicks < 80)
            {
                StepWithOffset(s, ref ctx, 100f);
                recoverTicks++;
            }
            Assert.AreEqual(32, recoverTicks, "Tier-4 bash recovery must still guarantee a 32-tick punish window.");

            // Follow-up Charge triggers briskly after shortened 20-tick chain cooldown.
            int ticksToCharge = 0;
            while (s.ShieldAction != ShieldMove.Charge && ticksToCharge < 40)
            {
                StepWithOffset(s, ref ctx, 100f);
                ticksToCharge++;
            }
            Assert.AreEqual(ShieldMove.Charge, s.ShieldAction, "Tier-4 should chain into Charge after bash recovery.");
            Assert.LessOrEqual(ticksToCharge, 25, "High-tier chain cooldown should beat base 48-tick cooldown.");
        }

        [Test]
        public void CoTestRoomsCanalStage3AndPendulumsGuardContractsHold()
        {
            // canal (tier 0) & stage-3 (tier 2) build and tick deterministically with Shields grounded & alive.
            LevelData canal = MapLibrary.Build("canal");
            Assert.IsTrue(canal.Enemies.Exists(e => e.Id == "sluice-guard" && e.Kind == EnemyKind.Shield));
            GameEngine canalEngine = new GameEngine(canal, GameConstants.DefaultSeed, GameMode.Playing);
            for (int i = 0; i < 240; i++)
            {
                canalEngine.Tick(GameConstants.FixedDt, t => InputFrame.CreateEmpty(t));
            }
            EnemyView sluiceGuard = FindEnemy(canalEngine.GetWorldView(), "sluice-guard");
            Assert.IsNotNull(sluiceGuard);
            Assert.AreEqual(3, sluiceGuard.MaxHp);
            Assert.IsTrue(sluiceGuard.Alive);
            Assert.IsTrue(sluiceGuard.ShieldActive);

            LevelData stage3 = MapLibrary.Build("stage-3");
            Assert.IsTrue(stage3.Enemies.Exists(e => e.Id == "s3-e1" && e.Kind == EnemyKind.Shield));
            Assert.IsTrue(stage3.Enemies.Exists(e => e.Id == "s3-e3" && e.Kind == EnemyKind.Shield));
            GameEngine s3Engine = new GameEngine(stage3, GameConstants.DefaultSeed, GameMode.Playing);
            for (int i = 0; i < 240; i++)
            {
                s3Engine.Tick(GameConstants.FixedDt, t => InputFrame.CreateEmpty(t));
            }
            EnemyView s3e3 = FindEnemy(s3Engine.GetWorldView(), "s3-e3");
            Assert.IsNotNull(s3e3);
            Assert.AreEqual(3, s3e3.MaxHp);
            Assert.IsTrue(s3e3.Alive);
            // s3-e3 stands on ledge (51..62, row 12) and must never fall off.
            Assert.AreEqual(12f * Tile, s3e3.Y + s3e3.H, 0.5f);

            // pendulums shaft-guard curb occlusion keeps right edge strictly < 74.0 tiles.
            LevelData pendulums = MapLibrary.Build("pendulums");
            EnemyDef def = pendulums.Enemies.Find(e => e.Id == "shaft-guard");
            Assert.IsNotNull(def);
            EnemyEntity shaftGuard = new EnemyEntity(def, ChapterRun.Zone("pendulums"));
            EnemyUpdateContext pCtx = CreateContext(pendulums);
            float maxRightTiles = 0f;
            for (int i = 0; i < 240; i++)
            {
                StepWithWorldCenter(shaftGuard, ref pCtx, 75.2f * Tile, 20f * Tile);
                float rightTiles = (shaftGuard.X + shaftGuard.W) / Tile;
                if (rightTiles > maxRightTiles) maxRightTiles = rightTiles;
            }
            Assert.Less(maxRightTiles, 74.0f, "shaft-guard must stay strictly west of pedestal bay (x=74..77).");
        }

        [Test]
        public void FourTrajectoriesStayBoundedWithNoInfiniteLoops()
        {
            // 1. Stationary player at mid-range (6 seconds / 720 ticks)
            EnemyEntity s1 = CreateShield(tier: 2);
            EnemyUpdateContext c1 = CreateContext();
            int attacks = 0;
            int flips = 0;
            for (int i = 0; i < 720; i++)
            {
                EnemyState prevState = s1.State;
                int prevFacing = s1.Facing;
                StepWithWorldCenter(s1, ref c1, s1.HomeX + 100f, 12f * Tile);
                if (prevState != EnemyState.Telegraph && s1.State == EnemyState.Telegraph) attacks++;
                if (s1.Facing != prevFacing) flips++;
                Assert.LessOrEqual(Math.Abs((s1.X + s1.W * 0.5f) - s1.HomeX), s1.PatrolRangePx + 17f);
            }
            Assert.GreaterOrEqual(attacks, 2);
            Assert.LessOrEqual(attacks, 6);
            Assert.LessOrEqual(flips, 4, "Stationary target may trigger delayed turnaround after overshoot, never jitter.");

            // 2. Continuous retreat: stops at guard line, returns to Patrol when player escapes AlertRangeX.
            EnemyEntity s2 = CreateShield(tier: 2);
            EnemyUpdateContext c2 = CreateContext();
            for (int i = 0; i < 600; i++)
            {
                float targetX = s2.HomeX + 140f + i * 0.35f;
                StepWithWorldCenter(s2, ref c2, targetX, 12f * Tile);
                Assert.LessOrEqual(s2.X + s2.W * 0.5f, s2.HomeX + s2.PatrolRangePx + 17f,
                    "Guard must never chase infinitely beyond guard zone.");
            }
            Assert.AreEqual(EnemyState.Patrol, s2.State, "Once player retreats beyond range, Shield resumes Patrol.");

            // 3. Jump overhead repeatedly (5 seconds / 600 ticks): grounded, minimal flips, no jitter.
            EnemyEntity s3 = CreateShield(tier: 2);
            EnemyUpdateContext c3 = CreateContext();
            flips = 0;
            for (int i = 0; i < 600; i++)
            {
                int prevFacing = s3.Facing;
                float phase = (i % 120) / 120f;
                float px = s3.HomeX + (float)Math.Cos(phase * Math.PI * 2.0) * 65f;
                float py = 12f * Tile - Math.Abs((float)Math.Sin(phase * Math.PI * 2.0)) * 56f;
                StepWithWorldCenter(s3, ref c3, px, py);
                if (s3.Facing != prevFacing) flips++;
                Assert.AreEqual(12f * Tile, s3.Y + s3.H, 0.5f);
            }
            Assert.LessOrEqual(flips, 10, "Jumping overhead must not cause rapid per-frame facing jitter.");

            // 4. Repeated wall/edge hugging (6 seconds / 720 ticks): no wall clip, no permanent lockup.
            LevelData walled = BuiltinLevels.CreateBlankEditableLevel();
            walled.Grid[11 * walled.Width + 14] = (int)TileType.Solid;
            EnemyEntity s4 = CreateShield(tx: 10, ty: 11, facing: 1, patrolRange: 3, tier: 2);
            EnemyUpdateContext c4 = CreateContext(walled);
            int maxConsecutiveStun = 0;
            int curStun = 0;
            int maxConsecutiveTelegraph = 0;
            int curTelegraph = 0;
            for (int i = 0; i < 720; i++)
            {
                float px = (i / 60) % 2 == 0 ? 430f : 380f;
                StepWithWorldCenter(s4, ref c4, px, 12f * Tile);
                Assert.LessOrEqual(s4.X + s4.W, 14f * Tile + 0.5f, "Must never clip through wall.");
                curStun = s4.Stunned ? curStun + 1 : 0;
                curTelegraph = s4.State == EnemyState.Telegraph ? curTelegraph + 1 : 0;
                if (curStun > maxConsecutiveStun) maxConsecutiveStun = curStun;
                if (curTelegraph > maxConsecutiveTelegraph) maxConsecutiveTelegraph = curTelegraph;
            }
            Assert.LessOrEqual(maxConsecutiveStun, 80, "Wall-slam stagger must always resolve in <= 80 ticks.");
            Assert.LessOrEqual(maxConsecutiveTelegraph, 66, "Telegraph must always resolve in <= 66 ticks.");
        }

        [Test]
        public void HighTier4ChargeWallSlamStaggerAndPostStaggerCooldown()
        {
            LevelData level = BuiltinLevels.CreateBlankEditableLevel();
            // Solid wall at tile (14, 11) -> left face at x = 448 (guard limit right = 336 + 96 + 16 = 448).
            level.Grid[11 * level.Width + 14] = (int)TileType.Solid;

            EnemyEntity s = CreateShield(tx: 10, ty: 11, facing: 1, patrolRange: 3, tier: 4);
            EnemyUpdateContext ctx = CreateContext(level);

            // Player stands in mid-range in front of the wall at x = 424 (dx = +88 from HomeX = 336).
            int wait = 0;
            while (s.State != EnemyState.Telegraph && wait < 30)
            {
                StepWithWorldCenter(s, ref ctx, 424f, 12f * Tile);
                wait++;
            }
            Assert.AreEqual(EnemyState.Telegraph, s.State);
            Assert.AreEqual(ShieldMove.Charge, s.ShieldAction);
            int lockedFacing = s.Facing;

            // Bait charge: player crosses behind during windup -> exact 66 ticks, locked facing.
            int windupTicks = 0;
            while (s.State == EnemyState.Telegraph && windupTicks < 100)
            {
                StepWithOffset(s, ref ctx, -60f);
                windupTicks++;
                Assert.AreEqual(lockedFacing, s.Facing, "Tier-4 facing must stay locked during charge windup.");
            }
            Assert.AreEqual(66, windupTicks, "Tier-4 charge windup must be exactly 66 ticks.");
            Assert.AreEqual(EnemyState.Lunge, s.State);

            // Tier-4 charge speed (318 px/s) slams into wall well before 42-tick cap -> 80-tick WallRecoil stagger.
            int rushTicks = 0;
            while (s.State == EnemyState.Lunge && rushTicks < 60)
            {
                StepWithOffset(s, ref ctx, -60f);
                rushTicks++;
                Assert.AreEqual(lockedFacing, s.Facing, "Tier-4 facing must stay locked during charge rush.");
            }
            Assert.Less(rushTicks, 42, "Tier-4 charge should slam the wall before expiring active frames.");
            Assert.AreEqual(EnemyState.Stunned, s.State);
            Assert.AreEqual(ShieldMove.WallRecoil, s.ShieldAction);
            Assert.IsTrue(s.Stunned);
            Assert.IsFalse(s.ShieldActive, "Tier-4 wall-slam stagger must drop shield guard.");
            Assert.IsFalse(s.IsHazardousContact(), "Tier-4 wall-slam stagger must not deal contact damage.");

            // Front punish during stagger deals 2x damage without resetting 80-tick timer.
            EnemyDamageResult punish = s.Damage(1, ctx.Events, s.X + s.W + 12f, false);
            Assert.IsFalse(punish.Blocked);
            Assert.AreEqual(2, punish.Dealt);
            Assert.AreEqual(1, s.Hp);

            int staggerTicks = 0;
            while (s.Stunned && staggerTicks < 120)
            {
                StepWithOffset(s, ref ctx, 60f);
                staggerTicks++;
            }
            Assert.AreEqual(80, staggerTicks, "Tier-4 wall-slam stagger must last exactly 80 ticks.");
            Assert.IsFalse(s.Stunned);
            Assert.IsTrue(s.ShieldActive, "Shield must restore after stagger expires.");
            Assert.AreEqual(ShieldMove.None, s.ShieldAction);

            // Post-stagger buffer cooldown (24 ticks) prevents instant re-attack.
            // Keep player in front on the open side of the wall so LOS is not blocked by the wall tile.
            int waitAfterStagger = 0;
            while (s.State != EnemyState.Telegraph && waitAfterStagger < 40)
            {
                StepWithOffset(s, ref ctx, 12f);
                waitAfterStagger++;
            }
            Assert.AreEqual(24, waitAfterStagger, "Wall-slam recovery must enforce a 24-tick buffer cooldown.");
            Assert.AreEqual(ShieldMove.Bash, s.ShieldAction);
        }

        [Test]
        public void HighTier4ComboFullRecoveryWindowsAndGroundedRearTurn()
        {
            EnemyEntity s = CreateShield(facing: 1, tier: 4);
            EnemyUpdateContext ctx = CreateContext();

            // 1. Trigger Bash at close range.
            int wait = 0;
            while (s.State != EnemyState.Telegraph && wait < 30)
            {
                StepWithOffset(s, ref ctx, 48f);
                wait++;
            }
            Assert.AreEqual(ShieldMove.Bash, s.ShieldAction);

            int bashWindup = 0;
            while (s.State == EnemyState.Telegraph && bashWindup < 80)
            {
                StepWithOffset(s, ref ctx, 48f);
                bashWindup++;
                Assert.AreEqual(1, s.Facing);
            }
            Assert.AreEqual(42, bashWindup);

            int bashLunge = 0;
            while (s.State == EnemyState.Lunge && bashLunge < 40)
            {
                StepWithOffset(s, ref ctx, 48f);
                bashLunge++;
                Assert.AreEqual(1, s.Facing);
            }
            Assert.AreEqual(14, bashLunge);
            Assert.AreEqual(EnemyState.Recover, s.State);

            // Player retreats into mid-range during bash recovery -> full 32-tick window preserved.
            int bashRecover = 0;
            while (s.State == EnemyState.Recover && bashRecover < 80)
            {
                StepWithOffset(s, ref ctx, 100f);
                bashRecover++;
                Assert.AreEqual(1, s.Facing);
            }
            Assert.AreEqual(32, bashRecover, "Tier-4 bash recovery must preserve full 32-tick punish window.");

            // Shortened 20-tick chain cooldown leads into Charge.
            int chainWait = 0;
            while (s.State != EnemyState.Telegraph && chainWait < 40)
            {
                StepWithOffset(s, ref ctx, 100f);
                chainWait++;
            }
            Assert.AreEqual(20, chainWait, "Tier-4 conditional chain cooldown must be exactly 20 ticks.");
            Assert.AreEqual(ShieldMove.Charge, s.ShieldAction);

            // Player crosses behind during Charge windup -> locked facing for 66 ticks.
            int chargeWindup = 0;
            while (s.State == EnemyState.Telegraph && chargeWindup < 100)
            {
                StepWithOffset(s, ref ctx, -60f);
                chargeWindup++;
                Assert.AreEqual(1, s.Facing, "Facing must stay locked during chained Charge windup.");
            }
            Assert.AreEqual(66, chargeWindup);

            // Lunge halts cleanly at guard line (never infinite chase) and enters 40-tick recovery.
            int chargeLunge = 0;
            while (s.State == EnemyState.Lunge && chargeLunge < 60)
            {
                StepWithOffset(s, ref ctx, -60f);
                chargeLunge++;
                Assert.AreEqual(1, s.Facing, "Facing must stay locked during chained Charge lunge.");
                Assert.LessOrEqual(s.X + s.W * 0.5f, s.HomeX + s.PatrolRangePx + 17f);
            }
            Assert.AreEqual(EnemyState.Recover, s.State);

            int chargeRecover = 0;
            while (s.State == EnemyState.Recover && chargeRecover < 80)
            {
                StepWithOffset(s, ref ctx, -60f);
                chargeRecover++;
                Assert.AreEqual(1, s.Facing, "Facing must stay locked during chained Charge recovery.");
            }
            Assert.AreEqual(40, chargeRecover, "Tier-4 charge recovery must preserve full 40-tick punish window.");

            // Grounded rear threat after combo still respects 14-tick delayed turn and 60-tick cooldown.
            int turnTicks = 0;
            while (s.Facing == 1 && turnTicks < 30)
            {
                StepWithOffset(s, ref ctx, -60f);
                turnTicks++;
                Assert.AreNotEqual(EnemyState.Telegraph, s.State, "Cooldown must hold during post-combo rear turn.");
            }
            Assert.AreEqual(14, turnTicks, "Tier-4 grounded rear turn must wait exactly 14 ticks.");
            Assert.AreEqual(-1, s.Facing);

            for (int i = 0; i < 30; i++)
            {
                StepWithOffset(s, ref ctx, -60f);
                Assert.AreNotEqual(EnemyState.Telegraph, s.State, "Tier-4 charge cooldown (60 ticks) must keep window open.");
            }
        }

        [Test]
        public void HighTier4OppositeSidePincerParryBreakAndLedgeStop()
        {
            // 1. Rapid opposite-side alternation (front Player vs rear Echo cadence) must not jitter facing.
            EnemyEntity pincer = CreateShield(facing: 1, tier: 4);
            EnemyUpdateContext ctx = CreateContext();
            int flips = 0;
            for (int i = 0; i < 160; i++)
            {
                int prev = pincer.Facing;
                float dx = (i / 5) % 2 == 0 ? 60f : -60f;
                StepWithOffset(pincer, ref ctx, dx, -64f);
                if (pincer.Facing != prev) flips++;
            }
            Assert.AreEqual(0, flips, "Tier-4 pincer alternation inside delay window must not jitter facing.");

            // 2. Player blocks on front while Echo backstabs from behind -> 240-tick ShieldBreak stun.
            pincer = CreateShield(facing: 1, tier: 4);
            ctx = CreateContext();
            EnemyDamageResult frontBlock = pincer.Damage(1, ctx.Events, pincer.X + pincer.W + 12f, isParriedBullet: false, fromEcho: false);
            Assert.IsTrue(frontBlock.Blocked);
            Assert.AreEqual(0, frontBlock.Dealt);
            Assert.IsTrue(pincer.ShieldActive);
            Assert.IsTrue(ctx.Events.Exists(e => e.Type == GameEventType.ShieldBlock));

            EnemyDamageResult echoBreak = pincer.Damage(1, ctx.Events, pincer.X - 12f, isParriedBullet: false, fromEcho: true);
            Assert.IsTrue(echoBreak.ShieldBroken);
            Assert.IsFalse(echoBreak.Blocked);
            Assert.AreEqual(2, echoBreak.Dealt);
            Assert.AreEqual(1, pincer.Hp);
            Assert.IsTrue(pincer.Stunned);
            Assert.IsFalse(pincer.ShieldActive);
            Assert.IsFalse(pincer.IsHazardousContact());
            Assert.IsTrue(ctx.Events.Exists(e => e.Type == GameEventType.ShieldBreak));
            Assert.IsTrue(ctx.Events.Exists(e => e.Type == GameEventType.EnemyHit && e.FromEcho));

            // Player stays in front during entire stun -> facing stays stable, stun lasts exact 240 ticks.
            int stunTicks = 0;
            while (pincer.Stunned && stunTicks < 300)
            {
                StepWithOffset(pincer, ref ctx, 50f);
                stunTicks++;
                Assert.AreEqual(1, pincer.Facing, "Facing must stay stable while stunned by Echo backstab.");
            }
            Assert.AreEqual(240, stunTicks, "Tier-4 Echo pincer backstab must stun for exactly 240 ticks.");
            Assert.IsTrue(pincer.ShieldActive);
            Assert.AreEqual(ShieldMove.None, pincer.ShieldAction);

            // 3. Frontal parried bullet interrupts active Charge telegraph for exact 240-tick stun.
            EnemyEntity parriedTarget = CreateShield(facing: 1, tier: 4);
            EnemyUpdateContext pCtx = CreateContext();
            int wait = 0;
            while (parriedTarget.State != EnemyState.Telegraph && wait < 30)
            {
                StepWithOffset(parriedTarget, ref pCtx, 100f);
                wait++;
            }
            Assert.AreEqual(ShieldMove.Charge, parriedTarget.ShieldAction);

            EnemyDamageResult parryBreak = parriedTarget.Damage(1, pCtx.Events, parriedTarget.X + parriedTarget.W + 12f, isParriedBullet: true);
            Assert.IsTrue(parryBreak.ShieldBroken);
            Assert.AreEqual(2, parryBreak.Dealt);
            Assert.IsTrue(parriedTarget.Stunned);
            Assert.IsFalse(parriedTarget.ShieldActive);
            StepWithOffset(parriedTarget, ref pCtx, 80f);
            Assert.AreEqual(0f, parriedTarget.Telegraph, "Parry shield break must clear Charge telegraph.");
            Assert.AreEqual(ShieldMove.None, parriedTarget.ShieldAction);

            int parryStunTicks = 1; // already ticked once above
            while (parriedTarget.Stunned && parryStunTicks < 300)
            {
                StepWithOffset(parriedTarget, ref pCtx, 80f);
                parryStunTicks++;
            }
            Assert.AreEqual(240, parryStunTicks, "Tier-4 parried bullet break must stun for exactly 240 ticks.");
            Assert.IsTrue(parriedTarget.ShieldActive);

            // 4. Highest-tier Charge (318 px/s) still stops cleanly at ledge without falling.
            LevelData pitLevel = BuiltinLevels.CreateBlankEditableLevel();
            for (int tx = 13; tx <= 17; tx++)
            {
                pitLevel.Grid[12 * pitLevel.Width + tx] = (int)TileType.Empty;
            }
            EnemyEntity ledgeGuard = CreateShield(tx: 9, ty: 11, facing: 1, patrolRange: 4, tier: 4);
            EnemyUpdateContext lCtx = CreateContext(pitLevel);
            bool sawCharge = false;
            for (int i = 0; i < 240; i++)
            {
                StepWithWorldCenter(ledgeGuard, ref lCtx, 13.8f * Tile, 12f * Tile);
                if (ledgeGuard.ShieldAction == ShieldMove.Charge) sawCharge = true;
                Assert.AreEqual(12f * Tile, ledgeGuard.Y + ledgeGuard.H, 0.5f, "Tier-4 Charge must never fall off ledge.");
                Assert.LessOrEqual(ledgeGuard.X + ledgeGuard.W, 13f * Tile + 1f, "Tier-4 Charge must stop before cliff edge.");
            }
            Assert.IsTrue(sawCharge, "Expected tier-4 Shield to initiate Charge toward player across pit.");
        }

        private static EnemyView FindEnemy(WorldView view, string id)
        {
            for (int i = 0; i < view.Enemies.Count; i++)
            {
                if (view.Enemies[i].Id == id) return view.Enemies[i];
            }
            return null;
        }
    }
}
