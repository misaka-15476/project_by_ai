namespace ChronoEcho.Core
{
    internal static class Room_forge
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("forge", "中继熔炉", new GridPos(3, 11),
                "############################",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#.......................G..#",
                "############################",
                "############################");
            m.Subtitle = "Custom Stage";
            m.ParTimeSec = 30f;
            m.Enemies.Add(new EnemyDef { Id = "relay", Kind = EnemyKind.Turret, Tx = 18, Ty = 11, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "forge-guard", Kind = EnemyKind.Stalker, Tx = 13, Ty = 11, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 6, Ty = 11, Text = "蓄满按 F 冻结敌人 · 击破中继灯解除强化" });
            m.Hints.Add(new HintDef { Tx = 19, Ty = 11, Text = "消灭两名守卫后出口开放" });
            return m;
        }
    }
}
