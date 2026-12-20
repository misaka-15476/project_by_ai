namespace ChronoEcho.Core
{
    internal static class Room_counterpoint
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("counterpoint", "三声部", new GridPos(3, 11),
                "################################################################",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#..............................................................#",
                "#.................................................=====........#",
                "#..............................................................#",
                "#.......=======...........................=====................#",
                "#..............................................................#",
                "#.........^^^...............................^^^^^^^^^^......G..#",
                "################################################################",
                "################################################################");
            m.Subtitle = "Custom Stage";
            m.ParTimeSec = 60f;
            m.Plates.Add(new PlateDef { Id = "key20", Tx = 20, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "key25", Tx = 25, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "key30", Tx = 30, Ty = 11, WidthTiles = 6 });
            m.Gates.Add(new GateDef { Id = "lock34", Tx = 34, Ty = 1, HeightTiles = 11, PlateId = "key20", Inverted = false });
            m.Gates.Add(new GateDef { Id = "lock35", Tx = 35, Ty = 1, HeightTiles = 11, PlateId = "key25", Inverted = false });
            m.Gates.Add(new GateDef { Id = "lock36", Tx = 36, Ty = 1, HeightTiles = 11, PlateId = "key30", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "cell46", Tx = 46, Ty = 8 });
            m.Checkpoints.Add(new CheckpointDef { Id = "safe17", Tx = 17, Ty = 11 });
            m.Checkpoints.Add(new CheckpointDef { Id = "safe39", Tx = 39, Ty = 11 });
            m.Hints.Add(new HintDef { Tx = 5, Ty = 11, Text = "两道残影守住前两块板，本体踏第三块" });
            m.Hints.Add(new HintDef { Tx = 26, Ty = 11, Text = "第三块长板上冲刺，赶在最后一道门闭合前穿过" });
            return m;
        }
    }
}
