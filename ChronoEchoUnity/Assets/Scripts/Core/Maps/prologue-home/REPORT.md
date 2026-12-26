# prologue-home · 东渠阁楼 · 九十九度 — 模块报告

## 1. 基本信息

- **模块 ID**：`prologue-home`（序章 · 东渠阁楼 · 九十九度）
- **基线**：仓库当前工作区拆分基线（`DotNetTests` 原 158 项全通过；本机 `PATH` 未安装 `git`，已按串行派发直接在本工作区修改，未执行 git worktree / commit）
- **工作分支**：N/A（无 `git` 环境）
- **路线合同**：新游戏 → `prologue-home` → `stage-1`（墨境初醒）
- **改动文件**（严格限定本模块专属范围，未改动任何共享脚本/场景/其他模块）：
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/prologue-home/Room.cs`
  - `ChronoEchoUnity/Assets/Scripts/Core/Maps/prologue-home/REPORT.md`
  - `ChronoEchoUnity/Assets/Tests/EditMode/Map_prologue_homeTests.cs`

---

## 2. 空间分层与 ASCII 图

### 2.1 俯视路径与视线说明

```text
[入口床边安全区] ──(主线/视线直达药锅蒸汽)──> [灶台与药锅 Kettle(10,12)] ──> [病榻 Asui(19,12)] ───────────> [门口出口 G(44,11)]
       │                                              │                           │                             ▲
       │ (跳过对话可全程 → 直走，无阻断)                │ (灶台半层观察)             │ (东侧备选爬梯)                 │
       └─> [踏脚凳(6..8,10)] ─> [灶台烟罩棚(9..13,9)] ─> [晾衣梯1(15..17,7)]        └─> [架底(22..25,10)]           │
                                                           │                                │                   │
                                                           ▼                                ▼                   │
                                                     [晾衣梯2(19..22,5)]              [中棚(25..28,8)]           │
                                                           │                                │                   │
                                                           ▼                                │                   │
                                                     [高梁桥(25..28,5)] ──(落/跳)──> [窗台眺望(30..36,6)]        │
                                                                                     · 可选乳牙盒(33,5)          │
                                                                                     · 远眺引水桥(aqueduct)      │
                                                                                            │                   │
                                                                                            ▼                   │
                                                                                     [预告落台(37..39,8)]        │
                                                                                            │                   │
                                                                                            ▼                   │
                                                                                     [门廊踏台(39..41,10)] ──────┘

失败出口 / 回收：全屋地面 R12 为连续实心木地板（零尖刺、零深坑）。任意漏跳、下穿（↓+跳）或回走都会安全落回地面，可重新起跳上窗，或直接向右出门。
```

### 2.2 侧视碰撞草图（48 × 14，`#` 实心，`=` 单向台，`G` 出口，字母仅作标注）

```text
Row  012345678901234567890123456789012345678901234567
R00  ################################################
R01  #####......................................#####   <- 左右阁楼斜檐，中部高窗开敞
R02  ###..........................................###
R03  #..............................................#
R04  #..............................................#
R05  #..................====..====...*..............#   <- 晾衣梯2 / 高梁桥 / *=乳牙盒闪烁(33,5)
R06  #.............................=======..........#   <- 窗台眺望台 (30..36, 6)
R07  #..............===.............................#   <- 晾衣梯1 (15..17, 7)
R08  #........................====.......===........#   <- 东侧中棚(25..28,8) / 出口预告台(37..39,8)
R09  #..===...=====.................................#   <- 床头灯架(2..4,9) / 灶台烟罩半层(9..13,9)
R10  #.....===............====.............===......#   <- 踏脚凳(6..8,10) / 东架底(22..25,10) / 门廊踏台(39..41,10)
R11  #..S.......K........A..................G.......#   <- 实际网格仅 (44,11) 为 G，其余为 .
R12  ################################################
R13  ################################################
```

> 注：以上草图中 `S`=`Spawn(3,11)`、`K`=`Kettle(10,12)`、`A`=`Asui(19,12)`、`G`=`Goal(44,11)`。实际 `R10` 为 `39..41` (`===`)、`R08` 右段为 `37..39` (`===`)，与 `Room.cs` 逐字符一致：
> - `R05`: `#` + 18`.` + `====`(19..22) + 2`.` + `====`(25..28) + 18`.` + `#`
> - `R06`: `#` + 29`.` + `=======`(30..36) + 10`.` + `#`
> - `R07`: `#` + 14`.` + `===`(15..17) + 29`.` + `#`
> - `R08`: `#` + 24`.` + `====`(25..28) + 8`.` + `===`(37..39) + 7`.` + `#`
> - `R09`: `#` + `.` + `===`(2..4) + 4`.` + `=====`(9..13) + 33`.` + `#`
> - `R10`: `#` + 5`.` + `===`(6..8) + 13`.` + `====`(22..25) + 13`.` + `===`(39..41) + 5`.` + `#`
> - `R11`: `#` + 43`.` + `G`(44) + 2`.` + `#`

---

## 3. 机制、物理数值与设计要点

- **尺寸与锚点**：`48 × 14` 格，出生 `(3, 11)`，唯一出口 `(44, 11)`，保留剧情锚点 `Kettle(10, 12)` 与 `Asui(19, 12)` 原坐标不变。
  - `Kettle(10, 12)` 底部支撑于 `R12`（`9..11` 实心），上方 `R10..R11` 全空；烟罩半层 `=` 位于 `R09 (9..13)`，渲染顶对齐厚度 `0.45` 格，下方至药锅顶部（`10.75`）留有约 `1.30` 格净空，且站在烟罩半层上仍满足 `Near(Kettle)` 垂直距离（`|9 - 12| = 3.0 < 3.5`）。
  - `Asui(19, 12)` 底部支撑于 `R12`（`18..20` 实心），上方 `R10..R11` 全空，不遮挡病榻。
- **物理可达性**（120Hz `PlayerController`：`JumpVy=-595`, `Gravity=1650`, `RunSpeed=240`, 理论满跳高 ≈ `3.35` 格，单跳水平 ≈ `5.1` 格）：
  - 所有上行台阶垂直差严格 ≤ `2` 格（64 px，低于 107.28 px 满跳顶点 >40 px 余量），水平间隙 `0..2` 格，无需冲刺/残影即可全程轻松抵达。
  - **重要修复记录**：首版门廊踏台放在 `(41..43, 10)` 时，自动化 120Hz 测试发现向右走落会飞越 `G(44, 11)` 顶部落在 `x=46.69`；现已将 `R10` 踏台左移至 `(39..41, 10)`、`R08` 预告台左移至 `(37..39, 8)`，使从窗台顺滑下落恰落在门前 `x≈42..43` 步入出口。
- **路线合同与体验要求**：
  - **不强制对话 / 兼容 `GameBootstrap.RingCheck.cs:43`**：全程按住 `→` 即可无障碍直达 `G(44, 11)`。
  - **无敌人、无压板、无闸、无检查点、无尖刺**。
  - **前三落点延续来路材质**：床边木地板 → 踏脚凳 → 灶台烟罩半层（均在阁楼木屋色调与低檐框景内）。
  - **最后一个安全台预告去向**：`R08 (37..39)` 与 `R10 (39..41)` 正对东侧出口与门廊提示，指引出门前往 `stage-1`（东环 · 墨境初醒）。
  - **可选扩展内容**：窗台 `(33, 5)` 放置可选 `CrystalDef(id="toothbox")` 作为“窗台乳牙盒”闪烁替代物（仅刷新冲刺并触发拾取事件，不阻塞出口、不修改剧情旗标）；配合 5 处 `HintDef` 引导视线与背景叙事。
  - **Par Time**：`25f` 秒；**Subtitle**：`"East Canal Attic · 99°C"`。

---

## 4. 可复现输入与自动测试结果

### 4.1 测试文件
`ChronoEchoUnity/Assets/Tests/EditMode/Map_prologue_homeTests.cs`（C# 9.0，`namespace ChronoEcho.Tests`）

### 4.2 实测用例与跑图用时（纯 C# 120Hz `GameEngine` 真实输入模拟）

| 测试用例 | 路径说明 | 用时 | Tick 数 | 死亡数 | 强制等待 | 结果 |
|---|---|---|---|---|---|---|
| `StructureAndStoryAnchorsAreValid` | `LevelValidator`、48×14、唯一出口、独立 `Build()`、锚点支撑与净空、地面直通 | — | — | — | 无 | 通过 |
| `DirectSkipDialogueRouteClearsByHoldingRight` | 跳过对话，全程 `MoveX = +1` 直达 `G(44,11)`，途中经过 Kettle 与 Asui 交互圈 | `5.41s` | `649` | `0` | `0s` | 通过 |
| `AtticExplorationRouteClimbsToWindowCollectsToothboxAndExits` | 床边 → 踏脚凳(6..8,10) → 烟罩半层(9..13,9, 可调查药锅) → 晾衣梯1(15..17,7) → 晾衣梯2(19..22,5) → 高梁桥(25..28,5) → 窗台(30..36,6, 拾取乳牙盒) → 预告台(37..39,8) → 门廊台(39..41,10) → 出口 | `5.77s` | `692` | `0` | `0s` | 通过 |
| `AlternateEastClimbReachesWindowSillFromFloor` | 越过病榻后从东侧架底(22..25,10) → 中棚(25..28,8) → 窗台(30..36,6) → 回落出口 | `5.49s` | `659` | `0` | `0s` | 通过 |
| `DeliberateDropMistakeAndOvershootRecoverToExit` | 故意失误：登上烟罩半层后 `↓+跳` 下穿回地面并左退回床边犹豫 90 tick，再折返出门 | `7.49s` | `899` | `0` | `0s` | 通过 |
| `MultiHzDeterminismMatches30_60_144Hz` | 360 tick 混合输入（奔跑/跳跃/冲刺/下穿），30/60/144Hz 哈希严格一致（`0xFAE5AA08`，`p99=0.003ms`） | — | `360` | — | 无 | 通过 |

### 4.3 全量测试结果
执行 `dotnet test E:\Entertainment\game\ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj --no-restore`：
- **通过**：`164` / `164`（原 `158` 项 + 新增 `6` 项），失败 `0`，跳过 `0`，耗时 `395 ms`。

---

## 5. 单模块打包与 `-checkModule` 验证

- **构建命令**：`powershell -ExecutionPolicy Bypass -File E:\Entertainment\game\tools\Build-Module.ps1 map prologue-home`
- **构建结果**：成功（退出码 `0`，耗时 `1m42s`）
- **试玩包路径**：`E:\Entertainment\game\Playtests\map-prologue-home.zip`
- **运行目录**：`E:\Entertainment\game\Playtests\map\prologue-home\253b11d8d8424a2189d0f69ba68d96f1\CHRONO-ECHO.exe`
- **`-checkModule` 启动验证**：
  - 退出码：`0`
  - 日志关键输出：`Module prologue-home running=True`（无异常/报错）
  - 实机截图：`E:\Entertainment\game\Playtests\map\prologue-home\253b11d8d8424a2189d0f69ba68d96f1\CHRONO-ECHO_Data\preview.png`（828,151 字节）
  - 截图目检结论：
    - 出生点位于左侧斜檐安全区，视线直通药锅 `Kettle(10,12)` 与病榻 `Asui(19,12)`，均无实心格遮挡或埋没。
    - 灶台烟罩半层、踏脚凳、晾衣梯、东侧备选爬梯与单向台 `=` 层级清晰可辨，与实心 `#` 地面/檐口区别明显。
    - **美术观察**：当前共享背景渲染为室外雨夜铁桥/钟楼，`=` 为金属蓝灰通用单向台，`Kettle` 尚无动态蒸汽；后续如按第 7 节补充专属阁楼背景/木搁板/蒸汽序列/乳牙盒美术，生活空间感会大幅提升。

---

## 6. 共享接口差距说明

当前序章主玩法与跳过/探索/失败恢复路径均已**可独立完整运行**，无阻塞性缺口。若后续总集成希望进一步强化生活感与叙事衔接，建议（最小可选改动，非本轮必须）：

1. **可选叙事收集物（乳牙盒）**：当前以 `CrystalDef(id="toothbox")` 作为可拾取闪烁替代。若需记录“看过乳牙盒”但不影响主线，可在 `EastRing.cs` 增加可选只读交互键 `Toothbox`（`GameBootstrap.EastRing.cs` 的 `Sites` 注册坐标 `(33, 6)`）。
2. **窗外远景引水桥视差层**：当前 `WorldPresenter.cs` 背景层不按房间 ID 渲染“远景引水桥”轮廓；可在展示层为 `prologue-home` 右半幅窗口区域增加低饱和远景剪影，预告 `aqueduct`。
3. **灶台药锅动态蒸汽**：目前 `Kettle(10,12)` 为静态贴图；若需强化“沿蒸汽看见药锅”的动态引导，可在 `GameBootstrap.EastRing.cs` 或 `WorldPresenter.cs` 为 `Kettle` 上方挂载轻柔白雾上升粒子。

---

## 7. 新增美术需求清单

> 本轮未调用网页版 Gemini。以下为建议后续单发生成的像素美术资源（统一东环暖灰木石/青雨夜窗色板，纯 `#FF00FF` 抠图底色）：

| 资源用途 | 建议尺寸 / 切图规格 | 参考色板 | `#FF00FF` 底色提示词 |
|---|---|---|---|
| **阁楼室内远景背景（含东窗与远处引水桥剪影）** | `1536×448`（对应 48×14×32），分层为室内墙板 + 透窗雨夜远景引水桥 | 暖煤灰 `#2B2523`、旧杉木 `#5B4435`、窗外青雨灰 `#4D6673`、微亮灯晕 `#E8B86B` | `2D side-scroller pixel art attic interior background, weathered dark timber rafters, small coal stove wall alcove on the left, tall open gable window on the right revealing a distant stone double-arch aqueduct bridge in light blue rain mist, warm amber lantern glow vs cool cyan rain outside, clean pixel grid, no characters, flat style` |
| **药锅白汽循环序列（4 帧）** | `128×64` 横排 4 帧（每帧 `32×64`） | 乳白汽 `#E9E3D5`、淡灰过渡 `#B8B4AC` | `4-frame horizontal pixel art sprite sheet of gentle curling white boiling kettle steam rising vertically, soft stepped alpha silhouette, warm off-white and pale gray, centered per frame, solid #FF00FF magenta background, no anti-aliasing fringe` |
| **晾衣梯与旧木搁板（替代通用 `=` 单向台）** | `128×32` 横排 4 段（每段 `32×32`，顶沿对齐） | 旧松木 `#7E5E43`、麻绳 `#C7B08A`、阴面 `#463226` | `4-tile horizontal pixel art one-way platform sheet, wooden attic drying rack shelves and thin timber ledges with neatly tied hemp rope and small folded pale cloths hanging slightly underneath, clear bright top walking edge, crisp pixel art, solid #FF00FF magenta background` |
| **窗台乳牙盒道具（静置/微光 2 帧）** | `64×32` 横排 2 帧（每帧 `32×32`） | 象牙白 `#EAE0C8`、暗铜扣 `#9B6E3C`、微光 `#FFE09E` | `2-frame horizontal pixel art sprite sheet of a tiny vintage keepsake tin box for milk teeth resting on a wooden sill, subtle warm sparkle glint on frame 2, muted brass clasp and ivory porcelain lid, crisp pixel art, solid #FF00FF magenta background` |
| **病榻与床边矮凳装饰** | `96×64` 单张（床榻与棉被）、`32×32` 踏脚矮凳 | 褪色靛蓝被 `#3F5068`、麻布 `#D3C7B0`、旧橡木 `#6A4B34` | `2D pixel art cozy wooden sickbed with folded faded indigo quilt and pale linen pillow, side view, matching small wooden step stool, warm muted East Ring palette, crisp pixel art, solid #FF00FF magenta background` |


---

## R3 复验（联调 · 表现复核，仅补证据与候选建议，未改动任何 `.cs` 源码）

### R3.1 源码版本（SHA-256 LF 12 位）

| 文件 | SHA-256 (LF, 前 12 位) |
|---|---|
| `Assets/Scripts/Core/Maps/prologue-home/Room.cs` | `cb6958bd0a12` |
| `Assets/Scripts/Presentation/GameBootstrap.EastRing.cs` | `822af79a854f` |
| `Assets/Scripts/Presentation/WorldPresenter.cs` | `54cdc4c2ca29` |
| `Assets/Scripts/Presentation/ParallaxBackground2D.cs` | `3bfbde04f7c4` |
| `Assets/Scripts/Presentation/GameBootstrap.cs` | `28cecd1c182d` |

> **网格勘误补充**（不改历史正文）：逐字符核对 `Room.cs`，`R09` 左侧单向台实际位于 `=(3..5)`（历史报告误记为 `2..4`），其余单向台区间为：`R05: (19..22), (25..28)`、`R06: (30..36)`、`R07: (15..17)`、`R08: (25..28), (37..39)`、`R09: (3..5), (9..13)`、`R10: (6..8), (22..25), (39..41)`，`R11: G(44)`。

### R3.2 实机截图覆盖核查（未伪造缺省视角）

以 `cam.orthographicSize = 8.5f`（`GameBootstrap.cs:163`）在 `960×540` 分辨率下换算，视口比例为 **`31.7647 px/tile`**（`sx = tx × 31.7647`，`sy = 429 − (12 − ty) × 31.7647`），左边界钳制后视口仅覆盖 `tx ∈ [0, 30.22]`、`ty ∈ [-1.5, 15.5]`。

| 截图路径 | 尺寸 / 时间 / 字节 | 实拍帧特征与覆盖范围 |
|---|---|---|
| `Playtests/ReviewSix/prologue-home.png` | `960×540` / `2026-12-21 02:52:23` / `748,776 B` | `3.84s` 入口帧（玩家 `cx≈3.20`），含 `bg_attic.png` 阁楼背景、壁炉灶锅、`M1_Kettle(10,12)`+蒸汽、`drying_rack_1/2`、`sickbed`+`M1_Asui(19,12)`、`stool`、室内雨线及顶部 `HintBanner`/`记忆 0/10` 重叠。 |
| `Playtests/map/prologue-home/dc792cccd1cb40c891aa52fdcf6f4ee3/CHRONO-ECHO_Data/preview.png` | `960×540` / `2026-12-21 02:45:15` / `748,259 B` | `3.58s` 入口帧，同上（与 ReviewSix 表现一致）。 |
| `Playtests/map/prologue-home/275f7e2bcbc34b859100488230f4a315/CHRONO-ECHO_Data/preview.png` | `960×540` / `2026-12-21 02:42:05` / `749,323 B` | `3.54s` 入口帧，同上。 |
| `Playtests/map/prologue-home/253b11d8d8424a2189d0f69ba68d96f1/CHRONO-ECHO_Data/preview.png` | `960×540` / `2026-12-21 01:23:51` / `828,151 B` | `2.87s` 旧基线帧（尚未接入 `bg_attic.png`），仍为室外雨夜钟楼铁桥背景与旧木架贴图，仅作对比基线。 |

- **已有视角**：入口安全区（`tx=0..9`）、灶台与药锅区（`tx=9..14`）、晾衣梯中景（`tx=15..22`）、病榻远景（`tx=18..20`，可见 `sickbed` 与 `M1_Asui`）。
- **待补拍视角**：**病榻近景 / 阿穗对话开启帧**（`Enter` 弹出 `DrawConversation`）、**窗台与乳牙盒区域**（`tx=30..36, ty=5..6`）、**出口预告台与出门门廊**（`tx=37..47, ty=8..11`，含 `G(44,11)` 及出口提示 `"向右出门前往东环 · 墨境初醒"`）。

---

### R3.3 四项表现问题核查（精确坐标 + 源码行号 + 最小修复建议）

#### 1. 室内雨线（已实拍确认 · 主集成负责）
- **现象**：`bg_attic.png`（`2048×512`）本身仅在右侧山墙窗外（`tx≈37.88..46.24, ty≈1.97..12.88`）绘制了雨丝，室内木梁干燥；但 `ReviewSix/prologue-home.png`、`dc792ccc`、`275f7e2b` 三张新图均在**全屋室内区域**（木梁、砖壁炉、货箱、病榻与单向台前方）出现斜向淡青色雨线。
- **源码根因**：`WorldPresenter.cs:67-89` `RenderWeather()`（在 `WorldPresenter.cs:312` 调用）仅判断 `int zone = CurrentZone;`，当 `zone == 0`（东环）时无条件生成 `84` 条（降闪模式 `12` 条）`BackgroundMid` 层 `sortingOrder = 8` 的雨丝（`WeatherColors[0] = (.53,.77,.96,.38)`，倾角 `-12°`），**未排除室内房间 `prologue-home`**。
- **遮挡/影响范围**：覆盖整个相机视口 `tx ∈ [0, 30.22]`、`ty ∈ [0, 12]`（`960×540` 全画幅室内背景 `x=[33..960], y=[48..429]`）。
- **候选最小修复建议**（供主集成改动，不改物理）：
  - 在 `WorldPresenter.cs:69-70` 增加室内豁免：`if (CurrentLevelId == "prologue-home") { HideTail(_weather, 0); return; }`（窗外雨丝已由 `bg_attic.png` 自带，无需动态叠加全屋雨线）。

#### 2. 金属台与晾衣架（已实拍确认）
- **现象**：
  1. 两处晾衣梯已挂载木质贴图 `drying_rack_1/2`（`480×190`），但**冷灰蓝色工业金属通用单向台 `=` 及其深色背衬矩形仍画在顶部**，形成“金属帽压木晾衣架”的材质撕裂。
  2. 其余 6 处可见单向台（及 3 处视口外单向台）均为裸露冷蓝金属条，且 `R09(3..5)` 横切壁炉烟囱铁管、`R10(6..8)` 横切砖砌拱门右缘，与暖木阁楼风格严重冲突。
  3. 资源目录 `Assets/Resources/Art/Sliced/Maps/prologue-home/` 中已有 `drying_rack_0.png`、`drying_rack_3.png` 未被引用。
- **精确坐标与源码位置**：

| 平台区间（`Room.cs`） | 960×540 像素框（实测蓝色顶帽） | 源码绘制位置 | 重叠 / 视觉问题 |
|---|---|---|---|
| `R09 (3..5, 9)` 左架 | `x=[96..189], y=[334..338]` | `WorldPresenter.cs:386-404` | 裸金属条，横切壁炉烟囱与铸铁壶上方 |
| `R10 (6..8, 10)` 踏脚凳 | `x=[191..285], y=[366..370]` | `WorldPresenter.cs:386-404` | 裸金属条，横切壁炉砖拱右缘 |
| `R09 (9..13, 9)` 灶台烟罩 | `x=[286..443], y=[334..344]` | `WorldPresenter.cs:386-404` | 裸金属条，悬于 `M1_Kettle` 蒸汽正上方 |
| `R07 (15..17, 7)` 晾衣梯 1 | 金属条 `x=[477..571], y=[270..272]` | 金属 `WorldPresenter.cs:386-404`（`Tiles/1`+背衬 `Tiles/0`）<br>木架 `WorldPresenter.cs:633`（`drying_rack_1`, `tx=16, ty=6.92, 3.1×0.72`, `Tiles/2`） | **直接叠层冲突**：金属顶帽与背衬未被隐藏，露出冷蓝上沿 |
| `R05 (19..22, 5)` 晾衣梯 2 | 金属条 `x=[604..729], y=[207..208]` | 金属 `WorldPresenter.cs:386-404`（`Tiles/1`+背衬 `Tiles/0`）<br>木架 `WorldPresenter.cs:634`（`drying_rack_2`, `tx=20.5, ty=4.92, 4.1×0.72`, `Tiles/2`） | **直接叠层冲突**：金属顶帽未被隐藏，露出冷蓝上沿 |
| `R10 (22..25, 10)` 东架底 | `x=[699..825], y=[366..376]` | `WorldPresenter.cs:386-404` | 裸金属条，紧邻病榻右侧木桶上方 |
| `R08 (25..28, 8)` 东中棚 | `x=[794..920], y=[302..313]` | `WorldPresenter.cs:386-404` | 裸金属条 |
| `R05 (25..28, 5)` 高梁桥 | `x=[794..920], y=[207..217]` | `WorldPresenter.cs:386-404` | 裸金属条 |
| `R06 (30..36, 6)` / `R08 (37..39, 8)` / `R10 (39..41, 10)` | 视口外（`待补拍`） | `WorldPresenter.cs:386-404` | 同为裸金属条 |

- **候选最小修复建议**（不改碰撞网格）：
  1. `WorldPresenter.cs:380-405` 对 `CurrentLevelId == "prologue-home" && tile == TileType.OneWay` 改用暖木色/低饱和木搁板贴图或复用 `drying_rack_0/3.png`（同时把 `back.color` 从冷灰蓝 `Color32(31,34,46,255)` 改为隐藏或深木棕 `Color32(58,40,28,220)`）。
  2. 对已有 `drying_rack_1/2` 的 `(15..17, 7)` 与 `(19..22, 5)` 跳过通用金属 `Tile` 与 `_tileBacks` 渲染，或提高 `drying_rack_1/2` 的上沿对齐以完全遮盖顶帽（推荐前者，彻底消除金属蓝边）。

#### 3. 炉灶与药锅重复（已实拍确认）
- **现象**：画面左侧砖砌拱门壁炉内**已烘焙绘有一台大号黑铁燃火炉灶 + 一只黑色铁水壶**，同时向右约 4 格的木箱前**又叠加渲染了一台带白汽的小型铜药锅与便携炉**，造成“一间阁楼同时出现两套炉灶+两只水壶”的视觉重复。
- **精确坐标与源码位置**：
  - **背景烘焙炉灶与铁壶**：`Assets/Resources/Art/Sliced/Maps/prologue-home/bg_attic.png`（`ParallaxBackground2D.cs:54, 213-220` 按 `48×14` 满幅贴合），炉火像素在原图 `x=[225..254], y=[377..398]` → 对应世界格 **`tx=[5.27..5.95], ty=[10.31..10.88]`** → `960×540` 截图位置 **`x=[167..189], y=[375..393]`**（壁炉砖拱整体约 `tx=[2.5..7.5]`，其上方黑铁壶位于约 `tx≈5.4..6.1, ty≈9.1..9.9`）。
  - **动态剧情药锅 `M1_Kettle` + 蒸汽**：
    - `GameBootstrap.EastRing.cs:26` 与 `:224-225`：`Stamp("Kettle", 10, 12, 1.25f, 1.25f)`（`OnGUI` 顶层渲染，不受碰撞遮挡），黄铜锅身实测在 `ReviewSix` 约 **`tx≈9.79`（`x≈311 px, y≈402 px`）**。
    - `WorldPresenter.cs:630`：`PlaceMapArt(..., "prologue-home/kettle_steam_" + sf, 10f, 10.0f, 1.0f, 2.2f, ..., "BackgroundMid", 2, ...)`，蒸汽实测在 `ReviewSix` **`x=[318..346], y=[366..401]`**。
  - **附带观察（病榻双层对齐良好）**：`WorldPresenter.cs:631` 放置 `sickbed`（`tx=18.6, ty=11.15, 3.0×1.65`, `BackgroundMid/1`），`GameBootstrap.EastRing.cs:27, 224-225` 叠加 `M1_Asui`（`tx=19, ty=12, 2.1×1.45`），实测亮部床品在 `ReviewSix` `x=[573..631], y=[389..414]`（`tx=[18.04..19.86]`），两者重合自然，无异地重复。
- **候选最小修复建议**（保持剧情锚点 `Kettle(10,12)` 不变）：
  - **方案 A（推荐，最干净）**：由美术在 `bg_attic.png` 中擦除/弱化左侧壁炉上的黑铁水壶（或保留壁炉作为取暖灶，把壶体移除），让 `M1_Kettle(10,12)` + `kettle_steam` 成为全屋唯一沸腾药锅；同时把 `R09(3..5)` / `R10(6..8)` 改为贴合壁炉色调的木搁架。
  - **方案 B（零改图备选）**：仅保留 `M1_Kettle(10,12)` 的 `kettle_steam` 并将其定义为“分煎药吊炉/铜药煲”，在 UI/提示中明确区别（不推荐，视觉上仍像两只锅）。

#### 4. 出门提示重叠（已实拍确认顶部重叠；出口实拍`待补拍`）
- **现象与实测坐标**（`960×540` 下 `DrawTopHudBar` 缩放系数 `scale = min(960/1120, 540/630) = 0.857143`，虚拟画布 `1120×630`）：
  1. **直接像素遮挡（`HintBanner` 盖住 `记忆 0/10`）**：
     - 记忆计数图标 `Sanctum_Relics_1_0`（`GameBootstrap.cs:1329`）：虚拟 `Rect(364, 48, 22, 22)` → `960×540 px: [312.0..330.9] × [41.1..60.0]`。
     - 记忆计数文字 `记忆 0/10`（`GameBootstrap.cs:1330`）：虚拟 `Rect(390, 46, 120, 28)` → `960×540 px: [334.3..437.1] × [39.4..63.4]`。
     - 顶部提示框 `UI_Panel_1_3`（`GameBootstrap.cs:1384`）：虚拟 `Rect(width/2 - 206, 62, 412, 38) = (354, 62, 412, 38)` → `960×540 px: [303.4..656.6] × [53.1..85.7]`。
     - **实测重叠区域**：
       - 与图标重叠：**`x=[312.0..330.9] × y=[53.1..60.0]`（`18.9×6.9 px`）**
       - 与文字重叠：**`x=[334.3..437.1] × y=[53.1..63.4]`（`102.9×10.3 px`）**
       - 因两者均在 `GUI.matrix` 虚拟坐标下绘制，**任何分辨率均固定重叠 `146×12` 虚拟像素**；实拍 4 张截图均可直接看到 `记忆 0/10` 下半部被蓝框截断。
     - **出口阶段持续重叠**：直走探测显示从 `tick=528 (4.40s, x=36.17)` 起直到过门 `tick=649 (5.41s)`，出口提示 `"向右出门前往东环 · 墨境初醒"`（`Room.cs:31`）同样渲染在 `Rect(354, 62, 412, 38)`，连续 `121 tick`（`1.01s`）压盖 `记忆 0/10`。
  2. **文案双重重复（`HintBanner` 与 `DrawRing()` 常驻标题）**：
     - `GameBootstrap.EastRing.cs:287` 在 `OnGUI` **未缩放**坐标系下常驻绘制 `Rect(20, 115, 600, 28)`：`"东渠阁楼   ·   99℃     调查药锅与病榻，向右出门"`（`960×540 px: [20..620] × [115..143]`）。
     - 入口处（`tick=1..53`）与 `Room.cs:27` `"东渠阁楼 · 沿蒸汽看向药锅，也可直接向右出门"` 同时出现两遍“向右出门”；出口处（`tick=528..649`）与 `Room.cs:31` `"向右出门前往东环 · 墨境初醒"` 再次双份提示。
     - 注：`Tab / View 行程日志`（`GameBootstrap.cs:1327`）位于右侧 `960×540 px: [758.6..955.7] × [96.0..118.3]`，不与 `HintBanner` 或 `DrawRing` 重叠；`DrawTopHudBar` 的底部 `PassageRoutes`（`GameBootstrap.cs:1364-1365`, `y=454..484`）仅在 `_chapter.Extension == 2` 触发，序章不激活。
- **候选最小修复建议**：
  1. 将 `GameBootstrap.cs:1384-1386` 的 `HintBanner` 下移至 `y = 78`（虚拟像素，留出 `4 px` 与 `记忆 0/10` 底部 `y=74` 的安全间距），或把 `记忆 0/10` 移至右上角 `Tab / View` 上方。
  2. `GameBootstrap.EastRing.cs:287` 仅保留地点/温度标签（`"东渠阁楼 · 99℃"`），去除重复的 `"向右出门"` 行动指令，交由 `Room.cs` 的近距 `HintDef` 分段引导。

---

### R3.4 直走跳过可用性验证（`route_prologue-home_R3.txt`）

- **探测方式**：在独立临时目录 `scratch/r3_prologue/` 引用 `ChronoEchoUnity/DotNetTests/bin/Debug/net8.0/ChronoEcho.Core.Tests.dll`，调用 `MapLibrary.Build("prologue-home")` 与 `GameEngine(level, 1u, GameMode.Playing)`，全程 `120Hz` 输入 `MoveX = 1`（`Jump=Dash=Slash=Echo=Freeze=Attack=0`）。
- **候选输入文件**：`Assets/Scripts/Core/Maps/prologue-home/route_prologue-home_R3.txt`（起始房间：`prologue-home`，`649` 条输入帧，带 `#` 头注释）。
- **预期与实测**：
  - **预期**：不触发任何对话、无强制等待、零死亡直达出口 `G(44,11)`（与 `Map_prologue_homeTests.DirectSkipDialogueRouteClearsByHoldingRight` 及 `GameBootstrap.RingCheck.cs:43` 一致）。
  - **实测**：`Cleared=True`，`ticks=649`，`elapsed=5.41s`，`deaths=0`，终点 `(43.73, 12.00)`，首个分歧帧：**无（全程符合预期）**。
- **沿途锚点与提示切换实测记录**：
  - `tick=1 (0.01s, x=3.50)`：`"东渠阁楼 · 沿蒸汽看向药锅，也可直接向右出门"`
  - `tick=54 (0.45s, x=6.54)`：`"药锅九十九度 · Enter 调查，或沿晾衣梯上窗"`
  - `tick=68 (0.57s, x=7.42)`：进入 `Kettle(10,12)` 交互半径
  - `tick=182 (1.52s, x=14.54)`：`"病榻上的阿穗 · Enter 交谈（可跳过）"`
  - `tick=212 (1.77s, x=16.42)`：进入 `Asui(19,12)` 交互半径
  - `tick=356 (2.97s, x=25.42)`：空档（无提示）
  - `tick=398 (3.32s, x=28.04)`：`"窗台乳牙盒 · 窗外引水桥通向下一段"`
  - `tick=528 (4.40s, x=36.17)`：`"向右出门前往东环 · 墨境初醒"`（持续至 `tick=649` 过门）
