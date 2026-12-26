# REPORT · 重锤卫士（Hammer / `dojo-hammer`）

## 1. 基线与环境说明
- **模块 ID**：`Hammer`（实体 ID：`dojo-hammer`，`EnemyKind.Stalker`，原始血量 `MaxHp = 9` 保留不变）
- **改动文件（严格限 3 个）**：
  1. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Hammer/Brain.cs`
  2. `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_HammerTests.cs`
  3. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Hammer/REPORT.md`
- **环境限制记录**：
  - 当前工作区无可用 `git` 仓库元数据，未执行分支提交。
  - 本机未安装 Unity `2022.3.62f3c1`，因此 `Playtest.cmd` / `Playtests/enemy-Hammer.zip` 构建及实机截图待补。
  - `DotNetTests/CombatTests.cs` 中的 `ChapterRoute` 为既有基线失败项，本任务未修改共享路线或该测试文件。
  - 为避免多代理并行锁死 `bin/obj`，本报告撰写时尚未执行 `dotnet test`，由总协调器统一编译回归。

## 2. 决策模型与优先级
固定 120 Hz 逻辑 tick，纯确定性实现（无 Unity API、`System.Random`、系统时钟；使用 C# 9.0 语法；所有新增类型/字段/方法统一以 `Hammer` / `_hammer` 前缀隔离）。

1. **死亡 / 受控**：由 `EnemyEntity.Update` 统一前置处理，`UpdateHammer` 内亦保留防御式重置，确保眩晕恢复后进入 `Idle` 时清空全部瞬态标志。
2. **已承诺的恢复 / 拔锤窗口（`Recover`）**：执行高档追击衔接（若有）或 60-tick 拔锤可惩罚硬直，期间锁定朝向并保持 `Vx = 0`。
3. **已承诺的招式（`Charge`）**：
   - `VerticalSlam` / `Sweep`：锁向、锁砸点坐标（不追踪玩家），蓄势满后仅结算一次冲击（`_hammerImpactDone` 防止冻结恢复或重入造成重复震波）。
   - `LeapSlam`：屈膝蓄势 → 按锁定方向定速起跳 → 落地（或滞空上限）单次结算冲击 → 强制进入 60-tick 拔锤恢复。
4. **新决策（`Idle`）**：
   - 保持 `State = EnemyState.Idle`，确保 `GameWorld.cs` 的同时起手限流（`threats < 2`）在 `red-shift` 正常生效。
   - **重心与落点模型**：
     - 仅在 `ctx.Level != null && _grounded` 且起点、中点、落点均有至少 3 格（`96px`）净空（遇 `Solid` / `Spike` 取消；`OneWay` 允许穿越），且预测落点（`110px` 及防滑余量 `126px`）有 `Solid` / `OneWay` 支撑、无墙/刺阻挡时才允许发动 `LeapSlam`。
     - 低顶或悬崖边缘自动取消跃砸，回退为安全前踏或原地待机；前踏试距（`HammerCanStep`）检查前方地面与身体/头部障碍，避免坠崖或顶墙卡死。

## 3. 攻击参数表（120 Hz ticks）

| 招式 | 触发条件 / 距离 | 预警 | 锁向时刻 | 有效帧 | 碰撞范围（`GameWorld.cs`） | 恢复（拔锤） | 冷却 | 可弹反性 | 可打断性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 竖砸 `VerticalSlam` | `\|dx\| <= 90px`，`\|dy\| <= 112px`，全档位 | `78` tick（`HammerWarn`） | 进入 `Charge` 瞬间锁定 `Facing` 与 `(targetX, targetY)` | 蓄势第 `78` tick 单帧（`_hammerImpactDone` 去重） | 震波：`\|px - x\| < 85px`，`\|py - y\| < 43px`（伤害 2） | `60` tick | `125 - 9 * tier` tick | 不可弹反（可冲刺闪避获反击窗） | 可被重击破韧（`Poise == 0` -> `BreakPoise`）打断 |
| 扫锤 `Sweep` | 高档交替或竖砸后单次条件追击：`dx * lockedFacing > 0`，`\|dx\| <= 120px`，`\|dy\| <= 48px` | `54` tick（`HammerWarn`） | 进入 `Charge` 瞬间锁定 `Facing` 与 `x + facing * 64` | 蓄势第 `54` tick 单帧，带 `Id = "sweep"` | 横扫：`\|px - x\| < 64px`，`\|py - y\| < 30px`（伤害 2） | `60` tick | `125 - 9 * tier` tick | 不可弹反（可跳/冲刺闪避） | 可被重击破韧打断 |
| 远距屈膝跳砸 `LeapSlam` | `tier >= 1`，`108px <= \|dx\| <= 220px`，净空 ≥ `96px` 且落点安全 | `42` tick 屈膝 + `<= 48` tick 跃空（基准 `90` tick，`HammerWarn`） | 进入 `Charge` 瞬间锁定 `Facing`；起跳速度 `Vx = ±275f, Vy = -210f`（峰高 ≈ `21px`，落距 ≈ `110px`） | 落地首帧（`_hammerPhaseTicks >= 2 && _grounded`）或第 `48` 跃空 tick 单帧 | 落点震波：`\|px - x\| < 85px`，`\|py - y\| < 43px`（伤害 2） | `60` tick | `125 - 9 * tier` tick | 不可弹反（可跳避或绕后） | 蓄势/跃空期可被重击破韧打断并自然落地 |

> 说明：同一轮最多追加 **1 次**追击（由 `_hammerFollowUpUsed` 严格限制），仅 `VerticalSlam` 在高档（`tier >= 3`）且玩家仍处于正面横扫范围时可经过 `12` tick 短促回身（`_hammerFollowUpDelay`）衔接一次 `Sweep`；衔接结束强制进入 `60` tick 拔锤窗口。

## 4. 档位演进
- **低档（`_tier == 0`）**：仅使用 `VerticalSlam` 与安全前踏（先教单一跳/闪躲节奏），不启用 `LeapSlam` 与 `Sweep`。
- **中档（`_tier == 1..2`，含 `casting` / `red-shift`）**：新增 `LeapSlam` 远距压制选项（受净空与落点严格约束）。
- **高档（`_tier == 3..4`）**：新增 `Sweep` 与竖砸后单次条件追击，保持 `_knightBeat` 与既有 `SanctumHammerAlternatesSlamAndSweep` 用例兼容；追击结束必定留出 60-tick 惩罚窗口。

## 5. 四条行为轨迹与测试覆盖（`Enemy_HammerTests.cs`）
- **静止（Stationary）**：正面 `50px` 站桩 600 tick，正常循环竖砸/扫锤并留出拔锤窗口，无无限循环、无高频连发。
- **持续后退（Continuous retreat）**：玩家持续后撤，Hammer 按安全前踏与中档跃砸推进，不坠崖、坐标始终有限。
- **跳过头顶（Jump overhead）**：风口期间反复跳过头顶，Hammer 严格锁向落空，不原地死锁、可进入下一轮。
- **反复贴边（Repeated edge hugging）**：玩家在平台外缘反复诱导，Hammer 受 `HammerHasSafeLanding` 与 `HammerCanStep` 约束停在安全边沿，无掉坑、无抖动死循环。
- **其余关键断言**：
  - 竖砸预警/锁点/78 tick 蓄势与 60 tick 恢复。
  - 蓄势锁向后闪到锤后不转向且取消高档追击。
  - 2 格低顶（64px 净空）取消跃砸，悬崖边缘取消跃砸。
  - `dojo` 场景冻结暂停与恢复不重复发出 `HammerSlam` 震波。
  - 联测房 `casting` 与 `red-shift` 结构校验及 360 tick 安全步进（`MaxHp == 9`）。
  - 兼容性注意：已处理 `CombatTests.SanctumHammerAlternatesSlamAndSweep` 传入 `ctx.Level == null` 的场景。

## 6. 美术交接清单（`Enemies/Hammer/`）
已检视目录内原始概念/参考图（未修改、未删除）：
- `Hammer_01.jpg`（2,443,202 bytes）
- `Hammer_02.jpg`（2,301,672 bytes）
- `Hammer_03.jpg`（2,263,412 bytes）
- `Hammer_04.jpg`（2,301,129 bytes）
- `Hammer_05.jpg`（2,393,617 bytes）
- `Hammer_06.jpg`（2,250,815 bytes）
- 现用临时参考贴图：`ChronoEchoUnity/Assets/Resources/Art/Sliced/V03/Hammer_Guard_0_0.png`
- 新切片目录 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Hammer/` 尚未产出，当前继续以旧图验证判定。

## 7. 待总集成合并的 `EnemyEntity.cs` 补丁建议
由于本任务禁止修改共享文件 `EnemyEntity.cs`，以下最小补丁供主集成合入以确保回放哈希完整性与 `tier == 3` 视图扫锤标识一致：

```csharp
// 1) EnemyEntity.Sweeping（行 136）：让 tier 3 的扫锤在视图中也正确透出 Sweeping 标识
public bool Sweeping => (Id == "knight" || (Hammer && _tier >= 3)) && (_knightBeat % 2) == 1;

// 2) EnemyEntity.HashInto(Fnv1aHasher h)（行 430 附近）：纳入 Hammer 专属状态字段
if (Hammer && Id != "knight")
{
    h.Int((int)_hammerMove)
     .Bool(_hammerLocked)
     .Bool(_hammerImpactDone)
     .Bool(_hammerFollowUpUsed)
     .Bool(_hammerPendingFollowUp)
     .Bool(_hammerLeaping)
     .Int(_hammerPhaseTicks)
     .Int(_hammerPullOutRemaining)
     .Int(_hammerFollowUpDelay)
     .Int(_hammerLockedFacing)
     .Float(_hammerTargetX)
     .Float(_hammerTargetY);
}

// 3) 若后续表现层需要区分跃砸/拔锤动画，可在 EnemyView.ToView() 增加可选字段（如 HammerPhase）
```

---

## R2 复验

### 1. 本轮范围与环境限制
- **允许并实际改动文件（严格限 3 个，未修改任何共享文件或地图）**：
  1. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Hammer/Brain.cs`
  2. `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_HammerTests.cs`
  3. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Hammer/REPORT.md`（保留 R1 记录并追加本节）
- **未触碰**：`EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`、`Contracts.cs`、`Maps/*` 及其他既有测试文件。
- **环境限制**：
  - 本机未安装 Unity `2022.3.62f3c1`，未执行 Unity EditMode 与 `Playtest.cmd` 构建，实机截图待主集成补拍。
  - 当前工作区无可用 `git` 仓库元数据，未执行分支提交/推送。
  - 按多代理并行规范，本轮**未运行 `dotnet test` / `dotnet build`**（避免锁死 `bin/obj`）；下文数值区分「公式推演预期值」与「待主集成统一回归实测项」。

### 2. R1 P0 根因与 R2 修复改动

#### 2.1 根因
- R1 `HammerSlamRange = 90f`，而 `GameWorld.cs`（第 595–596 行）对竖砸的结算条件为严格小于 `85f`（扫锤为 `|px - (cx + facing * 64)| < 64f`，纵向竖砸 `< 43f` / 扫锤 `< 30f`）。
- 在 `EnemyLibrary.Arena("Hammer")` 首档、玩家静止于 `120 px` 时，Hammer 按 `52 px/s`（`0.433 px/tick`）前踏至约 `89.7 px` 即立刻起手竖砸；因 `89.7 >= 85` 必然落空，拔锤冷却后原地再次判定 `89.7 <= 90`，导致反复空砸 6 次。
- 同时 `HammerVerticalAggroBand = 112f`（3.5 格，沿用了 `StalkerDetectY`）远超重锤实际纵向判定（`< 43f`）与跃砸峰高（约 `21 px`），导致在 `casting` 渣槽低路与 `red-shift` 避震台上会隔板空追。

#### 2.2 `Brain.cs` 精确改动（纯 C# 9.0，零 Unity API / `System.Random` / 时钟）
| 常量 / 逻辑 | R1 | R2 | 说明 |
| --- | --- | --- | --- |
| `HammerSlamRange` | `90f` | `72f` | 相对 `GameWorld` `< 85f` 留 `13 px` 安全余量；不足时先安全前踏（`HammerCanStep` 检查前方地面与墙/刺） |
| `HammerSlamRepositionRange` | 无 | `54f` | 落空后重估站位时的目标收距（留 `31 px` 余量） |
| `HammerRepositionMaxTicks` | 无 | `45` | 落空后前踏重估上限（约 `0.375s / 19.5 px`），防无限滞留；遇墙/崖/`Level==null`/目标远离立即中止 |
| `HammerSweepRange` | `120f` | `112f` | 相对 `GameWorld` `0 < dx*facing < 128` 留 `16 px` 安全余量 |
| `HammerSweepMinRange` | 无 | `4f` | 直接起手 `Sweep` 避开 `dx == 0` 死点（`\|0 - 64\| == 64` 无法满足严格小于 `64`） |
| `HammerVerticalAggroBand` | `112f` | `56f` | `1.75` 格：保留同层与 `±1` 格台阶完整接敌，停止隔两层地板空追（匹配 `< 43f` 判定与 `21 px` 跃高） |
| `HammerWouldHit(...)` | 无 | 新增 | 与 `GameWorld.cs:595-596` 严格同式的命中判定，用于标记本次出手是否落空（不改公共伤害半径） |
| `_hammerReposition` / `_hammerRepositionTicks` | 无 | 新增 | 蓄力/跃空**锁向与锁点仍绝对不修正**；仅在落空并完成 60 tick 拔锤恢复后于 `Idle` 重估前踏；`HammerEnterPullOut` 与正常恢复结束（`HammerResetTransientState(clearReposition: false)`）保留该标志，受击/死亡/新起手清零 |

- 招式时长保持 R1 约定：`VerticalSlam = 78`、`Sweep = 54`、`LeapSlam = 42 + <=48 (90)`、`PullOut = 60`、`FollowUpDelay = 12`。
- 未扩大 `GameWorld` 伤害范围，蓄力与跃空期间零跟踪、零转向。

### 3. 前后数值对比（`EnemyLibrary.Arena("Hammer")`, tier 0, 同层静止, 1200 tick）
> 下表 R1 复现值引自 `TASK.md` 复核结论；R2 列为按 `52/120 px/tick`、`initial cooldown = 24`、`windup = 78` 计算的解析预期值（实际浮点步进结果待主集成运行 `dotnet test` 打印 `[R2 Range]` 实测日志核验）。

| 距离（px） | 方向 | R1 行为 | R2 预期起手距离 | R2 预期落锤距离 | R2 预期首中帧 | R2 预期空砸 |
| --- | --- | --- | --- | --- | --- | --- |
| `65` | 左/右 | 命中 | `65.00` | `65.00` | `~102` | `0` |
| `80` | 左/右 | 贴边 | `~71.7` | `~71.7` | `~121` | `0` |
| `84` | 左/右 | 极限 | `~71.9` | `~71.9` | `~130` | `0` |
| `85` | 左/右 | 边缘空砸 | `~72.0` | `~72.0` | `~132` | `0` |
| `86` | 左/右 | 反复空砸 | `~71.7` | `~71.7` | `~135` | `0` |
| `89` | 左/右 | 反复空砸 | `~71.7` | `~71.7` | `~142` | `0` |
| `90` | 左/右 | 反复空砸 | `~71.8` | `~71.8` | `~144` | `0` |
| `91` | 左/右 | 步入 `~89.7` 空砸 | `~71.9` | `~71.9` | `~146` | `0` |
| `120` | 左/右 | 停在 `~89.7` 连砸 6 次均空 | `~71.9` | `~71.9` | `~213` | `0` |
| `150` | 左/右 | 步入 `~89.7` 空砸 | `~72.0` | `~72.0` | `~282` | `0` |

### 4. `Map_castingTests.AlternateRoute_LowRoad_SlagTrough_DodgesHammer_Clears` 失败分析
- **结论归类**：**R1 纵向接敌阈值过大引发的跨层隔板追击（非关卡输入过期，非全档位削弱）**。
- **代码路径核查**：
  1. `casting` 中 `ChapterRun.Zone("casting") == 2`，`dojo-hammer(70,11)` 为 `tier = 2`（启用 `LeapSlam` 与前踏）。
  2. `R12(59..82)` 为 `=` 单向吊桥；渣槽 2 的 `R14(59..62 / 79..82)` 距 `R12` 为 `64 px`（2 格），`R15(64..67 / 70..73 / 76..79)` 距 `R12` 为 `96 px`（3 格）。
  3. 查 `Maps/casting/REPORT.md` 基线结果，`AlternateRoute` 通关时本来只剩 `hp = 2`（受远程弹击 1 点损耗），且旧 `f66ce21` 重锤原地不动（`Vx = 0`），玩家从低路穿过时重锤不会移动。
  4. R1 引入 `HammerVerticalAggroBand = 112f`（`3.5` 格）后，玩家走到 `R14(62.2)`（`dx = -265.6 px`, `dy = +64 px`）和 `R15(64..79)`（`dy = +96 px`）时，重锤隔着 `R12` **向下接敌并沿 `R12` 水平追击/跃砸**。
  5. 玩家站在 `R14`/`R15` 时虽不在竖砸纵向判定内（`|418 - 369| = 49 >= 43`、`|450 - 369| = 81 >= 43`），但 `Map_castingTests.cs:620` 的 `ShortHopTo(79.2f, 82.8f, 14f, 1f, 14)`（跃上 `R14` 顶 `Player.Y` 最低约 `380.5 px`，`|380.5 - 369| = 11.5 px < 43`）与第 622 行 `JumpTo(83.2f, 86.5f, 12f, 1f)`（回到 `R12` 同层）会让玩家重新进入 `HammerSlam` 纵向判定带；重锤此前已跟移至右侧，`hp = 2` 吃一击（伤害 2）即触发死亡（`DeathCount = 1`）。
  6. 辅查：`EnemyEntity.IsHazardousContact()` 对 `Stalker` 仅在 `State == Lunge` 有接触伤害，Hammer 无接触伤害；`GameWorld.cs:554` 的 `threats < 2` 只可能抑制同时起手，不会增加 `relay` 伤害。因此唯一的额外致命来源是隔层追击后的 `HammerSlam`。
- **修复方式**：将 `HammerVerticalAggroBand` 从 `112f` 收敛至 `56f`（`1.75` 格），既保留所有档位在同层与 `±1` 格台阶上的完整追击与压迫，又停止在 `casting` 渣槽 2 与 `red-shift` 避震台上隔两层空追空砸，符合房间设计提示「低路下穿吊台躲重锤」。未削弱任何档位伤害、血量、前踏速度或跃砸能力。
- **是否需要候选回放 `route_casting_Hammer_R2.txt`**：暂无需改写测试路线；待主集成运行 `Map_castingTests.AlternateRoute_LowRoad_SlagTrough_DodgesHammer_Clears` 实测确认是否直接转绿。

### 5. R2 验收清单逐项状态
- [x] **竖砸起手距离落入实际命中范围并留安全余量，不足先安全前踏，落空后重估站位，不扩大公共伤害范围，蓄力不跟踪修正**：代码已完成，待主集成编译回归确认。
- [x] **覆盖 `65, 80, 84, 85, 86, 89, 90, 91, 120, 150 px` 左右各测并记录起手/落锤距离、首中帧、空砸次数**：已在 `Enemy_HammerTests.cs` 新增 20 组 `R2_StationaryTarget_BothSides_HitsWithin1200Ticks` 用例，并打印 `[R2 Range]` 完整数值（待主集成运行）。
- [x] **补一组蓄力后绕背成功且可反击的对照**：已新增 `R2_DashBehindDuringWindup_EvadesAndPunishesInRecovery`（`GameWorld` 实机流程：冲刺脱出 `>= 85 px` 零受击，并在 `Recover` 窗口从背后挥斩命中扣血），另新增 `R2_WhiffThenReposition_StepsCloserAndLandsNextHit` 验证落空后前踏重估。
- [x] **复测低顶、悬崖、冻结恢复、跳砸落点、最高档回摆及追加上限、casting 低路与 red-shift**：保留 R1 全部专项测试并新增 `R2_CastingLowRoad_AndRedShiftPlatforms_DoNotAggroThroughFloor`（待主集成运行）。
- [ ] **`Map_castingTests.AlternateRoute_LowRoad_SlagTrough_DodgesHammer_Clears`**：根因已定位并修复 `HammerVerticalAggroBand`，**待主集成运行 `dotnet test` 实测确认转绿**。
- [ ] **Unity EditMode / `Playtest.cmd` / 三段实机证据**：因本机无 Unity `2022.3.62f3c1` 与 `git`，标为待验证。

### 6. 待主集成处理项
1. **统一执行测试命令**：
   ```powershell
   dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_HammerTests"
   dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Map_castingTests.AlternateRoute_LowRoad_SlagTrough_DodgesHammer_Clears"
   dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Map_red_shiftTests"
   dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~SanctumHammerAlternatesSlamAndSweep|FullyQualifiedName~DojoHeavyBreaksThenExecutes"
   ```
   若炮塔模块仍有编译阻塞，请在报告中注明并继续核对 Hammer 专项核心结果。
2. **`EnemyEntity.cs` 共享哈希补丁更新**（在 R1 §7 基础上新增两个字段）：
   ```csharp
   if (Hammer && Id != "knight")
   {
       h.Int((int)_hammerMove)
        .Bool(_hammerLocked)
        .Bool(_hammerImpactDone)
        .Bool(_hammerFollowUpUsed)
        .Bool(_hammerPendingFollowUp)
        .Bool(_hammerLeaping)
        .Bool(_hammerReposition)
        .Int(_hammerRepositionTicks)
        .Int(_hammerPhaseTicks)
        .Int(_hammerPullOutRemaining)
        .Int(_hammerFollowUpDelay)
        .Int(_hammerLockedFacing)
        .Float(_hammerTargetX)
        .Float(_hammerTargetY);
   }
   ```
3. **视图与构建**：R1 §7 的 `Sweeping`（`tier >= 3`）补丁、Unity EditMode 回归、`Playtest.cmd` 构建与预警/命中或脱险/恢复三段截图仍交由主集成串行执行。
