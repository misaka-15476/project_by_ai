# `counterpoint`（三声部）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\counterpoint\art\`）。
> 全部 5 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环工业哥特 × 精密钟律像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#895447` 铁锈棕、`#C99A5B` 旧黄铜。
- **三声部识别色板**：
  - **第一声部（Voice I · `key20` / `lock34`）**：时序青 `#45D6CF`（暗态 `#1F5456`）
  - **第二声部（Voice II · `key25` / `lock35`）**：回响紫 `#A372F7`（暗态 `#3F2D63`）
  - **第三声部（Voice III · `key30` / `lock36`）**：熔炉琥珀 `#F2B45C`（暗态 `#5D4122`）
- **抠图底色规则**：全部 5 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 三声部组合状态灯（3 声部 × 熄灭/点亮）

- **输出文件**：`art/counterpoint_voice_triad_lamps.png`
- **尺寸规格**：`192×64`（横排 3 列 × 竖排 2 行，每格 `32×32`：上行熄灭态，下行点亮态；列依次为青 / 紫 / 琥珀）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：青 `#45D6CF`/`#1F5456`、紫 `#A372F7`/`#3F2D63`、琥珀 `#F2B45C`/`#5D4122`、旧铜灯座 `#C99A5B`、轮廓 `#10131F`
- **Gemini Prompt**：
```text
Pixel art sprite sheet (192x64 total, strict 3-column by 2-row grid of 32x32 tiles, no grid lines) of ornate East Ring brass wall signal lamps for a three-voice musical puzzle. Top row: unlit dim glass housings (#1F5456, #3F2D63, #5D4122). Bottom row: brightly glowing active lamps in cyan (#45D6CF), violet (#A372F7), and warm amber (#F2B45C) with crisp pixel bloom confined inside the brass frame (#C99A5B). Dark #10131F outer outline, NO letters, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：3 列颜色（青/紫/琥珀）与熄灭/点亮明暗差在缩小至 `32×32` 时仍一目了然。

---

## 2. 中音折桥与高音回廊镂空铜钢格栅（3 段）

- **输出文件**：`art/counterpoint_alto_treble_grates.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左端 / 中段 / 右端，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗钢梁 `#43536A`、亮顶沿 `#96B0C4`、铜质音阶铆钉 `#C99A5B`、轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left cap, center repeat, right cap) of sleek thin iron grate catwalks (#43536A) with delicate brass tuning-fork filigree and rivets (#C99A5B), razor-crisp bright walkable top edge (#96B0C4) strictly aligned along row 0, airy transparent lattice clearly signaling jump-through and drop-through behavior, dark #10131F outline, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：顶沿连续清晰，中空比例高，与底台厚实石砌一眼可区分。

---

## 3. 三重闸门 `R01` 实心过梁装饰（3 联）

- **输出文件**：`art/counterpoint_triple_gate_lintel.png`
- **尺寸规格**：`96×64`（对应 `x=34..36, R00..R01` 实心过梁结构，3 列闸口槽位）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铸铁框架 `#283449`、金属亮部 `#758599`、铜饰 `#C99A5B`、三色微灯槽 `#45D6CF` / `#A372F7` / `#F2B45C`
- **Gemini Prompt**：
```text
2D side-scroller pixel art architectural lintel block (96x64 total, 3 adjacent vertical gate slots side by side) in riveted dark blue-iron (#283449, #758599) and weathered brass (#C99A5B) designed to sit above three parallel sliding puzzle gates. Each of the 3 bays features a recessed vertical slot lip at the bottom edge and a tiny matching inlay gem strip in cyan (#45D6CF), violet (#A372F7), and amber (#F2B45C) from left to right. Crisp pixel grid, dark #10131F outline, NO text, NO anti-aliasing, solid flat #FF00FF magenta background outside the lintel.
```
- **质检要点**：底缘 3 个闸口槽严格按 `32px` 等分对齐 `lock34`、`lock35`、`lock36`。

---

## 4. 三板谐振纹章与声波脉冲（4 帧循环）

- **输出文件**：`art/counterpoint_resonator_glyphs.png`
- **尺寸规格**：`128×32`（横排 4 帧 × 1 行，每帧 `32×32`，无缝呼吸循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：中性银白亮芯 `#D9E9F2`、浅青晕 `#45D6CF`、深铜基座 `#895447`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (128x32 total, 4 equal 32x32 frames) of a subtle upward-pulsing acoustic resonance glyph ring emanating from a tiny bronze inlay disc (#895447), crisp pale silver-cyan pixel wave arcs (#D9E9F2, #45D6CF) expanding gently upward and fading cleanly in a seamless loop, minimal readable shape, NO text, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：设计为低饱和中性高亮，方便程序在运行时分别染成青/紫/琥珀以对应三块压板。

---

## 5. 双摆天井 → 东环熔炉 远景衔接剪影

- **输出文件**：`art/counterpoint_bg_archive_to_forge.png`
- **尺寸规格**：`512×320`（单张平铺视差远景剪影，左侧呼应 `pendulums` 钟摆井，右侧预告 `stage-3` 熔炉烟囱）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：远景雾蓝 `#2F4152`、冷铁塔 `#202B38`、微弱琥珀炉火 `#E6AD59`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax skyline silhouette (512x320) transitioning horizontally from LEFT to RIGHT: the left half shows tall gothic archive clocktower shafts and hanging pendulum arcs in cool muted slate-blue (#2F4152, #202B38), seamlessly shifting on the right half into industrial East Ring foundry smokestacks, riveted arches, and tiny distant warm amber furnace slit lights (#E6AD59). Flat low-contrast background layer, crisp pixel grid, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the skyline.
```
- **质检要点**：整体低对比度，不抢前景压板、三闸门与单向格栅的可读性。
