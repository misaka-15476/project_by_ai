# aqueduct · 雨巷引水桥 — 模块报告

## 1. 基本信息

- **模块 ID**：`aqueduct`（雨巷引水桥 — 双拱过水桥）
- **基线**：仓库当前工作区（`DotNetTests` 基线 `170` 通过 / `1` 失败 / 总计 `171`，唯一失败为既知 `CombatTests.ChapterRoute()` 在 `stage-1` 处因旧 `docs/playtest/route1.txt` 冲突；本机 `PATH` 无 `git`，已按串行约定直接在本工作区修改，未执行 git worktree / commit）
- **工作分支**：N/A（无 `git` 环境）
- **路线合同**：`stage-1` → **`aqueduct`** → `canal`（主线单向，房内折返，绕路离房前汇合）
- **改动文件**（严格限定本模块专属范围，未改动任何共享脚本/场景/其他模块/旧回放文件）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/aqueduct/Room.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/aqueduct/REPORT.md`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Map_aqueductTests.cs`

---

## 2. 空间分层与 ASCII 图

### 2.1 俯视路径、视线与失败出口说明

```text
[出生 S(3,11) · 延续来路平地, 零风险]
   │
   ├──(主线 · 上层桥面观察)──> [引阶 R10(8..11)] ──> [引阶 R8(12..15)] ──> [西拱桥面观景台 R07(16..28)]
   │                                                                           │  · 视线直通 lock(44,1..10)
   │                                                                           │  · 透过格栅(22..24,7)望见桥下晶球 charge-20
   │                                                                           ▼ (经中墩格栅 29..33 下穿)
   │                                                                    [中墩检查点 bridge-31(31,11)] <──┐
   │                                                                           │                         │
   └──(备选 · 桥下绕行补能)──> [西拱桥下渠道 R11] ──> [可选晶球 charge-20(22,10)] ───────────────────────┘
                                                                               │
                                                                               ▼
                                                                    [东拱桥腹压板 sluice(36..38,11)]
                                                                      · 透过东拱洞口直视闸门 lock(44,1..10)
                                                                      · 录踩板残影 (Q → 停留约 1~2s → Q)
                                                                               │
                                                                               ▼ (向左折返 · 经另一拱回桥面)
                                                                    [中墩回梯(29..33, R10 -> R07)]
                                                                               │
                                                                               ▼
                                                                    [东拱桥冠 R07(34..39)] ──> [格栅桥板 R08(40..42)] ──> [分水墩(43,8)]
                                                                                                                            │
                                                                               ┌────────────────────────────────────────────┴──┐
                                                                               │ (残影仍压住 sluice · lock 开启)                 │ (错拍 / 残影提前消失 · 闸关闭)
                                                                               ▼                                               ▼
                                                                    [门槛格栅(44,8) 穿过 lock(44,1..10)]            [无伤止步 x<44 · 0 死亡]
                                                                               │                                               │
                                                                               ▼                                               ▼ (在 40..42,8 按 ↓+跳)
                                                                    [东桥台 R08(45..49)] ──> [可选上台 R07(51..54), charge-52] [安全落回桥腹 / sluice 重录]
                                                                               │
                                                                               ▼ (下游回梯/出水阶)
                                                                    [R09(50..53)] ──> [R10(54..57)] ──> [出口安全台 · G(60,11) · 东指 canal]

失败出口 / 无伤回收：
1. 全房 0 尖刺、0 敌人、0 必死坑，属于纯粹的无敌教学房。
2. 任何时候从西拱桥面、中墩回梯或闸前格栅(40..42,8)失误掉落或下穿(↓+跳)，均安全落回实心渠道底板 R12，零死亡即可重试。
3. 错拍导致 lock 提前关闭时，玩家被挡在 x<44 的安全墩台上，在(40..42,8)按 ↓+跳 即可直落回桥腹重新录制残影。
```

### 2.2 侧视碰撞草图（64 × 14，`#` 实心，`=` 单向台，`G` 出口，字母/符号仅作标注）

```text
Col  0         1         2         3         4         5         6
     0123456789012345678901234567890123456789012345678901234567890123
R00  ################################################################
R01  #...........................................|..................#  <- 闸 lock(44,1..10) 顶部贴顶封口
R02  #...........................................|..................#
R03  #...........................................|..................#
R04  #...........................................|..................#
R05  #...........................................|..................#
R06  #...........................................|...*..............#  <- 可选 charge-52(52,6)
R07  #...............######===####=====######....|......====........#  <- 西拱观景(16..28), 中墩顶(29..33), 东拱冠(34..39), 上游高台(51..54)
R08  #...........====##.........##=====......===#=#####.............#  <- 引阶2(12..15), 西拱腋(16..17/27..28), 回梯中(29..33), 闸前格栅(40..42), 分水墩(43), 门槛格栅(44), 东桥台(45..49)
R09  #..........................................#.#####====.........#  <- 分水墩(43), 闸 lock(44,9), 东桥台(45..49), 下游回梯1(50..53)
R10  #.......====..........*.....=====..........#.#####....====.....#  <- 引阶1(8..11), 可选 charge-20(22,10), 回梯底(29..33), 下游回梯2(54..57)
R11  #..S......................C...PPP..........#######..........G..#  <- 出生 S(3,11), 检查点 C=bridge-31(31,11), 压板 PPP=sluice(36..38,11), 实心门槛(44,11), 出口 G(60,11)
R12  ################################################################
R13  ################################################################
```

> 注：以上草图中 `S`=`Spawn(3,11)`、`C`=`bridge-31(31,11)`、`P`=`sluice(36..38,11)`、`|`=`lock(44,1..10)`、`*`=`charge-20(22,10)` / `charge-52(52,6)`、`G`=`Goal(60,11)`；实际 `Room.cs` 逐列对齐，`x=44` 的 `R11` 为实心门槛 `#`，`R08` 为单向门槛格栅 `=`（开启时丝滑通行，关闭时与 `R00..R11` 严丝合缝零逃课缝）。

---

## 3. 机制、物理数值与关键迭代

- **尺寸与锚点**（严格保持合同）：
  - 尺寸：`64 × 14` 格；出生 `(3, 11)`；唯一出口 `(60, 11)`；
  - 压板：`sluice` `(36, 11)`，`WidthTiles = 3`（覆盖 `x = 36..38`，底面为实心 `R12`）；
  - 闸门：`lock` `(44, 1)`，`HeightTiles = 10`（覆盖 `R01..R10`，`PlateId = "sluice"`，`Inverted = false`）；
    - **关键修复**：拆分基线中 `HeightTiles = 11` **违反 `LevelValidator` 上限（`1..10`）**；现调整为 `HeightTiles = 10` 并将 `(44, 11)` 设为实心石门槛 `#`、`(44, 0)` 为实心顶 `#`，既 100% 通过 `LevelValidator`，又实现地板到顶棚无缝密封（零逃课缝）。
  - 检查点：`bridge-31` `(31, 11)`（位于双拱之间的中墩安全地面）；
  - 敌人：无；尖刺：`0` 个（严格遵守无敌教学、不强制死亡）；
  - 可选晶球：`charge-20` `(22, 10)`（西拱桥下绕行补能线），`charge-52` `(52, 6)`（下游出水高台可选补能）；
  - **ParTimeSec**：`28f` 秒；**Subtitle**：`"Double-Arch Aqueduct"`。
- **核心解法（双拱时序差教学）**：
  1. **桥面观察**：出生后沿 `R10 (8..11)` → `R8 (12..15)` → 西拱桥面 `R07 (16..28)` 观察全房。无风险看清桥下补能线、中墩检查点、桥腹压板与东侧闸门。
  2. **桥腹压板与看闸**：经中墩格栅 `(29..33)` 下至 `bridge-31(31,11)`，踏上 `sluice(36..38,11)`。从 `sluice` 透过东拱洞口直视 `lock(44, 1..7)`，视线零遮挡（`RaycastWorld` 已验证）。
  3. **录残影 + 沿另一拱回桥面过闸**：在 `sluice` 录制残影（回放 `N` 帧 + 静立保持 `300` 帧 = `2.5s + N/120`；停留 `1.0~2.0s` 即可获得 `3.5~4.5s` 开闸窗口），随即向左折返经中墩回梯 `(29..33)` **两跳上桥面**（实测满跳自 `R10` 可直接越过 `R08` 落至 `R07`），跑过东拱冠 `(34..39)` → 格栅 `(40..42, 8)` → 分水墩 `(43, 8)` → 门槛格栅 `(44, 8)` 穿过已开启的 `lock` 抵达东桥台，再沿下游回梯降至 `G(60, 11)`。
- **真实 120Hz 物理调试中发现并修复的关卡缺陷**：
  1. **1 格闸槽跌落 Bug**：初版 `(44, 8)` 留空 `.` 时，玩家奔跑越过 `(43, 8)` 后在 `x = 44` 内下坠 `0.12` 格（约 4px），被 `(45, 8)` 侧壁挡住并沿闸槽坠至 `(44, 11)`，随后关闸将其挤出至 `x = 42.69`。现将 `(44, 8)` 设为单向格栅门槛 `=`，彻底根治跌落卡人，开闸通行丝滑无阻。
  2. **中墩回梯节奏**：实测 `R10 → R07` 垂直差 `3.0` 格（满跳 `3.35` 格），两跳即可畅快登桥；`R08` 保留 `=` 作为容错落脚与小跳踏步，同时视觉上形成清晰的梯级读感。
- **材质延续与去向预告**：
  - 出生后前三个落点（`R12` 西侧石底 → `R10` 引阶 → `R08` 引阶）延续 `stage-1` 出口的冷雨石砌与亮边钢台；
  - 东侧出口安全台 `G(60,11)` 开放东向视野，并在提示语中明确预告水流东汇至 `canal`（暗渠泵站）。

---

## 4. 旧回放失效说明

- 仓库存在旧基准回放 `docs/playtest/route_aqueduct.txt`（共 `947` 行、约 `7.89s`，第 `128` 帧首次起跳）。
- 该回放面向旧拆分基线（全程 `R12` 平地、`x=12..13/23..25/52..54` 尖刺及不合法的 `HeightTiles=11` 闸门）。因本轮按 `TASK.md` 重构为双拱结构与安全门槛，旧回放不再适用。
- 按文件边界约定，本轮未修改 `docs/playtest/route_aqueduct.txt` 或 `CombatTests.cs`。

---

## 5. 可复现输入与自动测试结果

### 5.1 测试文件
`ChronoEchoUnity/Assets/Tests/EditMode/Map_aqueductTests.cs`（严格 C# 9.0，`namespace ChronoEcho.Tests`）

### 5.2 实测用例与跑图用时（纯 C# 120Hz `GameEngine` 真实输入模拟）

| 测试用例 | 验证内容 | 用时 | Tick 数 | 死亡数 | 强制等待 | 评级 / 关键输出 | 结果 |
|---|---|---|---|---|---|---|---|
| `StructureAnchorsAndSightlinesAreValid` | `LevelValidator`、64×14、出生/唯一出口、`sluice(36,11,w=3)`、`lock(44,1,h=10)`、`bridge-31(31,11)`、0 敌人/0 尖刺、独立 `Build()`、三条视线射线无遮挡 | — | — | — | 无 | 全部断言通过 | 通过 |
| `AntiCheeseCannotBypassClosedGateWithoutEcho` | 桥面跑/跳/冲刺撞闭闸、`(22..24,7)` `↓+跳` 下穿、不留残影踩板冲刺抢闸、双影 `Partner` 切换与 `V` 消影无软锁 | — | — | `0` | 无 | 全部阻断 `x < 44`，无软锁 | 通过 |
| `MainlineDoubleArchEchoRouteClearsStage` | 出生 → 引阶 → 西拱桥面观察 → 中墩下穿激活 `bridge-31` → `sluice` 录 `2.0s` 残影 → 中墩回梯上桥面 → 过开闸 → 下游回梯 → `G(60,11)`（不捡任何可选晶球） | `12.88s` | `1545` | `0` | `0s`（录残影 `2.0s` 为自主策略操作） | `Rank S`, `gateOpenSeen=True` | 通过 |
| `AlternateUnderBridgeBypassCollectsCrystalAndClearsStage` | 桥下绕行捡 `charge-20(22,10)` → 过闸 → 跳下游上台捡 `charge-52(52,6)` → `G(60,11)` | `12.81s` | `1537` | `0` | `0s` | `Rank S`，两颗可选晶球均拾取 | 通过 |
| `DeliberateMistimeFailureAndZeroDeathRecoveryClearsStage` | 激活 `bridge-31` → `sluice` 仅录 `12 tick (0.10s)` 短残影 → 徒步上桥抵闸前残影耗尽关闸（`blockedOnce=True`）→ `(40..42,8)` `↓+跳` 零死亡落回重录 `240 tick` → 通关 | `16.76s` | `2011` | `0` | `0s` | `Rank S`, `deaths=0` | 通过 |
| `MultiHzDeterminismMatches30_60_144Hz` | 420 tick 混合输入（跑/跳/左返/冲刺/残影/消影），30/60/144Hz 哈希严格一致 | — | `420` | — | 无 | `hash=0x55B8A5E8`, `p99=0.006ms` | 通过 |

### 5.3 全量测试结果
执行 `dotnet test E:\Entertainment\game\ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj --no-restore`：
- **通过**：`176` / `177`（原 `170` 项通过 + 本模块新增 `6` 项全部通过），跳过 `0`，耗时 `1 s`。
- **唯一失败项（预期中的既知旧回放冲突）**：`CombatTests.ChapterRoute()`
  - 错误：`stage stage-1, x=281.30554, deaths=2`（来源：旧 `docs/playtest/route1.txt` 与已更新的 `stage-1` 反向阶梯冲突，非本模块引入）。

---

## 6. 单模块打包与 `-checkModule` 验证

- **构建命令**：`powershell -ExecutionPolicy Bypass -File E:\Entertainment\game\tools\Build-Module.ps1 map aqueduct`
- **构建结果**：成功（退出码 `0`，耗时 `1m3s`）
- **试玩包路径**：`E:\Entertainment\game\Playtests\map-aqueduct.zip`
- **运行目录**：`E:\Entertainment\game\Playtests\map\aqueduct\2f2b3892a1534a828b26a96e4632b3a5\CHRONO-ECHO.exe`
- **`-checkModule` 启动验证**：
  - 退出码：`0`（耗时 `13s`）
  - 日志关键输出：`Module aqueduct running=True`（零 Error / Exception / Assert）
  - 实机截图：`E:\Entertainment\game\Playtests\map\aqueduct\2f2b3892a1534a828b26a96e4632b3a5\CHRONO-ECHO_Data\preview.png`（`827,320` 字节）
  - 截图目检结论：
    - HUD 显示 `1/5 雨巷引水桥`、`生命 3/3`、`冲刺就绪`、`死亡 0`；顶部提示条清晰展示“先上西拱桥面观察水闸 · 桥下绕行可补充冲刺”；
    - 西拱桥面实心砌体 `#`（含拱腋 `16..17,8` 与 `27..28,8`）与薄亮顶沿单向格栅 `=` 区分鲜明；
    - 桥下绕行补能晶球 `charge-20(22,10)` 醒目可见，引阶节奏与 `stage-1` 一脉相承；
    - 右侧 `sluice`、`lock`、下游回梯与 `G(60,11)` 位于出生镜头之外，需玩家向东推进进入视野（待总集成联测补拍入口/中段抉择/出口三连截图）。

---

## 7. 共享接口差距说明

本房核心双拱解谜、无伤回梯与反逃课均已通过现有共享机关完整实现，无玩法阻塞缺口。建议总集成后续跟进的最小项：

1. **旧回放更新**：`docs/playtest/route_aqueduct.txt`（及 `stage-1` 的 `route1.txt`）仍为旧基线录制，待总集成在串联验收时统一替换。
2. **动态水流与远景泵站层**：共享 `WorldPresenter.cs` 目前使用统一雨夜钟楼铁桥背景，未按房间 ID 渲染桥腹动态水流/排水口与出口右侧 `canal` 暗渠泵站远景剪影。
3. **跨房接口截图**：单房包仅包含 `aqueduct`，`stage-1` 出口 → `aqueduct` 入口及 `aqueduct` 出口 → `canal` 入口衔接截图需总集成验收时补拍。

---

## 8. 新增美术需求清单

> 本轮未调用网页版 Gemini。以下为可选的像素美术增强清单（统一东环冷雨石砌/铜管/暖灯色板，纯 `#FF00FF` 抠图底色）：

| 资源用途 | 建议尺寸 / 切图规格 | 参考色板 | `#FF00FF` 底色提示词 |
|---|---|---|---|
| **双拱砖石桥腹内衬与拱券边（增强 `R07..R08` 双拱读感）** | `192×64` 横排 3 段（左拱腋 / 拱顶 / 右拱腋，每段 `64×64`） | 冷湿青岩 `#465562`、拱沿受光 `#869BAA`、深青苔 `#2F4240` | `2D side-scroller pixel art weathered stone aqueduct arch underside trim kit with curved masonry voussoirs, damp moss seams and faint rain drips, East Ring industrial gothic palette, crisp pixel grid, solid #FF00FF magenta background` |
| **东向水流与排水口循环帧（引导玩家望向 `canal`）** | `128×32` 横排 4 帧（每帧 `32×32` 无缝循环水流/出水口泡沫） | 暗渠水 `#2B4B59`、白沫 `#B6D6DF`、铁锈口 `#6C4E3A` | `4-frame horizontal pixel art sprite sheet of rainwater flowing steadily rightward through a riveted iron culvert spout with crisp pale cyan foam highlights, side-view East Ring aesthetic, seamless loop, solid #FF00FF magenta background` |
| **下游回梯湿木钢梯装饰（强化 `(29..33)` 与 `(50..57)` 可回返语义）** | `96×32` 横排 3 段（`32×32` 顶沿对齐单向格栅板） | 湿钢板 `#5C7080`、亮顶沿 `#9DB7C9`、旧铜铆钉 `#A87B49` | `3-tile horizontal pixel art sheet of thin wet iron grate return platforms with side ladder brackets and subtle brass rivets, bright clear top walking edge, crisp pixel art, solid #FF00FF magenta background` |
| **出口远景暗渠泵站剪影（预告 `canal`）** | `512×320` 单张视差背景层（挂载于右端 `x=48..64` 外侧） | 雾蓝灰 `#3C515E`、暗铁泵楼 `#283640`、琥珀窗灯 `#E6B86E` | `2D side-scroller pixel art distant silhouette of an East Ring underground canal pump station with tall riveted pipes, waterwheel housing and warm amber grate windows shrouded in cool cyan rain mist, clean pixel grid, flat parallax layer, no characters` |

---

## R3 复验

- **源码版本**：当前工作区副本（本机 `PATH` 无 `git`，基于上节报告所述工作区，R3 仅改动 `aqueduct` 专属文件：`Room.cs`、`Map_aqueductTests.cs`、`route_aqueduct_R3.txt`、`REPORT.md`；未修改 `CameraRig2D.cs`、`GameBootstrap*.cs`、`WorldPresenter.cs`、`docs/playtest/*` 或其他地图）
- **保留合同**：`64×14` 格、出生 `(3,11)`、出口 `(60,11)`、压板 `sluice(36,11,w=3)`、闸门 `lock(44,1,h=10)`、检查点 `bridge-31(31,11)`、可选晶球 `charge-20(22,10)` 与 `charge-52(52,6)`、桥下绕行与失误回梯、`0` 敌人/`0` 尖刺均完整保留。

### 1. 真实摄像机参数与可视范围计算

参数来源（只读核查）：
- `Assets/Scenes/Main.unity`（第 `274`、`315` 行）及 `Assets/Scripts/Presentation/GameBootstrap.cs`（第 `163` 行）：`orthographicSize = 8.5f`，`halfH = 8.5` 格（总高 `17.0` 格；关卡高 `14 <= 17`，垂直居中 `cy = 7.0`）。
- `Assets/Scripts/Presentation/CameraRig2D.cs`（第 `13`、`153-181` 行）：`_lookAheadUnits = 2.2f`，按 `halfW = halfH * aspect` 计算，并在 `[halfW, levelW - halfW]` 内夹持（`levelW = 64`）。
  - **16:9**（`aspect = 16/9`）：`halfW = 15.11` 格，水平夹持区间 `[15.11, 48.89]`，视野总宽 `30.22` 格。
  - **4:3**（`aspect = 4/3`）：`halfW = 11.33` 格，水平夹持区间 `[11.33, 52.67]`，视野总宽 `22.67` 格。

| 玩家站位与朝向（前瞻） | 16:9 可视区间 `[leftX, rightX]` | 16:9 可见 `lock(44..45)`? | 4:3 可视区间 `[leftX, rightX]` | 4:3 可见 `lock(44..45)`? |
|---|---|---|---|---|
| **旧站位 `x=20.5`**, 朝右 `+2.2` | `[7.59, 37.81]` | **否**（差 `6.19` 格至 `44.0`） | `[11.37, 34.03]` | **否**（差 `9.97` 格至 `44.0`） |
| **旧站位 `x=20.5`**, 无前瞻 `0.0` | `[5.39, 35.61]` | **否**（差 `8.39` 格至 `44.0`） | `[9.17, 31.83]` | **否**（差 `12.17` 格至 `44.0`） |
| **旧站位 `x=20.5`**, 朝左 `-2.2` | `[3.19, 33.41]` | **否**（差 `10.59` 格至 `44.0`） | `[6.97, 29.63]` | **否**（差 `14.37` 格至 `44.0`） |
| **新锚点 `x=36.0`**, 朝右 `+2.2` | `[23.09, 53.31]` | **是**（右余量 `8.31` 格） | `[26.87, 49.53]` | **是**（右余量 `4.53` 格） |
| **新锚点 `x=36.0`**, 无前瞻 `0.0` | `[20.89, 51.11]` | **是**（右余量 `6.11` 格） | `[24.67, 47.33]` | **是**（右余量 `2.33` 格） |
| **新锚点 `x=36.0`**, 朝左 `-2.2` | `[18.69, 48.91]` | **是**（右余量 `3.91` 格） | `[22.47, 45.13]` | **是**（右余量 `0.13` 格） |

> 补充说明：按 `GameBootstrap.NearbyHint` 触发公式（`dx² + 0.35·dy² < 42`），将观察提示移至 `(36, 6)` 后，为避免上层观察提示覆盖下层铜板提示，踩板提示同步微调至 `sluice` 左沿 `(36, 11)`；实测站在 `sluice(37.5, 11.2)` 时铜板提示距 `2.26` 显著优于观察提示距 `11.71`。

### 2. 提示改动前后对比

| 序号 | 改动前（坐标与文案） | 改动后（坐标与文案） | 变更原因 |
|---|---|---|---|
| 1 | `(5, 11)` 先上西拱桥面观察水闸 · 桥下绕行可补充冲刺 | `(5, 11)` 先沿西拱桥面向东走 · 桥下绕行可补充冲刺 | 修正措辞，避免暗示西拱处已能直接看见闸门 |
| 2 | `(20, 6)` 透过拱洞看清东侧水闸 · 经中墩下至桥腹 | `(36, 6)` 观察右侧闸门 · 下至桥腹踩板留影，经回梯过闸 | `x=20.5` 在 16:9 / 4:3 下均看不到 `x=44` 闸门；移至东拱桥冠 `x=36` 与闸门全列同屏可见，并串联「观察右侧闸门→踩板留影→经回梯过闸」 |
| 3 | `(34, 11)` 在铜板录一道残影 · 沿中墩回梯上桥面过闸 | `(36, 11)` 在铜板录一道残影 · 沿中墩回梯上桥面过闸 | 与 `sluice(36..38,11)` 对齐，防止被 `(36,6)` 观察提示抢占 |
| 4 | `(56, 11)` 水流向东汇入暗渠泵站 · 前往 canal | `(56, 11)` 水流向东汇入暗渠泵站 · 循水流继续前行 | 移除内部英文房间 ID `canal`，保留自然中文地标「暗渠泵站」 |

### 3. 预期、实测与首个分歧帧

- **相对 R3 修改前的物理/哈希分歧**：**无分歧**（本次仅改动 `HintDef` 坐标与文案，未修改网格、机关或实体）。
- **相对旧基准回放 `docs/playtest/route_aqueduct.txt`（`947` 行）的复测**：
  - 预期（旧平地基线）：通关。
  - 实测（当前双拱安全布局）：`cleared=False`、`deaths=0`、`firstJumpTick=127`（文件第 `128` 行，`x=11.17`），至 tick `694` 抵达并止步于新分水墩 `x=43` 前（玩家左沿 `42.38`、中心 `42.69`），至第 `947` 帧仍滞留 `x=42.69`（`gateOpen=False`）。旧回放仍属于历史平地结构，未修改共享 `docs/playtest/route_aqueduct.txt`。
- **新候选回放 `route_aqueduct_R3.txt`**：
  - 路径：`ChronoEchoUnity/Assets/Scripts/Core/Maps/aqueduct/route_aqueduct_R3.txt`（注明 `# start_room: aqueduct`，共 `1545` 帧输入，`12.88s`）。
  - 验证结果：按原始 `JumpHeld` 与按 `CombatTests.ChapterRoute` 口径（`JumpHeld=true` 跳过 `#` 注释行）双口径回放均 `cleared=True`、`ticks=1545`、`deaths=0`、`rank=S`。
  - 提示时间线实测：`t=[1..131]` 入口提示 → `t=[437..501]` 观察提示 → `t=[502..999]` 铜板提示 → `t=[1043..1267]` 桥面观察/过闸提示（`t=[1000..1042]` 经 `y≈8.5` 跳跃过渡）→ `t=[1387..1545]` 暗渠泵站出口提示。

### 4. 加锁自动测试结果（`Map_aqueductTests`）

执行加锁 `dotnet test --no-restore --filter "FullyQualifiedName~Map_aqueductTests" --verbosity normal`：
- **测试总数**：`7` / **通过**：`7` / **失败**：`0` / **跳过**：`0`（总时间 `1.1031 s`）。
  - `StructureAnchorsAndSightlinesAreValid` — 通过
  - `AntiCheeseCannotBypassClosedGateWithoutEcho` — 通过
  - `HintsExcludeInternalIdsAndObservationIsCoVisibleWithGate`（新增：校验无 `canal` 等内部 ID、`x=20.5` 在 16:9/4:3 下不可见 `x=44`、新锚点 `x=36` 在 16:9/4:3 与 `+2.2/0/-2.2` 前瞻下全列 `[44,45]` 同屏可见、视线无遮挡及 `NearbyHint` 归属正确） — 通过
  - `MainlineDoubleArchEchoRouteClearsStage` — 通过（`ticks=1545, sec=12.88s, deaths=0, gateOpenSeen=True, rank=S`）
  - `AlternateUnderBridgeBypassCollectsCrystalAndClearsStage` — 通过（`ticks=1537, sec=12.81s, deaths=0, rank=S`）
  - `DeliberateMistimeFailureAndZeroDeathRecoveryClearsStage` — 通过（`ticks=2011, sec=16.76s, deaths=0, blockedOnce=True, rank=S`）
  - `MultiHzDeterminismMatches30_60_144Hz` — 通过（`hash=0x1e84efb8, p99=0.004ms, ticks=420`；注：上节历史记录 `0x55B8A5E8` 为共享代码早期版本哈希）

### 5. 未实测项与证据位置

- **待实机截图验证**：按 R3 协作约定，本轮未调用 Unity `Build-Module.ps1`。**待主代理统一实机 16:9 / 4:3 截图验证**（建议重点复拍：`x=36` 东拱桥冠观察提示与 `lock(44,1..10)` 同屏帧、`sluice` 踩板提示帧、出口无 `canal` 提示帧）。
- **证据位置**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/aqueduct/Room.cs`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Map_aqueductTests.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/aqueduct/route_aqueduct_R3.txt`
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/aqueduct/REPORT.md`


### R3 正式回放已合入

已剔除注释并核对 docs/playtest/route_aqueduct.txt 的 1545 帧。19 室章节测试与 Windows 自动通关均通过。详见 docs/R3_INTEGRATION.md。
1280×720 和 960×720 均实拍桥冠、铜板与出口。桥冠 x=36.13 时闸门右边缘分别位于屏宽的 72.1% 和 79.4%。最快路线在 x≈31 提前下桥，观察提示出现时可能尚未看到闸门。
