# `canal`（暗渠泵站 · 竖井环泵）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\canal\art\`）。
> 全部 4 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环暗渠工业 × 黄铜管线像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房湿钢/水压变体**：湿钢 `#5A6E7D`、亮顶沿 `#A3BDCE`、黄铜铆钉 `#B5844A`、混凝土青灰 `#4A5966`、暗水痕 `#2B4652`、高压白沫 `#C4E0E8`、锈铁喷嘴 `#704E38`。
- **抠图底色规则**：全部 4 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 竖井双侧检修格栅与防滑爬梯装饰（3 段）

- **输出文件**：`art/canal_shaft_grate_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：湿钢 `#5A6E7D`、亮顶沿 `#A3BDCE`、黄铜铆钉 `#B5844A`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of wet industrial iron pump-shaft grate platforms (#5A6E7D) with compact vertical maintenance ladder brackets and weathered brass rivets (#B5844A), crisp bright walkable top edge (#A3BDCE) strictly aligned along the very top row, clear airy silhouette readable as drop-through/jump-through shaft grates, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：强化竖井双侧 `R14`/`R16` 可上下往返、不困底的视觉语义。

---

## 2. 底层阀坑实心挡水掩体墩（`#(19,17)` 掩体）

- **输出文件**：`art/canal_flood_baffle_block.png`
- **尺寸规格**：`32×32`（单张方块）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：混凝土青灰 `#4A5966`、受光顶边 `#8FA4B2`、暗水痕 `#2B4652`、旧铜钉 `#B5844A`
- **Gemini Prompt**：
```text
2D side-view pixel art reinforced concrete flood-baffle cover block (32x32 single tile) with chamfered top edge, crisp lit top highlight (#8FA4B2), weathered blue-gray concrete body (#4A5966), bolted brass reinforcement plate (#B5844A), and dark damp waterline stains (#2B4652) along its lower third, dark outer outline (#10131F), solid sturdy silhouette clearly readable as bullet cover, NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：厚重实心感，明确表达能挡住右侧 `sluice-watch(28,15)` 的低平炮线。

---

## 3. 暗渠水压泄洪喷口循环帧（4 帧）

- **输出文件**：`art/canal_sluice_jet.png`
- **尺寸规格**：`128×32`（横排 4 帧 × 1 行，每帧 `32×32`，无缝向右喷涌循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗渠水 `#2B4B59`、高压白沫 `#C4E0E8`、锈铁喷嘴 `#704E38`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (128x32 total, 4 equal 32x32 frames) of pressurized rainwater (#2B4B59) jetting forcefully RIGHTWARD from a riveted cast-iron sluice pipe nozzle (#704E38) on the left with crisp pale cyan foam spray (#C4E0E8), seamless looping animation reinforcing water pressure direction toward the east exit, crisp pixel grid, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background around the jet.
```
- **质检要点**：高压水柱轮廓利落、向右喷射，用于强化 `R08` 管桥与东向出水语义。

---

## 4. 出口远景雨幕屋脊剪影（预告 `roofs`）

- **输出文件**：`art/canal_bg_roofs_silhouette.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=76..96` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：雾蓝灰 `#3C515E`、湿瓦暗檐 `#26333D`、暖窗灯 `#E6B86E`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of rain-slicked East Ring sawtooth slate rooftops (#26333D, #3C515E) with brick chimneys, slender iron zipline pylons and tiny warm amber attic windows (#E6B86E), clean crisp pixel grid, flat low-contrast distant skyline layer hinting at the next rooftop district, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the rooftops.
```
- **质检要点**：锯齿状屋脊轮廓鲜明，清晰预告下一房 `roofs`（雨幕屋脊）。
