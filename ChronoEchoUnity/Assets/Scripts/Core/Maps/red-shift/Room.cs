namespace ChronoEcho.Core
{
    internal static class Room_red_shift
    {
        internal static LevelData Build()
        {
            // 46x14 余烬围场：中央炉芯(x=19..29) / 左右外环(y=6,y=5) / 避震跳台(y=10)
            // 炉芯双翼折流墩 (19..20,9) 与 (28..29,9) 阻断 relay(25,7) 对两处地面守卫的直射，
            // 同时在 y=10..11 留出 64px(两格) 净空通道，支持换边断援与无冻结通关。
            var m = MapLibrary.Layout("red-shift", "余烬围场", new GridPos(3, 11),
                "##############################################",
                "#............................................#",
                "#............................................#",
                "#............................................#",
                "#............................................#",
                "#.................=========..................#",
                "#..====...=====...............=====...====...#",
                "#............................................#",
                "#..===.............===========..........===..#",
                "#..................##.......##...............#",
                "#...====..=====..==..==..==.....=====..====..#",
                "#.........................................G..#",
                "##############################################",
                "##############################################");
            m.Subtitle = "Ember Arena · 试炼围场";
            m.ParTimeSec = 65f;
            m.Crystals.Add(new CrystalDef { Id = "cell12", Tx = 12, Ty = 8 });
            m.Crystals.Add(new CrystalDef { Id = "cell35", Tx = 35, Ty = 8 });
            m.Enemies.Add(new EnemyDef { Id = "forge-guard", Kind = EnemyKind.Stalker, Tx = 13, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "relay", Kind = EnemyKind.Turret, Tx = 25, Ty = 7, PatrolRange = 1, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "dojo-hammer", Kind = EnemyKind.Stalker, Tx = 34, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 5, Ty = 11, Text = "先登左台观局：可绕顶拆中继灯，或借折流翼逐个击破" });
            m.Hints.Add(new HintDef { Tx = 32, Ty = 10, Text = "重锤震波贴地扩散，跳上避震台可越波绕背" });
            return m;
        }
    }
}
