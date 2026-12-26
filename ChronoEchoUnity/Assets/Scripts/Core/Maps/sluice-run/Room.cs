namespace ChronoEcho.Core
{
    internal static class Room_sluice_run
    {
        internal static LevelData Build()
        {
            // 86x14 · 三闸竞渡（起跑渠 / 错位闸墩 / 失误回收槽）
            // Segment 1 (x=0..27) : S(3,11) -> key7(7..9,11) 停留录板 -> weir pier(11..13,9..11) -> lock14(14,1..10) -> spike preview(19..21) -> cell25(25,8) optional -> safe27(27,11)
            // Segment 2 (x=27..55): safe27 -> key30(30..32,11) 延迟起跑 -> spike(34..37) under grate(34..36,9) -> pier(38..39,10..11) -> lock40(40,1..10) -> spike(45..48) -> cell50(50,8) optional -> safe55(55,11)
            // Segment 3 (x=55..85): safe55 -> key58(58..60,11) 落地续跑 -> grate(61..63,9) -> viaduct(65..67,7) over spike(64..67) -> drop runway(68..69,10) -> lock70(70,1..10) -> spike(74..77) -> terrace G(82,11)
            // All three gates use HeightTiles = 10 (R01..R10) to satisfy LevelValidator (1..10),
            // sealed by solid ceiling R00 and solid sill R11 with one-way threshold grates above.
            var m = MapLibrary.Layout("sluice-run", "落雨竞渡", new GridPos(3, 11),
                "######################################################################################",
                "#....................................................................................#",
                "#....................................................................................#",
                "#....................................................................................#",
                "#....................................................................................#",
                "#....................................................................................#",
                "#....................................................................................#",
                "#................................................................===.................#",
                "#....................................................................................#",
                "#..........###=====...====........===..........======........===.....................#",
                "#..........###........................##=====.......................======...........#",
                "#..........####....^^^............^^^^###....^^^^...............^^^^..#...^^^^....G..#",
                "######################################################################################",
                "######################################################################################");

            m.Subtitle = "Three-Gate Sluice Run";
            m.ParTimeSec = 36f;

            // Plates (exact route contract IDs & coordinates)
            m.Plates.Add(new PlateDef { Id = "key7", Tx = 7, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "key30", Tx = 30, Ty = 11, WidthTiles = 3 });
            m.Plates.Add(new PlateDef { Id = "key58", Tx = 58, Ty = 11, WidthTiles = 3 });

            // Gates (exact route contract IDs & anchors; HeightTiles fixed from 11 -> 10 with solid R11 sills)
            m.Gates.Add(new GateDef { Id = "lock14", Tx = 14, Ty = 1, HeightTiles = 10, PlateId = "key7", Inverted = false });
            m.Gates.Add(new GateDef { Id = "lock40", Tx = 40, Ty = 1, HeightTiles = 10, PlateId = "key30", Inverted = false });
            m.Gates.Add(new GateDef { Id = "lock70", Tx = 70, Ty = 1, HeightTiles = 10, PlateId = "key58", Inverted = false });

            // Optional dash-refresh crystals (never block exit)
            m.Crystals.Add(new CrystalDef { Id = "cell25", Tx = 25, Ty = 8 });
            m.Crystals.Add(new CrystalDef { Id = "cell50", Tx = 50, Ty = 8 });

            // Checkpoints (exact route contract IDs & coordinates)
            m.Checkpoints.Add(new CheckpointDef { Id = "safe27", Tx = 27, Ty = 11 });
            m.Checkpoints.Add(new CheckpointDef { Id = "safe55", Tx = 55, Ty = 11 });

            // Diegetic hints marking observation, delayed-start, landing continuation, and min-echo route
            m.Hints.Add(new HintDef { Tx = 5, Ty = 11, Text = "先观察闸门 · 在第一块板停留录影" });
            m.Hints.Add(new HintDef { Tx = 28, Ty = 11, Text = "延迟起跑：先录出发再踏板，错位闸墩稳过" });
            m.Hints.Add(new HintDef { Tx = 56, Ty = 11, Text = "落地续跑：借上桥跃下势能冲过第三闸" });
            m.Hints.Add(new HintDef { Tx = 79, Ty = 11, Text = "最少 3 次录影（单槽可通）· 前方滑索下探双重因果" });

            return m;
        }
    }
}
