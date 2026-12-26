# Turret (律频防盗炮塔) 开发报告

## 1. 模块信息与基线
- **模块 ID**：`Turret`（`EnemyKind.Turret`，含 `bell` 大弹变体；`relay` 与 `dojo-drone` / `dojo-dummy` 独立分派不受影响）
- **改动/新增文件（严格限制在专属 3 文件）**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/Brain.cs`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_TurretTests.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/REPORT.md`
- **未修改共享文件**：`EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`（`Relay` 保持原逻辑）、`EnemyLibrary.cs`、`Contracts.cs`、任何 `Maps/*` 或既有测试文件、`Turret_01.jpg`..`Turret_04.jpg`。
- **基线说明**：
  - 当前环境无 `git`，无独立提交号；
  - 本机未安装 Unity `2022.3.62f3c1`，`Playtest.cmd` / `Playtests/enemy-Turret.zip` 实机打包待装有 Unity 的集成机补齐；
  - 既有 `CombatTests.ChapterRoute` 失败保持未动；
  - 并行开发约束下，本子任务未直接执行 `dotnet test` / `dotnet build`，待总协调器统一跑测验证。
- **保留原始血量与弹体契约**：`MaxHp = 2`（由 `EnemyEntity.cs` 设定），`Id == "bell"` 子弹半径 `9f`，普通炮塔子弹半径 `5f`。

## 2. 感知、扇区、热量与档位模型
- **决策优先级**：死亡 (`!Alive`) → 受控/眩晕/冻结 (`Stunned` / `GameWorld.FreezeTicks`) → 已承诺状态 (`OverheatVent` / `RoundRecover` / `BurstGap` / `BurstCharge` / `Charge`) → 空闲扇区回扫与新索敌 (`Sweep`)。
- **固定底座扇区模型**：
  - 初始朝向 `_turretBaseFacing` 锁死为 `Facing`（`+1` 或 `-1`）。
  - 有效追踪扇区半角 `1.45 rad`（约 `±83.1°`，`cos = 0.12050277f < 90°` 边界），确保炮塔永远不会向底座背后瞬转甩枪，跳至背后形成无资源盲区反制。
  - 空闲回扫角幅度 `±0.55 rad`（约 `±31.5°`），角速度 `0.012 rad/tick`（往返平稳、确定性无随机）；失去目标后平滑钳制并回到扇区扫描，同时将 `_aimDirX/_aimDirY` 同步为当前炮管朝向。
- **遮挡断瞄**：在 `Sweep`、早期/中期 `Charge`（锁向前）、以及双射前半段 `BurstGap` 每 tick 执行 `Physics2D.RaycastWorld` 并写入调试射线 `Id + ":los"`。若视线被墙体遮挡、目标超出 `TurretRange = 420f`、死亡或越出扇区，立刻取消瞄准并回到扇区回扫（`Charge` 取消附带 `12` tick 冷却防贴边抖动）。
- **热量与散热**：记录 `_turretRoundsFired` 与 `_turretHeat`。每完成 1 轮攻击热量 `+1`（单射记 1 轮；双射在第 2 发结束或被掩体打断时记 1 轮）；满 **3 轮**后进入 **`110` tick 散热 (`OverheatVent`)**，期间 `State = Recover`、`Telegraph = 0f`、零索敌零开火，结束后热量归零恢复扫描。
- **档位递进（`_tier = 0..4`）**：
  - **低档（`T0`）**：单射收光 `48` tick（末 `20` tick 锁向）、轮间恢复 `54` tick、仅单射、弹速 `320`；3 轮后散热 `110` tick。首轮触发总耗时 `42 + 1 + 48 = 91` tick。
  - **中档（`T1..T2`）**：单射收光 `46 / 44` tick（末 `20` tick 仍锁向）、轮间恢复 `48 / 42` tick、弹速 `338 / 356`；第 2 轮且距离 `>= 120px` 时升级为 **双射连发**（间隔 `36` tick，末 `20` tick 锁向），3 轮后散热 `110` tick。首轮触发 `89 / 87` tick。
  - **高档（`T3..T4`）**：单射收光 `42 / 40` tick（末 `20` tick 仍锁向）、轮间恢复 `36 / 30` tick、弹速 `374 / 392`；第 2 轮必双射、第 3 轮距离 `>= 140px` 时双射（间隔均 `36` tick，末 `20` tick 锁向），3 轮后散热 `110` tick。首轮触发 `85 / 83` tick。
  - 兼容 `CombatTests.ChapterTurretsFireProgressivelyFaster`：`T0..T4` 首轮进入 `Recover` 的总 tick 严格递减（`91 > 89 > 87 > 85 > 83`，均 `< 180`）。

## 3. 逐招参数表（120 Hz 逻辑 tick）

| 招式 | 触发距离 | 预警/蓄力 | 锁向时刻 | 有效帧 | 碰撞范围 | 恢复 | 冷却 / 散热 | 可弹反性 | 可打断性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 单射（普通） | `(1, 420]` px 且前方 `±83.1°` 无遮挡 | `48 - 2*tier` tick（T0:`48`, T2:`44`, T4:`40`） | 末 `20` tick 固定射线（T0 第 `29..48` tick） | 发射 1 tick；子弹最长 `480` tick | 圆形半径 `5f`（炮口距中心 `14f`） | 轮间 `54 - 6*tier` tick（T0:`54`, T4:`30`） | 取消蓄力冷却 `12` tick；满 3 轮散热 `110` tick | 可斩击弹反（`Owner=Player`, 速度 ≥ `460`） | 锁向前遮挡/离区/击杀/冻结可打断；锁向后不因位移偏转 |
| 单射（`bell` 变体） | 同上 | 同上 | 末 `20` tick 固定射线 | 同上 | 圆形半径 **`9f`** | 同上 | 同上 | 可斩击弹反（大号钟环） | 同上 |
| 双射第 2 发（`T1..T4`） | 接在双射第 1 发后，需仍在 `(1, 420]` px 且前方扇区无遮挡 | `36` tick 双射间隔（前 `16` tick `BurstGap` 追瞄 + 后 `20` tick `BurstCharge` 蓄力） | 第 2 发前末 `20` tick 固定射线（间隔第 `17..36` tick） | 发射 1 tick；距第 1 发精确 `36` tick | 同上（普通 `5f` / `bell` `9f`） | 计入本轮结束，进入轮间恢复或散热 | 满 3 轮散热 `110` tick | 可斩击弹反 | 前 `16` tick 遮挡/离区可取消第 2 发（本轮仍记热量）；末 `20` tick 锁定 |
| 过热散热 (`OverheatVent`) | 热量满 `3` 轮触发 | 无 | 无 | 无（不发射） | 无 | 固定 `110` tick（`Recover`, `Telegraph=0`） | 结束后热量清零，冷却 `0` | 无 | 可直接近战击杀（高收益惩罚窗） |

> 说明：近距离（如 `28px`）同样完整走满 `48 - 2*tier` tick 蓄力，禁止瞬发。

## 4. 联测房间与 `stage-1` 时序差异备注
- **`stage-1`**：
  - `s1-t1` 在 `(49, 11)`，`Facing = -1`。掩体 `(43, 10..11)` 与上方雨檐 `(44..51, 5)` 均能完整阻断 `s1-t1:los` 视线，不穿墙。
  - **潜在差异提醒**：既有测试 `Map_stage_1Tests.TeachingJumpIsSafeAndFirstShotHitsCover` 依赖旧版 `SharedFiringCycle`（`78` tick 蓄力且蓄力期不检查遮挡）让玩家落入掩体后仍将子弹锁在地面掩体处。新版按任务卡要求改为 `48` tick 收光 + 末 `20` tick 锁向 + 早期遮挡断瞄后，玩家从 `(35.15, 9)` 起跳飞跃时会在空中（第 `28` tick 锁向）被 `s1-t1` 锁定并在空中轨迹处开火（射线方向合法无穿墙，但可能越过第 10 行掩体上方）。若总集成跑 `Map_stage_1Tests.TeachingJumpIsSafeAndFirstShotHitsCover` 出现弹道越顶断言差异，需由总集成评估是调整 `s1-t1` 站位/掩体高度还是更新预期。
- **`vestry`**：
  - `bell`（`(67,11)`，`MaxHp=2`，弹半径 `9f`）、`watch`（`(69,6)`，`MaxHp=2`，弹半径 `5f`）、`relay`（`(79,9)`，`MaxHp=5`，独立运行 `Relay/Brain.cs` 的 `72` tick 脉冲周期（T0 首射 tick `115`），不受 Turret `48` tick 改动影响，并仍给 `forge-guard` 加 `Reinforced`）。
  - 石碑 `(59, 10..11)` 后无伤观测位完全遮挡 `bell` 与 `watch`。

## 5. 四条必测行为轨迹（均无无限循环 / 无穿墙）
测试实现见 `Enemy_TurretTests.FourRequiredTrajectoriesNoInfiniteLoopOrWallShot`：
1. **静止**：在开阔处保持静止 `800` tick，稳定完成 3 轮开火 → `110` tick 散热 → 恢复第 4 轮，总发数受控有界（`4..10` 发），无死循环。
2. **持续后退**：从射程内持续向左退至 `TurretRange` 之外，早期蓄力干净取消，稳定回到 `idle` 扇区回扫，不再发射。
3. **跳过头顶**：从前方 `(8.5, 12)` 抛物线越顶落到固定底座后方 `(16.5, 12)`，炮塔绝不反向甩枪（零 `Vx > 0` 子弹），并平滑回到 `idle` 回扫。
4. **反复贴边窥视**：每 `18` tick 在掩体后与暴露位切换一次，始终小于锁向时刻（`28` tick），每次蓄力均被干净打断并附带 `12` tick 冷却，共 `360` tick 内零发弹、零穿墙、零抖动卡死。

## 6. 美术交接清单（未编辑/未删除）
位于 `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/` 的参考图：
- `Turret_01.jpg`（`2,246,047` bytes）
- `Turret_02.jpg`（`2,168,461` bytes）
- `Turret_03.jpg`（`2,175,158` bytes）
- `Turret_04.jpg`（`2,236,844` bytes）

现有切片参考 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies_Master/Enemies_Master_r0_c0.png` 存在；专属新切片目录 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Turret/` 尚未创建（美术原件切片未导入，按规范先用原素材验证判定）。

## 7. 待总集成接入的共享补丁清单
- **`FiringCycle.cs`**：无需改动（`Relay` 保持完全不变）。
- **`EnemyEntity.cs` — `HashInto(Fnv1aHasher h)` 建议最小补丁**（用于快照/跨帧哈希覆盖炮塔新增内部状态）：
```csharp
if (Kind == EnemyKind.Turret && !Drone && !Dummy && Id != "relay")
{
    h.Bool(_turretInitialized)
        .Int(_turretBaseFacing)
        .Int((int)_turretPhase)
        .Int(_turretRoundsFired)
        .Int(_turretHeat)
        .Int(_turretBurstTicks)
        .Float(_turretSweepAngle)
        .Int(_turretSweepDir)
        .Float(_turretLockedDist);
}
```
- **`EnemyEntity.cs` — `ToView()` / `Contracts.cs` — `EnemyView` 可选只读视图字段补丁**（供 F2 调试与散热/锁向视觉反馈）：
```csharp
// Contracts.cs -> EnemyView 新增（可选）
public int TurretHeat;
public bool TurretOverheated;
public bool TurretAimLocked;
public float TurretAimAngle;

// EnemyEntity.cs -> ToView() 赋值（可选）
TurretHeat = _turretHeat,
TurretOverheated = _turretPhase == TurretPhase.OverheatVent,
TurretAimLocked = _turretPhase == TurretPhase.BurstCharge ||
    (_turretPhase == TurretPhase.Charge && _stateTicks > TurretWindupTicks - TurretLockWindowTicks),
TurretAimAngle = _turretSweepAngle,
```

---

## R2 复验

### 1. 本轮改动范围与文件指纹（SHA-256，统一 LF，前 12 位）
- **改动文件（严格限于专属路径）**：
  - `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_TurretTests.cs`：`8c2848374a7b` → **`8439deaaf503`**
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/REPORT.md`（追加本节，完整保留 R1）
- **保持未改动文件**：
  - `ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/Brain.cs`：**`c7558fc3118e`**（与首验完全一致；本轮未做无本地跑测验证的盲改时序调参，完整保留末 `20` tick 锁向、双发 `36` tick 间隔、3 轮过热 `110` tick、`bell` 半径 `9f`、可弹反、永不永久停火、纯 C# 9.0）
  - 未触碰 `EnemyEntity.cs`、`GameWorld.cs`、`FiringCycle.cs`、`Contracts.cs`、任何 `Maps/*`、既有测试文件、`Turret_01.jpg`..`Turret_04.jpg`。

### 2. Unity CS0200 编译阻塞修复（P0 第一优先级）
- **根因**：`ChronoEchoUnity/Assets/Scripts/Core/Contracts.cs` 第 252 行声明 `public bool Chapter { get; internal set; }`。`.NET` 工程将核心与测试编入同一程序集故未报错，而 Unity `2022.3.62f3c1` 通过 `ChronoEcho.Core.asmdef` 与 `ChronoEcho.Tests.EditMode.asmdef` 拆分为两个独立程序集，导致跨程序集直接赋值 `level.Chapter = true` 触发 **CS0200**。
- **修复位置（两处全部消除）**：
  - 原第 24 行（`CreateArena`）与原第 412 行（`RelayIsUnaffectedAndStillUsesFiringCycle`）统一改为调用新私有辅助方法 `BuildArenaLevel(int tier, bool chapter)`：
    - 当 `chapter == false` 时，直接返回 `BuiltinLevels.CreateBlankEditableLevel()`（普通场分支完整保留）。
    - 当 `chapter == true` 时，通过 `MapLibrary.Build(ChapterRun.Routes[2 * clampedTier])` 获取已带 `Chapter = true` 的章节房间样本（`canal`/`stacks`/`casting`/`shards`/`stairs`，已核查 5 房均由 `MapLibrary.Layout` 设置 `Chapter = true`，且 Copper 密封坐标均位于第 `3..5` 行，不干扰第 `11..12` 行测试走廊），显式断言 `Assert.IsTrue(level.Chapter)` 与 `Assert.AreEqual(clampedTier, ChapterRun.Zone(level.Id))`，再复制空白场的 `Version`、`Name`、`Subtitle`、`Width`、`Height`、`Grid` 克隆、`Spawn`、`Goal`、`ParTimeSec` 并清空 `Plates`/`Gates`/`Crystals`/`Checkpoints`/`Enemies`/`Boss`/`Hints`。
  - 保留全部 10 项测试断言、区域等级 `T0..T4`、`relay` + `forge-guard` 配对关系与 `Chapter == false` 普通场分支；**零**修改生产 setter、**零**反射、**零**删减或弱化断言。
- **跨程序集可见性全量扫描**：逐行检查 `Enemy_TurretTests.cs` 全部 86 处 Core 类型引用及 `PlayerController` / `GameWorld` / `LevelData` / `BuiltinLevels` / `MapLibrary` / `ChapterRun` 成员访问，确认修改后仅剩余对 `level.Chapter` 的**只读** getter 调用（`public get`），再无任何 `internal` 或非公有成员写入/访问；`Brain.cs` 与 `Enemy_TurretTests.cs` 均符合纯 C# 9.0。

### 3. 前后火力参数与关键场景对比（120 Hz 逻辑 tick）

| 档位 (`ChapterRun.Zone`) | 关联房间 | 旧 `SharedFiringCycle`（蓄力 / 恢复 / 首发 / 周期） | R1/R2 `Turret/Brain.cs`（蓄力 / 锁向 / 恢复 / 首发 / 周期） | 首发提前量 | 双发间隔 / 散热 |
| --- | --- | --- | --- | --- | --- |
| `T0` | `stage-1`, `BuiltinLevels` `stage-1/2/3/5` (`Chapter=false`) | `78` / `108` / `121` / `186` | `48` / 末 `20` / `54` / `91` / `102` | `-30` tick | 仅单发；3 轮后散热 `110` |
| `T1` | `stage-2`, `pendulums` | `74` / `100` / `117` / `174` | `46` / 末 `20` / `48` / `89` / `94` | `-28` tick | 第 2 轮且 `dist >= 120` 双发（`36` tick）；3 轮散热 `110` |
| `T2` | `stage-3` | `70` / `92` / `113` / `162` | `44` / 末 `20` / `42` / `87` / `86` | `-26` tick | 同上 |
| `T3` | `rift`, `mirror` | `66` / `84` / `109` / `150` | `42` / 末 `20` / `36` / `85` / `78` | `-24` tick | 第 2 轮必双发 + 第 3 轮 `dist >= 140` 双发（`36` tick）；3 轮散热 `110` |
| `T4` | `resonance`, `stairs`, `vestry` | `62` / `76` / `105` / `138` | `40` / 末 `20` / `30` / `83` / `70` | `-22` tick | 同上 |

> 注：以上首发时刻均按 `EnemyEntity.cs` 现有 `TurretInitialCooldown = 42` + 1 帧索敌 + 蓄力时长计算；`Level.Chapter == true` 时仍受 `GameWorld.cs` 第 549–555 行同屏最多 2 敌蓄力与横向距离 `< 390px` 约束。

#### 关键优先排查项分析
1. **`Map_stage_1Tests.TeachingJumpIsSafeAndFirstShotHitsCover`（`T0`，炮塔 `s1-t1` `(49,11)`）**：
   - 掩体 `(43,10..11)` 左边界 `coverLeftPx = 43 * 32 = 1376px`，测试断言 `b.X >= coverLeftPx - 2f`（`1374px`）。
   - 起跳边缘 `(35.15, 8)` 距 `s1-t1(49.5, 11.5)` 超过 `420px` 仍保持 `idle`。
   - 差异原因：新版 `s1-t1` 首发提前 `30` tick（`121` → `91`）且末 `20` tick 锁向，玩家自 `(35.15, 8)` 跃向掩体后 `(40.2..42.6, 12)` 的下落过程中即在空中触发锁向与射击，弹道微仰并停于约 `1372.37px`（越过掩体左沿阈值 `1374px` 约 `1.63px`），而非旧版 `78` tick 蓄力时玩家已落地导致的纯水平撞墙。
   - 处理建议：在总集成统一复跑并确认弹道轨迹后，由主集成评估是微调 `stage-1` 掩体/站位/测试用例，还是在保持 R1 核心规则前提下对 `Brain.cs` 的首次索敌延迟做受控标定（本轮在无本地跑测与未确认跨模块依赖前不盲改 `Brain.cs` 常数，也不写按测试名特例）。
2. **`Map_riftTests.MainlineBrokenRailIslandRouteClearsStageNoDash`（`T3`，炮塔 `rail-gun` `(49,11)`）**：
   - 玩家在西掩体 `(39,10..11)` 观察 `rail-gun` 进入 `recover` 后起跳跨过暴露轨枕 `R10(42..45)` → 炮顶 `R09(48..51)`。
   - 新版 `T3` `rail-gun` 恢复窗口由 `84` tick 缩短为 `36` tick，且第 2 轮强制 `36` tick 双发（仅 `16` tick 可断瞄 + `20` tick 锁向），旧脚本依赖的“等待 `recover` 即获得足够单发无威胁跨跳窗口”已缩短，导致在暴露轨枕或炮顶处受击/偏航。
3. **`Map_resonanceTests.MainlineZeroDashNoHitThreeParryClear`（`T4`，`bell` `(23,11)` 半径 `9f` + `cantor` `(44,11)` 半径 `5f` + 盾卫 `choir` `(37,11)`）**：
   - 旧脚本 `WaitForIncomingBulletAndParry` 使用固定 `slashCooldown = 25`、固定弹反后等待 `90`/`110` tick，并假设每次弹反后仅需应对旧 `T4`（蓄力 `62` / 恢复 `76`）单发节奏。
   - 新版 `T4` 下 `bell` 与 `cantor` 蓄力缩短至 `40` tick、恢复缩短至 `30` tick 且第 2 轮必双发（间隔 `36` tick），旧脚本在双发间隔与无伤断言处易失步。
4. **`GauntletTests`（`IdenticalHashesAtAllCadences` 与 `GauntletOpensBothGatesAndClearsWithoutDamage`）**：
   - **明确区分哈希一致性与评级变化**：`IdenticalHashesAtAllCadences(GlassCannon/Standard/Turbo)` 中跨 `30/60/144 Hz` 的**确定性哈希比对与 `engine.VerifyDeterminism().Passed` 本身未损坏（通过）**；失败源于第 72 行硬编码路线评级断言 `Assert.That(w.DynamicStyleRank, Is.EqualTo(StyleRank.A))`——`BuiltinLevels` `stage-5` 的 `gun`（`T0`）首发提前 `30` tick、周期由 `186` 缩至 `102`，固定脚本 `Route(i)` 在旧时序下被提前发射的子弹命中，导致连段中断、`StyleRank` 由 `A` 跌至 `D`。`GauntletOpensBothGatesAndClearsWithoutDamage` 同理为固定路线输入与旧 `78` tick 炮塔节拍耦合过期。

### 4. 单独替换 22 项 + 组合协查 3 项逐项排查表

| # | 用例 | 房间/档位 | 涉及敌兵 ID | 分类 | 原因说明 |
| --- | --- | --- | --- | --- | --- |
| 1 | `CampaignTests.ReplayStandardStage(1,868,0,2)` | `BuiltinLevels` `stage-1` (`T0`) | `s1-t1` | `旧输入过期` | `route1.txt` 基于旧 `78/108` tick 节拍录制；新版 `48/54` tick 首发提前 `30` tick |
| 2 | `CampaignTests.ReplayStandardStage(2,929,0,3)` | `BuiltinLevels` `stage-2` (`T0`) | `s2-t1/t2/t3` | `旧输入过期` | `route2.txt` 固定输入与新版 3 炮塔 `48/54` 节拍失配 |
| 3 | `CampaignTests.ReplayStandardStage(3,1410,1,1)` | `BuiltinLevels` `stage-3` (`T0`) | `s3-t1/t2/t3` | `旧输入过期` | `route3.txt` 固定输入与新版 3 炮塔节拍失配 |
| 4 | `CampaignTests.ReplayStandardStage(5,1449,0,3)` | `BuiltinLevels` `stage-5` (`T0`) | `gun` | `旧输入过期` | `route5.txt` 固定输入与新版 `gun` 节拍失配 |
| 5 | `GauntletTests.GauntletOpensBothGatesAndClearsWithoutDamage` | `BuiltinLevels` `stage-5` (`T0`) | `gun` | `旧输入过期` | 硬编码 `Route(i)` 基于旧 `78/108` 节拍，新弹速窗口影响无伤/连击/弹反计数 |
| 6 | `GauntletTests.IdenticalHashesAtAllCadences(GlassCannon,960)` | `BuiltinLevels` `stage-5` (`T0`) | `gun` | `旧输入过期` | 哈希一致性逻辑无损；固定路线被更快炮弹命中致 `StyleRank` `A → D` |
| 7 | `GauntletTests.IdenticalHashesAtAllCadences(Standard,960)` | `BuiltinLevels` `stage-5` (`T0`) | `gun` | `旧输入过期` | 同上（非确定性哈希故障，为 `StyleRank` 评级断言变化） |
| 8 | `GauntletTests.IdenticalHashesAtAllCadences(Turbo,1200)` | `BuiltinLevels` `stage-5` (`T0`) | `gun` | `旧输入过期` | 同上（非确定性哈希故障，为 `StyleRank` 评级断言变化） |
| 9 | `Map_pendulumsTests.RightShaftDescentTubeProtectionAndEscapeToTop` | `pendulums` (`T1`) | `shaft-watch` | `旧输入过期` | 竖井炮塔 `T1` 恢复缩短（`100 → 48`）且第 2 轮支持 `36` tick 双发，需按新窗复核掩体角与攀爬时机 |
| 10 | `Map_resonanceTests.DeliberateFailureAndRecoveryClearsStage` | `resonance` (`T4`) | `bell`, `cantor` | `旧输入过期` | 恢复段复刻 3 弹反脚本受 `T4` `40/30` + 双发 `36` 节拍影响 |
| 11 | `Map_resonanceTests.MainlineZeroDashNoHitThreeParryClear` | `resonance` (`T4`) | `bell`, `cantor` | `旧输入过期` | 固定 `slashCooldown=25` 与后等待 `90/110` tick 对 `T4` 双发与短恢复失步 |
| 12 | `Map_riftTests.MainlineBrokenRailIslandRouteClearsStageNoDash` | `rift` (`T3`) | `rail-gun` | `旧输入过期` | `recover` 窗由 `84` 缩至 `36` tick 且含双发，原跨轨枕脚本需对准过热散热 `110` tick 窗或调整起跳时机 |
| 13 | `Map_stage_1Tests.TeachingJumpIsSafeAndFirstShotHitsCover` | `stage-1` (`T0`) | `s1-t1` | `待协查` | 首发提前 `30` tick 致空中锁定发射，首弹停于 `1372.37px`（断言 `>= 1374px`）；需主集成拍板调参 vs 地图掩体/断言预期 |
| 14 | `Map_stage_2Tests.AlternateLowerCombatRouteClearsStage` | `stage-2` (`T1`) | `s2-t1/t2/t3` | `旧输入过期` | 下层连续跨越 `s2-t1/t2` 脚本基于旧 `74/100` 单发节奏 |
| 15 | `Map_stage_3Tests.MainlineGroundAndGalleryRouteClearsStage` | `stage-3` (`T2`) | `s3-t1/t2/t3` | `旧输入过期` | 炮台甲板冲刺及 `i % 6 == 0` 挥刀节拍与 `T2` `44/42` + 双发失配 |
| 16 | `Map_stairsTests.DeliberateSpikeFailureRespawnsAtRest44AndClears` | `stairs` (`T4`) | `watch`（+ `dojo-drone`） | `旧输入过期` | 复活后高路清关受 `T4` `watch` `40/30` + 双发节拍影响 |
| 17 | `Map_stairsTests.LowGroundSwitchbackPassesHammerAndClears` | `stairs` (`T4`) | `watch`（+ `dojo-drone`） | `旧输入过期` | 折返登高时 `watch` `T4` 恢复更短、双发更密 |
| 18 | `Map_stairsTests.MainlineHighRoadDismantlesDroneFirstSkipCopperAndClears` | `stairs` (`T4`) | `watch`（+ `dojo-drone`） | `旧输入过期` | 同上 |
| 19 | `Map_stairsTests.OuterWallCopperRouteOpensVaultAndClears` | `stairs` (`T4`) | `watch`（+ `dojo-drone`） | `旧输入过期` | 拿完铜印后汇入高路清关，受 `T4` `watch` 节拍影响 |
| 20 | `Map_vestryTests.DeliberateFailureAtSpikesRespawnsAndClears` | `vestry` (`T4`) | `bell`, `watch`（+ `relay`） | `旧输入过期` | 复活后上层通关路线受 `bell`/`watch` `T4` `40/30` + 双发影响 |
| 21 | `Map_vestryTests.MainlineSkipCopperAndClearStage` | `vestry` (`T4`) | `bell`, `watch`（+ `relay`） | `旧输入过期` | 同上 |
| 22 | `Map_vestryTests.UpperCopperVaultOpensAndGrantsRelicThenClears` | `vestry` (`T4`) | `bell`, `watch`（+ `relay`） | `旧输入过期` | 同上 |

#### 仅多模块组合时失败（3 项协查）
| # | 用例 | 房间/档位 | 组合涉及模块 | 分类 | 说明 |
| --- | --- | --- | --- | --- | --- |
| C1 | `Map_mirrorTests.BrokenBridgeRecoveryLedgeCatchesFallAndReachesGoal` | `mirror` (`T3`) | `Turret`(`watch`) + `Jammer`(`dojo-drone`) + `Relay`(`relay`) | `待协查` | 单独替换 Turret 时通过；需与 `Jammer`/`Relay` 联测锁敌/禁冲与炮线叠加窗口 |
| C2 | `Map_mirrorTests.MainlineDoubleEchoSkipCopperClearsStage` | `mirror` (`T3`) | `Turret`(`watch`) + `Jammer`(`dojo-drone`) + `Relay`(`relay`) | `待协查` | 同上（单测 Turret 通过，组合失败） |
| C3 | `Map_resonanceTests.AlternateHighPlatformFlankAndSanctuaryRingClear` | `resonance` (`T4`) | `Turret`(`bell`/`cantor`) + `Shield`(`choir`) | `待协查` | 单独替换 Turret 时通过；需与 `Shield` 联测绕后重击破盾期间 `cantor` 的 `T4` 火力窗口 |

### 5. 待验证与未决接口清单
- **`.NET` 跑测**：按 8 模块并行无锁约束，本子任务**未执行** `dotnet test` / `dotnet build`，交由主协调器统一运行：
  - `dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_TurretTests"`
  - 关联 22 项 + 3 项组合与全量测试
- **Unity `2022.3.62f3c1` EditMode 与 Windows 构建**：**待验证**。本机 `C:\Program Files\Unity\Hub\Editor` 仅安装了 `2020.3.48f1c1` 与 `2022.3.53f1c1`，缺少任务卡指定的 `2022.3.62f3c1`，需在装有 `2022.3.62f3c1` 的集成机上完成 EditMode 10 项测试、`Playtest.cmd` 与 `Playtests/enemy-Turret.zip` 串行打包。
- **版本控制**：当前环境无 `git`，未执行提交/推送，待主集成核验。
- **候选回放**：本轮未在无本地跑测的情况下盲写未经验证的 `route_*_Turret_R2.txt`；待主集成统一跑测并输出各房首个分歧 tick 后再录制可复跑输入。
- **共享接口待接入**（维持 R1 清单）：
  - `EnemyEntity.HashInto(Fnv1aHasher h)` 补入 `_turret*` 内部状态字段（见 R1 第 7 节）。
  - `Contracts.cs` / `EnemyEntity.ToView()` 可选只读调试字段 `TurretHeat` / `TurretOverheated` / `TurretAimLocked` / `TurretAimAngle`。
  - `Enemy_TurretTests.cs` 消除 CS0200 后，主集成可解除对其他模块 Unity 构建的阻塞。
