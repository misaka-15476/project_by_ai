# `stage-2`（双重因果 · 双环交叠）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\stage-2\art\`）。
> 全部 5 张均为**非阻塞增强素材**，现有工程已可完整游玩并通过 8/8 项 120Hz 自动化测试；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在深色底 `#141824` 下质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环冷雨石砌 × 工业哥特像素风（16-bit / 32-bit 手绘像素艺术，清晰硬边像素网格，无抗锯齿模糊，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#D8D6C9` 骨白、`#45D6CF` 时序青、`#DD534E` 敌对朱红、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **抠图底色规则**：全部 5 张素材均需叠加到现有场景，必须使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无雾化羽化边缘、无发光光晕溢色到品红底、无地面投影）。

---

## 1. 双锁闸门纹样门框（`s2-g1` / `s2-g2` 及出口预告 `sync`）

- **输出文件**：`art/stage_2_dual_lock_gate.png`
- **尺寸规格**：`128×128`（横排 2 帧 × 1 行，每帧 `64×128`：左帧闭锁暗态、右帧双锁青光开启态）
- **背景要求**：**纯 `#FF00FF` 品红底**（门框中间通道与镂空处也必须为纯 `#FF00FF`）
- **色板**：暗蓝铁 `#283449`、旧铜 `#9C7244`、时序青 `#45D6CF`、琥珀指示灯 `#E6AD59`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (128x128 total, 2 equal 64x128 frames side by side) of an ornate East Ring gothic industrial iron double-lock archway gate frame. At the top lintel are TWO interlocking circular clockwork lock emblems side by side representing dual causality (echo + runner). Frame 1 (left): heavy vertical dark iron bars closed, both lock emblems dimmed bronze (#9C7244). Frame 2 (right): bars retracted upward, both circular lock emblems lit crisp solid chrono cyan (#45D6CF) with tiny amber pilot dots (#E6AD59). Palette: #10131F dark outline, #283449 iron shadow, #43536A mid metal, #9C7244 aged brass. Crisp pixel grid, NO glowing halo bleeding onto background, NO anti-aliasing, NO text, NO characters, solid flat #FF00FF magenta background including open arch interiors.
```
- **质检要点**：两枚联锁圆环纹样必须在 `128px` 下依然清晰辨认，开启态青光不可向外羽化出紫边。

---

## 2. 中央实心观察交桥瓦片（`R07 28..36,7` 厚桥面）

- **输出文件**：`art/stage_2_central_bridge_tiles.png`
- **尺寸规格**：`128×64`（横排 4 段 × 1 行，每段 `32×64`：左端墩、中段 1、中段 2、右端墩；下 `32px` 为厚实防弹桥体，上 `32px` 为低矮装饰栏杆）
- **背景要求**：**纯 `#FF00FF` 品红底**（栏杆镂空处与桥体外围严格 `#FF00FF`）
- **色板**：冷雨石 `#354550`、金属中灰 `#43536A`、亮顶边 `#758599`、暗青苔 `#344643`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-tile horizontal pixel art bridge sheet (128x64 total, 4 equal 32x64 tiles in one row: left endcap, middle A, middle B, right endcap) for a heavy armored central observation overpass in East Ring industrial gothic style. Lower 32 pixels of each tile are thick solid riveted stone-and-iron girder masonry (#354550, #43536A, #344643 moss tint) clearly readable as bullet-blocking solid cover; upper 32 pixels feature a sleek wet iron walkable surface strictly aligned at y=32 (#758599 crisp highlight) with delicate thin wrought-iron waist-high railing posts behind it. NO borders, NO anti-aliasing, NO floor shadow, NO characters, solid flat #FF00FF magenta background around and behind railing openings.
```
- **质检要点**：`y=32` 水平行走面必须严格对齐跨 4 段无缝衔接，厚重下半部与薄单向木/铁踏台形成鲜明视觉区分。

---

## 3. 双环铜制压板（`s2-p1` / `s2-p2`，2 格宽）

- **输出文件**：`art/stage_2_echo_plate_sheet.png`
- **尺寸规格**：`128×32`（横排 2 帧 × 1 行，每帧 `64×32`：左帧弹起未踩、右帧下压激活）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：深铁底座 `#191F30`、铜边 `#895447`、未激活面 `#43536A`、激活青条 `#45D6CF`、轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (128x32 total, 2 equal 64x32 frames) of a wide two-tile heavy industrial brass-and-iron pressure plate mounted flush on the bottom edge. Frame 1 (left): plate raised slightly above its socket, dull steel top (#43536A), bronze corner bolts (#895447), dark iron housing (#191F30). Frame 2 (right): plate depressed firmly into the housing with a crisp horizontal glowing indicator strip in chrono cyan (#45D6CF) and tiny dual-ring notch motif in the center. Bottom-aligned, crisp pixel grid, NO soft outer glow halo, NO anti-aliasing, NO text, solid flat #FF00FF magenta background.
```
- **质检要点**：未激活/激活高低差明显（至少 `3~4px`），底部严格齐平地面行 `y=31`。

---

## 4. 错相掩体石垛与高炮实心炮座

- **输出文件**：`art/stage_2_stagger_covers.png`
- **尺寸规格**：`128×64`（左 `32×64` 为两格高石垛掩体 `(24,13..14)` / `(35,13..14)`；右 `96×64` 为三格宽重型悬臂钢石炮座 `(51..53,10)`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：灰岩 `#5A6570`、受光顶边 `#8FA1B0`、旧铜铆钉 `#9C7244`、焦痕 `#2D2322`、暗蓝铁 `#283449`
- **Gemini Prompt**：
```text
Pixel art prop sheet (128x64 total) with two separate East Ring industrial gothic stone-and-iron structures on one row: LEFT side (0..31px, 32x64) is a sturdy waist-to-head-high stone parapet cover block with dark brass corner plates (#9C7244), gray ashlar stone (#5A6570), bright top lip (#8FA1B0), and small scorch chips (#2D2322) on both vertical faces. RIGHT side (32..127px, 96x64) is a heavy three-tile cantilevered stone-and-iron turret pedestal ledge anchored on its right edge with thick diagonal steel bracing brackets (#283449) underneath to visually shield the plate zone below. Dark outline (#10131F), crisp pixel grid, NO shadows, NO anti-aliasing, NO characters, solid flat #FF00FF magenta background.
```
- **质检要点**：左右两件之间保持明确像素间隙，右侧炮座底部斜撑结构朝向右边墙体（`x=54` 门楣墙）。

---

## 5. 双环交叠与 `sync` 远景剪影背景层

- **输出文件**：`art/stage_2_bg_dual_rings.png`
- **尺寸规格**：`640×384`（单张视差远景剪影，置于全房后景）
- **背景要求**：**纯 `#FF00FF` 品红底**（圆环内部镂空与外围全部纯 `#FF00FF`）
- **色板**：雾蓝灰 `#4A606E`、冷雨石 `#354550`、微青钟环 `#3B7E84`、琥珀点灯 `#E0B46C`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (640x384) of TWO massive interlocking giant clockwork brass-and-iron rings suspended behind rainy East Ring gothic aqueduct arches and distant lockhouse towers, muted slate blue-gray tones (#4A606E, #354550) with subtle muted cyan rim accents (#3B7E84) tracing where the two rings overlap, and a few tiny distant amber watchtower pinpoints (#E0B46C). Flat silhouette layer expressing dual causality and previewing a twin-lock chamber ahead. Crisp pixel grid, NO sky gradient, NO anti-aliasing, NO text, NO characters, solid flat #FF00FF magenta background around and inside the hollow ring openings.
```
- **质检要点**：两枚巨大交叠圆环构成一眼可读的「双重因果」视觉母题，镂空部分严格保持纯 `#FF00FF`。
