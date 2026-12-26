# `red-shift`（余烬围场）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\red-shift\art\`）。
> 全部 6 张均为**非阻塞增强素材**，现有工程（`Foundry_Far` / `Foundry_Near` / `Hammer_Guard` / `Relay_Warden` / `M1_Cage`）已可完整游玩与验证；生成后交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环熔炉铸造区工业像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房余烬熔炉变体**：炉渣暗铁 `#2B2528`、铸铁灰 `#4A4346`、旧铜铆钉 `#A87B49`、余烬橙红 `#C85A32`、炽黄炉芯 `#F2B45C`、受热青钢 `#5E7180`。
- **抠图底色规则**：全部 6 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影、无格线）。

---

## 1. 中央余烬炉芯机械背板

- **输出文件**：`art/redshift_furnace_core_bg.png`
- **尺寸规格**：`512×320`（单张中景结构背板，挂载于 `x=18..30` 炉芯后方）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：炉渣暗铁 `#2B2528`、铸铁灰 `#4A4346`、旧铜 `#A87B49`、余烬橙 `#C85A32`、炽黄 `#F2B45C`
- **Gemini Prompt**：
```text
2D side-scroller pixel art industrial furnace core backdrop prop (512x320) for an East Ring foundry combat arena, symmetrical heavy riveted cast-iron crucible cylinder (#2B2528, #4A4346) wrapped in weathered copper steam pipes (#A87B49) with a recessed glowing ember grate slit emitting warm orange-amber heat (#C85A32, #F2B45C), flat low-contrast architectural detail so foreground characters pop cleanly, crisp hand-crafted pixel grid, NO characters, NO text, NO anti-aliasing, NO outer glow spilling onto the background, solid flat #FF00FF magenta background.
```
- **质检要点**：中景对比度控制在前景守卫/中继灯之下，不遮蔽 `relay(25,7)` 激光预警线可读性。

---

## 2. 炉芯双翼折流铁盾装饰（左右 2 段）

- **输出文件**：`art/redshift_deflector_wings.png`
- **尺寸规格**：`128×64`（横排 2 段 × 1 行，每段 `64×64`：左折流翼 / 右折流翼，适配 `y=9` 的两处 `2×1` 实心 `#` 折流墩 `(19..20,9)` 与 `(28..29,9)`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铸铁灰 `#4A4346`、受热青钢 `#5E7180`、旧铜铆钉 `#A87B49`、余烬反光 `#C85A32`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-tile horizontal pixel art architectural blast shield sheet (128x64 total, 2 equal 64x64 tiles: left angled deflector wing sloping down-left, right angled deflector wing sloping down-right) made of thick bolted foundry iron plates (#4A4346, #5E7180) with copper corner brackets (#A87B49), scorched orange rim wear facing inward (#C85A32), and crisp heavy dark outline (#10131F) visually reading as solid bulletproof cover hovering above an open corridor, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：硬朗厚重轮廓，让玩家一眼识别「可挡住中继灯射线、底部 `y=10..11` 可穿行」。

---

## 3. 弹簧避震单向跳台（3 段）

- **输出文件**：`art/redshift_shock_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左端 / 中段 / 右端，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：受热青钢 `#5E7180`、琥珀亮沿 `#E6AD59`、旧铜减震簧 `#A87B49`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left cap, center span, right cap) of thin industrial shock-absorbing iron grate decks (#5E7180) with small visible coiled copper leaf-spring dampers (#A87B49) tucked beneath the rim and a crisp bright amber-lit walkable top line (#E6AD59) strictly aligned along the very top pixel row, airy open underside silhouette showing players can jump up through or drop down through them to dodge ground shockwaves, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：与厚实 `#` 折流墩形成强烈语义反差，突出 `y=10` 避震跳台「可越重锤震波、可下穿」属性。

---

## 4. 外环换边悬索钢桥（3 段）

- **输出文件**：`art/redshift_ring_bridge.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左端 / 中段 / 右端，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：工业暗蓝 `#283449`、金属亮部 `#758599`、时序青标线 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art high catwalk one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of slender riveted steel lattice bypass bridge decking (#283449, #758599) with a thin cool chrono-cyan top rail highlight (#45D6CF) strictly along the very top edge and delicate truss cutouts below, light crisp silhouette clearly reading as an upper outer-ring bypass route distinct from lower amber shock platforms, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：用冷青高光区分 `y=5/6` 外环换边桥与 `y=10` 暖琥珀避震台，形成双层路径色彩引导。

---

## 5. 炉膛热浪排气口循环帧（4 帧）

- **输出文件**：`art/redshift_ember_vent.png`
- **尺寸规格**：`128×32`（横排 4 帧 × 1 行，每帧 `32×32`，无缝循环向上飘散）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：炉渣暗铁 `#2B2528`、余烬橙红 `#C85A32`、炽黄火星 `#F2B45C`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (128x32 total, 4 equal 32x32 frames) of a small riveted cast-iron floor exhaust grate (#2B2528) venting sparse looping upward-drifting orange ember sparks and tiny heat wisps (#C85A32, #F2B45C), subtle ambient foundry hazard-free decoration, crisp pixel grid, NO smoke gradient halo, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：稀疏克制，纯氛围装饰，不可伪装成尖刺或可伤害火焰陷阱。

---

## 6. 出口远景螺旋轨塔剪影（预告 `stage-5`）

- **输出文件**：`art/redshift_exit_corridor_silhouette.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=36..46` 外侧，预告 `stage-5` 时序回廊）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：冷钢雾蓝 `#283449`、`#43536A`、微亮时序青轨灯 `#45D6CF`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of the East Ring spiral rail tower ahead, featuring ascending curved steel guide tracks, tall vertical scaffolding piers, and a few tiny cool chrono-cyan signal beacons (#45D6CF) set into muted low-contrast blue-gray iron (#283449, #43536A), visually transitioning away from warm foundry tones toward a cooler temporal corridor, crisp pixel grid, NO characters, NO sky gradient, NO anti-aliasing, solid flat #FF00FF magenta background behind the silhouette.
```
- **质检要点**：低对比度冷色调，与左/中炉芯暖余烬形成冷暖过渡，自然预告下一房 `stage-5`。
