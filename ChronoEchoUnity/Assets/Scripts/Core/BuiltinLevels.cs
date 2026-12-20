#nullable enable
using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    [Serializable]
    public sealed class ChapterRun
    {
        private static readonly int[] Order = { 0, 1, 2, 4, 3 };
        public int Index;
        public bool Annex;
        public int Extension;
        public int Memories;
        // Old saves deserialize missing fields as zero. Each bit belongs to a district.
        public int Contacts;
        public int Requests;
        public int Resolved => Requests & Memories;

        public bool Speak(string roomId, bool accept)
        {
            if (!Valid || Extension == 0 || Trial || roomId != RoomId) return false;
            int bit = 1 << (Index*2+Extension-1);
            Contacts |= bit;
            if (accept) Requests |= bit;
            return true;
        }
        public static bool ArchiveComplete(int records)
        {
            int all = (1 << Routes.Length) - 1;
            return (records & all) == all;
        }

        public static readonly string[] RoomNames = { "暗渠泵站","雨幕屋脊","回声书库","双摆天井","浇铸吊台","摆锤骑士","碎星高架","镜背密道","长枪阶庭","钟鸣前厅" };
        public bool Trial;
        public int Seals;
        public static readonly string[] Trials = { "sluice-run","counterpoint","red-shift","skyline","resonance" };
        public static readonly string[] TrialNames = { "落雨竞渡","三声部","余烬围场","失重天桥","回钟礼仪" };
        public static readonly string[] TrialRules = {
            "避开尖刺，穿过三段闸道", "两道残影守住前两块板，本体踏第三块",
            "击败全部守卫，先拆掉中继灯", "借残影弹跳两次，再抵达右端",
            "完成三次弹反，击败圣堂守卫"
        };
        public static bool TrialReady(int trial, int bounces, int parries, int alive)
        {
            switch (trial)
            {
                case 2: return alive == 0;
                case 3: return bounces >= 2;
                case 4: return parries >= 3 && alive == 0;
                default: return true;
            }
        }
        public int Found => System.Convert.ToString(Memories,2).Replace("0","").Length;
        public static readonly string[] Areas = { "Dawn","Archive","Foundry","Rift","Sanctum" };
        public static readonly string[] Routes = { "canal","roofs","stacks","pendulums","casting","knight","shards","mirror","stairs","vestry" };
        private static readonly int[] CacheColumns = {21,72,87,30,65,7,86,74,27,26};
        private static readonly int[] CacheFloors = {7,5,7,5,7,9,5,7,5,7};
        public static GridPos CacheAnchor(int route) => new GridPos(CacheColumns[route],CacheFloors[route]-2);
        public static int Zone(string id)
        {
            int trial = Array.IndexOf(Trials,id);
            if(trial >= 0) return trial;
            int route = Array.IndexOf(Routes,id);
            if (route >= 0) return route / 2;
            int side = Array.IndexOf(SideRooms,id);
            if (side >= 0) return side;
            return id switch { "stage-2"=>1, "stage-3"=>2, "stage-5"=>3, "stage-4"=>4, _=>0 };
        }
        public ChallengeModifier Challenge;
        public bool Valid => Index >= 0 && Index < Count && (!Annex || Index < Count - 1)
            && (!Trial || Extension == 2) && Seals >= 0 && Seals < 32
            && Extension >= 0 && Extension <= 2 && !(Annex && Extension != 0) && Memories >= 0 && Memories < 1024
            && Contacts >= 0 && Contacts < 1024 && (Requests & ~Contacts) == 0
            && Seconds >= 0 && !float.IsInfinity(Seconds) && Deaths >= 0 && Parries >= 0
            && Bounces >= 0 && Style >= 0 && Enum.IsDefined(typeof(ChallengeModifier), Challenge);
        private static readonly string[] SideRooms = { "aqueduct", "sync", "forge", "rift" };
        private string RoomId => Trial ? Trials[Index] : Extension > 0 ? Routes[2*Index+Extension-1] : Annex ? SideRooms[Index] : BuiltinLevels.BuiltinStages[Order[Index]].Id;
        public int Count => Order.Length;
        public float Seconds;
        public int Deaths;
        public int Parries;
        public int Bounces;
        public int Style;

        public LevelData BuildRoom()
        {
            if (Trial) return BuiltinLevels.TrialRoom(Index);
            if (Extension > 0) return BuiltinLevels.District(2*Index+Extension-1);
            if (Annex)
            {
                if (Index == 0 || Index == 3) return BuiltinLevels.Crossing(Index == 3);
                var hall = BuiltinLevels.CreateBlankEditableLevel();
                hall.Chapter = true;
                hall.Id = RoomId;
                if (Index == 1)
                {
                    hall.Name = "双生锁室";
                    for (int i=0; i<2; i++)
                    {
                        string id = "pad" + i;
                        hall.Plates.Add(new PlateDef { Id=id, Tx=6+5*i, Ty=11, WidthTiles=3 });
                        hall.Gates.Add(new GateDef { Id="door"+i, PlateId=id, Tx=15+i, Ty=1, HeightTiles=11 });
                    }
                    hall.Hints.Add(new HintDef { Tx=7, Ty=11, Text="两块板上各站定短录再释放 · 两道残影同时留住门" });
                    hall.Hints.Add(new HintDef { Tx=14, Ty=11, Text="闪过双门 · V 清除两道残影再试" });
                }
                else
                {
                    hall.Name = "中继熔炉";
                    hall.Enemies.Add(new EnemyDef { Id="relay", Kind=EnemyKind.Turret, Tx=18, Ty=11, Facing=-1 });
                    hall.Enemies.Add(new EnemyDef { Id="forge-guard", Kind=EnemyKind.Stalker, Tx=13, Ty=11, Facing=-1 });
                    hall.Hints.Add(new HintDef { Tx=6, Ty=11, Text="蓄满按 F 冻结敌人 · 击破中继灯解除强化" });
                    hall.Hints.Add(new HintDef { Tx=19, Ty=11, Text="消灭两名守卫后出口开放" });
                }
                return hall;
            }
            var room = BuiltinLevels.BuiltinStages[Order[Index]].Clone();
            room.Chapter = true;
            if (Index == 2)
                room.Enemies.Add(new EnemyDef { Id="dojo-hammer", Kind=EnemyKind.Stalker, Tx=25, Ty=14, Facing=-1 });
            if (Index == 3)
                room.Enemies.Add(new EnemyDef { Id="dojo-drone", Kind=EnemyKind.Turret, Tx=69, Ty=8, Facing=-1 });
            return room;
        }

        public bool Advance(WorldView cleared, bool enterTrial = false)
        {
            if (!cleared.Cleared || (Index + 1 >= Count && Extension == 0) ||
                cleared.Level.Id != RoomId) return false;
            Seconds += cleared.ElapsedSec;
            Deaths += cleared.DeathCount;
            Parries += cleared.ParryCount;
            Bounces += cleared.EchoBounceCount;
            Style += cleared.StylePoints;
            if (Extension > 0 && cleared.MemoryTaken) Memories |= 1 << (2*Index+Extension-1);
            if (Trial) { Seals |= 1 << Index; Trial = false; }
            else if (Extension == 2 && enterTrial) { Trial = true; return true; }
            return NextRoom();
        }

        public bool LeaveTrial()
        {
            if (!Trial) return false;
            Trial = false;
            return NextRoom();
        }

        private bool NextRoom()
        {
            if (Annex) { Annex=false; Extension=1; }
            else if (Extension==1) Extension=2;
            else if (Extension==2)
            {
                Extension=0;
                if (Index < 4) { Index++; if (Index==4) Extension=1; }
            }
            else Annex=true;
            return true;
        }
    }

    /// <summary>
    /// Exact C# port of the 4 handcrafted solvable stages from src/content/levels.ts.
    /// </summary>
    public static class BuiltinLevels
    {
        private static LevelData BuildFromRows(
            string id,
            string name,
            string subtitle,
            int width,
            int height,
            GridPos spawn,
            GridPos goal,
            float parTimeSec,
            string[] rows,
            List<PlateDef>? plates = null,
            List<GateDef>? gates = null,
            List<CrystalDef>? crystals = null,
            List<CheckpointDef>? checkpoints = null,
            List<EnemyDef>? enemies = null,
            BossDef? boss = null,
            List<HintDef>? hints = null)
        {
            if (rows.Length != height)
            {
                throw new InvalidOperationException(
                    $"Level \"{id}\" row count mismatch: expected {height}, got {rows.Length}.");
            }

            int[] grid = new int[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = rows[y];
                if (row.Length != width)
                {
                    throw new InvalidOperationException(
                        $"Level \"{id}\" row {y} width mismatch: expected {width}, got {row.Length}.");
                }
                for (int x = 0; x < width; x++)
                {
                    char ch = row[x];
                    TileType tile;
                    if (ch == '#') tile = TileType.Solid;
                    else if (ch == '^') tile = TileType.Spike;
                    else if (ch == '=') tile = TileType.OneWay;
                    else if (ch == 'G') tile = TileType.Goal;
                    else tile = TileType.Empty;
                    grid[y * width + x] = (int)tile;
                }
            }

            int goalIdx = goal.Ty * width + goal.Tx;
            if (goalIdx >= 0 && goalIdx < grid.Length && grid[goalIdx] == (int)TileType.Empty)
            {
                grid[goalIdx] = (int)TileType.Goal;
            }

            return new LevelData
            {
                Version = 1,
                Id = id,
                Name = name,
                Subtitle = subtitle,
                Width = width,
                Height = height,
                Grid = grid,
                Spawn = spawn,
                Goal = goal,
                Plates = plates ?? new List<PlateDef>(),
                Gates = gates ?? new List<GateDef>(),
                Crystals = crystals ?? new List<CrystalDef>(),
                Checkpoints = checkpoints ?? new List<CheckpointDef>(),
                Enemies = enemies ?? new List<EnemyDef>(),
                Boss = boss,
                Hints = hints ?? new List<HintDef>(),
                ParTimeSec = parTimeSec,
            };
        }

        // -------------------------------------------------------------------
        // Stage 1: 墨境初醒 · Ink Awakening (56 x 18)
        // -------------------------------------------------------------------
        private static readonly LevelData Stage1 = BuildFromRows(
            id: "stage-1",
            name: "墨境初醒",
            subtitle: "Ink Awakening",
            width: 56,
            height: 18,
            spawn: new GridPos(3, 14),
            goal: new GridPos(53, 11),
            parTimeSec: 28f,
            rows: new[]
            {
                //01234567890123456789012345678901234567890123456789012345
                "########################################################", // 0
                "#                                                      #", // 1
                "#                                                      #", // 2
                "#                                                      #", // 3
                "#                                                      #", // 4
                "#                                    ######            #", // 5
                "#                       #            ######            #", // 6
                "#                       #            ######            #", // 7
                "#                       #            ######            #", // 8
                "#                       #    ########                  #", // 9
                "#                       #    ########                  #", // 10
                "#                       #    ########                G #", // 11
                "#                       #    ########     ##############", // 12
                "#                            ########     ##############", // 13
                "#         ^^                 ########     ##############", // 14
                "###############     #################     ##############", // 15
                "###############^^^^^#################^^^^^##############", // 16
                "########################################################", // 17
            },
            crystals: new List<CrystalDef>
            {
                new CrystalDef { Id = "s1-c1", Tx = 18, Ty = 12 },
                new CrystalDef { Id = "s1-c2", Tx = 35, Ty = 7 },
            },
            checkpoints: new List<CheckpointDef>
            {
                new CheckpointDef { Id = "s1-cp1", Tx = 31, Ty = 8 },
            },
            enemies: new List<EnemyDef>
            {
                new EnemyDef { Id = "s1-t1", Kind = EnemyKind.Turret, Tx = 49, Ty = 11, Facing = -1 },
            },
            hints: new List<HintDef>
            {
                new HintDef { Tx = 3, Ty = 12, Text = "A/D 移动 · Space 跳跃" },
                new HintDef { Tx = 13, Ty = 12, Text = "Shift 8向冲刺" },
                new HintDef { Tx = 25, Ty = 13, Text = "贴墙连跳" },
                new HintDef { Tx = 30, Ty = 6, Text = "E 录制/召唤残影 · 踩影二段跳" },
                new HintDef { Tx = 43, Ty = 9, Text = "J / 左键 斩击弹反" },
            });

        // -------------------------------------------------------------------
        // Stage 2: 双重因果 · Dual Causality (60 x 18)
        // -------------------------------------------------------------------
        private static readonly LevelData Stage2 = BuildFromRows(
            id: "stage-2",
            name: "双重因果",
            subtitle: "Dual Causality",
            width: 60,
            height: 18,
            spawn: new GridPos(3, 14),
            goal: new GridPos(57, 14),
            parTimeSec: 34f,
            rows: new[]
            {
                //012345678901234567890123456789012345678901234567890123456789
                "############################################################", // 0
                "#                                                          #", // 1
                "#                                                          #", // 2
                "#                                                          #", // 3
                "#               #                                     #    #", // 4
                "#               #                                     #    #", // 5
                "#               #                =============        #    #", // 6
                "#               #                                     #    #", // 7
                "#               #                                     #    #", // 8
                "#               #         ===                         #    #", // 9
                "#               #                                  ===#    #", // 10
                "#                                                          #", // 11
                "#                             ====     ====                #", // 12
                "#                                                          #", // 13
                "#                          ^^         ^^                 G #", // 14
                "############################################################", // 15
                "############################################################", // 16
                "############################################################", // 17
            },
            plates: new List<PlateDef>
            {
                new PlateDef { Id = "s2-p1", Tx = 9, Ty = 14, WidthTiles = 2 },
                new PlateDef { Id = "s2-p2", Tx = 48, Ty = 14, WidthTiles = 2 },
            },
            gates: new List<GateDef>
            {
                new GateDef { Id = "s2-g1", Tx = 16, Ty = 11, HeightTiles = 4, PlateId = "s2-p1" },
                new GateDef { Id = "s2-g2", Tx = 54, Ty = 11, HeightTiles = 4, PlateId = "s2-p2" },
            },
            crystals: new List<CrystalDef>
            {
                new CrystalDef { Id = "s2-c1", Tx = 24, Ty = 11 },
                new CrystalDef { Id = "s2-c2", Tx = 31, Ty = 7 },
            },
            checkpoints: new List<CheckpointDef>
            {
                new CheckpointDef { Id = "s2-cp1", Tx = 20, Ty = 14 },
            },
            enemies: new List<EnemyDef>
            {
                new EnemyDef { Id = "s2-t1", Kind = EnemyKind.Turret, Tx = 32, Ty = 14, Facing = -1 },
                new EnemyDef { Id = "s2-t2", Kind = EnemyKind.Turret, Tx = 41, Ty = 14, Facing = -1 },
                new EnemyDef { Id = "s2-t3", Kind = EnemyKind.Turret, Tx = 51, Ty = 9, Facing = -1 },
            },
            hints: new List<HintDef>
            {
                new HintDef { Tx = 3, Ty = 12, Text = "E 录制残影踩住机关，冲刺穿过闸门" },
                new HintDef { Tx = 22, Ty = 8, Text = "上方捷径：冲刺夺晶" },
                new HintDef { Tx = 46, Ty = 11, Text = "弹反掩护 · 残影开门" },
            });

        // -------------------------------------------------------------------
        // Stage 3: 破盾连斩 · Aegis Breakers (64 x 18)
        // -------------------------------------------------------------------
        private static readonly LevelData Stage3 = BuildFromRows(
            id: "stage-3",
            name: "破盾连斩",
            subtitle: "Aegis Breakers",
            width: 64,
            height: 18,
            spawn: new GridPos(3, 14),
            goal: new GridPos(61, 11),
            parTimeSec: 38f,
            rows: new[]
            {
                //0123456789012345678901234567890123456789012345678901234567890123
                "################################################################", // 0
                "#                                                              #", // 1
                "#                                                              #", // 2
                "#                                                              #", // 3
                "#                                                              #", // 4
                "#                                                              #", // 5
                "#                                                              #", // 6
                "#                                                              #", // 7
                "#                                 =====                        #", // 8
                "#                                                          ====#", // 9
                "#                                                              #", // 10
                "#                         ======                             G #", // 11
                "#                  ####                            #############", // 12
                "#                                             ==   #############", // 13
                "#                                                  #############", // 14
                "###########################################        #############", // 15
                "###########################################^^^^^^^^#############", // 16
                "################################################################", // 17
            },
            crystals: new List<CrystalDef>
            {
                new CrystalDef { Id = "s3-c1", Tx = 45, Ty = 11 },
                new CrystalDef { Id = "s3-c2", Tx = 48, Ty = 10 },
            },
            checkpoints: new List<CheckpointDef>
            {
                new CheckpointDef { Id = "s3-cp1", Tx = 39, Ty = 14 },
            },
            enemies: new List<EnemyDef>
            {
                new EnemyDef { Id = "s3-e1", Kind = EnemyKind.Shield, Tx = 14, Ty = 14, PatrolRange = 3, Facing = -1 },
                new EnemyDef { Id = "s3-t1", Kind = EnemyKind.Turret, Tx = 20, Ty = 11, Facing = -1 },
                new EnemyDef { Id = "s3-e2", Kind = EnemyKind.Stalker, Tx = 30, Ty = 14, PatrolRange = 4, Facing = -1 },
                new EnemyDef { Id = "s3-t2", Kind = EnemyKind.Turret, Tx = 35, Ty = 7, Facing = -1 },
                new EnemyDef { Id = "s3-e3", Kind = EnemyKind.Shield, Tx = 55, Ty = 11, PatrolRange = 2, Facing = -1 },
                new EnemyDef { Id = "s3-t3", Kind = EnemyKind.Turret, Tx = 59, Ty = 8, Facing = -1 },
            },
            hints: new List<HintDef>
            {
                new HintDef { Tx = 4, Ty = 12, Text = "残影夹击破盾 或 弹反子弹破盾" },
                new HintDef { Tx = 26, Ty = 10, Text = "潜行刃 + 炮塔协同" },
                new HintDef { Tx = 42, Ty = 12, Text = "连晶冲刺越过深渊" },
            });

        // -------------------------------------------------------------------
        // Stage 4: 终局 · ARCHON-0 墨骸执行者 (40 x 16)
        // -------------------------------------------------------------------
        private static readonly LevelData Stage4 = BuildFromRows(
            id: "stage-4",
            name: "东环圣堂 · 东环执鸣",
            subtitle: "ARCHON-0",
            width: 40,
            height: 16,
            spawn: new GridPos(4, 13),
            goal: new GridPos(36, 13),
            parTimeSec: 45f,
            rows: new[]
            {
                //0123456789012345678901234567890123456789
                "########################################", // 0
                "#                                      #", // 1
                "#                                      #", // 2
                "#                                      #", // 3
                "#                                      #", // 4
                "#                                      #", // 5
                "#                                      #", // 6
                "#                                      #", // 7
                "#                                      #", // 8
                "#                                      #", // 9
                "#                                      #", // 10
                "#    ======                  ======    #", // 11
                "#                                      #", // 12
                "#                                   G  #", // 13
                "########################################", // 14
                "########################################", // 15
            },
            crystals: new List<CrystalDef>
            {
                new CrystalDef { Id = "s4-c1", Tx = 13, Ty = 9 },
                new CrystalDef { Id = "s4-c2", Tx = 26, Ty = 9 },
            },
            checkpoints: new List<CheckpointDef>
            {
                new CheckpointDef { Id = "s4-cp1", Tx = 4, Ty = 13 },
            },
            boss: new BossDef
            {
                Id = "archon-0",
                Tx = 22,
                Ty = 13,
                ArenaLeftTx = 2,
                ArenaRightTx = 37,
            },
            hints: new List<HintDef>
            {
                new HintDef { Tx = 11, Ty = 6, Text = "弹反光弹使首领失衡 · 残影协同输出" },
            });

        private static readonly LevelData Stage5 = BuildFromRows(
            id: "stage-5",
            name: "时序回廊",
            subtitle: "Chrono Gauntlet",
            width: 80,
            height: 18,
            spawn: new GridPos(6, 14),
            goal: new GridPos(76, 10),
            parTimeSec: 22f,
            rows: new[]
            {
                "################################################################################",
                "#                                                                              #",
                "#                                                                              #",
                "#                                                                              #",
                "#                                                                              #",
                "#                                                                              #",
                "#                                                                              #",
                "#                                                                              #",
                "#                                                                              #",
                "#                                                                              #",
                "#                                                                              #",
                "#    =======########################################   #########   #############",
                "#           ########################################^^^#########^^^#############",
                "#           ########################################^^^#########^^^#############",
                "#           ########################################^^^#########^^^#############",
                "################################################################################",
                "################################################################################",
                "################################################################################",
            },
            plates: new List<PlateDef>
            {
                new PlateDef { Id = "echo", Tx = 15, Ty = 10, WidthTiles = 3 },
                new PlateDef { Id = "runner", Tx = 22, Ty = 10, WidthTiles = 7 },
            },
            gates: new List<GateDef>
            {
                new GateDef { Id = "lock-a", Tx = 26, Ty = 1, HeightTiles = 10, PlateId = "echo" },
                new GateDef { Id = "lock-b", Tx = 27, Ty = 1, HeightTiles = 10, PlateId = "runner" },
            },
            enemies: new List<EnemyDef>
            {
                new EnemyDef { Id = "guard", Kind = EnemyKind.Shield, Tx = 39, Ty = 10, Facing = -1, PatrolRange = 2 },
                new EnemyDef { Id = "gun", Kind = EnemyKind.Turret, Tx = 45, Ty = 10, Facing = -1 },
                new EnemyDef { Id = "ambush", Kind = EnemyKind.Stalker, Tx = 59, Ty = 10, Facing = -1, PatrolRange = 2 },
                new EnemyDef { Id = "pursuit", Kind = EnemyKind.Stalker, Tx = 71, Ty = 10, Facing = -1, PatrolRange = 2 },
            },
            checkpoints: new List<CheckpointDef>
            {
                new CheckpointDef { Id = "entry", Tx = 30, Ty = 10 },
                new CheckpointDef { Id = "sprint", Tx = 48, Ty = 10 },
            },
            crystals: new List<CrystalDef>
            {
                new CrystalDef { Id = "relay", Tx = 54, Ty = 8 },
                new CrystalDef { Id = "finish", Tx = 66, Ty = 8 },
            },
            hints: new List<HintDef>
            {
                new HintDef { Tx = 6, Ty = 9, Text = "原地按两次 E · 跳起落在残影头顶" },
                new HintDef { Tx = 19, Ty = 7, Text = "残影守左板 · 本体踩右板" },
                new HintDef { Tx = 36, Ty = 7, Text = "迎弹按 J · 反射破盾" },
                new HintDef { Tx = 60, Ty = 6, Text = "跳过尖刺 · 冲刺穿越潜影" },
            });

        public static readonly IReadOnlyList<LevelData> BuiltinStages = new[]
        {
            Stage1,
            Stage2,
            Stage3,
            Stage4,
            Stage5,
        };

        public static LevelData? GetStageById(string? id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            for (int i = 0; i < BuiltinStages.Count; i++)
            {
                LevelData level = BuiltinStages[i];
                if (string.Equals(level.Id, id, StringComparison.Ordinal))
                {
                    return level.Clone();
                }
            }
            return null;
        }

        public static LevelData TrialRoom(int zone)
        {
            var m = CreateBlankEditableLevel(new[]{86,64,46,96,54}[zone]);
            m.Chapter = true;
            m.Id = ChapterRun.Trials[zone];
            m.Name = ChapterRun.TrialNames[zone];
            m.ParTimeSec = new[]{40,60,65,55,75}[zone];
            void Shelf(int x,int y,int width,TileType type=TileType.OneWay)
            {
                for(int i=0;i<width;i++) m.Grid[y*m.Width+x+i]=(int)type;
            }
            void Save(int x) => m.Checkpoints.Add(new CheckpointDef{Id="safe"+x,Tx=x,Ty=11});
            void Cell(int x,int y) => m.Crystals.Add(new CrystalDef{Id="cell"+x,Tx=x,Ty=y});
            void Unit(string id,EnemyKind kind,int x,int y=11) =>
                m.Enemies.Add(new EnemyDef{Id=id,Kind=kind,Tx=x,Ty=y,Facing=-1,PatrolRange=1});
            void Lock(int x,int door,int width)
            {
                string key="key"+x;
                m.Plates.Add(new PlateDef{Id=key,Tx=x,Ty=11,WidthTiles=width});
                m.Gates.Add(new GateDef{Id="lock"+door,Tx=door,Ty=1,HeightTiles=11,PlateId=key});
            }
            m.Hints.Add(new HintDef{Tx=5,Ty=11,Text=ChapterRun.TrialRules[zone]});
            switch(zone)
            {
                case 0:
                    Lock(7,14,3); Lock(30,40,3); Lock(58,70,3);
                    foreach(int x in new[]{19,45,74}) Shelf(x,11,4,TileType.Spike);
                    Shelf(22,9,6); Shelf(47,9,6); Cell(25,8); Cell(50,8);
                    Save(27); Save(55);
                    break;
                case 1:
                    Shelf(10,11,3,TileType.Spike); Shelf(8,9,7);
                    Lock(20,34,3); Lock(25,35,3); Lock(30,36,6);
                    Save(17); Save(39);
                    Shelf(44,11,10,TileType.Spike); Shelf(42,9,5); Shelf(50,7,5); Cell(46,8);
                    m.Hints.Add(new HintDef{Tx=26,Ty=11,Text="第三块长板上冲刺，赶在最后一道门闭合前穿过"});
                    break;
                case 2:
                    Shelf(9,9,6); Shelf(21,8,7); Shelf(32,9,5);
                    Unit("forge-guard",EnemyKind.Stalker,13);
                    Unit("relay",EnemyKind.Turret,25,7);
                    Unit("dojo-hammer",EnemyKind.Stalker,34);
                    Cell(12,8); Cell(35,8);
                    break;
                case 3:
                    foreach(int x in new[]{13,39,66})
                    {
                        Shelf(x,11,12,TileType.Spike); Shelf(x-2,9,5);
                        Shelf(x+6,7,5); Cell(x+7,6); Save(x+15);
                    }
                    Unit("dojo-drone",EnemyKind.Turret,58,8);
                    m.Hints.Add(new HintDef{Tx=8,Ty=11,Text="原地短录再回放，落在残影头上借力"});
                    break;
                case 4:
                    Shelf(12,9,7); Shelf(29,9,8);
                    Unit("bell",EnemyKind.Turret,23);
                    Unit("choir",EnemyKind.Shield,37);
                    Unit("cantor",EnemyKind.Turret,44);
                    Cell(17,8); Cell(34,8);
                    m.Hints.Add(new HintDef{Tx=17,Ty=11,Text="清场后钟环仍会出现 · 挥刀反射三次"});
                    break;
            }
            return m;
        }

        internal static LevelData District(int n)
        {
            var names = ChapterRun.RoomNames;
            var m=CreateBlankEditableLevel(n==5 ? 36 : 116);
            m.Chapter=true;
            m.Id=ChapterRun.Routes[n];
            m.Name=names[n];
            m.ParTimeSec=n==5 ? 55 : 65;
            void Line(int x,int y,int len,TileType t)
            {
                for(int k=0;k<len;k++) m.Grid[y*m.Width+x+k]=(int)t;
            }
            void Tip(int x,string text) => m.Hints.Add(new HintDef{Tx=x,Ty=10,Text=text});
            void Unit(string id,EnemyKind kind,int x,int y) => m.Enemies.Add(new EnemyDef{Id=id,Kind=kind,Tx=x,Ty=y,Facing=-1,PatrolRange=2});
            if(n==5)
            {
                Unit("knight",EnemyKind.Stalker,21,11);
                Tip(7,"蓄力或绕背破甲 · 跳过震波 · 失衡时再重击");
                Line(5,9,7,TileType.OneWay);
                return m;
            }
            // Upper maintenance passage contains the optional memory cache.
            var anchor = ChapterRun.CacheAnchor(n);
            int shelf = anchor.Ty + 2;
            int start = anchor.Tx - (shelf==5 ? 14 : 9);
            Line(start,9,6,TileType.OneWay);
            if (shelf==5) Line(start+5,7,6,TileType.OneWay);
            Line(anchor.Tx-4,shelf,12,TileType.OneWay);
            Line(anchor.Tx-4,shelf-3,12,TileType.Solid);
            Line(anchor.Tx+7,shelf-2,1,TileType.Solid);
            Line(anchor.Tx+7,shelf-1,1,TileType.Solid);
            string[] clues = {
                "引水槽上藏着一封泵工手记", "沿屋檐向上 · 寻找送信人",
                "高处书架后有张借阅卡", "摆钟上方藏着校钟规程",
                "铸造工把账簿锁在吊台上", "", "断轨尽头的车站还在发车",
                "镜背刻痕在高处闪光", "沿阶梯往上 · 寻找守门人誓词", "钟廊上层有一页散落的纸"
            };
            Tip(start,clues[n]+" · 斩开封板");
            int[][] hazards = {
                new[]{10,32,61,85}, new[]{9,22,40,59,81},
                new[]{10,30,60,87}, new[]{12,28,63},
                new[]{10,33,56,79}, Array.Empty<int>(),
                new[]{8,21,35,49,63,76}, new[]{11,31,61,83},
                new[]{9,27,48,62}, new[]{11,32,59}
            };
            foreach(int x in hazards[n]) Line(x,11,n==6?4:3,TileType.Spike);
            // Each high route skips a different hazard or offers a firing position.
            int[][] spans = {
                new[]{26,56,79},new[]{14,34,54},new[]{8,56},new[]{57,75},
                new[]{20,39,73},Array.Empty<int>(),new[]{9,32,54},
                new[]{17,56,80},new[]{34,59,77},new[]{12,54,70}
            };
            foreach(int x in spans[n])
            {
                Line(x,9,5,TileType.OneWay);
                Line(x+6,7,n==6 ? 5 : 8,TileType.OneWay);
                m.Crystals.Add(new CrystalDef{Id="lift"+x,Tx=x+8,Ty=6});
            }

            foreach(int x in new[]{44,72,96})
                if(m.Grid[11*m.Width+x]==0) m.Checkpoints.Add(new CheckpointDef{Id="rest"+x,Tx=x,Ty=11});
            if(n==0 || n==2 || n==3 || n==7 || n==9)
            {
                int plates=n==3 || n==7 ? 2 : 1;
                Tip(37,plates==2?"两道残影各守一板 · 冲刺过门":"在铜板上录制残影再通过闸门");
                for(int i=0;i<plates;i++)
                {
                    string key="valve"+i;
                    m.Plates.Add(new PlateDef{Id=key,Tx=40+i*5,Ty=11,WidthTiles=3});
                    m.Gates.Add(new GateDef{Id="seal"+i,Tx=51+i,Ty=1,HeightTiles=11,PlateId=key});
                }
            }
            if(n==1 || n==4 || n==8) Unit("vanguard",EnemyKind.Shield,51,11);
            if(n==4 || n==8) Unit("dojo-hammer",EnemyKind.Stalker,70,11);
            if(n==6 || n==7) Unit("dojo-drone",EnemyKind.Turret,68,8);
            if(n!=0 && n!=3)
            {
                int perch = n==2 || n==9 ? 69 : n==6 ? 77 : n==8 ? 88 : n==4 ? 87 : n==1 ? 79 : 92;
                Line(perch-2,7,5,TileType.OneWay);
                Unit("watch",EnemyKind.Turret,perch,6);
            }
            if (n == 6)
            {
                Tip(55,"干扰机掩护突袭 · 从高架越过或先冻结");
                Unit("outrider",EnemyKind.Stalker,70,11);
            }
            if (n == 7 || n == 9)
            {
                int guard = n == 7 ? 77 : 75;
                Tip(guard-11,"中继灯保护突袭者 · 绕后拆灯或用蓄力破防");
                Unit("forge-guard",EnemyKind.Stalker,guard,11);
                Unit("relay",EnemyKind.Turret,guard+4,9);
            }
            if (n == 8)
            {
                Tip(56,"重锤与横扫交替 · 看准朝向绕背");
                Unit("dojo-drone",EnemyKind.Turret,76,8);
            }
            if(n==9) { Unit("bell",EnemyKind.Turret,67,11); Tip(64,"对准来弹挥刀 · 反射钟环"); }
            {
                int width=new[]{96,100,98,92,96,36,98,98,96,88}[n];
                int height=new[]{20,22,20,22,20,14,20,18,22,18}[n];
                var shell=CreateBlankEditableLevel(width);
                var grid=new int[width*height];
                for(int y=0;y<12;y++) Array.Copy(m.Grid,y*m.Width,grid,y*width,width-1);
                m.Width=width; m.Height=height; m.Grid=grid;
                m.Checkpoints.RemoveAll(cp=>cp.Tx>=width-4);
                for(int y=0;y<height;y++) { Line(0,y,1,TileType.Solid); Line(width-1,y,1,TileType.Solid); }
                for(int y=12;y<height;y++) Line(0,y,width,TileType.Solid);
                m.Goal=shell.Goal;
                // A second layer of masonry prevents high-speed corner clips at the eastern edge.
                for(int y=1;y<height-2;y++) Line(width-2,y,1,TileType.Solid);
                void Gallery(int x,int end)
                {
                    for(int y=12;y<height-2;y++) Line(x,y,end-x,TileType.Empty);
                    Line(x,12,end-x,TileType.OneWay);
                    for(int y=14;y<height-2;y+=2)
                    {
                        Line(x,y,4,TileType.OneWay);
                        Line(end-4,y,4,TileType.OneWay);
                    }
                    Tip(x,"↓ + 跳 下穿检修层 · 两端可逐层返回");
                }
                if(n==1)
                {
                    // A broken ridge with a lower rain gutter and a stepped zipline launch.
                    Gallery(23,39);
                    for(int i=0;i<4;i++) Line(23+4*i,10-2*i,6,TileType.OneWay);
                    for(int i=0;i<3;i++) Line(80+5*i,10-2*i,7,TileType.OneWay);
                    Line(94,6,4,TileType.OneWay);
                    m.Goal=new GridPos(96,5);
                    Tip(78,"沿斜屋脊连跳 · 在最高处搭上滑索");
                }
                if(n==4)
                {
                    Gallery(17,45); Gallery(59,83);
                    for(int x=22;x<42;x+=7) Line(x,15,5,TileType.OneWay);
                    for(int x=64;x<80;x+=6) Line(x,15,4,TileType.OneWay);
                    Unit("relay",EnemyKind.Turret,74,9);
                    Tip(58,"下穿吊台绕过重锤 · 先拆琥珀中继灯");
                }
                if(n==6)
                {
                    Line(3,9,8,TileType.OneWay);
                    Gallery(55,81);
                    Line(59,12,17,TileType.Empty);
                    Line(62,15,11,TileType.OneWay);
                    Line(65,9,7,TileType.OneWay);
                    Tip(56,"下方断轨可避炮火 · 沿右侧残轨攀回站台");
                }
                if(n==7)
                {
                    Gallery(15,33); Gallery(65,83);
                    for(int i=0;i<3;i++)
                    {
                        Line(15+4*i,10-2*i,5,TileType.OneWay);
                        Line(78-4*i,10-2*i,5,TileType.OneWay);
                    }
                    Line(87,12,4,TileType.Empty);
                    Gallery(86,93);
                    Line(87,12,4,TileType.Empty);
                    Tip(84,"镜面尽头 · 冲刺越过断桥");
                }
                if(n==9)
                {
                    Gallery(12,34);
                    Line(18,14,10,TileType.OneWay);
                    Line(56,9,7,TileType.OneWay);
                    Line(61,7,8,TileType.OneWay);
                    Tip(80,"四区回流已接通 · 穿过铜门进入圣堂");
                }
                if(n==0) { Gallery(15,30); Unit("sluice-guard",EnemyKind.Shield,25,17); Unit("sluice-watch",EnemyKind.Turret,28,15); }
                if(n==2) { Gallery(16,29); Gallery(58,79); Unit("reader",EnemyKind.Shield,21,17); Unit("scribe",EnemyKind.Shield,66,17); }
                if(n==3) { Gallery(65,82); Unit("shaft-guard",EnemyKind.Shield,71,19); Unit("shaft-watch",EnemyKind.Turret,80,17); }
                if(n==8)
                {
                    for(int i=0;i<4;i++) Line(74+i*4,10-i*2,6,TileType.OneWay);
                    m.Goal=new GridPos(91,3);
                    Line(89,4,5,TileType.OneWay);
                    Gallery(11,24);
                }
                Line(m.Goal.Tx,m.Goal.Ty,1,TileType.Goal);
            }
            return m;
        }

        internal static LevelData Crossing(bool rift)
        {
            var map = CreateBlankEditableLevel(rift ? 84 : 64);
            map.Chapter = true;
            map.Id = rift ? "rift" : "aqueduct";
            map.Name = rift ? "逆流断轨" : "雨巷引水桥";
            map.ParTimeSec = rift ? 36 : 24;
            int floor = map.Height - 3;
            void Strip(int x, int y, int length, TileType tile)
            {
                for (int i=0; i<length; i++) map.Grid[y*map.Width+x+i] = (int)tile;
            }
            void Balcony(int x, int width)
            {
                Strip(x, floor-2, width, TileType.OneWay);
                map.Crystals.Add(new CrystalDef { Id="charge-"+x, Tx=x+width/2, Ty=floor-3 });
            }
            void Save(int x) => map.Checkpoints.Add(new CheckpointDef { Id="bridge-"+x, Tx=x, Ty=floor });
            void Hint(int x, string text) => map.Hints.Add(new HintDef { Tx=x, Ty=floor, Text=text });
            if (!rift)
            {
                Hint(5,"起跳越过尖刺 · 上层引水槽可补充冲刺");
                Strip(12,floor,2,TileType.Spike);
                Balcony(20,8);
                Strip(23,floor,3,TileType.Spike);
                Save(31);
                Hint(34,"留一道残影压板 · 穿门后准备起跳");
                map.Plates.Add(new PlateDef { Id="sluice", Tx=36, Ty=floor, WidthTiles=3 });
                map.Gates.Add(new GateDef { Id="lock", Tx=44, Ty=1, HeightTiles=floor, PlateId="sluice" });
                Strip(52,floor,3,TileType.Spike);
            }
            else
            {
                Hint(5,"断轨上方有补给 · 冻结挡不住地刺");
                foreach (int x in new[] { 12,24,40,56,69 }) Strip(x,floor,3,TileType.Spike);
                Balcony(10,7);
                Balcony(38,8);
                Balcony(67,7);
                Save(32);
                Save(62);
                Hint(33,"踩上高轨避开炮线 · 也可以冻结弹幕");
                map.Enemies.Add(new EnemyDef { Id="rail-gun", Kind=EnemyKind.Turret, Tx=49, Ty=floor, Facing=-1 });
            }
            return map;
        }

        public static LevelData Training()
        {
            var level = CreateBlankEditableLevel();
            level.Id = "dojo";
            level.Name = "钟城训练场";
            level.Enemies.Add(new EnemyDef { Id="dojo-dummy", Kind=EnemyKind.Turret, Tx=7, Ty=11 });
            level.Enemies.Add(new EnemyDef { Id="dojo-hammer", Kind=EnemyKind.Stalker, Tx=14, Ty=11 });
            level.Enemies.Add(new EnemyDef { Id="dojo-drone", Kind=EnemyKind.Turret, Tx=20, Ty=9 });
            level.Hints.Add(new HintDef { Tx=5, Ty=11, Text="连按三次斩击 · 按住半秒松开重击" });
            level.Hints.Add(new HintDef { Tx=14, Ty=11, Text="砸击前冲刺闪避 · 失衡时重击处决" });
            level.Hints.Add(new HintDef { Tx=21, Ty=10, Text="跳斩干扰机 · 击败两名精英再进出口" });
            return level;
        }

        public static LevelData CreateBlankEditableLevel() => CreateBlankEditableLevel(28);

        public static LevelData Home()
        {
            var m=CreateBlankEditableLevel(48);
            m.Chapter=true; m.Id="prologue-home"; m.Name="东渠阁楼 · 九十九度";
            return m;
        }

        private static LevelData CreateBlankEditableLevel(int requestedWidth)
        {
            int width = Math.Max(requestedWidth, GameConstants.MinLevelWidth);
            int height = Math.Max(14, GameConstants.MinLevelHeight);
            int[] grid = new int[width * height];

            for (int x = 0; x < width; x++)
            {
                grid[x] = (int)TileType.Solid;
                grid[(height - 1) * width + x] = (int)TileType.Solid;
                grid[(height - 2) * width + x] = (int)TileType.Solid;
            }
            for (int y = 0; y < height; y++)
            {
                grid[y * width] = (int)TileType.Solid;
                grid[y * width + (width - 1)] = (int)TileType.Solid;
            }

            GridPos spawn = new GridPos(3, height - 3);
            GridPos goal = new GridPos(width - 4, height - 3);
            grid[goal.Ty * width + goal.Tx] = (int)TileType.Goal;

            return new LevelData
            {
                Version = 1,
                Id = "custom-new",
                Name = "新关卡",
                Subtitle = "Custom Stage",
                Width = width,
                Height = height,
                Grid = grid,
                Spawn = spawn,
                Goal = goal,
                Plates = new List<PlateDef>(),
                Gates = new List<GateDef>(),
                Crystals = new List<CrystalDef>(),
                Checkpoints = new List<CheckpointDef>(),
                Enemies = new List<EnemyDef>(),
                Boss = null,
                Hints = new List<HintDef>(),
                ParTimeSec = 30f,
            };
        }
    }
}
