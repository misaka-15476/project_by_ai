# `casting`（浇铸吊台 · 悬链吊台）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\casting\art\`）。
> 全部 6 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环熔炉 × 悬链浇铸工业像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房铸铁/余烬变体**：炭铁 `#343C4A`、铸钢亮沿 `#BAC8D4`、旧铜铆钉 `#B87A42`、熔渣橙光 `#E87A35`、琥珀警戒 `#F0B354`、红漆管 `#B83E3A`、红管高光 `#E06B60`、烟灰 `#232732`。
- **抠图底色规则**：全部 6 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 链轨高路悬链单向吊台（3 段）

- **输出文件**：`art/casting_chain_catwalk_tiles.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左端/中段/右端，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：炭铁 `#343C4A`、铸钢亮沿 `#BAC8D4`、旧铜铆钉 `#B87A42`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of suspended foundry chain-rail iron catwalk grates (#343C4A) with brass shackles and rivet brackets (#B87A42), crisp bright walkable top edge (#BAC8D4) strictly aligned along the very top row, airy perforated underside clearly readable as jump-through/drop-through suspended decks, NO chains extending past the top row, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：清晰区别于实心铸台 `#`，用于 `R07(26..33, 45..52, 79..89)`、`R09` 与 `R10` 高路吊台。

---

## 2. 渣槽检修层浮台（3 段）

- **输出文件**：`art/casting_slag_trough_islands.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左端/中段/右端）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：烟灰铁 `#232732`、暗铁 `#343C4A`、熔渣底映 `#E87A35`、亮顶沿 `#9AB0C2`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of lower foundry slag-trough maintenance grates (#232732, #343C4A) with warm molten orange bounce light along the bottom grille edges (#E87A35) and crisp cool steel top edge (#9AB0C2) strictly aligned along the very top row, readable as safe drop-through bypass islands beneath the main casting bridge, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：底缘橙色反光烘托渣槽层次，顶沿冷钢高亮确保落点可读。

---

## 3. 反向钩台铜片封板（`Copper(65,5)` · 1×2 格）

- **输出文件**：`art/casting_copper_seal_plate.png`
- **尺寸规格**：`32×64`（单张竖向封板，对应 `x=65, y=5..6`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：旧铜板 `#B87A42`、高光铜边 `#E6AD59`、铁铆钉 `#343C4A`、缝隙裂光 `#45D6CF`
- **Gemini Prompt**：
```text
2D side-view pixel art sealed hammered-copper bulkhead plate (32x64 single vertical door slab) bolted with dark iron corner rivets (#343C4A), warm weathered bronze body (#B87A42), crisp amber highlight bevels (#E6AD59), diagonal chisel cut seam showing faint cyan memory glow (#45D6CF) hinting it can be slashed open to reveal a hidden ledger alcove, dark pixel outline (#10131F), NO characters, NO background wall, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：斜向斩痕与青光暗示「可挥斩开启」，严格填满 `32×64` 避免视觉漏缝。

---

## 4. 熔渣警示刺槽（2 段循环）

- **输出文件**：`art/casting_slag_spikes.png`
- **尺寸规格**：`64×32`（横排 2 帧 × 1 行，每帧 `32×32`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：灼热铁尖 `#E87A35`、暗红根部 `#8C3626`、亮白尖端 `#FFE0B0`、铸铁槽座 `#232732`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art hazard tile sheet (64x32 total, 2 equal 32x32 tiles) of sharp jagged foundry slag spikes sitting in a low cast-iron grate tray (#232732), glowing dark crimson base (#8C3626), bright orange middle (#E87A35), razor-sharp pale gold tips (#FFE0B0), subtle ember shimmer difference between frame 1 and frame 2, unmistakably dangerous silhouettes matching the tile bottom edge, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：用于 `R11(13..14, 35..36)` 两处警示刺槽，轮廓利落、不误导为背景火光。

---

## 5. 出口红漆导流管（预告 `knight` · 周衡）

- **输出文件**：`art/casting_red_pipe_exit.png`
- **尺寸规格**：`160×64`（横向模块化管段，挂载于右端 `x=83..92, R10..R11` 背景层）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：红漆管 `#B83E3A`、亮漆高光 `#E06B60`、暗锈阴影 `#5E2220`、黄铜法兰 `#B87A42`
- **Gemini Prompt**：
```text
2D side-view pixel art horizontal industrial red-painted steel steam pipe assembly (160x64) with bolted weathered brass flange collars (#B87A42), crisp vermilion-red paint (#B83E3A), top highlight stripe (#E06B60), deep maroon underside (#5E2220), a tiny brass pressure gauge, and a rightward elbow directing flow toward the eastern exit hall, clearly visually foreshadowing the red pipe story landmark in the next room, crisp pixel grid, NO text, NO characters, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：色彩高辨识度地向右引导至 `Goal(92,11)`，与 `knight` 房红管剧情锚点形成跨房呼应。

---

## 6. 出口远景十二灯闸厅剪影（预告 `knight`）

- **输出文件**：`art/casting_bg_knight_hall_silhouette.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=76..96` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：深铁蓝 `#1F2736`、拱梁灰 `#354357`、微亮琥珀灯 `#E6AD59`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of an East Ring cathedral-like iron floodgate hall (#1F2736, #354357) featuring a wide flat dueling bridge, towering vertical counterweight chains, and a faint row of twelve tiny warm amber hanging lamps (#E6AD59) disappearing into the mist, flat low-contrast distant layer foreshadowing the Pendulum Knight's arena, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the silhouette.
```
- **质检要点**：十二盏微小琥珀灯与平阔拱厅剪影，清晰预告下一房 `knight`（十二灯闸厅）。
