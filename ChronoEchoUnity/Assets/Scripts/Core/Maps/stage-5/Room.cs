namespace ChronoEcho.Core
{
    internal static class Room_stage_5
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("stage-5", "时序回廊", new GridPos(6, 14),
                "################################################################################",
                "#..............................................................................#",
                "#..............................................................................#",
                "#..............................................................................#",
                "#..............................................................................#",
                "#..............................................................................#",
                "#..............................................................................#",
                "#..............................................................................#",
                "#..............................................................................#",
                "#..............................................................................#",
                "#...........................................................................G..#",
                "#....=======########################################...#########...#############",
                "#...........########################################^^^#########^^^#############",
                "#...........########################################^^^#########^^^#############",
                "#...........########################################^^^#########^^^#############",
                "################################################################################",
                "################################################################################",
                "################################################################################");
            m.Subtitle = "Chrono Gauntlet";
            m.ParTimeSec = 22f;
            m.Plates.Add(new PlateDef { Id = "echo", Tx = 15, Ty = 10, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "runner", Tx = 22, Ty = 10, WidthTiles = 7 });
            m.Gates.Add(new GateDef { Id = "lock-a", Tx = 26, Ty = 1, HeightTiles = 10, PlateId = "echo", Inverted = false });
            m.Gates.Add(new GateDef { Id = "lock-b", Tx = 27, Ty = 1, HeightTiles = 10, PlateId = "runner", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "relay", Tx = 54, Ty = 8 });
            m.Crystals.Add(new CrystalDef { Id = "finish", Tx = 66, Ty = 8 });
            m.Checkpoints.Add(new CheckpointDef { Id = "entry", Tx = 30, Ty = 10 });
            m.Checkpoints.Add(new CheckpointDef { Id = "sprint", Tx = 48, Ty = 10 });
            m.Enemies.Add(new EnemyDef { Id = "guard", Kind = EnemyKind.Shield, Tx = 39, Ty = 10, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "gun", Kind = EnemyKind.Turret, Tx = 45, Ty = 10, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "ambush", Kind = EnemyKind.Stalker, Tx = 59, Ty = 10, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "pursuit", Kind = EnemyKind.Stalker, Tx = 71, Ty = 10, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "dojo-drone", Kind = EnemyKind.Turret, Tx = 69, Ty = 8, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 6, Ty = 9, Text = "原地按两次 E · 跳起落在残影头顶" });
            m.Hints.Add(new HintDef { Tx = 19, Ty = 7, Text = "残影守左板 · 本体踩右板" });
            m.Hints.Add(new HintDef { Tx = 36, Ty = 7, Text = "迎弹按 J · 反射破盾" });
            m.Hints.Add(new HintDef { Tx = 60, Ty = 6, Text = "跳过尖刺 · 冲刺穿越潜影" });
            return m;
        }
    }
}
