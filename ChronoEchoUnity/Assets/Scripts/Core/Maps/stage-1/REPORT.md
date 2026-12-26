# stage-1 · 墨境初醒 — 模块报告

## 1. 基本信息

- **模块 ID**：`stage-1`（墨境初醒 — 反向阶梯）
- **基线**：仓库当前工作区拆分基线（`DotNetTests` 原 `164` 项全通过；本机 `PATH` 未安装 `git`，已按串行约定直接在本工作区修改，未执行 git worktree / commit）
- **工作分支**：N/A（无 `git` 环境）
- **路线合同**：`prologue-home` → **`stage-1`** → `aqueduct`（主线单向，房内折返，绕路离房前汇合）
- **`BuiltinLevels.cs` 核对**：旧独立挑战 `stage-1` 保持原始定义不变（`DeterminismTests` 仍校验原版）；`ChapterRun` 通过 `MapLibrary.Build("stage-1")` 读取本房 `Room.cs`。
- **改动文件**（严格限定本模块专属范围，未改动任何共享脚本/场景/其他模块/旧回放文件）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-1/Room.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-1/REPORT.md`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Map_stage_1Tests.cs`

---

## 2. 空间分层与 ASCII 图

### 2.1 俯视路径、视线与失败出口说明

```text
[低处出生 S(3,14)] ──(平地观察，零风险)──> [踏脚台(12..15,13)] ──> [观景岭(17..20,12)]
                                                                   │  · 望见高处检查点 s1-cp1(31,8)
                                                                   │  · 宽沟 21..27 + 高差 3 格，直跳不可达
                                                                   ▼ (向左折返 · 反向阶梯)
                                              [R1(11..14,10)] <────┘
                                                    │
                                                    ▼
                                              [R2(5..8,8)] ──> [屋檐西端(2..14,6)] ──> [石檐起跳台(15..19,6)]
                                                                                          │ · 视线直通出口 G(53,11)
                                                                                          │ · 跳+冲刺越沟 20..27
                                                                                          │ · 可选晶球 s1-c1(23,6)
                                                                                          ▼
                                              [检查点高台 s1-cp1(31,8), x=28..35, y=9]  <──┘
                                                · 距炮塔 >= 458px > 射程 420px（教学起跳处绝对安全）
                                                │
                         ┌──────────────────────┴───────────────────────┐
                         │ (主线 · 教学跳与掩体首炮)                       │ (备选 · 雨檐无伤绕炮短线)
                         ▼                                              ▼
               [跨沟 36..39 (尖刺坑)]                          [踏板(32..35,7)] ──> [雨檐桥(38..43,5)]
                         │                                                               │
                         ▼                                                               ▼
               [落地掩体区(40..42,12)]                         [实心防弹雨檐(44..51,5)]  · 可选 s1-c2(47,3)
               · 首炮在空中起跳段触发锁定                        · 彻底遮挡炮塔仰视射线 (0 发射)
               · 落地后由石垛掩体(43,10..11)挡下                                          │
                         │                                                               │
                         ▼ (越过掩体 / 斩击弹反)                                          ▼ (无伤直落炮塔身后)
               [炮塔 s1-t1(49,11, Facing=-1)] ──> [出口 G(53,11) · 远望引水桥拱 aqueduct] <┘

失败出口 / 回收：
1. 反向阶梯与踏板全部为单向木台 `=`，失误漏跳或下穿（↓+跳）安全落回左侧实心地面 `R15 (x=1..20)`。
2. 中央深沟 `x=21..27, y=16` 为尖刺失败区 `^^^^^^^`；未激活检查点前死亡回出生点 `(3,14)`。
3. 教学跳沟 `x=36..39, y=16` 为尖刺失败区 `^^^^`；激活 `s1-cp1(31,8)` 后死亡固定复活在 `(31,8)`，可重选主线或雨檐绕炮。
```

### 2.2 侧视碰撞草图（56 × 18，`#` 实心，`=` 单向台，`^` 尖刺，`G` 出口，字母/星号仅作标注）

```text
Col  0         1         2         3         4         5
     01234567890123456789012345678901234567890123456789012345
R00  ########################################################
R01  #......................................................#
R02  #......................................................#
R03  #...............................................*......#  <- 可选 s1-c2(47,3)
R04  #......................................................#
R05  #.....................................======########...#  <- 雨檐捷径(38..43 =, 44..51 # 挡炮塔仰射)
R06  #.=============#####...*...............................#  <- 屋檐走道(2..14 =), 石檐起跳台(15..19 #), s1-c1(23,6)
R07  #...............................====...................#  <- 捷径踏板(32..35 =)
R08  #....====.......................C......................#  <- R2(5..8 =), 检查点 s1-cp1(31,8)
R09  #...........................########...................#  <- 检查点高台(28..35 #)
R10  #..........====.............########.......#...........#  <- R1(11..14 =), 掩体垛上部(43,10)
R11  #...........................########.......#...T...G.#  <- 掩体垛下部(43,11), 炮塔 s1-t1(49,11), 出口 G(53,11)
R12  #................####.......########....################  <- 观景岭(17..20 #), 战斗与出口高台(39..54->40..54 #)
R13  #...........====.####.......########....################  <- 首跳踏板(12..15 =)
R14  #..S.............####.......########....################  <- 出生点 S(3,14)
R15  #####################.......########....################
R16  #####################^^^^^^^########^^^^################  <- 中央沟尖刺(21..27), 教学跳沟尖刺(36..39)
R17  ########################################################
```

> 注：以上草图中 `S`=`Spawn(3,14)`、`C`=`s1-cp1(31,8)`、`T`=`s1-t1(49,11)`、`*`=`s1-c1(23,6)` / `s1-c2(47,3)`、`G`=`Goal(53,11)`，实际 `Room.cs` 逐字符一致（`R12..R15` 右侧实心自 `x=40` 至 `x=54` 共 15 列 + 右外墙 `x=55`）。

---

## 3. 机制、物理数值与设计要点

- **尺寸与锚点**（严格保持合同）：`56 × 18` 格，出生 `(3, 14)`，唯一出口 `(53, 11)`，检查点 `s1-cp1 (31, 8)`，敌人 `s1-t1 (49, 11)`（`EnemyKind.Turret`，`Facing = -1`），无压板、无闸。
- **核心解法（反向阶梯）**：
  1. **低处出生与观测**：出生 `(3,14)` 至观景岭 `(17..20,12)` 全程零危险；透过观景岭与石檐之间的开阔窗口望见高处检查点 `s1-cp1(31,8)`，直跳/冲刺无法越过 `x=21..27` 宽沟与 `3` 格高差（实测 `AntiCheeseDropThroughEchoAndCancelWork` 已验证）。
  2. **中层折返（左返登梯）**：从观景岭 `(17..20,12)` 转身向左攀登反向阶梯 `R1(11..14,10)` → `R2(5..8,8)` → `屋檐西端(2..14,6)`，每阶垂直差严格 `2` 格（满跳高 `3.35` 格，余量充足）。
  3. **屋檐冲刺越沟**：沿 `R06 (2..19, 6)` 向东奔跑，从石檐起跳台 `(15..19, 6)` 一眼望穿全房直达 `G(53,11)`；起跳 + 向右冲刺越过中央深沟 `x=20..27` 落在检查点高台 `s1-cp1(31,8)`（可选晶球 `s1-c1(23,6)` 提供额外冲刺刷新，非必捡）。
- **炮塔首炮与掩体实测设计**（`EnemyEntity`：`TurretRange = 420px (13.125 格)`，`TurretChargeTicks = 78 (0.65s)`，锁定前 66 tick，`TurretBoltSpeed = 320px/s`）：
  - **教学起跳处安全**：`s1-cp1` 高台右沿 `(35, 8)` 距 `s1-t1(49.5, 11.5)` 为 `√(14² + 3²) × 32 = 458.2px > 420px`。实测站在起跳边缘停留 `240` tick（2 秒）期间，`s1-t1` 全程保持 `idle`，零充能、零发射、零受击。
  - **首炮瞄准落地后的掩体**：玩家从 `(35, 9)` 跃过 `x=36..39` 沟壑时，空中弧线短暂越过掩体 `(43, 10..11)` 触发 `s1-t1` 充能；落入掩体后方安全区 `(40..42, 12)` 后，炮塔追踪锁定并射出首炮。实测首炮飞行至 `minBulletX = 1415.3px` 时直接撞毁在掩体石垛右沿（`coverLeft = 1376.0px`，石垛覆盖 `1376..1408px`），玩家在 `x=1309.9px` 处保持 `3/3` 满血。
  - **关键迭代记录**：
    - 初版将雨檐捷径放在 `R06 (y=6)` 时，教学跳按住跳跃会误登雨檐；现上移至 `R05 (y=5)` 并配合踏板 `R07 (32..35, 7)`，使常规教学跳与雨檐捷径互不误触。
    - 初版教学跳沟仅 `3` 格（`36..38`），纯平走不跳即可靠边缘跨至 `x=39`；现扩为 `4` 格（`36..39`），不跳必落入尖刺触发检查点复活。
    - 实心雨檐右端由 `x=52` 收至 `x=51`，既保证 `s1-t1` 仰视射线仍被 `(51,5)` 实心格完全遮挡（`shotsOnEave = 0`），又使奔跑下落自然落入 `G(53,11)`。
- **材质延续与去向预告**：
  - 前三个落点（出生平地 → `R13` 踏板 → `R12` 观景岭）延续低处石/木稳固落脚节奏；
  - 最后一个安全高台（`R05` 实心雨檐与 `G(53,11)` 东侧出口）开放东向视野，预告 `aqueduct` 双拱雨巷引水桥。
- **Hints（6 条）**：覆盖观测出口、左返登梯、屋檐冲刺、检查点安全/绕炮、掩体首炮与弹反、引水桥去向。
- **ParTimeSec**：`28f` 秒；**Subtitle**：`"Ink Awakening"`。

---

## 4. 可复现输入与自动测试结果

### 4.1 测试文件
`ChronoEchoUnity/Assets/Tests/EditMode/Map_stage_1Tests.cs`（严格 C# 9.0，`namespace ChronoEcho.Tests`）

### 4.2 实测用例与跑图用时（纯 C# 120Hz `GameEngine` 真实输入模拟）

| 测试用例 | 路径 / 验证内容 | 用时 | Tick 数 | 死亡数 | 强制等待 | HP / 关键输出 | 结果 |
|---|---|---|---|---|---|---|---|
| `StructureAndAnchorsAreValid` | `LevelValidator`、56×18、出生/唯一出口、`s1-cp1(31,8)`、`s1-t1(49,11, Facing=-1)`、独立 `Build()`、三条视线射线、起跳边缘距炮塔 > 420px、旧 `BuiltinLevels` 未被改动 | — | — | — | 无 | 全部断言通过 | 通过 |
| `MainlineReverseStaircaseRouteClearsStage` | 出生 → `R13` 踏板 → 观景岭 → 左返 `R1`/`R2` → 屋檐冲刺越沟 → `s1-cp1` → 教学跳落掩体 → 越过掩体与炮塔 → `G(53,11)` | `11.41s` | `1369` | `0` | `0s` | `3/3`，远低于 Par `28s` | 通过 |
| `AlternateRainEaveNoDamageBypassReachesGoal` | 主线至 `s1-cp1` → 踏板 `(32..35,7)` → 雨檐 `(38..51,5)` 越过炮塔头顶直落 `G(53,11)` | `11.99s` | `1439` | `0` | `0s` | `3/3`，`shotsOnEave=0` | 通过 |
| `TeachingJumpIsSafeAndFirstShotHitsCover` | 在 `(35.15,8)` 静站 240 tick → `s1-t1` 全程 `idle` 零发射；随后执行教学跳落入掩体后方 → 炮塔空中起跳段充能，首炮撞毁于 `(43,10..11)` | — | — | `0` | — | `shots=1`, `minBulletX=1415.3px`, `coverLeft=1376.0px`, `playerX=1309.9px`, `hp=3/3` | 通过 |
| `AntiCheeseDropThroughEchoAndCancelWork` | `↓+跳` 下穿 `R13` 踏板回地面、录制/召唤残影 + `V` 消影正常、观景岭直跳+冲刺无法逃课登上 `s1-cp1` 顶面 | — | — | `0` | — | 全部断言通过 | 通过 |
| `DeliberateFailureAndCheckpointRecoveryClearsStage` | 激活 `s1-cp1` 后故意右走坠入尖刺坑 `(36..39,16)` 死亡，验证复活在 `s1-cp1(31,8)` 而非出生点，随后经雨檐绕炮抵达 `G(53,11)` | `13.79s` | `1655` | `1` | `0s` | 复活坐标误差 `< 0.7` 格，通关 `3/3` | 通过 |
| `MultiHzDeterminismMatches30_60_144Hz` | 360 tick 混合输入（跑/跳/左返/冲刺/斩击/残影/消影），30/60/144Hz 严格一致 | — | `360` | — | 无 | `hash=0xd1eae99f`, `p99=0.005ms` | 通过 |

### 4.3 全量测试结果
执行 `dotnet test E:\Entertainment\game\ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj --no-restore`：
- **通过**：`170` / `171`（原 `164` 项中 `163` 项通过 + 新增 `7` 项全部通过），跳过 `0`，耗时 `562 ms`。
- **唯一失败项（预期中的旧回放失效）**：`CombatTests.ChapterRoute()`
  - 错误：`stage stage-1, x=281.30554, deaths=2`
  - 原因：该测试回放的是旧拆分基线录制文件 `docs/playtest/route1.txt`（共 868 行、7.23s，面向旧版 `x=9..10, y=14` 尖刺与 `x=24` 贴墙竖井）。本房已按 `TASK.md` 重构为「反向阶梯」结构，旧 `route1.txt` 不再匹配；受文件边界限制，本轮未修改 `docs/playtest/route1.txt` 或 `CombatTests.cs`。
  - 处理建议：请总集成使用 `Map_stage_1Tests.MainlineReverseStaircaseRouteClearsStage` 生成的新输入序列（约 1369 tick，11.41s）或 `AlternateRainEaveNoDamageBypassReachesGoal`（约 1439 tick，11.99s）更新 `docs/playtest/route1.txt` 并重新验收 `ChapterRoute()`。

---

## 5. 单模块打包与 `-checkModule` 验证

- **构建命令**：`powershell -ExecutionPolicy Bypass -File E:\Entertainment\game\tools\Build-Module.ps1 map stage-1`
- **构建结果**：成功（退出码 `0`，耗时 `44s`）
- **试玩包路径**：`E:\Entertainment\game\Playtests\map-stage-1.zip`
- **运行目录**：`E:\Entertainment\game\Playtests\map\stage-1\335600cad1fe4213829d7c32f28e5f44\CHRONO-ECHO.exe`
- **`-checkModule` 启动验证**：
  - 退出码：`0`（耗时 `12s`）
  - 日志关键输出：`Module stage-1 running=True`（零 Error / Exception / Warning）
  - 实机截图：`E:\Entertainment\game\Playtests\map\stage-1\335600cad1fe4213829d7c32f28e5f44\CHRONO-ECHO_Data\preview.png`（859,773 字节）
  - 截图目检结论：
    - 左侧出生点 `(3,14)` 视野开阔，前方平地安全，`R13` 踏板与 `R12` 观景岭引导视线向上折返；
    - 反向阶梯单向台 `=`（细亮顶沿蓝灰板）与实心石砌 `#`（厚重方砖墙、石檐起跳台、检查点高台）区分极其清晰；
    - 中央沟尖刺 `^^^^^^^` 与悬空晶球 `s1-c1(23,6)` 位于醒目位置，一眼可读出「从石檐向右冲刺越沟」的意图；
    - 背景钟楼、铁桥与雨夜色调符合东环气质；`s1-t1` 与出口 `G(53,11)` 位于右半幅镜头外（随玩家前进进入视野）。

---

## 6. 共享接口差距说明

当前 `stage-1` 反向阶梯主线、雨檐无伤绕炮、教学起跳安全保护、掩体挡首炮与检查点复活均可独立完整运行，无核心玩法阻塞性缺口。待总集成处理的最小项目如下：

1. **旧章节回放更新**：`docs/playtest/route1.txt`（及 `DotNetTests/bin/.../Routes/route1.txt` 拷贝）仍为拆分基线录制，导致 `CombatTests.ChapterRoute()` 在 `stage-1` 处失效。需由总集成根据本房新版路线导出并替换 `route1.txt`（`BuiltinLevels.cs` 旧独立挑战未受影响）。
2. **远景引水桥双拱预告层**：当前共享 `WorldPresenter.cs` 背景为统一雨夜钟楼铁桥，未按房间 ID 在右端出口 `G(53,11)` 外侧绘制 `aqueduct` 专属双拱过水桥远景剪影。
3. **入口与出口房间过渡截图**：本单房包只包含 `stage-1`，`prologue-home` 出口衔接与 `aqueduct` 入口衔接由总集成统一拍图验收。

---

## 7. 新增美术需求清单

> 本轮未调用网页版 Gemini。以下为建议后续单发生成的像素美术资源（统一东环冷雨石砌/暖灯色板，纯 `#FF00FF` 抠图底色）：

| 资源用途 | 建议尺寸 / 切图规格 | 参考色板 | `#FF00FF` 底色提示词 |
|---|---|---|---|
| **出口远景双拱引水桥剪影（预告 `aqueduct`）** | `640×384` 单张分层背景（挂载于右端 `x=40..56` 远景） | 雾蓝灰 `#4A606E`、冷雨石 `#354550`、微亮灯带 `#E0B46C` | `2D side-scroller pixel art distant background silhouette of a massive weathered stone double-arch aqueduct bridge disappearing into cool cyan rain mist, tiny glowing amber bridge lanterns along the top span, muted East Ring industrial gothic palette, clean pixel grid, no characters, flat parallax layer` |
| **反向阶梯木檐与防弹石雨檐（区分教学踏板与掩体）** | `128×32` 横排 4 段（`32×32`，顶沿对齐，含瓦檐滴水细节） | 青灰石瓦 `#4E5E6C`、湿冷铁边 `#7D93A3`、暗青苔 `#344643` | `4-tile horizontal pixel art platform sheet of wet East Ring slate roof eaves and heavy stone battlement ledges with faint rain drips and iron brackets, crisp bright walkable top edge, clear visual contrast between thin one-way wooden steps and thick solid stone eaves, solid #FF00FF magenta background` |
| **掩体石垛（`(43,10..11)` 挡首炮视觉地标）** | `32×64` 单张（两格高，顶部带轻微弹痕与铜铆钉） | 灰岩 `#5A6570`、受光顶边 `#8FA1B0`、旧铜钉 `#9C7244` | `2D pixel art waist-to-head-high sturdy stone parapet cover block with bolted dark brass corner plates and subtle scorch chip mark from deflected energy bolt on its right face, rainy gothic industrial palette, crisp pixel art, solid #FF00FF magenta background` |
| **反向折返指路石灯（观景岭与石檐地标）** | `64×64` 横排 2 帧（每帧 `32×64`，微弱雨夜暖光呼吸） | 铁黑柱 `#2D353C`、暖琥珀芯 `#F2C16B`、光晕 `#FFE5A6` | `2-frame horizontal pixel art sprite sheet of a small hanging wrought-iron street signpost lantern pointing left with a warm amber flame pulsing softly inside wet glass, subtle East Ring aesthetic, crisp pixel art, solid #FF00FF magenta background` |
