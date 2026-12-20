using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    /// <summary>
    /// EditMode tests for the knight room (摆锤骑士 · 十二灯闸厅).
    /// Verifies the route contract (spawn/goal/Pipe/knight/Copper anchors), the
    /// three-layer layout, the shockwave-dodge platforms, the stun-lock combat
    /// solution, deliberate failure + recovery, and multi-cadence determinism.
    /// All tests are self-contained: no route txt file dependency.
    /// </summary>
    [TestFixture]
    public class Map_knightTests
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

        private static InputFrame Step(GameEngine engine, InputFrame input,
            List<InputFrame> log, List<GameEvent> allEvents)
        {
            log.Add(input);
            EngineTickResult res = engine.Tick(GameConstants.FixedDt, _ => input);
            if (allEvents != null && res.Events != null) allEvents.AddRange(res.Events);
            return input;
        }

        /// <summary>
        /// Known-good combat choreography (no route txt): hold attack 64 ticks,
        /// release 8, slash on the 73rd tick. This stun-locks the knight. A single
        /// freeze at t=260 covers the walk-in. After the knight dies, run right to exit.
        /// </summary>
        private static InputFrame WinCombo(GameWorld w, int i)
        {
            var f = InputFrame.CreateEmpty(w.Tick);
            f.JumpHeld = true;
            int cyc = i % 73;
            f.AttackHeld = cyc < 64;
            if (cyc == 72) { f.SlashPressed = true; f.AttackHeld = true; }
            if (i == 260) f.Freeze = true;
            float cx = (w.Player.X + w.Player.W / 2f) / Tile;
            bool knightAlive = w.Enemies.Count > 0 && w.Enemies[0].Alive;
            if (knightAlive)
            {
                if (cx < 20.15f) f.MoveX = 1f;
                else if (cx > 20.6f) f.MoveX = -1f;
            }
            else f.MoveX = 1f;
            return f;
        }

        [Test]
        public void StructureAndAnchorsAreValid()
        {
            LevelData level = MapLibrary.Build("knight");
            LevelData second = MapLibrary.Build("knight");
            Result<LevelData> validation = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validation.Ok, validation.Error);

            Assert.AreEqual("knight", level.Id);
            Assert.AreEqual(36, level.Width);
            Assert.AreEqual(14, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(11, level.Spawn.Ty);
            Assert.AreEqual(32, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(level, 32, 11));
            Assert.AreEqual(TileType.Solid, TileAt(level, 32, 12));

            int goalCount = 0;
            for (int ty = 0; ty < level.Height; ty++)
                for (int tx = 0; tx < level.Width; tx++)
                    if (TileAt(level, tx, ty) == TileType.Goal) goalCount++;
            Assert.AreEqual(1, goalCount);

            // Route contract: no plates / gates / checkpoints / boss, exactly one knight.
            Assert.AreEqual(0, level.Plates.Count);
            Assert.AreEqual(0, level.Gates.Count);
            Assert.AreEqual(0, level.Checkpoints.Count);
            Assert.IsNull(level.Boss);
            Assert.AreEqual(1, level.Enemies.Count);
            EnemyDef knight = level.Enemies[0];
            Assert.AreEqual("knight", knight.Id);
            Assert.AreEqual(EnemyKind.Stalker, knight.Kind);
            Assert.AreEqual(21, knight.Tx);
            Assert.AreEqual(11, knight.Ty);
            Assert.AreEqual(-1, knight.Facing);

            // Story anchor Pipe(28,12) and Copper(7,7) stay reachable/open.
            Assert.AreEqual(TileType.Solid, TileAt(level, 28, 12), "Pipe(28,12) rests on solid floor.");
            Assert.AreEqual(TileType.Empty, TileAt(level, 28, 11), "Pipe interaction row must be open.");
            Assert.AreEqual(7, MapLibrary.Copper(5).Tx, "Cache anchor route for knight must stay at x=7.");
            Assert.AreEqual(7, MapLibrary.Copper(5).Ty, "Cache anchor route for knight must stay at y=7.");
            Assert.AreEqual(TileType.Empty, TileAt(level, 7, 7), "Cache panel cell must be open (solid added at runtime).");
            Assert.AreEqual(TileType.Empty, TileAt(level, 8, 7), "Cache panel second cell must be open.");

            // Three-layer layout: open duel floor row 11; observation eave row 9 x7..10;
            // two shockwave step platforms row 10 x15..18 and x25..28 (one-way).
            for (int tx = 1; tx <= 34; tx++)
            {
                Assert.AreNotEqual(TileType.Solid, TileAt(level, tx, 11), "Duel floor row 11 must be fully open at x=" + tx);
                Assert.AreEqual(TileType.Solid, TileAt(level, tx, 12), "Ground row 12 must be solid at x=" + tx);
            }
            for (int tx = 7; tx <= 10; tx++)
                Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 9), "Observation eave one-way at x=" + tx);
            for (int tx = 15; tx <= 18; tx++)
                Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 10), "Left step platform one-way at x=" + tx);
            for (int tx = 25; tx <= 28; tx++)
                Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 10), "Right step platform one-way at x=" + tx);

            // Build() must return fresh, independent data every call.
            Assert.AreNotSame(level, second);
            Assert.AreNotSame(level.Grid, second.Grid);
            Assert.AreNotSame(level.Enemies, second.Enemies);
            Assert.AreNotSame(level.Hints, second.Hints);
            second.Grid[3 * second.Width + 3] = (int)TileType.Solid;
            Assert.AreEqual(TileType.Empty, TileAt(level, 3, 3));

            // Clear entry sightline: spawn sees the knight across the duel floor.
            RaycastHit sight = Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(),
                3.5f * Tile, 11.6f * Tile, 21.5f * Tile, 11.6f * Tile);
            Assert.IsFalse(sight.Hit, "Entry must see the knight across the open duel floor.");
        }

        [Test]
        public void MainlineCombatClearsStageWithoutDamage()
        {
            LevelData level = MapLibrary.Build("knight");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            int firstKillTick = -1;
            for (int i = 0; i < 900 && !w.Cleared; i++)
            {
                w.Step(WinCombo(w, i));
                if (firstKillTick < 0 && w.Enemies[0].Alive == false) firstKillTick = i;
            }
            WorldView end = w.ToWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5} killTick={6} parries={7}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount,
                end.Player.Hp, end.Player.MaxHp, firstKillTick, end.ParryCount));

            Assert.IsTrue(end.Cleared, "Stun-lock combat route must defeat the knight and clear knight room.");
            Assert.AreEqual(0, end.DeathCount, "Mainline beat must be damage-free.");
            Assert.AreEqual(end.Player.MaxHp, end.Player.Hp, "Mainline beat must finish on full HP.");
            Assert.Greater(firstKillTick, 0, "Knight must be defeated before reaching exit.");
            Assert.IsFalse(end.Enemies[0].Alive, "Knight must be dead.");
            Assert.LessOrEqual(end.ElapsedSec, level.ParTimeSec, "Clear must be within par time.");
        }

        [Test]
        public void HoldingRightCannotCheesePastLivingKnight()
        {
            LevelData level = MapLibrary.Build("knight");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            for (int i = 0; i < 900 && !w.Cleared; i++)
            {
                var f = InputFrame.CreateEmpty(w.Tick);
                f.MoveX = 1f;
                w.Step(f);
            }
            WorldView end = w.ToWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Cheese] cleared={0} cx={1:F2} knightAlive={2} deaths={3}",
                end.Cleared, CenterX(end.Player), end.Enemies[0].Alive, end.DeathCount));

            // Player can physically walk past to the exit, but the gate stays shut.
            Assert.IsFalse(end.Cleared, "Exit must stay locked while the knight is alive.");
            Assert.IsTrue(end.Enemies[0].Alive, "Holding right must not kill the knight.");
            Assert.Greater(CenterX(end.Player), 30f, "Duel floor must be walkable end-to-end.");
        }

        [Test]
        public void StepPlatformsAreOneWayAndAboveShockwaveBand()
        {
            LevelData level = MapLibrary.Build("knight");
            // Knight shockwaves spawn at Y+H/2 (center ~ row 11.5). The step
            // platforms sit on row 10 (top y=10*32), one tile above, so a player
            // standing on them clears the horizontal wave.
            var knight = new EnemyEntity(level.Enemies[0]);
            float waveY = knight.Y + knight.H / 2f + 6f;
            float platTopY = 10f * Tile;
            Assert.Greater(waveY, platTopY + GameConstants.PlayerH,
                "Shockwave must pass below a player standing on a step platform.");
            // One-way means it can be dropped through (TileType.OneWay, not Solid).
            Assert.AreEqual(TileType.OneWay, TileAt(level, 16, 10));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 26, 10));
            // No permanent solid high ground above the duel center (no cheese perch).
            for (int tx = 13; tx <= 30; tx++)
                Assert.AreNotEqual(TileType.Solid, TileAt(level, tx, 9),
                    "No solid perch above the duel at x=" + tx);
        }

        [Test]
        public void DeliberateFailureAndRecoveryClearsStage()
        {
            LevelData level = MapLibrary.Build("knight");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);

            // 1. Deliberate failure: walk into the knight and stand still until killed.
            for (int i = 0; i < 2000 && w.DeathCount == 0; i++)
            {
                var f = InputFrame.CreateEmpty(w.Tick);
                float cx = (w.Player.X + w.Player.W / 2f) / Tile;
                f.MoveX = cx < 20.4f ? 1f : 0f;
                w.Step(f);
            }
            Assert.AreEqual(1, w.DeathCount, "Standing in the knight must cause a death.");
            Assert.AreEqual(24, w.Enemies[0].Hp, "Deliberate death must not damage the knight.");

            // 2. Wait for respawn at the original spawn point (no checkpoints in this room).
            for (int i = 0; i < 400; i++)
            {
                var v = w.ToWorldView();
                float cx = (w.Player.X + w.Player.W / 2f) / Tile;
                if (v.Player.Alive && w.Player.Hp > 0 && cx < 6f) break;
                w.Step(InputFrame.CreateEmpty(w.Tick));
            }
            Assert.AreEqual(3.5f, CenterX(w.ToWorldView().Player), 0.3f,
                "Death must respawn at spawn (room has no checkpoints).");
            Assert.AreEqual(3, w.Player.Hp, "Respawn must restore full HP.");

            // 3. Recover with the winning combat route and clear.
            for (int i = 0; i < 3000 && !w.Cleared; i++) w.Step(WinCombo(w, i));
            WorldView end = w.ToWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount,
                end.Player.Hp, end.Player.MaxHp));

            Assert.IsTrue(end.Cleared, "Must recover from a death and clear the knight room.");
            Assert.AreEqual(1, end.DeathCount, "Exactly one deliberate death expected.");
            Assert.IsFalse(end.Enemies[0].Alive, "Knight must be defeated after recovery.");
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("knight");
            const int ticks = 420;
            var inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 210) f.MoveX = 1f;
                else if (t < 280) f.MoveX = -1f;
                else f.MoveX = 1f;
                if (t == 45 || t == 130 || t == 250 || t == 340) f.JumpPressed = true;
                if ((t >= 45 && t < 66) || (t >= 130 && t < 152) ||
                    (t >= 250 && t < 272) || (t >= 340 && t < 362)) f.JumpHeld = true;
                if (t == 200 || t == 320) f.DashPressed = true;
                if (t == 90 || t == 300) f.SlashPressed = true;
                if (t == 60) f.EchoPressed = true;
                if (t == 180) f.CancelEcho = true;
                f.AttackHeld = t >= 285 && t < 345;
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
                "[Determinism] passed={0} hash=0x{1:X8} p99={2:F3}ms ticks={3}",
                report.Passed, report.Hashes.Hz60, report.StepP99Ms, report.TicksVerified));

            Assert.IsTrue(report.Passed, report.Error);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(ticks, report.TicksVerified);
        }
    }
}
