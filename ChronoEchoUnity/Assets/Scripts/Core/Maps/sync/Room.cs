namespace ChronoEcho.Core
{
    internal static class Room_sync
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("sync", "双生锁室", new GridPos(3, 11),
                "############################",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#.......................G..#",
                "############################",
                "############################");
            m.Subtitle = "Custom Stage";
            m.ParTimeSec = 30f;
            m.Plates.Add(new PlateDef { Id = "pad0", Tx = 6, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "pad1", Tx = 11, Ty = 11, WidthTiles = 3 });
            m.Gates.Add(new GateDef { Id = "door0", Tx = 15, Ty = 1, HeightTiles = 11, PlateId = "pad0", Inverted = false });
            m.Gates.Add(new GateDef { Id = "door1", Tx = 16, Ty = 1, HeightTiles = 11, PlateId = "pad1", Inverted = false });
            m.Hints.Add(new HintDef { Tx = 7, Ty = 11, Text = "两块板上各站定短录再释放 · 两道残影同时留住门" });
            m.Hints.Add(new HintDef { Tx = 14, Ty = 11, Text = "闪过双门 · V 清除两道残影再试" });
            return m;
        }
    }
}
