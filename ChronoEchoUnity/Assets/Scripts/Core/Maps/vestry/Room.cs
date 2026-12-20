namespace ChronoEcho.Core
{
    internal static class Room_vestry
    {
        internal static GridPos Copper => new GridPos(26, 5);
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("vestry", "钟鸣前厅", new GridPos(3, 11),
                "########################################################################################",
                "#.....................................................................................##",
                "#.....................................................................................##",
                "#.....................................................................................##",
                "#.....................############....................................................##",
                "#................................#....................................................##",
                "#................................#....................................................##",
                "#.................================..........................============....========..##",
                "#.....................................................................................##",
                "#...........===========...............................=========.......=====...........##",
                "#.....................................................................................##",
                "#..........^^^..................^^^........................^^^......................G.##",
                "############======================######################################################",
                "############......................######################################################",
                "############====..==========..====######################################################",
                "############......................######################################################",
                "########################################################################################",
                "########################################################################################");
            m.Subtitle = "Custom Stage";
            m.ParTimeSec = 65f;
            m.Plates.Add(new PlateDef { Id = "valve0", Tx = 40, Ty = 11, WidthTiles = 3 });
            m.Gates.Add(new GateDef { Id = "seal0", Tx = 51, Ty = 1, HeightTiles = 11, PlateId = "valve0", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "lift12", Tx = 20, Ty = 6 });
            m.Crystals.Add(new CrystalDef { Id = "lift54", Tx = 62, Ty = 6 });
            m.Crystals.Add(new CrystalDef { Id = "lift70", Tx = 78, Ty = 6 });
            m.Checkpoints.Add(new CheckpointDef { Id = "rest44", Tx = 44, Ty = 11 });
            m.Checkpoints.Add(new CheckpointDef { Id = "rest72", Tx = 72, Ty = 11 });
            m.Enemies.Add(new EnemyDef { Id = "watch", Kind = EnemyKind.Turret, Tx = 69, Ty = 6, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "forge-guard", Kind = EnemyKind.Stalker, Tx = 75, Ty = 11, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "relay", Kind = EnemyKind.Turret, Tx = 79, Ty = 9, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "bell", Kind = EnemyKind.Turret, Tx = 67, Ty = 11, PatrolRange = 2, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 17, Ty = 10, Text = "钟廊上层有一页散落的纸 · 斩开封板" });
            m.Hints.Add(new HintDef { Tx = 37, Ty = 10, Text = "在铜板上录制残影再通过闸门" });
            m.Hints.Add(new HintDef { Tx = 64, Ty = 10, Text = "中继灯保护突袭者 · 绕后拆灯或用蓄力破防" });
            m.Hints.Add(new HintDef { Tx = 64, Ty = 10, Text = "对准来弹挥刀 · 反射钟环" });
            m.Hints.Add(new HintDef { Tx = 12, Ty = 10, Text = "↓ + 跳 下穿检修层 · 两端可逐层返回" });
            m.Hints.Add(new HintDef { Tx = 80, Ty = 10, Text = "四区回流已接通 · 穿过铜门进入圣堂" });
            return m;
        }
    }
}
