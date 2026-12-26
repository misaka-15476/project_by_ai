# REPORT — 铜甲盾卫 · Shield (`EnemyKind.Shield`)

## 1. 基本信息与基线说明

- **模块 ID**：`Shield`（`EnemyKind.Shield` · `Brain.cs`）
- **保留基线**：`MaxHp = 3`、`ShieldStunTicks = 240`（`EnemyEntity.cs` 未改动）、`W = 26f`、`H = 34f`
- **环境说明**：
  - 当前环境无 `git`，无独立提交号，请以改动文件清单为准。
  - 本机未安装 `Unity 2022.3.62f3c1`，因此 `Playtest.cmd` / `Playtests/enemy-Shield.zip` 构建及实机截图**待安装 Unity 后补跑**。
  - 既有 `CombatTests.ChapterRoute` 失败属历史基线问题，本模块未触碰。
  - 按并行约定，本回合未单独执行 `dotnet build` / `dotnet test`，由主集成在全部模块完成后统一跑测。
- **严格改动文件清单**（仅以下 3 个文件）：
  1. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/Brain.cs`
  2. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/REPORT.md`
  3. `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_ShieldTests.cs`
- **命名隔离**：所有新增枚举/字段/常量/私有方法均以 `Shield` / `_shield` 为前缀，编译进 `public sealed partial class EnemyEntity` 零重名冲突；保持 `private void UpdateShield(EnemyUpdateContext ctx)` 签名不变；纯 C# 9.0、无 Unity API、无非确定随机、无系统时钟。

---

## 2. 守线模型与分档进阶

### 决策优先级
1. **死亡**（`EnemyEntity.Update()` 先行拦截：`!Alive` → `Dead`）
2. **受控 / 失衡**（`Stunned`）：涵盖两类——背击/弹反破盾眩晕（`240` tick）与冲锋撞墙失衡（`80` tick，`ShieldMove.WallRecoil`）；期间 `ShieldActive = false`、`IsHazardousContact() == false`、水平速度按 `0.85f` 衰减，结束时自动恢复 `ShieldActive = true` 并给短暂缓冲冷却（破盾 `18` tick / 撞墙 `24` tick）。
3. **已承诺招式**（`Telegraph` → `Lunge` → `Recover`）：全程**严禁翻转 `Facing`**。
4. **新决策**（`Alert` / `Patrol`）：记录防守中心 `HomeX` 与最近威胁方向 `_shieldThreatDir`。

### 防抖与守线钳制
- **视线遮蔽**：`ShieldHasWallBlockingSight` 使用 `Physics2D.RaycastWorld` 检测墙体遮挡（确保 `pendulums` 中 `shaft-guard` 不会被石墩 `(73,19)` 后方的玩家无意义引爆撞墙）。
- **后方威胁延迟转身**：目标在背后时保持当前朝向并累加 `_shieldTurnDelayTicks`，需持续停留 `ShieldTurnDelayTicks` 才转身；正上方跳越死区（`|dx| <= 14f && |dy| > 24f`）不触发转身且缓慢衰减计数，避免残影/玩家跳头时 1 帧原地抖动；若冲锋越位导致同层玩家贴身落在身后（`|dy| <= 24f`），仍经延迟转身重新接敌，避免永久卡死。
- **守线范围**：
  - 巡逻严格折返于 `HomeX ± PatrolRangePx`。
  - 警觉推进、盾击、冲锋统一钳制于 `HomeX ± (PatrolRangePx + 16f)`（`ShieldWithinGuardZone`），绝不无限追击。
  - **台沿止步**：巡逻、警觉推进、盾击、冲锋全部检查 `HasFloorAhead(ctx.Level, Facing)`；单格孤岛巡逻额外检查另一侧有地面才翻转，避免原地翻转抖动与坠落。

### 分档进阶（`_tier = 0..4`，由 `ChapterRun.Zone` 传入）
| 档位 | 代表房间 | 解锁招式 | 后方转身延迟 | 盾击恢复 / 冷却 | 冲锋恢复 / 冷却 | 特殊行为 |
| --- | --- | --- | --- | --- | --- | --- |
| 低档（`tier 0`） | `canal` | 巡逻推进 + 近距缩肩盾击 | `30` tick (`0.25s`) | `44` / `72` tick | 未解锁 | 一次只教一种威胁（举盾逼近与近距盾击） |
| 中档（`tier 1..2`） | `pendulums` / `stage-3` | + 中距蹬地冲锋 + 撞墙失衡 | `26` / `22` tick | `41–38` / `66–60` tick | `52–48` / `84–76` tick | 引入中距诱冲撞墙（`80` tick 破防窗口） |
| 高档（`tier 3..4`） | `stage-5` / `stage-4` | 同中档 + 有条件连段施压 | `18` / `14` tick（仍 > 0 防抖） | `35–32` / `54–48` tick | `44–40` / `68–60` tick | 盾击**完整恢复结束后**，若玩家仍居正面中距，冷却缩短至 `20` tick 接冲锋，始终保留完整可惩罚空窗 |

---

## 3. 招式参数表（120 Hz 逻辑 tick）

| 招式 (`ShieldMove`) | 解锁档位 | 触发距离 (`\|dx\|` / `\|dy\|`) | 预警 | 锁向时刻 | 有效帧 | 碰撞/推进范围 | 恢复 | 冷却 | 可弹反性 | 可打断性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 近距缩肩盾击 (`Bash`) | `tier 0..4` | `<= 68px` / `<= 52px`（正面且落地） | `42` tick (`0.35s`) | 进入 `Telegraph` 即锁 | `14` tick (`~0.12s`) | 身体前推 `190 px/s`（约 `22px`，受台沿/守线钳制） | `44 - 3*tier`（下限 `30` tick） | `72 - 6*tier`（下限 `42` tick；高档中距连段 `20` tick） | 否（近身接触判定，非弹丸） | 正面普攻被格挡（`ShieldBlock`）；背击 / 弹反弹丸破盾打断（`240` tick 眩晕） |
| 中距蹬地冲锋 (`Charge`) | `tier 1..4` | `76..185px` / `<= 52px`（正面、落地、前方有地且守线有余量） | `66` tick (`0.55s`) | 进入 `Telegraph` 即锁 | `42` tick (`0.35s`) | 身体冲锋 `270 + 12*tier px/s`（受台沿/守线/墙体钳制） | `56 - 4*tier`（下限 `40` tick） | `92 - 8*tier`（下限 `56` tick） | 否（接触判定；诱撞墙为无资源反制） | 撞墙立即进入 `80` tick 失衡；背击 / 弹反弹丸破盾打断（`240` tick 眩晕） |
| 撞墙失衡 (`WallRecoil`) | `tier 1..4` | 冲锋中 `ApplyGroundPhysics` 返回 `hitX == true` | — | 保持冲锋方向并反向弹退 `95 px/s` | `80` tick (`0.67s`) 破防窗口 | `ShieldActive = false`、`IsHazardousContact() == false` | 结束自动恢复举盾并附加 `24` tick 冷却 | — | — | 期间正面/背面均可直接造成 `2x` 惩罚伤害，不重置为 `240` tick |
| 破盾眩晕（由 `EnemyEntity.Damage` 触发） | 全档位 | 背击或弹反弹丸命中 | — | — | `240` tick (`2.0s`) 破防窗口 | `ShieldActive = false`、`IsHazardousContact() == false` | 结束自动恢复举盾并附加 `18` tick 冷却 | — | — | 期间正面/背面均可直接造成 `2x` 惩罚伤害 |

---

## 4. 四条行为轨迹与测试覆盖 (`Enemy_ShieldTests.cs`)

已在 `Enemy_ShieldTests.cs` 编写覆盖测试（待主集成统一执行 `dotnet test` 后回填实际 PASS 日志）：

| 轨迹 / 场景 | 测试方法 | 预期结论（无无限循环/防抖） |
| --- | --- | --- |
| 静止（`dx = +100px`，`720` tick / `6s`） | `FourTrajectoriesStayBoundedWithNoInfiniteLoops` | 稳定执行 `2..6` 次完整攻击循环；首次冲锋越位至守线后经延迟转身继续接敌（`flips <= 4`，无抖动），不越守线。 |
| 持续后退（`dx = +140..+350px`，`600` tick） | `FourTrajectoriesStayBoundedWithNoInfiniteLoops` | 推进到 `HomeX + PatrolRangePx + 16px` 即停，出 `AlertRangeX (210px)` 后回落 `Patrol`，不无限追。 |
| 反复跳过头顶（正弦越顶，`600` tick） | `FourTrajectoriesStayBoundedWithNoInfiniteLoops` | 始终接地，死区+延迟转身抑制抖动，`flips <= 10`，无逐帧翻向。 |
| 反复贴墙/边（墙在 `tx=14`，`720` tick） | `FourTrajectoriesStayBoundedWithNoInfiniteLoops` | 绝不穿墙，单次连续 `Stunned <= 80` tick、单次连续 `Telegraph <= 66` tick，无死锁。 |
| 诱冲撞墙 → `80` tick 破防 | `MidTierCharge66TicksHitsWallFor80TickStaggerAndIsPunishable` | `66` tick 预警锁向 → 撞墙进入 `WallRecoil` → 正面可打 `2x` 伤害 → 严格 `80` tick 后恢复举盾。 |
| 背击 / 弹反破盾 → `240` tick 眩晕 | `BackstabAndParriedBulletBreakShieldFor240TickStun` | 正面普攻触发 `ShieldBlock`；Echo 背击与正面弹反弹丸均触发 `ShieldBreak` 并眩晕 `240` tick。 |
| 台沿止步（巡逻/警觉/冲锋/单格孤岛） | `LedgeStopDuringPatrolAlertAdvanceAndCharge` | 四种情况均不坠崖，单格孤岛翻转次数 `0`。 |
| 后方延迟转身防抖（`tier 0` & `tier 4`） | `DelayedRearTurnPreventsFacingJitter` | 5 tick 交替穿背与头顶 ±8px 抖动均 `0` 次翻向；持续背身严格在 `30` / `14` tick 转身。 |
| 高档连段空窗 | `HighTierConditionalChainStillKeepsRecoverWindow` | `tier 4` 盾击仍保留完整 `32` tick 恢复空窗，之后 `20` tick 冷却衔接冲锋。 |
| 联测房间（`canal` / `stage-3` / `pendulums`） | `CoTestRoomsCanalStage3AndPendulumsGuardContractsHold` | `sluice-guard`、`s3-e1`、`s3-e3` 均存活接地且守线稳定；`shaft-guard` 右沿严格 `< 74.0` 格。 |

---

## 5. 美术交接清单（仅盘点，未修改/删除）

位于 `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/` 的现有待切原图（6 张，对应 `docs/GEMINI_ENEMIES.md`）：

| 文件名 | 大小（bytes） | `.meta` 状态 | 对应动作行（`GEMINI_ENEMIES.md`） |
| --- | ---: | --- | --- |
| `Shield_01.jpg` | 2,372,863 | 已存在 | 站岗 / 警觉 / 列盾 / 撤盾 |
| `Shield_02.jpg` | 2,339,555 | 已存在 | 巡逻上半 / 巡逻下半 / 举盾推进 / 防御后撤 |
| `Shield_03.jpg` | 2,314,272 | 已存在 | 盾击蓄势 / 盾击释放 / 收招 / 背击硬直 |
| `Shield_04.jpg` | 2,378,707 | 已存在 | 冲锋预备 / 冲锋循环 / 撞墙 / 反向挥拳 |
| `Shield_05.jpg` | 2,376,239 | 已存在 | 挡轻击 / 挡重击 / 交错破盾 / 破盾眩晕 |
| `Shield_06.jpg` | 2,247,854 | 已存在 | 重组盾锁 / 招架落败 / 战败上半 / 战败下半 |

现用回退贴图参考：`ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies_Master/Enemies_Master_r2_c0.png`。
新切片输出目录约定：`ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Shield/`（待原图抠图切片后交付帧表、锚点与脚底对齐预览）。

---

## 6. 待主集成接入的共享接口补丁

以下共享文件本模块未修改，供主集成 Codex 合并接入：

### 6.1 `EnemyEntity.cs` — `HashInto` 与 `ToView` 补丁

在 `EnemyEntity.HashInto(Fnv1aHasher h)` 中补充盾卫新增确定性状态：

```csharp
if (Kind == EnemyKind.Shield)
{
    h.Int((int)_shieldMove)
     .Int(_shieldThreatDir)
     .Int(_shieldTurnDelayTicks)
     .Bool(_shieldWallStagger);
}
```

（可选）若表现层需要区分盾击、冲锋、撞墙失衡动画，在 `Contracts.cs` 的 `EnemyView` 增加 `public ShieldMove ShieldAction;`，并在 `EnemyEntity.ToView()` 增加：

```csharp
ShieldAction = ShieldAction,
```

### 6.2 可选扩展（非阻塞）

- **`GameEventType.ShieldWallSlam`**：目前冲锋撞墙失衡未复用 `GameEventType.ShieldBreak`（避免误发 `250` 风格分），若音效/震屏需要单独反馈，可在 `Contracts.cs` 新增 `ShieldWallSlam` 事件并在 `Brain.cs:ShieldEnterWallStagger` 派发。
- **`EnemyUpdateContext` 暴露残影位置**：若后续需要让**空闲未攻击的残影**也作为后方声源诱导盾卫延迟转身，可在 `EnemyUpdateContext` 增加 `EchoRect` / `EchoAlive` 供 `UpdateShield` 感知；当前残影仍可通过背击伤害（`fromEcho: true`）稳定触发 `240` tick 破盾眩晕。

---

## R2 复验

### 1. 环境与基线核对
- **工作文件指纹**（SHA-256，前 12 位，复验前已核对一致）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/Brain.cs`：`16AB328D1065`（**未修改**，遵照 Codex 复核结论「保留盾卫行为，不要重做整个模块」）。
  - `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_ShieldTests.cs`：`A69B443913E4`（保留原有 8 项测试完整不变，追加 3 项 R2 最高档复验测试）。
- **环境限制**：
  - 当前工作区无 `git`，无独立提交号；
  - 本机未安装 `Unity 2022.3.62f3c1`，`Playtest.cmd` / 实机截图待主集成或安装对应 Unity 后补验；
  - 按并行规范，本子任务未执行 `dotnet test` / `dotnet build`，待主集成统一编译跑测回填实际 PASS 结果。
- **修改文件清单**（严格限定专属文件）：
  1. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/REPORT.md`（追加本节，完整保留 R1）
  2. `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_ShieldTests.cs`（保留原 8 项 + 新增 3 项 R2 复验）
  - 未修改 `Brain.cs`、`EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`、`Contracts.cs` 或任何 `Maps/*`；未伪造未实跑的 `route_stage-3_Shield_R2.txt`。

---

### 2. `CampaignTests.ReplayStandardStage(3, 1410, 1, 1)` 首个分歧定位与单换/组合对比

#### 2.1 输入与关卡上下文
- **回放文件**：`ChronoEchoUnity/DotNetTests/bin/Debug/net8.0/Routes/route3.txt`（共 `1410` tick）。输入为固定盲推序列：全程 `MoveX = 1, MoveY = -1, JumpHeld = true`（因 `|-1| >= |1|`，所有斩击均为上撩 `Rising` 斩），每 `24` tick 斩击一次（tick `0, 24, 48, ...`），仅在 tick `634 / 1117 / 1255` 跳跃、tick `1181` 冲刺，全程零残影按键（`EchoPressed = 0`）。
- **关键挡位核对**：`CampaignTests.ReplayStandardStage` 直接加载 `BuiltinLevels.BuiltinStages[2]`，此时 **`Level.Chapter == false`**，因此 `stage-3` 全场敌人均以 **`_tier = 0`** 运行（`GameWorld.RebuildWorldEntities`）；**冲锋（`Charge`）在单关模式未解锁**，仅有巡逻推进与近距缩肩盾击（`Bash`）。（章节模式 `ChapterRun.Zone("stage-3") == 2`，才会解锁中距冲锋。）
- **旧版对照基准**：`assert/enemyAB/Core/Enemies/Shield/Brain.cs`（旧 `UpdateShield`：无 `Bash` 预警、无冲锋、无转身延迟，警觉期以 `74 px/s` 持续逼近）与 `assert/enemyAB/Core/Enemies/Turret/Brain.cs`（旧 `SharedFiringCycle`：`78` tick 蓄力、末 `12` tick 锁向、`108` tick 恢复）。
- **`stage-3` 关键敌人坐标**：
  - `s3-e1`：`Shield`, `(14, 14)`, `PatrolRange = 3`, `Facing = -1`（`HomeX = 464`, 守线 `[368, 560]`, 地面 `y = 480`）
  - `s3-t1`：`Turret`, `(20, 11)`, `Facing = -1`（`(656, 368)`）
  - `s3-e3`：`Shield`, `(55, 11)`, `PatrolRange = 2`, `Facing = -1`（`HomeX = 1776`, 平台 `51..62` 行 `12`, 地面 `y = 384`）

#### 2.2 首个分歧与四组合静态推演对比
> 说明：因并行约束未运行 `dotnet test`，下表数据由精确对齐 `GameWorld.Step`、`PlayerController`（含 `FindParryReflectDir` 自动回弹至最近敌人、`Hitstop`/`SlowMo` 与受击击退）、`Brain.cs` 与 `Turret/Brain.cs` 的确定性 Python 静态推演得出，供主集成跑 `dotnet test` 复核精确 tick 与哈希。

| 组合 | 首个分歧 tick | 冲锋 / 盾击 / 转身变化 | 破盾与受击时序 | 结果判定 |
| --- | --- | --- | --- | --- |
| **基线（旧 Shield + 旧 Turret）** | — | 无 `Bash`；`s3-e1` 警觉期持续左移 `74 px/s` | `t=129` 首次格挡 → `t=159` 首次接触掉血（`hp=2`） → `t=231` 二次接触掉血（`hp=1`） → `t=267` 上撩斩恰好弹反 `s3-t1`（`t=151` 发射）子弹命中 `s3-e1` **破盾（`240` tick 眩晕）** → `t=313` 击杀 `s3-e1` | 旧回放预期基线（玩家残血 `1 HP` 推进） |
| **盾卫单换（新 Shield + 旧 Turret）** | **`t=116`**（`\|dx\|=67.3 <= 68 px`, `\|dy\|=2 <= 52 px`） | `tier=0` **无冲锋**；`s3-e1` 停步进入 `Bash` 预警 `42` tick（`Vx=0`），`t=158` 释放 `14` tick 盾击（`190 px/s`），`t=172` 进入 `44` tick 恢复；未触发转身 | 首次格挡延后至 **`t=133`**（`+4` tick，`sx=388.2` vs `379.6`）；首次接触延后至 **`t=165`**（`+6` tick）；二次接触延后至 **`t=237`**（玩家东移约 `+20 px`）。**`t=263` 旧炮塔子弹撞上无敌帧中的玩家被吞掉，错失 `t=267` 弹反破盾窗口**；`s3-e1` 满盾于 `t=288` 发动第二次 `Bash` 并击杀玩家 | **旧输入过期导致失败**（非盾卫逻辑 Bug；`route3.txt` 依赖旧版偶发盲斩弹反时机） |
| **炮塔单换（旧 Shield + 新 Turret）** | `t=121`（炮塔首射提前） | 盾卫维持旧移动 | `s3-t1` 由 `78` tick 缩短为 `48` tick 收光，`t=121` 首射；玩家 `t=227` 提前弹反破盾，`t=265` 击杀 `s3-e1`，余 **`2 HP`** | 血量/哈希与旧挑战预期不一致 |
| **盾卫 + 炮塔组合（新 Shield + 新 Turret）** | 盾卫仍于 **`t=116`** 进 `Bash`；炮塔 **`t=121`** 首射 | 盾卫 `Bash` 节奏同单换（`t=133` 格挡、`t=165` 接触、`t=172` 恢复） | 新炮塔 `t=121` 子弹在 **`t=223`** 落入玩家周期斩击窗口（`t=217..230`），自动回弹命中 `s3-e1` **破盾**，`t=265` 击杀，玩家余 **`2 HP`** | 与旧 `1 HP / hash` 不同，但**双新组合反而更易通过 `s3-e1`**，证明 `Shield` 单换无设计缺陷 |

- **结论归类**：`CampaignTests.ReplayStandardStage(3, 1410, 1, 1)` 标注为 **旧输入过期**。保留当前 `Brain.cs` 行为不变；建议主集成在统一跑测确认后，按正式版双新（盾卫 + 炮塔）重新录制或更新 `stage-3` 标准回放（例如：在 `s3-e1` `Bash` 预警时跳越绕背，或精准迎弹弹反破盾，或用残影夹击破盾）。候选回放路径约定为 `route_stage-3_Shield_R2.txt`（待主集成使用 `GameEngine` 实际验证落盘，本轮不虚构未校验输入）。
- **复现命令**（供主集成统一执行）：
  - `dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_ShieldTests"`
  - `dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~CampaignTests.ReplayStandardStage"`

---

### 3. R2 最高档（`_tier == 4`）复验测试补充 (`Enemy_ShieldTests.cs`)

在完整保留原 8 项测试基础上，追加以下 3 项专项复验用例：

| 新增测试方法 | 覆盖要点 | 预期断言 |
| --- | --- | --- |
| `HighTier4ChargeWallSlamStaggerAndPostStaggerCooldown` | `_tier == 4` 冲锋撞墙失衡 + 失衡后缓冲冷却 | `66` tick 锁向预警 → `318 px/s` 高速撞墙（`< 42` tick）→ `WallRecoil` `80` tick 失衡、`ShieldActive=false`、`!IsHazardousContact()` → 正面 `2x` 惩罚伤害不重置计时 → 严格 `80` tick 恢复举盾并附加 `24` tick 冷却 |
| `HighTier4ComboFullRecoveryWindowsAndGroundedRearTurn` | `_tier == 4` 连段双端可惩罚空窗 + 接地延迟转身 | `Bash` 预警 `42` / 有效 `14` / **完整恢复 `32` tick**（锁向）→ 连段冷却 `20` tick → `Charge` 预警 `66` / 守线截停 / **完整恢复 `40` tick**（锁向）→ 接地后方威胁严格 **`14` tick** 延迟转身且 `60` tick 冷却期内不瞬发再攻 |
| `HighTier4OppositeSidePincerParryBreakAndLedgeStop` | 玩家 + 残影反向夹击、反弹破盾打断冲锋、高档悬崖止步 | 前/后每 `5` tick 交替 `0` 次翻向抖动；玩家正面被 `ShieldBlock` + 残影（`fromEcho: true`）背刺破盾 → **`240` tick** 眩晕期间面对玩家朝向稳定不抖动；正面弹反弹丸立即打断 `Charge` 预警并清空 `Telegraph` → 严格 **`240` tick** 眩晕；`_tier == 4` 高速冲锋遇台沿严格止步于 `13 * Tile` 前不坠落 |

---

### 4. 精英盾卫保护后排设计方案（仅文档，不扩展敌人类型、不改公共调度）

#### 4.1 站位规则（相对于被保护后排，如 `Turret` / `Relay` / 远程单位）
- **锚点偏移**：以被保护友军中心 `allyX` 为参考，在友军朝向威胁一侧前出 **`52..76 px`**（约 `1.6..2.4` 格）形成「护卫锚点 `guardX`」；若存在地形高差，仅保护垂直高度差 **`|allyY - shieldFootY| <= 96 px`** 的同层/低半层后排（悬空高台炮塔如 `s3-t2` 不强制跨层空守）。
- **面向与防遮挡**：举盾常态始终面向**威胁方向**（背靠后排）；与友军保持最小间距 **`>= 36 px`**，避免碰撞盒重合导致玩家一次斩击同时覆盖两体；自身推进仍严格服从 `HomeX ± (PatrolRangePx + 16f)` 与 `HasFloorAhead` 悬崖止步约束，不得为护卫坠崖或脱离房间守线。
- **威胁介入距离**：当玩家进入后排受威胁半径（如 `|playerX - allyX| <= 220 px` 且玩家位于后排正面射界或正在接近）时，盾卫从 `Patrol` 切入轻量 `GuardAnchor` 站位，以 `ShieldAlertSpeed` 滑步补位至 `guardX`（接近锚点 `<= 10 px` 即静止立盾，禁止来回微晃）。
- **招式收束**：保护模式下优先使用短推 **`Bash`**（护门截击），仅在 `|dx| >= 84 px` 且前方仍有地面/未越出 `guardX + 48 px` 时允许中距 **`Charge`**，防止冲锋过远把后排彻底暴露给玩家冲刺绕背。

#### 4.2 退出 / 解除护卫条件（Disengage Rules）
满足任一条件即刻退出护卫锚点逻辑，回落到标准盾卫守线模型（并附 **`45` tick 重绑定冷却**，防止边界反复横跳）：
1. **后排死亡或失活**：`!ally.Alive` 或友军被移除/超出房间激活区。
2. **硬控 / 破防**：盾卫进入破盾眩晕（`240` tick）、冲锋撞墙失衡（`80` tick）、或世界冻结（`FreezeTicks > 0`）。
3. **地形不可达 / 越界**：`guardX` 超出盾卫 `HomeX ± (PatrolRangePx + 16f)`、前方无支撑地面（`!HasFloorAhead`）或被实心墙隔断视线超过 `120` tick。
4. **双面夹击失位**：玩家与残影分居盾卫两侧且后排被玩家贴近（`< 32 px`）时，保持延迟转身防抖并退出死守锚点，避免出现「永远背对玩家挨打」或「原地鬼畜翻向」。
5. **脱战超时**：威胁连续离开后排半径 `240` tick（`2.0s`），自动解除护卫站位并回归各自 `HomeX` 巡逻。

#### 4.3 所需动作帧清单（沿用 `docs/GEMINI_ENEMIES.md` 命名与脚底锚点规范）
基础帧复用既有 `Shield_01.jpg`..`Shield_06.jpg` 规划，精英护卫阶段仅新增 4 组可读姿态（共 `10–12` 帧，脚底居中对齐、`Sliced/Enemies/Shield/` 按两位序号命名）：
- `guard_anchor_01..02`：沉肩蹲姿扎根立盾（与普通 `GuardAdvance` 区分，明确传达「正在护卫后排」意图）
- `intercept_step_01..02`：横滑补位步（快速移动至 `guardX` 时的受控拖步，脚底不离地）
- `ally_cover_block_01..02`：护卫格挡受震（正面替后排挡下普攻/弹丸时的亮铜火花反馈帧）
- `protect_break_01..02`：护卫连结断裂（后排阵亡或破盾瞬间，盾面符纹熄灭并转入既有 `破盾眩晕` / 独立巡逻）

> 若美术资源尚未切片完成，可先用既有 `Enemies_Master_r2_c0.png` 配合脚下连线/光环提示（由表现层处理）完成玩法验证。

#### 4.4 所需共享接口快照提案（仅提案，未修改公共文件）
保持盾卫 `Brain.cs` **纯读取快照、零跨实体写操作、零遍历可变 `GameWorld.Enemies`** 的确定性原则，建议主集成在后续版本评估以下最小只读接口：

```csharp
// Contracts.cs（只读快照，仅由 GameWorld 每 tick 填充）
public struct GuardAllySnapshot
{
    public bool Active;
    public int AllyIndex;        // 仅用于调试与哈希，不持引用
    public float CenterX;
    public float CenterY;
    public int Facing;
    public bool UnderThreat;     // 由队伍调度层判定（例如后排处于 Charge/被接近）
}

// EnemyUpdateContext（可选追加只读字段）
public GuardAllySnapshot GuardAlly;
public bool EchoAlive;           // 可选：使空闲残影也可作为后方声源触发延迟转身
public RectF EchoRect;
```

- **哈希同步（`EnemyEntity.HashInto`）**：除 R1 已列出的 `_shieldMove`、`_shieldThreatDir`、`_shieldTurnDelayTicks`、`_shieldWallStagger` 外，若后续接入精英护卫模式，再追加 `Bool(_shieldGuardingAlly)`、`Int(_shieldGuardDisengageCooldown)`、`Int(_shieldProtectedAllyIndex)`。
- **调试与表现层（`EnemyView` / `GameEventType`）**：可选新增只读 `public bool ShieldGuardingAlly;`（用于绘制后排连线/盾面符纹）与 `GameEventType.ShieldWallSlam`（避免复用 `ShieldBreak` 误发 `250` 风格分）。
- **调度归属**：后排分配规则（1 盾卫最多绑定 1 后排、优先就近 `Relay > Turret`）由主集成的公共队伍调度统一计算并填入 `GuardAllySnapshot`，`Shield/Brain.cs` 仅负责执行站位、招式与退出状态机。

---

### 5. 未决事项清单
- **主集成待跑**：`dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_ShieldTests"`（含新增 3 项，共 11 项）及关联 `CampaignTests.ReplayStandardStage`、全量测试；并在确认双新行为后更新 `stage-3` 正式回放。
- **待接入共享补丁**：R1 第 6 节的 `EnemyEntity.HashInto` 补丁及本节第 4.4 节的只读快照提案（视后续精英护卫排期决定是否合入）。
- **待补实机证据**：当前机器无 `Unity 2022.3.62f3c1`，`Playtest.cmd`、预警/命中或脱险/恢复三段截图与人工试玩**待验证**；美术原图 `Shield_01.jpg`..`Shield_06.jpg` 切片**待制作/导入**。

---

## R3 复验

### 1. 源码版本、输入与执行环境
- **本轮约束**：仅补真实运行证据、兼容建议与独立挑战候选输入；**未修改任何 `.cs` 源码**，**未重建 `DotNetTests`**，**未改正式成绩基线或章内炮位**。
- **关键文件指纹（SHA-256，统一 LF，前 12 位）**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/Brain.cs`：`16ab328d1065`（`2026-12-21 19:28:27`）
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/Brain.cs`：`96977643cb05`（`2026-12-22 03:22:52`）
  - `docs/playtest/route3.txt`：`eec0cb2cc52c`（与 `DotNetTests/bin/Debug/net8.0/Routes/route3.txt` 一致，`1410` 行）
- **预编译测试程序集**：直接 `<Reference>` `ChronoEchoUnity/DotNetTests/bin/Debug/net8.0/ChronoEcho.Core.Tests.dll`（`2026-12-22 03:27:50`，晚于上述两份源码）。
- **测试入口与关卡**：独立单关 `BuiltinLevels.GetStageById("stage-3")`（`Chapter = false`，`_tier = 0`；全部 6 名敌人：`s3-e1` Shield、`s3-t1` Turret `SingleShot=True`、`s3-e2` Stalker、`s3-t2` Turret `SingleShot=True`、`s3-e3` Shield、`s3-t3` Turret `SingleShot=True`）。
- **证据位置**：
  - 探针工程：`C:\Users\ASUS\.gemini\antigravity\brain\0b0dc798-c15a-4fe9-b4d5-858f98aac396\scratch\r3_shield\`（`r3_shield.csproj`、`Program.cs`、`telemetry.txt`）
  - 独立挑战候选输入：`ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/route_Shield_R3.txt`（起始房间：`stage-3` 独立单关）

---

### 2. 预期 vs 实测对比（`ReplayStandardStage(3, 1410, 1, 1)` + `route3.txt`）

| 指标 | 旧基线预期 | R3 实测（`GameWorld.Step` / `GameEngine` 30·60·144 Hz） | 差值 / 备注 |
| --- | ---: | ---: | --- |
| 通关 tick | `1410` | **`1391`**（`11.5917 s`） | **`-19` tick**（更快通关） |
| `DeathCount` | `1` | **`1`** | 一致（`t=309` 阵亡，`t=351` 重生） |
| `Player.Hp` | `1` | **`1 / 3`** | 一致 |
| `EnemiesKilled` | 未断言 | **`3`**（`s3-e1`、`s3-t1`、`s3-e2`） | `s3-e3` 跳过未击杀 |
| `ParryCount` | 未断言 | **`1`** | `t=510` 弹反 `s3-t1` 第 2 发子弹 |
| `EchoBounceCount` | 未断言 | **`0`** | `route3.txt` 全程零残影键 |
| `StylePoints` / `Rank` | 未断言 | **`1000` / `A`**（`PeakStyleCombo = 4`） | — |
| `WorldHash` | 旧哈希（随新逻辑变化） | **`0xAADBC9B4`（`2866530740`）** | `30 / 60 / 144 Hz` 完全比特一致 |
| 裁剪至 `route3[0..1391]` | — | **`Cleared=True`, `Tick=1391`, `Deaths=1`, `Hp=1`, `Hash=0xAADBC9B4`** | 与完整 `1410` 行结果完全一致 |

---

### 3. 真实逐帧时间线与 R2 静态推演核对

#### 3.1 首个分歧 tick 确认：**`t = 116`**（与 R2 一致）
对照旧版 `assert/enemyAB/Core/Enemies/Shield/Brain.cs` 与 `assert/enemyAB/Core/Enemies/Turret/Brain.cs`：
- `stage-3` 中三台炮塔（`s3-t1`/`s3-t2`/`s3-t3`）**均为 `SingleShot = true`**，新版 `Turret/Brain.cs` 直接走 `SharedFiringCycle(ctx)`，与旧版 `f66ce21` **行为 100% 一致**；本关唯一生效的行为变更仅来自 `Shield/Brain.cs`。
- `t=1..61`：`s3-e1` 巡逻左移 `58 px/s`，新旧一致。
- `t=62..115`：`s3-e1` 进入 `Alert/GuardAdvance`（`dx=-208.6`），左移 `74 px/s`，新旧一致。
- **`t=116`（首个分歧）**：`s3-e1` 位置 `x=388.2`、玩家 `pX=323.3`、`dx=-67.9`（`|dx|<=68`）、`dy=2.0`（`|dy|<=52`）。旧版继续以 `74 px/s` 左移逼近；新版进入 `Telegraph/Bash`（`Vx=0`，`42` tick 蓄力）。

#### 3.2 关键事件真实时间线（`s3-e1` / `s3-t1` / `s3-e3`）
| tick | 实体 / 事件 | 真实状态与说明 |
| ---: | --- | --- |
| `62` | `s3-e1` | `Patrol/None` → `Alert/GuardAdvance`（`dx=-208.6`） |
| `74` | `s3-t1` | `Idle` → `Charge`（`SingleShot=true` → `SharedFiringCycle` `78` tick 蓄力） |
| **`116`** | **`s3-e1` 首次分歧** | `Alert/GuardAdvance` → **`Telegraph/Bash`**（`x=388.2`, `dx=-67.9`） |
| `133` / `148` | `ShieldBlock` | 玩家正面普攻连续被格挡（比旧版 `t=129` 晚 `4` tick） |
| `152` | `s3-t1` `BulletFire` #1 | `pos=(640.2,373.2)`, `v=(-303.9,+100.2)`（瞄准停在 `Bash` 前的玩家 `p=(352.2,450.0)`） |
| `158` | `s3-e1` | `Telegraph/Bash` → `Lunge/Bash`（42 tick 蓄力完成，开始 14 tick 盾击推进） |
| **`159`** | **`s3-t1` 子弹 #1 消失** | 最后位置 `(625.0,378.2)`（`radius=5`），下一步底沿 `y=384.0` **擦撞炮塔下方实心台沿 `(19, 12)` (`y=384..415`)** |
| `165` | `PlayerHit` #1 | 接触 `s3-e1` 盾击，`Hp 3 → 2`，`inv=72` |
| `169` / `193` / `217` | `ShieldBlock` | 玩家继续上撩斩均被格挡 |
| `172` → `216` | `s3-e1` | `Lunge/Bash` → `Recover/Bash`（14 tick 有效后进入 44 tick 恢复）→ `Alert/None` |
| `237` | `PlayerHit` #2 | 接触 `s3-e1`，`Hp 2 → 1`，`inv=72` |
| `241` / `265` / `289` | `ShieldBlock` | 连续格挡 |
| `288` | `s3-e1` | 2 次进入 `Telegraph/Bash`（`x=350.0`, `dx=-11.0`） |
| `309` | `PlayerDie` | `Hp 1 → 0`，`DeathCount 0 → 1` |
| `351` | 玩家重生 | 复活点 `(102.0,450.0)`，`Hp 0 → 3`（延迟 `42` tick） |
| `393` | `s3-t1` `BulletFire` #2 | `pos=(639.6,371.2)`, `v=(-314.0,+61.6)`（玩家在左侧更远处，弹道更平，顺利越过台沿 `(19,12)`） |
| `459` / `481` | `ShieldBlock` + `PlayerHit` | `t=481` `Hp 3 → 2`, `inv=72` |
| `495` | `s3-e1` | 3 次进入 `Telegraph/Bash`（`dx=-42.9`） |
| **`510`** | **`Parry`** | 玩家成功弹反 `s3-t1` 第 2 发子弹（`v=(+258.3,+514.8)` 回弹向 `s3-e1`） |
| **`519`** | **`ShieldBreak` + `EnemyHit` + `EnemyDie`** | 弹反弹丸命中 `s3-e1` 破盾并直接击杀（`EnemyEntity.Damage` 破盾 `2x` 伤，`Hp 3 → 0`） |
| `697` / `721` | `s3-t1` 命中/击杀 | `EnemiesKilled = 2` |
| `825` / `836` / `841` | `s3-e2` 交战 | `t=836` 玩家掉血 `Hp 2 → 1`，`t=841` 击杀 `s3-e2`（`EnemiesKilled = 3`） |
| `1050` | `Checkpoint` | 激活 `s3-cp1` |
| `1244`..`1374` | `s3-e3`（第二名盾卫） | `t=1244` `Telegraph/Bash` → `t=1286` `Lunge/Bash` → `t=1299` `Recover/Bash` → 玩家跳越跳过 → `t=1374` 回落 `Patrol/None` |
| **`1391`** | **`StageClear`** | `p=(1932.4,354.0)`，`Hp=1`，`Deaths=1`，`Hash=0xAADBC9B4` |

#### 3.3 对 R2 静态推演的两处重要纠偏
1. **炮塔周期纠偏**：R2 静态推演误假设 `s3-t1` 使用新版 `48` tick 收光（`t=121` 首射），但实测显示 `stage-3` 三座炮塔均配置了 `SingleShot = true`，实际仍走 `SharedFiringCycle`（`78` tick，**`t=152`** 首射），因此**不存在炮塔单换导致的 `t=121` 分歧**。
2. **第 1 发子弹消失原因纠偏**：R2 静态推演误判第 1 发子弹在 `t=263` 被玩家无敌帧吞掉；实测证实第 1 发子弹于 **`t=159`** 在 `(625.0, 378.2)` 处因俯角偏陡（`v_y=+100.2`），底沿触及 **`(19, 12)` 实心台沿 (`y=384`)** 提前销毁；真正被弹反击杀 `s3-e1` 的是重生后 `t=393` 的第 2 发子弹（`t=510` 弹反 → `t=519` 破盾秒杀）。
- **验证正确项**：R2 预测的首个分歧 **`t=116`**、首次格挡 **`t=133`**、前两次掉血 **`t=165`/`t=237`**、二次 `Bash` **`t=288`** 击杀玩家均与实测**完全吻合**。

---

### 4. 独立挑战候选输入（`route_Shield_R3.txt`）

- **文件路径**：`ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/route_Shield_R3.txt`
- **起始房间**：`stage-3`（独立单关，`BuiltinLevels.GetStageById("stage-3")`，`Chapter = false`，`_tier = 0`）
- **格式**：与 `route3.txt` 完全一致（6 列 CSV：`MoveX,MoveY,JumpPressed,DashPressed,SlashPressed,EchoPressed`，`JumpHeld = true`），共 **`930` 行**。
- **操作摘要**：保持 `MoveX=1, MoveY=-1, JumpHeld=true`，每 `24` tick 斩击一次；关键跳跃 tick `120 / 226 / 656 / 794`，冲刺 tick `146 / 720`（分别利用 `s3-e1` `t=116` 与 `s3-e3` `t=787` 的 `Bash` 预警锁向窗口跃过/冲过头顶）。
- **实测结果（`30 / 60 / 144 Hz` 全一致）**：
  - `Cleared = True`, `Tick = 930`（`7.7500 s`）
  - `DeathCount = 0`, `Player.Hp = 3 / 3`（无伤）
  - `EnemiesKilled = 1`（`t=385` 击杀 `s3-e2`）, `ParryCount = 0`, `EchoBounceCount = 0`
  - `StylePoints = 150`, `Rank = S`, `WorldHash = 0xB295A710`（`2996152080`）
- **附加观察**：`s3-e3` 在 `t=729` 进入 `Alert`（朝右），玩家跳越后严格延迟至 `t=758`（约 `30` tick）才转身朝左，验证了 `_tier = 0` 延迟转身防抖在实关中工作正常。

---

### 5. 兼容建议（不改正式基线、不改章内炮位）

1. **保留当前 `Shield/Brain.cs` 行为不变**：`t=116` 的 `Bash` 预警与锁向属于核心精修设计，`stage-3` 在不死玩家下不仅可无伤越过（`930` tick `S` 级），旧路线 `route3.txt` 本身也仍能以同样 `1` 死 `1 HP` 更快（`1391` vs `1410`）稳定通过。
2. **仅归类为「旧基线输入/期望 tick 过期」**：建议主集成在正式版收口时二选一（本轮均未修改）：
   - **保守方案**：保留 `docs/playtest/route3.txt` 原输入（或按实际通关帧裁剪为 `1391` 行），将 `CampaignTests.ReplayStandardStage` 中 `stage-3` 用例从 `(3, 1410, 1, 1)` 更新为 `(3, 1391, 1, 1)`（锁定新哈希 `0xAADBC9B4`）。
   - **独立挑战方案**：新增独立无伤挑战用例指向 `route_Shield_R3.txt`（`(3, 930, 0, 3)`，哈希 `0xB295A710`），不覆盖既有正式成绩基线。
3. **关于 `s3-t1` 台沿 `(19, 12)` 擦弹**：系既有地形与 `SingleShot` 俯角几何巧合，**不建议为兼容旧回放改动 `stage-3` 或章内炮位**。
4. **未实测项**：Unity 编辑器实机截图 / `Playtest.cmd` 与章节模式（`_tier = 2`）组合长回放本轮仍标**待验证**。
