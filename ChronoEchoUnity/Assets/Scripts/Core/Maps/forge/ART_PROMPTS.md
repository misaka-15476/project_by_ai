# `forge`（中继熔炉 · Relay Furnace）美术生成提示词与交付记录

> 本文件记录 `forge` 房间的 Gemini 美术提示词、Gemini 实际生成到本目录的 9 张原图，以及切图/去背后的游戏就绪 PNG（`art/` 子目录）。
> 全部 9 张均为**非阻塞增强素材**：当前工程即使不接线也可用共享程序化/主题素材完整游玩。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环熔炉工业 × 黄铜管线像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无文字/水印，无角色）。
- **核心共享色板**：深轮廓 `#10131F`、暗钢 `#283449`、金属中间色 `#4C5259`、亮钢 `#8E9AA5`、铜 `#9C6238`、铜壳 `#8A5A32`、炉火琥珀 `#E8A24A`、灯芯琥珀 `#FFB347`、暖白 `#FFF0C0`、余烬橙 `#FF8A3C`。
- **抠图底色规则**：除 09 视差背景为满幅场景外，其余 8 张均为**纯 `#FF00FF` 品红底**（Gemini 输出为 `.jpg`，边缘有轻微 JPEG 压缩噪点，已用容差 + 反预乘 + 去溢色处理抠净）。

---

## 交付清单（原图 → 切片，`art/` 共 13 个 PNG）

| # | Gemini 原图（模块目录） | 原图尺寸 | 去背切片（`art/`） | 切片尺寸 | 用途 / 房间锚点 |
|---|---|---|---|---|---|
| 01 | `forge_01_relay_lamp_4f.jpg` | `2048×512`（4×`512×512`） | `forge_relay_lamp_4f.png` | `192×48`（4 帧 `48×48`） | 中继灯 `relay(24,8)`：帧序 = 待机 / 蓄力发光 / 开火闪光 / 击毁熄灭；原图灯头朝右，`Facing=-1`（本房朝左）时水平翻转 |
| 02 | `forge_02_amber_link_4f.jpg` | `2048×512`（4×`512×512`） | `forge_amber_link_4f.png`<br>`forge_amber_link_arc_4f.png` | `512×80`（4 帧 `128×80`）<br>`384×80`（4 帧 `96×80`） | 琥珀支援连线循环帧（`guard.Reinforced` 期间播放）：前者是完整「两机连线」图；后者是从每帧 `x=158..350, y=126..286` 裁出的**纯电弧条**（无机器，左右出边可横向拉伸/平铺在两目标之间） |
| 03 | `forge_03_substation_block.jpg` | `1120×895` | `forge_substation_block.png` | `160×128`（5×4 格，满格） | 断电台台体 `#(25..29,9..12)`，左上角对齐 `(25×32, 9×32)`，顶面即 `y=9` 格顶 |
| 04 | `forge_04_foundry_cover.jpg` | `1024×1024` | `forge_foundry_cover.png` | `64×64`（满格，填充 2×2 格） | 炉前掩体 `#(12..13,14..15)`，左对齐 `12×32`、底边贴地面 `y=16` 格顶；纵向拉伸约 1.25× 填满碰撞块 |
| 05 | `forge_05_casting_platform.jpg` | `1024×1024` | `forge_casting_platform.png` | `96×96` | 浇铸吊台 `(35..37,12)`：吊链向上出画、平台面约在 sprite 顶部往下 `49 px`、铜水包垂在下方 |
| 06 | `forge_06_exit_step_and_spout.jpg` | `1248×832` | `forge_exit_step.png`<br>`forge_exit_spout.png` | `64×64`（2 级台阶，底对齐）<br>`64×64` | 出口台阶 `#(32..33,14..15)`（左图裁取 `x=204..470, y=396..692` 的 2 级台阶，对应 2×2 格）；`G(36,11)` 出口标记（右图，铜水浇铸口，清场后点亮） |
| 07 | `forge_07_ember_crystal_4f.jpg` | `2048×512`（4×`512×512`） | `forge_ember_crystal_4f.png` | `128×32`（4 帧 `32×32`） | `ember(29,8)` 可选收集物闪烁循环，24×24 判定盒居中 |
| 08 | `forge_08_gantry_crane_decor.jpg` | `1493×640` | `forge_gantry_crane_9x3.png`<br>`forge_gantry_crane_decor.png` | `288×96`（9×3 格天车块）<br>`288×123`（整套装饰件） | 前者裁取 `y=0..498` 整宽：通长轨道桁架 + 天车滑车/吊链 + 倾倒铜水吊包 + 排风罩，对应不可达装饰区 `(31..39,3..5)`；后者为整套件（另含长条铜水槽、吊钩、备用吊包、支架） |
| 09 | `forge_09_bg_furnace_hall.jpg` | `1248×832`（3:2） | `forge_bg_furnace_hall_40x18.png`<br>`forge_bg_furnace_hall.png` | `1280×576`（40×18 格 @32px）<br>`624×416`（3:2 半幅） | 前者按房间比例裁切（原图 `y=250..812`：炉体穹顶 + 琥珀炉缝 + 铜水槽 + 底部发光炉口）；后者保留完整 3:2 构图。均为不透明满幅，无角色/前景平台 |

> 切图脚本处理方式：品红抠图（`min(R,B)-G` 容差分段 + 反预乘 + 残余品红去溢色）→ 按 alpha 包围盒裁切 → LANCZOS 缩放至目标像素尺寸 → 居中/底对齐/满格拉伸放入画布。原图保留在模块目录不动，便于总集成按需重切。

---

## 逐项提示词与质检

### 01 中继灯 `relay` 4 帧（最优先）

- **原图**：`forge_01_relay_lamp_4f.jpg`（`2048×512`，4 帧等宽）
- **切片**：`art/forge_relay_lamp_4f.png`（`192×48`，每帧 `48×48`）
- **色板**：铜壳 `#8A5A32`、琥珀灯芯 `#FFB347`、冷钢 `#5C6670`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet of a wall-mounted relay beacon lamp turret: riveted copper housing with a glowing amber filament lens, frames show idle, charging glow, firing flash, and shattered dark broken state; crisp 48x48 pixel art, East Ring palette, solid #FF00FF magenta background
```
- **QC**：品红底干净，4 帧状态区分清晰（待机暗灯 / 蓄力亮灯 / 开火放射光 / 碎裂断线），无文字水印；切图后无可见品红边。
- **接入要点**：状态映射建议 `idle→帧0`、`Telegraph>0 → 帧1`、开火/`recover` 首段 `→ 帧2`、死亡/破碎 `→ 帧3`；本房 `relay` 在 `(24,8)` 朝左（`Facing=-1`），渲染时对原图做水平翻转。

### 02 琥珀支援连线 4 帧（含纯电弧条）

- **原图**：`forge_02_amber_link_4f.jpg`（`2048×512`，4 帧等宽）
- **切片**：`art/forge_amber_link_4f.png`（`512×80`，每帧 `128×80`，裁切 `y=120..440` 电弧带）；`art/forge_amber_link_arc_4f.png`（`384×80`，每帧 `96×80`，裁切 `x=158..350, y=126..286`）
- **色板**：琥珀 `#FFC04D`、暖白 `#FFF0C0`、暗铜底 `#3A2A1C`
- **Gemini Prompt**：
```text
4-frame pixel art sprite sheet of a crackling amber energy link arc / glowing relay signal tether between two machines, warm amber and pale gold sparks, seamless loop, crisp pixel grid, solid #FF00FF magenta background
```
- **QC**：4 帧电弧形态有变化、可循环；原图两端机器烘在帧内，已另裁出 `forge_amber_link_arc_4f.png` 纯电弧条（左右两端电弧自然出边，无机器残片），可直接在两目标之间横向平铺/拉伸。
- **接入要点**：纯电弧条用于 `guard.Reinforced` 期间的 relay→守卫连线（可水平平铺或按距离拉伸、逐帧 12fps 循环）；完整版可作为图鉴/载入插画或大尺寸叠层。

### 03 断电台台体 `#(25..29,9..12)`

- **原图**：`forge_03_substation_block.jpg`（`1120×895`，约 5:4）
- **切片**：`art/forge_substation_block.png`（`160×128`，满格不透明）
- **色板**：砖石 `#4E555C`、受光顶沿 `#9AA6B0`、铜排 `#B06A3B`、断缆 `#2A2E33`
- **Gemini Prompt**：
```text
2D side-scroller pixel art 5x4 tile industrial relay substation block, weathered dark brick and riveted steel with copper busbars, cut cables and a broken knife switch on the front face, bright clear walkable top edge, crisp pixel grid, East Ring palette, solid #FF00FF magenta background
```
- **QC**：顶面防滑钢板 + 亮边清晰，正面有铜排、断开的闸刀、断缆、仪表、变压器与通风口，与 5×4 格台体形状吻合；无文字水印。
- **接入要点**：`(25..29,9..12)` 整块替换砖石台体绘制；台面 `y=9` 顶沿即角色站立线。

### 04 炉前掩体 `#(12..13,14..15)`

- **原图**：`forge_04_foundry_cover.jpg`（`1024×1024`）
- **切片**：`art/forge_foundry_cover.png`（`64×64` 满格）
- **色板**：铸铁 `#3F464D`、亮顶 `#8E9AA5`、铜锈 `#8C5A33`
- **Gemini Prompt**：
```text
2D side-scroller pixel art 2x2 tile cast-iron foundry mold cover block / anvil-like barricade, chipped dark iron with copper rust stains and a bright readable top edge, crisp pixel grid, solid #FF00FF magenta background
```
- **QC**：铸铁砧形掩体，顶面亮边可读、铜锈细节好。原图内容宽高比约 1.25:1，**修正**：已纵向拉伸约 1.25× 填满 `64×64`，与 2×2 格碰撞块完全对齐（无顶部空隙），6× 放大目检无明显变形。
- **接入要点**：`(12..13,14..15)` 左对齐 `12×32`、底边贴 `y=16` 格顶；顶面即 `y=14` 格顶站立线。

### 05 浇铸吊台（3 格）+ 吊链 + 铜水包

- **原图**：`forge_05_casting_platform.jpg`（`1024×1024`）
- **切片**：`art/forge_casting_platform.png`（`96×96`）
- **色板**：钢灰 `#56606A`、吊链 `#2F343A`、铜水 `#E08A3C`
- **Gemini Prompt**：
```text
2D side-scroller pixel art suspended foundry casting platform, 3 tiles wide metal grate hanging from heavy chains with a small glowing molten copper ladle beneath, bright top walking surface, crisp pixel grid, East Ring palette, solid #FF00FF magenta background
```
- **QC**：三格宽金属格栅台面 + 双吊链（顶端出画，设计如此）+ 台下铜水包滴落，方向与 `casting` 悬链吊台主题衔接；无文字水印。
- **接入要点**：`(35..37,12)`，平台面上沿对齐 `y=12` 格顶（`384 px`）；sprite 内平台面约在顶部往下 `49 px`，即绘制原点约 `(35×32, 384-49)`。

### 06 出口台阶 + `G` 出口标记

- **原图**：`forge_06_exit_step_and_spout.jpg`（`1248×832`，两件并排，中间有约 `95 px` 空白分隔）
- **切片**：`art/forge_exit_step.png`（`64×64`，2 级台阶，底对齐）与 `art/forge_exit_spout.png`（`64×64`）
- **色板**：石 `#4A5158`、黄铜 `#B5844A`、铜水 `#F0A04B`、光晕 `#FFD98A`
- **Gemini Prompt**：
```text
2D side-scroller pixel art 2x2 tile foundry exit step of stacked stone and brass plate, plus a 32x48 glowing molten-copper casting spout exit marker with warm golden halo, crisp pixel grid, solid #FF00FF magenta background
```
- **QC**：左图为石砌黄铜包角台阶（原图 3 级，**修正**：裁取 `x=204..470, y=396..692` 的 2 级台阶并底对齐缩到 `64×64`，贴合 2×2 格碰撞块，顶面平沿在左上）；右图为带光环的铜水浇铸口 + 格栅底座，作为 `G` 出口标记非常醒目；两件分离干净。
- **接入要点**：台阶 `(32..33,14..15)` 左 `32×32`、底贴 `y=16` 格顶；`G(36,11)` 用浇铸口标记，双卫未灭时可加暗/去饱和，清场后点亮。

### 07 `ember` 可选收集物 4 帧

- **原图**：`forge_07_ember_crystal_4f.jpg`（`2048×512`，4 帧等宽）
- **切片**：`art/forge_ember_crystal_4f.png`（`128×32`，每帧 `32×32`）
- **色板**：余烬橙 `#FF8A3C`、芯白 `#FFE3B0`、暗壳 `#3A2A22`
- **Gemini Prompt**：
```text
4-frame pixel art sprite sheet of a floating ember crystal shard, glowing orange core with pale gold highlights and subtle sparkle pulse, 32x32 frames, crisp pixel grid, solid #FF00FF magenta background
```
- **QC**：4 帧竖长菱形余烬水晶，第 3 帧带明显星芒脉冲；居中后为 `17×32` 左右，判定盒 `24×24` 居中仍贴合。
- **接入要点**：`ember(29,8)` 处循环播放；拾取后隐藏（与现有 `CrystalActive` 逻辑一致）。

### 08 炉顶与浇铸天车装饰

- **原图**：`forge_08_gantry_crane_decor.jpg`（`1493×640`，品红底满幅）
- **切片**：`art/forge_gantry_crane_9x3.png`（`288×96`，9×3 格天车块，裁切 `y=0..498` 整宽）与 `art/forge_gantry_crane_decor.png`（`288×123`，整套装饰件）
- **色板**：桁架 `#3B4249`、吊索 `#262B30`、铜水 `#E89445`
- **Gemini Prompt**：
```text
2D side-scroller pixel art background decoration sheet: overhead foundry gantry crane with rail truss, hanging ladle dripping glowing molten copper into a launder channel, and a heavy furnace hood silhouette, dark industrial East Ring palette, crisp pixel grid, flat layer, no characters, solid #FF00FF magenta background
```
- **QC**：原图是整套装饰件：顶部通长轨道桁架、天车滑车与吊链、倾倒铜水的吊包、长条铜水槽（带支腿）、右侧排风罩与立管、左下备用吊包与支架。**修正**：新增 `forge_gantry_crane_9x3.png`，取 `y=0..498` 整宽缩放为 `288×96`（3:1），画面为通长桁架 + 滑车吊链 + 吊包倒铜水 + 右侧排风罩，正好填入 `(31..39,3..5)` 的 9×3 格不可达装饰区；完整套件仍保留为 `forge_gantry_crane_decor.png`（可另作上层装饰带或切件使用）。
- **接入要点**：`forge_gantry_crane_9x3.png` 左上对齐 `(31×32, 3×32)`，置于角色/平台之后；若不需要右侧排风罩可只取左侧 ~8 格。

### 09 中继熔炉专属视差背景

- **原图**：`forge_09_bg_furnace_hall.jpg`（`1248×832`，3:2 满幅，无品红底）
- **切片**：`art/forge_bg_furnace_hall_40x18.png`（`1280×576`，房间 40×18 格 @32px 比例，裁切原图 `y=250..812`）与 `art/forge_bg_furnace_hall.png`（`624×416`，3:2 半幅）
- **色板**：烟蓝 `#2B3440`、炉火琥珀 `#E8A24A`、冷灰 `#4C5259`、铜 `#9C6238`
- **Gemini Prompt**：
```text
2D side-scroller pixel art parallax backdrop of a colossal East Ring relay furnace hall: bell-shaped furnace body with glowing amber seams, hanging chains, copper launder troughs, distant chimneys and smoke haze, clean pixel grid, flat parallax layer, no characters, no foreground platforms
```
- **QC**：钟形炉体 + 琥珀发光炉缝、环廊桁架、吊链、铜水槽与烟霭，无角色、无前景平台，不会与玩法层混淆；无文字水印。**修正**：新增 `forge_bg_furnace_hall_40x18.png`，按房间可视比例 40:18 裁切（原图 `y=250..812`：保留炉体穹顶、炉缝、两侧铜水槽与底部发光炉口），可直接 1:1 铺满 40×18 格房间或作视差底层。
- **接入要点**：`40x18` 版可直接贴满 1280×576 房间底图；若走共享 `ParallaxBackground2D` 分区背景，则用 3:2 版 `624×416` 作为 `Foundry` 分区叠加层，按高度适配后水平视差滚动。

---

## 修正记录（第二轮切图）

| 问题（首轮） | 修正结果 |
|---|---|
| 04 掩体内容 1.25:1，`64×51` 顶部留 13px 透明 | 改为纵向拉伸填满 `64×64`，与 2×2 格碰撞块对齐 |
| 02 连线帧烘入两端机器，缺纯电弧 | 新增 `forge_amber_link_arc_4f.png`（`384×80`，纯电弧条，无机器） |
| 06 台阶原图为 3 级，与 2×2 格块不符 | 改为裁取 2 级台阶（`x=204..470, y=396..692`）输出 `64×64` |
| 08 仅整套装饰件，缺 9×3 格天车块 | 新增 `forge_gantry_crane_9x3.png`（`288×96`，`y=0..498` 整宽） |
| 09 背景 3:2 与房间 40:18 不一致 | 新增 `forge_bg_furnace_hall_40x18.png`（`1280×576`，裁切 `y=250..812`） |

---

## 尚未完成的接线（待总集成）

- 美术加载走共享层：`Presentation/Art02.cs`（`Resources/Art/Sliced/...`）、`WorldPresenter.cs`、`ParallaxBackground2D.cs`（`V05/<area>_Far/_Near`）。这些脚本与 `Resources/`、`Main.unity` 属共享范围，本模块按 `docs/AGENT_KIT.md` 边界未改动。
- 因此当前 `Playtests/map-forge.zip` 仍使用共享程序化/主题素材（可正常游玩）；本目录只交付原图 + `art/` 去背切片 PNG + 上述锚点与帧序说明，接入后即可替换。建议接入位置与最小改动方案见 `REPORT.md` §7.2。
