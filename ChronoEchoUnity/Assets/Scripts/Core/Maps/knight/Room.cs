namespace ChronoEcho.Core
{
    internal static class Room_knight
    {
        internal static GridPos Copper => new GridPos(7, 7);
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("knight", "摆锤骑士", new GridPos(3, 11),
                "####################################",
                "#..................................#",
                "#..................................#",
                "#..................................#",
                "#..................................#",
                "#..................................#",
                "#..................................#",
                "#..................................#",
                "#..................................#",
                "#....=======.......................#",
                "#..................................#",
                "#...............................G..#",
                "####################################",
                "####################################");
            m.Subtitle = "Custom Stage";
            m.ParTimeSec = 55f;
            m.Enemies.Add(new EnemyDef { Id = "knight", Kind = EnemyKind.Stalker, Tx = 21, Ty = 11, PatrolRange = 2, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 7, Ty = 10, Text = "蓄力或绕背破甲 · 跳过震波 · 失衡时再重击" });
            return m;
        }
    }
}
