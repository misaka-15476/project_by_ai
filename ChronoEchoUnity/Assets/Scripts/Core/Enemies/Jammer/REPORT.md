# Jammer（干扰无人机 · `dojo-drone`）精修报告

## 1. 基线与模块信息

- **模块 ID**：`Jammer`（识别方式 `Id == "dojo-drone"`，`Kind == EnemyKind.Turret`，原血量 `MaxHp = 4` 保留）
- **改动文件（严格限 3 个专属文件）**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/Brain.cs`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_JammerTests.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/REPORT.md`
- **基线说明**：
  - 当前环境无 `git`，未创建分支提交；改动仅限上述 3 个独占文件，未触碰 `EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`、`EnemyLibrary.cs`、`Contracts.cs`、任何地图或既有测试文件。
  - 当前机器未安装 Unity `2022.3.62f3c1`，因此 `Playtest.cmd` / `Playtests/enemy-Jammer.zip` 打包与实机验收暂标记 **待构建（PENDING）**。
  - 既有基线已知失败：`CombatTests.ChapterRoute`（未改动）。
  - 联测房间：`shards`（`ChapterRun.Zone = 3`，高档）、`skyline`（`ChapterRun.Zone = 3`，高档）。
  - 并行约定：本模块未直接运行 `dotnet test` / `dotnet build`，待总集成统一运行验证。

## 2. 巡航锚点、避让模型与状态优先级

严格按 **死亡 → 受控/硬直/冻结 → 已承诺招式 → 新决策** 顺序执行：

1. **死亡/硬直/冻结**：由 `EnemyEntity.Update` 与 `GameWorld.cs` 前置拦截；眩晕结束 `State` 回到 `Idle` 时，`JammerResetToAnchor()` 自动清除残留阶段、`Telegraph`、速度与锁向标记。
2. **已承诺招式**：进入 `Charge`、`Evade`、`Reposition`、`Expose` 后先执行完本段，不被跨边界抖动打断。
3. **巡航锚点 (`Anchor`)**：
   - 以 `(HomeX, HomeY)` 为中心，软系绳约束 `HomeX ± 56 px`、`HomeY - 16 px .. HomeY + 12 px`。
   - 向上 `16 px` 上限保证在 `skyline` 房中即便无人机斜退，`R04(55..61)` 仍严格处于 `JamRadius = 135 px` 之外（`272 - 16 - 113 = 143 px > 135 px`）。
   - 位移前经 `Physics2D.GetTile`、`Physics2D.OverlapsAnySolid` 与 `Physics2D.RaycastWorld` 检测顶障、墙体、狭道与关闭闸门，再经 `Physics2D.MoveAndCollide` 结算，杜绝穿模与出界。
   - 空闲时以 `72 px/s` 平滑回锚。
4. **防无限风筝（单次斜退）**：
   - 中/高档（`_tier >= 1`）玩家进入 `96 px` 内且未耗尽撤退次数时，仅触发**一次**斜上后撤（`24` tick，16 tick 推进 + 8 tick 刹停），随后强制进入 `Expose`（`80` tick 露核）。
   - 即使撞墙或顶障被夹住，同样消耗本轮撤退次数并进入 `240` tick 冷却；只有冷却归零且玩家退离 `>= 144 px` 才重新装填，杜绝贴墙死循环或无限拉扯。

## 3. 逐招参数表（120 Hz 逻辑 tick）

| 招式 | 阶段 / `EnemyState` | 触发距离 | 预警 (`Telegraph`) | 锁向时刻 | 有效帧 | 碰撞 / 判定范围 | 恢复 (`露核`) | 冷却 | 可弹反 | 可打断 |
|---|---|---|---|---|---|---|---|---|---|---|
| **紫环内收（干扰脉冲 + 定向弹）** | `Charge` / `Charge` | `|dx| ≤ 260 px`、`\|dy\| ≤ 176 px` 且 LOS 通畅 | `60` tick (`0.50 s`)，`JamLock` 起始抛出，`Telegraph` 线性升至 `1` | 第 `46` tick 锁定（末 `14` tick 固定朝向与弹道） | 第 `60` tick（1 tick 瞬发 `JamFire` + 生成子弹） | 脉冲圆域 `r < 135 px` (`GameWorld.InsideJammer`，施加 `JamTicks = 90`)；定向弹 `v = 190 px/s`、`r = 5 px` | 低/中档直入 `80` tick；高档先经 `42` tick 横移刹停再入 `80` tick | 低/中档 `Expose` 后 `18` tick；高档 `Expose` 后 `0` tick（总循环 `182` tick） | **定向弹：可弹反**（反击 `460 px/s` 造成 2 伤）；**紫环脉冲：不可弹反**（可冲刺无敌帧 `Dodge` 或离圈规避） | **可**（击破或 `BreakPoise` 破韧眩晕立即中断；普通轻击不打断；`Turret` 不吃 `ApplyImpact` 硬直） |
| **单次斜退（避让）** | `Evade` / `Alert` | 仅 `_tier >= 1`；直线距离 `< 96 px`、有 LOS、未撤退且冷却为 0 | 无攻击预警（`Telegraph = 0`） | 起始确定背向（`awayX`） | `24` tick（16 推进 `115 / -58 px/s` + 8 刹停） | 无攻击判定，仅受系绳与顶障/墙体约束 | 接 `80` tick `Expose` | `240` tick + 玩家退离 `>= 144 px` 重装填 | 不适用 | 可（击破 / 破韧眩晕） |
| **横移刹停（高阶换位）** | `Reposition` / `Patrol` | 仅 `_tier >= 3`；`JamFire` 后自动衔接（**与开火严格互斥**） | 无攻击预警（`Telegraph = 0`） | 交替探测左右净空与系绳余量，选宽侧；狭道原地刹停 | `42` tick（24 横推 `108 px/s` + 18 线性刹停） | 无攻击判定，绝不发射或蓄力 | 接 `80` tick `Expose` | 刷新撤退冷却下限 `140` tick（防连退） | 不适用 | 可（击破 / 破韧眩晕） |
| **露核（惩罚窗口）** | `Expose` / `Recover` | 攻击 / 斜退 / 换位结束后强制进入 | `Telegraph = 0` | 不更新 | `80` tick (`0.67 s`) 静止悬停 | 受击盒 `26×26 px`（`MaxHp = 4`） | 本身即恢复窗口 | — | 不适用 | 可击破 |

> 注：无人机为 `EnemyKind.Turret`，`IsHazardousContact()` 返回 `false`，无接触伤害，鼓励玩家跳斩近身拆机。

## 4. 档位演进

- **低档（`_tier == 0`）**：锚点悬停 + 紫环蓄力 `60` tick（`JamLock` → 第 46 tick 锁向 → `JamFire` + 定向弹）+ 露核 `80` tick。只教一种复合节奏威胁。
- **中档（`_tier 1..2`）**：增加近身 `< 96 px` 单次斜上后撤 `24` tick → 露核 `80` tick（带顶障/墙体检测与防风筝冷却）。引入第二种距离选择。
- **高档（`_tier 3..4`，含 `shards` / `skyline`）**：射击后增加 `42` tick 横移刹停（24 推进 + 18 刹停，与开火严格互斥，狭道原地刹停）再接 `80` tick 露核；撤退冷却下限 `140` tick 确保与 `skyline` 240-tick 判定窗口完全兼容（最坏相位 `42 + 80 + 60 = 182 < 240`）。

## 5. 四条行为轨迹与测试覆盖（`Enemy_JammerTests.cs`）

| 轨迹 / 用例 | 预期行为 | 死循环 / 漂移风险 |
|---|---|---|
| **静止** | 固定周期蓄力→发射→（高档横移刹停）→露核，始终在 `HomeX ± 56 px` 内 | 无 |
| **持续后退** | 已承诺蓄力收尾后平滑回锚至 `Idle`，不追出房间 | 无 |
| **跳过头顶** | 第 `46` tick 锁向后仍朝原侧发射，玩家可从上方安全越过；不因越头反复斜退 | 无 |
| **反复贴边 / 边界跨越** | 在 `248/282 px` 跨界不重入 `JamLock`；贴 `96 px` 或背墙/低顶被夹住不穿模、不无限风筝 | 无 |
| **击破 / 破韧打断** | `BreakPoise()` 清 `Telegraph` 停发；击破立即 `Dead` 且后续 0 事件 0 子弹 | 无 |
| **联测 `shards` / `skyline`** | 两房均通过 `LevelValidator`，`dojo-drone` 位置漂移严格在系绳范围内 | 无（待统一跑测验收） |

## 6. 美术交接清单（仅盘点，未改动原件）

目录 `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/` 现存原图（均为 `2048×2048` JPG，附 `.meta`）：

| 文件 | 尺寸 | 字节数 | 说明 |
|---|---:|---:|---|
| `Jammer_01.jpg` | 2048×2048 | 2,048,110 | 悬停 / 发现 / 横飞 / 制动（4×4） |
| `Jammer_02.jpg` | 2048×2048 | 1,980,588 | 上升 / 下降 / 横移闪避 / 后撤（4×4） |
| `Jammer_03.jpg` | 2048×2048 | 2,052,692 | 干扰前摇 / 干扰循环 / 脉冲 / 解除（4×4） |
| `Jammer_04.jpg` | 2048×2048 | 2,051,892 | 受击 / 断频 / 坠落 / 坠毁（4×4） |

- 现用回退图：`ChronoEchoUnity/Assets/Resources/Art/Sliced/V03/Jammer_Drone_0_0.png`。
- 切片输出目标：`ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Jammer/`（待总集成或美术管线切片，本任务未修改原件）。

## 7. 待总集成共享补丁清单（未修改共享文件）

### 7.1 `EnemyEntity.HashInto(Fnv1aHasher h)`（确定性哈希完备化）

当前 `EnemyEntity.cs` 的 `HashInto` 已包含 `X, Y, Vx, Vy, Facing, Hp, State, Telegraph, Stunned, Alive, _stateTicks, _cooldownTicks, _stunTicks, _aimDirX, _aimDirY`。若需将 Jammer 新增内部字段一并纳入确定性回放校验，请在 `EnemyEntity.cs:430` 附近补入：

```csharp
if (Drone)
{
    h.Int((int)_jammerPhase)
        .Bool(_jammerEvaded)
        .Int(_jammerRetreatCooldown)
        .Bool(_jammerAimLocked)
        .Float(_jammerMoveDirX)
        .Float(_jammerMoveDirY)
        .Int(_jammerRepositionDir)
        .Int(_jammerCycles);
}
```

### 7.2 可选：`GameWorld.cs` 击破即时清除玩家残余 `JamTicks`（按需决策）

目前无人机被击破后已立即停止发出新 `JamLock` / `JamFire` / 子弹；既有设计中已触发的 `Player.JamTicks = 90` 会在 `Player.cs` 倒计时归零。若产品希望「击破瞬间同时清空玩家身上已挂上的干扰状态」，可在 `GameWorld.cs` 击杀结算处（`EnemyDie`）增加：

```csharp
if (enemy.Drone && res.Killed)
{
    Player.JamTicks = 0;
}
```

### 7.3 待完成项
- [ ] 总集成统一运行 `dotnet test ChronoEchoUnity/DotNetTests` 验证 `Enemy_JammerTests`、`Map_shardsTests`、`Map_skylineTests` 全绿。
- [ ] 安装 Unity `2022.3.62f3c1` 后执行 `Playtest.cmd` 生成 `Playtests/enemy-Jammer.zip` 并实机试玩截图。
- [ ] 视需求接入 7.1 `HashInto` 补丁及 7.2 `JamTicks` 清零逻辑。


---

## R2 复验

### 1. 本轮范围与基线说明

- **改动文件（严格限专属目录与测试文件）**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/Brain.cs`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_JammerTests.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/REPORT.md`（追加本节，保留 R1 记录）
- **环境说明**：
  - 当前机器无 `git`、未安装 Unity `2022.3.62f3c1`，无法执行 `Playtest.cmd` 构建与实机截图（标记 **待构建 / 待实测**）。
  - 并行约定：本轮未在代理内执行 `dotnet test` / `dotnet build`，统一由主集成串行执行验证。
  - 依据：`Playtests/EnemyReview/REVIEW.md`、`Regression.csv`、`full-tests.log`、`Probes.log`。

### 2. R1 五房根因定位与参数校准

五个受影响房间均为高档章节入口：`mirror`（`Zone = 3`）、`shards`（`Zone = 3`）、`skyline`（`Zone = 3`）、`stage-5`（`Zone = 3`）、`stairs`（`Zone = 4`）。

核查确认 R1 `Brain.cs` 存在三处系统性过宽参数，直接挤压五房安全观察位与近身窗口：

| 参数 | R1 数值 | R2 数值 | 校准依据 |
|---|---:|---:|---|
| `JammerTetherX` | `56 px`（±1.75 格） | `24 px`（±0.75 格） | 防止横移把 `JamRadius = 135 px` 推入五房安全落点与检查点 |
| `JammerTetherUpY` | `16 px` | `12 px` | 提升 `skyline` 高架天桥余量并保持 `stairs` `R09` 站立/跳斩可达 |
| `JammerRepositionSpeed` | `108 px/s`（理论 `29.7 px`） | `80 px/s`（精确 `21.67 px`） | `24` 推进 + `18` 线性刹停完整落在 `24 px` 系绳内，不提前撞限幅 |
| `JammerCloseEvadeRange` | `96 px`（3 格） | `80 px`（2.5 格） | 避免玩家刚跳上甲板近身即被弹退；保持与 `144 px` 重装填迟滞区间 |
| `JammerEnterReposition` 探测距 | `48 px` | `JammerTetherX + 8f` (`32 px`) | 与新系绳范围一致，狭道原地刹停 |
| `ctx.SpawnBullet` 调用 | 直接调用 | `ctx.SpawnBullet?.Invoke(...)` | 防空回调异常（无行为改变） |

保留的核心机制与数值：`MaxHp = 4`、`Charge = 60`（`46` 锁向）、`Reposition = 42`（与开火严格互斥）、`Expose = 80`、`Evade = 24`（单次斜退，`240` tick 冷却 + `>= 144 px` 脱离重装填）、`BulletSpeed = 190 px/s`、`BulletRadius = 5 px`。

#### R2 最坏系绳角（`±24 px` X / `-12..+12 px` Y）安全边界复核

| 房间 | 无人机锚点 | 安全位 / 检查点 | R1 最坏距离 | R2 最坏距离 | 对 `JamRadius = 135 px` |
|---|---|---|---:|---:|---|
| `skyline` | `(58.5, 8.5)` | `safe54 (54.5, 11.5)` | `120.0 px` ❌ | `141.6 px` | **安全（+6.6 px）** |
| `skyline` | `(58.5, 8.5)` | `PreRing R08 (53.5, 7.5)` | `108.8 px` ❌ | `139.7 px` | **安全（+4.7 px）** |
| `skyline` | `(58.5, 8.5)` | `HighOverpass R04 (58.5, 3.5)` | `144.0 px` | `148.0 px` | **安全（+13.0 px）** |
| `skyline` | `(58.5, 8.5)` | `EastPier R07 (63.5, 6.5)` | `122.1 px` ❌ | `150.3 px` | **安全（+15.3 px）** |
| `skyline` | `(58.5, 8.5)` | `EastPier` 起跳沿 `68.3`（侦测 `260 px`） | `257.6 px` ❌ | `289.6 px` | **侦测圈外（+29.6 px）** |
| `mirror` | `(68.5, 8.5)` | `rest72 (72.5, 11.5)` | `120.0 px` ❌ | `141.6 px` | **安全（+6.6 px）** |
| `mirror` | `(68.5, 8.5)` | `Copper` 门口 `(73.2, 6.5)` | `114.1 px` ❌ | `141.7 px` | **安全（+6.7 px）** |
| `shards` | `(68.5, 8.5)` | `rest72 (72.5, 11.5)` | `120.0 px` ❌ | `141.6 px` | **安全（+6.6 px）** |
| `shards` | `(68.5, 8.5)` | `R10` 起跳沿 `(63.5, 9.5)` | `114.0 px` ❌ | `139.7 px` | **安全（+4.7 px）** |
| `stage-5` | `(69.5, 8.5)` | `R08` 预告台 `(74.5, 7.5)` | `108.8 px` ❌ | `139.7 px` | **安全（+4.7 px）** |
| `stairs` | `(76.5, 8.5)` | `BelfryCover (82.0, 6.5)` | `134.8 px` ❌ | `164.9 px` | **安全（+29.9 px）** |

### 3. 关联失败用例逐项复核（8 项：6 单换 + 2 组合）

> 注：由于并行阶段未运行 `dotnet test`，以下「R2 结论」严格区分「已校准待统一跑测复验」与「待协查」，不伪造运行结果。

| 用例 | 单换/组合 | R1 首验报错与分歧原因（据 `full-tests.log` / 源码分析） | 无人机位置 / 干扰边界 / 玩家落点 / 残影与死因 | R2 分类 |
|---|---|---|---|---|
| `Map_mirrorTests.UpperCopperVaultOpensAndGrantsRelicThenClears` | 单换 Jammer | `DropThrough(VaultDropToR12) timed out at x=74.19, footY=7.00, grounded=True, alive=True, hp=2` | 玩家在 `R07(73.2)` 准备下穿时受 `hp=2` 击退（`+260 px/s`），被推至实心铜封底 `x=74.19 (#)` 无法下穿；R1 `56 px` 系绳更将干扰圈拉入 `73.2`。R2 已将 `TetherX` 收窄至 `24 px` 使 `73.2` 退回圈外（`141.7 px`），但定向弹（`190 px/s`）相位仍可能命中站立目标 | **待统一跑测复验**（若仍被定向弹击退，则属旧固定输入未躲弹/需候选回放） |
| `Map_shardsTests.CombatRouteKillOutriderFirstThenJammer` | 单换 Jammer | `R10->DroneDeckR09 timed out at x=65.14, footY=7.67, grounded=False, vy=76.2, alive=True` | 先击杀 `outrider` 期间无人机已进入战斗循环；R1 `56 px` 左移将干扰圈推进 `R10` 起跳沿（`114 px`），起跳受击/延迟导致 90 tick 内未落地。R2 已收敛至 `±24 px`（`R10` 沿 `139.7 px`）并缩减斜退触发距至 `80 px` | **待统一跑测复验** |
| `Map_skylineTests.MainlinePreRecordJammerCrossingClearsStage` | 单换 Jammer | `Act3_Reconnect->R06 timed out at x=76.99, footY=12.00, grounded=True, vy=0.0, deaths=0` | 预录残影成功存续并完成圈内弹跳；问题出在之后 `EastPier R07(68.3)->R06`。R1 `+56 px` 右移同时把干扰圈拉入 `EastPier(63.5)`（`122.1 px`）且把 `68.3` 拉入 `260 px` 侦测圈（`257.6 px`），引发额外射击干扰起跳。R2 已双双恢复至安全外（`150.3 px` / `289.6 px`） | **待统一跑测复验** |
| `Map_stage_5Tests.AlternateDualEchoFastLineClearsStage` | 单换 Jammer | `Regression.csv` 标记单换失败（`full-tests.log` 未录得该行详细堆栈，待复跑取确切 tick） | `dojo-drone(69,8)` 位于 `R09(67..71)`；R1 `+56 px` 横移侵入 `R08(73..76)` 预告台干扰安全距（`108.8 px`），`96 px` 斜退亦会在玩家落 `R09` 时后撤影响连跳/斩击节奏 | **待统一跑测复验** |
| `Map_stage_5Tests.MainlineSpiralTowerClearsStage` | 单换 Jammer | `Regression.csv` 标记单换失败（同上，待复跑记录确切首分歧 tick） | 同 `stage-5` 顶站 `R09->R08->Goal` 段；R2 已收窄 `TetherX=24 px`、`TetherUpY=12 px`、`CloseEvadeRange=80 px` | **待统一跑测复验** |
| `Map_stairsTests.LowGroundSwitchbackPassesHammerAndClears` | 单换 Jammer（亦受 Turret 影响） | `R05->GoalDeck timed out at x=86.08, footY=6.92, grounded=False, vy=495.0, alive=True, hp=1` | `dojo-drone` 在 `R09` 已被击破，失败点在之后 `watch(88,6)` 火力覆盖的 `R05->GoalDeck`（`hp=1`，差 `0.12` 格）。R1 `96 px` 过早斜退与 `56 px` 横移拖长了拆机耗时与扣血，导致到达 `watch` 周期相位偏移 | **待统一跑测复验**（亦受 `Turret` 协查影响） |
| `Map_mirrorTests.BrokenBridgeRecoveryLedgeCatchesFallAndReachesGoal` | 仅组合失败（单换 Jammer/Turret 均过） | `MoveToXAirAware(88.50) timed out at x=46.48, footY=12.00, grounded=True, alive=True, hp=3` | 东侧回廊（`dojo-drone` + `relay` + `watch` 组合）击杀玩家后复活至 `rest44(44,11)`，测试固定输入继续向右撞关闭双闸停在 `46.48` | **待协查**（Jammer × Turret 组合，未擅改其他模块或地图） |
| `Map_mirrorTests.MainlineDoubleEchoSkipCopperClearsStage` | 仅组合失败（单换 Jammer/Turret 均过） | `MoveToX(85.80) timed out at x=47.73, footY=12.00, grounded=True, alive=True, hp=3` | 同上，组合火力导致东侧死亡并复活至 `rest44(44,11)`，在关闭双闸西侧超时 | **待协查**（Jammer × Turret 组合，未擅改其他模块或地图） |

### 4. 新增 R2 专项高档位 / 章节入口测试（`Enemy_JammerTests.cs`）

保留全部 7 项 R1 原测试断言不删不弱，新增 6 项 R2 章节入口高档位验证测试（`tier = 2, 3, 4`）：

1. `R2_TetherKeepsAllFiveRoomsSafePerchesOutsideJamRadius`：五房最坏系绳角（`±24 px / ±12 px`）核验 + 真实地图 `480` tick 高档位压迫（零穿墙、零移动开火重叠、严格系绳内）。
2. `R2_Stage5AndMirrorPreRecordEchoOutsideJamAndPersistAcrossZone`：`stage-5` / `mirror`（`tier = 3`）压板安全校验、圈外预录残影、入圈被干扰后残影存活且拦截新 `Q`、击破立即清 `Telegraph` 并归零后续 `JamLock`/`JamFire`。
3. `R2_SkylineHighTierTwoEchoBouncesRemainFeasible`：`skyline`（`tier = 3`）核验 `TrialReady`、`PreRing R08(53.0,7.5)` 两周期全程 `JamTicks == 0`，且保留完整横移刹停与 `>= 80` tick 露核窗口。
4. `R2_ShardsHighTierKillOrdersBothLeaveDroneReachableAndClearJam`：`shards`（`tier = 3`）覆盖先杀 `dojo-drone` 与先杀 `outrider` 双顺序，确认甲板可达、不无限后退、破韧即清预警、击破即停。
5. `R2_StairsTier4ReachabilityAndHammerJammerLayerSwitchWindow`：`stairs`（`tier = 4`）确认 `R09` 实心板隔离 `dojo-hammer`/`rest72` 与 `dojo-drone` 视线（保留换层窗口）、`BelfryCover` 在干扰圈外、无人机保持在 `R09` 可近身范围内并完整执行 `42` 横移 + `80` 露核。
6. `R2_HighTierEvadeAndRepositionNeverOverlapOrClipOrInfiniteRetreat`：`tier = 2, 3, 4` 窄室贴顶贴墙 `480` tick 持续贴身追击，验证无穿墙、无移动开火重叠、240 tick 内最多斜退 1 次、`BreakPoise()` 中断蓄力/横移立即清 `Telegraph`。

### 5. 待主集成统一执行项

- [ ] 主集成串行运行 `dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_JammerTests"` 及 5 房 8 项关联测试与全量测试，回填确切首分歧 tick 与通过状态。
- [ ] 对 `mirror` 两项仅组合失败用例（`BrokenBridgeRecoveryLedgeCatchesFallAndReachesGoal`、`MainlineDoubleEchoSkipCopperClearsStage`）与 `Turret` 联合复查。
- [ ] 若跑测后仍有固定脚本被 `190 px/s` 定向弹命中导致的旧输入相位过期，再按实测输出提交对应 `route_<房间ID>_Jammer_R2.txt` 候选回放。
- [ ] R1 §7.1（`EnemyEntity.HashInto` 补丁）与 §7.2（击破清零 `Player.JamTicks` 可选补丁）继续待主集成决策接入。
- [ ] Unity `2022.3.62f3c1` 安装后补齐 `Playtest.cmd` 打包与三段实机截图证据（预警 / 命中或脱险 / 恢复）。


---

## R3 复验

### 1. 本轮范围、源码指纹与规则核查

- **严格遵守 R3 边界**：本轮仅补充真实仿真证据、候选输入与对 `shards` 的调整建议；**未修改任何 `.cs` 源码**（未动 `Jammer/Brain.cs`、`EnemyEntity.cs`、`GameWorld.cs`、`Maps/shards/Room.cs`、`Enemy_JammerTests.cs`、`Map_shardsTests.cs`），**未重编 `DotNetTests`**，**未改任何房间的 `JamRadius` (`135 px`)**。
- **本轮新增/追加文件**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/REPORT.md`（追加本节，保留 R1 / R2 原文）
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/route_Jammer_R3.txt`（起始房间：`shards`）
- **最新源码指纹（SHA-256，统一 LF，前 12 位）**：
  - `Jammer/Brain.cs`：`917b031571f0`
  - `Maps/shards/Room.cs`：`c8f8ae441d3f`
  - `Map_shardsTests.cs`：`fdd97ee940d0`
  - `EnemyEntity.cs`：`bb7f8087081a`
  - `GameWorld.cs`：`5cab92c57385`
- **联调场景参数**：直接引用预编译 `ChronoEchoUnity/DotNetTests/bin/Debug/net8.0/ChronoEcho.Core.Tests.dll` 运行；`shards` 为 `Chapter=True`、`Zone=3`（高档位）、`JamRadius=135 px`；`dojo-drone` 锚点 `Home=(2192.0, 272.0)`（`Tx=68, Ty=8, MaxHp=4`），`watch` 锚点 `Home=(2480.0, 208.0)`（`Tx=77, Ty=6, SingleShot=true`），`outrider` 锚点 `Home=(2256.0, 369.0)`（`Tx=70, Ty=11`）。

### 2. `Map_shardsTests.CombatRouteKillOutriderFirstThenJammer` 逐帧复现

- **预期 vs 实测**：
  - **预期**：先击杀 `outrider`，经 `R10(60..63)` 在 `90` tick 内起跳落上 `DroneDeckR09(65.2..70.5, row 9)`，拆掉 `dojo-drone` 后抵达 `Goal(94,11)`。
  - **实测**：`R10->DroneDeckR09` 在 **`t=1201` 超时**，玩家位置 `x=65.14, footY=7.67, grounded=False, vy=76.2, alive=True, hp=1, jam=0`。若超时后继续放行 20 tick，玩家实际会在 **`t=1221` 安全落在 `R09`（`x=65.65, footY=9.00, hp=1`）**。
- **核心结论（首个分歧帧 `t=1179`）**：
  - **并非 `JamRadius` (`135 px`) 或干扰脉冲 `JamTicks` 所致**：全程 **`JammedTicks = 0`**（仅圈内重叠 `100` tick，无一次脉冲命中）；`R10` 起跳落点 `(62.19, 10.00)` 距无人机约 `182 px > 135 px`，完全在干扰圈外。
  - **真正原因**：`dojo-drone` 第 2 发**定向弹（`t=1138` 发射，`v=(-188.5, -23.5)`）**在 **`t=1179`** 命中了 `R10->DroneDeckR09` 下落中的玩家（`x=65.97, footY=8.13`），造成 `hp: 2 -> 1` 与击退 `v=(-260.0, -240.0)`，导致原本可落地的跳跃被推回并延后约 `20` tick，刚好超过 `JumpAndLand` 的 `90` tick 上限。
  - 另：`watch` 炮塔的子弹（`v=(-353.0, 123.7)`）在 `t=1178` 位于 `(2066.8, 352.8)`，从玩家脚下飞过，未参与本次击退。

#### 关键帧状态与弹道记录

| Tick | 段落 / 事件 | `dojo-drone` 状态 / `phase` | `dojo-drone` 中心 `(cx, cy)` / `dHome` | 玩家 `(x, footY)` / `(hp, jam)` | 距离 / 圈内 | 说明与子弹轨迹 |
|---:|---|---|---|---|---|---|
| `890` | `FaultJump->Bridge` 落地 | `Idle / Anchor` | `(2192.00, 272.00)` / `(+0.00, +0.00)` | `(60.24, 12.00)` / `(3, 0)` | `281.6 px` / `False` | `pos=(2179.00, 259.00)` |
| `893` | `JamLock`（第 1 轮） | `Idle->Charge` | `(2192.00, 272.00)` / `(+0.00, +0.00)` | `(60.43, 12.00)` / `(3, 0)` | `276.0 px` / `False` | 开始 60 tick 紫环蓄力 |
| `952` | `JamFire`（第 1 发） | `Charge->Reposition` (`repoDir=-1`) | `(2192.00, 272.00)` / `(+0.00, +0.00)` | `(64.11, 12.00)` / `(3, 0)` | `170.6 px` / `False` | 发射子弹 #1 `(2190.6, 272.8), v=(-164.6, 94.9), r=5`（未命中） |
| `981` | `PlayerHit`（`outrider`） | `Patrol / Reposition` | `(2173.2, 272.0)` / `(-18.8, +0.0)` | `(65.93, 12.00)` / `(2, 0)` | `116.0 px` / `True` | `v=(-260.0, -240.0)`；子弹 #1 仍在 `(2150.8, 295.7)`，系游猎者命中 |
| `994` | 横移结束进露核 | `Reposition->Expose` | `(2170.33, 272.00)` / `(-21.67, +0.00)` | `(65.20, 11.51)` / `(2, 0)` | `116.9 px` / `True` | `pos=(2157.33, 259.00)`，`retCd=98` |
| `1013` | `outrider` 击杀 | `Recover / Expose` (`st=19`) | `(2170.33, 272.00)` / `(-21.67, +0.00)` | `(64.01, 11.98)` / `(2, 0)` | `~141 px` / `False` | 先杀追兵达成 |
| `1044` | 抵达 `x=62.0` | `Recover / Expose` (`st=46`) | `(2170.33, 272.00)` / `(-21.67, +0.00)` | `(62.33, 12.00)` / `(2, 0)` | `~198 px` / `False` | 起跳上 `R10`；`watch` 弹已生成 `v=(-353.0, 123.7)` |
| `1078` | 露核结束 | `Expose->Anchor` | `(2170.33, 272.00)` / `(-21.67, +0.00)` | `(61.63, 8.86)` / `(2, 0)` | `198.3 px` / `False` | `retCd=18` |
| `1079` | `JamLock`（第 2 轮） | `Anchor->Charge` | `(2170.33, 272.00)` / `(-21.67, +0.00)` | `(61.66, 8.83)` / `(2, 0)` | `197.2 px` / `False` | 玩家正跳往 `R10` |
| `1111` | 落地 `R10` | `Charge / Charge` (`st=33, tel=0.55`) | `(2170.33, 272.00)` / `(-21.67, +0.00)` | `(62.19, 10.00)` / `(2, 0)` | `~182 px` / `False` | `R10` 站立点在干扰圈外 |
| `1138` | `JamFire`（第 2 发） | `Charge->Reposition` (`repoDir=+1`) | `(2170.33, 272.00)` / `(-21.67, +0.00)` | `(63.41, 7.17)` / `(2, 0)` | `152.6 px` / `False` | 发射子弹 #3 `(2168.8, 271.8), v=(-188.5, -23.5), r=5` |
| `1178` | 命中前一帧 | `Patrol / Reposition` | `(2192.0, 272.0)` / `(+0.0, +0.0)` | `(65.91, 8.02)` / `(2, 0)` | `88.3 px` / `True` | 子弹 #3 在 `(2105.9, 264.0)`，玩家 `(2109.0, 241.7)`；`watch` 弹在 `(2066.8, 352.8)` |
| **`1179`** | **首个分歧帧（命中击退）** | `Patrol / Reposition` | `(2192.0, 272.0)` / `(+0.0, +0.0)` | `(65.97, 8.13)` / **`(1, 0)`** | `85.3 px` / `True` | 子弹 #3 消失；玩家被击退 `v=(-260.0, -240.0)` |
| `1180` | 回位完成 | `Reposition->Expose` | `(2192.00, 272.00)` / `(+0.00, +0.00)` | `(65.90, 8.07)` / `(1, 0)` | `87.8 px` / `True` | `pos=(2179.00, 259.00)` |
| **`1201`** | **测试超时断言** | `Recover / Expose` (`st=21`) | `(2192.00, 272.00)` / `(+0.00, +0.00)` | `(65.14, 7.67)` / `(1, 0)` | `115.3 px` / `True` | `grounded=False, vy=76.2`（复现原报错） |
| `1221` | 超时后自然落地（对照） | `Recover / Expose` | `(2192.00, 272.00)` / `(+0.00, +0.00)` | `(65.65, 9.00)` / `(1, 0)` | `~93 px` / `True` | 若无 90 tick 上限可正常落地 |

### 3. 候选通关路线验证（不改 `JamRadius` 与任何源码）

- **已保存主候选**：`ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/route_Jammer_R3.txt`
  - **起始房间**：`shards`（从出生点 `(3,11)` 开始，`Chapter=True, Zone=3`）。
  - **格式说明**：纯 8 列 CSV（与 `docs/playtest/route_shards.txt` 及 `Map_forgeTests.cs:372-383` 一致，不含表头以免破坏 `int.Parse` 解析）：`MoveX,MoveY,JumpPressed,DashPressed,SlashPressed,EchoPressed,Freeze,AttackHeld`，回放时按惯例设 `JumpHeld = true`。
  - **路线与时序**：保持**完全一致的西侧路径与先杀追兵顺序**：`t=1013` 击杀 `outrider` → `t=1111` 落 `R10` → **原地等 `80` tick（错开 `t=1138` 定向弹相位）** → 使用原 `maxTicks=90` 跳上 `R09` → `t=1320` 击杀 `dojo-drone` → `t=1797`（`14.98 s`）抵达 `Goal(94,11)`。
  - **文件回放实测**（读取 `route_Jammer_R3.txt` 复跑）：
    - `forceJumpHeld=True`：`cleared=True, ticks=1797/1797, sec=14.98s, deaths=0, hp=2, killed=2, outriderAlive=False, droneAlive=False, rank=S, end=(93.74, 12.00)`（`jamOverlap=113, jammed=105`）。
    - 注：8 列格式不存 `JumpHeld`，故 `forceJumpHeld=False` 无法复现长按跳（属格式已知约定，非路线问题）。
    - 另注：本路线中 `t=1320` 击杀 `dojo-drone` 与其第 3 次 `JamFire` 同帧，玩家残余 `JamTicks=90`（可对照 R1 §7.2 可选清零补丁）。
- **其他已验证候选（仅作对照，未另存文件）**：
  - `R10_wait0_then_R09_max130`（原输入仅将 `JumpAndLand` 上限从 `90` 放宽至 `130`）：`cleared=True, ticks=1823, deaths=0, hp=1, killed=2, jammed=0`。
  - `KillOutrider_R10Edge63.3_JumpR09`（`R10` 前移至 `x=63.2` 再起跳）：`cleared=True, ticks=1802, deaths=0, hp=1, killed=2, jammed=0`。
  - `KillOutrider_then_EastFlank_to_Drone`（先杀追兵后绕东翼 `R10->R08->ShieldDeck->R07->R09`）：`cleared=True, ticks=2285, deaths=0, hp=2, killed=2, jammed=90`。

### 4. 给 `shards` 与主集成的调整建议

1. **优先建议（最小改动 · 仅改测试输入相位）**：`CombatRouteKillOutriderFirstThenJammer` 的失败属**旧固定输入未躲 `t=1138` 定向弹**（非 `JamRadius` 或平台不可达）。建议在 `Map_shardsTests.cs` 的 `R10` 落点后增加 `WaitTicks(..., 80)`（可保持原 `maxTicks=90` 且 `hp=2, S` 评级通关），或将 `R10->DroneDeckR09` 的 `maxTicks` 放宽至 `130`，或起跳点前移至 `x=63.2`。
2. **不要改 `JamRadius`**：`R10` 起跳点与干扰圈已有充裕安全距（`~182 px > 135 px`），且全程 `JammedTicks=0`，调整其他房或全局干扰半径无助于解决定向弹相位问题。
3. **可选地图节拍优化（归 `shards` 决策）**：若希望玩家无需在 `R10` 等弹即可无伤跳上 `R09`，可考虑将 `R10(60..63)` 东扩 1 格或在 `R09` 西沿加低矮掩体，但当前几何已完全可通（本轮未修改 `Room.cs`）。
4. **可选共享补丁（归主集成决策）**：`t=1320` 击杀与 `JamFire` 同帧时会遗留 `JamTicks=90`，如需“击破即时解除残余干扰”，可参考本报告 R1 §7.2 在 `GameWorld.cs` `EnemyDie` 处清零 `Player.JamTicks`。

### 5. 证据位置

- 候选回放（起始房间 `shards`）：`ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/route_Jammer_R3.txt`
- 复现探针工程：`C:\Users\ASUS\.gemini\antigravity\brain\0b0dc798-c15a-4fe9-b4d5-858f98aac396\scratch\r3_jammer\r3_jammer.csproj`
- 复现脚本与对照脚本：`...\scratch\r3_jammer\Program.cs`、`...\scratch\r3_jammer\Program2.cs`
- 原始逐帧输出日志：`...\scratch\r3_jammer\trace.log`
