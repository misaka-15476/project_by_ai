# Relay（稳频中继灯）开发与验收报告

## 1. 模块与基线信息

- **模块 ID**：`Relay`（单位识别：`Id == "relay"`，`Kind == EnemyKind.Turret`）
- **基线血量**：`MaxHp = 5`（由 `EnemyEntity.cs` 固定，未改动）
- **专属改动文件**：
  1. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Relay/Brain.cs`
  2. `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Relay/REPORT.md`
  3. `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_RelayTests.cs`
- **环境与基线限制**：
  - 当前工作区 `git` 不可用，无法记录 commit hash / 创建 `codex/` 分支。
  - 本机未安装 Unity `2022.3.62f3c1`，`Playtest.cmd` 与 `Playtests/enemy-Relay.zip` 实机打包待补。
  - 既有失败用例 `CombatTests.ChapterRoute` 未改动。
  - 按并行开发约定，未直接执行 `dotnet test` / `dotnet build`，待总集成统一运行测试套件验证。

## 2. 机制设计：友军链接状态机与防无缝续盾

`Brain.cs` 为 `public sealed partial class EnemyEntity` 实现独立前缀（`Relay` / `_relay`）的状态机 `RelayPhase`：

1. **优先级顺序**：
   - `Dead`（`!Alive`）→ 立即清理 `Telegraph = 0f`、断开链接、复位阶段。
   - `Stunned` / 受控 → 立即清零预警与内部阶段；恢复到 `EnemyState.Idle` 时自动重同步 `_relayPhase = RelayPhase.Idle`。
   - 已承诺招式（`AmberPulse`、`OverloadBlackout`、`DefenseCharge`、`DefenseRecover`）→ 执行至结束（仅在外部友军快照报告无存活友军时于 `AmberPulse` 内立即断链取消预警）。
   - 新决策（`Idle`）→ 等待 `_cooldownTicks` 后检查玩家存活、射程（`420 px`）与视线（`relay:los`），再按友军链接状态与档位选择出招。
2. **两套运行路径（兼容当前 `GameWorld.cs` 与未来快照接线）**：
   - **已接线模式**（外部调用 `SetRelayAllySnapshot(bool hasLiveAlly, float allyDist)`）：
     - 有存活友军且距离 `<= 480 px`：严格执行 **纯琥珀线脉冲（72，不发射子弹）→ 过载熄灯（96，`Telegraph = 0f`）→ 冷却 → 自保射击（`Telegraph <= 0.68f`）→ 恢复 → 冷却** 错开循环。
     - 无存活友军或超出链接距离：立即断链（若正在 `AmberPulse` 立即清空 `Telegraph` 并回到 `Idle`），仅执行自保射击，绝不发出 `Telegraph > 0.75f` 支援信号。
   - **默认兼容模式**（当前 `GameWorld.cs` 尚未传入友军快照）：
     - 保持 `Map_forgeTests.CoverTop_BaitsRelayShot_AndAmberLinkShowsSupport` 与 `Map_castingTests.SafeObservation_And_RelayHammerReadability` 既有合同：首轮接触执行 `72` tick 琥珀线脉冲（第 `55..71` tick `Telegraph > 0.75f` 点亮支援线，第 `72` tick 先将 `Telegraph` 归零再释放 1 发自保弹并进入 `96` tick 过载熄灯）。
     - 第 2 轮起严格交替 **自保射击（`Telegraph <= 0.68f`）** 与 **纯琥珀线脉冲（`72` tick 无子弹 → `96` tick 过载熄灯）**。
3. **防无缝续盾数学验证（120 Hz）**：
   - `GameWorld.cs` 在 `Telegraph > 0.75f` 时将 `_supportTicks` 设为 `120` 并于同 tick 递减为 `119`。
   - 脉冲结束进入 `OverloadBlackout`（`96` tick，`Telegraph = 0f`）→ 剩余 `22` tick。
   - 随后进入强制 `Idle` 冷却（低档 `32` / 最高档 `24` tick）→ `_supportTicks` 归零。
   - 即使玩家全程暴露在视线中，下一轮脉冲仍需至少 `54` tick 才会再次越过 `0.75f`，保证**全档位均存在明显熄灯惩罚空窗**（最低档约 `65` tick 以上，叠加交替自保弹周期可达 `180+` tick）。

## 3. 逐招参数表（120 Hz 逻辑 tick，起点值）

| 招式 | 触发距离 | 预警 | 锁向时刻 | 有效帧 | 碰撞范围 | 恢复 | 冷却 | 可弹反性 | 可打断性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 琥珀线脉冲（`AmberPulse`） | 玩家 `<= 420 px` 且有 LOS；友军 `<= 480 px`（接线后） | `72` tick（`55..71` 越过 `0.75f`） | 第 `60` tick（结束前 `12` tick） | 支援峰值 `17` tick（`55..71`）；接线后不发射子弹；兼容首轮第 `72` tick 释放 1 发弹 | 支援逻辑由 `GameWorld.HasRelaySupport` 判定；兼容弹半径 `5 px`、枪口偏移 `14 px` | 强制过载熄灯 `96` tick（`Telegraph = 0f`） | `32 - 2 * tier`（`24..32` tick） | 脉冲本身不可弹反；释放子弹可弹反 | 可被击杀 / `BreakPoise` / 断链（无友军）立即打断并清零 `Telegraph` |
| 过载熄灯（`OverloadBlackout`） | 每轮 `AmberPulse` 结束后强制触发 | 无（`Telegraph = 0f`） | 不追踪 | `96` tick 强制熄灯不可续盾 | 无攻击判定 | 无额外恢复 | 衔接上述 `24..32` tick | 不适用 | 可被击杀；受控后保持安全复位 |
| 自保射击（`DefenseCharge` → `DefenseRecover`） | 玩家 `<= 420 px` 且有 LOS（无友军或脉冲后错开窗） | `max(36, 54 - 4 * tier)` tick（`Telegraph` 封顶 `0.68f`，绝不触发支援） | 结束前 `12` tick | 第 `chargeTicks` tick 生成 1 发弹（`Telegraph` 已先归零） | 子弹半径 `5 px`，速度 `320 + 18 * tier px/s`，枪口偏移 `14 px` | `max(28, 48 - 4 * tier)` tick | `32 - 2 * tier`（`24..32` tick） | 子弹可被斩击弹反 | 可被击杀 / `BreakPoise` 打断并清零 `Telegraph` |

## 4. 档位演进（`_tier = 0..4`）

- **低档（`tier = 0`）**：标准 `72` 脉冲 → `96` 熄灯 → `32` 冷却 → `54` 自保射击 → `48` 恢复 → `32` 冷却，节奏单一清晰。
- **中档（`tier = 1..2`）**：自保射击蓄力缩短至 `50 / 46` tick、恢复缩短至 `44 / 40` tick，仍严格保持支援与射击错开及 `96` tick 熄灯。
- **高档（`tier = 3..4`）**：自保射击缩短至 `42 / 38` tick；若玩家在脉冲熄灯后近身（`<= 210 px`）优先切自保弹压制逼退；全档位保留 `96` tick 强制过载熄灯空窗。

## 5. 测试覆盖与四条轨迹设计（待总集成运行 `dotnet test`）

测试文件：`ChronoEchoUnity/Assets/Tests/EditMode/Enemy_RelayTests.cs`

- `MaxHp_AndKind_Preserved`：`MaxHp = 5`、`Kind = Turret`、`Id = relay`。
- `AmberPulse72_And_OverloadBlackout96_PreventContinuousShield`：精确验证 `72` tick 脉冲（`17` tick 峰值）、`0` 发子弹、`96` tick 熄灯（全程 `Telegraph = 0f`）。
- `SupportPulse_And_BulletFiring_AreStrictlyStaggered`：验证接线模式与默认模式在 `Telegraph > 0.75f` 期间绝不同帧开火，且发弹帧 `Telegraph == 0f`。
- `KillRelayFirst_ClearsTelegraphAndLinkImmediately`：脉冲峰值击杀立即清零 `Telegraph` 与链接状态。
- `AllyGoneSnapshot_BreaksLinkImmediately_AndSwitchesToSelfDefense`：断链后立即清空 `Telegraph` 并切换自保射击，不留支援信号。
- `SameFrame_KillAndLinkBreak_IsSafeAndClean`：两种先后顺序及 `NaN`/负数距离均安全无异常。
- `StunRecovery_ResetsInternalRelayPhaseCleanly`：`BreakPoise` 恢复后内部阶段与状态机一致。
- `TierProgression_AdjustsDefenseTiming_AndKeepsMandatoryBlackout`：验证高档更快获取自保射击且保留 `72/96`。
- `CoTest_ForgeAndCastingRooms_HaveValidRelaySetup`：联测 `MapLibrary.Build("forge")` 与 `MapLibrary.Build("casting")`。
- `HashRelayInto_IsDeterministicAcrossIdenticalRuns`：360 tick 双实例逐帧哈希一致。
- `Trajectories_FourStandardCases_NoInfiniteLoopsOrInvalidState`（四条标准轨迹）：
  1. **静止（Stationary）**：连续 1200 tick 处于 LOS 内，验证循环交替产生脉冲与射击且连续支援帧 `<= 20`，无无缝续盾、无死循环。
  2. **持续后退（Continuous Retreat）**：玩家退至 `> 420 px` 射程外后确认 Relay 回到 `Idle` 且不再开火。
  3. **跳过头顶（Jump Overhead）**：玩家跨过 `dx == 0` 正上方，验证归一化守卫无 `NaN`/除零异常。
  4. **反复贴边（Repeated Edge Hugging）**：玩家在 `420 px` 边界反复横跳 720 tick，验证无逐帧抖动或无限蓄力。

> 注：以上用例当前**已编写完成，待协调器统一执行 `dotnet test ChronoEchoUnity/DotNetTests` 回填实际通过/失败结果**（含既有 `Map_forgeTests`、`Map_castingTests` 回归验证）。

## 6. 美术交接清单（仅盘点，未改动/未删除）

目录：`ChronoEchoUnity/Assets/Scripts/Core/Enemies/Relay/`

| 文件 | 大小 (Bytes) | 修改时间 | 备注 |
| --- | ---: | --- | --- |
| `Relay_01.jpg` | 2,516,619 | 2026/12/20 15:25:48 | 含对应 `.meta`，待美术切片 |
| `Relay_02.jpg` | 2,365,747 | 2026/12/20 15:31:14 | 含对应 `.meta`，待美术切片 |
| `Relay_03.jpg` | 2,410,342 | 2026/12/20 15:31:16 | 含对应 `.meta`，待美术切片 |
| `Relay_04.jpg` | 2,325,036 | 2026/12/20 15:31:16 | 含对应 `.meta`，待美术切片 |

- 现用参考图：`ChronoEchoUnity/Assets/Resources/Art/Sliced/V04/Relay_Warden_0_0.png`。
- 切片交付目标目录（待美术补齐）：`ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Relay/`（附帧表、锚点、有效帧与脚底对齐预览）。

## 7. 待总集成共享改动（最小补丁）

### 7.1 `EnemyEntity.cs` — `HashInto(Fnv1aHasher h)`

在 `EnemyEntity.HashInto(Fnv1aHasher h)`（约第 430 行）追加 1 行：

```csharp
if (Id == "relay") HashRelayInto(h);
```

### 7.2 `GameWorld.cs` — 友军快照传入与 `_supportTicks` 立即清零

在 `GameWorld.cs` 敌人更新循环（约第 556-560 行）调用 `enemy.Update(enemyCtx)` 前后：

```csharp
if (enemy.Id == "relay")
{
    bool hasLiveAlly = false;
    float bestDist = -1f;
    foreach (var other in Enemies)
    {
        if (!other.Alive || other.Id == "relay") continue;
        if (other.Id != "forge-guard" && !(Level.Id == "casting" && other.Id == "dojo-hammer")) continue;
        float ddx = other.X + other.W * 0.5f - (enemy.X + enemy.W * 0.5f);
        float ddy = other.Y + other.H * 0.5f - (enemy.Y + enemy.H * 0.5f);
        float d = (float)Math.Sqrt((double)ddx * ddx + (double)ddy * ddy);
        if (!hasLiveAlly || d < bestDist) { hasLiveAlly = true; bestDist = d; }
    }
    enemy.SetRelayAllySnapshot(hasLiveAlly, bestDist);
}
enemy.Update(enemyCtx);
if (enemy.Id == "relay")
{
    if (!enemy.Alive || !enemy.RelayAllyAlive || enemy.RelayAllyDistance > 480f)
        _supportTicks = 0;
    else if (enemy.Telegraph > .75f)
        _supportTicks = 120;
}
```

> 接入提示：当 `GameWorld.cs` 启用 `SetRelayAllySnapshot` 后，Relay 将从首轮起严格采用“纯琥珀脉冲（无子弹）→ 96 熄灯 → 自保射击”完全分离周期。接入前请同步核对 `Map_forgeTests.CoverTop_BaitsRelayShot_AndAmberLinkShowsSupport` 与 `Map_castingTests.SafeObservation_And_RelayHammerReadability` 中“首轮支援结束即刻有子弹飞行”的旧断言，确认是否更新为分相断言或保留兼容规则。

## 8. 风险与未决项

- `dotnet test` / 回归结果待协调器统一跑完确认。
- Unity `2022.3.62f3c1` 缺失，实机 `Playtest.cmd` 构建与画面验收待补。
- `GameWorld.cs` 友军快照接线与 `EnemyEntity.cs` 哈希接线待总集成合并。

---

## R2 复验

- **状态**：**`待集成`**（按 Codex R2 意见保留现行 `Brain.cs` 状态机，**未**为迎合旧 120-tick `GameWorld._supportTicks` 计时器重写行为）。
- **环境与约束**：
  - 本机未安装 Unity `2022.3.62f3c1`（`C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1` 不存在），无法打包 `Playtest.cmd` / 实机截图。
  - 当前环境 `git` 不可用，无法记录本轮 commit hash 或执行分支操作。
  - 按并行代理约定，本轮未运行 `dotnet test` / `dotnet build`，待总集成串行执行全量测试并回填 Unity EditMode 与 .NET 各自结果。
  - 本轮仅修改：`REPORT.md`（追加本节，保留 R1 原文）与 `Enemy_RelayTests.cs`（新增 4 条接线契约验证用例，保留全部既有断言）。**未修改** `Brain.cs`、`EnemyEntity.cs`、`GameWorld.cs`、`Contracts.cs` 或任何地图/公共测试文件。

### R2.1 `SetRelayAllySnapshot` 审计与接线前后预期差异

| 维度（600 tick 窗口，120 Hz） | 当前未接线 `GameWorld`（旧 `_supportTicks = 120`） | 接线后 `GameWorld`（按本节 R2 补丁） |
| --- | --- | --- |
| `forge` 过载熄灯期间 `forge-guard.Reinforced` | 2 轮 × `96` tick = **`192` tick** 仍强化（`Telegraph > 0.75f` 设 `_supportTicks = 120`，熄灯 96 tick 内从 `119` 递减到 `24 > 0`） | **`0` tick**（熄灯期间 `RelayBlackoutRemainingTicks > 0` 且 `RelayIsLinked == false`，立即清零 `_supportTicks`） |
| 开局移除守卫后 `RelayIsLinked` | 2 轮 × `72` tick = **`144` tick** 仍连接（`_relayHasAllySnapshot == false` 回退默认兼容模式） | **`0` tick**（`SetRelayAllySnapshot(false, 999f)` 立即断链并仅执行自保射击） |
| 同帧击杀 `relay` 或友军 | `HasRelaySupport` 仅检查 `Enemies.Exists(e => e.Id == "relay" && e.Alive)`；友军存活判断靠 `enemy.Alive`，但 `_supportTicks` 未同步清零 | **同帧立即清零** `RelayIsLinked`、`Telegraph` 与 `_supportTicks` |
| 首轮脉冲与发弹 | 兼容模式第 1 轮第 `72` tick 先清 `Telegraph = 0f` 再发射 1 发兼容弹，第 2 轮起完全分相 | 从第 1 轮起严格分相：纯 `AmberPulse`（`72` tick，`0` 发弹）→ `OverloadBlackout`（`96` tick）→ `DefenseCharge`（`Telegraph <= 0.68f`） |
| `casting` 房距离核对 | `relay(74,9)` 中心 `(2384,304)`，`dojo-hammer(70,11)` 中心 `(2256,369)`，初始距离约 `143.6 px <= 480 px` | 同左（若被击飞/移动超过 `480 px` 立即断链转自保） |
| `forge` 房距离核对 | `relay(24,8)` 中心 `(784,272)`，`forge-guard(18,15)` 中心 `(592,497)`，初始距离约 `295.8 px`（巡逻范围 `±64 px`：`258.9..340.8 px <= 480 px`） | 同左；另外 `Level.Chapter == true` 时 `GameWorld.cs:549-555` 会对 `Idle` 敌人在 `threats >= 2` 或 `|enemy.X - Player.X| >= 390` 时压制 `enemyCtx.PlayerAlive` |

#### 代码审计补充发现（供主集成核对，本轮未改 `Brain.cs`）

1. **`SetRelayAllySnapshot(true, allyDist)` 负值/`NaN` 当帧断链小缺口**：`Brain.cs:61-73` 将 `NaN`/`Infinity`/`< 0f` 归一化为 `_relayAllyDist = -1f`，但第 `70` 行仅判断 `!Alive || !_relayAllyAlive || _relayAllyDist > RelayLinkRange`（`-1f > 480f` 为 `false`），因此若调用方误传 `hasLiveAlly = true, allyDist = -1f`，当帧不会触发 `RelayBreakLink()`，需等下一 tick `UpdateRelay` 内 `RelayCanLinkAlly()`（第 `127` 行）才断链。主集成传入有效非负距离或 `hasLiveAlly = false` 时无影响。
2. **R1 第 7.2 节旧补丁遗漏过载清零**：R1 报告的 `GameWorld.cs` 补丁仅在 `!enemy.Alive || !enemy.RelayAllyAlive || enemy.RelayAllyDistance > 480f` 时清零 `_supportTicks`，**漏掉了 `OverloadBlackout` / `Stunned` / `!RelayIsLinked`**，若原样照抄会导致过载期间仍维持 `96` tick 强化（与 Codex 复现的 `192` tick 同源）。下方 R2.4 已给出修正后的完整补丁。
3. **`BreakPoise()` 恢复时序**：`EnemyEntity.Update` 在 `Stunned == true` 期间提前 `return`（第 `245-251` 行），`_stunTicks` 归零当帧将 `State = Idle`、`_cooldownTicks = 45`；`UpdateRelay` 在恢复后第 `1` 帧（即 stun 后第 `97` tick）触发 `Brain.cs:201-208` 将内部 `_relayPhase` 重同步为 `Idle`。若 `BreakPoise` 发生在 `OverloadBlackout`，`_relayLastWasPulse` 保留 `true`，因此冷却 `45` tick 后错开进入 `DefenseCharge`，不会无缝续盾。

### R2.2 主集成逐 tick 联测矩阵（`forge` & `casting`）

| 场景 | 房间 | 触发条件 | 逐 tick 预期：`RelayIsLinked` / 灯效 (`Telegraph`) | `Reinforced` (`HasRelaySupport`) | 轻击实际受击 (`ResolveSlashesAndParries`) |
| --- | --- | --- | --- | --- | --- |
| 先拆灯 | `forge` / `casting` | `AmberPulse` 峰值（`Telegraph > 0.75f`）击杀 `relay` | 当帧 `Alive=false`、`Telegraph=0f`、`RelayIsLinked=false`；后续全帧 `false` / `0f` | 当帧立即 `false`（`_supportTicks=0`） | 轻击可正常击退/打断 `forge-guard`（`dojo-hammer` 因 `Hammer` 不吃 `ApplyImpact` 但无额外强化） |
| 先杀友军 | `forge` / `casting` | `AmberPulse` 峰值击杀 `forge-guard` / `dojo-hammer` | 快照传 `(false, 999f)` 当帧 `RelayIsLinked=false`、`Telegraph=0f`、`RelayPhase=Idle`；后续无同伴连接帧数 = **`0`** | 当帧立即 `false`（`_supportTicks=0`） | 无友军后 `relay` 仅发 `DefenseCharge`（`Telegraph <= 0.68f`），可弹反 |
| 同帧击破 | `forge` / `casting` | 同一 tick 内同时击杀 `relay` 与友军（两种顺序） | 两种顺序均 `Alive=false`、`Telegraph=0f`、`RelayIsLinked=false`、无异常/`NaN` | 当帧及后续全帧 `false` | 双杀后 `_supportTicks=0`，房间可正常 `GoalReady` |
| 超距 | `forge` / `casting` | 活体友军距离 `> 480 px`（如 `480.1 px` / `600 px`） | 当帧立即 `RelayIsLinked=false`、`Telegraph=0f`；后续全帧保持 `false` 并切 `DefenseCharge` | 当帧及后续全帧 `false`（`_supportTicks=0`） | 轻击正常生效，无霸体残留 |
| 过载熄灯 | `forge` / `casting` | `AmberPulse` 第 `72` tick 结束进入 `OverloadBlackout` | 连续 `96` tick `RelayBlackoutRemainingTicks > 0`、`RelayIsLinked=false`、`Telegraph=0f` | 连续 `96` tick **全部 `false`**（过载期间强化帧数 = **`0`**） | 熄灯窗内轻击可正常造成硬直/击退 |
| 破韧 | `forge` / `casting` | `AmberPulse` 或 `OverloadBlackout` 中调用 `BreakPoise()` | 立即 `Stunned=true`、`RelayIsLinked=false`、`Telegraph=0f`、`RelayBlackoutRemainingTicks=0` | 破韧当帧及整个 `96` tick 眩晕期全为 `false` | 眩晕期轻击正常结算 |
| 恢复 | `forge` / `casting` | `BreakPoise()` 结束后第 `97` tick 起（`_cooldownTicks=45`） | `RelayCurrentPhase=Idle`、`RelayIsLinked=false`、`Telegraph=0f`；从熄灯恢复时冷却后先走 `DefenseCharge` | 冷却与 `DefenseCharge` 全程 `false`，仅在下一轮 `AmberPulse` 峰值（第 `55..71` tick）重新转 `true` | 峰值前轻击正常生效 |
| 无同伴自保 | `forge` / `casting` | 开局移除友军，玩家暴露在 `<= 420 px` 且有 LOS | 全程 `RelayIsLinked=false`（`0` 连接帧），`Telegraph <= 0.68f`（绝不越过 `0.75f`） | 全程 `false` | 自保弹可被斩击弹反 |

### R2.3 新增失败项归因：`Map_forgeTests.DeliberateFailure_AndRecovery_Clears`

- **分类**：**`待共享接入`（兼 `旧输入过期`）**。
- **原因核对**（基于 `Map_forgeTests.cs:877-936`、`EnemyEntity.cs:71-72`、`BuiltinLevels.cs:58-67` 与 `Brain.cs` 源码对照；实际运行日志待总集成统一跑 `dotnet test` 补录）：
  1. `forge` 房间 `ChapterRun.Zone("forge") == 2`（`SideRooms = { "aqueduct", "sync", "forge", "rift" }`），故 `relay` 的 `_tier = 2`。
  2. 旧 `Turret`（`f66ce21` 基线）周期为 `TurretChargeTicks = 78 - 4*2 = 70`、`TurretRecoverTicks = 108 - 8*2 = 92`（每 `162` tick 必射 1 发，第 2 发在 `70 + 92 + 70 = 232` tick）。
  3. 新 `Relay`（`_tier = 2`）首轮兼容脉冲 `72` tick（首发射击 `+2` tick），随后强制过载熄灯 `96` tick、冷却 `28` tick、自保蓄力 `46` tick（第 2 发在 `72 + 96 + 28 + 46 = 242` tick，`+10` tick 偏移），恢复 `40` tick + 冷却 `28` tick 后转为无子弹纯脉冲 `72` tick。
  4. `DeliberateFailure_AndRecovery_Clears` 在 `LeapOverCover(r, 1)` 后原地站立不动，依赖旧节奏下 `forge-guard` 与 `relay` 子弹（`GameWorld.cs:1726`，1 伤 + 按 `b.Vx` 击退）恰好在 `3` 次受击（`2` 次 `PlayerHit` + `1` 次 `PlayerDie`）后死在 `CenterX ∈ [13.5, 16.2]` 的走廊区间并完成恢复击杀。单换 `Relay` 后弹道到达时刻与击退叠合偏移；且接入 `SetRelayAllySnapshot` 后首轮不再发弹，第 1 发自保弹将再后移至 `242` tick。因此需待主集成完成共享接线后再统一裁定是否更新该用例的死亡时间/走廊断言及候选路线（暂不提交 `route_forge_Relay_R2.txt`，待接线并确认支援/射击分离规则后补交）。
- **既有断言核对提示**：接入 `SetRelayAllySnapshot` 后，`Map_forgeTests.CoverTop_BaitsRelayShot_AndAmberLinkShowsSupport`（第 `600` 行 `Assert.AreEqual(1, v.Bullets.Count)`）与 `Map_castingTests.SafeObservation_And_RelayHammerReadability`（第 `433` 行首轮 `recover` 断言）也需主集成一并复核是否转为分相断言。

### R2.4 主集成完整最小补丁（已修正过载清零与哈希接线）

#### `EnemyEntity.cs` — `HashInto(Fnv1aHasher h)`（第 `428-451` 行）

```csharp
if (Id == "relay") HashRelayInto(h);
```

#### `GameWorld.cs` — `enemy.Update(enemyCtx)` 前后（第 `556-561` 行）

```csharp
if (enemy.Id == "relay")
{
    bool hasLiveAlly = false;
    float bestDist = -1f;
    foreach (var other in Enemies)
    {
        if (!other.Alive || other.Id == "relay") continue;
        if (other.Id != "forge-guard" && !(Level.Id == "casting" && other.Id == "dojo-hammer")) continue;
        float ddx = other.X + other.W * 0.5f - (enemy.X + enemy.W * 0.5f);
        float ddy = other.Y + other.H * 0.5f - (enemy.Y + enemy.H * 0.5f);
        float d = (float)Math.Sqrt((double)ddx * ddx + (double)ddy * ddy);
        if (!hasLiveAlly || d < bestDist) { hasLiveAlly = true; bestDist = d; }
    }
    enemy.SetRelayAllySnapshot(hasLiveAlly, bestDist);
}
enemy.Update(enemyCtx);
if (enemy.Id == "relay")
{
    if (!enemy.Alive || enemy.Stunned || !enemy.RelayIsLinked ||
        enemy.RelayBlackoutRemainingTicks > 0 || !enemy.RelayAllyAlive ||
        enemy.RelayAllyDistance < 0f || enemy.RelayAllyDistance > 480f)
    {
        _supportTicks = 0;
    }
    else if (enemy.Telegraph > .75f)
    {
        _supportTicks = 120;
    }
}
```

> 同帧击破补充：在 `ResolveSlashesAndParries`（约第 `1543` 行 `res.Killed` 分支）若被击杀的是 `"relay"` 或 `"forge-guard"` / (`Level.Id == "casting"` 且 `"dojo-hammer"`)，也应同步将 `_supportTicks = 0`（对友军则仅在场上再无其他可链接活体友军时清零）。

### R2.5 本轮新增契约验证用例（`Enemy_RelayTests.cs`）

待总集成统一运行 `dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_RelayTests"` 及关联/全量回归验证：

1. `WiredSnapshot_OverloadBlackout_HasZeroReinforcedAndLinkedTicks`：600 tick 内精确验证 2 轮 `96`-tick 过载熄灯（共 `192` tick）期间 `RelayIsLinked == false`、`Telegraph == 0f`、模拟接线后 `reinforced` 帧数为 **`0`**，且 `AmberPulse` 峰值仍正常强化。
2. `WiredSnapshot_NoLiveAlly_Distance999_HasZeroLinkedTicks`：`SetRelayAllySnapshot(false, 999f)` 下 600 tick 连接帧数为 **`0`**、越过 `0.75f` 帧数为 **`0`**、自保弹正常发射（`>= 2` 发）；并在 `AmberPulse` 峰值调用时立即断链与清零 `Telegraph`。
3. `WiredSnapshot_OutOfRangeLiveAlly_UnlinksAndSwitchesToSelfDefense`：精确验证 `480f` 边界保持可连接、`480.1f` 立即断链清零、`600f` 持续 360 tick 保持 `0` 连接帧并切换自保射击。
4. `WiredSnapshot_PoiseBreak_ClearsLinkAndBlackoutExitsCleanlyOnRecovery`：分别覆盖 `AmberPulse` 峰值与 `OverloadBlackout` 中断触发 `BreakPoise()`，验证眩晕期全帧断链清零、恢复后第 `97` tick 干净重同步至 `Idle`，且从熄灯恢复后先错开进入 `DefenseCharge` 而非立即再发 `AmberPulse`。

### R2.6 待验证与证据说明

- `dotnet test` 结果：待总集成统一运行后回填（本机无 Unity `2022.3.62f3c1`、`git` 不可用，Unity EditMode、`Playtest.cmd` 与三段实机截图均标 **`待验证`**）。
- 候选路线 `route_<房间ID>_Relay_R2.txt`：待主集成完成 `SetRelayAllySnapshot` 接线并确认支援与射击分离规则后生成提交，本轮不提前提交过期输入。
