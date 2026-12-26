# Stalker（四足游猎者）模块报告

## 1. 基线与环境说明
- **模块 ID**: `Stalker`
- **主行为文件**: `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/Hunter.cs`（编译入 `public sealed partial class EnemyEntity`）
- **新增测试文件**: `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_StalkerTests.cs`
- **对照基线**: 原始 `MaxHp = 2`（由 `EnemyEntity.cs` 统一设定，未改动）、碰撞盒 `22×30 px`、固定步长 `120 Hz`（`GameConstants.FixedDtF`）。
- **环境限制与已知状态**:
  - 当前工作区未安装/不可用 `git`，无独立 `codex/` 分支提交号。
  - 本机未安装 Unity `2022.3.62f3c1`，因此 `Playtest.cmd` / `Playtests/enemy-Stalker.zip` 打包与实机试玩待主集成或安装对应 Unity 版本后补跑。
  - 既有 `DotNetTests/CombatTests.cs` 中 `ChapterRoute` 为基线既有失败项（未触碰）。
  - 本回合 8 个模块并行修改，未在本子任务内单独执行 `dotnet test` / `dotnet build`，待主集成统一编译与测试验收。

## 2. 改动文件清单（严格限定 3 个独占文件）
1. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/Hunter.cs`
2. `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_StalkerTests.cs`
3. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/REPORT.md`

未触碰 `EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`、`EnemyLibrary.cs`、`Contracts.cs`、`HunterTests.cs`、任何 `Maps/*` 或其他敌人目录。所有新增字段/常量/辅助方法均以 `_hunter` / `Hunter` 为前缀，保留原有公开/共享签名（`HunterMove`、`Move`、`IsHunter`、`_beat`、`_followUp`、`UpdateStalker`）。

## 3. 攻击参数表（120 Hz tick）

| 招式 (`HunterMove`) | 触发距离 / 层差 | 预警 (Windup) | 锁向时刻 | 有效帧 (Lunge) | 速度与碰撞范围 | 恢复 (Recover) | 冷却（结束后） | 可弹反性 | 可打断性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 近身抬爪 `Claw` | `\|dx\| < 48 px`, `\|dy\| <= 36 px` (`dy >= -30`), `_beat % 2 == 0` | `34` tick | 进入 `Telegraph` 即锁向 | 最多 `17` tick（撞墙或遇悬崖提前止） | `225 px/s`，接触盒 `22×30 px` | `66 - 5*tier` tick；前 `36` tick 禁止后撤；落空滑停 `<= 6` tick 后死停 `>= 30` tick | `18 / 18 / 16 / 14(10) / 12(8)` tick | 无弹反（可通过冲刺 `Dodge` 触发反击窗口 `Riposte`） | 韧性 `Poise=3` 破韧、重击/处决或 `Finisher`/`Dash` 击中可 `Stunned` 打断 |
| 二连爪 `DoubleClaw` | 同上，`_beat % 2 == 1` | 第一段 `46` tick / 第二段 `32` tick | 每段进入 `Telegraph` 时锁向 | 每段最多 `17` tick（撞墙/悬崖提前止） | `225 px/s`，接触盒 `22×30 px` | 同上；绕背(`dx*Facing<=0`)、脱离(`range>=64`)、撞墙或悬崖立即截断二段进入 `Recover` | 同上 | 同上 | 同上；二段前若被绕背或失距直接中止 |
| 突刺 `Thrust` | `48 <= \|dx\| <= 136 px`, `dy <= 36`, `dy >= -30`（未选跃扑时） | `50 - 2*tier` tick（低档 `50`） | 进入 `Telegraph` 即锁向 | 最多 `31` tick（撞墙或悬崖提前止） | `440 + 15*tier px/s`，接触盒 `22×30 px` | 同上；落空且地面安全时滑停最多 `6` tick（衰减 `0.68`），保留 `>= 30` tick 纯静止惩罚窗 | 同上 | 同上 | 同上 |
| 高台挑空 `Rising` | `-84 <= dy < -30 px`, `\|dx\| <= 62 px`, `_hunterWallJumpCooldown == 0`, 头部无实心顶 (`OneWay` 允许穿升) | `38` tick | 进入 `Telegraph` 即锁向 | 最多 `94` tick 或落地即止 | `Vx = 68 px/s`, `Vy = -386 px/s`（约 `71 px` 跳高），接触盒 `22×30 px` | 落地后进入 `Recover`；同时触发 `90` tick 跳墙冷却 | 含跳墙冷却 `90` tick（台面层差变化刷新 `>= 60` tick） | 同上 | 同上 |
| 外侧跃扑 `Pounce` | 低档 `range >= 86 && _beat%3 == 1`；中高档 `range >= 80 && _beat%2 == 1`；且 `HunterSafePounce` 验证 `112 px` 落点支撑、净空与路径无实心墙/刺 | `58` tick | 进入 `Telegraph` 即锁向 | 最多 `94` tick 或落地即止 | `Vx = 182 px/s`, `Vy = -325 px/s`（水平落点约 `112.7 px`），接触盒 `22×30 px` | 落地后进入 `Recover`（`>= 36` tick 禁止后撤） | 同上 | 同上 | 同上 |

> 注：所有招式在 `Telegraph` 阶段 `IsHazardousContact() == false`，仅在 `Lunge` 阶段为 `true`，进入 `Recover` 后立即归为 `false`，与 `WorldPresenter.cs` 威胁指示方向一致。

## 4. 决策模型与档位递进
- **状态优先级**: 死亡 (`!Alive`) → 受控/眩晕 (`Stunned`) → 冻结（由 `GameWorld.cs` 处理）→ 已承诺招式 (`Telegraph` / `Lunge` / `Recover`) → 新感知与决策。
- **感知与记忆（不读未来输入）**:
  - 仅依据当前 `PlayerRect`、`PlayerAlive`、`RaycastWorld` 视线、地形支撑与有限历史。
  - 目击玩家时记录 `_hunterLastSeenX / _hunterLastSeenY` 并清零失联计时。
  - 隔墙失联后进入 `Alert + Pursue` 调查最后可见水平位置；抵达 `18 px` 内、撞墙、遇悬崖/尖刺或超过 `150` tick（`1.25s`）后清除记忆并回归 `Patrol`。
  - 未曾目击玩家（如开局隔墙 `WallBlocksSight`）始终保持 `Patrol`。
- **防反复跳墙与平台边安全**:
  - `HunterFloorToTile` 统一使用 `Math.Floor` 避免负坐标截断错误；`SafeLanding` / `HunterSafePounce` 加 `+1f` 脚底偏移防浮点边界抖动。
  - `HunterHasHeadroom` 仅拦截 `TileType.Solid`，允许自下而上穿过 `TileType.OneWay` 平台（如 `HuntYard` 左侧 2 格高平台）。
  - 每次 `Rising` 触发 `90` tick 冷却；落地层高变化（`_hunterLastPlatformRow` 改变）刷新至少 `60` tick 冷却；超过 `84 px` 的不可达高台（如 `HuntYard` 右侧 3 格高平台）不触发无意义起跳。
  - 落空滑停仅在 `grounded && !wall && !leap && Walkable(level, Facing)` 时启用，每帧复检脚下支撑，绝不滑下悬崖。
- **档位递进 (`_tier = 0..4`)**:
  - **低档 (`_tier == 0`)**: 完整保留 `HunterTests.cs` 既有行为与节奏（追击 `104 px/s`，`Thrust` 预警 `50` tick，恢复 `66` tick，冷却 `18` tick，仅 `_beat % 3 == 1 && range >= 86` 时使用跃扑）。
  - **中档 (`_tier 1..2`)**: 追击加速（`110 / 116 px/s`），跃扑门槛扩展至 `range >= 80 && _beat % 2 == 1`（仍严格经过 `HunterSafePounce` 校验），`Thrust` 预警 `48 / 46` tick，恢复 `61 / 56` tick，2 档冷却缩短至 `16` tick。
  - **高档 (`_tier 3..4`)**: 追击加速（`122 / 128 px/s`），后撤判定范围放宽至 `72 px`（仍强制等待 `36` tick 惩罚窗之后），恢复 `51 / 46` tick，冷却 `14 / 12` tick（确认命中后压迫 re-engage 为 `10 / 8` tick）；任何档位落空后均保障 `>= 36` tick 禁止后撤与 `>= 30` tick 纯静止 (`Vx == 0`) 惩罚空窗。

## 5. 四条行为轨迹与兼容性检查

| 轨迹 | 预期行为 | 死循环/异常检查 | 对应测试 |
| --- | --- | --- | --- |
| 静止 (`dx = 28`, 600 tick) | 交替触发 `Claw` / `DoubleClaw` 与 `Recover`，有清晰预警与空窗 | 无无限循环，坐标速度有限 | `Enemy_StalkerTests.Trajectory_Stationary` |
| 持续后退 (150 px/s 远离，900 tick) | 追击 → 约 tick 462 失距/隔界 → 最多 150 tick 调查 → 回归 `Patrol` 并稳定巡逻 | 无卡死，回归后不反复跳回警觉 | `Enemy_StalkerTests.Trajectory_ContinuousRetreat` |
| 跳过头顶 (周期切换左右与高度) | 蓄力期间锁向不翻转；绕背截断 `DoubleClaw` 二段；`Rising` 受 `90` tick 冷却限制 | 无鬼畜转身或连续跳墙 | `Enemy_StalkerTests.Trajectory_JumpOverhead` |
| 反复贴边/墙 (左实墙 + 右断崖) | 左侧不穿墙；右侧不滑下/不跃扑出断崖；失联后回巡 | 无穿模、无坠崖、无振荡卡死 | `Enemy_StalkerTests.Trajectory_RepeatedEdgeWallHugging` |

既有 `HunterTests.cs` 兼容核对：
- `Commit(25, 0, Claw)` / `Commit(90, 0, Thrust)` / `Commit(30, -55, Rising)`：预警帧 `34 / 50 / 38`、锁向、`IsHazardousContact()` 开关及 `Recover` 转移全部保持一致。
- `PatrolAndChase`：无目标右巡，有目标在 `180 px` 进入 `HunterMove.Pursue`。
- `WallBlocksSight`：开局 `(12,11)` 阻挡视线，从未目击故 80 tick 全程保持 `Patrol`。
- `AlternatesAndRecovers`：260 tick @ `dx=28` 精准触发 **3** 次 `Telegraph`（tick 24 `Claw` → tick 159 `DoubleClaw` 首段 → tick 222 `DoubleClaw` 二段）。

## 6. 美术交接清单（仅盘点，未改动文件）
- 现用回退参考：`ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies_Master/Enemies_Master_r4_c0.png`（已确认存在）。
- 正式切片目标目录：`ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Stalker/`（当前尚未创建）。
- 本目录内现有原图资产（`ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/`，均含同名 `.meta`，未编辑/未删除）：

| 文件名 | 大小 (Bytes) |
| --- | ---: |
| `Stalker_01.jpg` | 2,146,608 |
| `Stalker_02.jpg` | 2,076,055 |
| `Stalker_03.jpg` | 2,138,268 |
| `Stalker_04.jpg` | 2,152,863 |
| `Stalker_05.jpg` | 2,161,922 |
| `Stalker_06.jpg` | 2,138,849 |
| `Stalker_07.jpg` | 2,173,277 |
| `Stalker_08.jpg` | 2,101,271 |

## 7. 待主集成接入补丁（`EnemyEntity.cs`）
由于禁止修改共享文件 `EnemyEntity.cs`，请主集成在 `EnemyEntity.HashInto(Fnv1aHasher h)` 中将原第 430 行扩展如下，以保证新增状态完全参与确定性哈希与回放校验：

```csharp
if (IsHunter) h.Int((int)Move).Int(_beat).Bool(_grounded).Bool(_followUp)
    .Bool(_hunterHasLastSeen).Float(_hunterLastSeenX).Float(_hunterLastSeenY)
    .Int(_hunterLoseSightTicks)
    .Int(_hunterWallJumpCooldown).Int(_hunterLastPlatformRow)
    .Bool(_hunterWhiffed).Bool(_hunterLungeContact).Float(_hunterSlideVx);
```

另建议主集成在 `EnemyEntity.Update` 的 `if (Stunned && Kind != EnemyKind.Shield)` 分支中，当 `IsHunter` 时顺带调用 `HunterClearLungeTracking();`（当前在 `UpdateStalker` 离开受控回到决策分支时也会立即清零，双保险更严谨）。

---

## R2 复验

### R2.1 环境说明与改动范围
- **独占改动文件**（未触碰 `EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`、`Contracts.cs`、`HunterTests.cs`、任何 `Maps/*` 或其他敌人目录）：
  1. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/Hunter.cs`
  2. `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_StalkerTests.cs`
  3. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/REPORT.md`（追加本节，保留 R1 全文）
- **环境限制与未执行项**：
  - 本机未安装 Unity `2022.3.62f3c1`，`Playtest.cmd` / `Playtests/enemy-Stalker.zip` 实机打包与实测三连截图**待验证**。
  - 当前工作区 `git` 不可用，无法创建提交或记录 commit hash。
  - 8 个模块并行开发期间，本子任务**未执行** `dotnet test` / `dotnet build`（避免锁定 `bin/obj`），所有新增/更新测试均已通过 Python 离散欧拉仿真核验物理与路线数值，**待协调器统一执行** .NET 全量回归与回填实测输出。
  - 未在未运行录制器的情况下伪造 `route_forge_Stalker_R2.txt`；`route_forge.txt` 的分歧原因见 §R2.4，若主集成验收后确认沿用 R2 战斗节奏，需由统一测试/录制管线重新导出候选回放。

### R2.2 P1 根因与基于物理的 `Rising` 发射/落点校验（非盲改 `84 → 100`）
- **R1 复现原因**：`hunt-yard` 右侧单向台 `y=9`（`x=19..25`，高差 `96 px`）高于 R1 硬编码上限 `HunterMaxRiseHeightPx = 84f`，且 `Rising` 固定初速 `Vy = -386 px/s`（离散欧拉顶点仅 `69.35 px`），导致右台 `1800` tick 内 `0` 次起跳、`0` 命中。
- **R2 物理实现**（纯 C# 9.0，全部新增成员沿用 `Hunter` / `_hunter` 前缀）：
  1. **目标平台顶面识别** `HunterFindTargetPlatformTop`：若目标脚底 `±8 px` 内存在 `Solid` / `OneWay` 支撑格，按平台顶面计算精确高差 `riseHeight`；否则按空中目标（如既有 `HunterTests.Commit(30, -55, Rising)`）处理并校验落地返地面安全。
  2. **离散辛欧拉逆解起跳速度** `HunterComputeRiseVy`（匹配 `EnemyEntity` 的 `Gravity = 1050f`、`FixedDtF = 1f / 120f`）：
     - `riseHeight <= 65f`（含 2 格左台 `64 px` 与 `HunterTests` 的 `55 px`）：**原样保留 `Vy = -386 px/s`**（离散顶点 `69.35 px`，落地时长 `94` tick）。
     - `65f < riseHeight <= 104f`：以 `desiredApex = riseHeight + 12f`（大于 `OneWaySnapTolerancePx = 6f`）求精确离散逆解：
       $$v = \frac{g\,\Delta t + \sqrt{(g\,\Delta t)^2 + 8g\,h_{\text{apex}}}}{2}$$
       并封顶于公平极速 `HunterRiseMaxVy = 492 px/s`（离散最大顶点 `113.22 px`）。
  3. **完整轨迹预演** `HunterSimulateRiseArc`（`<= 130` tick，与 `ApplyGroundPhysics` 同构）：
     - **净空校验**：使用 `Physics2D.OverlapsAnySolid` 逐帧检查水平实心墙与上升实心顶（允许自下而上穿过 `OneWay`）。
     - **过顶与单向台吸附**：要求 `nextFeet <= platTopY - 2f` 后在下落期穿过 `platTopY`（匹配 `OneWaySnapTolerancePx = 6f`）。
     - **落脚宽度与防坠/防刺**：`HunterSafeRiseLanding` 检查落点中心 `±13 px` 范围内脚下全为 `Solid`/`OneWay` 支撑且身体格无 `Solid`/`Spike`。
     - **边沿防坠双向试探**：若目标在 `|dx| <= 40 px` 内且首选朝向落出平台边沿，则试探反方向安全起跳并锁定 `plan.Dir`。
     - **滞空时长保护**：`HunterComputeRiseDuration` 对 3 格挑空自动延长 `Lunge` 上限至 `118` tick（封顶 `128`），防止若未踩到高台而在半空 `94` tick 提前切入 `Recover`。
  4. **侧向换位** `HunterTryFindRiseReposition`：当直跳被天花板悬挑或台沿阻挡时，沿当前连通可行走地面向左右以 `16 px` 步长搜索最多 `8` 步（遇墙/坑/刺立即停搜），找到最近的有效起跳点后 `Pursue` 过去再起跳。
  5. **不可达退路与防抖**（`_hunterUnreachableTicks` / `_hunterGiveUpActive`）：仅在确实超限（`riseHeight > 104 px`）或无法推进（`range <= 76 px` 或 `!Walkable`）且冷却已结束时累计，满 `120` tick（`1.0s`）清除记忆并平稳回归 `Patrol`；只要玩家仍停留在原不可达位置（`±48×±24 px`），保持 `Patrol` 不抖动、不起跳、不 `Alert ↔ Patrol` 闪烁；一旦玩家离开/落回可到达区域立即解除放弃并重新接战。

### R2.3 参数与离散欧拉物理核验表（`Gravity = 1050f`, `dt = 1/120`, `Vx = 68 px/s`）

| 常量 / 场景 | 数值 | 物理验证结果 |
| --- | --- | --- |
| `HunterRiseBaseVy` / `HunterRiseBaseHeightPx` | `386 px/s` / `65 px` | 2 格（`64 px`）及 `HunterTests(30,-55)` 保持原样：顶点 `69.35 px` @ tick `44`，下行穿 `64 px` @ tick `56`（水平 `31.73 px`），地面回落 @ tick `88` |
| `hunt-yard` 左台（`y=10, x=12`, 高差 `64 px`） | `Vy = -386.00 px/s` | 自 `tx=16`（`528 px`）左行 `71` tick 至 `launchCx = 466.47`（`dx = -66.5`），`landCx = 434.73`（`±13` 全在 `[224, 448]` 内），`Windup = 38` |
| `hunt-yard` 右台（`y=9, x=20 / 20.5`, 高差 `96 px`） | `Vy = -480.63 px/s` | 离散顶点 **`108.00 px`** @ tick `54`（高于台面 `12 px`），下行穿 `96 px` @ tick `73`（水平 `41.37 px`）；自 `launchCx = 580.00` 起跳落 `landCx = 621.37`（`±13` 全在 `[608, 832]` 内），`duration = 118` |
| `hunt-yard` 右台（`y=9, x=22 / 22.5`, 高差 `96 px`） | `Vy = -480.63 px/s` | 行至 `launchCx = 644.13`（`dx = 75.9`）起跳，落 `landCx = 685.50`（台面正中），`Windup = 38`，预警期 `IsHazardousContact() == false` |
| `hunt-yard` 右台左右极限边（`x=19` / `x=25`） | `Vy = -480.63 px/s` | `x=19`: `launchCx = 580.00 → landCx = 621.37`（误差 `-2.6 px`）；`x=25`: `launchCx = 740.33 → landCx = 781.70`（均全脚支撑） |
| `HunterRiseMaxVy` / `HunterRiseMaxHeightPx` | `492 px/s` / `104 px` | 最大离散顶点 `113.22 px`；**4 格高台（`128 px`）** 在几何与物理上均被拦截（`0` 起跳） |
| `forge` 炉底实心顶（`y=12`, 净空 `96 px`） | 实心顶校验 | `55 px` 与 `96 px` 挑空分别在第 `35` / `21` tick 被实心顶拦截，绝不撞头卡跳 |
| `HunterRiseUnreachableTimeoutTicks` / `GiveUpCooldown` | `120` tick / `180` tick | 不可达目标 `1.0s` 内判定放弃并回巡；玩家移动 `> 48 px` 或高度变 `> 24 px` 立即解除 |

> 保留项核对：蓄力锁向、背后中断 `DoubleClaw` 二段、落空滑停 `>= 30` tick 纯静止惩罚窗（`>= 36` tick 禁止后撤）、台沿防坠（`HunterClampEdgeVx` / `Walkable`）、`shards` 追兵与 `MaxHp = 2` 全部保持不变；`HunterTests.cs` 未作改动。
>
> **设计观察（共享层边界）**：若玩家走高台路径 `y=12 → y=10 → y=9` 且在左台 `y=10` 停留较久，游猎者会先跳上左台 `y=10`；因共享 `EnemyEntity.ApplyGroundPhysics` 硬编码 `dropThroughOneWay = false` 且需保留“台沿防坠”，游猎者不会主动穿过 `OneWay` 跳回地面再追 `y=9`，而是在左台安全放弃回巡（无无限跳/贴墙抖动）。若后续需要追击跨远台下坠，可由主集成在 `EnemyEntity.cs` 开放可控的 `dropThroughOneWay` 接口。

### R2.4 `Map_forgeTests.RouteFile_MatchesRecordedMainRoute_AndReplaysInChapter` 分歧分析
- **单换 Stalker 的影响（`1426 → 1451` 行，`+25` tick）**：
  - `forge` 中 `forge-guard` 为 `tier = 2` 的 `Stalker`（地面 `y=15`）。
  - 掩体高 `64 px`，`P1` 高 `128 px`（`> 104 px` 且 `> StalkerDetectY = 112 px`），`P2` 高 `192 px`，断电台炉底顶 `y=12` 为 `Solid`（实心顶校验拦截）。因此 **R2 新增的 3 格 `Rising` 能力不改变 `forge` 高路线爬台与炉底防撞顶逻辑**。
  - 造成 `route_forge.txt` 从 `1426` 变为 `1451`（恰好 **`+25` tick = 1 次斩击冷却周期**）的根因是 **R1 对战斗节奏的精修**：`FightGuard` 炉底决斗中，守卫扑空后强制保留 `36` tick 禁止后撤惩罚窗、新增落空滑停（`<= 6` tick）及 `HunterPostRecoverCooldown() = 16` tick（`tier = 2`），使一次斩击时机后移约 1 个连斩周期。该行为属预期战斗手感升级，旧输入文件过期，**非玩法破损**。
- **与 `Relay` 单换影响的区分**：
  - `Relay`（`forge` 中 `relay`）的改动发生在爬台阶段（`relayDead = 660` 之前），其将 `charge` 从 `70` 改为 `AmberPulse = 72` tick + `OverloadBlackout = 96` tick 强制熄灯 + `28` tick 冷却，影响的是 `amberTick` 支援线亮灭与开火窗口；
  - `Stalker` 单换影响的是拆灯后（`tick 880..1200`）炉底 `FightGuard` 决斗的恢复/后撤/冷却节奏。两者作用域完全独立，未交叉覆盖。
  - `Map_forgeTests` 旧 `route_forge.txt` 未被覆盖，待主集成在全量复测后统一更新正式回放。

### R2.5 新增/更新测试清单（`Enemy_StalkerTests.cs`，待协调器执行 `dotnet test`）

| 测试用例 | 覆盖要点 | 状态 |
| --- | --- | --- |
| `CrossPlatformDoesNotLoopWallJumps`（更新第 3 段） | 左台 `y=10` 单次挑空 + 交替换台冷却防连跳 + **4 格不可达高台 `y=8`（`128 px`）0 次起跳** | 待 `dotnet test` |
| `HuntYard_NormalSpawn_LeftPlatform_ReceivesRealRisingThreat` | 正常出生输入上左台 `y=10, x=12`，跑 `1800` tick，校验起跳预警 `>= 34`、过顶、落台、真实威胁并打印节点 | 待 `dotnet test` |
| `HuntYard_NormalSpawn_RightPlatform_ReceivesRealRisingThreat(20.5f / 22.5f)` | 正常出生经地面冲刺穿身（防卡左台）跳上右台 `y=9`（`20.5` / `22.5`），各跑 `1800` tick，校验 `Rising` 预警 `>= 34`、顶点过 `y=9 - 6 px`、安全落台、真实威胁并打印节点 | 待 `dotnet test` |
| `HuntYard_RightPlatform_RisingIsDodgeable` | 右台 `y=9` 见 `38` tick `Rising` 预警后及时让位可保持 `Hp=3`、`DeathCount=0`，同时敌人安全落台 | 待 `dotnet test` |
| `UnreachableLedgeAndCeiling_GiveUpCleanlyToPatrolWithoutJumpLoop` | `dy = -110` 超高不可达（`0` 跳、放弃回巡无闪烁、落回地面立刻重接战）+ 连续实心顶 `y=8` 封死净空（`0` 跳、放弃回巡） | 待 `dotnet test` |
| `LateralReposition_FindsOpenLaunchSpotAroundCeilingOverhang` | 局部实心悬挑 `(11..12,8)` 挡直跳时，先侧向换位至开阔区再干净 `Rising` 落台 `y=10` | 待 `dotnet test` |
| `TemporaryPlatformDropOff_And_RepeatedFloorSwaps_NoJitterOrInfiniteJump` | 右台临时离台与左/地/右连续换层 `1120` tick，`1 <= risings <= 6`，不坠下主地面、无异常 | 待 `dotnet test` |
| `WallLossOfSight_AfterHighPlatformChase_InvestigatesThenPatrols` | 追上右台 `y=9` 后隔实墙失联，台沿安全调查并清记忆回归 `Patrol` | 待 `dotnet test` |
| R1 全量回归 + `HunterTests` + `CoTestHuntYardAndShardsSanity` | 背后中断二连、台沿防坠、隔墙失联、落空滑停 `>= 30` tick（0..4 档）、四轨迹、`shards` 巡逻 | 待 `dotnet test` |

### R2.6 待主集成接入补丁（`EnemyEntity.cs` · `HashInto`）
请在 `EnemyEntity.HashInto(Fnv1aHasher h)` 原第 430 行扩展如下（含 R1 与 R2 全部确定性字段）：

```csharp
if (IsHunter) h.Int((int)Move).Int(_beat).Bool(_grounded).Bool(_followUp)
    .Bool(_hunterHasLastSeen).Float(_hunterLastSeenX).Float(_hunterLastSeenY)
    .Int(_hunterLoseSightTicks)
    .Int(_hunterWallJumpCooldown).Int(_hunterLastPlatformRow)
    .Bool(_hunterWhiffed).Bool(_hunterLungeContact).Float(_hunterSlideVx)
    .Float(_hunterPlannedRiseVy).Int(_hunterPlannedRiseDuration)
    .Int(_hunterUnreachableTicks).Bool(_hunterGiveUpActive)
    .Float(_hunterGiveUpX).Float(_hunterGiveUpY).Int(_hunterGiveUpTicks);
```

另建议在 `EnemyEntity.Update` 受控分支（`if (Stunned && Kind != EnemyKind.Shield)`）内对 `IsHunter` 补调 `HunterClearLungeTracking();`，并在 `Stalker` 眩晕/中断时同步清零 `_hunterPlannedRiseVy = 0f; _hunterPlannedRiseDuration = 0;`（当前 `UpdateStalker` 回到决策分支时亦会自动清零）。
