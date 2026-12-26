using System;
using System.Collections.Generic;
using System.Globalization;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_castingTests
    {
        private const float Tile = GameConstants.TileSize;

        private static TileType TileAt(LevelData level, int tx, int ty)
        {
            return (TileType)level.Grid[ty * level.Width + tx];
        }

        private static float CenterX(PlayerView p) => (p.X + p.W * 0.5f) / Tile;
        private static float CenterY(PlayerView p) => (p.Y + p.H * 0.5f) / Tile;
        private static float FootY(PlayerView p) => (p.Y + p.H) / Tile;

        private static EnemyView FindEnemy(WorldView v, string id)
        {
            for (int i = 0; i < v.Enemies.Count; i++)
            {
                if (v.Enemies[i].Id == id) return v.Enemies[i];
            }
            return null;
        }

        private static CheckpointView FindCheckpoint(WorldView v, string id)
        {
            for (int i = 0; i < v.Checkpoints.Count; i++)
            {
                if (v.Checkpoints[i].Id == id) return v.Checkpoints[i];
            }
            return null;
        }

        private sealed class Runner
        {
            public readonly GameEngine Engine;
            public readonly List<InputFrame> Log = new List<InputFrame>();
            public readonly List<GameEvent> Events = new List<GameEvent>();

            public Runner(LevelData level)
            {
                Engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            }

            public WorldView View => Engine.GetWorldView();

            public WorldView Step(InputFrame input)
            {
                input.JumpHeld = true;
                Log.Add(input);
                EngineTickResult res = Engine.Tick(GameConstants.FixedDt, _ => input);
                if (res.Events != null) Events.AddRange(res.Events);
                return Engine.GetWorldView();
            }

            public WorldView Idle(int ticks)
            {
                WorldView v = View;
                for (int i = 0; i < ticks; i++) v = Step(InputFrame.CreateEmpty(v.Tick));
                return v;
            }

            public WorldView WalkOff(float dirX, float targetSurfaceY, int holdTicks = 12, int maxTicks = 140)
            {
                WorldView v = View;
                float startY = FootY(v.Player);
                bool leftStart = false;
                int airHold = 0;
                for (int i = 0; i < maxTicks; i++)
                {
                    if (v.Cleared) return v;
                    if (!v.Player.Grounded || Math.Abs(FootY(v.Player) - startY) > 0.1f) leftStart = true;
                    InputFrame input = InputFrame.CreateEmpty(v.Tick);
                    if (!leftStart)
                        input.MoveX = dirX;
                    else if (airHold < holdTicks)
                    {
                        input.MoveX = dirX;
                        airHold++;
                    }
                    input.JumpHeld = false;
                    v = StepDrop(input);
                    if (leftStart && v.Player.Grounded && Math.Abs(FootY(v.Player) - targetSurfaceY) < 0.25f)
                        return v;
                }
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "WalkOff(dir={0:F0}, targetY={1:F1}) timed out at ({2:F2},{3:F2}) gnd={4} hp={5} deaths={6}",
                    dirX, targetSurfaceY, CenterX(View.Player), FootY(View.Player), View.Player.Grounded, View.Player.Hp, View.DeathCount));
                return v;
            }

            public WorldView ShortHopTo(float minX, float maxX, float surfaceY, float moveX, int holdJumpTicks = 8, int maxTicks = 140)
            {
                WorldView v = View;
                for (int i = 0; i < maxTicks; i++)
                {
                    if (v.Cleared) return v;
                    float cx = CenterX(v.Player);
                    float fy = FootY(v.Player);
                    if (i > 4 && v.Player.Grounded && cx >= minX && cx <= maxX && Math.Abs(fy - surfaceY) < 0.2f)
                        return v;
                    InputFrame input = InputFrame.CreateEmpty(v.Tick);
                    if (i == 0) input.JumpPressed = true;
                    input.JumpHeld = i < holdJumpTicks;
                    if (i > 6 && cx >= minX + 0.35f && cx <= maxX - 0.35f && fy <= surfaceY + 0.1f)
                        input.MoveX = 0f;
                    else
                        input.MoveX = moveX;
                    v = StepDrop(input);
                }
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "ShortHopTo([{0:F1}..{1:F1}], y={2:F1}) timed out at ({3:F2},{4:F2}) gnd={5} hp={6} deaths={7}",
                    minX, maxX, surfaceY, CenterX(View.Player), FootY(View.Player), View.Player.Grounded, View.Player.Hp, View.DeathCount));
                return v;
            }

            public WorldView WalkToX(float targetX, float tol = 0.25f, int maxTicks = 900)
            {
                WorldView v = View;
                for (int i = 0; i < maxTicks; i++)
                {
                    if (v.Cleared) return v;
                    float cx = CenterX(v.Player);
                    if (Math.Abs(cx - targetX) <= tol && v.Player.Grounded) return v;
                    InputFrame input = InputFrame.CreateEmpty(v.Tick);
                    float dx = targetX - cx;
                    input.MoveX = Math.Abs(dx) <= tol * 0.5f ? 0f : (dx > 0f ? 1f : -1f);
                    v = Step(input);
                }
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "WalkToX({0:F2}) timed out at ({1:F2},{2:F2}) gnd={3} hp={4} deaths={5}",
                    targetX, CenterX(View.Player), FootY(View.Player), View.Player.Grounded, View.Player.Hp, View.DeathCount));
                return v;
            }

            public WorldView DropThrough(int holdDownTicks = 12, int maxTicks = 120)
            {
                WorldView v = View;
                float startY = FootY(v.Player);
                for (int i = 0; i < maxTicks; i++)
                {
                    if (v.Cleared) return v;
                    InputFrame input = InputFrame.CreateEmpty(v.Tick);
                    if (i < holdDownTicks)
                    {
                        input.MoveY = 1f;
                        if (i == 0) input.JumpPressed = true;
                        input.JumpHeld = true;
                    }
                    else
                    {
                        input.JumpHeld = false;
                    }
                    v = StepDrop(input);
                    if (i > holdDownTicks && v.Player.Grounded && FootY(v.Player) > startY + 0.8f)
                        return v;
                }
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "DropThrough from y={0:F2} timed out at ({1:F2},{2:F2}) gnd={3}",
                    startY, CenterX(View.Player), FootY(View.Player), View.Player.Grounded));
                return v;
            }

            private WorldView StepDrop(InputFrame input)
            {
                Log.Add(input);
                EngineTickResult res = Engine.Tick(GameConstants.FixedDt, _ => input);
                if (res.Events != null) Events.AddRange(res.Events);
                return Engine.GetWorldView();
            }

            public WorldView JumpTo(float minX, float maxX, float surfaceY, float moveX = 0f, int maxTicks = 140, bool dash = false, int dashTick = 12, float dashX = 1f, float dashY = 0f)
            {
                WorldView v = View;
                float target = (minX + maxX) * 0.5f;
                for (int i = 0; i < maxTicks; i++)
                {
                    if (v.Cleared) return v;
                    float cx = CenterX(v.Player);
                    float fy = FootY(v.Player);
                    if (i > 3 && v.Player.Grounded && cx >= minX && cx <= maxX && Math.Abs(fy - surfaceY) < 0.2f)
                        return v;

                    InputFrame input = InputFrame.CreateEmpty(v.Tick);
                    if (i == 0) input.JumpPressed = true;
                    if (dash && i == dashTick)
                    {
                        input.DashPressed = true;
                        input.MoveX = dashX;
                        input.MoveY = dashY;
                    }
                    else if (moveX != 0f)
                    {
                        if (i > 6 && cx >= minX + 0.3f && cx <= maxX - 0.3f && fy <= surfaceY + 0.1f)
                            input.MoveX = 0f;
                        else
                            input.MoveX = moveX;
                    }
                    else
                    {
                        if (cx < minX + 0.35f) input.MoveX = 1f;
                        else if (cx > maxX - 0.35f) input.MoveX = -1f;
                        else input.MoveX = Math.Abs(cx - target) > 0.4f ? (cx < target ? 1f : -1f) : 0f;
                    }
                    v = Step(input);
                }
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "JumpTo([{0:F1}..{1:F1}], y={2:F1}) timed out at ({3:F2},{4:F2}) gnd={5} hp={6} deaths={7}",
                    minX, maxX, surfaceY, CenterX(View.Player), FootY(View.Player), View.Player.Grounded, View.Player.Hp, View.DeathCount));
                return v;
            }

            public WorldView SlashEnemy(string enemyId, float faceX, int maxSlashes = 12)
            {
                WorldView v = View;
                for (int s = 0; s < maxSlashes; s++)
                {
                    EnemyView e = FindEnemy(v, enemyId);
                    if (e == null || !e.Alive) return v;
                    InputFrame slash = InputFrame.CreateEmpty(v.Tick);
                    slash.MoveX = faceX;
                    slash.SlashPressed = true;
                    v = Step(slash);
                    for (int w = 0; w < 26; w++)
                    {
                        e = FindEnemy(v, enemyId);
                        if (e == null || !e.Alive) return v;
                        InputFrame hold = InputFrame.CreateEmpty(v.Tick);
                        hold.MoveX = 0f;
                        v = Step(hold);
                    }
                }
                EnemyView rem = FindEnemy(View, enemyId);
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "SlashEnemy({0}) failed; hp={1}/{2} player=({3:F2},{4:F2}) php={5}",
                    enemyId, rem != null ? rem.Hp : -1, rem != null ? rem.MaxHp : -1,
                    CenterX(View.Player), FootY(View.Player), View.Player.Hp));
                return View;
            }

            public WorldView RunToGoal(float dirX = 1f, int maxTicks = 600)
            {
                WorldView v = View;
                for (int i = 0; i < maxTicks; i++)
                {
                    if (v.Cleared) return v;
                    InputFrame input = InputFrame.CreateEmpty(v.Tick);
                    input.MoveX = dirX;
                    v = Step(input);
                }
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "RunToGoal timed out at ({0:F2},{1:F2}) cleared={2} hp={3}",
                    CenterX(View.Player), FootY(View.Player), View.Cleared, View.Player.Hp));
                return v;
            }

            public int CountEvents(GameEventType type)
            {
                int n = 0;
                for (int i = 0; i < Events.Count; i++)
                    if (Events[i].Type == type) n++;
                return n;
            }
        }

        [Test]
        public void Structure_And_LevelValidator_MatchContract()
        {
            LevelData level = MapLibrary.Build("casting");
            LevelData level2 = MapLibrary.Build("casting");
            Assert.AreNotSame(level, level2);
            Assert.AreNotSame(level.Grid, level2.Grid);

            Assert.AreEqual("casting", level.Id);
            Assert.AreEqual(96, level.Width);
            Assert.AreEqual(20, level.Height);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(11, level.Spawn.Ty);
            Assert.AreEqual(92, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(level, 92, 11));
            Assert.AreEqual(65, MapLibrary.Copper(4).Tx);
            Assert.AreEqual(5, MapLibrary.Copper(4).Ty);
            Assert.AreEqual(MapLibrary.Copper(4).Tx, ChapterRun.CacheAnchor(4).Tx);
            Assert.AreEqual(MapLibrary.Copper(4).Ty, ChapterRun.CacheAnchor(4).Ty);

            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(validated.Ok, validated.Error);

            Assert.AreEqual(0, level.Plates.Count);
            Assert.AreEqual(0, level.Gates.Count);
            foreach (GateDef g in level.Gates)
                Assert.That(g.HeightTiles, Is.InRange(1, 10));

            Assert.AreEqual(2, level.Checkpoints.Count);
            Assert.AreEqual("rest44", level.Checkpoints[0].Id);
            Assert.AreEqual(44, level.Checkpoints[0].Tx);
            Assert.AreEqual(11, level.Checkpoints[0].Ty);
            Assert.AreEqual("rest72", level.Checkpoints[1].Id);
            Assert.AreEqual(72, level.Checkpoints[1].Tx);
            Assert.AreEqual(11, level.Checkpoints[1].Ty);

            Assert.AreEqual(4, level.Enemies.Count);
            Assert.AreEqual("vanguard", level.Enemies[0].Id);
            Assert.AreEqual(EnemyKind.Shield, level.Enemies[0].Kind);
            Assert.AreEqual(51, level.Enemies[0].Tx);
            Assert.AreEqual(11, level.Enemies[0].Ty);
            Assert.AreEqual("dojo-hammer", level.Enemies[1].Id);
            Assert.AreEqual(EnemyKind.Stalker, level.Enemies[1].Kind);
            Assert.AreEqual(70, level.Enemies[1].Tx);
            Assert.AreEqual(11, level.Enemies[1].Ty);
            Assert.AreEqual("watch", level.Enemies[2].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[2].Kind);
            Assert.AreEqual(87, level.Enemies[2].Tx);
            Assert.AreEqual(6, level.Enemies[2].Ty);
            Assert.AreEqual("relay", level.Enemies[3].Id);
            Assert.AreEqual(EnemyKind.Turret, level.Enemies[3].Kind);
            Assert.AreEqual(74, level.Enemies[3].Tx);
            Assert.AreEqual(9, level.Enemies[3].Ty);

            Assert.AreEqual(3, level.Crystals.Count);
            Assert.AreEqual("lift20", level.Crystals[0].Id);
            Assert.AreEqual("lift39", level.Crystals[1].Id);
            Assert.AreEqual("lift73", level.Crystals[2].Id);

            Assert.AreEqual(6, level.Hints.Count);
            HashSet<string> hintTexts = new HashSet<string>(StringComparer.Ordinal);
            foreach (HintDef h in level.Hints)
                Assert.IsTrue(hintTexts.Add(h.Text), "Duplicate hint: " + h.Text);

            // Basket(7,12) sits safely on solid row 12 with zero spikes nearby.
            Assert.AreEqual(TileType.Solid, TileAt(level, 7, 12));
            for (int x = 5; x <= 9; x++)
                Assert.AreNotEqual(TileType.Spike, TileAt(level, x, 11));

            // Every top-layer R07 platform edge drops down onto non-spike terrain.
            int[] dropCols = { 26, 33, 45, 52, 60, 61, 79, 89 };
            for (int i = 0; i < dropCols.Length; i++)
            {
                int col = dropCols[i];
                for (int y = 8; y <= 17; y++)
                    Assert.AreNotEqual(TileType.Spike, TileAt(level, col, y), "Spike under drop col " + col + " row " + y);
            }

            // Story rules for casting / Basket.
            StoryProgress sMissed = new StoryProgress();
            EastRing.Leave(sMissed, "casting");
            Assert.AreEqual(QuestPhase.Missed, EastRing.Phase(sMissed, 3));

            StoryProgress sCarry = new StoryProgress();
            Assert.IsTrue(EastRing.Act(sCarry, "Basket"));
            EastRing.Leave(sCarry, "casting");
            Assert.AreEqual(QuestPhase.Carrying, EastRing.Phase(sCarry, 3));

            // ChapterRun wiring: casting -> knight.
            ChapterRun run = MapLibrary.StartAt("casting");
            Assert.AreEqual("casting", run.BuildRoom().Id);
            WorldView fakeClear = new WorldView { Cleared = true, Level = level, ElapsedSec = 10f };
            Assert.IsTrue(run.Advance(fakeClear));
            Assert.AreEqual("knight", run.BuildRoom().Id);
        }

        [Test]
        public void CopperVault_IsSealedAgainstCheese_AndRequiresSlash()
        {
            LevelData level = MapLibrary.Build("casting");
            // Ceiling R04(61..72), solid floor R07(61..72), right wall col 72(R05..R06).
            for (int x = 61; x <= 72; x++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(level, x, 4), "Ceiling missing at " + x);
                Assert.AreEqual(TileType.Solid, TileAt(level, x, 7), "Floor not solid at " + x);
            }
            Assert.AreEqual(TileType.Solid, TileAt(level, 72, 5));
            Assert.AreEqual(TileType.Solid, TileAt(level, 72, 6));

            // Verify physics blocks entering x=65..71 from the left before slashing cover.
            GameWorld world = new GameWorld(level);
            List<SolidRect> solids = world.GetClosedGateSolids();
            Assert.IsTrue(Physics2D.OverlapsAnySolid(level, solids, 65 * Tile + 2, 5 * Tile + 2, 20, 30),
                "Copper cover must be solid before slashing");
            Assert.IsTrue(Physics2D.OverlapsAnySolid(level, solids, 65 * Tile + 2, 6 * Tile + 2, 20, 30),
                "Copper lower tile must be solid before slashing");

            // Jump upward from under R07(67) cannot pass through solid floor into the vault.
            MoveResult res = Physics2D.MoveAndCollide(
                level, solids, new RectF(67 * Tile + 6, 8 * Tile + 2, 20, 30), 0f, -595f, 0.1f, false);
            Assert.IsTrue(res.HitCeiling, "Solid vault floor must block jumping up from below");
            Assert.GreaterOrEqual(res.Y, 8 * Tile - 0.1f);
        }

        [Test]
        public void SafeObservation_And_RelayHammerReadability()
        {
            LevelData level = MapLibrary.Build("casting");
            Runner r = new Runner(level);
            r.WalkToX(7.5f); // Basket(7,12) safe observation zone
            r.Idle(240);
            Assert.AreEqual(3, r.View.Player.Hp);
            Assert.AreEqual(0, r.View.DeathCount);
            Assert.AreEqual(0, r.CountEvents(GameEventType.BulletFire));
            Assert.AreEqual(0, r.CountEvents(GameEventType.PlayerHit));

            // Verify relay(74,9) and dojo-hammer(70,11) sit within one 960x540 screen (30x16.875 tiles).
            EnemyView hammer = FindEnemy(r.View, "dojo-hammer");
            EnemyView relay = FindEnemy(r.View, "relay");
            Assert.NotNull(hammer);
            Assert.NotNull(relay);
            Assert.AreEqual(9, hammer.MaxHp);
            Assert.AreEqual(5, relay.MaxHp);
            float dxTiles = Math.Abs((relay.X - hammer.X) / Tile);
            float dyTiles = Math.Abs((relay.Y - hammer.Y) / Tile);
            Assert.Less(dxTiles, 6f);
            Assert.Less(dyTiles, 4f);

            // Walk to vantage R10(62..66) and verify relay charges & reinforces dojo-hammer.
            // Jump right via high road to reach R10(62..66) cleanly.
            ClimbToHighRoadVantage(r);
            // Observe relay illuminating amber link & reinforcing dojo-hammer while standing on R10(62..68).
            bool sawReinforced = false;
            bool sawFire = false;
            for (int i = 0; i < 200; i++)
            {
                WorldView v = r.Idle(1);
                if (FindEnemy(v, "dojo-hammer").Reinforced)
                    sawReinforced = true;
                if (sawReinforced && FindEnemy(v, "relay").State == "recover")
                {
                    sawFire = true;
                    break;
                }
            }
            Assert.IsTrue(sawReinforced, "relay must illuminate amber support and reinforce dojo-hammer while charging");
            Assert.IsTrue(sawFire, "relay should complete its shot cycle");

            // Now break relay from R10(72..78) right away during recover/cooldown and verify support clears immediately.
            Runner killRun = new Runner(MapLibrary.Build("casting"));
            killRun.WalkToX(7.5f);
            ClimbToHighRoadVantage(killRun);
            JumpFromVantageToRelayAndKill(killRun);
            Assert.IsFalse(FindEnemy(killRun.View, "relay").Alive);
            Assert.IsFalse(FindEnemy(killRun.View, "dojo-hammer").Reinforced);
        }

        private static void ClimbToHighRoadVantage(Runner r)
        {
            r.WalkToX(12.2f);
            r.JumpTo(15.2f, 19.2f, 12f, 1f);            // over entry spikes (13..14)
            r.WalkToX(17.5f);
            r.JumpTo(18.0f, 19.9f, 10f, 1f);            // R10(18..19)
            r.JumpTo(20.0f, 24.8f, 9f, 1f);             // R09(20..24)
            r.WalkToX(24.0f);
            r.JumpTo(26.0f, 33.8f, 7f, 1f);             // R07(26..33), lift20
            r.WalkToX(32.8f);
            r.JumpTo(39.0f, 43.8f, 9f, 1f, 180, true, 16, 1f, 0f); // dash across to R09(39..43)
            r.WalkToX(43.0f);
            r.JumpTo(45.0f, 52.8f, 7f, 1f);             // R07(45..52), lift39, over vanguard
            r.WalkToX(51.8f);
            r.JumpTo(56.0f, 60.8f, 9f, 1f);             // R09(56..60)
            r.WalkToX(60.2f);
            r.WalkOff(1f, 10f, 14);                     // drop cleanly onto R10(62..66) safe vantage
        }

        private static void JumpFromVantageToRelayAndKill(Runner r)
        {
            r.WalkToX(68.4f);
            r.JumpTo(72.4f, 77.6f, 10f, 1f, 140, true, 14, 1f, 0f);
            r.WalkToX(75.55f, 0.25f);
            r.SlashEnemy("relay", -1f, 10);
        }

        private static void FinishFromRelayToGoal(Runner r)
        {
            r.WalkToX(76.5f);
            r.JumpTo(77.1f, 79.8f, 9f, 1f);             // R09(77..79)
            r.WalkToX(78.2f);
            r.JumpTo(79.1f, 89.5f, 7f, 1f);             // R07(79..89), lift73
            r.WalkToX(85.4f, 0.35f);
            // Kill watch if still alive, or skip right past it safely onto exit deck
            if (FindEnemy(r.View, "watch").Alive)
                r.SlashEnemy("watch", 1f, 8);
            r.WalkToX(90.5f, 0.6f);
            r.Idle(45);
            r.RunToGoal(1f, 400);
        }

        [Test]
        public void MainRoute_HighRoad_SkipCopper_BreakRelay_Clears()
        {
            Runner r = new Runner(MapLibrary.Build("casting"));
            r.WalkToX(7.5f); // Basket(7,12)
            ClimbToHighRoadVantage(r);
            JumpFromVantageToRelayAndKill(r);
            Assert.IsFalse(FindEnemy(r.View, "relay").Alive);
            Assert.IsFalse(FindEnemy(r.View, "dojo-hammer").Reinforced);
            FinishFromRelayToGoal(r);

            WorldView v = r.View;
            TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "[MainRoute HighRoad] ticks={0} elapsed={1:F2}s rank={2} hp={3} deaths={4} killed={5} cache={6} mem={7}",
                v.Tick, v.ElapsedSec, v.Rank, v.Player.Hp, v.DeathCount, v.EnemiesKilled, v.CacheOpen, v.MemoryTaken));

            Assert.IsTrue(v.Cleared);
            Assert.IsFalse(v.CacheOpen);
            Assert.IsFalse(v.MemoryTaken);
            Assert.AreEqual(0, v.DeathCount);
            Assert.LessOrEqual(v.ElapsedSec, v.Level.ParTimeSec);
        }

        [Test]
        public void CopperRoute_ReverseHook_CollectsMemory_AndClears()
        {
            Runner r = new Runner(MapLibrary.Build("casting"));
            r.WalkToX(7.5f);
            ClimbToHighRoadVantage(r);

            // Reverse back out left from R10(62) by dropping onto R12 or jumping straight from R09(56..60) -> Copper vault!
            // Here we test the real reverse-hook flow: climb to R09(56..60) → vault R07(61..64) → slash Copper(65,5) → take memory → reverse left to R09 → finish!
            Runner hook = new Runner(MapLibrary.Build("casting"));
            hook.WalkToX(7.5f);
            hook.WalkToX(12.2f);
            hook.JumpTo(15.2f, 19.2f, 12f, 1f);
            hook.WalkToX(17.5f);
            hook.JumpTo(18.0f, 19.9f, 10f, 1f);
            hook.JumpTo(20.0f, 24.8f, 9f, 1f);
            hook.WalkToX(24.0f);
            hook.JumpTo(26.0f, 33.8f, 7f, 1f);
            hook.WalkToX(32.8f);
            hook.JumpTo(39.0f, 43.8f, 9f, 1f, 180, true, 16, 1f, 0f);
            hook.WalkToX(43.0f);
            hook.JumpTo(45.0f, 52.8f, 7f, 1f);
            hook.WalkToX(51.8f);
            hook.JumpTo(56.0f, 60.8f, 9f, 1f);            // R09(56..60)
            hook.WalkToX(60.0f);
            hook.JumpTo(61.2f, 64.5f, 7f, 1f);            // R07(61..64) vault entrance
            hook.WalkToX(64.1f, 0.25f);
            InputFrame slash = InputFrame.CreateEmpty(hook.View.Tick);
            slash.MoveX = 1f;
            slash.SlashPressed = true;
            hook.Step(slash);
            hook.Idle(18);
            Assert.IsTrue(hook.View.CacheOpen, "Slashing from x=64.1 must break Copper cover at (65,5)");

            // Walk right into vault interior (67..68.5) to take the memory ledger.
            hook.WalkToX(68.2f, 0.35f);
            Assert.IsTrue(hook.View.MemoryTaken, "Memory behind Copper cover must be picked up");

            // Reverse back out left onto R09(56..60), then drop onto R10(62..68) & clear!
            hook.WalkToX(61.6f, 0.3f);
            hook.WalkOff(-1f, 9f, 14);
            hook.WalkToX(60.2f);
            hook.WalkOff(1f, 10f, 14);
            JumpFromVantageToRelayAndKill(hook);
            FinishFromRelayToGoal(hook);

            WorldView v = hook.View;
            TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "[CopperRoute] ticks={0} elapsed={1:F2}s rank={2} hp={3} deaths={4} cache={5} mem={6}",
                v.Tick, v.ElapsedSec, v.Rank, v.Player.Hp, v.DeathCount, v.CacheOpen, v.MemoryTaken));

            Assert.IsTrue(v.Cleared);
            Assert.IsTrue(v.CacheOpen);
            Assert.IsTrue(v.MemoryTaken);
            Assert.AreEqual(0, v.DeathCount);

            ChapterRun run = MapLibrary.StartAt("casting");
            Assert.IsTrue(run.Advance(v));
            Assert.AreNotEqual(0, run.Memories & (1 << 4), "ChapterRun must record casting memory bit");
        }

        [Test]
        public void AlternateRoute_LowRoad_SlagTrough_DodgesHammer_Clears()
        {
            Runner r = new Runner(MapLibrary.Build("casting"));
            r.WalkToX(7.5f);
            r.WalkToX(12.2f);
            r.JumpTo(15.2f, 19.2f, 12f, 1f);

            // Drop through slag trough 1, traverse stepping islands, climb back to rest44.
            r.WalkToX(19.0f);
            r.DropThrough();                            // lands on R14(17..20)
            r.WalkToX(20.4f);
            r.WalkOff(1f, 15f, 16);                     // drop onto R15(22..26)
            r.WalkToX(26.1f);
            r.ShortHopTo(29.2f, 33.8f, 15f, 1f, 9);     // R15(29..33)
            r.WalkToX(33.1f);
            r.ShortHopTo(36.2f, 40.8f, 15f, 1f, 9);     // R15(36..40)
            r.WalkToX(39.8f);
            r.ShortHopTo(41.2f, 44.8f, 14f, 1f, 14);    // R14(41..44)
            r.WalkToX(43.2f);
            r.JumpTo(44.2f, 46.8f, 12f, 1f);            // R12(44) activates rest44
            Assert.IsTrue(FindCheckpoint(r.View, "rest44").Activated);

            // Bypass vanguard(51,11) via R09(39..43) -> R07(45..52) -> R09(56..60).
            r.WalkToX(43.5f);
            r.JumpTo(39.2f, 43.8f, 9f, 0f);
            r.WalkToX(43.0f);
            r.JumpTo(45.0f, 52.8f, 7f, 1f);
            r.WalkToX(52.0f);
            r.JumpTo(56.0f, 60.8f, 9f, 1f);
            // Drop cleanly from R09(59.5) onto R12(59.5), then drop down into slag trough 2 to dodge dojo-hammer(70,11)!
            r.WalkToX(59.5f);
            r.DropThrough();
            Assert.GreaterOrEqual(FootY(r.View.Player), 11.8f);
            r.WalkToX(60.5f);
            r.DropThrough();                            // R14(59..62)
            r.WalkToX(62.2f);
            r.WalkOff(1f, 15f, 16);                     // R15(64..67)
            r.WalkToX(67.0f);
            r.ShortHopTo(70.2f, 73.8f, 15f, 1f, 9);     // R15(70..73) directly beneath dojo-hammer!
            r.WalkToX(73.0f);
            r.ShortHopTo(76.2f, 79.8f, 15f, 1f, 9);     // R15(76..79)
            r.WalkToX(78.8f);
            r.ShortHopTo(79.2f, 82.8f, 14f, 1f, 14);    // R14(79..82)
            r.WalkToX(81.5f);
            r.JumpTo(83.2f, 86.5f, 12f, 1f);            // R12(83..95) exit deck
            r.RunToGoal(1f, 500);

            WorldView v = r.View;
            TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "[AlternateRoute LowRoad] ticks={0} elapsed={1:F2}s rank={2} hp={3} deaths={4} hammerAlive={5}",
                v.Tick, v.ElapsedSec, v.Rank, v.Player.Hp, v.DeathCount, FindEnemy(v, "dojo-hammer").Alive));

            Assert.IsTrue(v.Cleared);
            Assert.IsTrue(FindEnemy(v, "dojo-hammer").Alive);
            Assert.AreEqual(0, v.DeathCount);
            Assert.AreEqual(0, r.CountEvents(GameEventType.PlayerDie));
        }

        [Test]
        public void DeliberateFailure_RespawnAtRest72_AndRecover()
        {
            Runner r = new Runner(MapLibrary.Build("casting"));
            r.WalkToX(7.5f);
            ClimbToHighRoadVantage(r);

            // Drop directly onto R12(68) then walk right to rest72(72,11) without killing relay or dojo-hammer.
            r.WalkToX(68.0f);
            r.DropThrough();
            r.WalkToX(72.5f, 0.35f);
            Assert.IsTrue(FindCheckpoint(r.View, "rest72").Activated, "rest72 must activate");

            // Stand AFK in front of dojo-hammer(70,11) until killed once.
            int deathTick = -1;
            float deathX = 0f;
            for (int i = 0; i < 900; i++)
            {
                WorldView v = r.Idle(1);
                if (v.DeathCount >= 1 && deathTick < 0)
                {
                    deathTick = v.Tick;
                    deathX = CenterX(v.Player);
                    break;
                }
            }
            Assert.Greater(deathTick, 0, "Standing AFK at rest72 in range of dojo-hammer should cause a deliberate death");
            Assert.AreEqual(1, r.CountEvents(GameEventType.PlayerDie));

            // Wait for respawn (delay ~42 ticks).
            int respawnTick = -1;
            for (int i = 0; i < 90; i++)
            {
                WorldView v = r.Idle(1);
                if (v.Player.Alive && v.Player.Grounded)
                {
                    respawnTick = v.Tick;
                    break;
                }
            }
            Assert.Greater(respawnTick, deathTick);
            Assert.LessOrEqual(respawnTick - deathTick, 60);
            Assert.AreEqual(3, r.View.Player.Hp);
            Assert.That(CenterX(r.View.Player), Is.InRange(71.5f, 73.5f));

            // Immediately recover from rest72 by dropping through R12 into slag trough 2 and exiting!
            r.DropThrough();                            // drops straight to R15(70..73)!
            r.WalkToX(73.0f);
            r.ShortHopTo(76.2f, 79.8f, 15f, 1f, 9);
            r.WalkToX(78.8f);
            r.ShortHopTo(79.2f, 82.8f, 14f, 1f, 14);
            r.WalkToX(81.5f);
            r.JumpTo(83.2f, 86.5f, 12f, 1f);
            r.RunToGoal(1f, 500);

            WorldView end = r.View;
            TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "[DeliberateFailure] deathTick={0} ({1:F2}s) deathX={2:F2} respawnDelay={3} recoverTotal={4:F2}s hp={5} rank={6}",
                deathTick, deathTick * GameConstants.FixedDt, deathX, respawnTick - deathTick, end.ElapsedSec, end.Player.Hp, end.Rank));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(1, end.DeathCount);
        }

        [Test]
        public void MainRoute_IsDeterministicAcrossCadencesAndRepeats()
        {
            Runner r = new Runner(MapLibrary.Build("casting"));
            r.WalkToX(7.5f);
            ClimbToHighRoadVantage(r);
            JumpFromVantageToRelayAndKill(r);
            FinishFromRelayToGoal(r);
            Assert.IsTrue(r.View.Cleared);
            InputFrame[] script = r.Log.ToArray();

            GameEngine e1 = new GameEngine(MapLibrary.Build("casting"), GameConstants.DefaultSeed, GameMode.Playing);
            GameEngine e2 = new GameEngine(MapLibrary.Build("casting"), GameConstants.DefaultSeed, GameMode.Playing);
            for (int i = 0; i < script.Length; i++)
            {
                InputFrame f = script[i];
                e1.Tick(GameConstants.FixedDt, _ => f);
                e2.Tick(GameConstants.FixedDt, _ => f);
            }
            WorldView v1 = e1.GetWorldView();
            WorldView v2 = e2.GetWorldView();
            Assert.IsTrue(v1.Cleared);
            Assert.AreEqual(v1.Tick, v2.Tick);
            Assert.AreEqual(v1.StateHash, v2.StateHash);

            ReplayData replay = new ReplayData
            {
                LevelId = "casting",
                Seed = GameConstants.DefaultSeed,
                Ticks = script.Length,
                Inputs = new List<InputFrame>(script),
                Truncated = false,
            };
            DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(
                MapLibrary.Build("casting"),
                replay,
                DeterminismSource.Showcase);
            Assert.IsTrue(report.Passed, report.Error ?? "multi-hz determinism failed");
            Assert.IsTrue(report.CadenceConsistent, report.Error ?? "cadence inconsistent");
            Assert.IsNull(report.FirstDivergenceTick);
            Assert.IsFalse(report.Truncated);
            Assert.AreEqual(script.Length, report.TicksVerified);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
        }
    }
}
