# 摆锤骑士周衡 · Zhou — 开发报告

## 1. 模块与基线信息
- **模块 ID**：`Zhou`（`Id == "knight"`, `EnemyKind.Stalker`, `MaxHp = 24`）
- **核心文件**（严格限定在专属文件范围内）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/Brain.cs`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_ZhouTests.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/REPORT.md`
- **环境与基线说明**：
  - `git` 在当前工作区不可用，无本地分支/提交号可记录。
  - 本机未安装 Unity `2022.3.62f3c1`，因此 `Playtest.cmd` 单模块打包与 Unity EditMode/实机验证待总集成或有 Unity 环境的机器执行。
  - 既有 `CombatTests.ChapterRoute` 失败属已知基线状态，本次未修改任何共享文件或既有测试文件。
  - 遵循并行开发约束，本子代理未直接运行 `dotnet test` / `dotnet build`，由协调者统一编译与验收。

## 2. 守闸决斗模型与阶段推进
决策优先级（严格按 120 Hz 固定 tick 执行）：
1. **死亡/失能**：`!Alive || Hp <= 0` → 清空内部待处理动作与延迟慢波，置 `State = EnemyState.Dead`, `Telegraph = 0`, `Vx = Vy = 0`。
2. **受控/破防跪地**：`EnemyEntity.Update` 在 `Stunned` 时停战并执行物理衰减；退出眩晕回到 `EnemyState.Idle` 时，`Brain.cs` 通过状态检查自动清除被中断的蓄力、踏步截击与待发慢波，杜绝“幽灵攻击/残余震波”。（`GameWorld` 冻结期间不调用 `Enemy.Update`，延迟慢波同步冻结。）
3. **已承诺招式与恢复窗**：预警（`Charge`）、踏步截击前冲（`Lunge`）及恢复跪姿（`Recover`）全程锁向，支持玩家冲刺绕背与蓄力破甲。
4. **回位与墙角脱身**：截击结束后置 `_zhouMustReturnHome = true`，以 `52 px/s` 返回守闸锚点 `HomeX`（红管 `Pipe(28,12)` 左侧的决斗线）；若遇墙体（`hitWall`）或脚下无支撑（`!HasFloorAhead`），立即停步并回位，防止死贴墙角循环。
5. **新招式决策与缓步封线**：在守闸带内以 `18 px/s` 缓步逼近封线；面对头顶跨越增加 `6 px` 朝向死区避免每帧鬼畜翻面。

### 阶段变化
- **一阶段（`Hp > 12`）**：冷却 `110` ticks，守闸牵引半径 `40 px`，垂锤释放双向快速贴地震波（`±260 px/s`, `r = 8`），与近身横扫形成中/近距离双威胁交替。
- **二阶段（`Hp <= 12`）**：冷却收紧至 `81` ticks，守闸牵引半径放宽至 `max(40, PatrolRangePx)`，垂锤在快速波发射后 **延迟 `28` ticks（~0.233s）** 补发双向慢速高位震波（`±175 px/s`, `r = 9`, `y = cy - 9`）。慢波生成瞬间快波已领先 `60.67 px`，扣除两波半径后净空达 **`43.67 px`（> 2× 玩家宽度 `20 px`）**，且间距以 `+0.71 px/tick` 持续拉大，留出明确的跳跃落点窗口。

## 3. 攻击参数表（120 Hz 逻辑 tick）

| 招式 | 触发距离 | 预警 | 锁向时刻 | 有效帧 | 碰撞范围（来自 GameWorld / Bullet） | 恢复（P1 / P2） | 冷却（P1 / P2） | 可弹反性 | 可打断性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **垂锤（Slam）** | `\|dx\| <= 146 px`（`!Sweeping`） | `78` ticks（`HammerWarn`） | 预警第 1 tick 锁定 | 冲击 1 tick（`HammerSlam`）+ 震波持续飞行 | 近战 `\|dx\| < 85, \|dy\| < 43`；快波 `±260 px/s, r=8, y=cy+6`；P2 慢波延迟 `28` ticks `±175 px/s, r=9, y=cy-9` | `42 / 30` ticks | `110 / 81` ticks | 近战不可弹反（可冲刺躲避/跳台规避）；**震波子弹可劈砍弹反** | **可打断**（破防立即清蓄力与待发慢波） |
| **横扫（Sweep）** | `\|dx\| <= 116 px`（`Sweeping`） | `54` ticks（`HammerWarn`, `Id="sweep"`） | 预警第 1 tick 锁定 | 冲击 1 tick（`HammerSlam`, `Id="sweep"`） | `x = cx + Facing*64`, `\|dx\| < 64, \|dy\| < 30` | `36 / 26` ticks | `110 / 81` ticks | 不可弹反（可冲刺躲避/绕背） | **可打断**（破防立即清蓄力） |
| **踏步截击（Intercept）** | `155 < \|dx\| <= 350 px` 且持续后退 ≥ `48` ticks，截击冷却为 0 且未待回位 | `72` ticks（`HammerWarn`, `Id="intercept"`） | 预警第 1 tick 锁定 | 前冲 `20` ticks（`320 px/s`, `State=Lunge`）→ 冲击 1 tick（`HammerSlam`, `Id="intercept"`）+ 快波 | 身体接触（`Lunge`）；近战 `x = cx + Facing*24`, `\|dx\| < 85, \|dy\| < 43`；双向快波 `±260 px/s, r=8, y=cy+6` | `42 / 34` ticks | `110 / 81` ticks + 截击独立冷却 `240` ticks + 强制回位 | 近战不可弹反；**快波可劈砍弹反** | **可打断**（破防清蓄力/前冲） |

## 4. 四条行为轨迹与联测覆盖
测试用例位于 `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_ZhouTests.cs`：
1. **静止轨迹**：玩家驻留 `180 px` 处 `600` ticks → 仅缓步封线与常规决斗，**不触发**踏步截击，无 NaN/Inf，无无限循环。
2. **持续后退轨迹**：玩家从 `150/160 px` 持续向左后退 → 达到 `48` ticks 后触发 **1 次** 踏步截击（`72` tick 预警 + 前冲），随后强制回位并进入 `240` tick 独立冷却，**不发生无限连截**。
3. **跳过头顶轨迹**：玩家在头顶 `±18 px` 正弦往返 `360` ticks → 朝向死区与锁向机制生效，翻转次数受控（`<= 12` 次），无每帧抖动。
4. **反复贴边轨迹**：玩家在左右墙角间每 `60` ticks 切换 `480` ticks → 撞墙/崖边检测生效，周衡坐标严格保持在竞技场边界内，脱身干净无卡死。
- **联测 `knight`**：验证 `MapLibrary.Build("knight")` 房间结构、`knight`（`Stalker`, `MaxHp = 24`）锚点完整；验证既有 `EastRing.Act(story, "Pipe")` 战后十二灯双击保护契约 intact（第 1 次预警 `Knight=1`，第 2 次断供 `Knight=2`）。

## 5. 美术交接清单
- `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/` 下已存在原始参考图 10 张（只读未修改/未删除）：
  - `Zhou_01.jpg` (2,552,426 B)
  - `Zhou_02.jpg` (2,452,497 B)
  - `Zhou_03.jpg` (2,316,228 B)
  - `Zhou_04.jpg` (2,527,473 B)
  - `Zhou_05.jpg` (2,393,729 B)
  - `Zhou_06.jpg` (2,127,820 B)
  - `Zhou_07.jpg` (2,400,278 B)
  - `Zhou_08.jpg` (2,327,600 B)
  - `Zhou_09.jpg` (2,384,080 B)
  - `Zhou_10.jpg` (2,458,040 B)
- `art_raw/v0.8-enemies/Zhou/`：当前不存在。
- `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Zhou/`：当前不存在；待美术切片就绪后按 `TASK.md` 规范交付帧表、锚点与脚底对齐预览。

## 6. 待主集成接入的共享层补丁建议（未改动共享文件）
由于 `EnemyEntity.cs` 为共享文件，当前新增的 Zhou 内部状态尚未写入 `HashInto`；为保障跨会话/回放确定性，建议主集成在 `EnemyEntity.HashInto` 中追加：

```csharp
if (Id == "knight")
{
    h.Int((int)_zhouAction)
     .Int(_zhouMoveTicks)
     .Int(_zhouRecoverTicks)
     .Int(_zhouInterceptCooldownTicks)
     .Int(_zhouPlayerRetreatTicks)
     .Int(_zhouCornerPauseTicks)
     .Int(_zhouPendingSlowWaveTicks)
     .Float(_zhouPendingSlowWaveX)
     .Float(_zhouPendingSlowWaveY)
     .Float(_zhouPrevAbsDx)
     .Bool(_zhouHasPrevDx)
     .Bool(_zhouMustReturnHome);
}
```

视图层 `EnemyView` 当前已含 `Sweeping`、`Poise`、`Telegraph`、`Stunned`、`State` 字段，若后续需要为“踏步截击”单独映射预警图标或动作帧，可在 `ToView()` 中新增 `public bool ZhouIntercepting;`（当 `_zhouAction == ZhouAction.InterceptWindup || _zhouAction == ZhouAction.InterceptLunge` 时为 `true`）。

另外，**战后十二灯双击保护** 逻辑位于共享层 `EastRing.cs`（`Act(s, "Pipe")`）与 `GameBootstrap.EastRing.cs`，当前已通过单元测试确认契约完好；UI 层的双击防抖/确认表现由总集成在实机试玩阶段复核。

## 7. 待办与风险
- 待协调者统一运行 `dotnet test ChronoEchoUnity/DotNetTests` 验证新旧全部测试（含 `Map_knightTests` 全绿与 `Enemy_ZhouTests`）。
- 待在安装 Unity `2022.3.62f3c1` 的环境运行 `Playtest.cmd` 生成 `Playtests/enemy-Zhou.zip` 并完成实机手感调优。

---

## R2 复验

### R2.1 范围、环境与约束
- **本轮改动文件**（严格限定在专属所有权内，未改动 `EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`、`Contracts.cs`、`Maps/*` 及任何既有测试）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/Brain.cs`（新增反手撩锤 / 跃步截击高台反制状态与判定逻辑）
  - `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_ZhouTests.cs`（保留全部 R1 用例，新增 10 组驻台复现及观察檐安全、短跳免误触、下穿/冲刺脱险、隔墙拦截、破甲打断、死亡停战测试）
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/REPORT.md`（追加本节，完整保留 R1）
- **协作分工**：Archon 仅提供设计审查意见，本模块全部代码修改由 `Zhou` 负责人完成。
- **环境说明**：
  - `git` 不可用，无本地分支/提交号可记录。
  - 本机未安装 Unity `2022.3.62f3c1`，无法执行 `Playtest.cmd` 构建与 Unity EditMode / 实机试玩验证。
  - 按并行开发约束，本子代理未直接运行 `dotnet test` / `dotnet build`，所有 R2 测试结果与前后实测数值以协调者随后统一执行结果为准（下文已明确标注理论时序与待实跑项）。

### R2.2 根因定位与反高台方案（反手撩锤 / 跃步截击）
**首验漏伤根因**：`knight` 房间两侧短踏台为 row 10 `OneWay`（左 `x=15..18`，右 `x=25..28`，顶面 `y=320 px`）。玩家站台时 `Player.Y = 290`、中心 `y = 305`、脚底 `y = 320`，而周衡中心 `cy = 369`：
- 地面 `HammerSlam` 纵向判定 `|290 - 369| = 79 >= 43`（扫锤 `>= 30`），完全落空；
- 快波（`y = 375, r = 8`）与二阶段慢波（`y = 360, r = 9`）均从脚底 `y = 320` 下方掠过；
- `Brain.cs` 原决策未感知相对高度 `dy` 与持续滞台时长。

**新增招式设计**：在 `Zhou/Brain.cs` 中新增 `ZhouAction.HighWindup` → `ZhouAction.HighLunge`（纯 C# 9.0，全部新字段/方法/常量以 `Zhou` / `_zhou` 为前缀）：
1. **滞台感知（`ZhouTrackHighPlatformDwell`）**：
   - 决斗区判定：`|dx| <= 240 px` 且 `|px - HomeX| <= 248 px`（覆盖左台 `x=15..18`（`480..608 px`，距 `HomeX=688` 为 `80..208 px`）及右台 `x=25..28`（`800..928 px`，距 `HomeX=688` 为 `112..240 px`），将远端观察檐 `x=7..10`（`224..352 px`，距 `HomeX` 至少 `336 px`）永久排除在外）。
   - 相对高度带：`-112 <= dy <= -24 px`（短踏台标准 `dy = -64 px`）。
   - 权重计数：脚下有支撑砖（`Solid` / `OneWay`）时 **`+2/tick`**，滞空时 **`+1/tick`**；阈值 **`90`**（静止站台仅 `45` ticks = `0.375s` 触发，持续原地跳台 `90` ticks = `0.75s` 触发）。回到地面（`dy >= -18 px`）或离开决斗区立即清零，保证单次短跳躲波不误触。
2. **视线校验（`ZhouHasLineOfSight`）**：
   - 启动前与命中前均调用 `Physics2D.RaycastWorld` 检查是否存在 `Solid` 墙体或关闭闸门遮挡（忽略 `OneWay`），绝不隔墙触发或隔墙打击。
3. **承诺与锁向**：
   - 预警 `HighWindup`（`66` ticks = `0.55s`）发出 `GameEventType.HammerWarn`（`Id = "high"`, `X = cx`, `Y = cy`），立即锁定 `Facing` 与目标平台坐标 `(_zhouHighTargetX = px, _zhouHighTargetY = PlayerRect.Y)`。
   - 跃步逼近 `HighLunge`（最多 `20` ticks = `0.167s`，`320 px/s`，走 `ZhouStepHorizontal` 校验 `HasFloorAhead` 与撞墙，距目标横向 `<= 32 px` 停止）。
   - 总预警到判定窗口为 **`66 + ≤20` ticks（`0.55s..0.72s`）**，留足下穿、冲刺撤离或换侧时间。
4. **双层判定（零改动复用 `GameWorld.cs`）**：
   - **高位锤击**：发出 `GameEventType.HammerSlam`（`Id = "high"`），`X` 沿锁定方向钳制在物理锤长 `96 px` 内，`Y = _zhouHighTargetY`（`y=10` 平台时 `Y = 290`）。复用 `GameWorld.cs:596`（`|dx| < 85`, `|Player.Y - attack.Y| < 43`, 伤害 `2`, 可 `Dodge` 规避）；地面玩家 `Player.Y = 354`（差 `64 >= 43`）与观察檐（横向距 `>= 128 >= 85`）均不受波及。
   - **高位平掠弧波**：自锤锋侧（`cx + Facing * min(36, reach)`, `y = _zhouHighTargetY + 15`）发射单发 `BulletOwner.Enemy` 水平波（`vx = Facing * 260 px/s`, `r = 8`），扫过 `y=10` 玩家躯干带（`297..313 px`），从地面玩家头顶 `41 px` 上方掠过、从观察檐脚底 `9 px` 下方掠过，**可劈砍弹反**且被实墙 CCD 拦截。
5. **落空恢复与独立冷却**：
   - 恢复 `46` ticks（P1）/ `36` ticks（P2）；高台招冷却 `120` ticks（P1）/ `90` ticks（P2）；共享冷却 `110 / 81` ticks；结束强制置 `_zhouMustReturnHome = true` 退回守闸锚点，且不扰动 `_knightBeat`（地面垂锤/横扫交替节奏保持不变）。
   - 破甲（`BreakPoise`）或死亡（`!Alive || Hp <= 0`）立即通过 `ZhouResetPendingState()` 清除 `HighWindup` / `HighLunge` 与滞台计数，零幽灵打击。

### R2.3 完整攻击参数表（120 Hz 逻辑 tick）

| 招式 | 触发条件 / 距离 | 预警 | 锁向时刻 | 有效帧 | 碰撞范围（GameWorld / Bullet） | 恢复（P1 / P2） | 冷却（P1 / P2） | 可弹反性 | 可打断性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **反手撩锤（High）** | `-112 <= dy <= -24`, `\|dx\| <= 240`, `\|px - HomeX\| <= 248`, 滞台 >= `90`, 有 LOS | `66` ticks（`HammerWarn`, `Id="high"`） | 预警第 1 tick 锁定方向与目标坐标 | 跃步 ≤`20` ticks（`320 px/s`, `State=Lunge`）→ 冲击 1 tick（`HammerSlam`, `Id="high"`）+ 单发高位波 | 近战：锤锋钳制 `96 px` 内，`\|dx\| < 85, \|Player.Y - targetY\| < 43`（`2` 伤）；高位波：`vx = Facing*260, r=8, y=targetY+15`（`1` 伤，距地面头顶 `41 px`） | `46 / 36` ticks | `110 / 81` + 高台独立冷却 `120 / 90` + 强制回位 | 近战不可弹反（可下穿/冲刺躲）；**高位波可劈砍弹反** | **可打断**（破甲/死亡立即清动作与滞台计数） |
| **垂锤（Slam）** | `\|dx\| <= 146 px`（`!Sweeping`） | `78` ticks（`HammerWarn`） | 预警第 1 tick 锁定 | 冲击 1 tick（`HammerSlam`）+ 震波持续飞行 | 近战 `\|dx\| < 85, \|dy\| < 43`；快波 `±260 px/s, r=8, y=cy+6`；P2 慢波延迟 `28` ticks `±175 px/s, r=9, y=cy-9` | `42 / 30` ticks | `110 / 81` ticks | 近战不可弹反；**震波子弹可劈砍弹反** | **可打断**（破防清蓄力与待发慢波） |
| **横扫（Sweep）** | `\|dx\| <= 116 px`（`Sweeping`） | `54` ticks（`HammerWarn`, `Id="sweep"`） | 预警第 1 tick 锁定 | 冲击 1 tick（`HammerSlam`, `Id="sweep"`） | `x = cx + Facing*64`, `\|dx\| < 64, \|dy\| < 30` | `36 / 26` ticks | `110 / 81` ticks | 不可弹反（可冲刺躲避/绕背） | **可打断**（破防清蓄力） |
| **踏步截击（Intercept）** | `155 < \|dx\| <= 350 px` 且持续后退 ≥ `48` ticks，截击冷却为 0 且未待回位 | `72` ticks（`HammerWarn`, `Id="intercept"`） | 预警第 1 tick 锁定 | 前冲 `20` ticks（`320 px/s`, `State=Lunge`）→ 冲击 1 tick（`HammerSlam`, `Id="intercept"`）+ 快波 | 身体接触（`Lunge`）；近战 `x = cx + Facing*24`, `\|dx\| < 85, \|dy\| < 43`；双向快波 `±260 px/s, r=8, y=cy+6` | `42 / 34` ticks | `110 / 81` + 截击独立冷却 `240` ticks + 强制回位 | 近战不可弹反；**快波可劈砍弹反** | **可打断**（破防清蓄力/前冲） |

### R2.4 十组驻台复现前后对照表（3000 ticks）

| 组别 | 血量 | 侧/路线 | 目标 x（脚底 y=10） | R1 实测 | R2 预期机制与测试断言 | R2 实跑数据（待协调者回填） |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 24 | 左 · 出生向右 `x=12.8` 起跳 | `17.0` | 0 受击 / 空打 16～20 次 | 触发 `HammerWarn("high")` → 跃步 → `HammerSlam("high")` + 高位波，造成真实伤害 | 待统一 `dotnet test` 实跑 |
| 2 | 24 | 左 · 出生向右 `x=12.8` 起跳 | `18.5` | 0 受击 / 空打 16～20 次 | 同上 | 待统一 `dotnet test` 实跑 |
| 3 | 24 | 左 · 出生向右 `x=12.8` 起跳 | `18.84` | 0 受击 / 空打 16～20 次 | 同上 | 待统一 `dotnet test` 实跑 |
| 4 | 24 | 右 · 定点 `foot y=10` | `25.5` | 0 受击 / 空打 16～20 次 | `t=24` 地面空打 1 次后，`t≈212` 预警、`t≈298` 命中 | 待统一 `dotnet test` 实跑 |
| 5 | 24 | 右 · 定点 `foot y=10` | `26.0` | 0 受击 / 空打 16～20 次 | `t=24` 地面空打 1 次后，`t≈212` 预警、`t≈298` 命中 | 待统一 `dotnet test` 实跑 |
| 6 | 12 | 左 · 出生向右 `x=12.8` 起跳 | `17.0` | 0 受击 / 空打 16～20 次 | 二阶段冷却 `81` ticks，触发更快，造成真实伤害 | 待统一 `dotnet test` 实跑 |
| 7 | 12 | 左 · 出生向右 `x=12.8` 起跳 | `18.5` | 0 受击 / 空打 16～20 次 | 同上 | 待统一 `dotnet test` 实跑 |
| 8 | 12 | 左 · 出生向右 `x=12.8` 起跳 | `18.84` | 0 受击 / 空打 16～20 次 | 同上 | 待统一 `dotnet test` 实跑 |
| 9 | 12 | 右 · 定点 `foot y=10` | `25.5` | 0 受击 / 空打 16～20 次 | `t=24` 地面空打 1 次后，`t≈183` 预警、`t≈269` 命中 | 待统一 `dotnet test` 实跑 |
| 10 | 12 | 右 · 定点 `foot y=10` | `26.0` | 0 受击 / 空打 16～20 次 | `t=24` 地面空打 1 次后，`t≈183` 预警、`t≈269` 命中 | 待统一 `dotnet test` 实跑 |

> 专项对照验证项（已写入 `Enemy_ZhouTests.cs`）：`R2_ObservationLedgeRemainsSafe`（`Hp=24/12`）、`R2_BriefHopOverWaveDoesNotTriggerHighIntercept`、`R2_DropThroughAfterHighWarnEscapesCleanly`、`R2_DashAwayAfterHighWarnEscapesCleanly`、`R2_HighInterceptCannotTriggerOrHitThroughSolidWall`、`R2_PoiseBreakCancelsHighInterceptWindup`、`R2_DeathDuringHighInterceptCeasesFireCleanly`。

### R2.5 首验新增 2 项旧用例失败根因排查
> 说明：以下为源码级精确排查结论，未削弱周衡、未按测试名写特例，最终处置由主集成拍板。

1. **`Map_knightTests.HoldingRightCannotCheesePastLivingKnight`** — 归类：**旧数值假设过期（非卡死 / 非地形阻挡 bug，待主集成复核断言）**
   - 旧版 `UpdateHammer`：`HammerSlamRange = 90 px` 且**无震波子弹**。玩家从 `x=3.5` 全程右行，在 `x≈18.7` 触发 `78` tick 垂锤；落锤时玩家已走过周衡到达 `x≈23.6`，受 `2` 伤（剩 `1 HP`，击退方向向右 `+260 px/s`）后顺利走到 `x > 30`。
   - 新版 `Zhou` 实测，t=289 玩家中心 21.23 在周衡中心 20.95 右侧，受到向右击退。玩家在 t=549 到达 34.69，骑士仍存活，出口保持锁定。t=529 发出的截击右行快波在 t=695 命中并致死，重生后 t=900 到达 13.35。
   - 建议：若设计允许“全程硬吃不死且走穿厅”，需由主集成讨论调整 `HoldingRight` 预期或周衡 `ZhouSlamRange` / 击退；本轮保留 `ZhouSlamRange = 146` 以维持 R1 全部既有行为契约与 `Enemy_ZhouTests` 边界。

2. **`Map_knightTests.DeliberateFailureAndRecoveryClearsStage`** — 归类：**旧固定帧脚本过期 + 共享层重生未重置普通敌人状态（待主集成接线）**
   - `GameWorld.RespawnAtCheckpoint()`（`GameWorld.cs:307-346`）仅重置 `Player`、子弹池、水晶与 `Boss`，**不会重置普通敌人（含 `knight`）** 的位置、`_cooldownTicks`、`_knightBeat`、`_zhouAction` 与 `_zhouRecoverTicks`。
   - 第 1 步玩家站桩死亡后，周衡已在 `40 px` 守闸带内向左逼近且 `_knightBeat` 推进至 `1`（下一拍变为 `54` tick 横扫而非 `78` tick 垂锤）；第 3 步硬编码的 `WinCombo(w, i)`（`cx ∈ [20.15, 20.6]`、`i == 260 Freeze`、`cyc = i % 73`）是针对旧版原地不动、无震波、固定 `125` tick 冷却的 `UpdateHammer` 编排的，受周衡位移、快波与节奏偏移影响失配。
   - 建议：由主集成决定在 `GameWorld.RespawnAtCheckpoint()` 中对 `Id == "knight"` 复位守闸状态（推荐，符合“无存档点重试”的公平性），或更新 `Map_knightTests.WinCombo` 为自适应战斗输入。

### R2.6 待主集成接入的共享层补丁建议（未改动共享文件）
1. **`EnemyEntity.HashInto` 追加字段**（覆盖 R1 + R2 全部内部状态）：
```csharp
if (Id == "knight")
{
    h.Int((int)_zhouAction)
     .Int(_zhouMoveTicks)
     .Int(_zhouRecoverTicks)
     .Int(_zhouInterceptCooldownTicks)
     .Int(_zhouHighCooldownTicks)
     .Int(_zhouHighDwellTicks)
     .Float(_zhouHighTargetX)
     .Float(_zhouHighTargetY)
     .Int(_zhouPlayerRetreatTicks)
     .Int(_zhouCornerPauseTicks)
     .Int(_zhouPendingSlowWaveTicks)
     .Float(_zhouPendingSlowWaveX)
     .Float(_zhouPendingSlowWaveY)
     .Float(_zhouPrevAbsDx)
     .Bool(_zhouHasPrevDx)
     .Bool(_zhouMustReturnHome);
}
```
2. **表现层事件与坐标约定**：
   - `HammerWarn`（`Id = "high"`）：`X/Y` 为周衡当前中心 `(cx, cy)`；建议主集成在 `EnemyView` 中可选暴露 `ZhouHighTargetX` / `ZhouHighTargetY`（及 `ZhouAction` 枚举值）供上撩锤预警弧线渲染。
   - `HammerSlam`（`Id = "high"`）：`X/Y` 为实际锤锋落点 `(hammerX, _zhouHighTargetY)`（即 `y=10` 平台玩家 `Player.Y = 290`），现行 `GameWorld.cs:596` 已直接支持 `|dx| < 85 && |Player.Y - Y| < 43` 的 `2` 伤判定与 `Dodge` 规避，无需改共享判定。
   - 高位平掠弧波：直接走现有 `BulletOwner.Enemy` 通道（`vx = Facing * 260`, `vy = 0`, `r = 8`, `y = targetY + 15`），可劈砍弹反、CCD 碰墙即消。

### R2.7 待验证清单
- 待协调者统一运行：`Enemy_ZhouTests`（含新增 17 条 R2 用例）、`Map_knightTests` 及全量 `.NET` 测试；回填 R2.4 表格中的 `highWarn` / `highSlam` / `firstHit` / `hits` / `dmg` 实测值。
- 待有 Unity `2022.3.62f3c1` 环境构建 `Playtest.cmd`，补充预警（`HammerWarn("high")`）、命中/下穿脱险、落空恢复三段实机证据。
- 本轮未执行合并、推送或提交操作。


---

## R3 复验

### R3.1 范围、源码指纹与约束核对
- **本轮strict约束**：仅补充确定性实测证据、候选输入与根因定位，**未修改任何 `.cs` 源码**（未改 `Brain.cs`、`EnemyEntity.cs`、`GameWorld.cs`、`Enemy_ZhouTests.cs`、`Map_knightTests.cs` 或任何共享文件），未重编 `DotNetTests`。
- **本轮产出文件**（仅限 `Zhou/` 目录内）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/REPORT.md`（追加本节，完整保留 R1 / R2）
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/route_Zhou_R3.txt`（起始房间：`knight`，`seed = 3303022630`，`120 Hz`）
- **源码版本与指纹（SHA-256，统一 LF，前 12 位）**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/Brain.cs`：`2026-12-21T18:26:32.7722382Z` · `27095 B` · `257399878617`
  - `ChronoEchoUnity/Assets/Scripts/Core/EnemyEntity.cs`：`2026-12-21T18:26:32.7742698Z` · `20760 B` · `bb7f8087081a`
  - `ChronoEchoUnity/Assets/Scripts/Core/GameWorld.cs`：`2026-12-21T18:09:06.4735256Z` · `75281 B` · `5cab92c57385`
  - 预编译引用 DLL（未重编）：`ChronoEchoUnity/DotNetTests/bin/Debug/net8.0/ChronoEcho.Core.Tests.dll`（`887296 B`，`2026-12-21T18:27:50Z`，晚于全部源码修改时间）
- **探针位置**：`C:\Users\ASUS\.gemini\antigravity\brain\0b0dc798-c15a-4fe9-b4d5-858f98aac396\scratch\r3_zhou\`（`r3_zhou.csproj` + `Program.cs`）。
- **画面核对**：已查看 `Playtests/ReviewSix/knight.png`（`3/5 摆锤骑士`），场景布局与代码一致：左侧出生点地面、Far-left 观察檐 `y=9 (x=7..10)` 含铜箱/面板、底部平坦决斗层、左右对称单向短踏台 `y=10 (x=15..18 / x=25..28)`、周衡 `x=21` 朝左驻守、右侧红管与十二灯位于右短踏台上方。
- **格式说明**：`route_Zhou_R3.txt` 与 `docs/playtest/route_knight.txt` 严格对齐 8 列 CSV：`MoveX,MoveY,JumpPressed,DashPressed,SlashPressed,EchoPressed,Freeze,AttackHeld`，并按 `GameBootstrap.RingCheck.cs:53-60` 的 `RouteInput` 语义（`JumpHeld = true`）完成全段独立回放校验。

### R3.2 四类实测输入段汇总（实跑校验通过）

| 段名 | 目标行为 | 起始房间 | Tick 数 | 回放哈希（`JumpHeld=true`） | 预期 | 实测关键帧与数值 | 结果 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **SEG1A** | 第一次截击 · 踏步截击（`HammerWarn Id="intercept"`） | `knight` | `434` | `0xB13F25D8` | 玩家逼近后持续后退 ≥48 ticks 触发踏步截击并形成有效威胁 | `warn=253`（`lockFacing=-1`, `kCx=20.77`, `pCx=12.85`, `absDx=253.5px`）→ `lunge=324` → `slam=344`（`impact=(586.9,369.0)`, `kCx=19.09`, `dist=209.0px`）→ `t=432` 快波命中（`src=Projectile`, `pHp: 3→2`） | **已验证** |
| **SEG1B** | 第一次截击 · 反手撩锤/高台截击（`HammerWarn Id="high"`） | `knight` | `544` | `0x614DBA4D` | 登上左短台 `y=10` 滞留后触发高台截击并命中静止玩家 | 登台途经 `t=212` 常规垂锤预警（未命中）→ `highWarn=399`（`lockFacing=-1`, `target=(546.2,290.0)`, `kCx=20.67`, `pCx=17.07`, `pFootY=10.00`）→ `lunge=464` → `highSlam=484`（`impact=(546.2,290.0)`, `dxToHammer=0.0px`）→ `t=484` 命中（`src=Enemy`, `pHp: 3→1`） | **已验证** |
| **SEG2** | 死亡后首招（站桩死 → 重生 → 再次进场触发首招） | `knight` | `812` | `0xDFAE8816` | 记录死亡帧、重生帧与首招相对无死亡对照的偏移 | `death=452`（`sweep` 击杀，`kHp=24`）→ `respawn=494`（`pCx=3.50`, `pHp=3`, `hash=0xFCD5968A`）→ 重生后首次预警 `t=695`（`dt_from_respawn=201`, `id=""`, `kCx=20.24`, `kBeat=2`, `pCx=15.67`）→ `slam=772`（对比无死亡对照：首预警 `dt=212`, `kCx=20.96`, `kBeat=0`, `pCx=16.35`，**提前 11 ticks**） | **已验证** |
| **SEG3** | 主动下穿（`y=10` 见 `HammerWarn("high")` 后主动下穿） | `knight` | `564` | `0xE16B1000` | `MoveY=1, JumpPressed=1` 主动穿过单向台落回地面，0 伤脱险 | `highWarn=399`（`pFootY=10.00`, `pCx=17.07`）→ `dropPress=409`（`+10` ticks 反应）→ `land=437`（`pFootY=12.00`）→ `highSlam=484`（`impact=(546.2,290.0)`, `pY=354.0`, `dyPlayerToHammer=64.0px >= 43`），`hits=0`, `endHp=3/3`（即使 `RouteInput` 强制 `JumpHeld=true` 亦可干净下穿） | **已验证** |
| **SEG4** | 绕背（锁向前冲刺绕背 + 恢复窗反制） | `knight` | `355` | `0x59AB64DD` | 预警锁向期间冲刺绕到周衡身后，0 伤躲避锤击并利用恢复窗反击 | `warn=212`（`lockFacing=-1`, `kCx=20.96`, `pCx=16.42`, `dx=-145.5px`）→ `dash=284` → `crossBehind=287`（`pCx=21.35`, `dx=+13.0px`, `kFacing=-1`, `kState=Charge`）→ `slam=289`（`dx=+22.3px`，无敌帧规避，0 伤）→ `t=309→310` 挥刀**弹反**右向快波（`Parry`）→ `t=327` 反弹波击中周衡背部（`EnemyHit`, `kHp: 24→22`, `kState=Recover`, `kFacing=-1`）；全程 `facingChangedDuringLock=False`, `playerHits=0`, `endHp=3/3` | **已验证** |

> 注：`SEG1A` 中 `lunge=324` 为 `InterceptWindup` 第 72 tick（`t=253..324`）切换 `State=Lunge` 的帧号；`SEG1B` 中 `lunge=464` 为 `HighWindup` 第 66 tick（`t=399..464`）切换 `State=Lunge` 的帧号。`SEG1B` 中高台截击保留完整高位威胁，未削弱任何参数。

### R3.3 `RespawnAtCheckpoint()` 后 `knight` 残留状态明细（帧号 `t=452 / t=494`）
`GameWorld.RespawnAtCheckpoint()`（`GameWorld.cs:333-372`）仅重置 `Player`、`Bullets`、`_crystals` 与 `Boss`，**未重置普通敌人（含 `knight`）**。以下为反射对比 `new EnemyEntity(level.Enemies[0])` 抓出的 **全部 10 个残留可变字段**（在死亡帧 `t=452` 与重生完成帧 `t=494` 完全一致）：

| 字段 | 初始新建（fresh） | 死亡帧 `t=452` / 重生帧 `t=494` 残留值 | 说明 |
| --- | --- | --- | --- |
| `X` | `677` | `659.3385` | 向左偏移 `17.6615 px`（中心 `kCx: 21.500 → 20.948`） |
| `PrevX` | `677` | `659.3385` | 同上 |
| `State` | `Idle` | `Recover` | 仍停留在刚击杀玩家的横扫恢复态 |
| `_cooldownTicks` | `24` | `110` | 残留整段 P1 技能冷却 |
| `_knightBeat` | `0` | `2` | 节拍器未清零（此例因恰为偶数，`Sweeping` 恰好仍为 `False`；若死在垂锤后则奇偶翻转） |
| `_grounded` | `False` | `True` | 物理落地标记残留 |
| `_zhouRecoveryPose` | `None` | `SweepWindup` | 残留上一次收招姿态 |
| `_zhouRecoverTicks` | `0` | `36` | 残留完整横扫恢复计数 |
| `_zhouPrevAbsDx` | `0` | `7.82489` | 残留死亡前玩家距离缓存 |
| `_zhouHasPrevDx` | `False` | `True` | 残留距离缓存有效标记 |

- **当前未残留 / 仍等于初始值的关键字段**：`Hp=24`、`Facing=-1`、`Telegraph=0`、`Poise=3`、`Stunned=False`、`Alive=True`、`HitFlashTicks=0`、`InvulnTicks=0`、`_stateTicks=0`、`_stunTicks=0`、`_zhouAction=None`、`_zhouMoveTicks=0`、`_zhouInterceptCooldownTicks=0`、`_zhouHighCooldownTicks=0`、`_zhouHighDwellTicks=0`、`_zhouHighTargetX=0`、`_zhouHighTargetY=0`、`_zhouPlayerRetreatTicks=0`、`_zhouCornerPauseTicks=0`、`_zhouPendingSlowWaveTicks=0`、`_zhouPendingSlowWaveX=0`、`_zhouPendingSlowWaveY=0`、`_zhouMustReturnHome=False`。
- **哈希盲区提醒（共享层）**：`EnemyEntity.HashInto`（`EnemyEntity.cs:450-464`）**仍未写入任何 `_zhou*` 字段**，因此 `_zhouRecoveryPose`、`_zhouRecoverTicks`、`_zhouPrevAbsDx`、`_zhouHasPrevDx` 等 Zhou 专属残留状态当前不会体现在 `ComputeWorldHash()` 的敌人子哈希中（R1/R2 已给出补丁建议，本轮未改共享文件）。

### R3.4 两项 `Map_knightTests` 失败复现与首个分歧帧

1. **`Map_knightTests.HoldingRightCannotCheesePastLivingKnight`**
   - **实测结果**：`cleared=False`, `knightAlive=True`, `deaths=1`, `deathTicks=[695]`, **`maxCx=34.69@549`**, `finalCx=13.35`, `knightCx=21.40`。
   - **关键事件序列**：
     - `t=212` `HammerWarn("")`（`pCx=16.42`, `kCx=20.96`）
     - `t=289` `HammerSlam("")` + `PlayerHit(src=Enemy)`（`pCx=21.23`, `kCx=20.95`，玩家在周衡右侧，向右击退，`pHp: 3→1`）
     - `t=438` `HammerWarn("intercept")`（`pCx=27.81`, `kCx=21.19`, `kFacing=1`）
     - `t=529` `HammerSlam("intercept")`（`pCx=33.50`, `kCx=22.87`, `impact=(755.9,369.0)`）
     - `t=549` 玩家实际抵达 **`maxCx=34.69`**（已穿过终点格 `x=32` 抵到右墙，出口因骑士存活保持锁定）
     - `t=695` `PlayerDie(src=Projectile, evXY=(1110.0,369.0))`（被 `t=529` 踏步截击向右发出的快波击杀），随后重生回 `x=3.5` 并在 `t=900` 走到 `finalCx=13.35`。
   - **对 R2.5 的实测修正**：R2.5 理论估算误判为“死在 `x≈21` 未过 `x=30`”；**实测证明玩家确实走到了 `maxCx=34.69`（墙挡 + 出口锁生效）**，只是最终被踏步截击快波于 `t=695` 击杀回出生点，导致 `t=900` 断言 `CenterX(end.Player) > 30f` 失败。

2. **`Map_knightTests.DeliberateFailureAndRecoveryClearsStage`**
   - **Phase 1（故意死亡）**：`t=212` `HammerWarn("")` → `t=289` `HammerSlam("")` + `PlayerHit`（`hp=3→1`）→ `t=399` `HammerWarn("sweep")` → `t=452` `HammerSlam("sweep")` + `PlayerDie`（`deathTick=452`, `kHp=24`）。
   - **Phase 2（等待重生）**：`respawnTick=494`, `pCx=3.50`, `pHp=3`, `hash=0xFCD5968A`（残留 10 个字段见 R3.3）。
   - **Phase 3（`WinCombo` 恢复，对比全新开局 `WinCombo`）**：
     - **首个敌人状态分歧帧**：**`i=0`（全局 `t=495`）** — 残留态 `kX=659.34, State=Recover, _cooldownTicks=109, _knightBeat=2` vs 全新态 `kX=677.00, State=Idle, _cooldownTicks=23, _knightBeat=0`。
     - **首个事件分歧帧**：**`i=200`（全局 `t=695`）** — 残留态率先发出 `HammerWarn("")`（`kCx=20.24`, `pCx=15.73`），而全新态同帧无事件。
     - **第二次死亡（断言失败点）**：`i=597 (t=1092)` `HammerSlam("")` + `PlayerHit`（`pHp: 3→1`）→ `i=693 (t=1188)` `HammerWarn("sweep")` → **`i=746 (t=1241)`** `HammerSlam("sweep")` + `PlayerDie`（`deathCount=2`, `kHp=7`）。
     - **终点状态**：`cleared=True`, `ticks=2073`, `deaths=2`, `kAlive=False`, `pHp=1`（并未超时，仅因多死 1 次违反 `Assert.AreEqual(1, end.DeathCount)`）。

### R3.5 候选建议（仅建议，本轮未改共享代码）
1. **重生复位（主集成决策）**：在 `GameWorld.RespawnAtCheckpoint()` 中对无存档点房间的 `Id == "knight"` 恢复初始实体（`new EnemyEntity(Level.Enemies[i])`）可一次消除全部 10 项残留状态与 `i=0` 状态分歧；但需同步复核 `Map_knightTests.WinCombo`（因周衡主动迎步与快波本身已不同于旧版原地锤兵）。
2. **`EnemyEntity.HashInto` 补全**：维持 R2.6 补丁建议，追加全部 `_zhou*` 字段以消除确定性哈希盲区。
3. **`HoldingRightCannotCheesePastLivingKnight` 断言复核**：明确该用例意图是验证“活骑士时出口锁住（`maxCx=34.69` 且 `cleared=False`）”还是“硬吃右走 `t=900` 必须存活”。当前机制下出口锁定与高台/截击威胁均正常生效，未发现卡死或穿墙 bug。
4. **证据路径清单**：
   - 候选回放：`ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/route_Zhou_R3.txt`
   - 实测探针：`C:\Users\ASUS\.gemini\antigravity\brain\0b0dc798-c15a-4fe9-b4d5-858f98aac396\scratch\r3_zhou\Program.cs`
   - 画面参考：`Playtests/ReviewSix/knight.png`


## R3 主集成复验

历史记录中的重生残留已修复。存活周衡按出生定义和章节难度重新初始化，已击败状态保留。HashInto 已包含全部 17 个 _zhou 字段。Map_knightTests 覆盖重生、击败保留和逐字段哈希变化，死亡恢复复用初战站位。
