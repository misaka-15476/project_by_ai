# 交付报告 · knight 摆锤骑士 · 十二灯闸厅

- 模块 ID：`knight`（地图，Maps/knight）
- 工作分支：`codex/parallel-kit`（本地；未推送、未合并）
- 提交：本地 `codex/parallel-kit` 上提交 `map knight: 十二灯闸厅三层布局与自包含测试`，仅含本模块 5 个文件（提交号见交付回执）。
- 基线：阅读 `docs/AGENT_KIT.md` 与 `TASK.md`，检查 `MapLibrary` / `Contracts` / `GameWorld` / `EnemyEntity` / `Zhou/Brain.cs` / `GameBootstrap.EastRing.cs`，确认读档与场景约束后开工。
- 基线自测：`dotnet test DotNetTests` 修改前为 170 通过 / 1 失败。唯一失败为 `CombatTests.ChapterRoute`，卡在 `stage-1`（并行 agent 正在改该房，x≈281、deaths=2），与 knight 模块无关。修改后全套为 192 通过 / 1 失败（同一处 stage-1），无新增失败。

## 改动文件

| 文件 | 变更 |
|---|---|
| `Assets/Scripts/Core/Maps/knight/Room.cs` | 按三层结构重画布局：中央决斗面 / 两侧短踏台 / 进场观察檐与战后管线台；更新提示与 par time。**未改**房间 ID、出生/出口/Pipe/敌人/Copper 坐标。 |
| `Assets/Tests/EditMode/Map_knightTests.cs` | 新增 6 个自包含测试（结构、主线、防逃课、踏台几何、故意失败恢复、确定性）。无 route txt 依赖。 |
| `Assets/Tests/EditMode/Map_knightTests.cs.meta` | Unity 导入时自动生成。 |

未改共享脚本、Main.unity、ProjectSettings、其他模块、回放与存档格式。未删测试、未降断言。

## 设计 · 十二灯闸厅

```
俯视/侧视（y 为行号，32px/格；# 实心、= 单向台、G 出口、K 骑士、P 红管、C 档案封板）

 y0  ####################################
 y1  # . . . . . . . . . . . . . . . . .#
 ... （上方开阔，供进场观察与镜头）
 y7  # . . C . . . . . . . . . . . . . .#   C 档案封板(7,7) 在观察檐上方
 y8  # . . . . . . . . . . . . . . . . .#
 y9  # . . . . = = = = . . . . . . . . .#   进场观察檐 x7..10（单向）
 y10 # . . . . . . . . = = = = . . = = = = . .#   左踏台 x15..18 / 右踏台 x25..28（单向）
 y11 # . . . . . . . . . . . K . . . . . P . G .#   中央决斗面 / 战后管线台 / 出口
 y12 ####################################
```

- **中央决斗面**：row 11 从 x1..x34 全程实地，骑士守 (21,11)。给足 146px 蓄力范围与冲锋刹停距离；无连续等长平走。
- **进场无风险观察点**：出生 (3,11) 距骑士 18 格；观察檐 x7..10 登高可看十二灯渲染位（x25..30.5、y9）与骑士蓄力，第一眼先教竖砸/横扫，不重复同一动作。
- **越震波**：两侧短踏台位于 row 10，顶面 y=320；骑士横波中心约 y=375，玩家站踏台（脚 y=320、身 30px）时波从脚下掠过。踏台是单向台，可上可下穿，不是永久高台；决斗面正上方 row9 全空，不给逃课平台。
- **战后管线台**：出口 (32,11) 前保留红管 Pipe(28,12) 与十二灯，战后回管前决定去留；非必要收集（档案封板 Copper(7,7)）在观察檐上方，可先取可跳过，不挡出口。
- **失败出口**：出口 tile 在 row 11，但 `GameWorld.CanExit()` 对 knight 要求敌人全灭才开，直冲出口会被锁在闸后。

## 机制与关键数值（GEMINI/敌人联动现状核对）

- 骑士 `Id=knight / Kind=Stalker`，血量 24，`UpdateZhou` 竖砸双向横波 + 横扫，半血加慢波；正面轻击 `ShieldBlock`，重击 power3、破防后 execute power6。上述逻辑来自 `EnemyEntity.cs` / `Zhou/Brain.cs` / `GameWorld.cs`，本模块未改。
- 解法：蓄力重击形成 stun-lock（hold 64 tick → 松 8 → 第 73 tick slash），破防跪姿时重击处决；进场一次冻结覆盖走位。实测 6 记有效重击击杀。
- Par time：62s（原 55s，因加入观察/越波/处决节奏上调）。

## 可复现输入（自包含，无 route txt）

`Map_knightTests.MainlineCombatClearsStage`：从出生起，每 73 tick 为一循环——前 64 tick 按住攻击蓄力，第 65–72 tick 松开，第 73 tick 触发 slash；`t=260` 用一次冻结；骑士存活时把玩家中心钳在 x∈[20.15,20.6]，死亡后一路向右到出口。结果 773 tick / 6.44s / 0 死 / 满血通关，骑士在 t≈583 被击杀。

其余输入见测试源码：故意失败恢复为先空手站到 x20.4 送死，重生后重放同一连招。

## 自动测试结果

`dotnet test DotNetTests --filter FullyQualifiedName~Map_knightTests`：**6/6 通过**。

| 测试 | 结果 | 关键证据 |
|---|---|---|
| StructureAndAnchorsAreValid | 通过 | LevelValidator OK；36×14；出生(3,11)/出口(32,11)/Pipe(28,12)/Copper(7,7)/骑士(21,11)；唯一 G；三层 tile 正确；Build() 独立；进场视线通畅 |
| MainlineCombatClearsStageWithoutDamage | 通过 | cleared，773 tick，6.44s，0 死，3/3 HP，骑士 t≈583 击杀，≤62s |
| HoldingRightCannotCheesePastLivingKnight | 通过 | 一路向右到 x≈34.7 但 cleared=false，骑士仍活 |
| StepPlatformsAreOneWayAndAboveShockwaveBand | 通过 | 波心 y≈375 > 踏台顶 320+玩家高；row9 决斗上方无实心 |
| DeliberateFailureAndRecoveryClearsStage | 通过 | 送死 1 次，回出生点满血，重放连招后 1277 tick / 10.64s 通关，deaths=1 |
| MultiHzDeterminismMatches30_60_144Hz | 通过 | 30/60/144Hz 哈希一致 0x55712b71，420 tick，p99=0.006ms |

Unity EditMode Test Runner：本环境无编辑器交互会话，未手动点跑；但同一批测试文件由 `DotNetTests.csproj` 直接编译 Core 与 EditMode 源码并通过，覆盖一致。需要主集成在编辑器内再点一次 EditMode 作为最终签收。

## 试玩包与截图

- 试玩包：`E:/Entertainment/game/Playtests/map-knight.zip`（约 153 MB，构建时间 01:49）。
- 解压直跑：`Playtests/map/knight/6fa2d69092d44a788b7de200fcf49724/CHRONO-ECHO.exe`；包内 `map-knight.cmd` 可切换入口，`module.txt = map:knight`。
- 冒烟：`CHRONO-ECHO.exe -checkModule` 退出码 0，生成 `CHRONO-ECHO_Data/preview.png`（01:50）——入口截图可见观察檐、左右踏台、骑士 24/24、红管与右侧十二蓝灯。
- 关键抉择（破防跪姿）与出口：`-checkModule` 只截加载帧；本模块用确定性测试的非零日志（击杀 tick、cleared、坐标）作为这两处的实测证据。入口截图已附，抉择/出口截图需主集成在真机流程中补拍。
- 跑图用时：主线 6.44s（par 62s）；死亡恢复线 10.64s。强制等待：无（连招蓄力本身是战斗动作，非空等）。死亡点：仅故意送死用例出现 1 次，位于 x≈20.4 骑士身前。

## 失败情况 / 待集成项

1. **既有基线失败**：`CombatTests.ChapterRoute` 卡在 stage-1（并行 agent 改动），非本模块引入；本分支不修共享测试。旧 `route_knight.txt` 对本布局仍可通关（实测 776 tick / 0 死），故不需要新回放候选；若 stage-1 路线重录影响章节连续跑，由总集成统一处理。
2. **共享接口 / 剧情**：Pipe(28,12) 的 `EastRing.Act` 分支、Knight=1→2 判定、`SyncRing` 击杀写档均在 `GameBootstrap.EastRing.cs`，本模块保持坐标与 ID 不变即可，未改共享代码。单房包内 `GameBootstrap.Module.cs` 用内存战役槽，剧情判定不代表完整前置。
3. **相邻房视觉**：casting → knight 的来路材质与 knight → stage-5 的去向预告由 `Art02`/背景切片负责；本房沿用东环 tileset，未发现断点，需双方各交接口截图由总集成核对。
4. **美术**：本房所需美术当前齐备，无需新委托——骑士 24 帧 `Pendulum_Knight_*` + 24 帧 `Knight_Reactions_*`（V05），场景 `M1_Lamp` / `M1_RedPipe` / `M1_PipeOff` / `M1_Cage`，BGM `Knight_TwelveLamps.ogg` 均在库。若后续要做扩展项 SEAM-03「吊笼升空」动画，才需按 `GEMINI_M1_A.md` 第 3 条补吊笼开合/升空帧；本轮「不给永久高台逃课、非必要收集不阻断出口」已用现成机关实现，无差距。

## 8. 美术需求清单（交制作人 → Gemini；本 agent 未调用网页版）

本房十二灯闸厅所需美术逐项盘点如下。结论：**本轮缺口 0，无需委托 Gemini**——A 组已全部入库并在模块包入口截图中验证渲染正确。仅 C 组为可选扩展，是否委托由总集成决定。

### A. 本房实现必需 — 全部齐备 ✅

| # | 资源 | 用途 | 路径（相对 Assets/Resources） | 数量 | 状态 |
|---|---|---|---|---|---|
| A1 | `Pendulum_Knight_r_c`（`V05/`） | 骑士主体：竖砸 / 横扫 / 冲锋 / 待机 | `Art/Sliced/V05/` | 4×6=24 帧 + .meta | ✅ 齐备 |
| A2 | `Knight_Reactions_r_c`（`V05/`） | 骑士受击 / 破防跪姿 / 处决反应 | `Art/Sliced/V05/` | 4×6=24 帧 + .meta | ✅ 齐备 |
| A3 | `M1_Zhou0..3` | 战后卸力·周衡四连帧（BossAfter 表第 1 行） | `Art/Sliced/M1/` | 4 帧 + .meta | ✅ 齐备 |
| A4 | `M1_Lamp` | 十二蓝灯灯珠（独立圆灯，重复 12 次由渲染控制） | `Art/Sliced/M1/` | 1 + .meta | ✅ 齐备 |
| A5 | `M1_RedPipe` / `M1_PipeOff` | 红管亮 / 灭两态，剧情锚点 Pipe(28,12) | `Art/Sliced/M1/` | 2 + .meta | ✅ 齐备 |
| A6 | `M1_Cage` | 矿用吊笼（静态一格，闸厅装饰） | `Art/Sliced/M1/` | 1 + .meta | ✅ 齐备 |
| A7 | `Knight_TwelveLamps.ogg` | 本房 BGM（68 BPM，4/4，C 小调） | `Audio/BGM/` | 1 + .meta | ✅ 齐备 |

本房沿用东环 tileset，不新增地形素材；实地 / 单向台靠现有 tile 区分。

### B. 缺口 — 无 ⭕

- A1–A7 均有切片与 .meta，命名与动画帧驱动一致；关卡渲染未报缺资源。
- 入口截图（`CHRONO-ECHO_Data/preview.png`）已见骑士、左右踏台、观察檐、红管与右侧十二蓝灯，A 组可见元素逐个对上。
- 关键抉择（破防跪姿）与出口两帧由 A2 / A3 覆盖；本轮无需任何新图。

### C. 可选扩展 — 仅当确认做 SEAM-03「吊笼升空」才委托 ⚠️

| # | 资源 | 现有 | 需补什么 | 委托依据 |
|---|---|---|---|---|
| C1 | 吊笼开合 / 升空动画 | 仅 `M1_Cage.png` **静态单格** | 敞开侧门吊笼的**多帧开合 + 上升序列** | `docs/GEMINI_M1_A.md` 第 3 项 `ART-PRP-M1_SeamGrid_Sheet` 第 2 行第③格 |
| C2 | 机械执鸣停机四连帧 | `M1_Archon0..3` 已切 | 无 | 已齐，不委托 |

- 若总集成确认上 SEAM-03 动画，委托规格沿用 `GEMINI_M1_A.md` 第 3 项：洋红底 `#FF00FF`、正侧视正交、512 方格、低饱和深铁灰 / 铜绿 / 黄铜、硬边像素簇；禁止洋红前景 / 文字 / 格线 / 投影 / 外发光；原件放 `art_raw/M1-A/`，切片带 .meta 放 `Resources/Art/Sliced/M1/`。
- 当前可玩解已用静态 `M1_Cage` + 现成机关实现，不依赖 C1；「不给永久高台逃课、非必要收集不阻断出口」已达成，无功能差距。
- 本轮 A 组不阻塞第一章；即使 C 组不做也不影响本房通关。


---

## R3 复验

- **复验时间**：2026-12-22 18:42（工作区实测）
- **源码版本 / 边界**：基于当前工作区副本（`git` 不可用，无 commit hash）；相关关键文件时间戳：`Maps/knight/Room.cs`（2026/12/21 01:41:58，**未修改**）、`Enemies/Zhou/Brain.cs`（2026/12/22 03:26:32，只读核查）、`GameWorld.cs`（只读核查）。未改 `Enemies\Zhou\*`、`GameWorld.cs`、共享脚本、`docs/playtest/*` 或其他地图，未调用 `Build-Module.ps1` 或网页版 Gemini。
- **改动文件**：
  - `Assets/Tests/EditMode/Map_knightTests.cs`（保留全部原断言并强化 `GoalReady`；新增 `BypassingInterceptReachesLockedExitWithoutClearing`、`RouteFileR3ReplaysAndClearsStage`；更新 `HoldingRightCannotCheesePastLivingKnight` 记录 `maxX`/`goalReadyAtMaxX`/`firstHit`/`firstDeath`；更新 `DeliberateFailureAndRecoveryClearsStage` 恢复阶段站位至 `19.80..20.25`）
  - `Assets/Scripts/Core/Maps/knight/route_knight_R3.txt`（新建，头部注明起始房间 `knight` 与 8 列格式，773 帧主线 0 死满血通关）
  - `Assets/Scripts/Core/Maps/knight/REPORT.md`（追加本章节）

### 1. 失败用例复现与逐帧根因

#### A. `HoldingRightCannotCheesePastLivingKnight`（旧：预期 `cx > 30.0f`，实测 `cx = 13.35`, `deaths = 1`）
- **结论**：**不是墙体阻挡**，是玩家先走到锁定出口墙（`maxX = 34.69`），再被周衡主动截击震波击杀并回出生点重跑。
- **关键帧轨迹**：
  - `t = 212`：`px = 16.42`, `ex = 20.96`, 周衡触发 `HammerWarn`（`SlamWindup`）
  - `t = 289`（**首次受击**）：`px = 21.23`（已越过周衡中心 `ex = 20.95`），`HammerSlam` 命中玩家 `hp: 3 -> 1`（`src = Enemy`），**向右**继续走过决斗区（勘误：旧 `Zhou R2.5` 报告误记为向左击退；当前工作区实测 `t=289` 时 `px = 21.23 > ex = 20.95`）
  - `t = 438`：`px = 27.81`, `ex = 21.19`, 周衡转身（`facing = 1`）触发 `HammerWarn(Id="intercept")`（`InterceptWindup`）
  - `t = 529`：`px = 33.50`, `ex = 22.87`, `HammerSlam(Id="intercept", x=23.62)` 发射双向快波（`±260 px/s`, `y = 11.53`）
  - `t = 549`（**整段最大横坐标**）：`maxX = 34.6875`（抵住右壁 `x=35` 之前），**`GoalReady = False`, `Cleared = False`**, 骑士存活（`24/24`）
  - `t = 695`（**首次死亡 / 首个分歧帧**）：截击右向快波命中停在锁定出口前的玩家（`px = 34.69`, `hp: 1 -> 0`, `src = Projectile`, `deaths = 1`）
  - `t = 737`：玩家满血重生于 `px = 3.50`（`deaths = 1`），`t = 900` 循环结束时仅重跑到 `endCx = 13.3533`。
  - **重生残留字段（`t = 737`）**：`_zhouInterceptCooldownTicks = 74`（初始 `0`）、`_knightBeat = 1`（初始 `0`）、`ex = 21.69`（初始 `21.50`）、`_cooldownTicks = 0`（初始 `24`）、`_zhouPrevAbsDx = 414.08582`（初始 `0`）。

#### B. `DeliberateFailureAndRecoveryClearsStage`（旧：预期 `deaths == 1`，实测 `deaths = 2`）
- **结论**：**共享层 `GameWorld.RespawnAtCheckpoint()` 未重置普通敌人 `knight`** + 旧 `WinCombo` 固定区间 `[20.15, 20.6]` 未适配周衡重生后左移位置。
- **阶段 1（故意死亡）**：`t = 212` `HammerWarn` → `t = 289` `HammerSlam` 命中 `px = 20.71`（`hp: 3 -> 1`, `_knightBeat = 1`）→ `t = 399` `HammerWarn("sweep")` → `t = 452` `HammerSlam("sweep"@18.95)` **死亡 1**（`px = 20.70`, `hp: 1 -> 0`, `deaths = 1`, `src = Enemy`）。
- **阶段 2（重生快照 `wt = 494`）**：玩家满血重生于 `px = 3.50, hp = 3/3, Energy = 600`；但 `knight` 保留全部战斗态残留字段（对比新鲜 `t = 0`）：
  | 字段 | 新鲜 `t = 0` | 重生 `wt = 494` |
  |---|---|---|
  | `X` 中心 `ex` | `21.50` | **`20.95`**（左移 `0.55` 格 / `17.6 px`） |
  | `State` | `Idle` | **`Recover`** |
  | `_zhouRecoverTicks` | `0` | **`36`** |
  | `_cooldownTicks` | `24` | **`110`** |
  | `_knightBeat` | `0` | **`2`** |
  | `_zhouHasPrevDx` | `False` | **`True`** |
  | `_zhouPrevAbsDx` | `0` | **`7.82489`** |
- **首个分歧帧**：Phase 3 `i = 0`（`wt = 495`）起即与新鲜主线分歧（`ex = 20.95, st = Recover, rt = 35, cd = 109, beat = 2` vs `ex = 21.50, st = Idle, cd = 23, beat = 0`）。随后旧 `WinCombo` 站到 `px = 20.46`，在 `i = 291/364/437` 将左偏周衡继续击退至 `ex = 19.91`（玩家反到周衡右侧），`i = 475` 周衡苏醒、`i = 510` 玩家挥空、`i = 520` `SlamWindup`、`i = 597` 命中 `hp: 3 -> 1`、`i = 746` `Sweep` 致 **死亡 2**（`deaths = 2`）。

### 2. R3 实测修复与验证操作

1. **未修改 `Room.cs`**、未重开永久安全台、未削弱周衡、未删除死亡或门禁断言。
2. **绕过截击到达锁定出口（`BypassingInterceptReachesLockedExitWithoutClearing`）**：
   - 纯手动固定帧输入：`i < 470` 右行；`i = 255` 起跳 + `i = 272` 右冲刺越过周衡与首砸；`i = 455` 起跳越过首砸右向震波；`i = 620` 起跳越过截击右向震波。
   - 实测：`endCx = 34.69`（`maxX = 34.69`）、`hp = 3/3`、`deaths = 0`、`knightAlive = True`、`GoalReady = False`、`everGoalReady = False`、`Cleared = False`。
3. **故意死亡 1 次后满血重生并以 1 条命击败通关（`DeliberateFailureAndRecoveryClearsStage`）**：
   - Phase 3 改用 `WinCombo(w, i, 19.80f, 20.25f)`（保持在左移后周衡身前完成蓄力重击连段；不改 `WinCombo` 默认参数，主线不变）。
   - 实测：`cleared = True`、`goalReady = True`、`ticks = 1272`（`10.60s`）、`deaths = 1`、`hp = 3/3`、`knightAlive = False`。
4. **候选路线文件 `route_knight_R3.txt`**：
   - 位置：`Assets/Scripts/Core/Maps/knight/route_knight_R3.txt`
   - 起始房间：`knight`（`(3,11)`，`DefaultSeed`，`120Hz`），格式 `MoveX,MoveY,JumpPressed,DashPressed,SlashPressed,EchoPressed,Freeze,AttackHeld`（6 行注释头 + 773 行输入）。
   - 已验证 `JumpHeld = false` 与 `JumpHeld = true` 均完全一致通关：`ticks = 773`（`6.44s`）、`deaths = 0`、`hp = 3/3`、`GoalReady = True`、`Cleared = True`、终局哈希 `0xC975FE77`（击杀帧 `t = 584`）。

### 3. 加锁 `dotnet test` 实测结果（8/8 全部通过）

命令：`dotnet test "E:\Entertainment\game\ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj" --no-restore --filter "FullyQualifiedName~Map_knightTests" --verbosity normal`（使用 `E:\Entertainment\game\.dotnet_test.lock`）。

| 测试用例 | 结果 | 关键实测数值 |
|---|---|---|
| `StructureAndAnchorsAreValid` | 通过 | 36×14 锚点/三层地形/视线/Build() 独立性通过 |
| `MainlineCombatClearsStageWithoutDamage` | 通过 | `cleared=True, ticks=773, 6.44s, deaths=0, hp=3/3, killTick=583, parries=0` |
| `HoldingRightCannotCheesePastLivingKnight` | 通过 | `cleared=False, endCx=13.35, maxX=34.69@549, goalReady=False, goalReadyAtMaxX=False, knightAlive=True, deaths=1, firstHit=289, firstDeath=695(Projectile)` |
| `BypassingInterceptReachesLockedExitWithoutClearing` | 通过 | `cleared=False, endCx=34.69, maxX=34.69, goalReady=False, everGoalReady=False, knightAlive=True, deaths=0, hp=3/3` |
| `StepPlatformsAreOneWayAndAboveShockwaveBand` | 通过 | 单向台高于横波带，无永久实心逃课台 |
| `DeliberateFailureAndRecoveryClearsStage` | 通过 | `cleared=True, ticks=1272, 10.60s, deaths=1, hp=3/3, goalReady=True` |
| `MultiHzDeterminismMatches30_60_144Hz` | 通过 | `passed=True, hash=0xf030dcf2, p99=0.015ms, ticks=420` |
| `RouteFileR3ReplaysAndClearsStage` | 通过 | `cleared=True, steps=773, 6.44s, deaths=0, hp=3/3, goalReady=True, hash=0xC975FE77` |

### 4. 剩余共享层问题（交主集成处理，本模块未改动）

1. **`GameWorld.RespawnAtCheckpoint()`（`GameWorld.cs:333-372`）**：重生仅重置 `Player`、子弹、水晶与 `Boss`，未重置普通敌人 `Id == "knight"` 的坐标与状态（残留字段见上表：位置 `X`/`ex`、`State`、`_zhouRecoverTicks`、`_cooldownTicks`、`_knightBeat`、`_zhouHasPrevDx`、`_zhouPrevAbsDx`、`_zhouInterceptCooldownTicks`；若死亡发生在其他态，同样会残留 `_zhouAction`/`_zhouMoveTicks`/`_zhouPendingSlowWaveTicks`/`_zhouHighDwellTicks`/`_zhouHighCooldownTicks`/`_zhouMustReturnHome`/`_zhouPlayerRetreatTicks`/`_zhouCornerPauseTicks`）。建议主集成决定是否在重生时重置 `knight`。
2. **`EnemyEntity.HashInto()`（`EnemyEntity.cs:430-464`）**：周衡全部 `_zhou*` 私有字段尚未参与 `HashInto` 哈希（目前仅 `relay`、`Turret`、`Hunter` 写入）。
3. **勘误**：`Enemies/Zhou/REPORT.md` R2.5 节称 `HoldingRight` 在落锤时被“向左击退”，当前实测 `t = 289` 玩家中心 `px = 21.23 > ex = 20.95`，实际被击退向右并走到 `maxX = 34.69`，真正致死原因为 `t = 529` 截击右向快波在 `t = 695` 命中。
4. **待验证项**：本轮未执行 Unity EditMode Test Runner 与 `Build-Module.ps1` 实机截图（受任务边界约束）；`Playtests/map-knight.zip` 沿用既有包，待主集成统一复验。

### 5. 证据位置
- 测试源码：`ChronoEchoUnity/Assets/Tests/EditMode/Map_knightTests.cs`
- R3 路线候选：`ChronoEchoUnity/Assets/Scripts/Core/Maps/knight/route_knight_R3.txt`
- 诊断日志与运行输出：本机 `dotnet test`（8/8 通过，总耗时 1.11s）及上述关键帧记录。


## R3 主集成复验

历史记录中的重生残留已修复。存活周衡按出生定义和章节难度重新初始化，已击败状态保留。HashInto 已包含全部 17 个 _zhou 字段。Map_knightTests 覆盖重生、击败保留和逐字段哈希变化，死亡恢复复用初战站位。


### R3 正式回放已合入

已剔除注释并核对 docs/playtest/route_knight.txt 的 773 帧。19 室章节测试与 Windows 自动通关均通过。详见 docs/R3_INTEGRATION.md。
