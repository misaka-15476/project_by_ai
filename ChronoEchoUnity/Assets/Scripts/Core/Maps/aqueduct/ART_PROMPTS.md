# `aqueduct`（雨巷引水桥 · 双拱过水桥）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\aqueduct\art\`）。
> 全部 4 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环冷雨石砌 × 铜管工业像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房潮湿石拱/暗渠水变体**：冷湿青岩 `#465562`、拱沿受光 `#869BAA`、深青苔 `#2F4240`、暗渠水 `#2B4B59`、白沫 `#B6D6DF`、铁锈口 `#6C4E3A`。
- **抠图底色规则**：全部 4 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 双拱砖石桥腹内衬与拱券边（3 段）

- **输出文件**：`art/aqueduct_arch_trim.png`
- **尺寸规格**：`192×64`（横排 3 段 × 1 行，每段 `64×64`：左拱腋 / 拱顶 / 右拱腋）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：冷湿青岩 `#465562`、拱沿受光 `#869BAA`、深青苔 `#2F4240`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art architectural trim sheet (192x64 total, 3 equal 64x64 tiles: left arch spandrel curving up-right, center flat arch keystone underside, right arch spandrel curving down-right) for a weathered stone aqueduct bridge underside, curved masonry voussoirs (#465562), crisp lit inner rim (#869BAA), damp moss seams (#2F4240) and subtle tiny vertical rain drips, dark crisp outer outline (#10131F), East Ring industrial gothic palette, NO grid lines, NO anti-aliasing, solid flat #FF00FF magenta background in the empty arch opening below.
```
- **质检要点**：3 段拼合后应能无缝组成 `R07..R08` 双拱桥腹曲线，下方拱洞必须是纯 `#FF00FF`。

---

## 2. 东向水流与排水口循环帧（4 帧）

- **输出文件**：`art/aqueduct_culvert_water.png`
- **尺寸规格**：`128×32`（横排 4 帧 × 1 行，每帧 `32×32`，无缝向右流动循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗渠水 `#2B4B59`、白沫 `#B6D6DF`、铁锈口 `#6C4E3A`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (128x32 total, 4 equal 32x32 frames) of cool dark rainwater (#2B4B59) flowing steadily RIGHTWARD with crisp pale cyan foam streaks (#B6D6DF) out of a riveted rusted iron culvert lip (#6C4E3A) on the left edge, seamless looping animation guiding the player's eye to the right, crisp hand-crafted pixel grid, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background above and below the water stream.
```
- **质检要点**：水流方向明确**向右**（指向下游 `canal` 暗渠泵站）。

---

## 3. 下游回梯湿铁钢格栅装饰（3 段）

- **输出文件**：`art/aqueduct_grate_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：湿钢板 `#5C7080`、亮顶沿 `#9DB7C9`、旧铜铆钉 `#A87B49`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of thin wet iron grate return platforms (#5C7080) with subtle small side ladder brackets and weathered brass rivets (#A87B49), bright crisp walkable top edge (#9DB7C9) strictly aligned along the very top row, clear airy silhouette showing players can jump up through or drop down through them, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：强化 `(29..33)` 与 `(50..57)` 可上可下的单向回梯语义，与厚实石桥体区分鲜明。

---

## 4. 出口远景暗渠泵站剪影（预告 `canal`）

- **输出文件**：`art/aqueduct_bg_pumpstation_silhouette.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=48..64` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：雾蓝灰 `#3C515E`、暗铁泵楼 `#283640`、琥珀窗灯 `#E6B86E`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of an East Ring underground canal pump station complex with tall riveted iron vertical pipes, a large arched waterwheel housing, sloped slate roofs, and tiny glowing warm amber grate windows (#E6B86E) set into muted misty blue-gray steel (#3C515E, #283640), clean crisp pixel grid, flat low-contrast distant layer, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the skyline.
```
- **质检要点**：建筑轮廓平实、低对比度，不抢前景闸门 `lock` 与出口 `G(60,11)` 的可读性。
