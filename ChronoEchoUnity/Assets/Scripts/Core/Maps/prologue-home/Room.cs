namespace ChronoEcho.Core
{
    internal static class Room_prologue_home
    {
        internal static LevelData Build()
        {
            var m = MapLibrary.Layout("prologue-home", "东渠阁楼 · 九十九度", new GridPos(3, 11),
                "################################################",
                "#####......................................#####",
                "###..........................................###",
                "#..............................................#",
                "#..............................................#",
                "#..................====..====..................#",
                "#.............................=======..........#",
                "#..............===.............................#",
                "#........................====........===.......#",
                "#..===...=====.................................#",
                "#.....===.............====.............===.....#",
                "#...........................................G..#",
                "################################################",
                "################################################");
            m.Subtitle = "East Canal Attic · 99°C";
            m.ParTimeSec = 25f;
            // Optional window-sill milk-tooth box glint (stand-in until dedicated prop art is added).
            // Never blocks the doorway exit or alters story progression flags.
            m.Crystals.Add(new CrystalDef { Id = "toothbox", Tx = 33, Ty = 5 });
            m.Hints.Add(new HintDef { Tx = 3, Ty = 10, Text = "东渠阁楼 · 沿蒸汽看向药锅，也可直接向右出门" });
            m.Hints.Add(new HintDef { Tx = 10, Ty = 10, Text = "药锅九十九度 · Enter 调查，或沿晾衣梯上窗" });
            m.Hints.Add(new HintDef { Tx = 19, Ty = 10, Text = "病榻上的阿穗 · Enter 交谈（可跳过）" });
            m.Hints.Add(new HintDef { Tx = 33, Ty = 5, Text = "窗台乳牙盒 · 窗外引水桥通向下一段" });
            m.Hints.Add(new HintDef { Tx = 41, Ty = 9, Text = "向右出门前往东环 · 墨境初醒" });
            return m;
        }
    }
}
