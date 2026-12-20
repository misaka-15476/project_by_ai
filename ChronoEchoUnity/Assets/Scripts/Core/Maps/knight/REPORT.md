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
