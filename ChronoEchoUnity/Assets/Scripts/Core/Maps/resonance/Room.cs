namespace ChronoEcho.Core
{
    internal static class Room_resonance
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("resonance", "回钟礼仪", new GridPos(3, 11),
                //012345678901234567890123456789012345678901234567890123
                "######################################################", // 00
                "#....................................................#", // 01
                "#....................................................#", // 02
                "#....................................................#", // 03
                "#....................................................#", // 04
                "#....................................................#", // 05
                "#.......................========........=======......#", // 06 中央高桥(24..31), 右高台上冠(40..46)
                "#....................................................#", // 07
                "#.................=====...........======.............#", // 08 西闪避台(18..22), 右高台下翼(34..39)
                "#.......=======............=======.............===...#", // 09 左低台(8..14), 中央换层台(27..33), 东回返阶(47..49)
                "#....................................................#", // 10
                "#..............#..................................G..#", // 11 低石讲台(15,11)观察掩体, 出口(50,11)
                "######################################################", // 12
                "######################################################"); // 13
            m.Subtitle = "Echo Bell Liturgy";
            m.ParTimeSec = 75f;
            m.Crystals.Add(new CrystalDef { Id = "cell17", Tx = 17, Ty = 7 });
            m.Crystals.Add(new CrystalDef { Id = "cell34", Tx = 34, Ty = 7 });
            m.Enemies.Add(new EnemyDef { Id = "bell", SingleShot = true, Kind = EnemyKind.Turret, Tx = 23, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "choir", Kind = EnemyKind.Shield, Tx = 37, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "cantor", SingleShot = true, Kind = EnemyKind.Turret, Tx = 44, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 5, Ty = 11, Text = "石台后先读钟拍 · 踏左低台迎击首弹" });
            m.Hints.Add(new HintDef { Tx = 17, Ty = 11, Text = "清场后钟环仍会出现 · 挥刀反射三次" });
            m.Hints.Add(new HintDef { Tx = 30, Ty = 8, Text = "换台错拍反弹 · 或下穿绕背破除盾卫" });
            m.Hints.Add(new HintDef { Tx = 46, Ty = 11, Text = "三响既成 · 东门直通东环圣堂" });
            return m;
        }
    }
}
