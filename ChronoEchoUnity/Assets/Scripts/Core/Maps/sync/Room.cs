namespace ChronoEcho.Core
{
    internal static class Room_sync
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("sync", "双生锁室", new GridPos(3, 11),
                "############################",
                "###############............#",
                "#..........................#",
                "#..........................#",
                "#..........................#",
                "#..==========..............#",
                "#..........................#",
                "#.....====...........====..#",
                "#..........................#",
                "#..===...=============.....#",
                "#..........................#",
                "#..............##.......G..#",
                "############################",
                "############################");
            m.Subtitle = "Twin-Lock Chamber";
            m.ParTimeSec = 28f;
            m.Plates.Add(new PlateDef { Id = "pad0", Tx = 6, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "pad1", Tx = 11, Ty = 11, WidthTiles = 3 });
            m.Gates.Add(new GateDef { Id = "door0", Tx = 15, Ty = 1, HeightTiles = 10, PlateId = "pad0", Inverted = false });
            m.Gates.Add(new GateDef { Id = "door1", Tx = 16, Ty = 1, HeightTiles = 10, PlateId = "pad1", Inverted = false });
            m.Crystals.Add(new CrystalDef { Id = "sync-watch", Tx = 10, Ty = 4 });
            m.Crystals.Add(new CrystalDef { Id = "sync-stacks", Tx = 22, Ty = 6 });
            m.Hints.Add(new HintDef { Tx = 3, Ty = 10, Text = "先上顶层观锁窗看清双锁 · 低层双板各控一闸" });
            m.Hints.Add(new HintDef { Tx = 7, Ty = 4, Text = "观锁窗：pad0 控前闸 · pad1 控后闸 · 先录长驻再录短驻" });
            m.Hints.Add(new HintDef { Tx = 7, Ty = 10, Text = "Q 启停录制 · 远板长驻后再赴近板短驻 · 逆序也可试错" });
            m.Hints.Add(new HintDef { Tx = 14, Ty = 8, Text = "中轴双闸齐开即可通行 · 错拍按 V 清影重录" });
            m.Hints.Add(new HintDef { Tx = 22, Ty = 10, Text = "灯带引向回声书库 → 下一站：stacks" });
            return m;
        }
    }
}
