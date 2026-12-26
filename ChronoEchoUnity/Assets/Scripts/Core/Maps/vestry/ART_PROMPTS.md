# `vestry`（钟鸣前厅 · 环钟前厅）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\vestry\art\`）。
> 全部 4 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环圣堂 × 黄铜钟鸣工业像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房圣堂/钟铜变体**：朝圣青石 `#465363`、受光石棱 `#9BAAB8`、旧黄铜 `#B88A47`、钟鸣亮金 `#F2C97D`、暗青穹顶 `#242E3D`、深影铜锈 `#593E2F`。
- **抠图底色规则**：全部 4 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 祈祷石碑双弹掩体墩（`#(59, 10..11)` 无伤观察槽石碑）

- **输出文件**：`art/vestry_prayer_pillar.png`
- **尺寸规格**：`32×64`（单张两格高竖立实心石碑）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：朝圣青石 `#465363`、受光石棱 `#9BAAB8`、旧黄铜 `#B88A47`、深影铜锈 `#593E2F`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art weathered East Ring sanctum prayer pillar cover block (32x64 single vertical prop, 1 tile wide by 2 tiles tall) with chamfered stone cap (#9BAAB8), fluted blue-gray pilgrim stone body (#465363), an inlaid oxidized brass bell-ring emblem and bolt bands (#B88A47, #593E2F), subtle chip marks suggesting blocked shots on the right face, dark outer outline (#10131F), sturdy solid silhouette clearly readable as dual-projectile cover, NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：厚重竖立石碑轮廓，明显高于站立角色，一眼表达可同时挡住右侧 `bell` 大弹与 `watch` 高处斜射。

---

## 2. 钟舌顶台与中继回廊铜铁格栅（3 段单向台）

- **输出文件**：`art/vestry_bell_grate_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：金属中间色 `#43536A`、受光顶边 `#9BAAB8`、旧黄铜 `#B88A47`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of ornate dark-iron and brushed brass sanctum bell-loft grates (#43536A, #B88A47) with subtle vertical bell-cord eyelets and riveted diamond trusswork underneath, crisp bright walkable top edge (#9BAAB8) strictly aligned along the very top row, clear airy silhouette readable as jump-through/drop-through cathedral catwalks, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：用于强化祷席凹槽 `R14`、钟舌顶台 `R07` 与中继回廊 `R10` 的可上穿/下穿单向台语义，并与实心 `Copper` 室底形成清晰材质反差。

---

## 3. 大号钟弹铜环循环帧（强化 `bell` `r=9` 与普通弹区分）

- **输出文件**：`art/vestry_bell_orb_ring.png`
- **尺寸规格**：`96×24`（横排 4 帧 × 1 行，每帧 `24×24`，无缝脉冲共振循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：钟鸣亮金 `#F2C97D`、旧黄铜 `#B88A47`、时序青 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (96x24 total, 4 equal 24x24 frames) of a large resonant golden-brass bell shock-ring projectile (#F2C97D, #B88A47) centered in each frame, pulsing outward with a crisp inner chrono-cyan harmonic arc (#45D6CF) clearly distinguishable from small ordinary bullets, seamless looping animation, dark crisp outer rim (#10131F), NO soft glow halo, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：直径显著大于普通 `5px` 子弹，内嵌青色共振弧直观提示「可挥刀弹反」。

---

## 4. 出口圣堂穹顶远景剪影（预告 `stage-4` 东环圣堂）

- **输出文件**：`art/vestry_bg_sanctum_dome.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=68..88` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：暗青穹顶 `#242E3D`、工业暗蓝 `#283449`、旧黄铜 `#B88A47`、琥珀灯 `#E6AD59`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of the monumental East Ring clockwork sanctum dome (#242E3D, #283449) with a massive hanging brass bell silhouette, arched cathedral ribs, four slender vertical copper return conduits (#B88A47) and tiny warm amber sanctuary lanterns (#E6AD59), clean crisp pixel grid, flat low-contrast distant skyline layer hinting at the final boss cathedral ahead, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the silhouette.
```
- **质检要点**：大钟穹顶与四根垂直供铜管剪影呼应 `vestry` 出口处的四根回流管与下一房 `stage-4`（东环圣堂）。
