namespace ChronoEcho.Core
{
    internal static class Room_stage_2
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("stage-2", "双重因果", new GridPos(3, 14),
                //012345678901234567890123456789012345678901234567890123456789
                "############################################################", // 0
                "#...............#.....................................#....#", // 1
                "#...............#.....................................#....#", // 2
                "#...............#.....................................#....#", // 3
                "#...............#.....................................#....#", // 4
                "#...............#.....................................#....#", // 5
                "#...............#.....................................#....#", // 6
                "#...............#...........#########.................#....#", // 7
                "#...............#...........................====......#....#", // 8
                "#...===.........#.......===............====...........#....#", // 9
                "#...............#..................................####....#", // 10
                "#........====........====..................................#", // 11
                "#..........................................................#", // 12
                "#...===...........===...#..........#.......................#", // 13
                "#.......................#..^^......#..^^.................G.#", // 14
                "############################################################", // 15
                "############################################################", // 16
                "############################################################"); // 17
            m.Subtitle = "Dual Causality";
            m.ParTimeSec = 34f;
            m.Plates.Add(new PlateDef { Id = "s2-p1", Tx = 9, Ty = 14, WidthTiles = 2 });
            m.Plates.Add(new PlateDef { Id = "s2-p2", Tx = 48, Ty = 14, WidthTiles = 2 });
            m.Gates.Add(new GateDef { Id = "s2-g1", Tx = 16, Ty = 11, HeightTiles = 4, PlateId = "s2-p1", Inverted = false });
            m.Gates.Add(new GateDef { Id = "s2-g2", Tx = 54, Ty = 11, HeightTiles = 4, PlateId = "s2-p2", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "s2-c1", Tx = 25, Ty = 10 });
            m.Crystals.Add(new CrystalDef { Id = "s2-c2", Tx = 40, Ty = 5 });
            m.Checkpoints.Add(new CheckpointDef { Id = "s2-cp1", Tx = 20, Ty = 14 });
            m.Enemies.Add(new EnemyDef { Id = "s2-t1", SingleShot = true, Kind = EnemyKind.Turret, Tx = 32, Ty = 14, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s2-t2", SingleShot = true, Kind = EnemyKind.Turret, Tx = 41, Ty = 14, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s2-t3", SingleShot = true, Kind = EnemyKind.Turret, Tx = 51, Ty = 9, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 3, Ty = 12, Text = "内环观察：E 在左板留影，冲刺穿过闸门" });
            m.Hints.Add(new HintDef { Tx = 4, Ty = 8, Text = "门楣封顶 · 需靠残影保持压板开启" });
            m.Hints.Add(new HintDef { Tx = 20, Ty = 12, Text = "安全检查点 · 上中央交桥观察双环" });
            m.Hints.Add(new HintDef { Tx = 29, Ty = 5, Text = "观察台：双炮错相，左看回环，右望双锁闸" });
            m.Hints.Add(new HintDef { Tx = 38, Ty = 5, Text = "速解线：冲刺夺晶，越过顶炮直落右板" });
            m.Hints.Add(new HintDef { Tx = 47, Ty = 12, Text = "炮座挡垂射 · 留影开闸，V 清空重录" });
            m.Hints.Add(new HintDef { Tx = 55, Ty = 12, Text = "双锁纹样出口 · 前往 sync 双生锁室" });
            return m;
        }
    }
}
