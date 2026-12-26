using System;

namespace ChronoEcho.Core
{
    /// <summary>
    /// v2.1.0 Deep Chrono-Puzzle Chambers:
    /// 1. chrono-vault-1 (双音时律室): AND dual plates + Timed Lever (F freeze pause) + XOR airlock
    /// 2. prism-chamber (折射棱镜厅): Parry-Target Prism Receiver behind slit + Lever composite gate
    /// 3. chime-sanctum (三钟圣律密室): 3-tier sequential Resonance Bell lock (I -> II -> III)
    /// </summary>
    public static class PuzzleRooms
    {
        public static LevelData Build(string id)
        {
            switch (id)
            {
                case OldCity.ChronoVault: return BuildChronoVault();
                case OldCity.PrismChamber: return BuildPrismChamber();
                case OldCity.ChimeSanctum: return BuildChimeSanctum();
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

        // 1. 解密殿堂 · 双音时律室 (46x18)
        // Portals: (4,15) <-> broken-belfry (19,17), (41,15) <-> old-reservoir (4,17)
        private static LevelData BuildChronoVault()
        {
            const int w = 46, h = 18;
            var rows = BlankGrid(w, h);
            // Section 1 platforms for AND dual-plate (p1 bottom, p2 upper balcony)
            Strip(rows, 10, 13, 4);
            Strip(rows, 13, 11, 5);
            // Section 2 upper bypass over trap plate p3
            Strip(rows, 24, 12, 4);
            // Section 3 upper lever balcony for XOR gate
            Strip(rows, 31, 11, 5);

            var m = Finalize(OldCity.ChronoVault, "解密殿堂 · 双音时律室", "Vault of Dual Logic", new GridPos(4, 15), rows, 58f);

            // Stage 1: AND gate ("p1&p2") — Echo holds p1, player stands on p2 (or vice versa)
            m.Plates.Add(new PlateDef { Id = "p1", Tx = 8, Ty = 15, WidthTiles = 2 });
            m.Plates.Add(new PlateDef { Id = "p2", Tx = 14, Ty = 10, WidthTiles = 2 });
            m.Gates.Add(new GateDef { Id = "cv-and", Tx = 19, Ty = 1, HeightTiles = 15, PlateId = "p1&p2" });

            // Stage 2: Timed lever t1 (420 ticks = 3.5s, paused by F TimeFreeze!) AND NOT trap plate p3
            m.PuzzleNodes.Add(new PuzzleNodeDef { Id = "t1", Kind = PuzzleNodeKind.LeverTimed, Tx = 22, Ty = 15, DurationTicks = 420 });
            m.Plates.Add(new PlateDef { Id = "p3", Tx = 25, Ty = 15, WidthTiles = 3 });
            m.Gates.Add(new GateDef { Id = "cv-timed", Tx = 29, Ty = 1, HeightTiles = 15, PlateId = "t1&!p3" });

            // Stage 3: XOR airlock ("p4^lv1") — toggle lever or plate exclusively to open final seal
            m.Plates.Add(new PlateDef { Id = "p4", Tx = 32, Ty = 15, WidthTiles = 2 });
            m.PuzzleNodes.Add(new PuzzleNodeDef { Id = "lv1", Kind = PuzzleNodeKind.LeverToggle, Tx = 33, Ty = 10 });
            m.Gates.Add(new GateDef { Id = "cv-xor", Tx = 37, Ty = 1, HeightTiles = 15, PlateId = "p4^lv1" });

            m.Checkpoints.Add(new CheckpointDef { Id = "cv-cp1", Tx = 21, Ty = 15 });
            m.Hints.Add(new HintDef { Tx = 6, Ty = 14, Text = "串联与门 · 残影守底板，本体踏高板同时点亮" });
            m.Hints.Add(new HintDef { Tx = 22, Ty = 14, Text = "发条拉杆 · 挥刀激活后按 F 时停冻结倒计时，跳台避开陷阱板" });
            m.Hints.Add(new HintDef { Tx = 32, Ty = 14, Text = "互斥异或门 · 仅激活拉杆或压板其一即可开启封印" });
            return m;
        }

        // 2. 解密殿堂 · 折射棱镜厅 (48x18)
        // Portals: (4,15) <-> furnace-well (5,22), (43,15) <-> forge (12,13)
        private static LevelData BuildPrismChamber()
        {
            const int w = 48, h = 18;
            var rows = BlankGrid(w, h);
            // Turret pedestal on left-mid, dividing wall at x=21 with an optical slit at y=10..11!
            Strip(rows, 8, 12, 4, '#');
            for (int y = 1; y <= 9; y++) Strip(rows, 21, y, 1, '#');
            // Stepped platform at row 12 so player stands at row 11, dead-level with turret (9,11), slit (y=10..11), and prism (25,11)!
            Strip(rows, 14, 12, 5);
            // Prism chamber interior balcony for toggle lever lv2
            Strip(rows, 28, 13, 4);
            Strip(rows, 30, 10, 5);

            var m = Finalize(OldCity.PrismChamber, "解密殿堂 · 折射棱镜厅", "Hall of Parried Light", new GridPos(4, 15), rows, 60f);

            // Turret fires horizontally at y=11 right toward the player standing at x=16..18
            m.Enemies.Add(new EnemyDef { Id = "pc-turret", Kind = EnemyKind.Turret, Tx = 9, Ty = 11, Facing = 1 });

            // Prism receiver behind slit at x=25, y=11 (permanently latches once hit by parried bolt!)
            m.PuzzleNodes.Add(new PuzzleNodeDef { Id = "pr1", Kind = PuzzleNodeKind.PrismTarget, Tx = 25, Ty = 11, DurationTicks = 0 });
            m.Gates.Add(new GateDef { Id = "pc-g1", Tx = 21, Ty = 12, HeightTiles = 4, PlateId = "pr1" });

            // Second composite seal: requires pr1 AND upper toggle lever lv2
            m.PuzzleNodes.Add(new PuzzleNodeDef { Id = "lv2", Kind = PuzzleNodeKind.LeverToggle, Tx = 32, Ty = 9 });
            m.Gates.Add(new GateDef { Id = "pc-g2", Tx = 38, Ty = 1, HeightTiles = 15, PlateId = "pr1&lv2" });

            m.Checkpoints.Add(new CheckpointDef { Id = "pc-cp", Tx = 24, Ty = 15 });
            m.Hints.Add(new HintDef { Tx = 14, Ty = 12, Text = "隔栅弹反 · 迎炮按 J 弹反光弹穿缝击中墙后光棱靶" });
            m.Hints.Add(new HintDef { Tx = 30, Ty = 14, Text = "双路合闸 · 激活上层齿轮开关与光棱靶共同开启出口" });
            return m;
        }

        // 3. 解密殿堂 · 三钟圣律密室 (52x22)
        // Portals: (4,19) <-> spire-shaft (5,24), (47,19) <-> mirror (16,9)
        private static LevelData BuildChimeSanctum()
        {
            const int w = 52, h = 22;
            var rows = BlankGrid(w, h);
            // Multi-tier resonance belfry platforms linking Bell I (bottom), Bell II (mid-left), Bell III (top-right)
            Strip(rows, 8, 17, 6);
            Strip(rows, 16, 15, 7);
            Strip(rows, 10, 13, 8);   // Mid-left platform for Bell II (13, 12)
            Strip(rows, 21, 11, 7);
            Strip(rows, 28, 9, 8);    // Upper-right platform for Bell III (32, 8)
            Strip(rows, 19, 17, 6);
            Strip(rows, 27, 19, 1, '.');

            var m = Finalize(OldCity.ChimeSanctum, "解密殿堂 · 三钟圣律密室", "Sanctum of Three Chimes", new GridPos(4, 19), rows, 65f);

            // Three sequential Resonance Bells (strictly I -> II -> III within 4.5s window, paused by F TimeFreeze!)
            m.PuzzleNodes.Add(new PuzzleNodeDef { Id = "ch1", Kind = PuzzleNodeKind.ChimeBell, Tx = 31, Ty = 19, Order = 1 });
            m.PuzzleNodes.Add(new PuzzleNodeDef { Id = "ch2", Kind = PuzzleNodeKind.ChimeBell, Tx = 13, Ty = 12, Order = 2 });
            m.PuzzleNodes.Add(new PuzzleNodeDef { Id = "ch3", Kind = PuzzleNodeKind.ChimeBell, Tx = 32, Ty = 8, Order = 3 });

            // Final chime seal gate ("chime:all")
            m.Gates.Add(new GateDef { Id = "cs-seal", Tx = 42, Ty = 1, HeightTiles = 19, PlateId = "chime:all" });

            m.Crystals.Add(new CrystalDef { Id = "cs-c1", Tx = 24, Ty = 14 });
            m.Crystals.Add(new CrystalDef { Id = "cs-c2", Tx = 25, Ty = 9 });
            m.Checkpoints.Add(new CheckpointDef { Id = "cs-cp1", Tx = 7, Ty = 19 });
            m.Hints.Add(new HintDef { Tx = 6, Ty = 18, Text = "三音钟序锁 · 必须严格按 I(底) → II(中左) → III(顶右) 顺序敲响" });
            m.Hints.Add(new HintDef { Tx = 13, Ty = 11, Text = "提示：可用 E 录制残影敲响 I 号钟，本体上台连敲 II → III，或按 F 时停延窗" });
            return m;
        }
    }
}
