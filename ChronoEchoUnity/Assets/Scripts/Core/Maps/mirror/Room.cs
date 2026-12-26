namespace ChronoEcho.Core
{
    internal static class Room_mirror
    {
        internal static GridPos Copper => new GridPos(74, 5);
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("mirror", "镜背密道", new GridPos(3, 11),
                "##################################################################################################",
                "#...............................................................................................##",
                "#...............................................................................................##",
                "#...............................................................................................##",
                "#.....................................................................############..............##",
                "#................................................................................#..............##",
                "#......................=====.....................................................#..............##",
                "#......................========...............................============########....=========.##",
                "#..................=====.........=====....................................=====.................##",
                "#................=====..................................=====....======.........................##",
                "#..............=====...........................................................=====............##",
                "#......................^^^.........................##....^^^..................................G.##",
                "###############==================################################==================###=....==#####",
                "###############..................################################..................###.......#####",
                "###############====..........====################################====..........====###=======#####",
                "###############..................################################..................###.......#####",
                "##################################################################################################",
                "##################################################################################################");
            m.Subtitle = "Back-Mirror Corridor";
            m.ParTimeSec = 65f;
            m.Plates.Add(new PlateDef { Id = "valve0", Tx = 40, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "valve1", Tx = 45, Ty = 11, WidthTiles = 3 });
            m.Gates.Add(new GateDef { Id = "seal0", Tx = 51, Ty = 1, HeightTiles = 10, PlateId = "valve0", Inverted = false });
            m.Gates.Add(new GateDef { Id = "seal1", Tx = 52, Ty = 1, HeightTiles = 10, PlateId = "valve1", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "lift17", Tx = 25, Ty = 6 });
            m.Crystals.Add(new CrystalDef { Id = "lift56", Tx = 64, Ty = 6 });
            m.Crystals.Add(new CrystalDef { Id = "lift80", Tx = 88, Ty = 6 });
            m.Checkpoints.Add(new CheckpointDef { Id = "rest44", Tx = 44, Ty = 11 });
            m.Checkpoints.Add(new CheckpointDef { Id = "rest72", Tx = 72, Ty = 11 });
            m.Enemies.Add(new EnemyDef { Id = "dojo-drone", Kind = EnemyKind.Turret, Tx = 68, Ty = 8, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "watch", SingleShot = true, Kind = EnemyKind.Turret, Tx = 92, Ty = 6, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "forge-guard", Kind = EnemyKind.Stalker, Tx = 77, Ty = 11, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "relay", Kind = EnemyKind.Turret, Tx = 81, Ty = 9, PatrolRange = 2, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 15, Ty = 10, Text = "↓ + 跳 下穿镜背回路 · 两端可逐层返回" });
            m.Hints.Add(new HintDef { Tx = 34, Ty = 10, Text = "隔窗看双闸 · 两道残影各守一板过门" });
            m.Hints.Add(new HintDef { Tx = 54, Ty = 10, Text = "干扰机压制残影 · 可从东井下绕避开" });
            m.Hints.Add(new HintDef { Tx = 64, Ty = 6, Text = "镜背刻痕在高处闪光 · 从左侧斩开封板" });
            m.Hints.Add(new HintDef { Tx = 74, Ty = 10, Text = "中继灯护持守卫 · 从东井绕背先拆灯" });
            m.Hints.Add(new HintDef { Tx = 84, Ty = 10, Text = "镜面尽头 · 冲刺越过断桥入阶庭" });
            return m;
        }
    }
}
