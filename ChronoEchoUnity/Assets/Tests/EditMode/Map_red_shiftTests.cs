using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    /// <summary>
    /// EditMode tests for the red-shift trial room (余烬围场).
    /// Verifies route contract (46x14, spawn/goal/enemies/crystals), LevelValidator,
    /// layered arena geometry (central furnace core / outer ring / shock platforms),
    /// deflector sightlines, anti-cheese exit lock, wall escape, no-simultaneous-sandwich,
    /// relay-first mainline (no freeze), ground-first alternate route (no freeze),
    /// deliberate failure + recovery, and 30/60/144 Hz determinism.
    /// </summary>
    [TestFixture]
    public class Map_red_shiftTests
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

        private static EnemyEntity FindEnemy(GameWorld w, string id)
        {
            for (int i = 0; i < w.Enemies.Count; i++)
            {
                if (w.Enemies[i].Id == id) return w.Enemies[i];
            }
            return null;
        }

        /// <summary>
        /// Deterministic no-freeze input driver for red-shift.
        /// Supports two tactical orders:
        ///   relayFirst = true  -> Climb outer ring / center deck to destroy relay(25,7) first,
        ///                         then clear forge-guard(13,11) and dojo-hammer(34,11).
        ///   relayFirst = false -> Clear forge-guard(13,11) and dojo-hammer(34,11) first using
        ///                         the furnace baffle cover and shock platform, then destroy relay(25,7).
        /// </summary>
        private static InputFrame BuildCombatInput(GameWorld w, int localTick, bool relayFirst, ref bool attackToggle)
        {
            InputFrame f = InputFrame.CreateEmpty(w.Tick);
            f.Freeze = false; // No-freeze challenge across both mainline & alternate routes!

            float px = (w.Player.X + w.Player.W * 0.5f) / Tile;
            float pFootY = (w.Player.Y + w.Player.H) / Tile;

            EnemyEntity relay = FindEnemy(w, "relay");
            EnemyEntity fg = FindEnemy(w, "forge-guard");
            EnemyEntity hammer = FindEnemy(w, "dojo-hammer");

            EnemyEntity target = null;
            if (relayFirst)
            {
                if (relay != null && relay.Alive) target = relay;
                else if (hammer != null && hammer.Alive) target = hammer;
                else if (fg != null && fg.Alive) target = fg;
            }
            else
            {
                if (fg != null && fg.Alive) target = fg;
                else if (hammer != null && hammer.Alive) target = hammer;
                else if (relay != null && relay.Alive) target = relay;
            }

            if (target == null)
            {
                // All enemies cleared: head straight to Goal (42, 11).
                if (px < 42.3f) f.MoveX = 1f;
                else if (px > 42.7f) f.MoveX = -1f;
                // Drop through one-way platforms if still elevated above row 11.
                if (pFootY < 11.5f && w.Player.Grounded)
                {
                    f.MoveY = 1f;
                    if (localTick % 16 == 0) f.JumpPressed = true;
                }
                return f;
            }

            float tx = (target.X + target.W * 0.5f) / Tile;
            float tFootY = (target.Y + target.H) / Tile;
            float dx = tx - px;
            float dy = tFootY - pFootY;
            float absDx = Math.Abs(dx);

            // Navigate vertically to target layer.
            if (target.Id == "relay")
            {
                // Relay sits at (25,7) above the row-8 one-way furnace deck (x=19..29).
                // Step up via left shock platform (x=10..14, y=10) -> central deck (x=19..29, y=8).
                if (pFootY > 8.2f)
                {
                    if (px < 12.2f)
                    {
                        f.MoveX = 1f;
                        if (w.Player.Grounded && px > 3.2f && px < 11.5f && localTick % 26 == 0)
                        {
                            f.JumpPressed = true;
                            f.JumpHeld = true;
                        }
                    }
                    else if (px < 20.5f)
                    {
                        f.MoveX = 1f;
                        // Jump onto row-8 deck (from either row-10 shock plat or row-11 floor).
                        if (w.Player.Grounded && px > 12.8f && px < 19.5f && localTick % 20 == 0)
                        {
                            f.JumpPressed = true;
                            f.JumpHeld = true;
                        }
                    }
                    else
                    {
                        f.MoveX = -0.3f;
                        if (w.Player.Grounded && localTick % 24 == 0)
                        {
                            f.JumpPressed = true;
                            f.JumpHeld = true;
                        }
                    }
                    if (!w.Player.Grounded && w.Player.Vy < 0f) f.JumpHeld = true;
                }
                else
                {
                    // On row 8 deck (or higher): close to slash distance.
                    if (absDx > 1.05f) f.MoveX = dx > 0f ? 1f : -1f;
                    if (pFootY < 7.8f && w.Player.Grounded)
                    {
                        // Drop down from row-5/6 bridge onto row-8 relay deck.
                        f.MoveY = 1f;
                        if (localTick % 16 == 0) f.JumpPressed = true;
                    }
                }
            }
            else if (target.Id == "dojo-hammer")
            {
                // Drop from upper levels toward row 11, or dodge up onto right shock platform
                // (x=32..36, y=10) whenever dojo-hammer is near slam release.
                bool hammerAboutToSlam = target.State == EnemyState.Charge && target.Telegraph > 0.55f && absDx < 3.0f;
                if (hammerAboutToSlam)
                {
                    // Retreat onto row-10 shock-absorbing platform (immune to slam band!).
                    if (pFootY > 10.2f && w.Player.Grounded)
                    {
                        f.JumpPressed = true;
                        f.JumpHeld = true;
                    }
                    if (absDx < 2.2f) f.MoveX = dx > 0f ? -1f : 1f;
                }
                else
                {
                    if (pFootY < 11.2f && w.Player.Grounded && absDx < 4.5f)
                    {
                        // Drop through platform directly to duel floor behind/beside hammer.
                        f.MoveY = 1f;
                        if (localTick % 16 == 0) f.JumpPressed = true;
                    }
                    else if (absDx > 1.25f)
                    {
                        f.MoveX = dx > 0f ? 1f : -1f;
                    }
                }
                if (!w.Player.Grounded && w.Player.Vy < 0f && hammerAboutToSlam) f.JumpHeld = true;
            }
            else
            {
                // forge-guard (Hunter): follow it across both floor and elevated platforms!
                if (dy < -1.0f && w.Player.Grounded && localTick % 20 == 0)
                {
                    f.JumpPressed = true;
                    f.JumpHeld = true;
                }
                else if (dy > 1.0f && pFootY < 11.2f && w.Player.Grounded)
                {
                    if (pFootY > 8.6f && pFootY < 9.4f)
                    {
                        f.MoveX = dx >= 0f ? 1f : -1f;
                    }
                    else
                    {
                        f.MoveY = 1f;
                        if (localTick % 16 == 0) f.JumpPressed = true;
                    }
                }
                if (!w.Player.Grounded && w.Player.Vy < 0f && dy < -0.5f) f.JumpHeld = true;
                if (absDx > 0.95f) f.MoveX = dx > 0f ? 1f : -1f;
            }

            // Face and attack when close enough on the same elevation band.
            bool sameBand = Math.Abs(dy) < 1.25f || (target.Id == "forge-guard" && Math.Abs(dy) < 1.6f && pFootY > 11.0f);
            if (absDx < 1.85f && sameBand)
            {
                f.MoveX = dx >= 0f ? 0.6f : -0.6f;
                if (w.Player.SlashCooldownTicks == 0)
                {
                    f.SlashPressed = true;
                    attackToggle = !attackToggle;
                }
            }
            else if (target.Id == "relay" && absDx < 1.6f && dy < -0.5f && dy > -2.5f && w.Player.SlashCooldownTicks == 0)
            {
                f.MoveY = -1f;
                f.SlashPressed = true;
            }
            else if (target.Id == "forge-guard" && absDx < 1.4f && dy < -1.0f && dy > -2.6f && w.Player.SlashCooldownTicks == 0)
            {
                f.MoveY = -1f;
                f.SlashPressed = true;
            }

            return f;
        }

        [Test]
        public void StructureAndAnchorsAreValid()
        {
            LevelData level = MapLibrary.Build("red-shift");
            LevelData second = MapLibrary.Build("red-shift");
            Result<LevelData> validation = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validation.Ok, validation.Error);

            Assert.AreEqual("red-shift", level.Id);
            Assert.AreEqual(46, level.Width);
            Assert.AreEqual(14, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(11, level.Spawn.Ty);
            Assert.AreEqual(42, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(level, 42, 11));
            Assert.AreEqual(TileType.Solid, TileAt(level, 42, 12));

            // Single Goal tile check.
            int goalCount = 0;
            for (int ty = 0; ty < level.Height; ty++)
                for (int tx = 0; tx < level.Width; tx++)
                    if (TileAt(level, tx, ty) == TileType.Goal) goalCount++;
            Assert.AreEqual(1, goalCount);

            // Route contract: no plates / gates / checkpoints / boss.
            Assert.AreEqual(0, level.Plates.Count);
            Assert.AreEqual(0, level.Gates.Count);
            Assert.AreEqual(0, level.Checkpoints.Count);
            Assert.IsNull(level.Boss);

            // Exact 3 enemy IDs, kinds, positions, facing.
            Assert.AreEqual(3, level.Enemies.Count);
            Assert.AreEqual("forge-guard", level.Enemies[0].Id);
            Assert.AreEqual(EnemyKind.Stalker, level.Enemies[0].Kind);
            Assert.AreEqual(13, level.Enemies[0].Tx);
            Assert.AreEqual(11, level.Enemies[0].Ty);
            Assert.AreEqual(-1, level.Enemies[0].Facing);

            Assert.AreEqual("relay", level.Enemies[1].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[1].Kind);
            Assert.AreEqual(25, level.Enemies[1].Tx);
            Assert.AreEqual(7, level.Enemies[1].Ty);
            Assert.AreEqual(-1, level.Enemies[1].Facing);

            Assert.AreEqual("dojo-hammer", level.Enemies[2].Id);
            Assert.AreEqual(EnemyKind.Stalker, level.Enemies[2].Kind);
            Assert.AreEqual(34, level.Enemies[2].Tx);
            Assert.AreEqual(11, level.Enemies[2].Ty);
            Assert.AreEqual(-1, level.Enemies[2].Facing);

            // Optional crystals remain on open cells and cannot block the exit.
            Assert.AreEqual(2, level.Crystals.Count);
            Assert.AreEqual("cell12", level.Crystals[0].Id);
            Assert.AreEqual(12, level.Crystals[0].Tx);
            Assert.AreEqual(8, level.Crystals[0].Ty);
            Assert.AreEqual(TileType.Empty, TileAt(level, 12, 8));
            Assert.AreEqual("cell35", level.Crystals[1].Id);
            Assert.AreEqual(35, level.Crystals[1].Tx);
            Assert.AreEqual(8, level.Crystals[1].Ty);
            Assert.AreEqual(TileType.Empty, TileAt(level, 35, 8));

            // Ground lane row 10..11 under furnace wings must stay open (64px headroom).
            for (int tx = 1; tx <= 44; tx++)
            {
                Assert.AreNotEqual(TileType.Solid, TileAt(level, tx, 11), "Floor lane open at x=" + tx);
                Assert.AreNotEqual(TileType.Solid, TileAt(level, tx, 10), "Headroom row 10 open at x=" + tx);
                Assert.AreEqual(TileType.Solid, TileAt(level, tx, 12), "Floor solid at x=" + tx);
            }

            // Central furnace deflector wings: solid at (19..20, 9) and (28..29, 9).
            Assert.AreEqual(TileType.Solid, TileAt(level, 19, 9));
            Assert.AreEqual(TileType.Solid, TileAt(level, 20, 9));
            Assert.AreEqual(TileType.Solid, TileAt(level, 28, 9));
            Assert.AreEqual(TileType.Solid, TileAt(level, 29, 9));

            // Outer ring & relay deck & shock platforms (all OneWay).
            for (int tx = 18; tx <= 26; tx++) Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 5), "High ring bridge x=" + tx);
            for (int tx = 19; tx <= 29; tx++) Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 8), "Central relay deck x=" + tx);
            for (int tx = 4; tx <= 7; tx++) Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 10), "Observation perch x=" + tx);
            for (int tx = 10; tx <= 14; tx++) Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 10), "Left shock platform x=" + tx);
            for (int tx = 32; tx <= 36; tx++) Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 10), "Right shock platform x=" + tx);

            // Sightline design: furnace deflector wings block relay(25,7) -> ground guards,
            // while central relay deck stays visibly open.
            RaycastHit hitLeftGuard = Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(),
                25.5f * Tile, 7.5f * Tile, 13.5f * Tile, 11.53f * Tile);
            RaycastHit hitRightHammer = Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(),
                25.5f * Tile, 7.5f * Tile, 34.5f * Tile, 11.53f * Tile);
            RaycastHit hitCenterDeck = Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(),
                25.5f * Tile, 7.5f * Tile, 21.5f * Tile, 7.5f * Tile);
            Assert.IsTrue(hitLeftGuard.Hit, "Left furnace wing must shield forge-guard from relay line-of-sight.");
            Assert.IsTrue(hitRightHammer.Hit, "Right furnace wing must shield dojo-hammer from relay line-of-sight.");
            Assert.IsFalse(hitCenterDeck.Hit, "Central relay deck must have clean sightline to relay.");

            // Risk-free spawn observation: outside forge-guard detection (280px) & relay range (420px).
            float spawnToGuard = Math.Abs(13.5f - 3.5f) * Tile;
            float dxR = (25.5f - 3.5f) * Tile;
            float dyR = (7.5f - 11.5f) * Tile;
            float spawnToRelay = (float)Math.Sqrt(dxR * dxR + dyR * dyR);
            Assert.Greater(spawnToGuard, 280f, "Spawn must be outside forge-guard aggro radius.");
            Assert.Greater(spawnToRelay, 420f, "Spawn must be outside relay turret radius.");

            // Build() must return independent data every call.
            Assert.AreNotSame(level, second);
            Assert.AreNotSame(level.Grid, second.Grid);
            Assert.AreNotSame(level.Enemies, second.Enemies);
            second.Grid[3 * second.Width + 3] = (int)TileType.Solid;
            Assert.AreEqual(TileType.Empty, TileAt(level, 3, 3));
        }

        [Test]
        public void HoldingRightCannotCheesePastLivingEnemies()
        {
            LevelData level = MapLibrary.Build("red-shift");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            for (int i = 0; i < 900 && !w.Cleared; i++)
            {
                InputFrame f = InputFrame.CreateEmpty(w.Tick);
                f.MoveX = 1f;
                w.Step(f);
            }
            WorldView end = w.ToWorldView();
            int aliveCount = 0;
            for (int i = 0; i < end.Enemies.Count; i++)
                if (end.Enemies[i].Alive) aliveCount++;

            TestContext.Out.WriteLine(string.Format(
                "[Cheese] cleared={0} cx={1:F2} alive={2} deaths={3}",
                end.Cleared, CenterX(end.Player), aliveCount, end.DeathCount));

            Assert.IsFalse(end.Cleared, "Trial exit must stay locked while any guard or relay lives.");
            Assert.Greater(aliveCount, 0, "Holding right must not clear the arena.");
            Assert.IsFalse(ChapterRun.TrialReady(2, end.EchoBounceCount, end.ParryCount, aliveCount));
        }

        [Test]
        public void ShockPlatformsAreAboveHammerSlamBandAndWallsAllowEscape()
        {
            LevelData level = MapLibrary.Build("red-shift");
            var hammer = new EnemyEntity(level.Enemies[2]);
            float hammerCenterY = hammer.Y + hammer.H * 0.5f;
            float platTopY = 10f * Tile;
            float playerTopOnPlat = platTopY - GameConstants.PlayerH;

            // GameWorld checks Math.Abs(Player.Y - attack.Y) < 43f for vertical HammerSlam hit.
            Assert.GreaterOrEqual(Math.Abs(playerTopOnPlat - hammerCenterY), 43f,
                "Standing on row-10 shock platform must completely clear HammerSlam vertical hitbox.");
            Assert.AreEqual(TileType.OneWay, TileAt(level, 34, 10), "Right shock platform must be droppable OneWay.");
            Assert.AreEqual(TileType.OneWay, TileAt(level, 12, 10), "Left shock platform must be droppable OneWay.");

            // Wall escape test: spawn near left wall, run left and wall-jump repeatedly to reach upper outer ring.
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            float minY = FootY(w.ToWorldView().Player);
            for (int i = 0; i < 240; i++)
            {
                InputFrame f = InputFrame.CreateEmpty(w.Tick);
                f.MoveX = -1f;
                if (i == 10 || i == 42 || i == 74) f.JumpPressed = true;
                if ((i >= 10 && i < 32) || (i >= 42 && i < 64) || (i >= 74 && i < 96)) f.JumpHeld = true;
                w.Step(f);
                float fy = FootY(w.ToWorldView().Player);
                if (fy < minY) minY = fy;
            }
            TestContext.Out.WriteLine(string.Format("[WallEscape-L] minFootY={0:F2} (floor=12.00, ledge=8.00)", minY));
            Assert.Less(minY, 9.0f, "Player must be able to wall-jump off the left wall onto the outer ring escape route.");
        }

        [Test]
        public void ThreeEnemiesNeverSimultaneouslyWindUpTogether()
        {
            LevelData level = MapLibrary.Build("red-shift");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            int maxSimultaneousWindups = 0;

            for (int i = 0; i < 1200; i++)
            {
                InputFrame f = InputFrame.CreateEmpty(w.Tick);
                float px = (w.Player.X + w.Player.W * 0.5f) / Tile;
                // Sweep back and forth across mid-arena to provoke all three enemies.
                f.MoveX = (i / 180) % 2 == 0 ? 1f : -1f;
                if (i % 75 == 10) f.JumpPressed = true;
                if (i % 75 >= 10 && i % 75 < 30) f.JumpHeld = true;
                if (px > 40f) f.MoveX = -1f;
                if (px < 5f) f.MoveX = 1f;
                w.Step(f);

                int windups = 0;
                for (int e = 0; e < w.Enemies.Count; e++)
                {
                    EnemyEntity en = w.Enemies[e];
                    if (en.Alive && (en.State == EnemyState.Charge || en.State == EnemyState.Telegraph))
                        windups++;
                }
                if (windups > maxSimultaneousWindups) maxSimultaneousWindups = windups;
            }

            TestContext.Out.WriteLine(string.Format("[AntiSandwich] maxSimultaneousWindups={0}", maxSimultaneousWindups));
            Assert.LessOrEqual(maxSimultaneousWindups, 2,
                "All 3 enemies must never wind up simultaneously into an unsolvable sandwich.");
        }

        [Test]
        public void MainlineRelayFirstClearsWithoutFreeze()
        {
            LevelData level = MapLibrary.Build("red-shift");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            var killOrder = new List<string>();
            var aliveSet = new HashSet<string> { "forge-guard", "relay", "dojo-hammer" };
            bool attackToggle = false;
            int minEnergy = w.Energy;

            for (int i = 0; i < 4200 && !w.Cleared; i++)
            {
                w.Step(BuildCombatInput(w, i, true, ref attackToggle));
                if (w.Energy < minEnergy) minEnergy = w.Energy;
                for (int e = 0; e < w.Enemies.Count; e++)
                {
                    EnemyEntity en = w.Enemies[e];
                    if (!en.Alive && aliveSet.Remove(en.Id))
                        killOrder.Add(en.Id + "@" + w.Tick);
                }
            }

            WorldView end = w.ToWorldView();
            // Print live end position when diagnosing failures.
            TestContext.Out.WriteLine(string.Format(
                "[Mainline-RelayFirst] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5} freezeUsed={6} order=[{7}] p=({8:F1},{9:F1})",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount,
                end.Player.Hp, end.Player.MaxHp, minEnergy < 600, string.Join(", ", killOrder),
                CenterX(end.Player), FootY(end.Player)));

            Assert.IsTrue(end.Cleared, "Relay-first no-freeze route must clear red-shift.");
            Assert.AreEqual(600, minEnergy, "No-freeze mainline must never spend freeze energy.");
            Assert.AreEqual(3, killOrder.Count, "All 3 enemies must be defeated.");
            Assert.IsTrue(killOrder[0].StartsWith("relay@"),
                "Mainline route must dismantle relay first (actual order: " + string.Join(", ", killOrder) + ").");
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec, "Clear must be within par time.");
        }

        [Test]
        public void AlternateGroundFirstClearsWithoutFreeze()
        {
            LevelData level = MapLibrary.Build("red-shift");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            var killOrder = new List<string>();
            var aliveSet = new HashSet<string> { "forge-guard", "relay", "dojo-hammer" };
            bool attackToggle = false;
            int minEnergy = w.Energy;

            for (int i = 0; i < 4200 && !w.Cleared; i++)
            {
                w.Step(BuildCombatInput(w, i, false, ref attackToggle));
                if (w.Energy < minEnergy) minEnergy = w.Energy;
                for (int e = 0; e < w.Enemies.Count; e++)
                {
                    EnemyEntity en = w.Enemies[e];
                    if (!en.Alive && aliveSet.Remove(en.Id))
                        killOrder.Add(en.Id + "@" + w.Tick);
                }
            }

            WorldView end = w.ToWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Alternate-GroundFirst] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5} freezeUsed={6} order=[{7}]",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount,
                end.Player.Hp, end.Player.MaxHp, minEnergy < 600, string.Join(", ", killOrder)));

            Assert.IsTrue(end.Cleared, "Ground-first alternate route must clear red-shift.");
            Assert.AreEqual(600, minEnergy, "Alternate route must also be completable without freeze.");
            Assert.AreEqual(3, killOrder.Count, "All 3 enemies must be defeated.");
            Assert.IsFalse(killOrder[0].StartsWith("relay@"),
                "Alternate route must engage a ground guard before relay (actual order: " + string.Join(", ", killOrder) + ").");
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec, "Clear must be within par time.");
        }

        [Test]
        public void DeliberateFailureAndRecoveryClearsStage()
        {
            LevelData level = MapLibrary.Build("red-shift");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);

            // 1. Deliberate failure: walk right into forge-guard unarmed until killed.
            for (int i = 0; i < 2400 && w.DeathCount == 0; i++)
            {
                InputFrame f = InputFrame.CreateEmpty(w.Tick);
                float px = (w.Player.X + w.Player.W * 0.5f) / Tile;
                f.MoveX = px < 12.8f ? 1f : 0f;
                w.Step(f);
            }
            Assert.AreEqual(1, w.DeathCount, "Standing unarmed inside forge-guard must cause a death.");

            // 2. Wait for respawn at original spawn (no checkpoints in red-shift).
            for (int i = 0; i < 400; i++)
            {
                WorldView v = w.ToWorldView();
                float px = CenterX(v.Player);
                if (v.Player.Alive && w.Player.Hp > 0 && px < 6f) break;
                w.Step(InputFrame.CreateEmpty(w.Tick));
            }
            Assert.AreEqual(3.5f, CenterX(w.ToWorldView().Player), 0.35f,
                "Death must respawn at original spawn (no checkpoints).");
            Assert.AreEqual(3, w.Player.Hp, "Respawn must restore full HP.");

            // 3. Recover using the no-freeze relay-first mainline and clear.
            bool attackToggle = false;
            for (int i = 0; i < 4200 && !w.Cleared; i++)
                w.Step(BuildCombatInput(w, i, true, ref attackToggle));

            WorldView end = w.ToWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount,
                end.Player.Hp, end.Player.MaxHp));

            Assert.IsTrue(end.Cleared, "Must recover from death and clear red-shift.");
            Assert.AreEqual(1, end.DeathCount, "Only the deliberate failure death expected.");
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("red-shift");
            const int ticks = 480;
            var inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 220) f.MoveX = 1f;
                else if (t < 310) f.MoveX = -1f;
                else f.MoveX = 1f;
                if (t == 40 || t == 110 || t == 250 || t == 360) f.JumpPressed = true;
                if ((t >= 40 && t < 64) || (t >= 110 && t < 134) ||
                    (t >= 250 && t < 274) || (t >= 360 && t < 384)) f.JumpHeld = true;
                if (t == 190 || t == 340) f.DashPressed = true;
                if (t == 85 || t == 290 || t == 420) f.SlashPressed = true;
                if (t == 55) f.EchoPressed = true;
                if (t == 175) f.CancelEcho = true;
                f.AttackHeld = t >= 280 && t < 340;
                inputs.Add(f);
            }
            var replay = new ReplayData
            {
                LevelId = level.Id,
                Seed = GameConstants.DefaultSeed,
                Ticks = inputs.Count,
                Inputs = inputs,
                FinalHash = 0u,
                Truncated = false,
            };
            DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(
                level, replay, DeterminismSource.Showcase);
            TestContext.Out.WriteLine(string.Format(
                "[Determinism] passed={0} hash={1} p99={2:F3}ms ticks={3}",
                report.Passed, report.Hashes.Hz60, report.StepP99Ms, report.TicksVerified));

            Assert.IsTrue(report.Passed, report.Error);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(ticks, report.TicksVerified);
        }
    }
}
