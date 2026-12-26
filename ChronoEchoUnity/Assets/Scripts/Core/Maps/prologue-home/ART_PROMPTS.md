# `prologue-home`（东渠阁楼 · 九十九度）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\prologue-home\art\`）。
> 全部 5 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板（来自 `docs/ASTRA_ART_AND_UNITY_BLUEPRINT.md`）**：
  - 最深轮廓 `#10131F` / 深层阴影 `#191F30` / 工业暗蓝 `#283449` / 金属中间色 `#43536A` / 金属亮部 `#758599`
  - 骨白 `#D8D6C9` / 时序青 `#45D6CF` / 铁锈棕 `#895447` / 琥珀灯 `#E6AD59`
- **本房暖灰木石 × 青雨夜窗变体**：暖煤灰 `#2B2523`、旧杉木 `#5B4435`、旧松木 `#7E5E43`、麻绳 `#C7B08A`、窗外青雨灰 `#4D6673`、微亮灯晕 `#E8B86B`。
- **抠图底色规则**：精灵/道具/瓦片必须使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无光晕溢到品红底、无地面阴影）；全幅室内背景图不使用 `#FF00FF`。

---

## 1. 阁楼室内远景背景（含东窗与远处引水桥剪影）

- **输出文件**：`art/prologue_home_bg_attic.png`
- **尺寸规格**：`1536×448`（对应 48×14 格 × 32px，单张全幅背景，无网格切分）
- **背景要求**：**完整不透明室内背景**（不要使用 `#FF00FF`）
- **色板**：`#2B2523`、`#5B4435`、`#4D6673`、`#E8B86B`、`#191F30`、`#758599`
- **Gemini Prompt**：
```text
2D side-scroller pixel art attic interior background for an indie action-platformer game (1536x448 aspect ratio, wide horizontal room), weathered dark timber rafters and wooden wall planks in warm muted charcoal and aged cedar (#2B2523, #5B4435), small coal stove wall alcove on the left side, tall open gable window on the right half revealing a distant weathered stone double-arch aqueduct bridge silhouetted in cool cyan-blue rain mist (#4D6673), warm amber lantern glow (#E8B86B) contrasting gently with cool rainy night outside, crisp hand-crafted 16-bit/32-bit pixel grid, flat low-saturation environmental storytelling, NO characters, NO UI, NO text, NO watermark.
```
- **质检要点**：左侧炉灶壁龛位置应能呼应 `Kettle(10,12)`；右侧东窗应避开实心墙遮挡、能清楚看到远处双拱引水桥预告。

---

## 2. 药锅白汽循环序列（4 帧）

- **输出文件**：`art/prologue_home_kettle_steam.png`
- **尺寸规格**：`128×64`（横排 4 帧 × 1 行，每帧 `32×64`）
- **背景要求**：**纯 `#FF00FF` 品红底**（严格抠图用）
- **色板**：乳白汽 `#E9E3D5`、淡灰过渡 `#B8B4AC`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (128x64 total, 4 equal columns of 32x64 each) of gentle curling white boiling kettle steam rising vertically, seamless animation loop, soft stepped pixel silhouette in warm off-white (#E9E3D5) and pale gray (#B8B4AC), centered horizontally in each 32x64 frame with clear padding between frames, crisp pixel grid, ZERO anti-aliasing fringe, NO borders or grid lines, solid flat #FF00FF magenta background.
```
- **质检要点**：4 帧底部起点对齐，用于挂载在 `Kettle(10,12)` 上方引导视线。

---

## 3. 晾衣梯与旧木搁板（替代通用 `=` 单向台）

- **输出文件**：`art/prologue_home_wood_platforms.png`
- **尺寸规格**：`128×32`（横排 4 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：旧松木 `#7E5E43`、麻绳 `#C7B08A`、阴面 `#463226`、亮顶沿 `#B5936F`
- **Gemini Prompt**：
```text
4-tile horizontal pixel art one-way platform sheet (128x32 total, 4 equal 32x32 tiles in one row: left end, middle plank, middle plank with rope knot, right end), weathered wooden attic drying rack shelves and thin timber ledges (#7E5E43, #463226) with neatly tied hemp rope (#C7B08A) and small folded pale cloths hanging slightly underneath, crisp bright top walking edge aligned to the top of each tile so players immediately recognize walkable one-way platforms, NO grid lines, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：顶沿像素必须齐平、亮度高于板身，与实心墙体明显区分。

---

## 4. 窗台乳牙盒道具（静置 / 微光 2 帧）

- **输出文件**：`art/prologue_home_toothbox.png`
- **尺寸规格**：`64×32`（横排 2 帧 × 1 行，每帧 `32×32`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：象牙白 `#EAE0C8`、暗铜扣 `#9B6E3C`、微光 `#FFE09E`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (64x32 total, 2 equal 32x32 frames) of a tiny vintage porcelain keepsake tin box for milk teeth resting flat on the bottom edge, ivory porcelain lid (#EAE0C8), muted brass clasp (#9B6E3C), dark pixel outline (#10131F), frame 1 idle, frame 2 with a subtle tiny warm gold sparkle glint (#FFE09E) on the corner, crisp pixel art, NO anti-aliasing, NO borders, solid flat #FF00FF magenta background.
```
- **质检要点**：底部对齐在 `(33,5)` 窗台，可选拾取物，视觉要柔和温馨而非敌对红光。

---

## 5. 病榻与床边矮凳装饰

- **输出文件**：`art/prologue_home_bed_and_stool.png`
- **尺寸规格**：`128×64`（左侧 `96×64` 为病榻与棉被，右侧 `32×64` 底部为 `32×32` 踏脚矮凳，中间留出纯 `#FF00FF` 间距）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：褪色靛蓝被 `#3F5068`、麻布 `#D3C7B0`、旧橡木 `#6A4B34`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art prop sheet (128x64 total): on the left side a cozy weathered wooden sickbed (around 90x48) with folded faded indigo quilt (#3F5068) and pale linen pillow (#D3C7B0), on the right side separated by clear empty margin a matching small wooden step stool (around 28x20), aged oak frame (#6A4B34), crisp dark outline (#10131F), warm muted East Ring domestic palette, NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：两件道具之间留足纯 `#FF00FF` 间隔，方便分别裁切。
