using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    /// <summary>
    /// forge（中继熔炉）房间的合同、机制与路线测试。
    /// 三条可玩路线：主线（高台跨过守卫拆灯 → 炉底盲区斩守卫 → 吊台）、
    /// 备选（掩体前空窗强打先杀守卫 → 再拆灯）、故意失败后复活恢复。
    /// </summary>
    [TestFixture]
    public class Map_forgeTests
    {
        private const float Tile = GameConstants.TileSize;
        private const string RouteFileName = "route_forge.txt";

        // ------------------------------------------------------------------
        // 基础读取与描述
        // ------------------------------------------------------------------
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

        private static float EnemyCenterX(EnemyView e) => (e.X + e.W * 0.5f) / Tile;

        private static string Describe(WorldView v)
        {
            EnemyView relay = FindEnemy(v, "relay");
            EnemyView guard = FindEnemy(v, "forge-guard");
            return string.Format(CultureInfo.InvariantCulture,
                "t={0,4} ({1,5:F2}s) P=({2:F2},{3:F2}) gnd={4} hp={5} dash={6} | guard=({7:F2},{8:F2}) {9} f={10} hp={11} poise={12} reinf={13} tele={14:F2} act={15} | relay {16} hp={17} tele={18:F2} | bul={19} cleared={20} deaths={21}",
                v.Tick, v.ElapsedSec, CenterX(v.Player), CenterY(v.Player), v.Player.Grounded, v.Player.Hp, v.Player.DashReady,
                EnemyCenterX(guard), (guard.Y + guard.H * 0.5f) / Tile, guard.State, guard.Facing, guard.Hp, guard.Poise, guard.Reinforced, guard.Telegraph, guard.HunterAction,
                relay.State, relay.Hp, relay.Telegraph, v.Bullets.Count, v.Cleared, v.DeathCount);
        }

        // ------------------------------------------------------------------
        // 驱动器：与 ChapterRoute 回放语义一致（JumpHeld 恒为 true）
        // ------------------------------------------------------------------
        private sealed class Runner
        {
            public readonly GameEngine Engine;
            public readonly List<InputFrame> Log = new List<InputFrame>();
            public readonly List<bool> GroundedLog = new List<bool>();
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
                WorldView v = Engine.GetWorldView();
                GroundedLog.Add(v.Player.Grounded);
                return v;
            }

            public WorldView Idle(int ticks)
            {
                WorldView v = View;
                for (int i = 0; i < ticks; i++) v = Step(InputFrame.CreateEmpty(v.Tick));
                return v;
            }

            public WorldView WalkToX(float targetX, float tol = 0.2f, int maxTicks = 900)
            {
                WorldView v = View;
                for (int i = 0; i < maxTicks; i++)
                {
                    float cx = CenterX(v.Player);
                    if (Math.Abs(cx - targetX) <= tol && v.Player.Grounded) return v;
                    InputFrame input = InputFrame.CreateEmpty(v.Tick);
                    float dx = targetX - cx;
                    input.MoveX = Math.Abs(dx) <= tol * 0.5f ? 0f : (dx > 0 ? 1f : -1f);
                    v = Step(input);
                }
                Assert.Fail("WalkToX(" + targetX + ") timed out at x=" + CenterX(View.Player).ToString("F2"));
                return v;
            }

            public WorldView JumpTo(float minX, float maxX, float surfaceY, int holdTicks = 46, int maxTicks = 120, float moveBias = 0f)
            {
                WorldView v = View;
                float target = (minX + maxX) * 0.5f;
                for (int i = 0; i < maxTicks; i++)
                {
                    float cx = CenterX(v.Player);
                    float fy = FootY(v.Player);
                    if (v.Cleared) return v;
                    if (i > 2 && v.Player.Grounded && cx >= minX && cx <= maxX && Math.Abs(fy - surfaceY) < 0.12f)
                    {
                        return v;
                    }
                    InputFrame input = InputFrame.CreateEmpty(v.Tick);
                    if (i == 0) input.JumpPressed = true;
                    if (cx < minX + 0.1f) input.MoveX = 1f;
                    else if (cx > maxX - 0.1f) input.MoveX = -1f;
                    else input.MoveX = Math.Abs(cx - target) > 0.2f ? (cx < target ? 1f : -1f) : 0f;
                    if (moveBias != 0f && i < holdTicks) input.MoveX = moveBias;
                    v = Step(input);
                }
                Assert.Fail(string.Format(CultureInfo.InvariantCulture,
                    "JumpTo([{0:F1},{1:F1}] y={2:F1}) timed out at ({3:F2},{4:F2}) gnd={5} alive={6} cleared={7}",
                    minX, maxX, surfaceY, CenterX(View.Player), FootY(View.Player), View.Player.Grounded, View.Player.Alive, View.Cleared));
                return v;
            }
        }

        // ------------------------------------------------------------------
        // 可复用的操作段
        // ------------------------------------------------------------------
        private static WorldView GoToObservationSpot(Runner r)
        {
            WorldView v = r.WalkToX(10.4f, 0.15f);
            if (v.Tick < 240) v = r.Idle(240 - v.Tick);
            return v;
        }

        private static WorldView ClimbToSlab(Runner r)
        {
            WorldView v = r.JumpTo(12.2f, 13.8f, 14f, 46, 100, 1f);   // 掩体顶
            v = r.JumpTo(15.2f, 16.8f, 12f, 46, 110, 1f);              // 单向高台 P1
            v = r.JumpTo(19.4f, 21.7f, 10f, 46, 110, 1f);              // 单向高台 P2
            v = r.WalkToX(21.55f, 0.08f);
            v = r.JumpTo(25.3f, 29.7f, 9f, 46, 120, 1f);               // 断电台台面
            return v;
        }

        private static WorldView KillRelay(Runner r)
        {
            WorldView v = r.View;
            int lastSlash = -100;
            for (int i = 0; i < 300; i++)
            {
                EnemyView relay = FindEnemy(v, "relay");
                if (relay == null || !relay.Alive) break;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float pcx = CenterX(v.Player);
                if (pcx > 26.15f) input.MoveX = -1f;
                if (v.Tick - lastSlash >= 25 && pcx <= 26.3f)
                {
                    input.SlashPressed = true;
                    input.MoveX = -1f;
                    lastSlash = v.Tick;
                }
                v = r.Step(input);
            }
            Assert.IsFalse(FindEnemy(r.View, "relay").Alive, "relay should die to five slashes from the slab lip");
            return r.View;
        }

        // 从台面边沿走下：dir=+1 右侧盲区，dir=-1 左侧地面。离开支撑后再保持 8 帧方向输入以免挂边。
        private static WorldView StepOffSlab(Runner r, int dir)
        {
            WorldView v = r.View;
            bool leftLedge = false;
            int coast = 0;
            for (int i = 0; i < 300; i++)
            {
                if (leftLedge && coast <= 0 && v.Player.Grounded && FootY(v.Player) > 15.4f) return v;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (!leftLedge)
                {
                    input.MoveX = dir;
                }
                else if (coast > 0)
                {
                    coast--;
                    input.MoveX = dir;
                }
                v = r.Step(input);
                if (!leftLedge && !v.Player.Grounded)
                {
                    leftLedge = true;
                    coast = 8;
                }
            }
            Assert.Fail("StepOffSlab(" + dir + ") timed out at (" + CenterX(r.View.Player).ToString("F2") + "," + FootY(r.View.Player).ToString("F2") + ")");
            return v;
        }

        // 守卫决斗：在预警时跳过/穿过守卫绕背，在恢复与硬直窗口连斩。
        private static WorldView FightGuard(Runner r, int maxTicks = 1600)
        {
            WorldView v = r.View;
            int lastSlash = -100;
            bool hop = false;
            int hopDir = 0;
            for (int i = 0; i < maxTicks; i++)
            {
                EnemyView guard = FindEnemy(v, "forge-guard");
                if (guard == null || !guard.Alive) return v;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float gcx = EnemyCenterX(guard);
                float pcx = CenterX(v.Player);
                float dx = gcx - pcx, adx = Math.Abs(dx);
                int dir = dx >= 0 ? 1 : -1;
                string st = guard.State;
                bool grounded = v.Player.Grounded;
                if (hop && grounded) { hop = false; hopDir = 0; }
                if (hop)
                {
                    float behind = (pcx - gcx) * hopDir;
                    input.MoveX = behind < 0.7f ? hopDir : 0f;
                }
                else if (st == "telegraph")
                {
                    if (guard.HunterAction == HunterMove.Rising || guard.HunterAction == HunterMove.Pounce)
                    {
                        input.MoveX = adx < 5.6f ? -dir : 0f;
                    }
                    else if (v.Player.DashReady && adx <= 2.6f)
                    {
                        input.DashPressed = true;
                        input.MoveX = dir;
                    }
                    else
                    {
                        input.JumpPressed = true;
                        input.MoveX = dir;
                        hop = true;
                        hopDir = dir;
                    }
                }
                else if (st == "lunge")
                {
                    input.MoveX = 0f;
                }
                else
                {
                    if (adx > 1.2f) input.MoveX = dir;
                    if (adx <= 1.55f && grounded && v.Tick - lastSlash >= 25)
                    {
                        input.SlashPressed = true;
                        input.MoveX = dir;
                        lastSlash = v.Tick;
                    }
                }
                v = r.Step(input);
            }
            Assert.Fail("FightGuard timed out: " + Describe(r.View));
            return r.View;
        }

        // 整跳越过掩体：dir=+1 从左侧翻到正面，dir=-1 从正面翻回左侧。
        private static WorldView LeapOverCover(Runner r, int dir)
        {
            WorldView v = r.View;
            for (int i = 0; i < 150; i++)
            {
                bool landed = i > 2 && v.Player.Grounded && FootY(v.Player) > 15.4f &&
                              (dir > 0 ? CenterX(v.Player) > 14.4f : CenterX(v.Player) < 12.1f);
                if (landed) return v;
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i == 0) input.JumpPressed = true;
                input.MoveX = dir;
                v = r.Step(input);
            }
            Assert.Fail("LeapOverCover(" + dir + ") timed out at (" + CenterX(r.View.Player).ToString("F2") + "," + FootY(r.View.Player).ToString("F2") + ")");
            return v;
        }

        private static WorldView WaitGuardAt(Runner r, float minX, float maxX, int maxTicks = 600)
        {
            WorldView v = r.View;
            for (int i = 0; i < maxTicks; i++)
            {
                EnemyView guard = FindEnemy(v, "forge-guard");
                float gx = EnemyCenterX(guard);
                if (guard.State == "patrol" && gx >= minX && gx <= maxX) return v;
                v = r.Step(InputFrame.CreateEmpty(v.Tick));
            }
            Assert.Fail("WaitGuardAt timed out at guard=" + EnemyCenterX(FindEnemy(r.View, "forge-guard")).ToString("F2"));
            return v;
        }

        private static WorldView ExitThroughHangingPlatform(Runner r)
        {
            WorldView v = r.WalkToX(31.0f, 0.15f);
            v = r.JumpTo(32.3f, 33.7f, 14f, 46, 100, 1f);   // 出口台阶
            Assert.IsFalse(v.Cleared, "exit step must not touch the goal tile");
            Assert.IsTrue(v.GoalReady, "GoalReady should be true once both guards are dead");
            v = r.JumpTo(35.3f, 37.7f, 12f, 46, 100, 1f);   // 浇铸吊台，途中触碰 G
            Assert.IsTrue(v.Cleared, "touching G from the hanging platform must clear the room");
            return v;
        }

        private static int CountEvents(Runner r, GameEventType type)
        {
            int n = 0;
            for (int i = 0; i < r.Events.Count; i++) if (r.Events[i].Type == type) n++;
            return n;
        }

        private static bool HasEvent(Runner r, GameEventType type, string id)
        {
            for (int i = 0; i < r.Events.Count; i++)
            {
                if (r.Events[i].Type == type && r.Events[i].Id == id) return true;
            }
            return false;
        }

        // 最长连续“全空输入且落地站立”帧数（不含观察窗），用于说明没有强制等待。
        // 空中松手帧不计入：整跳的滞空时间（约 87 tick）不是等待。
        private static int LongestGroundedIdleRun(List<InputFrame> log, List<bool> grounded, int fromIndex, int toIndex, out int startIndex)
        {
            int best = 0, run = 0;
            startIndex = -1;
            for (int i = fromIndex; i < toIndex && i < log.Count && i < grounded.Count; i++)
            {
                InputFrame f = log[i];
                bool empty = Math.Abs(f.MoveX) < 0.01f && Math.Abs(f.MoveY) < 0.01f &&
                             !f.JumpPressed && !f.DashPressed && !f.SlashPressed && !f.EchoPressed && !f.Freeze && !f.AttackHeld;
                run = empty && grounded[i] ? run + 1 : 0;
                if (run > best) { best = run; startIndex = i - run + 1; }
            }
            return best;
        }

        // ------------------------------------------------------------------
        // 路线录制与回放（与 ChapterRoute 的 route_<stage>.txt 格式一致）
        // ------------------------------------------------------------------
        private static string RouteLine(InputFrame f)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7}",
                (int)Math.Round(f.MoveX), (int)Math.Round(f.MoveY),
                f.JumpPressed ? 1 : 0, f.DashPressed ? 1 : 0, f.SlashPressed ? 1 : 0,
                f.EchoPressed ? 1 : 0, f.Freeze ? 1 : 0, f.AttackHeld ? 1 : 0);
        }

        private static List<string> RouteLines(List<InputFrame> log, int count)
        {
            List<string> lines = new List<string>(count);
            for (int i = 0; i < count && i < log.Count; i++) lines.Add(RouteLine(log[i]));
            return lines;
        }

        private static GameWorld ReplayRoute(LevelData level, IEnumerable<string> lines, out int steps)
        {
            GameWorld w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            steps = 0;
            foreach (string row in lines)
            {
                string trimmed = row.Trim();
                if (trimmed.Length == 0) continue;
                string[] data = trimmed.Split(',');
                InputFrame input = InputFrame.CreateEmpty(w.Tick);
                input.MoveX = int.Parse(data[0], CultureInfo.InvariantCulture);
                input.MoveY = int.Parse(data[1], CultureInfo.InvariantCulture);
                input.JumpHeld = true;
                input.JumpPressed = data[2] == "1";
                input.DashPressed = data[3] == "1";
                input.SlashPressed = data[4] == "1";
                input.EchoPressed = data[5] == "1";
                input.Freeze = data.Length > 6 && data[6] == "1";
                input.AttackHeld = data.Length > 7 && data[7] == "1";
                w.Step(input);
                steps++;
                if (w.Cleared) break;
            }
            return w;
        }

        private static string FindModuleFile(string fileName)
        {
            string[] roots = { Environment.GetEnvironmentVariable("CHRONO_ECHO_PROJECT"), Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory, AppDomain.CurrentDomain.BaseDirectory };
            foreach (string start in roots)
            {
                if (string.IsNullOrEmpty(start)) continue;
                DirectoryInfo dir = new DirectoryInfo(start);
                for (int i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
                {
                    string candidate = Path.Combine(dir.FullName, "Assets", "Scripts", "Core", "Maps", "forge", fileName);
                    if (File.Exists(candidate)) return candidate;
                    string nested = Path.Combine(dir.FullName, "ChronoEchoUnity", "Assets", "Scripts", "Core", "Maps", "forge", fileName);
                    if (File.Exists(nested)) return nested;
                }
            }
            Assert.Fail("Could not locate Assets/Scripts/Core/Maps/forge/" + fileName);
            return null;
        }

        // ------------------------------------------------------------------
        // 1. 房间合同：尺寸、锚点、敌人配对、可选收集、提示
        // ------------------------------------------------------------------
        [Test]
        public void Structure_MatchesContract()
        {
            LevelData level = MapLibrary.Build("forge");
            Assert.AreEqual("forge", level.Id);
            Assert.AreEqual("中继熔炉", level.Name);
            Assert.AreEqual("Relay Furnace", level.Subtitle);
            Assert.IsTrue(level.Chapter);
            Assert.AreEqual(40, level.Width);
            Assert.AreEqual(18, level.Height);
            Assert.AreEqual(40 * 18, level.Grid.Length);
            Assert.AreEqual(3, level.Spawn.Tx);
            Assert.AreEqual(15, level.Spawn.Ty);
            Assert.AreEqual(36, level.Goal.Tx);
            Assert.AreEqual(11, level.Goal.Ty);
            Assert.AreEqual(45f, level.ParTimeSec);

            // 外框封闭且无尖刺
            int spikes = 0;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    TileType t = TileAt(level, x, y);
                    if (t == TileType.Spike) spikes++;
                    bool border = x == 0 || y == 0 || x == level.Width - 1 || y >= 16 || y <= 2;
                    if (border) Assert.AreEqual(TileType.Solid, t, "border tile (" + x + "," + y + ")");
                }
            }
            Assert.AreEqual(0, spikes, "forge uses no spikes");
            Assert.AreEqual(TileType.Goal, TileAt(level, 36, 11));

            // 炉前掩体 (12..13,14..15)
            for (int x = 12; x <= 13; x++)
                for (int y = 14; y <= 15; y++)
                    Assert.AreEqual(TileType.Solid, TileAt(level, x, y), "cover (" + x + "," + y + ")");
            Assert.AreEqual(TileType.Empty, TileAt(level, 12, 13));
            Assert.AreEqual(TileType.Empty, TileAt(level, 13, 13));

            // 单向高台 P1 (15..16,12) 与 P2 (19..21,10)
            for (int x = 15; x <= 16; x++) Assert.AreEqual(TileType.OneWay, TileAt(level, x, 12), "P1 (" + x + ",12)");
            for (int x = 19; x <= 21; x++) Assert.AreEqual(TileType.OneWay, TileAt(level, x, 10), "P2 (" + x + ",10)");
            for (int x = 15; x <= 16; x++) Assert.AreEqual(TileType.Empty, TileAt(level, x, 11));
            for (int x = 19; x <= 21; x++) Assert.AreEqual(TileType.Empty, TileAt(level, x, 9));

            // 背侧断电台台体 (25..29,9..12)，台底通道 (25..29,13..15) 可通行
            for (int x = 25; x <= 29; x++)
            {
                for (int y = 9; y <= 12; y++) Assert.AreEqual(TileType.Solid, TileAt(level, x, y), "slab (" + x + "," + y + ")");
                for (int y = 13; y <= 15; y++) Assert.AreEqual(TileType.Empty, TileAt(level, x, y), "tunnel (" + x + "," + y + ")");
            }
            Assert.AreEqual(TileType.Empty, TileAt(level, 24, 8), "relay mount tile is open air");

            // 出口台阶 (32..33,14..15) 与浇铸吊台 (35..37,12)
            for (int x = 32; x <= 33; x++)
                for (int y = 14; y <= 15; y++)
                    Assert.AreEqual(TileType.Solid, TileAt(level, x, y), "exit step (" + x + "," + y + ")");
            for (int x = 35; x <= 37; x++) Assert.AreEqual(TileType.OneWay, TileAt(level, x, 12), "hanging platform (" + x + ",12)");

            // 敌人：唯一配对 relay + forge-guard，保留特殊 ID
            Assert.AreEqual(2, level.Enemies.Count);
            EnemyDef relay = level.Enemies.Find(e => e.Id == "relay");
            EnemyDef guard = level.Enemies.Find(e => e.Id == "forge-guard");
            Assert.IsNotNull(relay);
            Assert.IsNotNull(guard);
            Assert.AreEqual(EnemyKind.Turret, relay.Kind);
            Assert.AreEqual(24, relay.Tx);
            Assert.AreEqual(8, relay.Ty);
            Assert.AreEqual(EnemyKind.Stalker, guard.Kind);
            Assert.AreEqual(18, guard.Tx);
            Assert.AreEqual(15, guard.Ty);
            Assert.AreEqual(2, guard.PatrolRange ?? 0);

            // 可选收集 ember 在台面右上，不在出生点/出口上
            Assert.AreEqual(1, level.Crystals.Count);
            Assert.AreEqual("ember", level.Crystals[0].Id);
            Assert.AreEqual(29, level.Crystals[0].Tx);
            Assert.AreEqual(8, level.Crystals[0].Ty);
            Assert.AreNotEqual(level.Spawn.Tx, level.Crystals[0].Tx);
            Assert.AreNotEqual(level.Goal.Tx, level.Crystals[0].Tx);

            // 无压板、无闸、无检查点、无 Boss
            Assert.AreEqual(0, level.Plates.Count);
            Assert.AreEqual(0, level.Gates.Count);
            Assert.AreEqual(0, level.Checkpoints.Count);
            Assert.IsNull(level.Boss);

            // 提示全部非空且在房内
            Assert.AreEqual(5, level.Hints.Count);
            for (int i = 0; i < level.Hints.Count; i++)
            {
                HintDef h = level.Hints[i];
                Assert.IsFalse(string.IsNullOrEmpty(h.Text), "hint " + i);
                Assert.GreaterOrEqual(h.Tx, 1);
                Assert.LessOrEqual(h.Tx, 38);
                Assert.GreaterOrEqual(h.Ty, 1);
                Assert.LessOrEqual(h.Ty, 15);
            }

            // 章节入口与独立实例
            ChapterRun chapter = MapLibrary.StartAt("forge");
            Assert.AreEqual("forge", chapter.BuildRoom().Id);
            LevelData again = MapLibrary.Build("forge");
            Assert.AreNotSame(level.Grid, again.Grid);
            Assert.AreNotSame(level.Enemies, again.Enemies);
            level.Grid[0] = 0;
            Assert.AreEqual((int)TileType.Solid, again.Grid[0], "Build must return an independent grid");
            Assert.AreEqual("forge", EnemyLibrary.Arena("Relay").Id);
        }

        // ------------------------------------------------------------------
        // 2. 无风险观察点：出生 → 掩体后观察守卫巡逻与琥珀线熄灭
        // ------------------------------------------------------------------
        [Test]
        public void SafeSpot_BehindCover_IsRiskFreeObservationPoint()
        {
            Runner r = new Runner(MapLibrary.Build("forge"));
            WorldView v = r.WalkToX(10.4f, 0.15f);
            float minG = 999f, maxG = -999f;
            bool anyRelayBusy = false, anyReinforced = false, anyAlert = false;
            for (int i = 0; i < 240; i++)
            {
                v = r.Step(InputFrame.CreateEmpty(v.Tick));
                EnemyView relay = FindEnemy(v, "relay");
                EnemyView guard = FindEnemy(v, "forge-guard");
                if (relay.State != "idle" || relay.Telegraph > 0f) anyRelayBusy = true;
                if (guard.Reinforced) anyReinforced = true;
                if (guard.State != "patrol") anyAlert = true;
                float gx = EnemyCenterX(guard);
                if (gx < minG) minG = gx;
                if (gx > maxG) maxG = gx;
                Assert.AreEqual(3, v.Player.Hp, "player must stay untouched behind cover");
            }
            Assert.IsFalse(anyRelayBusy, "relay cannot reach the ground behind the cover");
            Assert.IsFalse(anyReinforced, "amber link stays off while relay is idle");
            Assert.IsFalse(anyAlert, "guard patrol must not see through the cover");
            Assert.GreaterOrEqual(minG, 16.4f);
            Assert.LessOrEqual(maxG, 20.6f);
            Assert.Greater(maxG - minG, 1.5f, "guard patrol must be visible from the observation spot");
            Assert.AreEqual(0, v.Bullets.Count);
            Assert.AreEqual(0, r.Events.FindAll(e => e.Type == GameEventType.PlayerHit).Count);
            Assert.AreEqual(0, v.DeathCount);

            // 视线几何：掩体后被挡，掩体顶暴露
            LevelData level = MapLibrary.Build("forge");
            List<SolidRect> none = new List<SolidRect>();
            float px = v.Player.X + v.Player.W * 0.5f, py = v.Player.Y + v.Player.H * 0.5f;
            RaycastHit blocked = Physics2D.RaycastWorld(level, none, 24.5f * Tile, 8.5f * Tile, px, py);
            Assert.IsTrue(blocked.Hit, "relay-to-observer ray must be blocked by the cover");
            RaycastHit exposed = Physics2D.RaycastWorld(level, none, 24.5f * Tile, 8.5f * Tile, 13.5f * Tile, 13.5f * Tile);
            Assert.IsFalse(exposed.Hit, "cover top is in relay line of sight");
        }

        // ------------------------------------------------------------------
        // 3. 第一次接触：踏上掩体顶 → 中继灯蓄力 → 琥珀线亮起（守卫强化）
        //    → 开火 → 缩回掩体挡下射线 → 支援衰减后琥珀线熄灭
        // ------------------------------------------------------------------
        [Test]
        public void CoverTop_BaitsRelayShot_AndAmberLinkShowsSupport()
        {
            Runner r = new Runner(MapLibrary.Build("forge"));
            WorldView v = GoToObservationSpot(r);
            Assert.AreEqual("idle", FindEnemy(v, "relay").State);

            v = r.JumpTo(12.2f, 13.8f, 14f, 46, 100, 1f);
            Assert.AreEqual(14f, FootY(v.Player), 0.05f, "standing on cover top");
            Assert.AreEqual("charge", FindEnemy(v, "relay").State, "stepping on cover top exposes the player to the relay");

            int amberTick = -1, fireTick = -1, offTick = -1;
            for (int i = 0; i < 200; i++)
            {
                v = r.Step(InputFrame.CreateEmpty(v.Tick));
                EnemyView relay = FindEnemy(v, "relay");
                EnemyView guard = FindEnemy(v, "forge-guard");
                if (amberTick < 0 && relay.Telegraph > 0.75f)
                {
                    amberTick = v.Tick;
                    Assert.IsTrue(guard.Reinforced, "amber link must light up when relay telegraph exceeds 0.75");
                }
                if (amberTick >= 0 && relay.State == "recover")
                {
                    fireTick = v.Tick;
                    break;
                }
                Assert.AreEqual(3, v.Player.Hp);
            }
            Assert.Greater(amberTick, 0);
            Assert.Greater(fireTick, amberTick);
            Assert.AreEqual(1, v.Bullets.Count, "relay bolt should be in flight right after firing");
            Assert.AreEqual(1, CountEvents(r, GameEventType.BulletFire));

            // 缩回掩体后：射线被掩体挡下，玩家不掉血
            for (int i = 0; i < 140 && !(v.Player.Grounded && FootY(v.Player) > 15.4f); i++)
            {
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = -1f;
                v = r.Step(input);
            }
            Assert.Less(CenterX(v.Player), 11.2f, "ducked behind cover");
            for (int i = 0; i < 260; i++)
            {
                v = r.Step(InputFrame.CreateEmpty(v.Tick));
                EnemyView guard = FindEnemy(v, "forge-guard");
                if (offTick < 0 && !guard.Reinforced) offTick = v.Tick;
            }
            Assert.AreEqual(3, v.Player.Hp, "cover must block the bolt");
            Assert.AreEqual(0, CountEvents(r, GameEventType.PlayerHit));
            Assert.AreEqual(1, CountEvents(r, GameEventType.BulletFire), "relay must not re-fire while player is hidden");
            Assert.Greater(offTick, fireTick, "amber link fades after support ticks expire");
            Assert.AreEqual("idle", FindEnemy(v, "relay").State);
            Assert.IsFalse(FindEnemy(v, "forge-guard").Reinforced);
            Assert.AreEqual(5, FindEnemy(v, "forge-guard").Hp);
            Assert.AreEqual(5, FindEnemy(v, "relay").Hp);
            TestContext.Out.WriteLine("COVER TOP amberTick=" + amberTick + " fireTick=" + fireTick + " supportOffTick=" + offTick);
        }

        // ------------------------------------------------------------------
        // 4. 主线：高台跨过守卫 → 拆中继灯 → 炉底盲区斩守卫 → 浇铸吊台
        // ------------------------------------------------------------------
        [Test]
        public void MainRoute_RelayFirst_ClearsWithoutDeaths()
        {
            Runner r = new Runner(MapLibrary.Build("forge"));
            WorldView v = GoToObservationSpot(r);
            int relayDeadTick = -1, guardDeadTick = -1, amberTick = -1, supportOffAfterKill = -1;
            bool guardAliveWhenRelayDied = false;

            v = ClimbToSlab(r);
            Assert.AreEqual(9f, FootY(v.Player), 0.05f, "on relay slab top");
            Assert.AreEqual("relay", FindEnemy(v, "relay").Id);
            Assert.IsTrue(FindEnemy(v, "relay").Alive);

            // 拆灯过程中记录琥珀线（支援）状态
            int lastSlash = -100;
            for (int i = 0; i < 300; i++)
            {
                EnemyView relay = FindEnemy(v, "relay");
                EnemyView guard = FindEnemy(v, "forge-guard");
                if (!guard.Reinforced && relay.Alive && amberTick < 0 && relay.State == "charge") amberTick = v.Tick;
                if (!relay.Alive)
                {
                    relayDeadTick = v.Tick;
                    guardAliveWhenRelayDied = guard.Alive;
                    supportOffAfterKill = v.Tick;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float pcx = CenterX(v.Player);
                if (pcx > 26.15f) input.MoveX = -1f;
                if (v.Tick - lastSlash >= 25 && pcx <= 26.3f)
                {
                    input.SlashPressed = true;
                    input.MoveX = -1f;
                    lastSlash = v.Tick;
                }
                v = r.Step(input);
            }
            Assert.Greater(relayDeadTick, 0, "relay must die on the slab top");
            Assert.IsTrue(guardAliveWhenRelayDied, "main route kills relay first while guard is still alive");
            Assert.IsFalse(FindEnemy(v, "forge-guard").Reinforced, "relay death must cut support immediately");
            Assert.AreEqual(3, v.Player.Hp, "climb + relay kill takes no damage");
            Assert.AreEqual(0, v.DeathCount);

            // 走过台面右端拾取 ember（可选收集），再落向炉底盲区
            v = r.WalkToX(29.55f, 0.08f);
            Assert.IsTrue(HasEvent(r, GameEventType.CrystalPickup, "ember"), "ember pickup on slab top-right");
            Assert.IsFalse(v.Crystals[0].Active);
            Assert.IsTrue(v.Player.DashReady);

            v = StepOffSlab(r, 1);
            float landX = CenterX(v.Player);
            Assert.That(landX, Is.InRange(30.0f, 31.6f), "lands on the ground right of the slab");
            Assert.AreEqual(16f, FootY(v.Player), 0.06f);
            List<SolidRect> none = new List<SolidRect>();
            float pcxNow = v.Player.X + v.Player.W * 0.5f, pcyNow = v.Player.Y + v.Player.H * 0.5f;
            Assert.IsTrue(Physics2D.RaycastWorld(MapLibrary.Build("forge"), none, 24.5f * Tile, 8.5f * Tile, pcxNow, pcyNow).Hit,
                "slab must block relay line of sight to the ground on its right");
            Assert.IsTrue(Physics2D.RaycastWorld(MapLibrary.Build("forge"), none, 24.5f * Tile, 8.5f * Tile, 27.5f * Tile, 15.5f * Tile).Hit,
                "tunnel under the slab is also hidden from the relay");

            // 炉底盲区等待守卫进洞，换层绕背后连斩
            v = r.WalkToX(27.0f, 0.12f);
            int duelStartTick = v.Tick;
            v = FightGuard(r, 1600);
            guardDeadTick = v.Tick;
            Assert.IsFalse(FindEnemy(v, "forge-guard").Alive, "guard must die in the under-slab duel");
            Assert.IsFalse(FindEnemy(v, "relay").Alive);
            Assert.Greater(guardDeadTick, relayDeadTick);
            Assert.AreEqual(3, v.Player.Hp, "under-slab duel takes no damage");
            Assert.AreEqual(0, v.DeathCount);

            // 出口：台阶 → 吊台 → G
            Assert.IsFalse(v.Cleared);
            v = ExitThroughHangingPlatform(r);
            Assert.IsTrue(v.Cleared);
            Assert.AreEqual(0, v.DeathCount);
            Assert.AreEqual(3, v.Player.Hp);
            Assert.AreEqual(RankGrade.S, v.Rank);
            Assert.LessOrEqual(v.ElapsedSec, 45f, "main route stays inside ParTimeSec");
            Assert.AreEqual(1, CountEvents(r, GameEventType.StageClear));
            Assert.AreEqual(2, CountEvents(r, GameEventType.EnemyDie));

            // 无强制等待：除 2 秒观察窗外的“落地站立且无输入”连续帧。
            // 跑图/拆灯/出口段只允许连斩冷却间隔（约 24 tick）；
            // 决斗段最长的一次站定是守卫 Pounce 的预警 58 tick + 冲刺 31 tick（玩家主动让招，不是环境计时门）。
            int travelIdleBefore = LongestGroundedIdleRun(r.Log, r.GroundedLog, 240, duelStartTick, out _);
            int duelIdle = LongestGroundedIdleRun(r.Log, r.GroundedLog, duelStartTick, guardDeadTick, out _);
            int travelIdleAfter = LongestGroundedIdleRun(r.Log, r.GroundedLog, guardDeadTick, r.Log.Count, out _);
            TestContext.Out.WriteLine("MAIN ROUTE ticks=" + r.Log.Count + " clearTick=" + v.Tick + " elapsed=" + v.ElapsedSec.ToString("F2") +
                "s relayDead=" + relayDeadTick + " guardDead=" + guardDeadTick + " amberTick=" + amberTick +
                " idleBeforeDuel=" + travelIdleBefore + " idleDuel=" + duelIdle + " idleAfterDuel=" + travelIdleAfter);
            Assert.LessOrEqual(travelIdleBefore, 30, "travel + relay kill only pause for slash cooldown (~24 tick)");
            Assert.LessOrEqual(duelIdle, 95, "duel hold is at most one Pounce whiff (58 windup + 31 lunge)");
            Assert.LessOrEqual(travelIdleAfter, 30, "exit leg has no waiting at all");
            Assert.IsTrue(amberTick > 0, "amber link is observed during the climb");
        }

        // ------------------------------------------------------------------
        // 5. 主线（跳过 ember 收集）：从台面左侧落下，绕行台底通道仍可通关
        // ------------------------------------------------------------------
        [Test]
        public void MainRoute_SkippingEmberCrystal_StillClears()
        {
            Runner r = new Runner(MapLibrary.Build("forge"));
            WorldView v = GoToObservationSpot(r);
            v = ClimbToSlab(r);
            v = KillRelay(r);
            Assert.IsTrue(v.Crystals[0].Active, "ember not collected yet");

            v = StepOffSlab(r, -1);
            float landX = CenterX(v.Player);
            Assert.That(landX, Is.InRange(23.4f, 24.75f), "lands left of the slab");
            Assert.AreEqual(16f, FootY(v.Player), 0.06f);
            Assert.IsFalse(HasEvent(r, GameEventType.CrystalPickup, "ember"), "skipping ember must be possible");

            // 从台底通道走到盲区，再迎战守卫
            v = r.WalkToX(27.0f, 0.12f);
            Assert.That(CenterX(v.Player), Is.InRange(26.8f, 27.2f));
            v = FightGuard(r, 1800);
            Assert.IsFalse(FindEnemy(v, "forge-guard").Alive);
            Assert.IsTrue(v.Crystals[0].Active, "ember still untouched");
            Assert.AreEqual(0, v.DeathCount);

            v = ExitThroughHangingPlatform(r);
            Assert.IsTrue(v.Cleared);
            Assert.IsFalse(HasEvent(r, GameEventType.CrystalPickup, "ember"));
            Assert.AreEqual(0, v.DeathCount);
            Assert.LessOrEqual(v.ElapsedSec, 45f);
        }

        // ------------------------------------------------------------------
        // 6. 备选：掩体正面空窗强打，先杀 forge-guard，再拆 relay
        // ------------------------------------------------------------------
        [Test]
        public void AlternateRoute_GuardFirst_ThenRelay_Clears()
        {
            Runner r = new Runner(MapLibrary.Build("forge"));
            WorldView v = r.WalkToX(11.45f, 0.08f);
            v = WaitGuardAt(r, 18.9f, 20.6f);
            Assert.AreEqual(3, v.Player.Hp);

            v = LeapOverCover(r, 1);
            Assert.IsTrue(FindEnemy(v, "forge-guard").Alive);
            Assert.IsTrue(FindEnemy(v, "relay").Alive);
            Assert.IsFalse(FindEnemy(v, "forge-guard").Reinforced, "duel starts in the amber-off window");

            bool sawReinforced = false, sawWindowOpen = false;
            int relayHpAtGuardDeath = -1, guardDeadTick = -1, hpAtGuardDeath = -1;
            int lastSlash = -100;
            bool hop = false;
            int hopDir = 0;
            for (int i = 0; i < 1600; i++)
            {
                EnemyView guard = FindEnemy(v, "forge-guard");
                EnemyView relay = FindEnemy(v, "relay");
                if (guard.Reinforced) sawReinforced = true; else sawWindowOpen = true;
                if (!guard.Alive)
                {
                    relayHpAtGuardDeath = relay.Hp;
                    guardDeadTick = v.Tick;
                    hpAtGuardDeath = v.Player.Hp;
                    break;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float gcx = EnemyCenterX(guard);
                float pcx = CenterX(v.Player);
                float dx = gcx - pcx, adx = Math.Abs(dx);
                int dir = dx >= 0 ? 1 : -1;
                string st = guard.State;
                bool grounded = v.Player.Grounded;
                if (hop && grounded) { hop = false; hopDir = 0; }
                if (hop)
                {
                    float behind = (pcx - gcx) * hopDir;
                    input.MoveX = behind < 0.7f ? hopDir : 0f;
                }
                else if (st == "telegraph")
                {
                    if (guard.HunterAction == HunterMove.Rising || guard.HunterAction == HunterMove.Pounce)
                    {
                        input.MoveX = adx < 5.6f ? -dir : 0f;
                    }
                    else if (v.Player.DashReady && adx <= 2.6f)
                    {
                        input.DashPressed = true;
                        input.MoveX = dir;
                    }
                    else
                    {
                        input.JumpPressed = true;
                        input.MoveX = dir;
                        hop = true;
                        hopDir = dir;
                    }
                }
                else if (st == "lunge")
                {
                    input.MoveX = 0f;
                }
                else
                {
                    if (adx > 1.2f) input.MoveX = dir;
                    if (adx <= 1.55f && grounded && v.Tick - lastSlash >= 25)
                    {
                        input.SlashPressed = true;
                        input.MoveX = dir;
                        lastSlash = v.Tick;
                    }
                }
                v = r.Step(input);
            }
            Assert.IsFalse(FindEnemy(v, "forge-guard").Alive, "guard must die first in the alternate route");
            Assert.AreEqual(5, relayHpAtGuardDeath, "relay must still be at full HP when the guard falls");
            Assert.IsTrue(sawReinforced, "amber link lights up while relay charges at the player");
            Assert.IsTrue(sawWindowOpen, "amber-off window is available for punishing");
            Assert.AreEqual(0, v.DeathCount);
            Assert.GreaterOrEqual(v.Player.Hp, 1);

            // 翻回掩体左侧，再走主线拆灯
            v = LeapOverCover(r, -1);
            Assert.Less(CenterX(v.Player), 12.1f);
            v = r.WalkToX(10.4f, 0.15f);
            v = ClimbToSlab(r);
            v = KillRelay(r);
            Assert.IsFalse(FindEnemy(v, "relay").Alive);
            Assert.AreEqual(0, v.DeathCount);

            v = r.WalkToX(29.55f, 0.08f);
            Assert.IsTrue(HasEvent(r, GameEventType.CrystalPickup, "ember"));
            v = StepOffSlab(r, 1);
            v = r.WalkToX(31.0f, 0.15f);
            v = r.JumpTo(32.3f, 33.7f, 14f, 46, 100, 1f);
            Assert.IsTrue(v.GoalReady);
            v = r.JumpTo(35.3f, 37.7f, 12f, 46, 100, 1f);
            Assert.IsTrue(v.Cleared);
            Assert.AreEqual(0, v.DeathCount);
            Assert.GreaterOrEqual(v.Player.Hp, 1);
            TestContext.Out.WriteLine("ALTERNATE ROUTE ticks=" + r.Log.Count + " elapsed=" + v.ElapsedSec.ToString("F2") + "s hp=" + v.Player.Hp +
                " guardDeadTick=" + guardDeadTick + " hpAtGuardDeath=" + hpAtGuardDeath + " relayHpAtGuardDeath=" + relayHpAtGuardDeath);
        }

        // ------------------------------------------------------------------
        // 7. 故意失败与恢复：站在掩体正面不动被守卫击杀 → 原点复活 → 通关
        // ------------------------------------------------------------------
        [Test]
        public void DeliberateFailure_AndRecovery_Clears()
        {
            Runner r = new Runner(MapLibrary.Build("forge"));
            WorldView v = r.WalkToX(11.45f, 0.08f);
            v = WaitGuardAt(r, 18.9f, 20.6f);
            v = LeapOverCover(r, 1);
            float frontX = CenterX(v.Player);

            int diedTick = -1;
            for (int i = 0; i < 1500; i++)
            {
                if (!v.Player.Alive) { diedTick = v.Tick; break; }
                v = r.Step(InputFrame.CreateEmpty(v.Tick));
            }
            Assert.Greater(diedTick, 0, "standing still in front of the guard must be lethal");
            Assert.AreEqual(0, v.Player.Hp);
            Assert.AreEqual(1, v.DeathCount);
            Assert.AreEqual(1, CountEvents(r, GameEventType.PlayerDie));
            Assert.AreEqual(2, CountEvents(r, GameEventType.PlayerHit), "two non-fatal hits before the killing blow");
            Assert.AreEqual(3, CountEvents(r, GameEventType.PlayerHit) + CountEvents(r, GameEventType.PlayerDie), "three blows bring the player down");
            // 站定不动：受击击退会把角色推开约 0.9 格，死亡点仍在掩体正面的决斗走廊内
            Assert.That(CenterX(v.Player), Is.InRange(13.5f, 16.2f), "death point is the duel lane in front of the cover (knockback included)");
            TestContext.Out.WriteLine("DEATH frontX=" + frontX.ToString("F2") + " diedX=" + CenterX(v.Player).ToString("F2") + " diedTick=" + diedTick + " y=" + FootY(v.Player).ToString("F2"));
            Assert.IsTrue(FindEnemy(v, "relay").Alive);
            Assert.IsTrue(FindEnemy(v, "forge-guard").Alive);

            int respawnStart = v.Tick;
            for (int i = 0; i < 200 && !(v.Player.Alive && v.Player.Grounded); i++)
                v = r.Step(InputFrame.CreateEmpty(v.Tick));
            int respawnEnd = v.Tick;
            Assert.IsTrue(v.Player.Alive, "player must respawn");
            Assert.AreEqual(3, v.Player.Hp);
            Assert.AreEqual(1, v.DeathCount);
            Assert.AreEqual(3.5f, CenterX(v.Player), 0.15f, "respawn at room spawn");
            Assert.AreEqual(16f, FootY(v.Player), 0.08f);
            Assert.LessOrEqual(v.Tick - respawnStart, 60, "respawn delay is short");
            Assert.IsTrue(FindEnemy(v, "relay").Alive, "enemies are not reset on death");
            Assert.AreEqual(5, FindEnemy(v, "forge-guard").Hp);
            Assert.AreEqual(5, FindEnemy(v, "relay").Hp);

            // 恢复：从出生点回到掩体，改走先杀守卫的路线
            v = r.WalkToX(11.45f, 0.08f);
            v = WaitGuardAt(r, 18.9f, 20.6f);
            v = LeapOverCover(r, 1);
            v = FightGuard(r, 1800);
            Assert.IsFalse(FindEnemy(v, "forge-guard").Alive, "recovery kills the guard first");
            Assert.IsTrue(FindEnemy(v, "relay").Alive);
            v = LeapOverCover(r, -1);
            v = r.WalkToX(10.4f, 0.15f);
            v = ClimbToSlab(r);
            v = KillRelay(r);
            Assert.IsFalse(FindEnemy(v, "relay").Alive);
            v = StepOffSlab(r, 1);
            v = ExitThroughHangingPlatform(r);
            Assert.IsTrue(v.Cleared);
            Assert.AreEqual(1, v.DeathCount, "recovery run adds no further deaths");
            Assert.GreaterOrEqual(v.Player.Hp, 1);
            TestContext.Out.WriteLine("RECOVERY ticks=" + r.Log.Count + " diedTick=" + diedTick + " respawnEndTick=" + respawnEnd + " respawnDelay=" + (respawnEnd - diedTick) +
                " elapsed=" + v.ElapsedSec.ToString("F2") + "s hp=" + v.Player.Hp + " rank=" + v.Rank);
        }

        // ------------------------------------------------------------------
        // 8. 候选回放：Core/Maps/forge/route_forge.txt 与主线录制一致，
        //    并以 ChapterRoute 语义回放通关、推进到 casting
        // ------------------------------------------------------------------
        [Test]
        public void RouteFile_MatchesRecordedMainRoute_AndReplaysInChapter()
        {
            Runner r = new Runner(MapLibrary.Build("forge"));
            WorldView v = GoToObservationSpot(r);
            v = ClimbToSlab(r);
            v = KillRelay(r);
            v = r.WalkToX(29.55f, 0.08f);
            v = StepOffSlab(r, 1);
            v = r.WalkToX(27.0f, 0.12f);
            v = FightGuard(r, 1600);
            v = ExitThroughHangingPlatform(r);
            Assert.IsTrue(v.Cleared);
            int recorded = r.Log.Count;

            string path = FindModuleFile(RouteFileName);
            List<string> fileLines = new List<string>();
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.Trim().Length > 0) fileLines.Add(line.Trim());
            }
            List<string> expected = RouteLines(r.Log, recorded);
            Assert.AreEqual(expected.Count, fileLines.Count, "route_forge.txt line count must match the recorded main route");
            for (int i = 0; i < expected.Count; i++)
            {
                if (expected[i] != fileLines[i])
                    Assert.Fail("route_forge.txt diverges from recorded main route at line " + (i + 1) + ": file=" + fileLines[i] + " expected=" + expected[i]);
            }

            int steps;
            GameWorld w = ReplayRoute(MapLibrary.Build("forge"), fileLines, out steps);
            Assert.AreEqual(recorded, steps);
            Assert.IsTrue(w.Cleared, "route file must clear forge under ChapterRoute semantics");
            Assert.AreEqual(0, w.DeathCount);
            Assert.AreEqual(3, w.Player.Hp);
            Assert.AreEqual(2, w.EnemiesKilled);
            Assert.LessOrEqual(w.ElapsedSec, 45f);

            ChapterRun chapter = MapLibrary.StartAt("forge");
            Assert.AreEqual("forge", chapter.BuildRoom().Id);
            WorldView view = w.ToWorldView();
            Assert.IsTrue(chapter.Advance(view), "forge must advance the chapter run");
            Assert.AreEqual("casting", chapter.BuildRoom().Id, "forge leads to casting");
            Assert.IsFalse(chapter.Advance(view), "Advance must not fire twice");
        }

        // ------------------------------------------------------------------
        // 9. 确定性：主线输入 30/60/144Hz 逐帧哈希一致；重复运行终态一致
        // ------------------------------------------------------------------
        [Test]
        public void MainRoute_IsDeterministicAcrossCadencesAndRepeats()
        {
            LevelData level = MapLibrary.Build("forge");
            Runner a = new Runner(level);
            WorldView va = GoToObservationSpot(a);
            va = ClimbToSlab(a);
            va = KillRelay(a);
            va = a.WalkToX(29.55f, 0.08f);
            va = StepOffSlab(a, 1);
            va = a.WalkToX(27.0f, 0.12f);
            va = FightGuard(a, 1600);
            va = ExitThroughHangingPlatform(a);
            Assert.IsTrue(va.Cleared);
            uint hashA = va.StateHash;
            int ticksA = a.Log.Count;

            Runner b = new Runner(MapLibrary.Build("forge"));
            WorldView vb = GoToObservationSpot(b);
            vb = ClimbToSlab(b);
            vb = KillRelay(b);
            vb = b.WalkToX(29.55f, 0.08f);
            vb = StepOffSlab(b, 1);
            vb = b.WalkToX(27.0f, 0.12f);
            vb = FightGuard(b, 1600);
            vb = ExitThroughHangingPlatform(b);
            Assert.AreEqual(ticksA, b.Log.Count);
            Assert.AreEqual(hashA, vb.StateHash, "identical inputs must yield identical final state hash");

            ReplayData replay = new ReplayData
            {
                LevelId = "forge",
                Seed = GameConstants.DefaultSeed,
                Ticks = ticksA,
                Inputs = new List<InputFrame>(a.Log),
                Truncated = false,
            };
            DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(level, replay, DeterminismSource.Showcase);
            Assert.IsTrue(report.Passed, report.Error ?? "multi-hz determinism failed");
            Assert.IsTrue(report.CadenceConsistent);
            Assert.IsNull(report.FirstDivergenceTick);
            Assert.IsFalse(report.Truncated);
            Assert.AreEqual(ticksA, report.TicksVerified);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
        }
    }
}
