# `skyline`（失重天桥 · Zero-G Skybridge）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\skyline\art\`）。
> 全部 5 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环高空悬桥 × 失重铜钢梁 × 时序紫环像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房高空失重/紫环变体**：高空冷钢 `#516478`、高光棱边 `#A8C4D8`、失重青芯 `#45D6CF`、时序紫 `#B36BFF`、干扰脉冲亮紫 `#E0B8FF`、断缆深铁 `#26303D`。
- **抠图底色规则**：全部 5 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 起飞梁与起飞墩厚重结构件（3 段）

- **输出文件**：`art/skyline_launch_beam_trim.png`
- **尺寸规格**：`192×64`（横排 3 段 × 1 行，每段 `64×64`：左端承重帽 / 中段桁架 / 右端起跳沿）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：高空冷钢 `#516478`、工业暗蓝 `#283449`、旧铜铆钉 `#A87B49`、时序青标线 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art solid structural beam trim sheet (192x64 total, 3 equal 64x64 tiles: left riveted end-cap, center cross-braced steel girder, right angled launch lip with small upward cyan chevron strip #45D6CF) for a high-altitude skybridge launch pier in an industrial gothic world, weathered dark blue steel (#283449, #516478), brass bolts (#A87B49), thick unmistakable solid silhouette, dark outer outline (#10131F), crisp pixel grid, NO borders, NO anti-aliasing, NO text, solid flat #FF00FF magenta background.
```
- **质检要点**：厚重实心感鲜明，能一眼区分实心 `#` 起飞梁（`R04(18..24)`、`R09..R11(31..33)`）与单向悬台 `=`。

---

## 2. 失重悬台单向格栅板（3 段）

- **输出文件**：`art/skyline_suspended_deck.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：高空冷钢 `#516478`、高光棱边 `#A8C4D8`、失重青芯 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way floating skybridge grate platform sheet (96x32 total, 3 equal 32x32 tiles: left cap, center deck, right cap) of very thin perforated iron grating (#516478) with a bright crisp walkable top edge (#A8C4D8) strictly aligned along the very top pixel row, tiny glowing cyan stabilizer diodes (#45D6CF) tucked underneath, airy lightweight silhouette showing players can jump up through or drop down through them, NO borders, NO anti-aliasing, NO text, solid flat #FF00FF magenta background.
```
- **质检要点**：顶沿连续清晰，延续 `mirror` 来路的单向格栅语言并加入轻微失重青光。

---

## 3. 时序干扰圈边界脉冲循环帧（4 帧）

- **输出文件**：`art/skyline_jammer_ring_pulse.png`
- **尺寸规格**：`256×64`（横排 4 帧 × 1 行，每帧 `64×64`，无缝循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：时序紫 `#B36BFF`、干扰脉冲亮紫 `#E0B8FF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art VFX sprite sheet (256x64 total, 4 equal 64x64 frames) showing a segmented circular dashed temporal interference warning ring pulsing smoothly outward and brightening, crisp pixel-stepped circular arcs in echo violet (#B36BFF) with bright lavender peak dashes (#E0B8FF), hollow empty center strictly flat #FF00FF, seamless looping animation meant to visualize a drone jamming radius boundary, crisp hand-crafted pixel grid, NO glow blur, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：无模糊羽化（硬像素虚线弧），以便在跳跃前清晰标示 `dojo-drone` 干扰圈边界。

---

## 4. 断桥残缆锚点组件（2 段）

- **输出文件**：`art/skyline_broken_bridge_cables.png`
- **尺寸规格**：`128×64`（横排 2 段 × 1 行，每段 `64×64`：左断口残缆 / 右断口残缆）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：断缆深铁 `#26303D`、金属中间色 `#43536A`、铁锈棕 `#895447`、琥珀警示灯 `#E6AD59`
- **Gemini Prompt**：
```text
2-tile horizontal pixel art architectural prop sheet (128x64 total, 2 equal 64x64 tiles: left broken bridge pylon edge with snapped suspension cables hanging rightward, right broken bridge pylon edge with snapped cables hanging leftward) in industrial gothic steel (#26303D, #43536A) with subtle rust accents (#895447) and one tiny amber hazard beacon bulb (#E6AD59), clear visual framing of a severed skybridge gap, crisp pixel grid, NO borders, NO anti-aliasing, NO text, solid flat #FF00FF magenta background.
```
- **质检要点**：分别挂于断崖缺口（`x=34..39`、`x=69..73`）两侧，增强"断崖接力 / 复接断桥"叙事读感。

---

## 5. 出口远景长枪阶庭剪影（预告 `stairs`）

- **输出文件**：`art/skyline_bg_stairs_silhouette.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=80..96` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：雾蓝灰 `#3C515E`、暗铁圣阶 `#283640`、琥珀长明灯 `#E6AD59`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of an East Ring monumental ascending sanctuary staircase courtyard (the "Spear Stairs") with grand stepped stone terraces, tall narrow bell-tower spires, vertical iron spear-railings and tiny glowing warm amber brazier dots (#E6AD59) set into low-contrast cool misty blue-gray stone (#3C515E, #283640), clean crisp pixel grid, flat distant layer, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the skyline.
```
- **质检要点**：阶梯向右上方逐级抬升，低对比度不抢前景 `safe81` 与唯一出口 `G(92,11)` 可读性。
