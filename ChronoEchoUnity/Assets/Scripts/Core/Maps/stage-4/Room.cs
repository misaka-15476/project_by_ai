namespace ChronoEcho.Core
{
    internal static class Room_stage_4
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("stage-4", "东环圣堂 · 东环执鸣", new GridPos(4, 13),
                "########################################",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#......................................#",
                "#.........=======......=======.........#",
                "#......................................#",
                "#......................................#",
                "#.....======................======.....#",
                "#......................................#",
                "#...................................G..#",
                "########################################",
                "########################################");
            m.Subtitle = "ARCHON-0";
            m.ParTimeSec = 45f;
            m.Crystals.Add(new CrystalDef { Id = "s4-c1", Tx = 13, Ty = 9 });
            m.Crystals.Add(new CrystalDef { Id = "s4-c2", Tx = 26, Ty = 9 });
            m.Crystals.Add(new CrystalDef { Id = "s4-c3", Tx = 20, Ty = 5 });
            m.Checkpoints.Add(new CheckpointDef { Id = "s4-cp1", Tx = 4, Ty = 13 });
            m.Hints.Add(new HintDef { Tx = 4, Ty = 10, Text = "东环圣堂 · 观察首领枪势与预警线" });
            m.Hints.Add(new HintDef { Tx = 8, Ty = 9, Text = "一阶段引枪换侧 · 弹反光弹使其失衡" });
            m.Hints.Add(new HintDef { Tx = 13, Ty = 6, Text = "上翼越轴换边 · ↓+跳 下穿绕背" });
            m.Hints.Add(new HintDef { Tx = 26, Ty = 6, Text = "二阶段读盾协同 · 残影夹击或背击破盾" });
            m.Hints.Add(new HintDef { Tx = 20, Ty = 10, Text = "战后于中轴校准主轴 · Enter 或挥刀" });
            m.Hints.Add(new HintDef { Tx = 35, Ty = 10, Text = "战后井口 · 气动筒来信在右侧" });
            m.Boss = new BossDef { Id = "archon-0", Tx = 22, Ty = 13, ArenaLeftTx = 2, ArenaRightTx = 37 };
            return m;
        }
    }
}
