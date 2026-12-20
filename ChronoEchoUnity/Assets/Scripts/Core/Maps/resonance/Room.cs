namespace ChronoEcho.Core
{
    internal static class Room_resonance
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("resonance", "回钟礼仪", new GridPos(3, 11),
                "######################################################",
                "#....................................................#",
                "#....................................................#",
                "#....................................................#",
                "#....................................................#",
                "#....................................................#",
                "#....................................................#",
                "#....................................................#",
                "#....................................................#",
                "#...........=======..........========................#",
                "#....................................................#",
                "#.................................................G..#",
                "######################################################",
                "######################################################");
            m.Subtitle = "Custom Stage";
            m.ParTimeSec = 75f;
            m.Crystals.Add(new CrystalDef { Id = "cell17", Tx = 17, Ty = 8 });
            m.Crystals.Add(new CrystalDef { Id = "cell34", Tx = 34, Ty = 8 });
            m.Enemies.Add(new EnemyDef { Id = "bell", Kind = EnemyKind.Turret, Tx = 23, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "choir", Kind = EnemyKind.Shield, Tx = 37, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "cantor", Kind = EnemyKind.Turret, Tx = 44, Ty = 11, PatrolRange = 1, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 5, Ty = 11, Text = "完成三次弹反，击败圣堂守卫" });
            m.Hints.Add(new HintDef { Tx = 17, Ty = 11, Text = "清场后钟环仍会出现 · 挥刀反射三次" });
            return m;
        }
    }
}
