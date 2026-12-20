namespace ChronoEcho.Core
{
    internal static class Room_stage_3
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("stage-3", "破盾连斩", new GridPos(3, 14),
                "################################################################",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#.................................=====........................#",
                "#..........................................................====#",
                "#..............................................................#",
                "#.........................======.............................G.#",
                "#..................####............................#############",
                "#.............................................==...#############",
                "#..................................................#############",
                "###########################################........#############",
                "###########################################^^^^^^^^#############",
                "################################################################");
            m.Subtitle = "Aegis Breakers";
            m.ParTimeSec = 38f;
            m.Crystals.Add(new CrystalDef { Id = "s3-c1", Tx = 45, Ty = 11 });
            m.Crystals.Add(new CrystalDef { Id = "s3-c2", Tx = 48, Ty = 10 });
            m.Checkpoints.Add(new CheckpointDef { Id = "s3-cp1", Tx = 39, Ty = 14 });
            m.Enemies.Add(new EnemyDef { Id = "s3-e1", Kind = EnemyKind.Shield, Tx = 14, Ty = 14, PatrolRange = 3, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s3-t1", Kind = EnemyKind.Turret, Tx = 20, Ty = 11, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s3-e2", Kind = EnemyKind.Stalker, Tx = 30, Ty = 14, PatrolRange = 4, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s3-t2", Kind = EnemyKind.Turret, Tx = 35, Ty = 7, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s3-e3", Kind = EnemyKind.Shield, Tx = 55, Ty = 11, PatrolRange = 2, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "s3-t3", Kind = EnemyKind.Turret, Tx = 59, Ty = 8, Facing = -1 });
            m.Enemies.Add(new EnemyDef { Id = "dojo-hammer", Kind = EnemyKind.Stalker, Tx = 25, Ty = 14, Facing = -1 });
            m.Hints.Add(new HintDef { Tx = 4, Ty = 12, Text = "残影夹击破盾 或 弹反子弹破盾" });
            m.Hints.Add(new HintDef { Tx = 26, Ty = 10, Text = "潜行刃 + 炮塔协同" });
            m.Hints.Add(new HintDef { Tx = 42, Ty = 12, Text = "连晶冲刺越过深渊" });
            return m;
        }
    }
}
