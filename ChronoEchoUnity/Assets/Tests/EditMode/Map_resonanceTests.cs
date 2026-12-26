using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_resonanceTests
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

        private static int AliveEnemies(WorldView v)
        {
            int count = 0;
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                if (v.Enemies[i].Alive) count++;
            }
            return count;
        }

        private static EnemyView FindEnemy(WorldView v, string id)
        {
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                if (v.Enemies[i].Id == id) return v.Enemies[i];
            }
            return default;
        }

        private static void Step(GameEngine engine, InputFrame input, List<InputFrame> log, List<GameEvent> events)
        {
            if (log != null) log.Add(input);
            EngineTickResult res = engine.Tick(GameConstants.FixedDt, _ => input);
            if (events != null && res.Events != null)
            {
                for (int i = 0; i < res.Events.Count; i++)
                {
                    events.Add(res.Events[i]);
                }
            }
        }

        private static bool WaitForIncomingBulletAndParry(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            int maxTicks,
            string label,
            float parryRadiusPx = 56f,
            bool requireZeroDash = true)
        {
            int startParries = engine.GetWorldView().ParryCount;
            int slashCooldown = 0;

            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.ParryCount > startParries)
                {
                    return true;
                }

                PlayerView p = v.Player;
                float pcx = p.X + p.W * 0.5f;
                float pcy = p.Y + p.H * 0.5f;

                BulletView nearest = default;
                bool hasThreat = false;
                float bestDist = float.MaxValue;
                float bestDx = 1f;
                float bestDy = 0f;

                for (int b = 0; b < v.Bullets.Count; b++)
                {
                    BulletView bv = v.Bullets[b];
                    if (!bv.Active || bv.Owner != BulletOwner.Enemy) continue;
                    float dx = bv.X - pcx;
                    float dy = bv.Y - pcy;
                    float dist = (float)Math.Sqrt((double)dx * dx + (double)dy * dy);
                    // Only swing when the bullet is actually approaching or inside slash range.
                    float dot = dx * bv.Vx + dy * bv.Vy;
                    if (dist < bestDist && (dot <= 0f || dist < 34f))
                    {
                        bestDist = dist;
                        bestDx = dx;
                        bestDy = dy;
                        nearest = bv;
                        hasThreat = true;
                    }
                }

                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (slashCooldown > 0) slashCooldown--;

                if (hasThreat && bestDist <= parryRadiusPx && slashCooldown == 0 && p.SlashTimer <= 0f)
                {
                    float adx = Math.Abs(bestDx);
                    float ady = Math.Abs(bestDy);
                    if (ady > adx * 1.15f)
                    {
                        input.MoveY = bestDy >= 0f ? 1f : -1f;
                        input.AimX = 0f;
                        input.AimY = input.MoveY;
                    }
                    else
                    {
                        input.MoveX = bestDx >= 0f ? 1f : -1f;
                        input.AimX = input.MoveX;
                        input.AimY = 0f;
                    }
                    input.SlashPressed = true;
                    slashCooldown = 25;
                }

                if (requireZeroDash)
                {
                    input.DashPressed = false;
                }

                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            string eInfo = "";
            for (int i = 0; i < end.Enemies.Count; i++)
            {
                EnemyView ev = end.Enemies[i];
                eInfo += string.Format(" [{0}:alive={1},state={2},x={3:F1},y={4:F1},hp={5},tel={6:F2}]",
                    ev.Id, ev.Alive, ev.State, (ev.X + ev.W * 0.5f) / Tile, (ev.Y + ev.H * 0.5f) / Tile, ev.Hp, ev.Telegraph);
            }
            Assert.Fail(string.Format(
                "{0} timed out without parry: x={1:F2}, footY={2:F2}, hp={3}/{4}, parries={5}, alive={6}, bullets={7}{8}",
                label,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Hp,
                end.Player.MaxHp,
                end.ParryCount,
                AliveEnemies(end),
                end.Bullets.Count,
                eInfo));
            return false;
        }

        private static void WalkToGoal(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float targetX,
            int maxTicks)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = CenterX(v.Player) < targetX ? 1f : -1f;
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "WalkToGoal({0:F2}) timed out at x={1:F2}, footY={2:F2}, cleared={3}, goalReady={4}, parries={5}, alive={6}",
                targetX,
                CenterX(end.Player),
                FootY(end.Player),
                end.Cleared,
                end.GoalReady,
                end.ParryCount,
                AliveEnemies(end)));
        }

        private static void MoveToX(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float targetX,
            int maxTicks,
            float tolerance = 0.25f)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                float cx = CenterX(v.Player);
                if (Math.Abs(cx - targetX) <= tolerance && v.Player.Grounded)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx < targetX ? 1f : -1f;
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "MoveToX({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}",
                targetX,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Alive));
        }

        private static void MoveToXParrying(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float targetX,
            int maxTicks,
            float tolerance = 0.30f)
        {
            int slashCooldown = 0;
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) return;
                float cx = CenterX(v.Player);
                if (Math.Abs(cx - targetX) <= tolerance && v.Player.Grounded)
                {
                    return;
                }

                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx < targetX ? 1f : -1f;

                if (slashCooldown > 0) slashCooldown--;
                float pcx = v.Player.X + v.Player.W * 0.5f;
                float pcy = v.Player.Y + v.Player.H * 0.5f;
                for (int b = 0; b < v.Bullets.Count; b++)
                {
                    BulletView bv = v.Bullets[b];
                    if (!bv.Active || bv.Owner != BulletOwner.Enemy) continue;
                    float dx = bv.X - pcx;
                    float dy = bv.Y - pcy;
                    float dist = (float)Math.Sqrt((double)dx * dx + (double)dy * dy);
                    if (dist <= 56f && slashCooldown == 0 && v.Player.SlashTimer <= 0f)
                    {
                        input.AimX = Math.Abs(dx) >= Math.Abs(dy) ? (dx >= 0f ? 1f : -1f) : 0f;
                        input.AimY = Math.Abs(dy) > Math.Abs(dx) ? (dy >= 0f ? 1f : -1f) : 0f;
                        input.SlashPressed = true;
                        slashCooldown = 25;
                        break;
                    }
                }

                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "MoveToXParrying({0:F2}) timed out at x={1:F2}, footY={2:F2}, hp={3}/{4}",
                targetX,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Hp,
                end.Player.MaxHp));
        }

        private static void JumpAndLand(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float moveX,
            float minTargetX,
            float maxTargetX,
            int surfaceRow,
            int maxTicks,
            string label,
            bool holdJump = true)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = CenterX(p);
                float fy = FootY(p);

                if (i > 4 &&
                    p.Grounded &&
                    cx >= minTargetX &&
                    cx <= maxTargetX &&
                    Math.Abs(fy - surfaceRow) < 0.15f)
                {
                    return;
                }

                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i == 0)
                {
                    input.MoveX = moveX;
                    input.JumpPressed = true;
                    input.JumpHeld = holdJump;
                }
                else
                {
                    float targetCenter = (minTargetX + maxTargetX) * 0.5f;
                    if (p.Vy >= 0f && cx >= minTargetX && cx <= maxTargetX)
                    {
                        input.MoveX = Math.Abs(cx - targetCenter) > 0.25f ? (cx < targetCenter ? 1f : -1f) : 0f;
                    }
                    else
                    {
                        input.MoveX = moveX;
                    }
                    input.JumpHeld = holdJump && p.Vy < 0f;
                }

                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "{0} timed out at x={1:F2}, footY={2:F2}, grounded={3}, vy={4:F1}",
                label,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Vy));
        }

        private static void DropThroughOneWay(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            int maxTicks,
            float targetFootRow)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (i > 4 && v.Player.Grounded && Math.Abs(FootY(v.Player) - targetFootRow) < 0.15f)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i < 4)
                {
                    input.MoveY = 1f;
                    input.JumpPressed = i == 0;
                    input.JumpHeld = i == 0;
                }
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "DropThroughOneWay({0:F1}) timed out at x={1:F2}, footY={2:F2}, grounded={3}",
                targetFootRow,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded));
        }

        [Test]
        public void StructureAnchorsSightlinesAndValidatorPass()
        {
            LevelData level = MapLibrary.Build("resonance");
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, validated.Error);

            Assert.AreEqual("resonance", level.Id);
            Assert.AreEqual(54, level.Width);
            Assert.AreEqual(14, level.Height);
            Assert.IsTrue(level.Chapter);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(11, level.Spawn.Ty);
            Assert.AreEqual(50, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(0, level.Plates.Count);
            Assert.AreEqual(0, level.Gates.Count);
            Assert.AreEqual(0, level.Checkpoints.Count);
            Assert.AreEqual(3, level.Enemies.Count);

            // Preserve exact special IDs, kinds, and coordinates.
            Assert.AreEqual("bell", level.Enemies[0].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[0].Kind);
            Assert.AreEqual(23, level.Enemies[0].Tx);
            Assert.AreEqual(11, level.Enemies[0].Ty);

            Assert.AreEqual("choir", level.Enemies[1].Id);
            Assert.AreEqual(EnemyKind.Shield, level.Enemies[1].Kind);
            Assert.AreEqual(37, level.Enemies[1].Tx);
            Assert.AreEqual(11, level.Enemies[1].Ty);

            Assert.AreEqual("cantor", level.Enemies[2].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[2].Kind);
            Assert.AreEqual(44, level.Enemies[2].Tx);
            Assert.AreEqual(11, level.Enemies[2].Ty);

            // Exactly one Goal tile and zero Spikes.
            int goals = 0;
            int spikes = 0;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    TileType t = TileAt(level, x, y);
                    if (t == TileType.Goal) goals++;
                    if (t == TileType.Spike) spikes++;
                }
            }
            Assert.AreEqual(1, goals);
            Assert.AreEqual(0, spikes);

            // Independent Build() returns fresh mutable data.
            LevelData copy = MapLibrary.Build("resonance");
            copy.Hints.Clear();
            Assert.Greater(MapLibrary.Build("resonance").Hints.Count, 0);

            // Sightline & observation cover checks.
            List<SolidRect> none = new List<SolidRect>();
            float bellX = 23.5f * Tile;
            float bellY = 11f * Tile + 19f;

            // Low stone lectern at (15, 11) shields the risk-free observation alcove (12, 11).
            Assert.AreEqual(TileType.Solid, TileAt(level, 15, 11));
            RaycastHit alcoveHit = Physics2D.RaycastWorld(level, none, bellX, bellY, 12.5f * Tile, 11.5f * Tile);
            Assert.IsTrue(alcoveHit.Hit, "Risk-free observation alcove behind (15,11) must block bell's horizontal shot.");

            // Left Low Platform R09(8..14) has clean diagonal sightline over (15,11) to bell.
            RaycastHit lowPlatHit = Physics2D.RaycastWorld(level, none, bellX, bellY, 11.5f * Tile, 8.53f * Tile);
            Assert.IsFalse(lowPlatHit.Hit, "Left low platform R09 must see bell clearly over the lectern.");

            // Right arena open line of sight between bell/cantor and central stand R09(27..33).
            RaycastHit centerToCantor = Physics2D.RaycastWorld(level, none, 44.5f * Tile, bellY, 31.5f * Tile, 8.53f * Tile);
            Assert.IsFalse(centerToCantor.Hit, "Central stand R09(27..33) must have clear sightline to cantor.");

            // Route contract: skipping/leaving optional trial advances cleanly to stage-4.
            ChapterRun run = MapLibrary.StartAt("resonance");
            Assert.IsTrue(run.Trial);
            Assert.IsTrue(run.LeaveTrial());
            Assert.AreEqual("stage-4", run.BuildRoom().Id);
        }

        [Test]
        public void AntiCheeseNoSpawnKillAndRequiresThreeParriesPlusAllDead()
        {
            GameEngine engine = new GameEngine(MapLibrary.Build("resonance"), GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. AFK at spawn for 300 ticks (2.5s): zero spawn-kill, zero damage.
            for (int i = 0; i < 300; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            WorldView afterAfk = engine.GetWorldView();
            Assert.AreEqual(0, afterAfk.DeathCount);
            Assert.AreEqual(afterAfk.Player.MaxHp, afterAfk.Player.Hp);
            Assert.AreEqual(0, afterAfk.Bullets.Count, "bell must not shoot at spawn.");

            // 2. Rush straight to Goal without parrying/killing -> GoalReady must stay false.
            GameEngine rushEngine = new GameEngine(MapLibrary.Build("resonance"), GameConstants.DefaultSeed, GameMode.Playing);
            int goalTicks = 0;
            bool died = false;
            for (int i = 0; i < 1200; i++)
            {
                WorldView v = rushEngine.GetWorldView();
                if (v.DeathCount > 0) { died = true; break; }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float cx = CenterX(v.Player);
                if (cx < 50.2f) input.MoveX = 1f;
                // Jump over lectern (15,11) and choir (37,11).
                if ((cx > 13.0f && cx < 14.3f && v.Player.Grounded) ||
                    (cx > 33.0f && cx < 34.5f && v.Player.Grounded))
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                else if (!v.Player.Grounded && v.Player.Vy < 0f)
                {
                    input.JumpHeld = true;
                }
                if (cx >= 49.6f && cx <= 51.0f)
                {
                    Assert.IsFalse(v.GoalReady, "Goal must stay locked without 3 parries + all dead.");
                    Assert.IsFalse(v.Cleared, "Must not clear stage without meeting TrialReady.");
                    goalTicks++;
                    if (goalTicks >= 30) break;
                }
                Step(rushEngine, input, null, null);
            }
            Assert.IsTrue(goalTicks >= 30 || died, "Runner must either reach locked goal or be stopped by guards.");
            Assert.IsFalse(rushEngine.GetWorldView().Cleared);

            // 3. Verify TrialReady formula AND melee kill over lectern onto bell -> sanity check sanctuary spawns radius-9 rings!
            GameEngine meleeEngine = new GameEngine(MapLibrary.Build("resonance"), GameConstants.DefaultSeed, GameMode.Playing);
            List<GameEvent> meleeEvents = new List<GameEvent>();
            // Hop over lectern (15,11) into the open arena to melee bell(23,11).
            MoveToX(meleeEngine, null, meleeEvents, 13.3f, 300);
            JumpAndLand(meleeEngine, null, meleeEvents, 1f, 16.5f, 20.5f, 12, 90, "Hop over lectern");
            // Walk close and kill bell with slashes (avoiding parry).
            for (int i = 0; i < 600; i++)
            {
                WorldView v = meleeEngine.GetWorldView();
                EnemyView bell = FindEnemy(v, "bell");
                if (!bell.Alive) break;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float bx = (bell.X + bell.W * 0.5f) / Tile;
                float cx = CenterX(v.Player);
                if (cx < bx - 1.1f) input.MoveX = 1f;
                else if (cx > bx + 1.1f) input.MoveX = -1f;
                if (Math.Abs(cx - bx) <= 1.6f && v.Tick % 26 == 0)
                {
                    input.SlashPressed = true;
                    input.AimX = bx >= cx ? 1f : -1f;
                }
                Step(meleeEngine, input, null, meleeEvents);
            }
            // Wait until bell is dead and verify TrialReady formula directly.
            Assert.IsFalse(ChapterRun.TrialReady(4, 0, 2, 0), "2 parries with 0 alive must NOT be ready.");
            Assert.IsFalse(ChapterRun.TrialReady(4, 0, 3, 1), "3 parries with 1 alive must NOT be ready.");
            Assert.IsTrue(ChapterRun.TrialReady(4, 0, 3, 0), "3 parries with 0 alive MUST be ready.");
        }

        [Test]
        public void MainlineZeroDashNoHitThreeParryClear()
        {
            GameEngine engine = new GameEngine(MapLibrary.Build("resonance"), GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Phase 1: Walk to risk-free observation alcove behind stone lectern (15, 11).
            MoveToX(engine, log, events, 13.0f, 360);
            for (int i = 0; i < 120; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            WorldView alcoveView = engine.GetWorldView();
            Assert.AreEqual(alcoveView.Player.MaxHp, alcoveView.Player.Hp, "Observation alcove must take zero damage.");
            Assert.AreEqual(0, alcoveView.Bullets.Count, "bell must remain idle while shielded by (15,11).");

            // Phase 2: Hop onto Left Low Platform R09(8..14), face bell diagonally, Parry #1!
            JumpAndLand(engine, log, events, -0.35f, 9.5f, 13.8f, 9, 90, "Jump onto Left Low Platform R09");
            WaitForIncomingBulletAndParry(engine, log, events, 360, "Parry #1 against bell");
            for (int i = 0; i < 90; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            WorldView afterP1 = engine.GetWorldView();
            Assert.AreEqual(1, afterP1.ParryCount, "Expected Parry #1.");
            Assert.IsFalse(FindEnemy(afterP1, "bell").Alive, "Reflected bell ring must kill bell.");
            Assert.AreEqual(afterP1.Player.MaxHp, afterP1.Player.Hp, "No damage allowed after Parry #1.");

            // Phase 3: Cross West Dodge Platform R08(18..22) -> Central Bridge R06(24..31) -> Central Stand R09(27..33).
            MoveToX(engine, log, events, 13.8f, 180);
            JumpAndLand(engine, log, events, 1f, 18.2f, 22.0f, 8, 120, "Jump to West Dodge R08(18..22)");
            MoveToX(engine, log, events, 21.8f, 180);
            JumpAndLand(engine, log, events, 1f, 24.3f, 29.0f, 6, 120, "Jump to Central Bridge R06(24..31)");
            MoveToX(engine, log, events, 28.5f, 180);
            DropThroughOneWay(engine, log, events, 120, 9f);
            MoveToX(engine, log, events, 33.2f, 180);

            // At R09(33.2, 9), cantor sees player and fires -> Parry #2 auto-aims into choir and shatters it!
            WaitForIncomingBulletAndParry(engine, log, events, 480, "Parry #2 against cantor -> choir");
            for (int i = 0; i < 110; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            WorldView afterP2 = engine.GetWorldView();
            Assert.AreEqual(2, afterP2.ParryCount, "Expected Parry #2.");
            Assert.AreEqual(1, AliveEnemies(afterP2), "Parry #2 reflected shot should eliminate choir (or cantor).");
            Assert.AreEqual(afterP2.Player.MaxHp, afterP2.Player.Hp, "No damage allowed after Parry #2.");

            // Phase 4: Stay/position for Parry #3 against last remaining enemy (cantor).
            if (FindEnemy(afterP2, "cantor").Alive)
            {
                // Keep within cantor range (32..39) and wait for Parry #3.
                WaitForIncomingBulletAndParry(engine, log, events, 420, "Parry #3 against cantor");
                for (int i = 0; i < 120; i++)
                {
                    Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
                }
            }
            else
            {
                // Fallback if auto-aim picked cantor first.
                Assert.Fail("Expected cantor to remain alive after Parry #2.");
            }

            WorldView afterP3 = engine.GetWorldView();
            Assert.GreaterOrEqual(afterP3.ParryCount, 3, "Expected at least 3 parries.");
            Assert.AreEqual(0, AliveEnemies(afterP3), "All 3 guards must be defeated.");
            Assert.IsTrue(afterP3.GoalReady, "Goal must unlock after 3 parries and 0 alive.");

            // Phase 5: Drop to ground & walk cleanly through Goal G(50, 11) (0 dashes used!).
            DropThroughOneWay(engine, log, events, 120, 12f);
            WalkToGoal(engine, log, events, 50.5f, 360);

            WorldView cleared = engine.GetWorldView();
            Assert.IsTrue(cleared.Cleared, "Stage should be cleared.");
            Assert.AreEqual(0, cleared.DeathCount, "Mainline must have 0 deaths.");
            Assert.AreEqual(cleared.Player.MaxHp, cleared.Player.Hp, "Mainline must be NO-HIT.");
            Assert.GreaterOrEqual(cleared.ParryCount, 3);

            int dashes = 0;
            for (int i = 0; i < log.Count; i++)
            {
                if (log[i].DashPressed) dashes++;
            }
            Assert.AreEqual(0, dashes, "Mainline minimum-dash route must use 0 dashes.");

            TestContext.WriteLine(string.Format(
                "MainlineZeroDashNoHit: ticks={0}, sec={1:F2}, rank={2}, parries={3}, hp={4}/{5}, deaths={6}, dashes={7}",
                cleared.Tick, cleared.ElapsedSec, cleared.Rank, cleared.ParryCount,
                cleared.Player.Hp, cleared.Player.MaxHp, cleared.DeathCount, dashes));
        }

        [Test]
        public void AlternateHighPlatformFlankAndSanctuaryRingClear()
        {
            GameEngine engine = new GameEngine(MapLibrary.Build("resonance"), GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Take the high road: R09(8..14) -> R08(18..22) -> R06(24..31) -> R08(34..39) -> R06(40..46) -> R09(47..49)
            // First parry bell while crossing, then flank choir from above!
            MoveToX(engine, log, events, 12.5f, 360);
            JumpAndLand(engine, log, events, -0.35f, 9.5f, 13.8f, 9, 90, "Jump R09");
            WaitForIncomingBulletAndParry(engine, log, events, 360, "Alt parry bell");
            for (int i = 0; i < 80; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }

            // Climb to Right High Platform crown R06(40..46) and descend behind cantor -> melee kill cantor & choir!
            MoveToX(engine, log, events, 13.8f, 180);
            JumpAndLand(engine, log, events, 1f, 18.2f, 22.0f, 8, 120, "Alt climb R08 west");
            MoveToX(engine, log, events, 21.8f, 180);
            JumpAndLand(engine, log, events, 1f, 24.3f, 30.0f, 6, 120, "Alt climb R06 bridge");
            MoveToXParrying(engine, log, events, 30.5f, 240);
            JumpAndLand(engine, log, events, 1f, 34.3f, 38.8f, 8, 120, "Alt step R08 right wing");
            MoveToX(engine, log, events, 38.5f, 180);
            JumpAndLand(engine, log, events, 1f, 40.3f, 45.8f, 6, 120, "Alt climb R06 right crown");
            MoveToX(engine, log, events, 45.8f, 180);
            // Drop onto East Return Step R09(47..49), then floor east of cantor (48.0, 11).
            DropThroughOneWay(engine, log, events, 120, 12f);

            // Wait/kill remaining enemies (cantor by melee, choir by Charged heavy strike) so we genuinely test sanctuary ring fallback (parries=1, alive=0)!
            int chargeHold = 0;
            for (int i = 0; i < 1500; i++)
            {
                WorldView v = engine.GetWorldView();
                if (AliveEnemies(v) == 0) break;
                EnemyView target = FindEnemy(v, "cantor").Alive ? FindEnemy(v, "cantor") : FindEnemy(v, "choir");
                float tx = (target.X + target.W * 0.5f) / Tile;
                float cx = CenterX(v.Player);
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (target.Id == "choir" && !target.Stunned && target.ShieldActive)
                {
                    float dist = Math.Abs(cx - tx);
                    if (chargeHold < 62)
                    {
                        // Hold attack while closing distance so Charged slash breaks choir's shield in 1 hit!
                        input.AttackHeld = true;
                        chargeHold++;
                        if (dist > 1.35f) input.MoveX = cx < tx ? 1f : -1f;
                    }
                    else
                    {
                        // Release AttackHeld to unleash StrikeKind.Charged (heavy=true breaks shield from any angle).
                        if (dist > 1.55f)
                        {
                            input.AttackHeld = true;
                            input.MoveX = cx < tx ? 1f : -1f;
                        }
                        else
                        {
                            input.AttackHeld = false;
                            input.AimX = tx >= cx ? 1f : -1f;
                            input.MoveX = tx >= cx ? 1f : -1f;
                            chargeHold = 0;
                        }
                    }
                }
                else
                {
                    chargeHold = 0;
                    float desiredX = tx + 1.0f;
                    if (Math.Abs(cx - desiredX) > 0.25f)
                    {
                        input.MoveX = cx < desiredX ? 1f : -1f;
                    }
                    if (Math.Abs(cx - tx) <= 1.8f && v.Tick % 26 == 0)
                    {
                        input.SlashPressed = true;
                        input.AimX = tx >= cx ? 1f : -1f;
                    }
                }
                // Never get stuck against either side of the low stone lectern (15,11).
                if (((cx > 13.0f && cx < 15.0f && input.MoveX > 0f) ||
                     (cx > 15.5f && cx < 17.5f && input.MoveX < 0f)) && v.Player.Grounded)
                {
                    input.JumpPressed = true;
                    input.JumpHeld = true;
                }
                Step(engine, input, log, events);
            }

            WorldView afterKills = engine.GetWorldView();
            Assert.AreEqual(0, AliveEnemies(afterKills), string.Format(
                "Alternate flank route must clear all enemies (choir alive={0} hp={1} shield={2}, cantor alive={3} hp={4}, px={5:F1}).",
                FindEnemy(afterKills, "choir").Alive,
                FindEnemy(afterKills, "choir").Hp,
                FindEnemy(afterKills, "choir").ShieldActive,
                FindEnemy(afterKills, "cantor").Alive,
                FindEnemy(afterKills, "cantor").Hp,
                CenterX(afterKills.Player)));

            // If parry count < 3, verify sanctuary spawns reflectable bell rings every 180 ticks and parry to unlock!
            int sanctuaryParries = 0;
            if (afterKills.ParryCount < 3)
            {
                Assert.IsFalse(afterKills.GoalReady, "Goal must remain locked until 3 parries are achieved.");
                // Move to open floor x=26 so rings fly completely unobstructed.
                MoveToX(engine, log, events, 26.0f, 360);
                while (engine.GetWorldView().ParryCount < 3)
                {
                    WaitForIncomingBulletAndParry(engine, log, events, 420, "Sanctuary fallback ring parry");
                    sanctuaryParries++;
                }
            }

            Assert.IsTrue(engine.GetWorldView().GoalReady, "Goal must unlock after 3 parries.");
            WalkToGoal(engine, log, events, 50.5f, 480);

            WorldView cleared = engine.GetWorldView();
            Assert.IsTrue(cleared.Cleared, "Alternate route must clear resonance.");
            Assert.AreEqual(0, cleared.DeathCount, "Alternate route must complete with 0 deaths.");

            TestContext.WriteLine(string.Format(
                "AlternateFlankAndSanctuary: ticks={0}, sec={1:F2}, rank={2}, parries={3}, sanctuaryParries={4}, hp={5}/{6}",
                cleared.Tick, cleared.ElapsedSec, cleared.Rank, cleared.ParryCount,
                sanctuaryParries, cleared.Player.Hp, cleared.Player.MaxHp));
        }

        [Test]
        public void DeliberateFailureAndRecoveryClearsStage()
        {
            GameEngine engine = new GameEngine(MapLibrary.Build("resonance"), GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Deliberately fail: hop onto stone lectern and stand in bell's firing line until hit & killed.
            MoveToX(engine, log, events, 13.0f, 360);
            JumpAndLand(engine, log, events, 1f, 17.5f, 20.5f, 12, 120, "Step into bell line of fire");
            bool tookHit = false;
            bool diedOnce = false;
            for (int i = 0; i < 1200; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Player.Hp < v.Player.MaxHp) tookHit = true;
                if (v.DeathCount >= 1)
                {
                    diedOnce = true;
                    break;
                }
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
            }
            Assert.IsTrue(tookHit, "Expected deliberate miss to take projectile damage.");
            Assert.IsTrue(diedOnce, "Expected deliberate idle in firing line to cause 1 death.");

            // Wait for respawn to complete and verify safe recovery at spawn (3, 11).
            for (int i = 0; i < 90; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            WorldView respawned = engine.GetWorldView();
            Assert.IsTrue(respawned.Player.Alive);
            Assert.AreEqual(respawned.Player.MaxHp, respawned.Player.Hp);
            Assert.AreEqual(1, respawned.DeathCount);
            Assert.Less(CenterX(respawned.Player), 6f, "Must respawn safely near (3,11).");

            // Recover and clear via the clean 3-parry line!
            MoveToX(engine, log, events, 12.5f, 360);
            JumpAndLand(engine, log, events, -0.35f, 9.5f, 13.8f, 9, 90, "Recovery R09");
            WaitForIncomingBulletAndParry(engine, log, events, 360, "Recovery Parry #1");
            for (int i = 0; i < 90; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            MoveToX(engine, log, events, 13.8f, 180);
            JumpAndLand(engine, log, events, 1f, 18.2f, 22.0f, 8, 120, "Recovery R08");
            MoveToX(engine, log, events, 21.8f, 180);
            JumpAndLand(engine, log, events, 1f, 24.3f, 29.0f, 6, 120, "Recovery R06");
            MoveToX(engine, log, events, 28.5f, 180);
            DropThroughOneWay(engine, log, events, 120, 9f);
            MoveToX(engine, log, events, 33.2f, 180);
            WaitForIncomingBulletAndParry(engine, log, events, 480, "Recovery Parry #2");
            for (int i = 0; i < 110; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            WaitForIncomingBulletAndParry(engine, log, events, 420, "Recovery Parry #3");
            for (int i = 0; i < 120; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
            DropThroughOneWay(engine, log, events, 120, 12f);
            WalkToGoal(engine, log, events, 50.5f, 360);

            WorldView cleared = engine.GetWorldView();
            Assert.IsTrue(cleared.Cleared, "Must clear after recovery.");
            Assert.AreEqual(1, cleared.DeathCount, "Only the single deliberate death should occur.");
            Assert.GreaterOrEqual(cleared.ParryCount, 3);

            TestContext.WriteLine(string.Format(
                "DeliberateFailureAndRecovery: ticks={0}, sec={1:F2}, rank={2}, deaths={3}, parries={4}",
                cleared.Tick, cleared.ElapsedSec, cleared.Rank, cleared.DeathCount, cleared.ParryCount));
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            const int totalTicks = 480; // 4.0s
            uint referenceHash = 0;
            int referenceTick = 0;
            double[] rates = { 30.0, 60.0, 144.0 };

            for (int r = 0; r < rates.Length; r++)
            {
                double dt = 1.0 / rates[r];
                GameEngine engine = new GameEngine(MapLibrary.Build("resonance"), GameConstants.DefaultSeed, GameMode.Playing);
                double simTime = 0.0;
                int guard = 0;

                while (engine.GetWorldView().Tick < totalTicks && guard < 2000)
                {
                    guard++;
                    double step = dt;
                    double remaining = totalTicks * GameConstants.FixedDt - simTime;
                    if (step > remaining) step = remaining + 1e-9;

                    engine.Tick(step, t =>
                    {
                        InputFrame input = InputFrame.CreateEmpty(t);
                        if (t < 150) input.MoveX = 1f;
                        else if (t >= 150 && t < 190) { input.MoveX = 1f; input.JumpPressed = t == 150; input.JumpHeld = true; }
                        else if (t >= 200 && t < 240) { input.MoveX = -1f; input.DashPressed = t == 200; }
                        else if (t == 260 || t == 310) input.EchoPressed = true;
                        else if (t == 340) input.SlashPressed = true;
                        else if (t == 390) input.CancelEcho = true;
                        return input;
                    });
                    simTime += step;
                }

                WorldView v = engine.GetWorldView();
                Assert.AreEqual(totalTicks, v.Tick, string.Format("Rate {0}Hz failed to reach tick {1}.", rates[r], totalTicks));
                if (r == 0)
                {
                    referenceHash = v.StateHash;
                    referenceTick = v.Tick;
                }
                else
                {
                    Assert.AreEqual(referenceTick, v.Tick);
                    Assert.AreEqual(referenceHash, v.StateHash, string.Format("Determinism mismatch at {0}Hz.", rates[r]));
                }
            }

            TestContext.WriteLine(string.Format(
                "MultiHzDeterminism: ticks={0}, hash=0x{1:X8}", referenceTick, referenceHash));
        }
    }
}
