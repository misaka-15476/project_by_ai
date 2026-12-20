namespace ChronoEcho.Core
{
    internal static class Room_red_shift
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("red-shift", "余烬围场", new GridPos(3, 11),
                "##############################################",
                "#............................................#",
                "#............................................#",
                "#............................................#",
                "#............................................#",
                "#............................................#",
                "#............................................#",
                "#............................................#",
                "#....................=======.................#",
                "#........======.................=====........#",
                "#............................................#",
                "#.........................................G..#",
                "##############################################",
                "##############################################");
            m.Subtitle = "Custom Stage";
            m.ParTimeSec = 65f;
            m.Crystals.Add(new CrystalDef { Id = "cell12", Tx = 12, Ty = 8 });
            m.Crystals.Add(new CrystalDef { Id = "cell35", Tx = 35, Ty = 8 });
            m.Enemies.Add(new EnemyDef { Id = "forge-guard", Kind = EnemyKind.Stalker, Tx = 13, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "relay", Kind = EnemyKind.Turret, Tx = 25, Ty = 7, PatrolRange = 1, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "dojo-hammer", Kind = EnemyKind.Stalker, Tx = 34, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 5, Ty = 11, Text = "击败全部守卫，先拆掉中继灯" });
            return m;
        }
    }
}
