namespace ChronoEcho.Core
{
    internal static class Room_stage_2
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("stage-2", "双重因果", new GridPos(3, 14),
                "############################################################",
                "#..........................................................#",
                "#..........................................................#",
                "#..........................................................#",
                "#...............#.....................................#....#",
                "#...............#.....................................#....#",
                "#...............#................=============........#....#",
                "#...............#.....................................#....#",
                "#...............#.....................................#....#",
                "#...............#.........===.........................#....#",
                "#...............#..................................===#....#",
                "#..........................................................#",
                "#.............................====.....====................#",
                "#..........................................................#",
                "#..........................^^.........^^.................G.#",
                "############################################################",
                "############################################################",
                "############################################################");
            m.Subtitle = "Dual Causality";
            m.ParTimeSec = 34f;
            m.Plates.Add(new PlateDef { Id = "s2-p1", Tx = 9, Ty = 14, WidthTiles = 2 });
            m.Plates.Add(new PlateDef { Id = "s2-p2", Tx = 48, Ty = 14, WidthTiles = 2 });
            m.Gates.Add(new GateDef { Id = "s2-g1", Tx = 16, Ty = 11, HeightTiles = 4, PlateId = "s2-p1", Inverted = false });
            m.Gates.Add(new GateDef { Id = "s2-g2", Tx = 54, Ty = 11, HeightTiles = 4, PlateId = "s2-p2", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "s2-c1", Tx = 24, Ty = 11 });
            m.Crystals.Add(new CrystalDef { Id = "s2-c2", Tx = 31, Ty = 7 });
            m.Checkpoints.Add(new CheckpointDef { Id = "s2-cp1", Tx = 20, Ty = 14 });
            m.Enemies.Add(new EnemyDef { Id = "s2-t1", Kind = EnemyKind.Turret, Tx = 32, Ty = 14, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s2-t2", Kind = EnemyKind.Turret, Tx = 41, Ty = 14, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s2-t3", Kind = EnemyKind.Turret, Tx = 51, Ty = 9, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 3, Ty = 12, Text = "E 录制残影踩住机关，冲刺穿过闸门" });
            m.Hints.Add(new HintDef { Tx = 22, Ty = 8, Text = "上方捷径：冲刺夺晶" });
            m.Hints.Add(new HintDef { Tx = 46, Ty = 11, Text = "弹反掩护 · 残影开门" });
            return m;
        }
    }
}
