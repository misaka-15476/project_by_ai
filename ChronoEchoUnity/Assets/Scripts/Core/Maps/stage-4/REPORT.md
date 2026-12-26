# stage-4 · 东环圣堂 · 东环执鸣 — 模块报告

## 1. 基本信息

- **模块 ID**：`stage-4`（东环圣堂 · 东环执鸣 — 圣堂决战）
- **基线**：仓库当前工作区拆分基线（`BuiltinLevels.cs` 旧版 `40×16` 对照保持不变；`MapLibrary.Build("stage-4")` 默认开启 `Chapter = true` 与 `Boss.Enhanced = true`）。
- **路线合同**：`vestry` 或 `resonance` → **`stage-4`** → 第一章结算（主线单向，房内两翼对称绕行与战后回流）。
- **`BuiltinLevels.cs` / `EnemyLibrary.cs` 核对**：
  - `BuiltinLevels.GetStageById("stage-4")` 保留原始定义（`R11` `x=5..10`/`29..34`，无 `R08` 上翼，仅 `2` 颗晶球），未做任何修改。
  - `ChapterRun` 与 `EnemyLibrary.Arena("Archon")` 均走 `MapLibrary.Build("stage-4")`。
- **改动文件**（严格限定本模块专属范围，未改动共享脚本、场景、其他地图目录、`docs/playtest/*` 或旧回放文件）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-4/Room.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-4/REPORT.md`
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-4/ART_PROMPTS.md`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Map_stage_4Tests.cs`

---

## 2. 空间分层与 ASCII 图

### 2.1 俯视路径、视线、回路与失败出口说明

```text
[西侧入口 S(4,13) / 检查点 s4-cp1(4,13)]  ← 无风险观察区：距 Boss(22,13) 18 格(576px)，含 Intro 0.50s + Idle 0.45s + 枪预警 0.55s
       │                                      · 地面平视射线贯穿 Archon(18,14) ─ Socket(20,14) ─ Boss(22,13) ─ Letter(34,14) ─ Goal(36,13)
       ├──(主线地面 · 一阶段引枪换侧 & 弹反)──> [中轴校准槽 x=17..22] ──> [Boss ARCHON-0(22,13), 24HP]
       │                                             ▲                           │
       │                                             │ (跳+冲刺越轴换边 / 绕背破盾) │ (击杀后进入 AwaitCalibration)
       ▼                                             │                           ▼
[西下翼闪避带 W-Lower(6..11,11)] ──> [西上翼绕背带 W-Upper(10..16,8)]     [战后主动校准 Socket(20,14)]
  · 引枪下穿换侧                       · 跳+冲刺穿过中轴冠晶 s4-c3(20,5)     · Enter 或挥刀触发校准演出(可跳过)
  · 不可挡 Boss 扇射子弹                 · 直抵东上翼 E-Upper(23..29,8)        · 解除 AwaitCalibration，开启东侧井口
       ▲                                             │                           │
       └────────(↓+跳 下穿回地面)────────────────────┴─> [东下翼 E-Lower(28..33,11)] ──> [战后井口 x=34..38]
                                                                                          · Tube / Letter(34,14) 气动筒来信
                                                                                          · 唯一出口 Goal(36,13) → 第一章结算

回路与失败出口：
1. 对称两翼单向台（W-Lower/W-Upper ↔ E-Upper/E-Lower）构成完整绕背与脱困环路；角落被压制时可借 R11 单向台跃起脱身。
2. 房内 x=1..38, y=1..13 零实心块、零尖刺：Boss 突刺全程无阻挡，扇射子弹可穿透单向台直指最高层，杜绝高台卡枪。
3. 失败出口：受到 Boss 枪突或扇射死亡后，42 tick(0.35s) 自动复活在 s4-cp1(4,13)，满血 3/3 且 Boss 重置回满血 24HP / Phase 1。
4. 战后非阻塞：三颗晶球 s4-c1(13,9)、s4-c2(26,9)、s4-c3(20,5) 均完全可选，不阻断校准或出口。
```

### 2.2 侧视碰撞草图（40 × 16，`#` 实心，`=` 单向台，`G` 出口，其余符号仅作标注）

```text
Col  0         1         2         3
     0123456789012345678901234567890123456789
R00  ########################################  <- 圣堂穹顶
R01  #......................................#
R02  #......................................#
R03  #......................................#  <- (扩展预留：四区回流灯远景挂位)
R04  #......................................#
R05  #....................*.................#  <- 中轴冠晶 s4-c3(20,5)（对齐 Socket(20,14)）
R06  #......................................#
R07  #......................................#
R08  #.........=======......=======.........#  <- 上翼绕背带 W(10..16) / E(23..29)，中轴 17..22 全通透
R09  #.............*............*...........#  <- 两翼冲刺晶球 s4-c1(13,9) / s4-c2(26,9)
R10  #......................................#
R11  #.....======................======.....#  <- 下翼闪避带 W(6..11) / E(28..33)，让开 Tube(34) 与 Goal(36)
R12  #......................................#
R13  #...S.............A.K.B..........L.G...#  <- S=Spawn/s4-cp1(4,13), A=Archon(18,14), K=Socket(20,14), B=Boss(22,13), L=Letter/Tube(34,14), G=Goal(36,13)
R14  ########################################  <- 全平圣堂地板（不中断突刺，锚点齐平无遮挡）
R15  ########################################
```

> 注：草图字符与 `Room.cs` 逐格一致（`R08`：`x=10..16` 与 `x=23..29` 各 7 格，`x=17..22` 空隙 6 格；`R11`：`x=6..11` 与 `x=28..33` 各 6 格，`x=12..27` 中轴空廊 16 格）。`R14` 顶沿为 `y=448px`，`R11` 顶沿 `y=352px`（高差 `3` 格 `96px < 107.3px` 满跳），`R08` 顶沿 `y=256px`（再高 `3` 格 `96px`）。

---

## 3. 机制、关键数值与核心解法

- **尺寸与锚点**（严格保持合同）：`40 × 16` 格（`1280 × 512 px`），出生 `(4,13)`，唯一出口 `(36,13)`，检查点 `s4-cp1(4,13)`，无压板、无闸、无普通敌人。
- **Boss 定义**：`BossDef { Id = "archon-0", Tx = 22, Ty = 13, ArenaLeftTx = 2, ArenaRightTx = 37 }`（`48×64 px`，`24 HP`，半血 `12 HP` 切 Phase 2 并激活前向相位盾，增强模式 `Enhanced = true`）。
- **剧情与校准锚点**（逐一对齐 `GameBootstrap.EastRing.cs`）：
  - `Archon(18, 14)`：战后残骸贴图（`3×3`，占据 `x≈16.5..19.5, y≈11..14`），上方 `x=17..22, y=7..13` 全通透。
  - `Socket(20, 14)`：中轴校准槽（`1.5×1.5`），`Near()` 判定容差 `|Δx|<2.6, |Δy|<3.5`，地面平走直达无遮挡；战后按 `Enter` 或挥刀触发校准演出，演出完成前 `AwaitCalibration` 锁定出口。
  - `Letter(34, 14)` / `Tube(34, 14)`：战后气动筒来信（`2×2`，占据 `x≈33..35, y≈12..14`），东下翼止于 `x=33` 完全让开其上方竖井视野。
- **材质延续与去向预告**：
  - 左侧前三落点（出生平地 → `W-Lower(6..11,11)` → `W-Upper(10..16,8)`）延续 `vestry`/`resonance` 的冷雨石阶与金属单向台节奏；
  - 右侧最后安全区（`E-Lower(28..33,11)` 落向 `Tube/Letter(34,14)` 与通透竖井 `Goal(36,13)`）预告战后逃生井口与第一章结算。
- **核心解法（三段节奏）**：
  1. **第一次接触与一阶段（引枪换侧 + 弹反失衡）**：出生 `(4,13)` 零风险观察 Boss 枪势与预警线；借 `R11` 下翼诱使 Boss 从下方突刺换侧，或迎弹挥刀弹反光弹使其失衡。
  2. **二阶段（读盾协同 + 上翼越轴绕背）**：半血切相后前向挥刀触发 `ShieldBlock`；可通过 `W-Upper(10..16,8)` 跳+冲刺穿过 `s4-c3(20,5)` 越过中轴落到 `E-Upper(23..29,8)` 再 `↓+跳` 下穿绕背，或用残影夹击破盾进入 `Stagger` 输出。
  3. **战后（中轴校准 → 气动筒来信 → 井口结算）**：Boss 阵亡后出口保持锁定，玩家主动走到 `Socket(20,14)` 按 `Enter` 或挥刀校准（`SceneClock` 支持跳过或完整播完），随后解锁东侧井口，拾读 `Letter(34,14)` 抵达 `Goal(36,13)`。
- **关键迭代记录**：
  - 初版将 `R08` 上翼设为 `x=10..15` 与 `x=24..29`（净距 `8` 格 `256px`），物理测算单跳+水平冲刺极限仅 `7.75` 格（`248px`），实测落空坠回地板；现对称内收 1 格至 `x=10..16` 与 `x=23..29`（边缘净距 `6.5` 格 `208px`），留出 `1.25` 格容错余量。
  - 冠晶 `s4-c3` 由 `(20,6)` 上调至 `(20,5)`，精准落在上翼跳+冲刺（约 tick 30 触发冲刺）的自然飞行弧线上，实测一次越轴即可顺手拾取。
- **Hints（6 条）**：覆盖入场观察、一阶段引枪换侧、上翼越轴与下穿、二阶段读盾破盾、中轴校准槽、战后井口与气动筒来信。

---

## 4. 可复现输入与自动测试结果

### 4.1 测试文件
`ChronoEchoUnity/Assets/Tests/EditMode/Map_stage_4Tests.cs`（严格 C# 9.0，`namespace ChronoEcho.Tests`）

### 4.2 实测用例与跑图用时（纯 C# 120Hz `GameEngine` 真实输入模拟）

| 测试用例 | 验证内容 / 路径 | 用时 | Tick 数 | 死亡数 | 强制等待 | 关键输出 | 结果 |
|---|---|---|---|---|---|---|---|
| `StructureAnchorsAndLegacyBaselineValid` | `LevelValidator`、40×16、出生/唯一出口、`s4-cp1`、`archon-0`、`Chapter=true`、`x=1..38` 无实心阻挡与尖刺、中轴/井口净空、地面全通视线、`EnemyLibrary.Arena("Archon")`、旧 `BuiltinLevels` 未改 | — | — | — | 无 | 全部断言通过 | 通过 |
| `WingPlatformsAndUpperNaveCrossWork` | 地面 → `W-Lower` → `W-Upper` → 跳+冲刺越轴拾取 `s4-c3(20,5)` → `E-Upper` → `↓+跳` 落 `E-Lower` → `↓+跳` 回地面 → 地面跳取 `s4-c1(13,9)` → 残影录制/V 消影 → `Socket(20,14)`/`Letter(34,14)` `Near()` 可达 | — | — | `0` | `0s` | `touchedCrestCrystal(s4-c3)=True` | 通过 |
| `HighPlatformCannotCheeseBossLanceOrVolley` | 开局直登最高层 `W-Upper(10..16,8)` 站立等待，验证 Boss 突刺从下方无阻挡掠过、扇射子弹穿透 `=` 直击高台玩家 | — | — | `0` | — | `lanceUnder=True`, `bossX=[13.2,22.5]`, `volleyFired=True`, `hitOnHighPlatform=True`, `hp 3->2` | 通过 |
| `BossPhase1ParryPhase2FlankAndCalibrationGateWork` | `ChapterRun` 强化 Boss 实战：一阶段弹反与切相 → 二阶段正面 `ShieldBlock` + 绕背 `ShieldBreak` 击杀 → `AwaitCalibration` 锁定出口 → `SceneClock` 中止/跳过/幂等校验 → `Letter(34,14)` 可达 → 抵达 `Goal(36,13)` | `15.34s`（击杀 `7.05s`） | `1841`（Phase 2 `358` / 击杀 `846`） | `0` | 仅 Boss 开场 `0.50s` | `hp=2/3`, `parries=3`, `shieldBlock=True`, `shieldBreak=True`, `Rank=S` | 通过 |
| `DeliberateDeathResetsBossAndRecoversToClear` | 主动迎击 Boss 阵亡（`DeathCount=1`），验证复活于 `s4-cp1(4,13)` 满血 `3/3` 且 Boss 重置为 `24HP / Phase 1 / 无盾`，随后反杀通关 | `16.07s` | `1928` | `1` | `0.35s` 复活延时 | `cleared=True`, `deaths=1`, `hp=2/3` | 通过 |
| `OldChapterRouteReplayStatusCheck` | 用旧录制 `docs/playtest/route_stage-4.txt`（1139 行）回放验证新版兼容性及逐帧哈希比对 | `9.49s` | `1139` | `0` | — | `cleared=True`, `bossAlive=False`, `firstDivergeTick=1` | 通过 |
| `MultiHzDeterminismMatches30_60_144Hz` | `480` tick 混合输入（跑/跳/冲刺/斩击/残影/消影 + Boss AI 活跃），30/60/144Hz 逐位一致 | — | `480` | — | 无 | `hash=0xfb97e3ed`, `p99=0.004ms` | 通过 |

### 4.3 运行结果
通过 `.dotnet_test.lock` 加锁执行 `dotnet test ... --filter "FullyQualifiedName~Map_stage_4Tests" --verbosity normal`：
- **测试总数**：`7`，**通过**：`7`，**失败**：`0`，**跳过**：`0`，耗时 `0.56s`（`0` 警告，`0` 错误）。

---

## 5. 旧回放失效说明

- 旧章节回放 `docs/playtest/route_stage-4.txt`（1139 行）**依然可以 0 死亡通关新版 `stage-4`**（`9.49s` 击杀 Boss 并抵达 `Goal(36,13)`，`cleared=True`）。
- 逐帧哈希对比 `firstDivergeTick = 1`：由于新版 `Room.cs` 新增了中轴冠晶 `s4-c3(20,5)`（`_crystals.Count` 从 `2` 变为 `3`，参与 `GameWorld.ComputeWorldHash()`），第 1 tick 的世界状态哈希即与旧版不同，属于预期中的非破坏性差异。

---

## 6. 死亡点、强制等待与打包状态

- **死亡点**：本房无地形尖刺与深坑；唯一死亡来源为 Boss `ARCHON-0` 的枪突（接触伤害 1）与扇射光弹（投射伤害 1）。死亡后固定复活在 `s4-cp1(4,13)` 并自动重置 Boss。
- **强制等待**：仅 Boss `IntroTicks = 60`（`0.50s`）开场观察时间与死亡复活延时 `0.35s`；战后 `Twist` 校准演出时长 18s，但 `SceneClock` 支持主动跳过，无其他强制平走等待。
- **打包 / 截图**：按本轮并行任务约束，**未调用 Unity `Build-Module.ps1`**，单模块包 `Playtests/map-stage-4.zip` 与入口/关键抉择/出口实机截图待总集成统一构建验收。

---

## 7. 共享接口差距说明

当前 `stage-4` 核心战斗、对称两翼绕背、防高台卡枪、`AwaitCalibration` 门控与战后锚点可达性均已闭环运行。待总集成处理的最小接入项如下：

1. **四区回流灯实时联动**：`GameBootstrap.EastRing.cs` 已在 `vestry` 与屏幕右上绘制四区回流管状态，但在 `stage-4` 圣堂大厅穹顶高处尚未将四盏回流灯按 `Story.Read(EastRing.Grid(0..3))` 实时挂载到背景中轴两侧。
2. **校准齿 C-07 与战后逃生井美术挂接**：当前 `stage-4` 仍复用通用背景与 `M1_Socket` / `M1_Tube` / `M1_Archon*` 贴图；生成第 8 节美术资源后需在 `WorldPresenter.cs` 或 `GameBootstrap.EastRing.cs` 挂接穹顶远景、两翼铜格栅、中轴引导槽与东侧井口门框。
3. **跨房衔接截图**：`vestry`/`resonance` 出口至 `stage-4` 入口的视觉延续及战后第一章结算过渡截图由总集成验收。
4. **单模块构建验收**：待总集成统一运行 `tools/Build-Module.ps1 map stage-4` 并做人工实机试玩（含 `Enter` 与挥刀两种校准方式、跳过/完整演出与纸条阅读）。

---

## 8. 新增美术需求清单

> 本轮未调用网页版 Gemini。独立完整提示词文件见同目录 [ART_PROMPTS.md](file:///E:/Entertainment/game/ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-4/ART_PROMPTS.md)（共 **6 张**，供 Gemini App 生成至 `Maps\stage-4\art\`，均为非阻塞增强素材，统一纯 `#FF00FF` 品红底）：

| # | 资源文件名 | 规格 | 用途 |
|---|---|---|---|
| 1 | `art/stage_4_bg_sanctum_apse.png` | `640×384` | 圣堂后殿穹顶与主轴远景剪影（呼应 `x=20` 中轴） |
| 2 | `art/stage_4_four_district_return_lamps.png` | `128×64`（4×`32×64`） | 四区回流灯组（熄灭 / 待机 / 接通 / 过载锁定） |
| 3 | `art/stage_4_wing_platforms.png` | `128×32`（4×`32×32`） | 两翼单向闪避带铜格栅瓦片（强化通透可穿透视觉） |
| 4 | `art/stage_4_calibration_slot_floor.png` | `128×32`（4×`32×32`） | 中轴校准槽圣堂地板与铜嵌引导轨瓦片 |
| 5 | `art/stage_4_escape_well_arch.png` | `96×128` | 战后东侧逃生井口门框（框住 `Goal(36,13)` 并衔接气动筒） |
| 6 | `art/stage_4_gear_c07_prop.png` | `64×64`（2×`32×64`） | 校准齿 C-07 剧情道具（含 15° 斜凿痕特写） |
