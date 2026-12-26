using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Enemy_StalkerTests
    {
        private static EnemyEntity SpawnStalker(int tx = 10, int ty = 11, int facing = 1, int patrolRange = 2, int tier = 0, string id = "test-stalker")
        {
            return new EnemyEntity(new EnemyDef
            {
                Id = id,
                Kind = EnemyKind.Stalker,
                Tx = tx,
                Ty = ty,
                Facing = facing,
                PatrolRange = patrolRange
            }, tier);
        }

        private static EnemyUpdateContext MakeContext(LevelData level)
        {
            return new EnemyUpdateContext
            {
                Level = level,
                ExtraSolids = Array.Empty<SolidRect>(),
                PlayerAlive = true,
                Events = new List<GameEvent>(),
                Rays = new List<RayDebug>()
            };
        }

        private static void StepRelative(EnemyEntity enemy, ref EnemyUpdateContext ctx, float dx, float dy = 0f)
        {
            ctx.PlayerRect = new RectF(enemy.X + dx, enemy.Y + dy, enemy.W, enemy.H);
            enemy.Update(ctx);
        }

        private static void StepAt(EnemyEntity enemy, ref EnemyUpdateContext ctx, float px, float py)
        {
            ctx.PlayerRect = new RectF(px, py, enemy.W, enemy.H);
            enemy.Update(ctx);
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        private static void AssertFinite(EnemyEntity e)
        {
            Assert.IsTrue(IsFinite(e.X) && IsFinite(e.Y) && IsFinite(e.Vx) && IsFinite(e.Vy),
                $"Non-finite stalker kinematics: ({e.X}, {e.Y}) vel=({e.Vx}, {e.Vy})");
        }

        [Test]
        public void DoubleClawFlankBehindTruncatesSecondHit()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            var h = SpawnStalker();
            var ctx = MakeContext(level);

            // Reach DoubleClaw (second melee telegraph after Claw on beat 0).
            bool sawDoubleClaw = false;
            for (int i = 0; i < 200; i++)
            {
                StepRelative(h, ref ctx, 28f);
                if (h.State == EnemyState.Telegraph && h.Move == HunterMove.DoubleClaw)
                {
                    sawDoubleClaw = true;
                    break;
                }
            }
            Assert.IsTrue(sawDoubleClaw, "Stalker must enter DoubleClaw telegraph on beat 1.");

            // Complete hit 1 windup while player stays in front.
            int lockedFacing = h.Facing;
            for (int i = 0; i < 60 && h.State == EnemyState.Telegraph; i++)
            {
                StepRelative(h, ref ctx, 28f);
                Assert.AreEqual(lockedFacing, h.Facing, "Facing must stay locked during DoubleClaw windup.");
            }
            Assert.AreEqual(EnemyState.Lunge, h.State);

            // Player flanks behind during hit 1 lunge.
            for (int i = 0; i < 40 && h.State == EnemyState.Lunge; i++)
            {
                StepRelative(h, ref ctx, -28f * lockedFacing);
            }

            // Must skip hit 2 and enter Recover immediately.
            Assert.AreEqual(EnemyState.Recover, h.State, "Flanking behind must truncate DoubleClaw hit 2.");
            Assert.IsFalse(h.IsHazardousContact());

            for (int i = 0; i < 65; i++)
            {
                StepRelative(h, ref ctx, -28f * lockedFacing);
                Assert.AreNotEqual(EnemyState.Telegraph, h.State, "No second DoubleClaw telegraph may fire during recovery.");
            }
        }

        [Test]
        public void PlatformEdgeStopsUnsafePounceAndGroundLunge()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            // Carve pit starting at tx=13 (x >= 416) so tx=12 is the platform edge.
            for (int x = 13; x < level.Width; x++)
            {
                level.Grid[12 * level.Width + x] = (int)TileType.Empty;
            }

            var h = SpawnStalker(tx: 11, ty: 11, facing: 1, patrolRange: 1, tier: 1);
            var ctx = MakeContext(level);
            float platformFeetY = 12f * GameConstants.TileSize;

            bool sawThrust = false;
            bool sawRecover = false;
            for (int i = 0; i < 360; i++)
            {
                StepRelative(h, ref ctx, 100f);
                AssertFinite(h);
                Assert.AreNotEqual(HunterMove.Pounce, h.Move, "Stalker must never pounce over an open gap.");
                if (h.State == EnemyState.Telegraph && h.Move == HunterMove.Thrust) sawThrust = true;
                if (h.State == EnemyState.Recover) sawRecover = true;
                Assert.LessOrEqual(h.X + h.W, 13f * GameConstants.TileSize + 1f, "Stalker must stop before walking off platform edge.");
                Assert.AreEqual(platformFeetY, h.Y + h.H, 0.5f, "Stalker must stay grounded on the platform.");
            }
            Assert.IsTrue(sawThrust, "Stalker should still threaten with grounded Thrust toward the edge.");
            Assert.IsTrue(sawRecover, "Edge-stopped lunge must enter Recover cleanly.");
        }

        [Test]
        public void WallBreaksSightInvestigatesLastSeenThenReturnsToPatrol()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            var h = SpawnStalker(tx: 10, ty: 11, facing: 1, patrolRange: 2);
            var ctx = MakeContext(level);
            float playerX = (15 * GameConstants.TileSize) + 5f;
            float playerY = h.Y;

            // Establish sight first while no wall blocks LOS.
            for (int i = 0; i < 12; i++)
            {
                StepAt(h, ref ctx, playerX, playerY);
            }
            Assert.AreEqual(EnemyState.Alert, h.State, "Stalker must alert when seeing the player.");
            float xBeforeWall = h.X;

            // Place solid wall between Stalker (tx=10) and player (tx=15).
            level.Grid[11 * level.Width + 12] = (int)TileType.Solid;
            level.Grid[10 * level.Width + 12] = (int)TileType.Solid;

            // Next tick: LOS is broken, Stalker should investigate last-seen position.
            StepAt(h, ref ctx, playerX, playerY);
            Assert.AreEqual(EnemyState.Alert, h.State, "After losing sight, Stalker should investigate last-seen position.");
            Assert.AreEqual(HunterMove.Pursue, h.Move);

            bool returnedToPatrol = false;
            float maxXReached = h.X;
            for (int i = 0; i < 200; i++)
            {
                StepAt(h, ref ctx, playerX, playerY);
                if (h.X > maxXReached) maxXReached = h.X;
                if (h.State == EnemyState.Patrol)
                {
                    returnedToPatrol = true;
                    break;
                }
            }
            Assert.Greater(maxXReached, xBeforeWall, "Stalker must advance toward last-seen position before giving up.");
            Assert.IsTrue(returnedToPatrol, "Stalker must clear last-seen memory and return to Patrol after reaching wall/timeout.");
            Assert.LessOrEqual(h.X + h.W, 12f * GameConstants.TileSize + 0.5f, "Stalker must not clip through the wall.");
        }

        [Test]
        public void CrossPlatformDoesNotLoopWallJumps()
        {
            var level = BuiltinLevels.HuntYard();
            var h = SpawnStalker(tx: 16, ty: 11, facing: -1, patrolRange: 3);
            var ctx = MakeContext(level);

            // 1. Bait Stalker to leap up onto the reachable 2-tile left platform (x=7..13, y=10).
            float leftPlatX = 12f * GameConstants.TileSize;
            float leftPlatY = 10f * GameConstants.TileSize - h.H;
            int initialRisings = 0;
            bool roseOntoLeft = false;
            for (int i = 0; i < 220; i++)
            {
                EnemyState before = h.State;
                StepAt(h, ref ctx, leftPlatX, leftPlatY);
                if (h.State == EnemyState.Telegraph && before != h.State && h.Move == HunterMove.Rising)
                {
                    initialRisings++;
                }
                if (Math.Abs((h.Y + h.H) - 10f * GameConstants.TileSize) < 1f)
                {
                    roseOntoLeft = true;
                    break;
                }
            }
            Assert.IsTrue(roseOntoLeft, "Stalker should be able to Rising-leap onto the 2-tile OneWay platform in HuntYard.");
            Assert.AreEqual(1, initialRisings, "Should take a single clean Rising leap onto the left platform.");

            // 2. Rapidly alternate player across platforms for 180 ticks; cooldown must prevent jump-looping.
            float rightPlatX = 20f * GameConstants.TileSize;
            float rightPlatY = 9f * GameConstants.TileSize - h.H;
            int extraRisings = 0;
            for (int i = 0; i < 180; i++)
            {
                EnemyState before = h.State;
                bool useRight = (i / 25) % 2 == 0;
                StepAt(h, ref ctx, useRight ? rightPlatX : leftPlatX, useRight ? rightPlatY : leftPlatY);
                if (h.State == EnemyState.Telegraph && before != h.State && h.Move == HunterMove.Rising)
                {
                    extraRisings++;
                }
            }
            Assert.LessOrEqual(extraRisings, 1, "Elevation/jump cooldown must prevent repeated wall-jump loops across platforms.");

            // 3. Truly unreachable 4-tile high ledge (y=8, 128px up) must not cause Rising spam from floor.
            LevelData highLevel = BuiltinLevels.CreateBlankEditableLevel();
            for (int x = 19; x <= 25; x++) highLevel.Grid[8 * highLevel.Width + x] = (int)TileType.OneWay;
            var h2 = SpawnStalker(tx: 16, ty: 11, facing: 1, patrolRange: 3);
            var ctx2 = MakeContext(highLevel);
            float highPlatX = 20f * GameConstants.TileSize;
            float highPlatY = 8f * GameConstants.TileSize - h2.H;
            int unreachableRisings = 0;
            for (int i = 0; i < 240; i++)
            {
                EnemyState before = h2.State;
                StepAt(h2, ref ctx2, highPlatX, highPlatY);
                if (h2.State == EnemyState.Telegraph && before != h2.State && h2.Move == HunterMove.Rising)
                {
                    unreachableRisings++;
                }
            }
            Assert.AreEqual(0, unreachableRisings, "Stalker should not spam Rising jumps at an unreachable 4-tile ledge.");
        }

        private static bool IsPlayerOnPlatform(PlayerController p, float platTopY, float minX, float maxX)
        {
            float cx = p.X + p.W * 0.5f;
            float feet = p.Y + p.H;
            return p.Grounded && Math.Abs(feet - platTopY) <= 1.5f && cx >= minX && cx <= maxX;
        }

        [Test]
        public void HuntYard_NormalSpawn_LeftPlatform_ReceivesRealRisingThreat()
        {
            LevelData yard = BuiltinLevels.HuntYard();
            var world = new GameWorld(yard);
            EnemyEntity hunter = world.Enemies.Find(e => e.Id == "yard-hunter");
            Assert.NotNull(hunter);

            float leftTopY = 10f * GameConstants.TileSize;
            float targetCx = 12f * GameConstants.TileSize + 16f;
            bool jumpedToLeft = false;
            bool reachedLeft = false;
            bool sawRisingTelegraph = false;
            int firstRisingTick = -1;
            int risingWindupTicks = 0;
            bool countingWindup = false;
            float minPeakFeetY = float.MaxValue;
            int landTick = -1;
            float landCx = -1f;
            bool sawRealThreat = false;
            int firstHitTick = -1;
            int startHp = world.Player.Hp;
            EnemyState prevState = hunter.State;

            for (int i = 0; i < 1800; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(world.Tick);
                float pcx = world.Player.X + world.Player.W * 0.5f;
                if (!reachedLeft)
                {
                    if (IsPlayerOnPlatform(world.Player, leftTopY, 7f * GameConstants.TileSize, 14f * GameConstants.TileSize))
                    {
                        if (pcx < targetCx - 4f) input.MoveX = 1f;
                        else reachedLeft = true;
                    }
                    else
                    {
                        input.MoveX = 1f;
                        input.JumpHeld = true;
                        if (!jumpedToLeft && world.Player.Grounded && pcx >= 170f)
                        {
                            input.JumpPressed = true;
                            jumpedToLeft = true;
                        }
                    }
                }

                world.Step(input);
                AssertFinite(hunter);

                if (hunter.State == EnemyState.Telegraph && hunter.Move == HunterMove.Rising)
                {
                    if (prevState != EnemyState.Telegraph)
                    {
                        sawRisingTelegraph = true;
                        if (firstRisingTick < 0) firstRisingTick = world.Tick;
                        countingWindup = true;
                        risingWindupTicks = 0;
                    }
                    if (countingWindup) risingWindupTicks++;
                    Assert.IsFalse(hunter.IsHazardousContact(), "Rising windup must not deal contact damage.");
                }
                else if (countingWindup)
                {
                    countingWindup = false;
                }

                float hunterFeet = hunter.Y + hunter.H;
                float hunterCx = hunter.X + hunter.W * 0.5f;
                if (sawRisingTelegraph && hunterFeet < minPeakFeetY) minPeakFeetY = hunterFeet;
                if (sawRisingTelegraph && landTick < 0 && hunter.State == EnemyState.Recover &&
                    Math.Abs(hunterFeet - leftTopY) <= 1.5f && hunterCx >= 7f * GameConstants.TileSize && hunterCx <= 14f * GameConstants.TileSize)
                {
                    landTick = world.Tick;
                    landCx = hunterCx;
                }

                if (world.Player.Hp < startHp || world.DeathCount > 0)
                {
                    sawRealThreat = true;
                    if (firstHitTick < 0) firstHitTick = world.Tick;
                }
                else if (hunter.IsHazardousContact() && hunterFeet <= leftTopY + 16f &&
                         Math.Abs(hunterCx - pcx) <= 44f)
                {
                    sawRealThreat = true;
                }

                prevState = hunter.State;
            }

            TestContext.Out.WriteLine(
                $"HUNT-YARD LEFT x=12: firstRise={firstRisingTick} windup={risingWindupTicks} peakFeetY={minPeakFeetY:F1} " +
                $"landTick={landTick} landCx={landCx:F1} firstHit={firstHitTick} hp={world.Player.Hp} deaths={world.DeathCount}");

            Assert.IsTrue(reachedLeft, "Player must reach hunt-yard left platform (y=10, x=12) from normal spawn.");
            Assert.IsTrue(sawRisingTelegraph, "Stalker must commit Rising against the 2-tile left platform.");
            Assert.GreaterOrEqual(risingWindupTicks, 34, "Rising telegraph must remain readable/dodgeable.");
            Assert.LessOrEqual(minPeakFeetY, leftTopY - 4f, "Rising apex must clear left platform top y=10.");
            Assert.Greater(landTick, 0, "Stalker must land cleanly on the left platform y=10.");
            Assert.IsTrue(sawRealThreat, "Left platform must receive real threat from Rising or follow-up melee.");
        }

        [TestCase(20.5f)]
        [TestCase(22.5f)]
        public void HuntYard_NormalSpawn_RightPlatform_ReceivesRealRisingThreat(float targetTileX)
        {
            LevelData yard = BuiltinLevels.HuntYard();
            var world = new GameWorld(yard);
            EnemyEntity hunter = world.Enemies.Find(e => e.Id == "yard-hunter");
            Assert.NotNull(hunter);

            float rightTopY = 9f * GameConstants.TileSize;
            float targetCx = targetTileX * GameConstants.TileSize;
            bool dashedThrough = false;
            bool jumpedToRight = false;
            bool reachedRight = false;
            bool sawRisingTelegraph = false;
            int firstRisingTick = -1;
            int risingWindupTicks = 0;
            bool countingWindup = false;
            float launchCx = -1f;
            float minPeakFeetY = float.MaxValue;
            int landTick = -1;
            float landCx = -1f;
            bool sawRealThreat = false;
            int firstHitTick = -1;
            int startHp = world.Player.Hp;
            EnemyState prevState = hunter.State;

            for (int i = 0; i < 1800; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(world.Tick);
                float pcx = world.Player.X + world.Player.W * 0.5f;
                float hcx = hunter.X + hunter.W * 0.5f;

                if (!reachedRight)
                {
                    if (IsPlayerOnPlatform(world.Player, rightTopY, 19f * GameConstants.TileSize, 26f * GameConstants.TileSize))
                    {
                        if (pcx < targetCx - 6f) input.MoveX = 1f;
                        else if (pcx > targetCx + 6f) input.MoveX = -1f;
                        else reachedRight = true;
                    }
                    else
                    {
                        input.MoveX = 1f;
                        if (!dashedThrough && world.Player.DashReady && pcx >= hcx - 36f && pcx < hcx + 24f)
                        {
                            // Dash straight through along floor y=12 so hunter stays on main floor and chases to y=9.
                            input.DashPressed = true;
                            dashedThrough = true;
                        }
                        if (dashedThrough && !jumpedToRight && world.Player.Grounded && pcx >= 548f)
                        {
                            input.JumpPressed = true;
                            input.JumpHeld = true;
                            jumpedToRight = true;
                        }
                        else if (jumpedToRight)
                        {
                            input.JumpHeld = true;
                        }
                    }
                }

                world.Step(input);
                AssertFinite(hunter);

                if (hunter.State == EnemyState.Telegraph && hunter.Move == HunterMove.Rising)
                {
                    if (prevState != EnemyState.Telegraph)
                    {
                        sawRisingTelegraph = true;
                        if (firstRisingTick < 0)
                        {
                            firstRisingTick = world.Tick;
                            launchCx = hunter.X + hunter.W * 0.5f;
                        }
                        countingWindup = true;
                        risingWindupTicks = 0;
                    }
                    if (countingWindup) risingWindupTicks++;
                    Assert.IsFalse(hunter.IsHazardousContact(), "Rising telegraph must stay non-hazardous so player can dodge.");
                }
                else if (countingWindup)
                {
                    countingWindup = false;
                }

                float hunterFeet = hunter.Y + hunter.H;
                float hunterCxNow = hunter.X + hunter.W * 0.5f;
                if (sawRisingTelegraph && hunterFeet < minPeakFeetY) minPeakFeetY = hunterFeet;
                if (sawRisingTelegraph && landTick < 0 && Math.Abs(hunterFeet - rightTopY) <= 1.5f &&
                    hunterCxNow >= 19f * GameConstants.TileSize && hunterCxNow <= 26f * GameConstants.TileSize &&
                    hunter.State != EnemyState.Lunge)
                {
                    landTick = world.Tick;
                    landCx = hunterCxNow;
                }

                if (world.Player.Hp < startHp || world.DeathCount > 0)
                {
                    sawRealThreat = true;
                    if (firstHitTick < 0) firstHitTick = world.Tick;
                }
                else if (hunter.IsHazardousContact() && hunterFeet <= rightTopY + 16f &&
                         Math.Abs(hunterCxNow - pcx) <= 44f)
                {
                    sawRealThreat = true;
                }

                prevState = hunter.State;
            }

            TestContext.Out.WriteLine(
                $"HUNT-YARD RIGHT x={targetTileX:F1}: firstRise={firstRisingTick} launchCx={launchCx:F1} windup={risingWindupTicks} " +
                $"peakFeetY={minPeakFeetY:F1} landTick={landTick} landCx={landCx:F1} firstHit={firstHitTick} hp={world.Player.Hp} deaths={world.DeathCount}");

            Assert.IsTrue(reachedRight, $"Player must reach hunt-yard right platform (y=9, x={targetTileX:F1}) from normal spawn.");
            Assert.IsTrue(sawRisingTelegraph, $"Stalker must commit Rising to the 3-tile right platform (x={targetTileX:F1}).");
            Assert.GreaterOrEqual(risingWindupTicks, 34, "Rising windup must stay readable and dodgeable.");
            Assert.LessOrEqual(minPeakFeetY, rightTopY - 6f, "Rising apex must cleanly clear the 96px right platform top.");
            Assert.Greater(landTick, 0, "Stalker must land squarely on the 3-tile right platform y=9.");
            Assert.IsTrue(sawRealThreat, $"Right platform x={targetTileX:F1} must receive real Rising or follow-up threat.");
        }

        [Test]
        public void HuntYard_RightPlatform_RisingIsDodgeable()
        {
            LevelData yard = BuiltinLevels.HuntYard();
            var world = new GameWorld(yard);
            EnemyEntity hunter = world.Enemies.Find(e => e.Id == "yard-hunter");
            Assert.NotNull(hunter);

            float rightTopY = 9f * GameConstants.TileSize;
            bool dashedThrough = false;
            bool jumpedToRight = false;
            bool reachedRight = false;
            bool sawRising = false;
            bool dodging = false;
            bool hunterLandedOnRight = false;

            for (int i = 0; i < 900; i++)
            {
                InputFrame input = InputFrame.CreateEmpty(world.Tick);
                float pcx = world.Player.X + world.Player.W * 0.5f;
                float hcx = hunter.X + hunter.W * 0.5f;

                if (!reachedRight)
                {
                    if (IsPlayerOnPlatform(world.Player, rightTopY, 19f * GameConstants.TileSize, 26f * GameConstants.TileSize))
                    {
                        reachedRight = true;
                    }
                    else
                    {
                        input.MoveX = 1f;
                        if (!dashedThrough && world.Player.DashReady && pcx >= hcx - 36f && pcx < hcx + 24f)
                        {
                            input.DashPressed = true;
                            dashedThrough = true;
                        }
                        if (dashedThrough && !jumpedToRight && world.Player.Grounded && pcx >= 548f)
                        {
                            input.JumpPressed = true;
                            input.JumpHeld = true;
                            jumpedToRight = true;
                        }
                        else if (jumpedToRight)
                        {
                            input.JumpHeld = true;
                        }
                    }
                }
                else
                {
                    if (hunter.State == EnemyState.Telegraph && hunter.Move == HunterMove.Rising)
                    {
                        sawRising = true;
                        dodging = true;
                    }
                    if (dodging && pcx < 24.5f * GameConstants.TileSize)
                    {
                        input.MoveX = 1f;
                    }
                }

                world.Step(input);
                if (sawRising && Math.Abs((hunter.Y + hunter.H) - rightTopY) <= 1.5f &&
                    hunter.X + hunter.W * 0.5f >= 19f * GameConstants.TileSize && hunter.X + hunter.W * 0.5f <= 26f * GameConstants.TileSize)
                {
                    hunterLandedOnRight = true;
                }
            }

            Assert.IsTrue(reachedRight);
            Assert.IsTrue(sawRising, "Stalker must telegraph Rising to right platform.");
            Assert.IsTrue(hunterLandedOnRight, "Stalker must still land safely on right platform after dodge.");
            Assert.AreEqual(3, world.Player.Hp, "Player reacting during 38-tick Rising telegraph must be able to dodge cleanly.");
            Assert.AreEqual(0, world.DeathCount);
        }

        [Test]
        public void UnreachableLedgeAndCeiling_GiveUpCleanlyToPatrolWithoutJumpLoop()
        {
            // Case A: target at dy = -110px (within StalkerDetectY=112, above max rise cap 104).
            var level = BuiltinLevels.CreateBlankEditableLevel();
            var h = SpawnStalker(tx: 14, ty: 11, facing: 1, patrolRange: 3);
            var ctx = MakeContext(level);
            float targetX = h.X + 24f;
            float targetY = h.Y - 110f;

            int risingCount = 0;
            bool enteredPatrol = false;
            int reAlertsAfterPatrol = 0;
            for (int i = 0; i < 600; i++)
            {
                EnemyState before = h.State;
                StepAt(h, ref ctx, targetX, targetY);
                AssertFinite(h);
                if (h.State == EnemyState.Telegraph && before != h.State && h.Move == HunterMove.Rising)
                    risingCount++;
                if (i >= 140 && h.State == EnemyState.Patrol)
                    enteredPatrol = true;
                if (enteredPatrol && h.State != EnemyState.Patrol)
                    reAlertsAfterPatrol++;
            }
            Assert.AreEqual(0, risingCount, "Unreachable height above cap must trigger 0 Rising jumps.");
            Assert.IsTrue(enteredPatrol, "Stalker must give up and return cleanly to Patrol.");
            Assert.AreEqual(0, reAlertsAfterPatrol, "Stalker must not flicker Alert <-> Patrol while player stays on unreachable perch.");

            // Dropping down to reachable floor must immediately re-engage.
            StepAt(h, ref ctx, h.X + 40f, h.Y);
            Assert.IsTrue(h.State == EnemyState.Alert || h.State == EnemyState.Telegraph,
                "Dropping from unreachable perch must re-engage immediately.");

            // Case B: continuous solid ceiling at y=8 (96px clearance < 69.35 + 30 head height) blocks jump while LOS remains open.
            var ceilLevel = BuiltinLevels.CreateBlankEditableLevel();
            for (int x = 1; x < 31; x++) ceilLevel.Grid[8 * ceilLevel.Width + x] = (int)TileType.Solid;
            var hCeil = SpawnStalker(tx: 14, ty: 11, facing: 1, patrolRange: 3);
            var ctxCeil = MakeContext(ceilLevel);
            int ceilRisings = 0;
            bool ceilReturnedPatrol = false;
            for (int i = 0; i < 360; i++)
            {
                EnemyState before = hCeil.State;
                StepAt(hCeil, ref ctxCeil, hCeil.X + 20f, hCeil.Y - 55f);
                AssertFinite(hCeil);
                if (hCeil.State == EnemyState.Telegraph && before != hCeil.State && hCeil.Move == HunterMove.Rising)
                    ceilRisings++;
                if (i >= 140 && hCeil.State == EnemyState.Patrol)
                    ceilReturnedPatrol = true;
            }
            Assert.AreEqual(0, ceilRisings, "Solid ceiling blocking apex must trigger 0 Rising jumps.");
            Assert.IsTrue(ceilReturnedPatrol, "Ceiling-blocked Stalker must give up cleanly to Patrol.");
        }

        [Test]
        public void LateralReposition_FindsOpenLaunchSpotAroundCeilingOverhang()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            // OneWay target platform at x=11..16, y=10 (64px up).
            for (int x = 11; x <= 16; x++) level.Grid[10 * level.Width + x] = (int)TileType.OneWay;
            // Solid overhang blocks straight-up leap at x=11..12, leaving x=13..16 open.
            level.Grid[8 * level.Width + 11] = (int)TileType.Solid;
            level.Grid[8 * level.Width + 12] = (int)TileType.Solid;

            var h = SpawnStalker(tx: 11, ty: 11, facing: 1, patrolRange: 3);
            var ctx = MakeContext(level);
            float startX = h.X;
            float targetX = 13f * GameConstants.TileSize + 6f;
            float targetY = 10f * GameConstants.TileSize - h.H;

            bool movedRight = false;
            bool launchedRising = false;
            bool landedOnPlatform = false;
            for (int i = 0; i < 300; i++)
            {
                StepAt(h, ref ctx, targetX, targetY);
                AssertFinite(h);
                if (h.X > startX + 20f) movedRight = true;
                if (h.State == EnemyState.Telegraph && h.Move == HunterMove.Rising) launchedRising = true;
                if (Math.Abs((h.Y + h.H) - 10f * GameConstants.TileSize) <= 1f)
                {
                    landedOnPlatform = true;
                    break;
                }
            }
            Assert.IsTrue(movedRight, "Stalker must laterally reposition past ceiling overhang before jumping.");
            Assert.IsTrue(launchedRising, "Stalker must launch Rising once reaching open sky launch spot.");
            Assert.IsTrue(landedOnPlatform, "Repositioned Rising jump must land cleanly on the target platform.");
        }

        [Test]
        public void TemporaryPlatformDropOff_And_RepeatedFloorSwaps_NoJitterOrInfiniteJump()
        {
            var level = BuiltinLevels.HuntYard();
            var h = SpawnStalker(tx: 16, ty: 11, facing: 1, patrolRange: 3);
            var ctx = MakeContext(level);

            float rightX = 20.5f * GameConstants.TileSize;
            float rightY = 9f * GameConstants.TileSize - h.H;
            float leftX = 12f * GameConstants.TileSize;
            float leftY = 10f * GameConstants.TileSize - h.H;
            float floorX = 17f * GameConstants.TileSize;
            float floorY = 12f * GameConstants.TileSize - h.H;

            int risings = 0;
            EnemyState prev = h.State;
            for (int i = 0; i < 1120; i++)
            {
                int slot = (i / 140) % 4;
                float px = slot == 0 ? rightX : slot == 1 ? floorX : slot == 2 ? leftX : floorX;
                float py = slot == 0 ? rightY : slot == 1 ? floorY : slot == 2 ? leftY : floorY;
                StepAt(h, ref ctx, px, py);
                AssertFinite(h);
                if (h.State == EnemyState.Telegraph && prev != h.State && h.Move == HunterMove.Rising)
                    risings++;
                Assert.LessOrEqual(h.Y + h.H, 12f * GameConstants.TileSize + 1f, "Stalker must never fall below main floor.");
                prev = h.State;
            }
            Assert.GreaterOrEqual(risings, 1, "Stalker should pursue elevated swaps with at least one Rising leap.");
            Assert.LessOrEqual(risings, 6, "Cooldowns must prevent infinite Rising loops during repeated floor swaps.");
        }

        [Test]
        public void WallLossOfSight_AfterHighPlatformChase_InvestigatesThenPatrols()
        {
            var level = BuiltinLevels.HuntYard();
            var h = SpawnStalker(tx: 18, ty: 11, facing: 1, patrolRange: 3);
            var ctx = MakeContext(level);

            float rightPlatTop = 9f * GameConstants.TileSize;
            float baitX = 20.5f * GameConstants.TileSize;
            float baitY = rightPlatTop - h.H;

            bool landedOnRight = false;
            for (int i = 0; i < 360; i++)
            {
                StepAt(h, ref ctx, baitX, baitY);
                if (Math.Abs((h.Y + h.H) - rightPlatTop) <= 1f && h.State != EnemyState.Lunge)
                {
                    landedOnRight = true;
                    break;
                }
            }
            Assert.IsTrue(landedOnRight, "Setup: Stalker must reach right platform y=9.");

            // Place a solid wall on the right platform blocking LOS to the player behind it.
            level.Grid[8 * level.Width + 23] = (int)TileType.Solid;
            level.Grid[7 * level.Width + 23] = (int)TileType.Solid;
            float behindWallX = 24.5f * GameConstants.TileSize;

            bool returnedToPatrol = false;
            for (int i = 0; i < 300; i++)
            {
                StepAt(h, ref ctx, behindWallX, baitY);
                AssertFinite(h);
                Assert.LessOrEqual(h.X + h.W, 23f * GameConstants.TileSize + 0.5f, "Stalker must not clip through wall on high platform.");
                Assert.GreaterOrEqual(h.X, 19f * GameConstants.TileSize - 1f, "Stalker must stay safely on the right platform.");
                Assert.AreEqual(rightPlatTop, h.Y + h.H, 1f, "Stalker must not fall off high platform while investigating.");
                if (h.State == EnemyState.Patrol)
                {
                    returnedToPatrol = true;
                    break;
                }
            }
            Assert.IsTrue(returnedToPatrol, "After losing sight behind a wall on y=9, Stalker must return cleanly to Patrol.");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void WhiffSlideStopGuaranteesPunishWindow(int tier)
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            var h = SpawnStalker(tier: tier);
            var ctx = MakeContext(level);

            // Commit a Thrust so whiff triggers slide-to-stop recovery.
            for (int i = 0; i < 50 && h.State != EnemyState.Telegraph; i++)
            {
                StepRelative(h, ref ctx, 90f);
            }
            Assert.AreEqual(EnemyState.Telegraph, h.State);
            for (int i = 0; i < 70 && h.State == EnemyState.Telegraph; i++)
            {
                StepRelative(h, ref ctx, 90f);
            }
            Assert.AreEqual(EnemyState.Lunge, h.State);

            // Move player well out of contact during lunge to force a whiff.
            for (int i = 0; i < 60 && h.State == EnemyState.Lunge; i++)
            {
                StepRelative(h, ref ctx, 180f);
            }
            Assert.AreEqual(EnemyState.Recover, h.State);

            // During Recover keep player close (dx=30) so optional disengage triggers as early as allowed.
            int nonRetreatTicks = 0;
            int deadStopTicks = 0;
            while (h.State == EnemyState.Recover)
            {
                StepRelative(h, ref ctx, 30f);
                if (h.State != EnemyState.Recover) break;
                Assert.IsFalse(h.IsHazardousContact());
                if (h.Move != HunterMove.Retreat)
                {
                    nonRetreatTicks++;
                    if (h.Vx == 0f) deadStopTicks++;
                }
            }
            Assert.GreaterOrEqual(nonRetreatTicks, 36, $"Tier {tier} must preserve >= 36 tick non-retreating punish window.");
            Assert.GreaterOrEqual(deadStopTicks, 30, $"Tier {tier} whiff slide must come to a dead stop leaving >= 30 punish ticks.");
        }

        [Test]
        public void TierProgressionPreservesHpAndScalesPressure()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            float[] pursueX = new float[5];
            for (int tier = 0; tier <= 4; tier++)
            {
                var h = SpawnStalker(tier: tier);
                Assert.AreEqual(2, h.MaxHp, "Original Stalker MaxHp (2) must be preserved across all tiers.");
                var ctx = MakeContext(level);
                for (int i = 0; i < 30; i++) StepRelative(h, ref ctx, 200f);
                pursueX[tier] = h.X;
            }
            Assert.Greater(pursueX[2], pursueX[0], "Mid tier must pursue faster than low tier.");
            Assert.Greater(pursueX[4], pursueX[2], "High tier must pursue faster than mid tier.");

            // Mid tier unlocks expanded Pounce frequency on beat 1 at range 80.
            var mid = SpawnStalker(tier: 1);
            var midCtx = MakeContext(level);
            bool sawPounce = false;
            for (int i = 0; i < 240; i++)
            {
                StepRelative(mid, ref midCtx, 82f);
                if (mid.State == EnemyState.Telegraph && mid.Move == HunterMove.Pounce)
                {
                    sawPounce = true;
                    break;
                }
            }
            Assert.IsTrue(sawPounce, "Mid tier Stalker should utilize safe Pounce at range >= 80.");
        }

        [Test]
        public void CoTestHuntYardAndShardsSanity()
        {
            LevelData yard = BuiltinLevels.HuntYard();
            Assert.IsTrue(LevelValidator.ValidateLevel(yard).Ok);
            var yardWorld = new GameWorld(yard);
            EnemyEntity yardHunter = yardWorld.Enemies.Find(e => e.Id == "yard-hunter");
            Assert.NotNull(yardHunter);
            Assert.AreEqual(2, yardHunter.MaxHp);
            for (int i = 0; i < 300; i++)
            {
                yardWorld.Step(InputFrame.CreateEmpty(yardWorld.Tick));
                AssertFinite(yardHunter);
            }
            Assert.IsTrue(yardHunter.Alive);

            LevelData shards = MapLibrary.Build("shards");
            Assert.IsTrue(LevelValidator.ValidateLevel(shards).Ok);
            var shardsWorld = new GameWorld(shards);
            EnemyEntity outrider = shardsWorld.Enemies.Find(e => e.Id == "outrider");
            Assert.NotNull(outrider);
            Assert.AreEqual(EnemyKind.Stalker, outrider.Kind);
            Assert.AreEqual(2, outrider.MaxHp);
            float startY = outrider.Y;
            for (int i = 0; i < 300; i++)
            {
                shardsWorld.Step(InputFrame.CreateEmpty(shardsWorld.Tick));
                AssertFinite(outrider);
                Assert.AreEqual(startY, outrider.Y, 1f, "Outrider must stay on central bridge R12 during patrol.");
            }
            Assert.IsTrue(outrider.Alive);
        }

        [Test]
        public void Trajectory_Stationary()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            var h = SpawnStalker();
            var ctx = MakeContext(level);

            int claws = 0, doubles = 0, recovers = 0;
            EnemyState prev = h.State;
            for (int i = 0; i < 600; i++)
            {
                StepRelative(h, ref ctx, 28f);
                AssertFinite(h);
                if (h.State == EnemyState.Telegraph && prev != h.State)
                {
                    if (h.Move == HunterMove.Claw) claws++;
                    if (h.Move == HunterMove.DoubleClaw) doubles++;
                }
                if (h.State == EnemyState.Recover && prev != h.State) recovers++;
                prev = h.State;
            }
            Assert.GreaterOrEqual(claws, 2);
            Assert.GreaterOrEqual(doubles, 2);
            Assert.GreaterOrEqual(recovers, 3);
        }

        [Test]
        public void Trajectory_ContinuousRetreat()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            var h = SpawnStalker(tx: 6, ty: 11, facing: 1, patrolRange: 2);
            var ctx = MakeContext(level);
            float playerX = h.X + 90f;

            bool sawPatrolAfterLoseSight = false;
            for (int i = 0; i < 900; i++)
            {
                // Player backs away steadily at 150 px/s (> tier 0 pursue speed 104 px/s).
                // Leaves sight / boundary wall ~tick 462, investigates up to 150 ticks -> returns to Patrol ~tick 612.
                playerX += 150f * GameConstants.FixedDtF;
                StepAt(h, ref ctx, playerX, h.Y);
                AssertFinite(h);
                if (sawPatrolAfterLoseSight)
                {
                    Assert.AreEqual(EnemyState.Patrol, h.State, "Must remain in Patrol without re-looping once sight is lost.");
                }
                else if (i > 200 && h.State == EnemyState.Patrol)
                {
                    sawPatrolAfterLoseSight = true;
                }
            }
            Assert.IsTrue(sawPatrolAfterLoseSight, "After player retreats out of sight, Stalker must return to Patrol without looping.");
        }

        [Test]
        public void Trajectory_JumpOverhead()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            var h = SpawnStalker();
            var ctx = MakeContext(level);

            int lockedDir = 0;
            int risings = 0;
            int recovers = 0;
            EnemyState prev = h.State;
            for (int i = 0; i < 600; i++)
            {
                int phase = i % 120;
                float dx = phase < 60 ? 32f : -32f;
                float dy = (phase >= 45 && phase < 75) ? -60f : 0f;
                StepRelative(h, ref ctx, dx, dy);
                AssertFinite(h);
                if (h.State == EnemyState.Telegraph && prev != h.State)
                {
                    lockedDir = h.Facing;
                    if (h.Move == HunterMove.Rising) risings++;
                }
                else if (h.State == EnemyState.Telegraph)
                {
                    Assert.AreEqual(lockedDir, h.Facing, "Stalker must never flip mid-telegraph when player jumps overhead.");
                }
                if (h.State == EnemyState.Recover && prev != h.State) recovers++;
                prev = h.State;
            }
            Assert.GreaterOrEqual(recovers, 2, "Stalker must recover cleanly between overhead jumps.");
            Assert.LessOrEqual(risings, 4, "Rising cooldown must prevent excessive jump spam when player hops overhead.");
        }

        [Test]
        public void Trajectory_RepeatedEdgeWallHugging()
        {
            var level = BuiltinLevels.CreateBlankEditableLevel();
            // Solid wall at tx=8, cliff edge after tx=12.
            level.Grid[11 * level.Width + 8] = (int)TileType.Solid;
            level.Grid[10 * level.Width + 8] = (int)TileType.Solid;
            for (int x = 13; x < level.Width; x++)
            {
                level.Grid[12 * level.Width + x] = (int)TileType.Empty;
            }

            var h = SpawnStalker(tx: 10, ty: 11, facing: 1, patrolRange: 2);
            var ctx = MakeContext(level);
            float feetY = 12f * GameConstants.TileSize;
            float leftHugX = 7f * GameConstants.TileSize;
            float rightHugX = 14f * GameConstants.TileSize;

            for (int i = 0; i < 600; i++)
            {
                float px = ((i / 60) % 2 == 0) ? leftHugX : rightHugX;
                StepAt(h, ref ctx, px, h.Y);
                AssertFinite(h);
                Assert.GreaterOrEqual(h.X, 9f * GameConstants.TileSize - 0.5f, "Stalker must not penetrate left solid wall.");
                Assert.LessOrEqual(h.X + h.W, 13f * GameConstants.TileSize + 1f, "Stalker must not fall off right cliff edge.");
                Assert.AreEqual(feetY, h.Y + h.H, 0.5f, "Stalker must remain grounded during edge/wall hugging.");
            }
        }
    }
}
