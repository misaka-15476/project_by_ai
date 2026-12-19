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
        public ChallengeModifier Challenge;
        public bool Valid => Index >= 0 && Index < Count && (!Annex || Index < Count - 1)
            && Seconds >= 0 && !float.IsInfinity(Seconds) && Deaths >= 0 && Parries >= 0
            && Bounces >= 0 && Style >= 0 && Enum.IsDefined(typeof(ChallengeModifier), Challenge);
        private static readonly string[] SideRooms = { "aqueduct", "sync", "forge", "rift" };
        private string RoomId => Annex ? SideRooms[Index] : BuiltinLevels.BuiltinStages[Order[Index]].Id;
        public int Count => Order.Length;
        public float Seconds;
        public int Deaths;
        public int Parries;
        public int Bounces;
        public int Style;

        public LevelData BuildRoom()
        {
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

        public bool Advance(WorldView cleared)
        {
            if (!cleared.Cleared || Index + 1 >= Count ||
                cleared.Level.Id != RoomId) return false;
            Seconds += cleared.ElapsedSec;
            Deaths += cleared.DeathCount;
            Parries += cleared.ParryCount;
            Bounces += cleared.EchoBounceCount;
            Style += cleared.StylePoints;
            if (!Annex) Annex = true;
            else { Annex = false; Index++; }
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
            name: "终局：墨骸执行者",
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
