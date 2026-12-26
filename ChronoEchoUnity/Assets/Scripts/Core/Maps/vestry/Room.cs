namespace ChronoEcho.Core
{
    internal static class Room_vestry
    {
        internal static GridPos Copper => new GridPos(26, 5);

        internal static LevelData Build()
        {
            // 88x18: 祷席凹槽 (R13..R16, x=12..33) / 中继回廊 (R09..R10) / 钟舌顶台 (R07)
            // Keep Gate(84,12) & 4 return pipes (79+i*2, 7) unobstructed for GameBootstrap.EastRing.
            var m = MapLibrary.Layout("vestry", "钟鸣前厅", new GridPos(3, 11),
                "########################################################################################",
                "#.....................................................................................##",
                "#.....................................................................................##",
                "#.....................................................................................##",
                "#.....................############....................................................##",
                "#................................#....................................................##",
                "#................................#....................................................##",
                "#.................========########...............................=========....========##",
                "#.....................................................................................##",
                "#..........========....................................========.......................##",
                "#..........................................................#.................=====....##",
                "#.................................^^...............#.......#..^^....................G.##",
                "############======================######################################################",
                "############......................######################################################",
                "############====..==========..====######################################################",
                "############......................######################################################",
                "########################################################################################",
                "########################################################################################");
            m.Subtitle = "Bell Ring Vestry";
            m.ParTimeSec = 65f;
            m.Plates.Add(new PlateDef { Id = "valve0", Tx = 40, Ty = 11, WidthTiles = 3 });
            // LevelValidator requires GateDef.HeightTiles in 1..10; solid sill at (51,11) closes the bottom.
            m.Gates.Add(new GateDef { Id = "seal0", Tx = 51, Ty = 1, HeightTiles = 10, PlateId = "valve0", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "lift12", Tx = 20, Ty = 6 });
            m.Crystals.Add(new CrystalDef { Id = "lift54", Tx = 62, Ty = 6 });
            m.Crystals.Add(new CrystalDef { Id = "lift70", Tx = 74, Ty = 6 });
            m.Checkpoints.Add(new CheckpointDef { Id = "rest44", Tx = 44, Ty = 11 });
            m.Checkpoints.Add(new CheckpointDef { Id = "rest72", Tx = 72, Ty = 11 });
            m.Enemies.Add(new EnemyDef { Id = "watch", SingleShot = true, Kind = EnemyKind.Turret, Tx = 69, Ty = 6, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "forge-guard", Kind = EnemyKind.Stalker, Tx = 75, Ty = 11, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "relay", Kind = EnemyKind.Turret, Tx = 79, Ty = 9, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "bell", SingleShot = true, Kind = EnemyKind.Turret, Tx = 67, Ty = 11, PatrolRange = 2, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 12, Ty = 10, Text = "↓ + 跳 下穿祷席凹槽 · 两端均可逐层返回" });
            m.Hints.Add(new HintDef { Tx = 19, Ty = 6, Text = "钟舌上层藏有末页封板 · 斩开铜板可绕行取纸" });
            m.Hints.Add(new HintDef { Tx = 38, Ty = 10, Text = "在铜板上录制残影(Q)再越过圣堂闸门" });
            m.Hints.Add(new HintDef { Tx = 55, Ty = 10, Text = "石碑后可无伤观察 · 辨认大号钟弹与普通炮弹" });
            m.Hints.Add(new HintDef { Tx = 65, Ty = 10, Text = "挥刀反射大号钟环 · 或借上层回廊绕开护卫拆灯" });
            m.Hints.Add(new HintDef { Tx = 78, Ty = 10, Text = "四区回流已接通 · 穿过铜门进入东环圣堂" });
            return m;
        }
    }
}
