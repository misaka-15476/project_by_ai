# canal · 暗渠泵站 — 模块报告

## 1. 基本信息

- **模块 ID**：`canal`（暗渠泵站 — 竖井环泵）
- **基线**：仓库当前工作区（`DotNetTests` 基线 `179` 通过 / `1` 失败 / 总计 `180`，唯一失败为既知 `CombatTests.ChapterRoute()` 在 `stage-1` 处因旧 `docs/playtest/route1.txt` 冲突；本机 `PATH` 无 `git`，已按串行约定直接在本工作区修改，未执行 git worktree / commit）
- **工作分支**：N/A（无 `git` 环境）
- **路线合同**：`aqueduct` → **`canal`** → `roofs`（主线单向，房内折返，绕路离房前汇合）
- **改动文件**（严格限定本模块专属范围，未改动任何共享脚本/场景/其他模块/旧回放文件）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/canal/Room.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/canal/REPORT.md`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Map_canalTests.cs`

---

## 2. 空间分层与 ASCII 图

### 2.1 俯视路径、视线与失败出口说明

```text
                        ┌────────────── 上层检修环 (R04..R07 · 可选收集线) ──────────────┐
                        │  R09(11..16 =) -> R07(16..20 =) -> 斩开封板 Copper(21,5)      │
                        │  -> 拾取泵工手记(23,5..6) -> 东向检修天桥 R07(31..38 =) + lift26 │
                        └──────────────────────────────┬────────────────────────────────┘
                                                       ▼ (下穿回中层)
[出生 S(3,11) · 延续来路石底, 零风险]
   │
   └──> [陈伯 Chen(6,12) 剧情 briefings · 零尖刺]
           │
           ▼
   [中层格栅观景台 R12(15..29 =)] ──(主线跳过暗阀与铜片 · 直行)──────────────────┐
           │                                                                      │
           │ (视线穿透 R12 格栅直看 Valve(22,18)、盾卫 sluice-guard、炮塔 sluice-watch)  │
           ▼ (↓+跳 沿西侧井 15..18 或东侧井 26..29 下降)                            │
   ┌──────────────────────── 底层阀坑 (R13..R18 · x=15..29 · 积水区) ──────────────┐ │
   │  西侧井落点(15..18,17) ── [实心掩体 # (19,17) 挡住炮塔平低线]                  │ │
   │       │  · 主动选择 ①：在掩体旁弹反 sluice-watch(28,15) 炮弹破局               │ │
   │       │  · 主动选择 ②：沿中层回梯/东侧井(26..29) 下绕至盾卫背后破盾清炮塔      │ │
   │       ▼                                                                      │ │
   │  [可选剧情阀 Valve(22,18) · 可放弃] ──> 经西/东侧井两段单向台(R16->R14->R12)返回 │ │
   └──────────────────────────────────────────────────────────────┬───────────────┘ │
                                                                  ▼                 ▼
                                                     [中层控制甲板 R12(30..50 #)]
                                                       · 压板 valve0(40..42,11) · 视线直通 seal0(51,1..10)
                                                       · 录制残影(Q → 2s → Q) + 检查点 rest44(44,11)
                                                                  │
                                                                  ▼ (越过门槛 # (51,11) 穿过开启的 seal0)
                                                     [水压泄洪廊 (x=52..91 · 衔接 roofs)]
                                                       · 泵坑1 ^^^(57..59,11) + 上方管桥 R08(56..63 =) + lift56
                                                       · 检查点 rest72(72,11)
                                                       · 泵坑2 ^^^(76..78,11) + 爬升屋檐阶 R09(77..81 =) / R07(84..89 =) + lift79
                                                       · 出口安全台 · G(92,11) · 东向预告 roofs（雨幕屋脊）

失败出口 / 无伤回收：
1. 底层阀坑 west landing(15..18,17) 受实心掩体 #(19,17) 保护，阻断炮塔 sluice-watch(28,15) 对西井口的直射火力，不会下井即死。
2. 阀坑西侧井(15..18)与东侧井(26..29)均按 2 格等距单向格栅(R16/R14/R12)布置，玩家随时可放弃救援阀 Valve(22,18) 并安全爬回中层。
3. 错拍导致 seal0 提前闭合时，玩家被无伤挡在 x<51 的安全甲板上，随时回 valve0(40..42,11) 重录残影。
4. 闸后泵坑 ^^^(57..59,11) 与 ^^^(76..78,11) 死亡后分别在检查点 rest44(44,11) / rest72(72,11) 复活恢复。
```

### 2.2 侧视碰撞草图（96 × 20，`#` 实心，`=` 单向台，`^` 尖刺，`G` 出口，字母/符号仅作标注）

```text
Col  0         1         2         3         4         5         6         7         8         9
     012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345
R00  ################################################################################################
R01  #..................................................|..........................................##  <- 闸 seal0(51,1..10)
R02  #..................................................|..........................................##
R03  #..................................................|..........................................##
R04  #................############......................|..........................................##  <- 铜片室顶棚(17..28 #)
R05  #....................C......#......................|..........................................##  <- 铜片封板 Copper(21,5..6), 背墙 x=28 #
R06  #....................C......#..*...................|............*.......................*.....##  <- lift26(34,6), lift56(64,6), lift79(87,6)
R07  #...............=====########..========............|...................................======.##  <- 检修环 16..20 '=', 实心室底 21..28 '#', 东天桥 31..38 '=', 屋脊预阶 84..89 '='
R08  #..................................................|...========...............................##  <- 泄洪管桥 56..63 '='
R09  #..........======..................................|.........................=====............##  <- 上环梯 11..16 '=', 屋脊预阶 77..81 '='
R10  #..................................................|..........................................##
R11  #..S..k.................................PPP.R......#.....^^^...........R...^^^.............G..##  <- S(3,11), Chen(6,12), PPP=valve0(40..42), rest44, 门槛#(51,11), ^^^57..59, rest72, ^^^76..78, G(92,11)
R12  ###############===============##################################################################  <- 竖井格栅 15..29 '='
R13  ###############...............##################################################################
R14  ###############====.......====##################################################################  <- 侧井格栅 15..18 '=', 26..29 '='
R15  ###############............T..##################################################################  <- 炮塔 sluice-watch(28,15)
R16  ###############====.......====##################################################################  <- 侧井格栅 15..18 '=', 26..29 '='
R17  ###############...#..v..E.....##################################################################  <- 掩体#(19,17), 暗阀 Valve(22,18), 盾卫 sluice-guard(25,17)
R18  ################################################################################################
R19  ################################################################################################
```

> 注：实际 `Room.cs` 中 `Copper` 严格位于列 `21`（行 `5..6`）；`^^^` 精确位于 `57..59` 与 `76..78`；`R09` 东侧屋脊预阶位于 `77..81`（实测跳过第二个泵坑后可直接落上该屋檐阶并流向 `G(92,11)`）。

---

## 3. 机制、关键数值与相比基线的核心改进

- **尺寸与锚点（100% 保持合同）**：
  - 尺寸：`96 × 20` 格（严格满足 `EastRingTests.VerticalRooms` 断言）；
  - 出生：`(3, 11)`；唯一出口：`(92, 11)`；
  - 剧情锚点：`Chen(6, 12)`、`Valve(22, 18)`（均实心站底、净空无遮挡；`Valve(22, 18)` 恰好位于 `GameBootstrap.EastRing.cs` 渲染的积水层 `x=15..30, R16..R18` 正中）；
  - 压板：`valve0(40, 11)`，`WidthTiles = 3`（覆盖 `x=40..42`，坐落于实心 `R12`）；
  - 闸门：`seal0(51, 1)`，**`HeightTiles = 10`**（覆盖 `R01..R10`，`PlateId = "valve0"`，`Inverted = false`）；
    - **关键修复**：拆分基线中 `HeightTiles = 11` **违反 `LevelValidator` 上限（`1..10`）**；现改为 `HeightTiles = 10` 并以 `(51, 11)` 实心门槛 `#` + `(51, 0)` 实心顶棚 `#` 严密闭合，零逃课缝且 100% 通过 `LevelValidator`。
  - 检查点：`rest44(44, 11)`、`rest72(72, 11)`（均位于实心 `R12` 安全区）；
  - 敌人：`sluice-guard(25, 17)`（`EnemyKind.Shield`，`PatrolRange = 2`，`Facing = -1`）、`sluice-watch(28, 15)`（`EnemyKind.Turret`，`PatrolRange = 2`，`Facing = -1`）；
  - 铜片封板：`Room_canal.Copper => new GridPos(21, 5)`（`MapLibrary.Copper(0)` 与 `ChapterRun.CacheAnchor(0)` 同步指向）。
- **ParTimeSec**：`55f` 秒；**Subtitle**：`"Pump Shaft Loop"`。
- **核心设计改进（相对拆分基线）**：
  1. **消除入口无意义尖刺**：移除基线中紧贴 `Chen(6,12)` 的 `x=10..12` 尖刺，确保前三个落点延续 `aqueduct` 的冷雨石砌与无风险观察体验。
  2. **增设底层阀坑战术掩体 `#(19, 17)`**：基线坑底无任何遮挡，炮塔 `sluice-watch` 与盾卫 `sluice-guard` 构成不可避弹幕死角。现于西井落点与阀门之间放置 1 格高实心挡水墩 `#(19, 17)`：经 `Physics2D.RaycastWorld` 实测可完全阻挡 `sluice-watch(28.5, 15.5)` 射向西井落点 `(17.5, 17.5)` 的炮弹，玩家可从容选择**主动弹反**或**沿侧井下绕背击盾卫**。
  3. **封闭铜片室底部防逃课**：基线中铜片室 `R07(21..28)` 为单向格栅 `=`，存在从下方直接跳入绕过封板的漏洞。现将 `R07(21..28)` 改为实心 `#`、配合顶棚 `R04(17..28 #)` 与背墙 `(28, 5..6 #)`，确保必须从左侧 `(16..20, 7)` 斩开 `Copper(21,5)` 才能拾取可选手记；并在东侧延伸 `R07(31..38 =)` 检修天桥（配 `lift26`），形成完整的上层环线。
  4. **闸后泄洪廊衔接 `roofs`**：将闸后单调平地重塑为两段泵坑泄洪区与渐升屋檐阶（`R08(56..63 =)` 管桥、`R09(77..81 =)` / `R07(84..89 =)` 屋脊预阶 + `lift56`/`lift79`），最后一个安全台开放东向视野预告 `roofs`（雨幕屋脊）。

---

## 4. 旧回放失效说明

- 仓库存在旧基准回放 `docs/playtest/route_canal.txt`（共 `1779` 行、约 `14.83s`，第 `0` 帧输入 `1,0,0,0,1,0,0,0`）。
- 该回放录制于旧拆分基线（`HeightTiles = 11` 违规闸门、入口 `x=10..12` 尖刺、无实心门槛 `(51,11)`、无阀坑掩体 `#(19,17)`、铜片室底为 `=`）。因本轮按 `TASK.md` 重构并修复了合法性与立体环路，旧回放不再适用。
- 按文件边界约定，本轮未修改 `docs/playtest/route_canal.txt`。

---

## 5. 可复现输入与自动测试结果

### 5.1 测试文件
`ChronoEchoUnity/Assets/Tests/EditMode/Map_canalTests.cs`（严格 C# 9.0，`namespace ChronoEcho.Tests`；使用公共 API `MapLibrary.Copper(0)` 与 `ChapterRun.CacheAnchor(0)` 避免 Unity asmdef 对 `internal Room_canal` 的可见性冲突）。

### 5.2 实测用例与跑图用时（纯 C# 120Hz `GameEngine` 真实输入模拟）

| 测试用例 | 验证内容 | 用时 | Tick 数 | 死亡数 | 强制等待 | 评级 / 关键输出 | 结果 |
|---|---|---|---|---|---|---|---|
| `StructureAnchorsAndSightlinesAreValid` | `LevelValidator`、96×20、出生/唯一出口、`Chen(6,12)`/`Valve(22,18)` 净空、`valve0`/`seal0(h=10)`/`rest44`/`rest72`、敌人、`Copper(21,5)` 同步与密封、3 条射线（格栅看阀/压板看闸/掩体挡炮） | — | — | — | 无 | 全部断言通过 | 通过 |
| `AntiCheeseCannotBypassClosedGateWithoutEcho` | 闭闸硬冲/跳/冲刺阻断；不录残影踩 `valve0` 后跳+冲刺抢闸阻断 | — | — | `0` | 无 | 严格阻断于 `x < 51` | 通过 |
| `MainlineSkipValveAndCopperClearsStage` | 出生 → `Chen(6,12)` → 跳过暗阀与铜片走中层格栅 → `valve0` 录 `2.0s` 残影 → 越门槛 `(51,11)` 过开闸 `seal0` → 跳泵坑1 → 激活 `rest72` → 跳泵坑2 落上屋檐阶 → `G(92,11)` | `13.82s` | `1659` | `0` | `0s`（录残影 `2.0s` 为自主策略） | `Rank S`, `gateOpen=True`, `memTaken=False` | 通过 |
| `ValvePitLoopIsEnterableAndEscapableToMidDeck` | 西侧井 `↓+跳` 三段下降至掩体后 → 越掩体进入 `Valve(22,18)` 交互圈 → 撤回西侧井经 `R16 -> R14 -> R12` 安全爬回中层格栅 | — | — | `0` | 无 | `escaped=True`, `x=17.41`, `footY=12.00`, `hp=2` | 通过 |
| `UpperRingCopperVaultOpensAndGrantsRelicThenClears` | 经 `R09 -> R07` 登检修环 → 斩开 `Copper(21,5)` 封板 → 拾取可选手记 (`MemoryTaken=True`) → 下穿回中层并完成主线通关 | `15.99s` | `1919` | `0` | `0s` | `Rank S`, `memTaken=True`, `deaths=0` | 通过 |
| `DeliberateSpikeFailureRespawnsAtCheckpointAndClears` | 激活 `rest44` 并过闸 → 故意走入泵坑1 `^^^(57..59,11)` 致死 → 等待 `rest44` 复活 → 重录残影过闸并通关 | `19.08s` | `2290` | `1` | `0s` | `Rank A`, `deaths=1`, 复活点验证通过 | 通过 |
| `MultiHzDeterminismMatches30_60_144Hz` | 480 tick 混合输入（跑/跳/斩/冲刺/残影/消影），30/60/144Hz 哈希严格一致 | — | `480` | — | 无 | `hash=0x2d23585b`, `p99=0.007ms` | 通过 |

### 5.3 全量测试结果
执行 `dotnet test E:\Entertainment\game\ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj --no-restore`：
- **通过**：`186` / `187`（原 `179` 项通过 + 本模块新增 `7` 项全部通过），跳过 `0`，耗时 `605 ms`。
- **唯一失败项（既知旧回放冲突）**：`CombatTests.ChapterRoute()`
  - 错误：`stage stage-1, x=281.30554, deaths=2`（来源：旧 `docs/playtest/route1.txt` 与已更新的 `stage-1` 冲突，非本模块引入）。

---

## 6. 单模块打包与 `-checkModule` 验证

- **构建命令**：`powershell -ExecutionPolicy Bypass -File E:\Entertainment\game\tools\Build-Module.ps1 map canal`
- **构建结果**：成功（退出码 `0`，耗时 `35s`；前一次尝试因工作区另一临时文件 `ZZ_ExploreTests.cs` 报错中断，清理后重跑即成功，本模块源码与测试均零编译错误）
- **试玩包路径**：`E:\Entertainment\game\Playtests\map-canal.zip`
- **运行目录**：`E:\Entertainment\game\Playtests\map\canal\df0829fa5420429ea9857ee89b07059e\CHRONO-ECHO.exe`
- **`-checkModule` 启动验证**：
  - 退出码：`0`（耗时 `12s`）
  - 日志关键输出：`Module canal running=True`（零 Error / Exception / Assert）
  - 实机截图：`E:\Entertainment\game\Playtests\map\canal\df0829fa5420429ea9857ee89b07059e\CHRONO-ECHO_Data\preview.png`（`858,006` 字节）
  - 截图目检结论：
    - HUD 清晰显示 `1/5 暗渠泵站`、`生命 3/3`、`冲刺就绪`、`E 录制残影`、`F 冻结 100%`、`记忆 0/10`、`Enter / L3 · 调查 / 交谈`；
    - 出生台延续 `aqueduct` 冷雨青灰石砌材质，玩家与陈伯 `Chen(6,12)` 站在无风险平地，入口视觉层次清晰；
    - 右上方上层检修环 `Copper(21,5)` 铜木封板与后方宝箱/记忆齿轮构图清楚，封板紧贴实心顶棚与实心室底；
    - 右下方底层阀坑半透明蓝色积水层与 `Valve(22,18)` 铜轮、`sluice-guard(25,17)` 盾卫、`sluice-watch(28,15)` 炮塔、实心掩体 `#(19,17)` 以及双侧井 `=` 阶梯在首帧即可完整读出三层竖井环路；
    - 轻微共有 UI 观察：右上角 `Tab / View 行程日志 · 01` 文字在首帧略微压过铜片室内的悬浮记忆齿轮图标（属共享 HUD 排版，不影响游玩判定）。

---

## 7. 共享接口差距说明

本房核心三层竖井环泵、可放弃暗阀、掩体博弈与反逃课均已通过现有共享机关完整实现，无玩法阻塞缺口。建议总集成后续跟进项：

1. **旧回放更新**：`docs/playtest/route_canal.txt`（以及 `stage-1` 的 `route1.txt`）仍为旧基线录制，待总集成在串联验收时统一替换。
2. **右上 HUD 与高处记忆齿轮重叠微调**：共享 `GameBootstrap` 中 `Tab / View 行程日志 · 01` 提示字样在 `canal` 出生镜头处轻微压过铜片室记忆齿轮，建议统一调整 HUD 边距或底板透明度。
3. **动态水压与屋脊远景层**：共享 `WorldPresenter.cs` 目前使用统一雨夜背景，建议在 `canal` 出口东侧挂载通往 `roofs` 的锯齿屋脊剪影与泄洪喷水粒子。
4. **跨房接口截图**：单房包仅含 `canal`，`aqueduct` 出口 → `canal` 入口 及 `canal` 出口 → `roofs` 入口 的衔接截图与人工实玩三连截图（入口/关键抉择/出口）待总集成联测补拍。

---

## 8. 新增美术需求清单

> 本轮未调用网页版 Gemini。以下为可选的像素美术增强清单（统一东环冷雨石砌/黄铜管线/琥珀灯色板，纯 `#FF00FF` 抠图底色）：

| 资源用途 | 建议尺寸 / 切图规格 | 参考色板 | `#FF00FF` 底色提示词 |
|---|---|---|---|
| **竖井双侧检修格栅与防滑爬梯装饰（强化 `R14/R16` 可上下往返语义）** | `96×32` 横排 3 段（`32×32` 顶沿对齐单向钢格栅板） | 湿钢 `#5A6E7D`、亮顶沿 `#A3BDCE`、黄铜铆钉 `#B5844A` | `3-tile horizontal pixel art sheet of wet industrial iron pump-shaft grate platforms with vertical ladder brackets and brass rivets, bright clear top walking edge, crisp pixel art, East Ring palette, solid #FF00FF magenta background` |
| **底层阀坑实心挡水掩体墩（美化 `#(19,17)` 掩体）** | `32×32` 单张方块（含顶部斜切倒角与湿润水渍） | 混凝土青灰 `#4A5966`、受光顶边 `#8FA4B2`、暗水痕 `#2B4652` | `2D side-scroller pixel art reinforced concrete flood-baffle cover block with chamfered top edge, brass bolt plate and damp waterline stains at base, crisp pixel grid, East Ring palette, solid #FF00FF magenta background` |
| **暗渠水压泄洪喷口循环帧（强化 `R08` 管桥与东向出水）** | `128×32` 横排 4 帧（`32×32` 无缝循环水流喷涌） | 暗渠水 `#2B4B59`、高压白沫 `#C4E0E8`、锈铁喷嘴 `#704E38` | `4-frame horizontal pixel art sprite sheet of pressurized rainwater jetting rightward from a riveted cast-iron sluice pipe with crisp pale cyan foam spray, seamless loop, East Ring aesthetic, solid #FF00FF magenta background` |
| **出口远景雨幕屋脊剪影（预告 `roofs`）** | `512×320` 单张视差背景层（挂载于右端 `x=76..96` 外侧） | 雾蓝灰 `#3C515E`、湿瓦暗檐 `#26333D`、暖窗灯 `#E6B86E` | `2D side-scroller pixel art distant silhouette of rain-slicked East Ring sawtooth slate rooftops with chimneys, iron zipline pylons and warm amber attic windows fading into cool cyan mist, clean pixel grid, flat parallax layer, no characters` |

---

## R3 复验

### R3.1 源码版本与改动范围

- **源码版本**：当前工作区副本（`PATH` 无 `git` 命令；按 R3 联调约束仅执行引导小修，未运行 Unity `Build-Module.ps1` 或网页版 Gemini）。
- **允许范围改动**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/canal/Room.cs`（仅调整 `Hints` 中第 45、46 行文案；**所有地形行、碰撞、`Copper(21,5)`、敌人、检查点、压板、闸门、`lift26`/`lift56`/`lift79` 几何零改动**）
  - `ChronoEchoUnity/Assets/Tests/EditMode/Map_canalTests.cs`（保留原有 7 项测试且未删减/降低断言，新增 3 项：`HintsHaveNoInternalRoomIdsAndWarnAboutValveNoReturn`、`PostGateHighAndLowRoutesPacingComparison`、`RouteCanalR3FileReplaysAndClears`）
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/canal/route_canal_R3.txt`（新建，首行注明起始房间 `canal`、`seed=0xC4E02026`、`hz=120` 与 8 列 CSV 格式）
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/canal/REPORT.md`（末尾追加本节，保留原内容）
- **严禁改动核对**：`GameBootstrap.EastRing.cs`（仅只读核查）、共享脚本、`docs/playtest/*` 及其他地图均未修改。

### R3.2 提示文案修改前后对比与全量房间 ID 检查

| 提示坐标 `(Tx, Ty)` | 修改前 | 修改后 | 字符数（上限 80） | 内部房间 ID 泄露 |
|---|---|---|---|---|
| `(15, 10)` | `透过格栅看清下层暗阀 · ↓+跳 沿侧井下降` | 未改 | `21` | 无 |
| `(17, 6)` | `检修环藏着泵工手记 · 斩开铜片封板` | 未改 | `18` | 无 |
| `(21, 16)` | `借掩体挡炮 · 弹反炮弹或经东井绕背破盾` | 未改 | `19` | 无 |
| `(38, 10)` | `在铜板录残影再越门槛过闸 · 过闸不可回返` | `铜板录残影越门槛过闸 · 过闸后无法返回处理下层暗阀` | `25` | 无 |
| `(82, 10)` | `水压出口通往雨幕屋脊 · 前往 roofs` | `水压出口通往雨幕屋脊 · 前往上层屋脊` | `19` | 无（已移除 `roofs`） |

- 已由 `HintsHaveNoInternalRoomIdsAndWarnAboutValveNoReturn` 对全部 25 个内部房间 ID（`prologue-home`、`aqueduct`、`canal`、`roofs`、`sluice-run`、`sync`、`stacks`、`pendulums`、`counterpoint`、`forge`、`casting`、`knight`、`red-shift`、`rift`、`shards`、`mirror`、`skyline`、`stairs`、`vestry`、`resonance`、`stage-1`..`stage-5`）做大小写不敏感整词正则校验，**零泄露**，且通过 `LevelValidator.ValidateLevel`。

### R3.3 过闸前阀门不可回返提醒核对（只读检查 `GameBootstrap.EastRing.cs`）

- **`Chen(6,12)`（`GameBootstrap.EastRing.cs:28`）**：`"陈伯：下层暗阀能救北岸的人。全开会泡掉粮仓，半开还得等港口接应。过了闸就回不来了。"` — **已明确提醒「过了闸就回不来了」**。
- **`Valve(22,18)`（`GameBootstrap.EastRing.cs:29`）**：`"东渠止回阀 · 开度将保持到中环接手。"`，选项 `"全开分洪|半开保粮"` — 状态说明清晰，无需改动共享脚本。
- **闸前 `HintDef(38,10)`（`Room.cs:45`）**：原句 `"在铜板录残影再越门槛过闸 · 过闸不可回返"` 仅说明过闸不可回返，未直白点出下层暗阀；现已补强为 `"铜板录残影越门槛过闸 · 过闸后无法返回处理下层暗阀"`，即使玩家跳过 `Chen(6,12)` 也能在 `valve0(40,11)`/`seal0(51,1)` 前收到直白提醒。

### R3.4 `x52..x92` 双路线节奏实测对比（120Hz，自过闸落点 `x=54.27` 起测）

| 指标 | 高路（`R08` 管桥 → `lift56` → `R09` → `R07` → `lift79` → `G`） | 低路（泵坑地面 `R12` 越 `^^^57..59` / `^^^76..78` 直冲 → `G`） |
|---|---|---|
| 起止横坐标 | `x=54.27 → 92.94` | `x=54.27 → 91.73` |
| 用时（ticks / 秒） | **`562` ticks / `4.68s`** | **`576` ticks / `4.80s`**（慢 `14` ticks / `0.12s`） |
| 跳跃次数 | `4`（登 `R08`、短跳摘 `lift56`、登 `R09`、登 `R07`） | `2`（越 `^^^57..59`、越 `^^^76..78`） |
| 冲刺次数 | `3`（`R12→R08` 跳+右上冲、`lift56` 后右冲、`lift79` 后右冲） | `1`（越 `^^^76..78` 低跳+水平冲刺避开 `R09`） |
| 晶球拾取 | `lift56`、`lift79`（`2/2`，均刷新冲刺） | `none`（`0/2`） |
| 途经平台 | `R08=True`、`R09=True`、`R07=True` | `R08=False`、`R09=False`、`R07=False`（全程 `R12`） |
| 停顿 / 停留 ticks | `0` ticks（`none`） | `0` ticks（`none`） |
| `rest72(72,11)` 激活 | `True`（`lift56` 后右冲落点 `x=69.48`，在 `rest72` 左侧，顺势激活） | `True`（必经 `x=72..73`） |
| 失误惩罚（`^^^57..59`） | 复活回 **`rest44(44,11)`**，距坑位约 `14` 格，**须重录残影再过闸** | 同高路 |
| 失误惩罚（`^^^76..78`） | `rest72` 激活后复活回 **`rest72(72,11)`**（`x=72.50`），距坑位仅 `4.5` 格，无需重过闸 | 同高路 |
| 死亡数 / 通关 / 评级 | `0` / `True` / `Rank S` | `0` / `True` / `Rank S` |

**节奏差异与设计观察**（按 R3 约定本轮未改碰撞）：
1. **操作密度与回报合理**：高路多 `2` 跳 + `2` 冲刺，借 `lift56`/`lift79` 两枚晶球刷新冲刺换取净提速 **`0.12s`（14 ticks）** 与连续空中机动；低路操作最简（`2` 跳 `1` 冲刺）贴地稳冲，耗时仅多 `0.12s`。
2. **`R12 → R08` 高差 4 格需跳+右上冲刺**：实测从 `x=55.2` 纯满跳无法登上 `R08(56..63)`，未及台面即落向 `^^^57..59`；若后续轮次希望低操作也能上管桥，可考虑微调 `R08` 高度或西缘预踏台，本轮保持碰撞不变。
3. **`lift56` 落点与 `rest72` 安全缓冲**：自 `R08` `x=62.6` 短跳摘 `lift56(64,6)` 后水平冲刺稳定落在 `x=69.48`，位于 `rest72(72,11)` 左侧（`passedRest72BeforeLanding=False`），不会意外跳过检查点。

### R3.5 候选路线、旧回放复现与首个分歧帧

- **新建候选路线**：`ChronoEchoUnity/Assets/Scripts/Core/Maps/canal/route_canal_R3.txt`
  - 首行元数据：`# start_room=canal seed=0xC4E02026 hz=120 format=MoveX,MoveY,JumpPressed,DashPressed,SlashPressed,EchoPressed,Freeze,AttackHeld (JumpHeld=true during ChapterRoute replay)`
  - 行数：`1660` 行（1 行注释头 + `1659` 帧输入）
  - `RouteCanalR3FileReplaysAndClears` 实测（`ChapterRoute` 语义，`JumpHeld=true`）：`cleared=True`, `steps=1659`, `sec=13.82s`, `deaths=0`, `x=91.70`, `rank=S`。
- **旧回放 `docs/playtest/route_canal.txt` 复现（只读）与首个分歧帧**：
  - 预期：通关到达 `G(92,11)`；
  - 实测：`lines=1779`, `cleared=False`, `endTick=1779`, `endX=50.69`, `maxX=51.66`, `deaths=0`, `firstGateOpenTick=586`, `gateOpen=0.00`（结束时闸已闭合）, `mem=False`；
  - **首个输入分歧帧**：**`tick 0`**（旧回放 `1,0,0,0,1,0,0,0`，每 24 帧附带 `SlashPressed=1`；新 `route_canal_R3.txt` 为 `1,0,0,0,0,0,0,0`）；
  - 行为阻塞点：旧回放在无残影压板情况下于 `tick 586` 短暂触开 `seal0` 后被门槛 `(51,11)` 与闭合闸门阻挡在 `endX=50.69`（峰值 `maxX=51.66`），无法通关。

### R3.6 `dotnet test` 实测结果（加锁执行）

执行 `--filter "FullyQualifiedName~Map_canalTests"`：
- **结果**：`10 / 10` 全部通过（失败 `0`，跳过 `0`，总时间 `1.7442s`）。
- 关键输出：
  - `HintsHaveNoInternalRoomIdsAndWarnAboutValveNoReturn` — 通过
  - `PostGateHighAndLowRoutesPacingComparison` — 通过（高路 `562t / 4.68s` vs 低路 `576t / 4.80s`，`sump2RespawnX=72.50`）
  - `RouteCanalR3FileReplaysAndClears` — 通过（`1659` 帧 / `13.82s` / `0` 死）
  - `MultiHzDeterminismMatches30_60_144Hz` — 通过（`hash=0x4198e0c0`, `p99=0.009ms`, `480` ticks；注：与旧报告 `0x2d23585b` 的差异源于 R2 敌人/核心共享逻辑演进，本轮未改核心物理与敌人逻辑，30/60/144Hz 严格一致）
  - 其余 6 项原有用例（结构锚点与射线、防逃课闭闸阻断、主线跳过可选通关、底层阀坑往返、上层铜片室拾取通关、尖刺死亡复活恢复）全部保持通过。

### R3.7 剩余问题与证据位置

- **待总集成处理项**：
  1. `docs/playtest/route_canal.txt` 仍为旧基线录制，待总集成验收时用 `route_canal_R3.txt`（需注意跳过 `#` 注释头）替换正式回放。
  2. 实机截图（出口提示文案效果、`canal → roofs` 衔接）与单房包更新待总集成统一执行；本轮按约束未调用 `Build-Module.ps1`。
  3. `R12 → R08` 高差 4 格需跳+右上冲刺，当前与 `lift56` 组合节奏成立；若后续希望更低门槛登桥，可在碰撞调整轮次再评估。
- **证据位置**：
  - `E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\canal\Room.cs`
  - `E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\canal\route_canal_R3.txt`
  - `E:\Entertainment\game\ChronoEchoUnity\Assets\Tests\EditMode\Map_canalTests.cs`
  - `E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\canal\REPORT.md`


### R3 正式回放已合入

已剔除注释并核对 docs/playtest/route_canal.txt 的 1659 帧。19 室章节测试与 Windows 自动通关均通过。详见 docs/R3_INTEGRATION.md。
