# `stacks`（回声书库 · 井字书架）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\stacks\art\`）。
> 全部 6 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环档案馆 × 井字木钢书架与黄铜滑轨像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房书库木铜/藏书变体**：陈年橡木 `#5A3E2D`、受光木沿 `#9B7451`、铜包角 `#B5844A`、旧羊皮纸 `#C9B58C`、深蓝布封 `#2E465E`、绯红书脊 `#7D3B3F`、鼠尾草书脊 `#4B645A`、冷钢书梯 `#5D7080`、亮顶沿 `#A8C2D4`、地窖暗砖 `#2B3544`、书灯暖光 `#F0C674`。
- **抠图底色规则**：全部透明前景/平台/机关/装饰均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。视差远景层同样保留 `#FF00FF` 底色以便作为剪影层叠加。

---

## 1. 书脊顶与借阅廊单向书梯格栅（3 段）

- **输出文件**：`art/stacks_shelf_grate_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：冷钢书梯 `#5D7080`、亮顶沿 `#A8C2D4`、铜包角 `#B5844A`、陈年橡木 `#5A3E2D`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of East Ring library mezzanine catwalk grates (#5D7080) framed with riveted brass strips (#B5844A) and oak rail trim (#5A3E2D), crisp bright walkable top edge (#A8C2D4) strictly aligned along the very top row, airy perforated ironwork clearly readable as jump-through / drop-through shelf platforms, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：顶沿连续清晰，明确传达 `R12` 借阅格栅与 `R14/R16` 书梯可 `↓+跳` 下穿及逐层爬回；与实心书墩 `#` 一眼区分。

---

## 2. 井字悬挂书架挡板模块（断射线实心块）

- **输出文件**：`art/stacks_baffle_bookshelf.png`
- **尺寸规格**：`64×64`（可平铺为 `2×2` 实心 `#` 挡板，适配 `(63..64, 8..9)` 与 `(71..72, 8)`/`(71, 9)`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：陈年橡木 `#5A3E2D`、受光木沿 `#9B7451`、铜包角 `#B5844A`、深蓝布封 `#2E465E`、绯红书脊 `#7D3B3F`、鼠尾草书脊 `#4B645A`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art suspended heavy library bookshelf baffle block (64x64 solid 2x2 tile unit) built from dark aged oak timber (#5A3E2D) reinforced with heavy brass corner brackets (#B5844A) and steel ceiling chains at the top edge, packed tightly with thick rows of vintage clothbound volumes in muted navy (#2E465E), crimson (#7D3B3F), sage (#4B645A), and parchment (#C9B58C), thick readable outer outline (#10131F) clearly signaling solid cover that blocks turret fire, NO text, NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：厚重实心感明显，与透空单向格栅 `=` 形成强对比；玩家一眼能读出可躲在下方/背后切断 `watch(69,6)` 炮塔射线。

---

## 3. 地窖书车滑轨与铜木书车道具（2 段）

- **输出文件**：`art/stacks_book_cart_rail.png`
- **尺寸规格**：`128×64`（横排 2 帧：`0..63` 空轨道+垫枕，`64..127` 满载档案书车）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：地窖暗砖 `#2B3544`、冷钢轨道 `#5D7080`、陈年橡木 `#5A3E2D`、铜包角 `#B5844A`、旧羊皮纸 `#C9B58C`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-panel horizontal pixel art prop sheet (128x64 total, two equal 64x64 panels): left panel shows low riveted steel cellar book-cart rail sleepers (#5D7080) with brass rail clamps (#B5844A) grounded on dark archive stone; right panel shows a sturdy side-view rolling oak-and-brass archive book cart (#5A3E2D, #B5844A) stacked neatly with tied parchment folio bundles (#C9B58C) and navy ledgers (#2E465E) with small spoked iron wheels, crisp East Ring pixel art, NO text, NO characters, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：强化东西地窖书车道（`R13..R17`）的功能语义，并与后续房 `pendulums`（双摆天井）书车运送路线形成叙事衔接。

---

## 4. 借阅卡铜木封板（`Copper(87, 5)` 专属皮肤，2 态）

- **输出文件**：`art/stacks_copper_card_seal.png`
- **尺寸规格**：`64×64`（横排 2 帧，每帧 `32×64`：左帧完整封闭，右帧斩碎裂开）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：陈年橡木 `#5A3E2D`、铜包角 `#B5844A`、亮铜高光 `#E6AD59`、旧羊皮纸 `#C9B58C`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (64x64 total, two equal 32x64 vertical frames) of an East Ring archive seal barricade blocking a narrow high vault doorway: frame 1 is intact crisscrossed oak planks (#5A3E2D) bound with a heavy embossed brass clasp (#B5844A, #E6AD59) and tucked crimson library-card wax tag (#7D3B3F); frame 2 is the same barricade cleanly slashed diagonally into splintered falling wood and a sprung brass seal ring, crisp readable silhouette, NO text, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：在高处 `R05..R06` 远距离仍可一眼辨认“可挥刀斩开”，与 `stacks` 高处借阅卡暗账主题一致。

---

## 5. 药检柜与复写蓝纸档案桌（顾明锚点 `Gu(6,12)` 氛围道具）

- **输出文件**：`art/stacks_gu_archive_desk.png`
- **尺寸规格**：`64×64`（单张氛围家具，置于 `x=4..8, R11` 后景层，不遮挡角色轮廓）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：陈年橡木 `#5A3E2D`、铜包角 `#B5844A`、书灯暖光 `#F0C674`、时序青 `#45D6CF`、旧羊皮纸 `#C9B58C`
- **Gemini Prompt**：
```text
2D side-view pixel art background prop (64x64) of an East Ring apothecary-archive inspection desk: aged oak cabinet (#5A3E2D) holding three neatly tied paper herb packets (#C9B58C), a small brass desk lamp glowing warm amber (#F0C674), and a protruding corner of faint cyan carbon-copy blueprint paper (#45D6CF) tucked into the lower drawer, quiet warm cozy safe-haven feel echoing handcrafted action-platformer interiors, NO characters, NO text, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：呼应 `GameBootstrap.EastRing.cs` 中顾明台词“药检柜还有三包草引……柜底那张复写蓝纸”，强化入口无风险观察点与生活空间质感。

---

## 6. 出口远景双摆天井穹顶剪影（预告 `pendulums`）

- **输出文件**：`art/stacks_bg_pendulums_dome.png`
- **尺寸规格**：`512×320`（单张视差远景剪影层，挂载于右端 `x=78..98` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：深层阴影 `#191F30`、雾蓝灰 `#2E4052`、冷钢骨架 `#43536A`、书灯暖光 `#E6AD59`、时序青 `#45D6CF`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) looking east from an upper archive hall toward a colossal cavernous clockwork atrium with twin suspended brass pendulums hanging inside tall arched steel vaults (#191F30, #2E4052, #43536A), subtle horizontal book-cart trestle bridges and tiny warm amber sconce windows (#E6AD59) with a faint cyan calibration arc (#45D6CF), flat low-contrast distant skyline hinting at the next double-pendulum atrium room, NO characters, NO sky gradient, NO anti-aliasing, solid flat #FF00FF magenta background behind the arches.
```
- **质检要点**：双摆轮廓与穹顶拱架鲜明，自然预告下一房 `pendulums`（双摆天井）与书车轨道连通感。
