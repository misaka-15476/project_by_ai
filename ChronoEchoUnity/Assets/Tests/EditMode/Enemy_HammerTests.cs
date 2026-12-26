using System;
using System.Collections.Generic;
using System.Globalization;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Enemy_HammerTests
    {
        private const float Tile = GameConstants.TileSize;

        private static LevelData BuildFlatArena(int width = 32, int height = 14, int ceilingRow = 0)
        {
            int[] grid = new int[width * height];
            for (int x = 0; x < width; x++)
            {
                grid[x] = (int)TileType.Solid;
                grid[(height - 2) * width + x] = (int)TileType.Solid;
                grid[(height - 1) * width + x] = (int)TileType.Solid;
                if (ceilingRow > 0)
                {
                    grid[ceilingRow * width + x] = (int)TileType.Solid;
                }
            }
            for (int y = 0; y < height; y++)
            {
                grid[y * width] = (int)TileType.Solid;
                grid[y * width + (width - 1)] = (int)TileType.Solid;
            }

            return new LevelData
            {
                Id = "hammer-test",
                Name = "Hammer Test",
                Width = width,
                Height = height,
                Grid = grid,
                Spawn = new GridPos(3, height - 3),
                Goal = new GridPos(width - 3, height - 3),
                Enemies = new List<EnemyDef>(),
                Plates = new List<PlateDef>(),
                Gates = new List<GateDef>(),
                Crystals = new List<CrystalDef>(),
                Checkpoints = new List<CheckpointDef>(),
                Hints = new List<HintDef>(),
            };
        }

        private static EnemyEntity CreateHammer(int tx = 12, int ty = 11, int tier = 0, int facing = -1)
        {
            return new EnemyEntity(new EnemyDef
            {
                Id = "dojo-hammer",
                Kind = EnemyKind.Stalker,
                Tx = tx,
                Ty = ty,
                Facing = facing,
                PatrolRange = 2,
            }, tier);
        }

        private static EnemyUpdateContext CreateContext(LevelData level, float playerCenterX, float playerFootY = 384f)
        {
            return new EnemyUpdateContext
            {
                Level = level,
                ExtraSolids = Array.Empty<SolidRect>(),
                PlayerRect = new RectF(playerCenterX - 9f, playerFootY - 30f, 18f, 30f),
                PlayerAlive = true,
                Events = new List<GameEvent>(),
            };
        }

        private static bool AllFinite(EnemyEntity e)
        {
            return !float.IsNaN(e.X) && !float.IsInfinity(e.X) &&
                   !float.IsNaN(e.Y) && !float.IsInfinity(e.Y) &&
                   !float.IsNaN(e.Vx) && !float.IsInfinity(e.Vx) &&
                   !float.IsNaN(e.Vy) && !float.IsInfinity(e.Vy);
        }

        [Test]
        public void VerticalSlam_EmitsWarnAndSlam_WithLockedTargetAndPullOutWindow()
        {
            LevelData level = BuildFlatArena();
            EnemyEntity hammer = CreateHammer(tx: 12, ty: 11, tier: 0, facing: -1);
            float hammerStartX = hammer.X + hammer.W * 0.5f;
            EnemyUpdateContext ctx = CreateContext(level, hammerStartX + 60f);

            int warnTick = -1;
            int slamTick = -1;
            EnemyState stateAfterSlam = EnemyState.Idle;
            for (int t = 1; t <= 180; t++)
            {
                hammer.Update(ctx);
                if (warnTick < 0 && ctx.Events.Exists(e => e.Type == GameEventType.HammerWarn)) warnTick = t;
                if (slamTick < 0 && ctx.Events.Exists(e => e.Type == GameEventType.HammerSlam))
                {
                    slamTick = t;
                    stateAfterSlam = hammer.State;
                }
            }

            Assert.Greater(warnTick, 0, "Vertical slam must emit HammerWarn.");
            Assert.Greater(slamTick, warnTick, "HammerSlam must follow HammerWarn.");
            Assert.AreEqual(78, slamTick - warnTick + 1, "Vertical slam windup must be 78 ticks.");
            List<GameEvent> slams = ctx.Events.FindAll(e => e.Type == GameEventType.HammerSlam);
            Assert.AreEqual(1, slams.Count, "Single cycle must emit exactly one slam.");
            Assert.AreNotEqual("sweep", slams[0].Id);
            Assert.AreEqual(hammerStartX, slams[0].X, 0.5f, "Vertical slam target X must stay locked.");
            Assert.AreEqual(EnemyState.Recover, stateAfterSlam, "Hammer must enter punishable pull-out window immediately after slam.");
        }

        [Test]
        public void DashBehindDuringLockedWindup_KeepsFacingAndTargetCommitted()
        {
            LevelData level = BuildFlatArena();
            EnemyEntity hammer = CreateHammer(tx: 12, ty: 11, tier: 4, facing: -1);
            float hammerCx = hammer.X + hammer.W * 0.5f;
            EnemyUpdateContext ctx = CreateContext(level, hammerCx + 50f);

            // Step until windup locks facing right (+1).
            int lockedFacing = 0;
            for (int t = 0; t < 30; t++)
            {
                hammer.Update(ctx);
                if (hammer.State == EnemyState.Charge)
                {
                    lockedFacing = hammer.Facing;
                    break;
                }
            }
            Assert.AreEqual(1, lockedFacing, "Hammer must face player (+1) when windup begins.");

            // Player dashes behind Hammer to the left during locked windup.
            ctx.PlayerRect = new RectF(hammerCx - 60f - 9f, 354f, 18f, 30f);
            bool sawSlam = false;
            for (int t = 0; t < 160; t++)
            {
                hammer.Update(ctx);
                if (hammer.State == EnemyState.Charge)
                {
                    Assert.AreEqual(1, hammer.Facing, "Hammer must NOT flip facing after windup locks.");
                }
                if (!sawSlam && ctx.Events.Exists(e => e.Type == GameEventType.HammerSlam))
                {
                    sawSlam = true;
                }
            }

            Assert.IsTrue(sawSlam, "Committed slam must still execute.");
            List<GameEvent> slams = ctx.Events.FindAll(e => e.Type == GameEventType.HammerSlam);
            Assert.AreEqual(1, slams.Count, "Dashing behind must cancel high-tier sweep follow-up.");
        }

        [Test]
        public void LowCeiling_CancelsLeapSlam_AndFallsBackSafely()
        {
            // Row 12 solid floor, row 9 solid ceiling -> only 2 tiles (64px) headroom < 96px minimum.
            LevelData lowCeil = BuildFlatArena(width: 32, height: 14, ceilingRow: 9);
            EnemyEntity hammer = CreateHammer(tx: 10, ty: 11, tier: 2, facing: 1);
            float startY = hammer.Y;
            float hammerCx = hammer.X + hammer.W * 0.5f;
            // Place player at ideal leap range (150px right).
            EnemyUpdateContext ctx = CreateContext(lowCeil, hammerCx + 150f);

            float minY = hammer.Y;
            for (int t = 0; t < 120; t++)
            {
                hammer.Update(ctx);
                if (hammer.Y < minY) minY = hammer.Y;
                Assert.IsTrue(AllFinite(hammer));
            }

            Assert.GreaterOrEqual(minY, startY - 1f, "Low ceiling must prevent leap-slam takeoff.");
        }

        [Test]
        public void CliffEdge_CancelsLeapSlam_AndDoesNotFallOff()
        {
            LevelData level = BuildFlatArena(width: 32, height: 14);
            // Carve a pit right after column 12 so leaping right would land in empty air.
            for (int x = 13; x <= 20; x++)
            {
                level.Grid[12 * level.Width + x] = (int)TileType.Empty;
                level.Grid[13 * level.Width + x] = (int)TileType.Empty;
            }
            EnemyEntity hammer = CreateHammer(tx: 11, ty: 11, tier: 2, facing: 1);
            float startY = hammer.Y;
            float hammerCx = hammer.X + hammer.W * 0.5f;
            EnemyUpdateContext ctx = CreateContext(level, hammerCx + 150f);

            for (int t = 0; t < 240; t++)
            {
                hammer.Update(ctx);
                Assert.LessOrEqual(hammer.Y, startY + 2f, "Hammer must not leap or walk into the pit.");
                Assert.Less(hammer.X + hammer.W, 13f * Tile + 4f, "Hammer must respect platform edge.");
            }
        }

        [Test]
        public void TierProgression_ZeroSlamOnly_TwoAddsLeap_FourAddsSweepAndSingleFollowUpCap()
        {
            // Tier 0: at leap distance (150px), must NOT jump (only steps forward / vertical slam).
            LevelData arena = BuildFlatArena();
            EnemyEntity t0 = CreateHammer(tx: 10, ty: 11, tier: 0, facing: 1);
            float t0StartY = t0.Y;
            EnemyUpdateContext ctx0 = CreateContext(arena, t0.X + t0.W * 0.5f + 150f);
            float t0MinY = t0.Y;
            for (int i = 0; i < 140; i++)
            {
                t0.Update(ctx0);
                if (t0.Y < t0MinY) t0MinY = t0.Y;
            }
            Assert.GreaterOrEqual(t0MinY, t0StartY - 1f, "Tier 0 must NOT use leap-slam.");
            Assert.IsFalse(ctx0.Events.Exists(e => e.Type == GameEventType.HammerSlam && e.Id == "sweep"),
                "Tier 0 must NOT emit sweep.");

            // Tier 2: clear headroom + safe landing at 150px -> MUST leap-slam!
            EnemyEntity t2 = CreateHammer(tx: 10, ty: 11, tier: 2, facing: 1);
            float t2StartX = t2.X;
            float t2StartY = t2.Y;
            EnemyUpdateContext ctx2 = CreateContext(arena, t2.X + t2.W * 0.5f + 150f);
            float t2MinY = t2.Y;
            for (int i = 0; i < 140; i++)
            {
                t2.Update(ctx2);
                if (t2.Y < t2MinY) t2MinY = t2.Y;
            }
            Assert.Less(t2MinY, t2StartY - 10f, "Tier 2 must leap airborne when headroom and landing are safe.");
            Assert.Greater(t2.X, t2StartX + 60f, "Tier 2 leap-slam must close significant horizontal distance.");
            Assert.IsTrue(ctx2.Events.Exists(e => e.Type == GameEventType.HammerSlam),
                "Tier 2 leap-slam must emit HammerSlam on landing.");

            // Tier 4: stationary close target -> VerticalSlam + single Sweep follow-up, then mandatory Recover (no 3rd hit).
            EnemyEntity t4 = CreateHammer(tx: 10, ty: 11, tier: 4, facing: 1);
            EnemyUpdateContext ctx4 = CreateContext(arena, t4.X + t4.W * 0.5f + 45f);
            bool sawRecoverInsideWindow = false;
            for (int i = 0; i < 220; i++)
            {
                t4.Update(ctx4);
                if (i == 200 && t4.State == EnemyState.Recover) sawRecoverInsideWindow = true;
            }
            List<GameEvent> t4Slams = ctx4.Events.FindAll(e => e.Type == GameEventType.HammerSlam);
            Assert.AreEqual(2, t4Slams.Count, "Tier 4 round must allow at most ONE follow-up before pull-out recovery.");
            Assert.AreNotEqual("sweep", t4Slams[0].Id);
            Assert.AreEqual("sweep", t4Slams[1].Id);
            Assert.IsTrue(sawRecoverInsideWindow, "Mandatory punishable recovery must follow the single follow-up.");
        }

        [Test]
        public void FreezePauseAndResume_DoesNotDuplicateShockwave()
        {
            LevelData level = BuildFlatArena();
            level.Id = "dojo"; // Allows Freeze energy activation in GameWorld.
            level.Enemies.Add(new EnemyDef
            {
                Id = "dojo-hammer",
                Kind = EnemyKind.Stalker,
                Tx = 12,
                Ty = 11,
                Facing = -1,
            });
            level.Spawn = new GridPos(10, 11);

            GameWorld world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            int totalSlams = 0;
            bool frozeOnce = false;

            for (int t = 0; t < 300; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(world.Tick);
                EnemyEntity hammer = world.Enemies[0];
                if (!frozeOnce && hammer.State == EnemyState.Charge && hammer.Telegraph > 0.85f)
                {
                    f.Freeze = true;
                    frozeOnce = true;
                }
                List<GameEvent> events = world.Step(f);
                if (events != null)
                {
                    for (int i = 0; i < events.Count; i++)
                    {
                        if (events[i].Type == GameEventType.HammerSlam) totalSlams++;
                    }
                }
                // Stop after first full slam + pull-out completes.
                if (totalSlams > 0 && hammer.State == EnemyState.Idle) break;
            }

            Assert.IsTrue(frozeOnce, "Test must activate Freeze during Hammer windup.");
            Assert.AreEqual(1, totalSlams, "Resuming from Freeze must NOT emit duplicate HammerSlam shockwaves.");
        }

        [Test]
        public void CoTestRooms_CastingAndRedShift_LoadAndStepSafely()
        {
            string[] rooms = { "casting", "red-shift" };
            for (int r = 0; r < rooms.Length; r++)
            {
                LevelData level = MapLibrary.Build(rooms[r]);
                Result<LevelData> valid = LevelValidator.ValidateLevel(level);
                Assert.IsTrue(valid.Ok, valid.Error);

                GameWorld w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
                EnemyEntity hammer = w.Enemies.Find(e => e.Id == "dojo-hammer");
                Assert.IsNotNull(hammer, rooms[r] + " must contain dojo-hammer.");
                Assert.AreEqual(9, hammer.MaxHp, "dojo-hammer MaxHp must remain 9.");

                for (int t = 0; t < 360; t++)
                {
                    InputFrame f = InputFrame.CreateEmpty(w.Tick);
                    float px = w.Player.X + w.Player.W * 0.5f;
                    float hx = hammer.X + hammer.W * 0.5f;
                    if (Math.Abs(hx - px) > 70f) f.MoveX = hx > px ? 1f : -1f;
                    w.Step(f);
                    Assert.IsTrue(AllFinite(hammer), rooms[r] + " hammer coordinates became invalid.");
                    Assert.Less(hammer.Y, level.Height * Tile, rooms[r] + " hammer fell out of room.");
                }
            }
        }

        [Test]
        public void FourTrajectories_NoInfiniteLoop_NoFallOff_NoStuck()
        {
            LevelData level = BuildFlatArena(width: 32, height: 14);
            // Carve a pit to the left of column 6 and right of column 25 for edge-hugging checks.
            for (int x = 1; x < 6; x++)
            {
                level.Grid[12 * level.Width + x] = (int)TileType.Empty;
                level.Grid[13 * level.Width + x] = (int)TileType.Empty;
            }
            for (int x = 26; x < 31; x++)
            {
                level.Grid[12 * level.Width + x] = (int)TileType.Empty;
                level.Grid[13 * level.Width + x] = (int)TileType.Empty;
            }

            // 1. Stationary player in front
            {
                EnemyEntity h = CreateHammer(tx: 15, ty: 11, tier: 4, facing: -1);
                EnemyUpdateContext ctx = CreateContext(level, h.X + h.W * 0.5f - 50f);
                int slams = 0;
                for (int t = 0; t < 600; t++)
                {
                    h.Update(ctx);
                    Assert.IsTrue(AllFinite(h));
                    slams = ctx.Events.FindAll(e => e.Type == GameEventType.HammerSlam).Count;
                }
                Assert.GreaterOrEqual(slams, 2, "Stationary trajectory must complete multiple cycles.");
                Assert.LessOrEqual(slams, 8, "Stationary trajectory must not spam slams infinitely.");
            }

            // 2. Continuous retreat
            {
                EnemyEntity h = CreateHammer(tx: 12, ty: 11, tier: 2, facing: 1);
                float startX = h.X;
                float playerX = h.X + h.W * 0.5f + 130f;
                EnemyUpdateContext ctx = CreateContext(level, playerX);
                for (int t = 0; t < 600; t++)
                {
                    if (playerX < 25f * Tile) playerX += 0.6f;
                    ctx.PlayerRect = new RectF(playerX - 9f, 354f, 18f, 30f);
                    h.Update(ctx);
                    Assert.IsTrue(AllFinite(h));
                    Assert.GreaterOrEqual(h.X, 6f * Tile - 2f);
                    Assert.LessOrEqual(h.X + h.W, 26f * Tile + 2f);
                }
                Assert.Greater(h.X, startX + 32f, "Hammer should advance when player continuously retreats.");
            }

            // 3. Jump overhead repeatedly
            {
                EnemyEntity h = CreateHammer(tx: 15, ty: 11, tier: 4, facing: -1);
                float anchorX = h.X + h.W * 0.5f;
                EnemyUpdateContext ctx = CreateContext(level, anchorX - 45f);
                int slams = 0;
                for (int t = 0; t < 600; t++)
                {
                    int cycle = t % 120;
                    float px = cycle < 60 ? anchorX - 45f : anchorX + 45f;
                    float py = (cycle >= 45 && cycle <= 75) ? 300f : 384f;
                    ctx.PlayerRect = new RectF(px - 9f, py - 30f, 18f, 30f);
                    h.Update(ctx);
                    Assert.IsTrue(AllFinite(h));
                    slams = ctx.Events.FindAll(e => e.Type == GameEventType.HammerSlam).Count;
                }
                Assert.GreaterOrEqual(slams, 2, "Jump-overhead trajectory must not softlock Hammer.");
            }

            // 4. Repeated edge hugging
            {
                EnemyEntity h = CreateHammer(tx: 24, ty: 11, tier: 2, facing: 1);
                float startY = h.Y;
                EnemyUpdateContext ctx = CreateContext(level, 28f * Tile);
                for (int t = 0; t < 600; t++)
                {
                    float px = (t % 90 < 45) ? 27.5f * Tile : 28.5f * Tile;
                    ctx.PlayerRect = new RectF(px - 9f, 354f, 18f, 30f);
                    h.Update(ctx);
                    Assert.IsTrue(AllFinite(h));
                    Assert.LessOrEqual(h.Y, startY + 2f, "Edge-hugging trajectory must not make Hammer fall into pit.");
                    Assert.LessOrEqual(h.X + h.W, 26f * Tile + 4f, "Hammer must stay on safe platform edge.");
                }
            }
        }

        // ---- R2 P0 regression & verification tests ----

        [TestCase(65f, -1)]
        [TestCase(65f, 1)]
        [TestCase(80f, -1)]
        [TestCase(80f, 1)]
        [TestCase(84f, -1)]
        [TestCase(84f, 1)]
        [TestCase(85f, -1)]
        [TestCase(85f, 1)]
        [TestCase(86f, -1)]
        [TestCase(86f, 1)]
        [TestCase(89f, -1)]
        [TestCase(89f, 1)]
        [TestCase(90f, -1)]
        [TestCase(90f, 1)]
        [TestCase(91f, -1)]
        [TestCase(91f, 1)]
        [TestCase(120f, -1)]
        [TestCase(120f, 1)]
        [TestCase(150f, -1)]
        [TestCase(150f, 1)]
        public void R2_StationaryTarget_BothSides_HitsWithin1200Ticks(float distancePx, int side)
        {
            LevelData arena = EnemyLibrary.Arena("Hammer");
            GameWorld world = new GameWorld(arena, GameConstants.DefaultSeed, GameMode.Playing);
            EnemyEntity hammer = world.Enemies[0];
            Assert.AreEqual("dojo-hammer", hammer.Id);

            float hammerCenterX = hammer.X + hammer.W * 0.5f;
            float playerCenterX = hammerCenterX + side * distancePx;
            world.Player.X = playerCenterX - world.Player.W * 0.5f;
            world.Player.Y = 12f * Tile - world.Player.H;
            world.Player.Vx = 0f;
            world.Player.Vy = 0f;
            world.Player.Grounded = true;

            int startHp = world.Player.Hp;
            float lastWarnDist = -1f;
            float triggerDistOnHit = -1f;
            float impactDistOnHit = -1f;
            int firstHitTick = -1;
            int whiffCount = 0;

            for (int t = 1; t <= 1200; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(world.Tick);
                List<GameEvent> events = world.Step(f);
                if (events != null)
                {
                    for (int i = 0; i < events.Count; i++)
                    {
                        GameEvent ev = events[i];
                        if (ev.Type == GameEventType.HammerWarn)
                        {
                            float pcx = world.Player.X + world.Player.W * 0.5f;
                            lastWarnDist = Math.Abs(pcx - ev.X);
                        }
                        else if (ev.Type == GameEventType.HammerSlam)
                        {
                            float pcx = world.Player.X + world.Player.W * 0.5f;
                            float impactDistX = Math.Abs(pcx - ev.X);
                            float impactDistY = Math.Abs(world.Player.Y - ev.Y);
                            bool isSweep = ev.Id == "sweep";
                            bool exactHit = impactDistX < (isSweep ? 64f : 85f) && impactDistY < (isSweep ? 30f : 43f);
                            if (exactHit && firstHitTick < 0)
                            {
                                firstHitTick = t;
                                triggerDistOnHit = lastWarnDist;
                                impactDistOnHit = impactDistX;
                            }
                            else if (!exactHit && firstHitTick < 0)
                            {
                                whiffCount++;
                            }
                        }
                    }
                }
                if (firstHitTick > 0)
                {
                    break;
                }
            }

            TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "[R2 Range] side={0:+0;-0} dist={1:F0}px -> triggerDist={2:F2}px impactDist={3:F2}px firstHitTick={4} whiffs={5} hp={6}/{7}",
                side, distancePx, triggerDistOnHit, impactDistOnHit, firstHitTick, whiffCount, world.Player.Hp, startHp));

            Assert.Greater(firstHitTick, 0, "Hammer must hit stationary target within 1200 ticks.");
            Assert.LessOrEqual(firstHitTick, 1200);
            Assert.Less(triggerDistOnHit, 85f, "Vertical slam trigger distance must lie strictly inside < 85px hit window.");
            Assert.Less(impactDistOnHit, 85f, "Impact distance must lie strictly inside < 85px hit window.");
            Assert.AreEqual(0, whiffCount, "Stationary same-floor target must suffer zero whiffs before first hit.");
            Assert.Less(world.Player.Hp, startHp, "GameWorld must actually apply HammerSlam damage to the player.");
        }

        [Test]
        public void R2_WhiffThenReposition_StepsCloserAndLandsNextHit()
        {
            LevelData arena = EnemyLibrary.Arena("Hammer");
            EnemyEntity hammer = new EnemyEntity(arena.Enemies[0], tier: 0);
            float hammerCx = hammer.X + hammer.W * 0.5f;
            // Start in slam range (60px left) so Hammer commits immediately.
            EnemyUpdateContext ctx = CreateContext(arena, hammerCx - 60f);

            int firstWarnTick = -1;
            int firstSlamTick = -1;
            float firstSlamX = 0f;
            bool movedOut = false;
            int secondWarnTick = -1;
            float secondWarnDist = -1f;
            float secondImpactDist = -1f;

            for (int t = 1; t <= 480; t++)
            {
                hammer.Update(ctx);
                if (firstWarnTick < 0 && ctx.Events.Exists(e => e.Type == GameEventType.HammerWarn))
                {
                    firstWarnTick = t;
                }
                if (firstWarnTick > 0 && !movedOut && t == firstWarnTick + 30)
                {
                    // Retreat just outside 85px hit radius during windup to force a clean whiff.
                    movedOut = true;
                    ctx.PlayerRect = new RectF(hammerCx - 92f - 9f, 354f, 18f, 30f);
                }
                List<GameEvent> slams = ctx.Events.FindAll(e => e.Type == GameEventType.HammerSlam);
                if (firstSlamTick < 0 && slams.Count >= 1)
                {
                    firstSlamTick = t;
                    firstSlamX = slams[0].X;
                }
                if (firstSlamTick > 0 && secondWarnTick < 0 &&
                    ctx.Events.FindAll(e => e.Type == GameEventType.HammerWarn).Count >= 2)
                {
                    secondWarnTick = t;
                    float pcx = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
                    secondWarnDist = Math.Abs(pcx - (hammer.X + hammer.W * 0.5f));
                }
                if (slams.Count >= 2)
                {
                    float pcx = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
                    secondImpactDist = Math.Abs(pcx - slams[1].X);
                    break;
                }
            }

            Assert.Greater(firstSlamTick, 0, "Initial committed slam must still fire after player steps back.");
            Assert.GreaterOrEqual(Math.Abs((hammerCx - 92f) - firstSlamX), 85f, "Initial slam must whiff at 92px.");
            Assert.Greater(secondWarnTick, firstSlamTick, "Hammer must re-engage after whiff.");
            Assert.Less(secondWarnDist, 72f, "After whiffing, Hammer must step closer before swinging again.");
            Assert.Less(secondImpactDist, 85f, "Re-positioned slam must land inside < 85px hit window.");
        }

        [Test]
        public void R2_DashBehindDuringWindup_EvadesAndPunishesInRecovery()
        {
            LevelData arena = EnemyLibrary.Arena("Hammer");
            GameWorld world = new GameWorld(arena, GameConstants.DefaultSeed, GameMode.Playing);
            EnemyEntity hammer = world.Enemies[0];
            float hammerStartCx = hammer.X + hammer.W * 0.5f;
            world.Player.X = hammerStartCx - 65f - world.Player.W * 0.5f;
            world.Player.Y = 12f * Tile - world.Player.H;
            world.Player.Vx = 0f;
            world.Player.Vy = 0f;
            world.Player.Grounded = true;

            int startHp = world.Player.Hp;
            int startHammerHp = hammer.Hp;
            bool chargeStarted = false;
            bool dashed = false;
            bool sawSlam = false;
            bool punished = false;
            bool slashedInRecover = false;
            int lockedFacing = 0;

            for (int t = 1; t <= 360; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(world.Tick);
                float pcx = world.Player.X + world.Player.W * 0.5f;
                float hcx = hammer.X + hammer.W * 0.5f;

                if (!chargeStarted && hammer.State == EnemyState.Charge)
                {
                    chargeStarted = true;
                    lockedFacing = hammer.Facing;
                }

                if (chargeStarted && !sawSlam)
                {
                    // Dash right past Hammer and clear the 85px shockwave radius before impact.
                    if (!dashed)
                    {
                        f.DashPressed = true;
                        f.MoveX = 1f;
                        dashed = true;
                    }
                    else if (pcx < hcx + 96f)
                    {
                        f.MoveX = 1f;
                    }
                }
                else if (sawSlam && hammer.State == EnemyState.Recover && !slashedInRecover)
                {
                    // Turn back and punish Hammer's exposed back during pull-out recovery.
                    f.MoveX = -1f;
                    if (pcx - hcx <= 50f)
                    {
                        f.SlashPressed = true;
                        slashedInRecover = true;
                    }
                }

                List<GameEvent> events = world.Step(f);
                if (chargeStarted && (hammer.State == EnemyState.Charge || hammer.State == EnemyState.Recover))
                {
                    Assert.AreEqual(lockedFacing, hammer.Facing, "Hammer must keep locked facing through windup and recovery.");
                }
                if (events != null)
                {
                    for (int i = 0; i < events.Count; i++)
                    {
                        if (events[i].Type == GameEventType.HammerSlam)
                        {
                            sawSlam = true;
                            float impactDist = Math.Abs((world.Player.X + world.Player.W * 0.5f) - events[i].X);
                            Assert.GreaterOrEqual(impactDist, 85f, "Player dashing behind must cleanly clear the slam radius.");
                        }
                        if (events[i].Type == GameEventType.EnemyHit && events[i].Id == "dojo-hammer")
                        {
                            punished = true;
                        }
                    }
                }
                if (punished)
                {
                    break;
                }
            }

            Assert.IsTrue(chargeStarted, "Hammer must enter Charge windup.");
            Assert.AreEqual(-1, lockedFacing, "Hammer must lock facing left toward player.");
            Assert.IsTrue(sawSlam, "Committed slam must execute.");
            Assert.AreEqual(startHp, world.Player.Hp, "Player must evade the slam cleanly with 0 damage.");
            Assert.IsTrue(slashedInRecover, "Player must be able to slash during pull-out recovery.");
            Assert.IsTrue(punished, "Punish slash during recovery must hit Hammer.");
            Assert.Less(hammer.Hp, startHammerHp, "Hammer HP must drop from the punish slash.");
        }

        [Test]
        public void R2_CastingLowRoad_AndRedShiftPlatforms_DoNotAggroThroughFloor()
        {
            // casting: R14 (64px below R12) and R15 (96px below R12) are outside Hammer's slam hitbox & vertical aggro band.
            LevelData casting = MapLibrary.Build("casting");
            EnemyEntity castingHammer = new EnemyEntity(casting.Enemies.Find(e => e.Id == "dojo-hammer"), ChapterRun.Zone("casting"));
            float castingStartX = castingHammer.X;
            float castingStartCx = castingHammer.X + castingHammer.W * 0.5f;
            float[] lowRoadFootYs = { 14f * Tile, 15f * Tile };
            for (int i = 0; i < lowRoadFootYs.Length; i++)
            {
                EnemyEntity h = new EnemyEntity(casting.Enemies.Find(e => e.Id == "dojo-hammer"), ChapterRun.Zone("casting"));
                EnemyUpdateContext ctx = CreateContext(casting, castingStartCx - 160f, lowRoadFootYs[i]);
                for (int t = 0; t < 240; t++)
                {
                    h.Update(ctx);
                }
                Assert.AreEqual(castingStartX, h.X, 0.5f, "casting Hammer must not chase player across R12 when player is in slag trough.");
                Assert.AreEqual(0, ctx.Events.FindAll(e => e.Type == GameEventType.HammerSlam).Count,
                    "casting Hammer must not slam empty air above slag trough.");
            }

            // red-shift: row-10 shock platform (64px above row-12 floor) must not trigger blind chasing/slams.
            LevelData redShift = MapLibrary.Build("red-shift");
            EnemyEntity rsHammer = new EnemyEntity(redShift.Enemies.Find(e => e.Id == "dojo-hammer"), ChapterRun.Zone("red-shift"));
            float rsStartX = rsHammer.X;
            float rsStartCx = rsHammer.X + rsHammer.W * 0.5f;
            EnemyUpdateContext rsCtx = CreateContext(redShift, rsStartCx - 120f, 10f * Tile);
            for (int t = 0; t < 240; t++)
            {
                rsHammer.Update(rsCtx);
            }
            Assert.AreEqual(rsStartX, rsHammer.X, 0.5f, "red-shift Hammer must not blindly chase player perched on row-10 shock platform.");
            Assert.AreEqual(0, rsCtx.Events.FindAll(e => e.Type == GameEventType.HammerSlam).Count,
                "red-shift Hammer must not slam empty floor under row-10 shock platform.");
        }
    }
}
