namespace ChronoEcho.Core
{
    internal static class Room_counterpoint
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("counterpoint", "三声部", new GridPos(3, 11),
                "################################################################",
                "#.................................###..........................#",
                "#..............................................................#",
                "#..............................................................#",
                "#.................============.................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#...........======..........===..................======........#",
                "#..............................................................#",
                "#.....=====........====..===.............======................#",
                "#..............................................................#",
                "#.........^^^...............................^^^##^^^........G..#",
                "################################################################",
                "################################################################");
            m.Subtitle = "Three-Voice Counterpoint";
            m.ParTimeSec = 40f;
            m.Plates.Add(new PlateDef { Id = "key20", Tx = 20, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "key25", Tx = 25, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "key30", Tx = 30, Ty = 11, WidthTiles = 6 });
            // LevelValidator caps HeightTiles at 10; solid lintel at R01(34..36) seals R00..R01 while gates span R02..R11 flush to R12 floor,
            // preserving full flat-floor key30(30..35) dash window before lock36 closes.
            m.Gates.Add(new GateDef { Id = "lock34", Tx = 34, Ty = 2, HeightTiles = 10, PlateId = "key20", Inverted = false });
            m.Gates.Add(new GateDef { Id = "lock35", Tx = 35, Ty = 2, HeightTiles = 10, PlateId = "key25", Inverted = false });
            m.Gates.Add(new GateDef { Id = "lock36", Tx = 36, Ty = 2, HeightTiles = 10, PlateId = "key30", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "cell24", Tx = 24, Ty = 3 });
            m.Crystals.Add(new CrystalDef { Id = "cell46", Tx = 46, Ty = 8 });
            m.Checkpoints.Add(new CheckpointDef { Id = "safe17", Tx = 17, Ty = 11 });
            m.Checkpoints.Add(new CheckpointDef { Id = "safe39", Tx = 39, Ty = 11 });
            m.Hints.Add(new HintDef { Tx = 5, Ty = 11, Text = "先上中音折桥观察三板三闸，高音回廊可俯瞰全局" });
            m.Hints.Add(new HintDef { Tx = 19, Ty = 11, Text = "三声部：Q 录第一影守 key20，再录第二影守 key25" });
            m.Hints.Add(new HintDef { Tx = 29, Ty = 11, Text = "踏住 key30 右端冲刺，赶在最后一道门闭合前穿过" });
            m.Hints.Add(new HintDef { Tx = 54, Ty = 11, Text = "前方便是东环熔炉 · 试炼可随时跳过不影响主线" });
            return m;
        }
    }
}
