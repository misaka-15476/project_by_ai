using System;

namespace ChronoEcho.Core
{
    /// <summary>
    /// v2.0.0 Metroidvania Expansion:
    /// - 2 vertical multi-exit hub shafts (furnace-well, spire-shaft)
    /// - 3 Hollow Knight-inspired precision platforming gauntlets (pendulum-chasm, slag-gauntlet, chrono-white-spire)
    /// </summary>
    public static class ExpansionRooms
    {
        public static LevelData Build(string id)
        {
            switch (id)
            {
                case OldCity.FurnaceWell: return BuildFurnaceWell();
                case OldCity.SpireShaft: return BuildSpireShaft();
                case OldCity.PendulumChasm: return BuildPendulumChasm();
                case OldCity.SlagGauntlet: return BuildSlagGauntlet();
                case OldCity.WhiteSpire: return BuildWhiteSpire();
                default: throw new ArgumentException(id);
            }
        }

        private static string[] BlankGrid(int w, int h)
        {
            var rows = new string[h];
            for (int y = 0; y < h; y++)
                rows[y] = (y == 0 || y >= h - 2) ? new string('#', w) : "#" + new string('.', w - 2) + "#";
            return rows;
        }

        private static void Strip(string[] rows, int x, int y, int n, char c = '=')
        {
            if (y <= 0 || y >= rows.Length - 1) return;
            int start = Math.Max(1, x);
            int len = Math.Min(n, rows[y].Length - 1 - start);
            if (len <= 0) return;
            rows[y] = rows[y].Remove(start, len).Insert(start, new string(c, len));
        }

        private static LevelData Finalize(string id, string name, string subtitle, GridPos spawn, string[] rows, float parSec)
        {
            int w = rows[0].Length, h = rows.Length;
            Strip(rows, w - 2, h - 3, 1, 'G');
            var m = MapLibrary.Layout(id, name, spawn, rows);
            m.Grid[(h - 3) * w + (w - 2)] = 0;
            m.Subtitle = subtitle;
            m.ParTimeSec = parSec;
            return m;
        }

        // 1. Mid-Ring Vertical Hub: 熔炉深井 (34x34)
        // Links: (4,17) <-> forge, (29,13) <-> casting, (5,31) <-> pendulums, (28,5) <-> slag-gauntlet
        private static LevelData BuildFurnaceWell()
        {
            const int w = 34, h = 34;
            var rows = BlankGrid(w, h);
            // Bottom floor safe landing for (5,31) and lower combat deck
            Strip(rows, 14, 31, 6, '^');
            Strip(rows, 10, 29, 8);
            Strip(rows, 20, 27, 9);
            Strip(rows, 12, 25, 9);
            Strip(rows, 4, 23, 8);
            Strip(rows, 14, 21, 9);
            Strip(rows, 22, 19, 8);
            // Mid-west forge entrance ledge (4,17) -> floor at y=18
            Strip(rows, 2, 18, 9, '#');
            Strip(rows, 14, 16, 8);
            // Mid-east casting entrance ledge (29,13) -> floor at y=14
            Strip(rows, 23, 14, 9, '#');
            Strip(rows, 12, 12, 9);
            Strip(rows, 5, 10, 8);
            Strip(rows, 15, 8, 9);
            // Upper-east slag-gauntlet entrance ledge (28,5) -> floor at y=6
            Strip(rows, 24, 6, 8, '#');

            var m = Finalize(OldCity.FurnaceWell, "熔炉深井", "Furnace Hub Shaft", new GridPos(4, 17), rows, 50f);
            m.Enemies.Add(new EnemyDef { Id = "fw-turret1", Kind = EnemyKind.Turret, Tx = 16, Ty = 20, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "fw-shield1", Kind = EnemyKind.Shield, Tx = 15, Ty = 11, Facing = 1, PatrolRange = 2 });
            m.Enemies.Add(new EnemyDef { Id = "fw-turret2", Kind = EnemyKind.Turret, Tx = 7, Ty = 9, Facing = 1 });
            m.Checkpoints.Add(new CheckpointDef { Id = "fw-cp1", Tx = 6, Ty = 17 });
            m.Hints.Add(new HintDef { Tx = 5, Ty = 16, Text = "熔炉深井 · 上攀通往熔渣尖刺廊，下潜通往双摆暗道" });
            return m;
        }

        // 2. East-Ring Vertical Hub: 钟楼尖塔 (34x36)
        // Links: (4,33) <-> mirror, (29,17) <-> vestry, (17,5) <-> chrono-white-spire
        private static LevelData BuildSpireShaft()
        {
            const int w = 34, h = 36;
            var rows = BlankGrid(w, h);
            Strip(rows, 14, 33, 6, '^');
            Strip(rows, 9, 31, 9);
            Strip(rows, 19, 29, 10);
            Strip(rows, 11, 27, 9);
            Strip(rows, 4, 25, 8);
            Strip(rows, 14, 23, 10);
            Strip(rows, 22, 21, 9);
            Strip(rows, 12, 19, 9);
            // Mid-east vestry link (29,17) -> floor at y=18
            Strip(rows, 23, 18, 9, '#');
            Strip(rows, 6, 16, 9);
            Strip(rows, 16, 14, 9);
            Strip(rows, 23, 12, 8);
            Strip(rows, 13, 10, 9);
            Strip(rows, 6, 8, 8);
            // Top apex white-spire archway (17,5) -> floor at y=6
            Strip(rows, 13, 6, 9, '#');

            var m = Finalize(OldCity.SpireShaft, "钟楼尖塔", "The Belfry Spire", new GridPos(4, 33), rows, 55f);
            m.Enemies.Add(new EnemyDef { Id = "sp-turret1", Kind = EnemyKind.Turret, Tx = 24, Ty = 28, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "sp-drone1", Kind = EnemyKind.Turret, Tx = 18, Ty = 13, Facing = -1, PatrolRange = 2 });
            m.Checkpoints.Add(new CheckpointDef { Id = "sp-cp1", Tx = 26, Ty = 17 });
            m.Hints.Add(new HintDef { Tx = 6, Ty = 32, Text = "钟楼尖塔 · 中层东通圣堂前厅，登顶直入「时序白宫」" });
            return m;
        }

        // 3. Parkour 1: 钟摆深渊 (64x18) — Echo Bounce + Dash precision chasm
        // Links: (4,15) <-> broken-belfry (13,3), (59,15) <-> pendulums (24,4)
        private static LevelData BuildPendulumChasm()
        {
            const int w = 64, h = 18;
            var rows = BlankGrid(w, h);
            // Spike-lined chasm floor between safe zones
            Strip(rows, 8, 15, 11, '^');
            Strip(rows, 24, 15, 15, '^');
            Strip(rows, 44, 15, 11, '^');

            // Safe entry (1..7, y=15), Checkpoint 1 (19..23), Checkpoint 2 (39..43), Victory Shrine (55..62)
            // Section 1: rhythmic narrow one-way ledges
            Strip(rows, 9, 13, 3);
            Strip(rows, 14, 11, 3);
            // Section 2: wide abyss requiring Echo-Bounce or high dash
            Strip(rows, 25, 13, 3);
            Strip(rows, 30, 10, 3);
            Strip(rows, 35, 12, 3);
            // Section 3: high pendulum rafters with overhead spike tooth
            Strip(rows, 45, 13, 3);
            Strip(rows, 49, 10, 2);
            Strip(rows, 52, 12, 3);
            Strip(rows, 48, 7, 4, '#');

            var m = Finalize(OldCity.PendulumChasm, "跳跳乐 · 钟摆深渊", "Pendulum Chasm", new GridPos(4, 15), rows, 42f);
            m.Checkpoints.Add(new CheckpointDef { Id = "pc-cp1", Tx = 21, Ty = 15 });
            m.Checkpoints.Add(new CheckpointDef { Id = "pc-cp2", Tx = 41, Ty = 15 });
            m.Crystals.Add(new CrystalDef { Id = "pc-c1", Tx = 31, Ty = 8 });
            m.Hints.Add(new HintDef { Tx = 4, Ty = 14, Text = "钟摆深渊 · 善用冲刺与残影垫脚跳，终点直通双摆天井" });
            m.Hints.Add(new HintDef { Tx = 58, Ty = 14, Text = "深渊征服 · 东门直通双摆天井高台" });
            return m;
        }

        // 4. Parkour 2: 熔渣尖刺廊 (66x18) — Freeze-timed turrets & tight spike corridor
        // Links: (4,15) <-> furnace-well (28,5), (61,15) <-> knight (8,9)
        private static LevelData BuildSlagGauntlet()
        {
            const int w = 66, h = 18;
            var rows = BlankGrid(w, h);
            Strip(rows, 8, 15, 12, '^');
            Strip(rows, 25, 15, 16, '^');
            Strip(rows, 46, 15, 11, '^');

            // Section 1: low slag islands under stone beam
            Strip(rows, 10, 13, 3);
            Strip(rows, 15, 12, 3);
            Strip(rows, 13, 9, 5, '#');
            // Section 2: turret-guarded midair stepping stones (use Freeze F or Parry J)
            Strip(rows, 26, 13, 3);
            Strip(rows, 31, 11, 3);
            Strip(rows, 36, 13, 3);
            Strip(rows, 39, 9, 3, '#');
            // Section 3: high drop-through + dash gauntlet
            Strip(rows, 47, 12, 3);
            Strip(rows, 51, 9, 3);
            Strip(rows, 54, 13, 3);

            var m = Finalize(OldCity.SlagGauntlet, "跳跳乐 · 熔渣尖刺廊", "Slag Spire Gauntlet", new GridPos(4, 15), rows, 48f);
            m.Enemies.Add(new EnemyDef { Id = "sg-t1", Kind = EnemyKind.Turret, Tx = 40, Ty = 8, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "sg-t2", Kind = EnemyKind.Turret, Tx = 46, Ty = 11, Facing = -1 });
            m.Checkpoints.Add(new CheckpointDef { Id = "sg-cp1", Tx = 22, Ty = 15 });
            m.Checkpoints.Add(new CheckpointDef { Id = "sg-cp2", Tx = 43, Ty = 15 });
            m.Crystals.Add(new CrystalDef { Id = "sg-c1", Tx = 32, Ty = 9 });
            m.Hints.Add(new HintDef { Tx = 4, Ty = 14, Text = "熔渣尖刺廊 · 按 F 时停冻结弹幕节奏，终点直达摆锤骑士高台" });
            m.Hints.Add(new HintDef { Tx = 60, Ty = 14, Text = "熔渣征服 · 东门直通十二灯大钟厅观察檐" });
            return m;
        }

        // 5. Parkour 3: 时序白宫 (72x22) — Ultimate Hollow Knight White Palace homage!
        // Links: (4,19) <-> spire-shaft (17,5), Summit return (66,5) <-> spire-shaft (17,5)
        private static LevelData BuildWhiteSpire()
        {
            const int w = 72, h = 22;
            var rows = BlankGrid(w, h);
            // Entire lower floor beyond entry is a white-palace spike abyss
            Strip(rows, 8, 19, 62, '^');

            // Section 1: Ascending white-marble pillars (x=9..19) -> Checkpoint 1 at (18,15)
            Strip(rows, 9, 17, 3);
            Strip(rows, 13, 15, 2);
            Strip(rows, 16, 16, 5, '#'); // Checkpoint 1 solid landing (y=15 standing)

            // Section 2: Wall-jump chimney + narrow spike-vault beams -> Checkpoint 2 at (35,11)
            for (int y = 11; y <= 15; y++) Strip(rows, 23, y, 1, '#');
            Strip(rows, 25, 13, 2);
            Strip(rows, 29, 11, 2);
            Strip(rows, 33, 12, 5, '#'); // Checkpoint 2 solid landing (y=11 standing)

            // Section 3: Echo-Bounce + Parry skyway -> Checkpoint 3 at (52,7)
            Strip(rows, 40, 10, 2);
            Strip(rows, 44, 8, 2);
            Strip(rows, 48, 10, 2);
            Strip(rows, 50, 8, 5, '#'); // Checkpoint 3 solid landing (y=7 standing)

            // Section 4: Final White Palace dash-climb to Summit Monument (x=61..69, y=6 floor -> y=5 standing)
            Strip(rows, 56, 7, 2);
            Strip(rows, 59, 6, 10, '#'); // Summit platform (x=59..68, standing y=5)

            var m = Finalize(OldCity.WhiteSpire, "终极跳跳乐 · 时序白宫", "Chrono White Spire", new GridPos(4, 19), rows, 68f);
            m.Enemies.Add(new EnemyDef { Id = "ws-t1", Kind = EnemyKind.Turret, Tx = 44, Ty = 7, Facing = -1 });
            m.Checkpoints.Add(new CheckpointDef { Id = "ws-cp1", Tx = 18, Ty = 15 });
            m.Checkpoints.Add(new CheckpointDef { Id = "ws-cp2", Tx = 35, Ty = 11 });
            m.Checkpoints.Add(new CheckpointDef { Id = "ws-cp3", Tx = 52, Ty = 7 });
            m.Crystals.Add(new CrystalDef { Id = "ws-c1", Tx = 29, Ty = 9 });
            m.Crystals.Add(new CrystalDef { Id = "ws-c2", Tx = 56, Ty = 5 });
            m.Hints.Add(new HintDef { Tx = 4, Ty = 18, Text = "时序白宫 · 终极精密跳台试炼（残影踩头 + 蹬墙 + 冲刺），每段设有检查点" });
            m.Hints.Add(new HintDef { Tx = 64, Ty = 4, Text = "时序白宫征服者 · 荣耀刻入钟城星穹" });
            return m;
        }
    }
}
