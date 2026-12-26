# 东环执鸣 · Archon 开发报告（REPORT.md）

## 1. 基本信息与基线说明

- **模块 ID**：`Archon`（独立类 `BossArchon`，对应 `stage-4` 东环圣堂）
- **核心源码**：`ChronoEchoUnity/Assets/Scripts/Core/Enemies/Archon/BossArchon.cs`
- **专属测试**：`ChronoEchoUnity/Assets/Tests/EditMode/Enemy_ArchonTests.cs`
- **修改边界**：严格仅修改上述 3 个文件（含本报告）；未改动 `EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`、`EnemyLibrary.cs`、`Contracts.cs`、`Maps/*`、既有测试或其他敌人目录。
- **环境与基线备注**：
  - 当前环境无 `git`，无法生成提交号；按并行规范交付源码、测试与本报告。
  - 当前环境未安装 Unity `2022.3.62f3c1`，因此 `Playtest.cmd` / `Playtests/enemy-Archon.zip` 实机打包待装有 Unity 的集成环境执行。
  - 既有 `DotNetTests/CombatTests.cs` 中 `ChapterRoute` 为基线既有失败项，本模块未触碰该文件或路线。
  - 按并行开发约定，未在本子任务内并发执行 `dotnet build` / `dotnet test`（由总协调器统一执行）。
- **兼容承诺**：完整保留 `BossArchon` 所有既有公共字段、属性、枚举值 `BossState`（0..7）、构造函数、`Update`、`ParryLance`、`Damage`、`HashInto`、`ToView` 签名、`MaxHp = 24`、半血换相阈值 `Hp <= 12` 及 `stage-4` 战后手动校准门禁（`AwaitCalibration`）。

---

## 2. 攻击编排表（120 Hz 逻辑 tick）

| 招式 | 触发距离 / 条件 | 预警（tick / s） | 锁向时刻 | 有效帧（tick / s） | 碰撞 / 弹道范围 | 恢复（tick / s） | 冷却 / 间隔 | 可弹反性 | 可打断性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **长枪突刺 · P1** (`TelegraphLance` → `LanceLunge`) | 首招、近/中距轮换、连续两次齐射后、或远距齐射后拉近 | `62`（~0.52s）拉枪蓄力 | 前 `65%`（tick `1..40`）追向，tick `41` 起锁向 | `48`（0.40s），水平速度 `540 px/s`（遇墙/边界提前结束） | Boss 本体矩形 `48×64 px`；仅 `LanceLunge` 为危险接触 | 回 `Idle`：`48`（0.40s）；章节 `Enhanced` 额外 `+22`（~0.18s） | 决策表约束：贴墙不正面顶枪，连续最多 2 次 | **可弹反**（突刺中挥刀 / 残影反枪触发 `ParryLance` → `Stagger 264 tick`） | 突刺中被弹反立即打断进入失衡；蓄力阶段不吃普通受击硬直 |
| **长枪突刺 · P2** (`TelegraphLance` → `LanceLunge`) | 玩家贴背（`!inFront && |dx|<=176`）优先换边、轮换、或反重复 | `48`（0.40s） | 前 `65%`（tick `1..31`）追向，tick `32` 起锁向 | `44`（~0.37s），水平速度 `640 px/s` | Boss 本体矩形 `48×64 px` | 回 `Idle`：`34`（~0.28s）；章节 `Enhanced` 额外 `+22` | 同上 | **可弹反**（同上） | 突刺中被弹反打断；背击/2 发弹反破盾立即打断进入 `Stagger` |
| **扇片齐射 · P1** (`TelegraphVolley` → `VolleyFire`) | 远距（`|dx|>304`）、高台（`dy<-96`）、贴墙防顶枪、或轮换 | `78`（0.65s）扇片展开 | 前 `70%`（tick `1..54`）瞄准，tick `55` 起锁定 `_aimAngle` 与朝向 | 第 1 tick 发射 3 发扇弹：`{-14°, 0°, +14°}`，`310 px/s`，半径 `6 px`（章节中心弹 `9 px`） | 弹道直线，覆盖高台（`stage-4` 上翼不挡弹） | `VolleyFire` 后摇 `30`（0.25s）+ `Idle 48`（0.40s） | 连续最多 2 次，远距后下轮转枪突换边 | **光弹可弹反**（挥刀反射命中累积失衡压力，2 发触发 `Stagger`） | 蓄力期不吃普通受击打断；攒满 2 发弹反光弹立即失衡 |
| **扇片齐射 · P2** (`TelegraphVolley` → `VolleyFire`) | 开场远/高距、贴墙、轮换、或高台压制 | `60`（0.50s） | 前 `70%`（tick `1..42`）瞄准，tick `43` 起锁角 | 发射 5 发扇弹：`{-28°, -14°, 0°, +14°, +28°}`，奇数轮/偶数轮交替 `±5°` 偏置，外/内弹 `1.00x / 0.90x`（基础 `355 px/s`）；章节 `Enhanced` 另附 1 发 `0.60x` 中心环弹 | 同上，扇面明显加宽并带节奏偏移 | `VolleyFire` 后摇 `24`（0.20s）+ `Idle 34`（~0.28s） | 连续最多 2 次 | **光弹可弹反**（2 发破盾并进入 `Stagger`） | 背击破盾或 2 发弹反破盾立即打断进入 `Stagger` |
| **换相停手**（内部子态 `IdleSubMode.PhaseTransition`） | `Phase == 1` 且受击降至 `Hp <= 12` | `120`（1.00s），`Telegraph` 线性 `0→1` | 跟随目标朝向以便重新读盾 | 无攻击判定，无危险接触（`IsHazardousContact() == false`），正面能量盾亮起 | — | 结束后无缝回 `Idle` 重置历史并进入 P2 决策 | 每场仅触发 1 次 | 无 | **严格无敌**：免疫普通斩、背击与 `isParriedBullet` / 残影协同击，不叠伤且不破盾 |
| **相位盾 · P2** (`ShieldActive`) | 进入 P2 或 `Stagger` 恢复后自动开启 | 随换相 `120 tick` 预先显现 | 随 Boss 当前 `Facing` | 正面阻挡非弹反攻击并击退（`ShieldBlock`） | 前方半球（`Facing * (fromX - cx) >= 0`） | 被破盾后获得稳定 `264 tick`（2.20s）失衡输出窗 | 失衡结束后恢复 | 正面可弹反光弹累积破盾（2 发） | 绕背 / 残影夹击（非弹反背击）1 击秒破并失衡 |
| **失衡惩罚窗** (`Stagger`) | 弹反枪突 / 破盾 / 2 发弹反光弹 | 立即进入，无预警 | 保持受击前朝向并微幅击退减速 | 无危险接触，盾牌关闭 | Boss 本体可受全额伤害 | `264`（2.20s），`InvulnTicks = 2` | — | 无 | 期间再吃弹反光弹不重置 `StaggerTicks`、不重复触发事件 |

---

## 3. 决策逻辑、优先级与档位演进

### 3.1 每帧处理优先级
1. **死亡** (`!Alive`) → 锁定 `BossState.Dead`、`Active = false`、清零速度与预警。
2. **受控 / 失衡** (`State == BossState.Stagger`) → 减速滑行、关闭盾牌与锁向、倒数 `264 tick` 后恢复（P2 恢复 `ShieldActive`）。
3. **冻结**（由 `GameWorld.cs` 外层在 `frozen == true` 时跳过 `Boss.Update` 实现）。
4. **换相停手** (`IdleSubMode.PhaseTransition`) → 固定 `120 tick`，严格防叠伤与防提前破盾。
5. **已承诺动作** (`Intro`、`TelegraphLance`、`LanceLunge`、`TelegraphVolley`、`VolleyFire`) → 按帧推进直至完成，锁定时刻后不再跟随目标瞬转。
6. **新决策** (`Idle` → `UpdateIdleDecision`)：
   - 先结算显式后摇 `_recoveryTicks`（章节 `Enhanced` 枪突后 `+22 tick`）。
   - 若近边距离 `< 80 px` 且本轮尚未撤步（`!_justRetreated`）且距中轴 `> 12 px`，先执行 **有界角落撤步** (`CornerRetreat`)：向竞技场中轴撤退（P1 `190 px/s` / P2 `235 px/s`），最多 `48 tick`（或达到安全距离 `128 px`、接近中轴 `8 px`、碰墙），置 `_justRetreated = true`，从结构上杜绝角落无限循环。
   - 再查 **两阶段决策表**（基于上两招 `_lastMove1`、`_lastMove2`、距离、高低差与边界距离）。

### 3.2 两阶段决策表与档位演进
| 档位 / 阶段 | 教学与压力目标 | 选招规则摘要 |
| --- | --- | --- |
| **低档 / P1 开场** | 一次只教一种威胁（先引枪再扇射） | 开场强制 `Lance`（贴墙则转 `Volley`），引导玩家学习跳越/挥刀弹反 |
| **中档 / P1 常规** | 引入距离与高台选择 | 远距（`>304 px`）或高台（`dy<-96 px`）优先 `Volley` 布弹，若刚放过 `Volley` 则转 `Lance` 拉近换边；近中距交替；硬约束不连续 3 次同招 |
| **高档 / P2（半血后）** | 节奏提速 + 读盾换位 + 角度变化 | 换相停手 `120 tick` 后，远距/高距起手 `Volley`、近距起手 `Lance`；玩家贴背（`!inFront && |dx|<=176`）优先 `Lance` 换边护盾；`Volley` 扩为 5 发且交替 `±5°` 偏置与双速交错；章节 `Enhanced` 额外追加慢速环弹，每次连段结束均留 `Idle`/后摇与 `264 tick` 破盾失衡窗 |

### 3.3 确定性哈希
`BossArchon.HashInto(Fnv1aHasher h)` 已补齐全部新增决策状态字段：`Enhanced`、`_lastMove1`、`_lastMove2`、`_idleSubMode`、`_phaseTransitionTicks`、`_cornerRetreatTicks`、`_retreatDir`、`_justRetreated`、`_lockedFacing`、`_volleyCount`、`_edgeDistLeft`、`_edgeDistRight`、`_recoveryTicks`。无任何 Unity API、`System.Random` 或系统时钟依赖。

---

## 4. 四条行为轨迹与测试覆盖（`Enemy_ArchonTests.cs`）

已编写以下 NUnit 测试用例（每条轨迹仿真 `2400 tick` = 20 秒，并断言边界 `[ArenaLeftPx, ArenaRightPx - W]`、无连续 3 次同招、单次撤步不超过 `48 tick`、非撤步连续 `Idle` 不超过 `180 tick`）：

| 测试 / 轨迹 | 预期结果 | 无限循环检查 |
| --- | --- | --- |
| `Stage4ArenaIntegrationAndPhase1TelegraphTimings` | 校验 `stage-4` 尺寸/边界、`Intro=60`、`LanceTelegraph=62`、65% 锁向、`VolleyTelegraph=78`、3 发弹道 | 正常轮换 |
| `LanceParryTriggersStaggerAndPreventsDoubleParry` | 枪突弹反进 `264 tick` 失衡、反向击退、重复 `ParryLance` 返回 `false` | 无双重失衡 |
| `Phase2AegisBlocksFrontFlankBreaksAndRestoresAfterStagger` | 正面 `ShieldBlock`（0 伤）、绕背 `ShieldBreak` + `264 tick` 失衡、恢复后重开盾 | 正常闭环 |
| `PhaseTransitionPause120TicksBlocksStackedAndEchoHits` | 跨阈值溢出截断至 `Hp=12`、`120 tick` 换相期间免疫正面/背面/弹反协同击，第 120 tick 后恢复挡盾 | 无叠伤、无提前破盾 |
| `RapidDoubleHitAndParriedBulletsDoNotDoubleBreakOrReStagger` | 2 发弹反破盾进入失衡，失衡期内后续弹反不重置 `StaggerTicks` 或重复发事件 | 无误判 |
| `Phase2RhythmAndVolleySpreadDifferFromPhase1` | P2 扇射预警 `60 tick`、5 发（`Enhanced` 6 发）、连续扇射交替 `±5°` 偏置 | 正常变化 |
| `ManualDefeatStateAndStage4CalibrationGateHold` | 击杀后 `Active=false, Alive=false, State=Dead`；`stage-4` 在 `AwaitCalibration=true` 时到终点不通关 | 门禁保持 |
| `DeterminismHashMatchesReplayAndTracksNewState` | 1200 tick 同输入回放哈希一致；不同起始站位哈希不同 | 确定性通过 |
| `Trajectory_StationaryPlayer_ProgressesCleanly` | 静止玩家：枪突与齐射持续交替推进，无卡死/越界 | 无无限循环 |
| `Trajectory_ContinuousRetreat_RecoversAndPursues` | 持续后退：触发角落撤步后重新逼近与布弹 | 无无限循环 |
| `Trajectory_JumpOverhead_TracksLocksAndNeverLoops` | 跳过头顶：锁向点前追向、锁向点后锁定，高台转齐射压制 | 无无限循环 |
| `Trajectory_RepeatedEdgeHugging_NoCornerInfiniteLoop` | 反复贴边（且从左角起点出发）：每次撤步 `<=48 tick`，置 `_justRetreated` 后必出招 | 无无限循环 |

---

## 5. 美术交接盘点

- **现有运行时参考图（已确认存在）**：
  - `ChronoEchoUnity/Assets/Resources/Art/Sliced/Archon_Master/Archon_Master_r0_c0.png`（4×4 图集共 16 张切片 + `manifest.json`）
  - `ChronoEchoUnity/Assets/Resources/Art/Sliced/M1/M1_Archon0.png`（战后参考）
- **目标切片目录**：`ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Archon/`（目前尚不存在新切片目录）。
- **`Enemies/Archon/` 内已附带的原始参考表（只读保留，未修改/删除）**：
  - `Archon_01.jpg`（2,403,718 bytes）
  - `Archon_02.jpg`（2,355,166 bytes）
  - `Archon_03.jpg`（2,251,798 bytes）
  - `Archon_04.jpg`（2,359,364 bytes）
  - `Archon_05.jpg`（2,333,431 bytes）
  - `Archon_06.jpg`（2,371,573 bytes）
  - `Archon_07.jpg`（2,345,782 bytes）
  - `Archon_08.jpg`（2,335,477 bytes）
  - `Archon_09.jpg`（2,344,257 bytes）
  - `Archon_10.jpg`（1,994,964 bytes）
- **待办**：上述 `Archon_01.jpg`..`Archon_10.jpg` 为未切片原始大图；需按 `docs/GEMINI_ENEMIES.md` 规范扣背景、切片、校验脚底锚点与朝向后输出至 `Assets/Resources/Art/Sliced/Enemies/Archon/`（含 `.meta`）。当前判定与预览仍沿用 `Archon_Master` 切片，不影响逻辑验收。

---

## 6. 待总集成处理的共享接口补丁建议（未改动共享文件）

当前通过内部子态 `IdleSubMode.PhaseTransition` 与 `IdleSubMode.CornerRetreat` 保持与 `WorldPresenter.cs`、`GameBootstrap.cs` 及 `Map_stage_4Tests.cs` 的 100% 向后兼容。如后续希望在 HUD 和动画中区分新子态，建议总集成按以下最小方案接线：

1. **`Contracts.cs` (`BossView`)**：新增 `public bool IsPhaseTransitioning;`、`public bool IsCornerRetreating;`、`public bool IsDirectionLocked;`（由 `BossArchon.ToView()` 透出）。
2. **`WorldPresenter.cs` (`RenderBoss`)**：
   - 当 `boss.IsPhaseTransitioning` 时播放换相蓄力光环与金属张开动画（不要误用 `telegraph_lance` 红色突刺预警线）。
   - 当 `boss.State == "telegraph_volley"` 时补充扇形展开预警弧线，与实际 3/5 发角度及 `VolleyBiasAngleRad` 一致。
   - 当 `boss.IsCornerRetreating` 时播放后撤步态帧。
3. **`GameBootstrap.cs` (Boss HUD 文案)**：
   - 换相期显示 `"二阶段换相 · 蓄势中"`，锁向后可增强预警色亮度提示玩家已锁定方向。
4. **`GameWorld.cs`（可选平衡确认）**：
   - 当前第 1583 行 `bool sync = Level.Chapter && spectral != _bossFromEcho && Tick - _bossCrossTick <= 24;` 会把残影交叉斩当作 `isParriedBullet = true` 传入 `Boss.Damage`。若设计意图是“交叉斩从背面命中时也直接破盾”，可在总集成阶段为 `Boss.Damage` 增加显式参数或让交叉斩保持当前 2 击破盾节奏并在教学文案中写明。

---

## R2 复验

### R2.1 范围、指纹与环境说明
- **本轮策略**：按复核要求保留已通过首验的 `BossArchon.cs` 核心首领行为（**未修改 `BossArchon.cs`**），仅在 `Enemy_ArchonTests.cs` 增补 R2 关键帧与独立/章节对照测试，并追加本节复验记录与给 `Zhou` 的设计审查意见。
- **首验基线指纹核对（SHA-256，统一 LF，前 12 位）**：
  - `BossArchon.cs`：`e3aee9901b06`（与 `TASK.md` 完全一致，本轮未改动）
  - `Enemy_ArchonTests.cs`：`95f411d6c0ca`（与 `TASK.md` 完全一致，本轮保留全部 12 项原测试并新增 2 项）
- **环境与阻塞**：
  - 当前环境无 `git`，无法直接检出 `f66ce21` 旧版 `BossArchon.cs` 源码或生成提交号；旧版时序对照基于 `TASK.md` 复核结论、`docs/playtest/route4_v02.txt` 固定输入序列与现行源码逐帧核算。
  - 当前环境未安装 Unity `2022.3.62f3c1`，Unity EditMode 与 `Playtest.cmd` / 实机截图证据待集成机执行。
  - 遵循并行开发约定，本子代理未并发运行 `dotnet build` / `dotnet test`（由总协调器统一运行并记录最终通过/失败状态）。
  - **显示名称不一致记录（待主集成统一）**：左上角房间标题（`BuiltinLevels.cs:387` / `Maps/stage-4/Room.cs:7`）为 `"东环圣堂 · 东环执鸣"`（及 `GameBootstrap.EastRing.cs:36` 广播文案 `"东环执鸣"`）；而 Boss 血条与字段（`BossArchon.cs:148`、`GameBootstrap.cs:1455`）实际为 `"ARCHON-0 // 墨骸执行者"` / `"墨骸执行者"`（注：`TASK.md` 笔误写作“墨蚀执行者”）。该文案统一归主集成处理，本轮未改动共享文件。

### R2.2 旧独立挑战（`Enhanced = false`）vs 章节增强版（`Enhanced = true`）与 `ReplayStandardStage(4,1038,0,2)` 失配溯源

#### (A) `CampaignTests.ReplayStandardStage(4, 1038, 0, 2)` 失败原因与分歧分析
- **输入事实**：`CampaignTests.cs:16` 读取 `Routes/route4_v02.txt`（共 `1038` tick），运行 `BuiltinLevels.BuiltinStages[3]`（`Chapter = false` → `Enhanced = false`）。对 `docs/playtest/route4_v02.txt` 逐行核查显示：
  - 全程 **0 次跳跃**、**0 次冲刺**；
  - `t=0..237`：`MoveX=1` 右推靠近 Boss，每 12 tick 挥刀一次，且在 **`t=180..204`** 连续 25 tick 高频输入 `SlashPressed=1`（精准卡旧版首轮枪突弹反窗）；`t=0, 90, 200` 按残影；
  - `t=238..556`：`MoveX=0` 原地每 12 tick 挥刀，`t=290, 400, 490` 残影，`t=491..540` 停刀等待；
  - `t=557..595`：`MoveX=1` 推进；`t=596..750`：`MoveX=0` 挥刀（`t=600, 690` 残影）；`t=751..1037`：`MoveX=1` 跑向终点 `(36,13)`。
- **与旧版（`f66ce21`）行为的逐项分歧**：
  1. **首轮预警与首个分歧帧（枪突）**：`Intro(60)` + `Idle(48)` 后于 tick `108` 进入 `TelegraphLance`。旧版 P1 枪突预警为 `66` tick（tick `174` 进 `LanceLunge`，恰对齐 `route4_v02.txt` 的 `t=180..204` 连斩弹反窗）；新版为 **`62` tick**（tick `170` 进 `LanceLunge`，提前 `4` tick）。因此在 `TelegraphLance` 第 1 tick（全局 tick `109`）起 `Telegraph` 比率（`1/62` vs `1/66`）已出现哈希分歧，首个状态切换分歧为 **tick `170` vs `174`**。
  2. **锁向时刻**：新版明确引入两段式锁向——枪突前 `65%` 追向（P1 tick `1..40` 追向、`41..62` 锁定；P2 tick `1..31` 追向、`32..48` 锁定），齐射前 `70%` 瞄准（P1 tick `1..54` 瞄准、`55..78` 锁定；P2 tick `1..42` 瞄准、`43..60` 锁定）。
  3. **扇射预警**：旧版 P1 扇射预警为 `54` tick，新版为 **`78` tick**（`+24` tick / `+0.20s`），叠加枪突提前，直接错开原脚本 `t=240..540` 的盲打节奏。
  4. **枪突换侧与角落撤步**：新版在贴墙阈值 `EdgePinLanceThresholdPx = 28f` 时拒绝顶墙改为 `Volley`/向内转枪换侧；并在 `minEdge < 80f` 且 `!_justRetreated` 时插入最多 `48` tick 的 `CornerRetreat`（撤向中轴），会改变后续 Boss X 坐标与原脚本命中关系。
  5. **半血 `120 tick` 换相停手**：新版跨 `Hp <= 12` 时截断溢出伤害至 `Hp = 12` 并进入固定 `120` tick（1.0s）严格无敌停手（`IsPhaseTransitioning == true`，免疫普通斩、背击与弹反/协同击），原脚本在 `t=240..480` 持续站桩输出被无敌窗吞掉，导致后续伤害与阶段节奏全面错位。
  6. **破盾、死亡与手动校准**：破盾机制保持兼容（正面阻挡 `ShieldBlock`、非弹反背击 1 击破盾进 `264 tick` 失衡、2 发弹反光弹破盾进 `264 tick` 失衡、击杀置 `Alive=false, Active=false, State=Dead`）。独立挑战 `BuiltinLevels.Stage4` **不启用** `AwaitCalibration` 门禁，击杀后直接解锁终点；章节模式 `stage-4` 维持手动校准门禁。

#### (B) 现行源码内 `Enhanced = false`（独立挑战）vs `Enhanced = true`（章节增强）精确逐帧对照

| 关键节点 / 指标 | `Enhanced = false`（旧独立挑战 `stage-4`） | `Enhanced = true`（章节 `stage-4`） | 差异说明 |
| --- | --- | --- | --- |
| `Intro` / 首次 `Idle` | `60` / `48`（tick `108` 起枪突） | `60` / `48`（tick `108` 起枪突） | 一致 |
| P1 `TelegraphLance` / 锁向 | `62` tick，tick `41`（全局 `149`）锁向，tick `170` 突刺 | 同左 | 一致 |
| P1 `LanceLunge` | 最多 `48` tick，`540 px/s`（tick `218` 结束） | 同左 | 一致 |
| **首个行为分歧帧** | tick `218` 后 `_recoveryTicks = 0` → `Idle 48` → **tick `266`** 进 `TelegraphVolley` | tick `218` 后 `_recoveryTicks = 22` → `Idle 70` → **tick `288`** 进 `TelegraphVolley` | **`+22` tick 额外枪突惩罚后摇**（哈希于 tick `0` 即因 `h.Bool(Enhanced)` 不同） |
| P1 `TelegraphVolley` / 锁向 | `78` tick，tick `55` 锁角 | `78` tick，tick `55` 锁角 | 一致（全局起止差 `22` tick） |
| P1 `VolleyFire` 弹数与半径 | `3` 发 `{-14°, 0°, +14°}`，`310 px/s`，全部 `r = 6f` | `3` 发同角同速，中心弹 `r = 9f`（环弹） | 中心弹半径 `6 → 9` |
| 半血换相停手 | `Hp` 截断 `12`，`120` tick 严格无敌 + 亮盾 | 同左 | 一致 |
| P2 `TelegraphLance` / 锁向 | `48` tick，tick `32` 锁向，`44` tick `640 px/s` | 同左（结束后同样 `+22` tick 后摇） | 仅后摇 `+22` |
| P2 `TelegraphVolley` / 锁向 | `60` tick，tick `43` 锁角 | `60` tick，tick `43` 锁角 | 一致 |
| P2 `VolleyFire` 弹数与速度 | **`5` 发** `{-28°..+28°}` + 交替 `±5°` 偏置，奇/偶 `0.90x/1.00x`，`r = 6f` | **`6` 发**（同 5 发且中心 `r=9f` + 额外 `0.60x` 中心慢速环弹 `r=9f`） | 多 1 发慢速环弹 |
| 破盾 / 失衡 / 死亡 | 264 tick 失衡；击杀即 `Dead`；无 `AwaitCalibration` | 264 tick 失衡；击杀即 `Dead`；章内启用 `AwaitCalibration` | 一致（门禁由 `GameWorld`/剧情层控制） |
| 独立地图几何差异 | `BuiltinLevels.Stage4`：2 晶、无上翼平台、`x=5..10 / 29..34` 下台 | `MapLibrary.Build("stage-4")`：3 晶、含 `row 8` 上翼、`x=6..11 / 28..33` 下台 | 竞技场边界均为 `[2,37]`（`64..1216 px`） |

- **可通关性与兼容建议**：
  - 独立挑战 `stage-4`（`Enhanced = false`）机制完整且更简洁（无额外慢速环弹、无门禁锁），**完全保持可通关性**（已新增 `StandaloneStage4_EnhancedFalseAndClearGateContract` 校验）。
  - `ReplayStandardStage(4, 1038, 0, 2)` 判定为 **旧输入过期（`route4_v02.txt` 针对旧版 `66/54` 且无换相无敌的固定连斩脚本）**。
  - **推荐方案（选项 A）**：保留独立与章节统一的 `62/78/120` 节奏，待协调器/主集成实机跑通后重新录制更新 `route4_v02.txt` 并同步 `CampaignTests` 期望值。
  - **不推荐（选项 B）**：新增显式遗留配置开关回退 `66/54` 时序（禁止按测试名写特例）会分裂两套前摇肌肉记忆，增加维护成本。
  - **候选回放状态**：本子代理无执行引擎权限且无 `git` / 统一构建锁限制，未生成未经验证的 `route_stage-4_Archon_R2.txt`；**标待验证**，待协调器完成测试或主集成统一录制后补齐。

### R2.3 新增关键帧与回归测试（`Enemy_ArchonTests.cs`）
在完整保留原有 12 项测试的基础上，新增 2 项确定性单元测试（总计 14 项）：
1. `LegacyVsEnhanced_DivergenceAndKeyframesMatchContract`：逐帧断言 P1 `Intro(60)` → `Idle(48)` → `TelegraphLance(62)`（tick `149` 锁向）→ `LanceLunge(48)`（tick `218` 结束）→ 首个状态分歧帧 **tick `266` vs `288`（`+22` 后摇）** → P1 `Volley(78)`（`r=6f` vs `9f`）→ P2 `Lance(48, lock=32)` 与 `Volley(60, lock=43, 5发 vs 6发)`。
2. `StandaloneStage4_EnhancedFalseAndClearGateContract`：验证 `BuiltinLevels.GetStageById("stage-4")` 自动以 `Enhanced = false` 运行，走通半血 `120 tick` 无敌换相 → 背击破盾 `264 tick` 失衡 → 击杀 → `GoalReady == true` → 抵达终点 `(36,13)` 清关。

- **执行状态**：按并行约束未在本子任务内运行 `dotnet test`，待总协调器统一执行 `dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_ArchonTests"` 及全量回归。

### R2.4 给 Zhou 的设计审查意见（只读审查 `Zhou/Brain.cs`、`Zhou/TASK.md`、`Maps/knight/Room.cs`）

> 说明：以下为纯设计审查建议，**未修改任何 `Zhou/*` 或共享文件**，亦不建议新增第二套判定系统。像素换算基于 `Room_knight`（地面顶 `y=384 px`、`StalkerH=30` → 骑士中心 `cy=369 px`、`row 10` 短踏台顶 `y=320 px`、`row 9` 观察檐顶 `y=288 px`、`PlayerH=30`）。

1. **滞台识别（Platform dwell detection）**
   - **现状根因**：`Zhou/Brain.cs` 仅计算水平距离 `dx` / `absDx`，完全未读取 `dy`（`py - cy`），也无滞台计时。玩家站在 `row 10` 短踏台（`x=15..18` 或 `25..28`）时，`Player.Y = 290 px`，与 `GameWorld.cs:596` 的 `HammerSlam` 判定中心（`cy = 369 px`）垂直差 `79 px >> 43 px`；快波 `fastY = 375`（`[367, 383]`）与 P2 慢波 `slowY = 360`（`[351, 369]`）均比踏台脚底 `320 px` 低 **`31~47 px`**。同时 `x=17..18.84` / `x=25.5..26` 距骑士 `85~144 px <= ZhouSlamRange (146 px)`，导致周衡反复挥锤空打 16～20 次而玩家全程 0 受击。
   - **建议**：参照 `Archon` 显式区分 `playerAbove = dy < -HighAngleDyPx` 的思路，在 `Brain.cs` 读取 `dy` 并维护 `platformDwellTicks`（仅当玩家位于短踏台水平带 `x ∈ [14.5, 19.5]` 或 `[24.5, 29.5]` 且脚底高于地面 `0.6~2.2` 格时递增；落地或离开短台即衰减/清零）。**明确排除 `x=7..10` 远端观察檐**，保留其无风险观察十二灯与蓄力节奏的设计价值；同时设置短时躲波宽容窗（例如前 `90~120` tick 不立即追打），只惩罚持续赖台。

2. **预警可读性（Telegraph readability）**
   - **现状**：现有 `HammerWarn` 仅以 `""` / `"sweep"` / `"intercept"` 区分贴地竖砸、横扫与截击。
   - **建议**：若新增高位威胁（如反手撩锤或跃步截击），务必通过既有 `GameEventType.HammerWarn` 附带清晰 `Id`（如 `"uppercut"` / `"high_slam"`），提交给主集成映射上仰弧光/高位预警线；**切勿复用无 `Id` 的贴地竖砸预警**，否则玩家无法区分“跳台可躲”与“滞台必吃”。

3. **锁向时刻与防抖（Direction / target lock-in）**
   - **现状**：`Brain.cs:139` 已设 `6 px` 死区，但所有招式在第 1 tick 即全程锁向。
   - **建议**：常规贴地招式保留早锁向对新手友好；但对针对赖台玩家的新高位招式，建议参考 `Archon` 两段式蓄力（`LanceLockRatio = 0.65` / `VolleyLockRatio = 0.70`），采用 **前 55%~65% 追向瞄准 → 后 35%~45% 严格锁向**，兼顾“抓得住挂机赖台”与“主动走位必可躲”。

4. **脱险窗口与规避路径（Escape / counterplay windows）**
   - **现状**：`row 10` 短踏台本身为 `TileType.OneWay`，支持 `↓+跳` 下穿。
   - **建议**：高位威胁必须同时保留至少两条互补脱险线——例如 **① `↓+跳` 下穿回地面绕背** 与 **② 水平跃离短踏台**；不要用单一判定同时封死短台与正下方地面。普通贴地竖砸期间短踏台仍须安全有效。另需自查新增截击/高位招式对 `Map_knightTests.HoldingRightCannotCheesePastLivingKnight` 与 `DeliberateFailureAndRecoveryClearsStage` 中地面走位与死亡次数的影响，避免改变原测试契约。

5. **落空惩罚窗口（Whiff punish windows）**
   - **现状**：已有清晰的跪地/收锤 `Recover` 窗口（`Slam 42/30`、`Sweep 36/26`、`Intercept 42/34`），且破防通过 `ZhouResetPendingState()` 清空待发慢波。
   - **建议**：新增高位撩锤/跃步截击若落空，应给予 **不低于 `42~54` tick 的可惩罚恢复窗**（高于或持平普通垂锤），并在结束后延续 `_zhouMustReturnHome` 回位纪律，防止被诱骗至 `Pipe(28,12)` 墙角卡死。所有待发高位事件/投射物仍须在破防与死亡时由 `ZhouResetPendingState()` 统一清除。

6. **一阶段 vs 二阶段差异（Phase 1 vs Phase 2 differentiation）**
   - **现状问题**：二阶段虽把 `slowY` 上移至 `cy - 9 = 360 px`（与快波形成 `43.67 px` 地面跳跃净空），但对 `row 10` 短踏台（脚底 `320 px`）仍低 `40 px`，因此在**短踏台上一、二阶段体验几乎无差异**。
   - **建议**：
     - **P1（满血教学）**：维持“观察檐看节奏 + 短台躲快波”的主干教学；仅在玩家长时间滞台（如阈值 `~150~180` tick）时触发一次慢预警高位威胁，建立“短台非永久安全屋”认知。
     - **P2（半血升压）**：收紧滞台触发阈值（如 `~90~120` tick），可与地面快慢波组成“先逼上台、再撩高台（或反过来逼回地面接错拍波）”的节奏变化，并在连段末尾保留明确落空惩罚窗。
   - **确定性与共享接口提醒**：`Zhou/REPORT.md` 第 6 节已提及 `_zhou*` 内部字段尚未接入 `EnemyEntity.HashInto`；新增滞台计时与高位动作字段后，请一并向主集成提交完整哈希字段清单与事件坐标/时序约定（走既有 `GameEvent` + `GameWorld` 管线，**严禁新建第二套判定系统**，严禁全屏判伤、隔墙打击、瞬移或删除平台）。

### R2.5 证据路径与待验证项
- 修改/新增文件：
  - `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_ArchonTests.cs`（保留 12 项 + 新增 2 项）
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Archon/REPORT.md`（追加本节）
- 未改动文件：`BossArchon.cs`（指纹保持 `e3aee9901b06`）、`Zhou/*`、`GameWorld.cs`、`EnemyEntity.cs`、`Contracts.cs`、`Maps/*` 及所有既有测试。
- 待验证：
  - 协调器统一运行 `Enemy_ArchonTests`（14 项）、`Map_stage_4Tests` 及全量测试；
  - `route4_v02.txt` / 候选 `route_stage-4_Archon_R2.txt` 更新录制；
  - Unity `2022.3.62f3c1` 环境下 `Playtest.cmd` 打包与显示名统一（“东环执鸣” vs “墨骸执行者”）。

---

## R3 复验

### R3.1 范围、指纹与零改动声明
- **本轮原则**：严格执行“只补证据和候选建议，不改玩法源码”。**未修改任何 `.cs` 文件**（含 `BossArchon.cs`、`EnemyEntity.cs`、`GameWorld.cs`、`CampaignTests.cs`、`Enemy_ArchonTests.cs`），**未重编译 `DotNetTests`**。
- **验证方式**：在 scratch 目录构建轻量探针，直接 `<Reference>` 既有预编译 `ChronoEchoUnity/DotNetTests/bin/Debug/net8.0/ChronoEcho.Core.Tests.dll`，对独立与章节双模式执行真实确定性仿真（含 `30 / 60 / 144 Hz` 多帧率一致性复验）。
- **源码与输入指纹（SHA-256，统一 LF，前 12 位）**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Archon/BossArchon.cs`：`e3aee9901b06`（`38092 bytes`，与 R1/R2 完全一致）
  - `docs/playtest/route4_v02.txt`：`9f26179f1a4a`（`12456 bytes`，`1038` 行；与 `DotNetTests/bin/Debug/net8.0/Routes/route4_v02.txt` 原始 SHA-256 `DA5E788A431C...` 一致）
  - `docs/playtest/route_stage-4.txt`：`55e58438b2ca`（`15946 bytes`，`1139` 行；与 `DotNetTests/bin/Debug/net8.0/Routes/route_stage-4.txt` 原始 SHA-256 `168EBFDE12AA...` 一致）
- **保留与分工**：完整保留现有两阶段行为、换相 `120` 逻辑 tick 停手、正面相位盾与高台反制；显示名称统一（左上角“东环执鸣” vs 血条“墨骸执行者”）交主集成处理。

### R3.2 实测复现：`ReplayStandardStage(4, 1038, 0, 2)` 与旧 `route_stage-4.txt` 失败实证

> **对 R2 静态推断的实测修正**：R2 曾基于静态读码推测 `route4_v02.txt` 因 `62` vs `66` tick 前摇而错失首轮枪突弹反。**R3 真实仿真证明该推断有误**——`route4_v02.txt` 实际**成功弹反**了首轮枪突、**成功进入二阶段换相**、**成功破盾**，最终仅因停刀过早让首领以 **`1 HP`** 残血存活。

#### (A) 独立 `stage-4`（`BuiltinLevels.GetStageById("stage-4")`, `Enhanced = false`）+ `route4_v02.txt`（1038 tick）
- **初始**：`Boss Pos=(696.0, 384.0)`，`Facing=-1`，`Hp=24/24`，`Arena=[64, 1216]`，`Player=(134.0, 418.0)`，`GoalReady=False`，`AwaitCalibration=False`。
- **实测关键时间轴**：
  - `t=60`：`Intro → Idle`（`PL x=243.3`）
  - `t=108`：1st `TelegraphLance`（`PL x=339.3`，`Facing=-1`）
  - `t=149`：枪突**锁向**（`IsDirectionLocked=true`，`Telegraph=0.66`，`PL x=421.3`）
  - `t=170`：1st `LanceLunge`（`Telegraph=1.00`，`PL x=463.3`）
  - `t=203`：`PlayerHit`（`PL hp: 3 → 2`，`Boss x=547.5`）
  - `t=205`：**`BossStagger` + `Parry`（成功弹反！）**，`StaggerTicks=264`，`Boss x=538.5 → 545.4`
  - `t=253..421`：失衡期内玩家与残影连续输出，Boss `Hp: 24 → 13`
  - `t=445`：**`BossPhase2` 触发**，截断 `Hp=12`，`ShieldActive=1`，进入 `PhaseTransition`（`t=445..450` 含 `6` tick `HitstopTicks`，`t=451..570` 精确递减 `120` 个 Boss 逻辑 tick）
  - `t=571`：换相结束（墙钟跨度 `126` tick = `6 hitstop + 120 boss ticks`），恢复 P2 `Idle`
  - `t=590`：**`ShieldBreak(archon-0)` + `BossStagger`**，`Hp: 12 → 11`（`StaggerTicks=264`）
  - `t=625..763`：第 2 次失衡期内输出，Boss `Hp: 11 → 1`（`t=763` 最后一次命中，`PL x=584.1`）
  - `t=860`：失衡结束回 P2 `Idle`（`ShieldActive=1` 恢复，玩家已向右跑离 `PL x=778.1`）
  - `t=894`：1st `TelegraphVolley`（P2，`lock=937`，`VolleyFire=954`，`PL x=966.1`）
  - `t=1012`：2nd `TelegraphLance`（P2，`Facing=1`，`PL x=1082.1`）
  - **`t=1038`（脚本终点）**：`Cleared=False`，`BossAlive=True`，**`BossHp=1`**，`BossPhase=2`，`BossState=TelegraphLance`，`BossPos=(545.4, 384.0)`，`PlayerPos=(1134.1, 418.0)`，`PlayerHP=2`，`Deaths=0`，`GoalReady=False`，`Hash=2775402287`。
- **续跑 180 tick 原地待机（`t=1039..1218`）**：`+t=1060 LanceLunge` → `+t=1104 Idle (x=780.1)` → `+t=1138 TelegraphVolley` → `+t=1198 VolleyFire`，Boss 仍以 `Hp=1` 存活，无异常卡死。
- **失败根因定位**：旧输入 `route4_v02.txt` 在 **`t=751`** 提前停止攻击并全速奔向终点，恰差 **1 次挥刀（`1 HP`）** 未能击杀 Boss。

#### (B) 章节 `stage-4`（`MapLibrary.Build("stage-4")`, `Enhanced = true`）+ 旧 `route_stage-4.txt`（1139 tick）
- **实测结果**：**同样失败**！`EndTick=1139`，`Cleared=False`，`BossAlive=True`，`BossHp=15`，`BossPhase=1`，`BossState=LanceLunge`，`Deaths=1`，`PlayerHP=2`，`GoalReady=False`，`Hash=686337822`。
- **关键节点**：`t=108` `TelegraphLance`（`lock=149`, `lunge=170`）→ `t=203` `PlayerHit (hp 3→2)` → `t=211` `Parry + Stagger`（无残影输出，失衡期仅打到 `hp=18`）→ `t=538` P1 `TelegraphVolley`（`lock=593`, `fire=616`）→ `t=617` `PlayerHit (hp 2→1)` → `t=694` `TelegraphLance`（`lock=735`, `lunge=756`）→ **`t=760` `PlayerDie`（`Deaths=1`）**。
- **结论**：旧 `route_stage-4.txt` 已无法在当前 `BossArchon.cs` + 章节地图下通关，已过期。

### R3.3 首个分歧帧与兼容性实测对照
1. **纯 `BossArchon` 同输入对照（`Enhanced = false` vs `Enhanced = true`，固定玩家位置 `x=460, y=418`）**：
   - `t=60` 同入 `Idle`；`t=108` 同入 `TelegraphLance`；`t=149` 同锁向；`t=170` 同入 `LanceLunge`；`t=218` 同回 `Idle`（`x=480.0`）。
   - **首个哈希分歧帧**：**`t=1`**（`HashInto` 包含 `Enhanced` 字段）。
   - **首个状态分歧帧**：**`t=266`**——`Enhanced = false` 进入 `TelegraphVolley`，而 `Enhanced = true` 因 `LanceRecoveryExtraEnhanced = 22` 仍处于 `Idle`（至 **`t=288`** 才进入 `TelegraphVolley`）。
2. **兼容建议**：
   - 独立挑战与章节版均保持完整可通关性（下方 R3.4 已以真实 `30/60/144 Hz` 输入序列实证）。
   - **推荐（维持方案 A）**：保留当前 `BossArchon.cs` 的两阶段节奏（`62/78/120` + 章节额外 `+22` 后摇），由主集成更新过期的 `route4_v02.txt` 与 `route_stage-4.txt`（可直接采纳 `route_Archon_R3.txt` 对应段落或另行录制正式回放），同步更新 `CampaignTests` 期望 tick/hash。
   - **不推荐**：为兼容旧盲打脚本回退时序或按测试名写特例。

### R3.4 实测可通关候选路线与手动校准门禁验证（`route_Archon_R3.txt`）

| 路线段落 | 起始房间 / 模式 | 关键里程碑（120 Hz 逻辑 tick） | 终局与多帧率确定性（30 / 60 / 144 Hz） |
| --- | --- | --- | --- |
| **Section A**（6 列 CSV，**1067 行**） | 独立 `stage-4`（`BuiltinLevels.GetStageById("stage-4")`, `Enhanced = false`, `AwaitCalibration = false`） | 第 `1..750` 行与 `route4_v02.txt` 完全一致；`t=751/763/775` 续斩收尾。`Parry=205` → `P2Trans=445..571`（`120` boss + `6` hitstop）→ `ShieldBreak=590` → **`BossDie=775`** → `GoalClear=1067` | **`Cleared=True`**，`Tick=1067`，`Deaths=0`，`PlayerHP=2/3`，三帧率哈希均为 **`3502374516`**（完全一致） |
| **Section B**（7 列 CSV，**2039 行**） | 章节 `stage-4`（`new ChapterRun { Index = 4, Extension = 0 }.BuildRoom()`, `Enhanced = true`, 初始 `AwaitCalibration = true`） | `1stLance=108`（`lock=149`, `lunge=170`）→ `Parry=198` → `1stVolley=525`（`lock=580`，被半血打断）→ `P2Trans=595..721`（`120` boss + `6` hitstop）→ **`ShieldBlock=724`** → `P2Lance=756→804→Parry=810` → `P2Volley=1124` → **`ShieldBreak=1141`** → **`BossDie=1238`** → 校准前抵达 `Goal(36,13)`（`t=1495`）→ 回 `Socket(20,14)` 手动校准（`t=1771`）→ **`GoalClear=2039`** | **`Cleared=True`**，`Tick=2039`（`16.99s`），`Deaths=0`，`PlayerHP=3/3`，三帧率哈希均为 **`3289423028`**（完全一致） |

- **手动校准必需性实证（Section B）**：
  - `t=1238` 击杀 Boss 后保持 `AwaitCalibration = true`，于 **`t=1495`** 走抵 `Goal(36,13)`（`PlayerX=36.21 tx`）：实测 **`GoalReady=False`、`Cleared=False`**（终点保持锁定）。
  - 于 **`t=1771`** 返回 `Socket(20,14)`（`PlayerX=20.21 tx`）执行 `EastRing.Calibrate(story)`：首调返回 `True`、二调返回 `False`（幂等），写入 `Done=1`、`facility.ESCAPE_SHAFT=1`、`item.ITM-002=1`、`facility.LOST_17=17`；释放 `AwaitCalibration = false` 后 **`GoalReady=True`**，并于 `t=2039` 抵达 `Goal(36,13)` 通关。

### R3.5 实机预览截图核查（`preview.png`）
已通过 `read_file` 检视 `Playtests/map/stage-4/9a34978dfed64cfa82d942e3c51ebd21/CHRONO-ECHO_Data/preview.png`（`3.76 秒`，`生命 3/3`，`弹反 0 死亡 0`，`记忆 0/10`）：
- **显示名差异确认（交主集成统一）**：
  - 左上角标题为 `东环执鸣`（源自 `GameBootstrap.cs:1292` / `BuiltinLevels.cs:387` / `Maps/stage-4/Room.cs:7`）。
  - 顶部横幅提示为 `东环圣堂 · 观察首领枪势与预警线`（源自 `Maps/stage-4/Room.cs:30`）。
  - 底部 Boss 血条为 `墨骸执行者 / 阶段 1   长枪蓄力 · 突刺时按 J   24/24`（源自 `GameBootstrap.cs:1457` 与 `BossArchon.cs:148`）。
- **构图与机制核查**：红线长枪预警清晰指向左侧玩家，下方左右低台与上方 `row 8` 双翼均可见，无明显墙体/刺障碍阻挡枪突或齐射；右下角带 `trial version` 水印。

### R3.6 证据路径与待主集成项
- **本轮新增/更新文件（仅限 `Archon/` 目录）**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Archon/REPORT.md`（追加本节，完整保留 R1/R2）
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Archon/route_Archon_R3.txt`（双段实测可通关候选路线）
- **探针与临时输出（scratch 目录，不入库）**：
  - `C:\Users\ASUS\.gemini\antigravity\brain\0b0dc798-c15a-4fe9-b4d5-858f98aac396\scratch\r3_archon\`（含 `.csproj`、`Program.cs`、`Program.cs.bak`、`standalone_clear.txt`、`chapter_clear.txt`）
- **参考截图**：
  - `Playtests/map/stage-4/9a34978dfed64cfa82d942e3c51ebd21/CHRONO-ECHO_Data/preview.png`
- **交主集成事项**：
  1. 统一左上角 `东环执鸣` 与 Boss 血条 `墨骸执行者` 文案（建议同步检查 `BossArchon.cs:148` 与 `GameBootstrap.cs:1292,1457`）。
  2. 决定是否采纳 `route_Archon_R3.txt` 更新正式 `Routes/route4_v02.txt`（及 `CampaignTests` 期望 tick/hash）与 `Routes/route_stage-4.txt`。
  3. 后续 Unity `2022.3.62f3c1` 正式构建与人工试玩终验待主集成串行执行。
