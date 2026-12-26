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

        [Test]
        public void RetryResetsLiveDuelAndPreservesDefeat()
        {
            var world = new GameWorld(MapLibrary.Build("knight"));
            var knight = world.Enemies.Find(x => x.Id == "knight");
            uint Hash(EnemyEntity enemy)
            {
                var h = new Fnv1aHasher();
                enemy.HashInto(h);
                return h.Digest();
            }
            var initial = Hash(knight);
            foreach (var field in typeof(EnemyEntity).GetFields(System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance))
            {
                if (!field.Name.StartsWith("_zhou")) continue;
                object value = field.GetValue(knight);
                var type = field.FieldType;
                field.SetValue(knight, type.IsEnum ? Enum.ToObject(type, 1) :
                    type == typeof(bool) ? (object)true : type == typeof(float) ? (object)1f : 1);
                Assert.AreNotEqual(initial, Hash(knight), field.Name);
                field.SetValue(knight, value);
            }
            knight.X -= 42;
            knight.Hp = 1;
            world.RespawnAtCheckpoint();
            knight = world.Enemies.Find(x => x.Id == "knight");
            Assert.AreEqual(initial, Hash(knight));
            knight.Alive = false;
            knight.Hp = 0;
            world.RespawnAtCheckpoint();
            Assert.IsFalse(world.Enemies.Exists(x => x.Id == "knight" && x.Alive));
        }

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
        /// Optional holdMinX/holdMaxX keep spacing in front of the knight when Zhou has
        /// shifted left after a non-reset respawn.
        /// </summary>
        private static InputFrame WinCombo(GameWorld w, int i)
        {
            var f = InputFrame.CreateEmpty(w.Tick);
            f.JumpHeld = true;
            int cyc = i % 73;
            f.AttackHeld = cyc < 64;
            if (cyc == 72) { f.SlashPressed = true; f.AttackHeld = true; }
            float cx = (w.Player.X + w.Player.W / 2f) / Tile;
            bool knightAlive = w.Enemies.Count > 0 && w.Enemies[0].Alive;
            if (knightAlive)
            {
                float kCx = (w.Enemies[0].X + w.Enemies[0].W / 2f) / Tile;
                float dist = kCx - cx;
                if (dist > 3.2f && dist < 5.2f) f.Freeze = true;
                if (cx < kCx - 1.15f) f.MoveX = 1f;
                else if (cx > kCx - 0.65f) f.MoveX = -1f;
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
            Assert.AreEqual(46, level.Width);
            Assert.AreEqual(16, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(13, level.Spawn.Ty);
            Assert.AreEqual(42, level.Goal.Tx);
            Assert.AreEqual(13, level.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(level, 42, 13));
            Assert.AreEqual(TileType.Solid, TileAt(level, 42, 14));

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
            Assert.AreEqual(25, knight.Tx);
            Assert.AreEqual(13, knight.Ty);
            Assert.AreEqual(-1, knight.Facing);

            // Story anchor Pipe(38,14) and Copper(7,7) stay reachable/open.
            Assert.AreEqual(TileType.Solid, TileAt(level, 38, 14), "Pipe(38,14) rests on solid floor.");
            Assert.AreEqual(TileType.Empty, TileAt(level, 38, 13), "Pipe interaction row must be open.");
            Assert.AreEqual(7, MapLibrary.Copper(5).Tx, "Cache anchor route for knight must stay at x=7.");
            Assert.AreEqual(7, MapLibrary.Copper(5).Ty, "Cache anchor route for knight must stay at y=7.");
            Assert.AreEqual(TileType.Empty, TileAt(level, 7, 7), "Cache panel cell must be open (solid added at runtime).");
            Assert.AreEqual(TileType.Empty, TileAt(level, 8, 7), "Cache panel second cell must be open.");

            // Multi-tier Grand Hall layout: open duel floor row 13; observation eave row 10 x6..10;
            // two shockwave step platforms row 11 x15..19 and x30..34; high belfry beam row 8 x21..28.
            for (int tx = 1; tx <= 44; tx++)
            {
                Assert.AreNotEqual(TileType.Solid, TileAt(level, tx, 13), "Duel floor row 13 must be fully open at x=" + tx);
                Assert.AreEqual(TileType.Solid, TileAt(level, tx, 14), "Ground row 14 must be solid at x=" + tx);
            }
            for (int tx = 6; tx <= 10; tx++)
                Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 10), "Observation eave one-way at x=" + tx);
            for (int tx = 15; tx <= 19; tx++)
                Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 11), "Left step platform one-way at x=" + tx);
            for (int tx = 30; tx <= 34; tx++)
                Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 11), "Right step platform one-way at x=" + tx);
            for (int tx = 22; tx <= 29; tx++)
                Assert.AreEqual(TileType.OneWay, TileAt(level, tx, 8), "High belfry beam one-way at x=" + tx);

            // Build() must return fresh, independent data every call.
            Assert.AreNotSame(level, second);
            Assert.AreNotSame(level.Grid, second.Grid);
            Assert.AreNotSame(level.Enemies, second.Enemies);
            Assert.AreNotSame(level.Hints, second.Hints);
            second.Grid[3 * second.Width + 3] = (int)TileType.Solid;
            Assert.AreEqual(TileType.Empty, TileAt(level, 3, 3));

            // Clear entry sightline: spawn sees the knight across the duel floor.
            RaycastHit sight = Physics2D.RaycastWorld(level, Array.Empty<SolidRect>(),
                3.5f * Tile, 13.6f * Tile, 25.5f * Tile, 13.6f * Tile);
            Assert.IsFalse(sight.Hit, "Entry must see the knight across the open duel floor.");
        }

        [Test]
        public void MainlineCombatClearsStageWithoutDamage()
        {
            LevelData level = MapLibrary.Build("knight");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            int firstKillTick = -1;
            for (int i = 0; i < 1200 && !w.Cleared; i++)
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
            float maxX = CenterX(w.ToWorldView().Player);
            int maxXTick = 0;
            bool goalReadyAtMaxX = false;
            int firstHitTick = -1;
            int firstDeathTick = -1;
            DamageSource firstDeathSource = DamageSource.Unknown;
            int prevHp = w.Player.Hp;
            int prevDeaths = w.DeathCount;

            for (int i = 0; i < 900 && !w.Cleared; i++)
            {
                var f = InputFrame.CreateEmpty(w.Tick);
                f.MoveX = 1f;
                List<GameEvent> evs = w.Step(f);
                WorldView cur = w.ToWorldView();
                float cx = CenterX(cur.Player);
                if (cx > maxX)
                {
                    maxX = cx;
                    maxXTick = cur.Tick;
                    goalReadyAtMaxX = cur.GoalReady;
                }
                if (firstHitTick < 0 && w.Player.Hp < prevHp) firstHitTick = cur.Tick;
                if (firstDeathTick < 0 && w.DeathCount > prevDeaths)
                {
                    firstDeathTick = cur.Tick;
                    foreach (GameEvent ev in evs)
                        if (ev.Type == GameEventType.PlayerDie) firstDeathSource = ev.Source;
                }
                prevHp = w.Player.Hp;
                prevDeaths = w.DeathCount;
            }
            WorldView end = w.ToWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Cheese] cleared={0} endCx={1:F2} maxX={2:F2}@{3} goalReady={4} goalReadyAtMaxX={5} knightAlive={6} deaths={7} firstHit={8} firstDeath={9}({10})",
                end.Cleared, CenterX(end.Player), maxX, maxXTick, end.GoalReady, goalReadyAtMaxX,
                end.Enemies[0].Alive, end.DeathCount, firstHitTick, firstDeathTick, firstDeathSource));

            // Holding right physically reaches the exit wall (>30), but the exit stays
            // locked while the knight lives, and Zhou's intercept shockwave kills the player.
            Assert.IsFalse(end.Cleared, "Exit must stay locked while the knight is alive.");
            Assert.IsFalse(end.GoalReady, "GoalReady must remain false while the knight is alive.");
            Assert.IsFalse(goalReadyAtMaxX, "GoalReady must remain false at the exit wall while the knight is alive.");
            Assert.IsTrue(end.Enemies[0].Alive, "Holding right must not kill the knight.");
            Assert.Greater(maxX, 30f, "Duel floor must be walkable end-to-end before Zhou's intercept kills the player.");
            Assert.GreaterOrEqual(end.DeathCount, 1, "Blindly holding right must be killed by Zhou's active intercept.");
        }

        [Test]
        public void BypassingInterceptReachesLockedExitWithoutClearing()
        {
            LevelData level = MapLibrary.Build("knight");
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            float maxX = CenterX(w.ToWorldView().Player);
            bool everGoalReady = false;
            for (int i = 0; i < 1200 && !w.Cleared; i++)
            {
                var f = InputFrame.CreateEmpty(w.Tick);
                WorldView curPre = w.ToWorldView();
                float cxPre = CenterX(curPre.Player);
                float kCx = (w.Enemies[0].X + w.Enemies[0].W * 0.5f) / Tile;
                f.MoveX = cxPre < 41.5f ? 1f : 0f;
                // Jump + dash past Zhou or hop over incoming waves
                bool bulletNear = false;
                for (int b = 0; b < curPre.Bullets.Count; b++)
                {
                    if (curPre.Bullets[b].Active && Math.Abs(curPre.Bullets[b].X - (w.Player.X + w.Player.W * 0.5f)) < 90f)
                    {
                        bulletNear = true;
                        break;
                    }
                }
                if (w.Player.Grounded && (bulletNear || (kCx - cxPre > 0.5f && kCx - cxPre < 3.0f)))
                {
                    f.JumpPressed = true;
                    f.JumpHeld = true;
                }
                if (!w.Player.Grounded && kCx - cxPre > -1.0f && kCx - cxPre < 2.2f)
                {
                    f.DashPressed = true;
                }
                w.Step(f);
                WorldView cur = w.ToWorldView();
                float cx = CenterX(cur.Player);
                if (cx > maxX) maxX = cx;
                everGoalReady |= cur.GoalReady;
                if (cx > 40.5f && i > 420) break;
            }
            WorldView end = w.ToWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Bypass] cleared={0} endCx={1:F2} maxX={2:F2} goalReady={3} everGoalReady={4} knightAlive={5} deaths={6} hp={7}/{8}",
                end.Cleared, CenterX(end.Player), maxX, end.GoalReady, everGoalReady,
                end.Enemies[0].Alive, end.DeathCount, end.Player.Hp, end.Player.MaxHp));

            Assert.IsFalse(end.Cleared, "Bypassing the knight must not clear while the knight is alive.");
            Assert.IsFalse(end.GoalReady, "GoalReady must remain false while the knight is alive.");
            Assert.IsFalse(everGoalReady, "GoalReady must never turn true while the knight is alive.");
            Assert.IsTrue(end.Enemies[0].Alive, "Bypassing must not kill the knight.");
            Assert.AreEqual(0, end.DeathCount, "Dodging the slam and intercept waves must reach the locked exit alive.");
            Assert.Greater(maxX, 38f, "Player must be able to reach the locked exit past x=38.");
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
            float platTopY = 11f * Tile;
            Assert.Greater(waveY, platTopY + GameConstants.PlayerH,
                "Shockwave must pass below a player standing on a step platform.");
            // One-way means it can be dropped through (TileType.OneWay, not Solid).
            Assert.AreEqual(TileType.OneWay, TileAt(level, 17, 11));
            Assert.AreEqual(TileType.OneWay, TileAt(level, 32, 11));
            // No permanent solid high ground above the duel center (no cheese perch).
            for (int tx = 13; tx <= 36; tx++)
                Assert.AreNotEqual(TileType.Solid, TileAt(level, tx, 10),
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
                f.MoveX = cx < 24.4f ? 1f : 0f;
                w.Step(f);
            }
            Assert.AreEqual(1, w.DeathCount, "Standing in the knight must cause a death.");
            Assert.AreEqual(12, w.Enemies[0].Hp, "Deliberate death must not damage the knight.");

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
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} hp={4}/{5} goalReady={6}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount,
                end.Player.Hp, end.Player.MaxHp, end.GoalReady));

            Assert.IsTrue(end.Cleared, "Must recover from a death and clear the knight room.");
            Assert.IsTrue(end.GoalReady, "GoalReady must be true after defeating the knight.");
            Assert.AreEqual(1, end.DeathCount, "Exactly one deliberate death expected.");
            Assert.AreEqual(end.Player.MaxHp, end.Player.Hp, "Recovery run must defeat Zhou with full HP.");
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

        private static string FindRouteR3Path()
        {
            string dir = TestContext.CurrentContext.TestDirectory;
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                string c1 = System.IO.Path.Combine(dir, "Assets", "Scripts", "Core", "Maps", "knight", "route_knight_R3.txt");
                if (System.IO.File.Exists(c1)) return c1;
                string c2 = System.IO.Path.Combine(dir, "ChronoEchoUnity", "Assets", "Scripts", "Core", "Maps", "knight", "route_knight_R3.txt");
                if (System.IO.File.Exists(c2)) return c2;
                dir = System.IO.Directory.GetParent(dir)?.FullName;
            }
            return null;
        }

        [Test]
        public void RouteFileR3ReplaysAndClearsStage()
        {
            string path = FindRouteR3Path();
            Assert.IsNotNull(path, "route_knight_R3.txt must exist under Assets/Scripts/Core/Maps/knight/.");
            string[] lines = System.IO.File.ReadAllLines(path);
            bool hasStartRoomHeader = false;
            var w = new GameWorld(MapLibrary.Build("knight"), GameConstants.DefaultSeed, GameMode.Playing);
            int steps = 0;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#"))
                {
                    if (line.Contains("knight")) hasStartRoomHeader = true;
                    continue;
                }
                string[] d = line.Split(',');
                var f = InputFrame.CreateEmpty(w.Tick);
                f.MoveX = int.Parse(d[0], System.Globalization.CultureInfo.InvariantCulture);
                f.MoveY = int.Parse(d[1], System.Globalization.CultureInfo.InvariantCulture);
                f.JumpPressed = d[2] == "1";
                f.JumpHeld = true;
                f.DashPressed = d[3] == "1";
                f.SlashPressed = d[4] == "1";
                f.EchoPressed = d[5] == "1";
                f.Freeze = d.Length > 6 && d[6] == "1";
                f.AttackHeld = d.Length > 7 && d[7] == "1";
                w.Step(f);
                steps++;
            }
            WorldView end = w.ToWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[RouteR3] cleared={0} steps={1} sec={2:F2}s deaths={3} hp={4}/{5} goalReady={6} hash=0x{7:X8}",
                end.Cleared, steps, end.ElapsedSec, end.DeathCount,
                end.Player.Hp, end.Player.MaxHp, end.GoalReady, end.StateHash));

            Assert.IsTrue(hasStartRoomHeader, "route_knight_R3.txt header must specify starting room 'knight'.");
            Assert.IsTrue(end.Cleared, "route_knight_R3.txt must clear knight.");
            Assert.IsTrue(end.GoalReady, "GoalReady must be true after clearing knight via route_knight_R3.txt.");
            Assert.AreEqual(0, end.DeathCount, "route_knight_R3.txt must be a 0-death clear.");
            Assert.AreEqual(end.Player.MaxHp, end.Player.Hp, "route_knight_R3.txt must finish at full HP.");
            Assert.IsFalse(end.Enemies[0].Alive, "Knight must be defeated.");
        }
    }
}
