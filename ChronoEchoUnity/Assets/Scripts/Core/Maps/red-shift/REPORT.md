# 交付报告 · `red-shift` 余烬围场

- **模块 ID**：`red-shift`（可选试炼房，`ChapterRun.Trials[2]`，`Maps/red-shift`）
- **路线合同**：`knight` → **`red-shift`** → `stage-5`（`TrialReady(2, ...)` 要求 `alive == 0`；跳过或退出不影响主线）
- **基线核对**：阅读 `docs/AGENT_KIT.md`、`Maps/red-shift/TASK.md`、`Room.cs`、`knight/REPORT.md`、`aqueduct/ART_PROMPTS.md`，核对 `Contracts.cs`（`GameConstants`）、`PlayerController.cs`、`LevelValidator.cs`、`BuiltinLevels.cs`（`TrialReady`）、`EnemyEntity.cs`、`Enemies/Hammer/Brain.cs`、`Enemies/Relay/Brain.cs`、`Enemies/Stalker/Hunter.cs`、`Enemies/FiringCycle.cs`、`GameWorld.cs` 与 `GameBootstrap.EastRing.cs`。
- **打包边界**：按本次并行任务要求，**未调用 Unity `Build-Module.ps1`**，未调用网页版 Gemini；仅使用 `.NET 8` 加锁运行 `Map_red_shiftTests`。

---

## 1. 改动文件（严格边界）

| 文件 | 变更 |
|---|---|
| `ChronoEchoUnity/Assets/Scripts/Core/Maps/red-shift/Room.cs` | 重构为「中央炉芯／左右外环／避震跳台」三层试炼围场；**保留**原尺寸 `46×14`、出生 `(3,11)`、出口 `(42,11)`、无压板/无闸/无检查点、2 颗可选晶体 `cell12(12,8)` / `cell35(35,8)` 及 3 名敌人特殊 ID、类型与坐标。 |
| `ChronoEchoUnity/Assets/Tests/EditMode/Map_red_shiftTests.cs` | 新增 8 项自包含 EditMode 测试（C# 9.0，`namespace ChronoEcho.Tests`）。 |
| `ChronoEchoUnity/Assets/Scripts/Core/Maps/red-shift/ART_PROMPTS.md` | 新增 6 条非阻塞 Gemini 美术生成提示词（输出目标 `Maps/red-shift/art/`）。 |
| `ChronoEchoUnity/Assets/Scripts/Core/Maps/red-shift/REPORT.md` | 本交付报告。 |

未修改任何共享脚本、其他地图目录、`docs/playtest/*`、`Main.unity`、`ProjectSettings` 或既有测试。

---

## 2. 分层设计 · 中央炉芯／左右外环／避震跳台

### 2.1 ASCII 俯视路径说明（路线、视线与失败出口）

```text
  [左外环 y=6]        [高空换边桥 y=5]        [右外环 y=6]
  (3..6)─(10..14) ───► (18..26: 俯视/下穿) ───► (30..34)─(38..41)
      ▲                     │  ▼ 突袭中继灯            ▲    │
      │ 贴墙逃离            ▼                         │    ▼ 绕背
  (3..5, y=8)         [中央炉芯台 y=8]            (40..42, y=8)
      ▲               R = relay(25,7)                  ▲
      │          [左折流翼#]   [右折流翼#]               │
  [左观察台 y=10]  (19..20,9)   (28..29,9)        [右避震台 y=10]
   (4..7) (10..14)   ✕ 挡射线     ✕ 挡射线        (32..36) (39..42)
      ▲    ▲                                           ▲    │
  S(3,11)─►[forge-guard(13,11)]══地面净空══[dojo-hammer(34,11)]─►G(42,11)
  (无风险)   (Hunter/追击跃台)  (2格高=64px)  (重锤震波/越波)   (全灭解锁)

  失败出口：
  - 任意敌存活时直冲 G(42,11) → TrialReady(2)=false，出口锁闭。
  - 被迫贴左墙/右墙时 → 借 `x=0` / `x=45` 竖墙跳上 `y=8 → y=6` 外环换边脱身。
```

### 2.2 ASCII 侧视碰撞草图（46×14，32px/格，`#` 实心、`=` 单向、`G` 出口）

```text
    0         1         2         3         4
    0123456789012345678901234567890123456789012345
 0: ##############################################
 1: #............................................#
 2: #............................................#
 3: #............................................#
 4: #............................................#
 5: #.................=========..................#  高空外环换边桥 x=18..26
 6: #..====...=====...............=====...====...#  左/右外环高位 (3..6,10..14 / 30..34,38..41)
 7: #.........................R..................#  R = relay(25,7) 中继灯
 8: #..===......*......===========.....*....===..#  *=cell12/cell35；炉芯台 x=19..29；贴墙台
 9: #..................##.......##...............#  炉芯双翼折流墩 (19..20,9) / (28..29,9)
10: #...====..=====.................=====..====..#  观察台(4..7) / 避震台(10..14,32..36) / 出口台
11: #..S.........F....................H.......G..#  S=(3,11) F=(13,11) H=(34,11) G=(42,11)
12: ##############################################
13: ##############################################
```

- **来路/去向衔接**：左侧 `S(3,11)` 与观察台 `(4..7,10)` 延续 `knight` 闸厅铁砖语义，出生处于无风险观察区；右侧 `(39..42,10)` 与出口前安全台指向 `stage-5` 时序回廊。
- **核心解法（双路线，均支持无冻结挑战）**：
  1. **主线（先拆灯）**：出生观察局势 → 沿左观察台/左避震台攀上炉芯台 `(19..29,8)` 或经外环 `(y=6 → y=5)` 俯冲绕背 → 率先拆除 `relay(25,7)` 切断支援 → 地面/越台清理 `dojo-hammer(34,11)` 与 `forge-guard(13,11)` → 离房。
  2. **备选（先清守卫 / 引锤）**：利用左折流翼 `#(19..20,9)` 遮蔽 `relay` 视线，先击破 `forge-guard(13,11)` → 穿炉芯底通道（64px 净空）引出 `dojo-hammer(34,11)` 并借避震台 `(32..36,10)` 越波反打 → 登炉芯台拆 `relay(25,7)` → 离房。
- **非必要收集**：`cell12(12,8)`、`cell35(35,8)` 均置于开放 `.` 格、悬于避震跳台上方两格，可顺手跳拾也可完全跳过，绝不阻断出口。

---

## 3. 机制与关键数值核对

| 项目 | 数值 / 规则（来源代码） | 本房设计验证 |
|---|---|---|
| 玩家跳跃 | `JumpVy=-595f`, `Gravity=1650f`, 顶点 ≈ `107.3px` (3.35 格) | 竖向节奏严格按 `12→10→8→6`（2 格=`64px`）与 `6→5`（1 格=`32px`），无需冲刺/冻结即可全环可达 |
| `forge-guard` | `Stalker` (`IsHunter=true`), `MaxHp=5`, 探测 `280×112px` | 距出生 `320px > 280px`（安全观察）；会在玩家滞留 `y=10` 时用 `Rising` 跃层施压 |
| `relay` | `Turret`, `MaxHp=5`, 射程 `420px`, 蓄力 `78 tick`, 冷却 `108 tick` | 距出生 `716px > 420px`；折流翼 `#(19..20,9)` 与 `(28..29,9)` 精确阻断对两处地面守卫出生点的直线 LOS（`RaycastWorld.Hit == true`），炉芯台 `(21,8)` 视线通畅 |
| `dojo-hammer` | `Hammer` (静止), `MaxHp=9`, 触发 `|dx|<=90px`, 蓄力 `78 tick` | 震波竖向判定 `|Player.Y - hammerCenterY| < 43px`；站上 `y=10` 避震台后 `|290 - 369| = 79px >= 43px`，完全免疫贴地震波 |
| 支援与防夹击 | `GameWorld.cs:549-558` 章节同拍预警上限 `<2`；`LevelValidator` | 无闸门（无 `HeightTiles` 越界风险）；实测三敌同时起手数最大值 **`1`** |
| 通关门禁 | `ChapterRun.TrialReady(2, ...)`：`alive == 0` | 直冲右端无法逃课通关 |

---

## 4. 可复现输入（自包含测试脚本）

全部逻辑位于 `ChronoEchoUnity/Assets/Tests/EditMode/Map_red_shiftTests.cs`，无外部回放 txt 依赖：
- `BuildCombatInput(w, localTick, relayFirst, ref attackToggle)`：全程 `Freeze = false`（`Energy` 始终保持 `600/600`）。
  - `relayFirst = true`：经左台爬上 `(19..29,8)` 先斩 `relay`，再坠下击破 `dojo-hammer`（遇蓄力 `Telegraph > 0.55` 自动退上 `y=10` 避震台），最后追击跃层 `forge-guard`。
  - `relayFirst = false`：先在地面斩 `forge-guard`，再战 `dojo-hammer`，最后登台拆 `relay`。
- 故意失败恢复：先空手右跑至 `x=12.8` 站立送死（`DeathCount == 1`），等待重生回 `(3.5, 11)` 满血 `3/3`，再执行 `relayFirst = true` 清场离房。

---

## 5. 自动测试结果与跑图数据

执行命令（加锁 `.dotnet_test.lock`）：
```powershell
dotnet test "E:\Entertainment\game\ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj" --no-restore --filter "FullyQualifiedName~Map_red_shiftTests" --verbosity normal
```
结果：**8 / 8 通过**（0 警告，0 错误，耗时 `0.52s`）。

| 测试用例 | 结果 | 关键实测证据 |
|---|---|---|
| `StructureAndAnchorsAreValid` | ✅ 通过 | `LevelValidator` OK；46×14；唯一 `G(42,11)`；3 敌/2 晶 ID 与坐标不变；折流翼阻断对地面守卫视线；出生安全；`Build()` 独立 |
| `HoldingRightCannotCheesePastLivingEnemies` | ✅ 通过 | `cleared=False, cx=17.93, alive=3, deaths=1, TrialReady=False` |
| `ShockPlatformsAreAboveHammerSlamBandAndWallsAllowEscape` | ✅ 通过 | 避震台净空 `79px >= 43px` 且为 `OneWay`；左贴墙跳 `minFootY=6.96`（越过 `y=8` 逃离台） |
| `ThreeEnemiesNeverSimultaneouslyWindUpTogether` | ✅ 通过 | `maxSimultaneousWindups=1`（≤2，无三敌同拍无解夹击） |
| `MainlineRelayFirstClearsWithoutFreeze` | ✅ 通过 | `cleared=True, ticks=1796, sec=14.97s, deaths=0, hp=2/3, freezeUsed=False, order=[relay@441, dojo-hammer@839, forge-guard@1351], p=(41.7,12.0)` |
| `AlternateGroundFirstClearsWithoutFreeze` | ✅ 通过 | `cleared=True, ticks=2054, sec=17.12s, deaths=1, hp=3/3, freezeUsed=False, order=[forge-guard@210, dojo-hammer@887, relay@1746]` |
| `DeliberateFailureAndRecoveryClearsStage` | ✅ 通过 | `cleared=True, ticks=2249, sec=18.74s, deaths=1, hp=2/3`（死后回 `x=3.5` 满血 `3/3` 恢复通关） |
| `MultiHzDeterminismMatches30_60_144Hz` | ✅ 通过 | `passed=True, hash=0xac6e28cf, p99=0.005ms, ticks=480` |

- **跑图用时**：主线（无冻结先拆灯）**14.97s**（par `65s`）；备选（无冻结先地面）**17.12s**；失败恢复 **18.74s**。
- **强制等待**：**无**（全程无机关锁门或站桩等待）。
- **死亡点记录**：
  - 主线脚本：0 死（`hp=2/3`）；
  - 直冲逃课脚本：死于 `x≈17.93`（未杀敌被追击致死）；
  - 备选地面先行脚本：在地面缠斗中出现 1 次死亡后自动重开并满血通关（符合无冻结高压战斗难度预期）；
  - 故意送死恢复测试：按设计于 `x≈12.8` `forge-guard` 处送死 1 次，重生回 `(3.5,11)` 恢复通关。

---

## 6. 旧回放失效说明

- 仓库中未见既有 `route_red_shift.txt`；若外部保留针对拆分基线（无折流翼与外环跳台）的旧回放，**从第 0 tick 起因地图哈希与碰撞几何（`y=5/6/8/9/10`）变更而失效**，需以新布局与 `Map_red_shiftTests.BuildCombatInput` 为基准重录。

---

## 7. 共享接口差距 / 待集成项

1. **`HasRelaySupport` 覆盖范围**：`GameWorld.cs:156` 当前仅对 `enemy.Id == "forge-guard"` 或 `Level.Id == "casting" && enemy.Id == "dojo-hammer"` 启用中继灯强韧支援；因此 `red-shift` 房内 `relay` 实际只强化 `forge-guard`，不强化 `dojo-hammer`。如需双守卫均受 `relay` 强化，最小共享改动为将条件放宽至 `Level.Id == "casting" || Level.Id == "red-shift"`（本模块未越界修改 `GameWorld.cs`）。
2. **回接吊笼（扩展项）**：`TASK.md` 提及「扩展方向为回接吊笼」。目前库内仅静态 `M1_Cage.png`，且无共享升降平台实体定义；本轮已用 `y=5/6/8` 单向钢桥实现完整可玩的外环换边解。若后续上动态吊笼，需共享层补移动平台实体及 `M1_Cage` 开合/升空序列帧。
3. **试玩包与实机截图**：按本次并行约束未执行 Unity `Build-Module.ps1`，待总集成阶段统一构建 `Playtests/map-red-shift.zip` 并补拍入口 / 关键抉择 / 出口截图。

---

## 8. 新增美术需求清单（交 Gemini App → `Maps\red-shift\art\`）

### A. 现有可用美术（无需重复生成）

- `Art/Sliced/V03/Hammer_Guard_*`（24 帧，`dojo-hammer`）
- `Art/Sliced/V04/Relay_Warden_*`（24 帧，`relay`）
- `Art/Sliced/V05/Foundry_Far.png`、`Foundry_Near.png`（熔炉区视差背景）
- `Art/Sliced/M1/M1_Cage.png`（静态吊笼参考）
- `Audio/BGM/Foundry_Theme.ogg`、`Furnace_Pursuit.ogg`

### B. 新增美术委托（全部非阻塞增强，完整提示词见同目录 [`ART_PROMPTS.md`](./ART_PROMPTS.md)）

| # | 文件名（输出至 `Maps\red-shift\art\`） | 规格 | 用途 |
|---|---|---|---|
| 1 | `redshift_furnace_core_bg.png` | `512×320`，`#FF00FF` 底 | 中央余烬炉芯机械背板（锚定 `x=18..30` 视觉中心） |
| 2 | `redshift_deflector_wings.png` | `128×64`（2×`64×64`），`#FF00FF` 底 | 炉芯双翼折流铁盾（对应 `(19..20,9)` 与 `(28..29,9)` 实心 `#`） |
| 3 | `redshift_shock_platforms.png` | `96×32`（3×`32×32`），`#FF00FF` 底 | 弹簧避震单向跳台（暖琥珀亮沿，区分 `y=10` 越波平台） |
| 4 | `redshift_ring_bridge.png` | `96×32`（3×`32×32`），`#FF00FF` 底 | 外环换边悬索钢桥（冷时序青顶沿，区分 `y=5/6` 上环） |
| 5 | `redshift_ember_vent.png` | `128×32`（4 帧 `32×32`），`#FF00FF` 底 | 炉膛热浪排气口循环帧（无伤害氛围装饰） |
| 6 | `redshift_exit_corridor_silhouette.png` | `512×320`，`#FF00FF` 底 | 出口远景螺旋轨塔剪影（冷色调预告下一房 `stage-5`） |
