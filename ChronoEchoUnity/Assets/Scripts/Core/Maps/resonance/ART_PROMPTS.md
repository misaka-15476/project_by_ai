# `resonance`（回钟礼仪）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\resonance\art\`）。
> 全部 4 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环圣堂冷雨黑曜石 × 古铜钟仪像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房圣堂青铜/石砌变体**：冷灰圣堂石 `#3B4957`、石沿受光 `#8FA4B5`、暗青铜 `#6D5438`、亮铜沿 `#C99D5B`、微青声纹 `#9ADBD8`。
- **抠图底色规则**：全部 4 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 低石读拍讲台装饰（1 格掩体 `#(15,11)`）

- **输出文件**：`art/resonance_stone_lectern.png`
- **尺寸规格**：`32×32`（单格 `1×1`，严格对齐实体 `#` 碰撞体）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：冷灰石 `#3B4957`、石沿受光 `#8FA4B5`、暗青铜 `#6D5438`、旧铜嵌条 `#C99D5B`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
Single 32x32 pixel art carved stone cathedral lectern / low acoustic parapet block for a 2D side-scroller, thick sturdy silhouette matching a solid 1x1 tile, weathered cold slate masonry (#3B4957) with crisp lit top edge (#8FA4B5), inlaid dark bronze bell emblem (#6D5438, #C99D5B) and subtle vertical rainwater stain, crisp dark outline (#10131F), East Ring industrial gothic aesthetic, NO anti-aliasing, NO border, solid flat #FF00FF magenta background.
```
- **质检要点**：轮廓厚实稳重，明显区别于轻透单向台 `=`，让玩家一眼识别为可挡弹的实体掩体。

---

## 2. 悬吊东环青铜共鸣钟（4 帧轻震）

- **输出文件**：`art/resonance_hanging_bell.png`
- **尺寸规格**：`256×96`（横排 4 帧 × 1 行，每帧 `64×96`，无缝轻摆/共鸣循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗青铜 `#6D5438`、亮铜沿 `#C99D5B`、时序青铭纹 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (256x96 total, 4 equal 64x96 frames) of a tall ornate East Ring sanctuary bronze resonance bell suspended from a riveted iron chain at the top center, subtly ringing and vibrating across the 4 frames with faint glowing cyan chime runes (#45D6CF) pulsing along the rim (#C99D5B, #6D5438), crisp hand-crafted pixel grid, NO characters, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：低对比度挂载于中景上空（`R01..R04`），强化「回钟礼仪」空间地标而不遮挡弹幕轨迹。

---

## 3. 圣堂单向声栅台（3 段）

- **输出文件**：`art/resonance_chime_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，左端 / 中段 / 右端，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：工业暗钢 `#43536A`、亮顶沿 `#9ADBD8`、旧铜铆钉 `#A87B49`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of thin ornate cathedral iron acoustic grating platforms (#43536A) with tiny vertical resonance rods and weathered brass rivets (#A87B49), crisp pale cyan-lit walkable top edge (#9ADBD8) strictly aligned along the top row, airy transparent silhouette clearly showing players can jump up through or drop down through them, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：顶沿对齐清晰明亮，强化 `R06 / R08 / R09` 三层单向台的换层与下穿语义。

---

## 4. 出口远景东环圣堂拱门剪影（预告 `stage-4`）

- **输出文件**：`art/resonance_bg_sanctum_gate.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于东端 `x=44..54` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：深靛灰 `#242F3D`、圣堂柱影 `#344457`、琥珀烛辉 `#E6AD59`、微青光缝 `#45D6CF`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of a monumental East Ring gothic cathedral inner sanctum arch gate flanked by tall ribbed columns, a great rose-window gear frame, subtle warm amber sanctuary candle slits (#E6AD59) and a thin vertical cyan seam light (#45D6CF) inside the dark blue-slate structure (#242F3D, #344457), flat low-contrast distant layer, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the silhouette.
```
- **质检要点**：平实低对比度轮廓，引导玩家在三响达成后向东踏入 `stage-4`（东环圣堂 · 东环执鸣）。
