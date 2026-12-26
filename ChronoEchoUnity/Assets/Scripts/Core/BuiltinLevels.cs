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
        public static GridPos CacheAnchor(int route) => MapLibrary.Copper(route);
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
        public string Detour="";
        public string RoomId => OldCity.Side(Detour) ? Detour : Trial ? Trials[Index] : Extension > 0 ? Routes[2*Index+Extension-1] : Annex ? SideRooms[Index] : BuiltinLevels.BuiltinStages[Order[Index]].Id;
        public int Count => Order.Length;
        public float Seconds;
        public int Deaths;
        public int Parries;
        public int Bounces;
        public int Style;

        public LevelData BuildRoom() => MapLibrary.Build(RoomId);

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
                new EnemyDef { Id = "s1-t1", SingleShot = true, Kind = EnemyKind.Turret, Tx = 49, Ty = 11, Facing = -1 },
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
                new EnemyDef { Id = "s2-t1", SingleShot = true, Kind = EnemyKind.Turret, Tx = 32, Ty = 14, Facing = -1 },
                new EnemyDef { Id = "s2-t2", SingleShot = true, Kind = EnemyKind.Turret, Tx = 41, Ty = 14, Facing = -1 },
                new EnemyDef { Id = "s2-t3", SingleShot = true, Kind = EnemyKind.Turret, Tx = 51, Ty = 9, Facing = -1 },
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
                new EnemyDef { Id = "s3-t1", SingleShot = true, Kind = EnemyKind.Turret, Tx = 20, Ty = 11, Facing = -1 },
                new EnemyDef { Id = "s3-e2", Kind = EnemyKind.Stalker, Tx = 30, Ty = 14, PatrolRange = 4, Facing = -1 },
                new EnemyDef { Id = "s3-t2", SingleShot = true, Kind = EnemyKind.Turret, Tx = 35, Ty = 7, Facing = -1 },
                new EnemyDef { Id = "s3-e3", Kind = EnemyKind.Shield, Tx = 55, Ty = 11, PatrolRange = 2, Facing = -1 },
                new EnemyDef { Id = "s3-t3", SingleShot = true, Kind = EnemyKind.Turret, Tx = 59, Ty = 8, Facing = -1 },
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
                new EnemyDef { Id = "gun", SingleShot = true, Kind = EnemyKind.Turret, Tx = 45, Ty = 10, Facing = -1 },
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

        public static LevelData TrialRoom(int zone) => MapLibrary.Build(ChapterRun.Trials[zone]);

        public static LevelData HuntYard()
        {
            var room=CreateBlankEditableLevel(32);
            room.Id="hunt-yard";
            room.Name="巡猎演练";
            room.Enemies.Add(new EnemyDef{Id="yard-hunter",Kind=EnemyKind.Stalker,Tx=16,Ty=11,PatrolRange=3});
            for(int x=7;x<=13;x++) room.Grid[10*room.Width+x]=(int)TileType.OneWay;
            for(int x=19;x<=25;x++) room.Grid[9*room.Width+x]=(int)TileType.OneWay;
            room.Hints.Add(new HintDef{Tx=4,Ty=11,Text="F2 查看决策 · R 重试 · 试试引它上平台"});
            return room;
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

        public static LevelData Home() => MapLibrary.Build("prologue-home");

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
