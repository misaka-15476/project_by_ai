# `mirror`（镜背密道 · 背镜折廊）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\mirror\art\`）。
> 全部 5 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环铜镜密道 × 黄铜机芯像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房铜镜/背廊变体**：磨砂古铜 `#A87B52`、镜面高光 `#F2C294`、背廊暗青 `#2B3B4C`、冷铜绿 `#3F706E`、中继琥珀 `#F0A948`、裂隙青白 `#BCEFF2`。
- **抠图底色规则**：全部 5 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 镜背回路单向铜铁格栅板（3 段）

- **输出文件**：`art/mirror_back_grate_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：磨砂古铜 `#A87B52`、镜面高光 `#F2C294`、背廊暗青 `#2B3B4C`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of polished tarnished bronze mirror-back grate catwalks (#A87B52, #2B3B4C) with crisp bright copper-gold walkable mirror edge (#F2C294) strictly aligned along the very top row, delicate slotted underside indicating drop-through/jump-through transparency, compact dark rivets, dark outline (#10131F), NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：强化 `R12`/`R14` 镜背回路可下穿、可返回的通透语义，并与实心墙形成鲜明材质区分。

---

## 2. 中心双闸实心铜门槛（2 段）

- **输出文件**：`art/mirror_seal_threshold_blocks.png`
- **尺寸规格**：`64×32`（横排 2 段 × 1 行，每段 `32×32`，左/右收口槽）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：磨砂古铜 `#A87B52`、工业暗蓝 `#283449`、冷铜绿 `#3F706E`、时序青 `#45D6CF`
- **Gemini Prompt**：
```text
2-tile horizontal pixel art solid mechanical gate threshold sheet (64x32 total, 2 equal 32x32 tiles: left lock slot, right lock slot) of heavy dark cast-iron and bronze floor sills (#283449, #A87B52) with recessed vertical gate grooves, faint cyan timing indicator seam (#45D6CF), verdigris patina corners (#3F706E), thick sturdy bevels clearly readable as solid jump-over ground sills, dark outline (#10131F), NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：美化并强调 `(51..52, 11)` 双闸实心门槛的厚重锁合感，避免玩家误以为可钻底逃课。

---

## 3. 铜片密室实心外框立面饰板（`Copper(74,5..6)`）

- **输出文件**：`art/mirror_vault_copper_facade.png`
- **尺寸规格**：`128×96`（单张，对应密室左壁封口与厚实上下梁装饰）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：磨砂古铜 `#A87B52`、镜面高光 `#F2C294`、工业暗蓝 `#283449`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art architectural facade trim (128x96) for a sealed bronze mirror-back relic vault chamber: thick beveled bronze-reinforced top lintel and heavy solid bottom slab (#283449, #A87B52) framing a recessed dark doorway cavity on the left and a bolted solid rear plate on the right, tiny specular brass rivets and faint scratch marks highlighting where a breakable seal mounts, crisp pixel grid, dark outline (#10131F), NO characters, NO text, NO anti-aliasing, solid flat #FF00FF magenta background outside and inside the open cavity.
```
- **质检要点**：增强 `R04`/`R07` 实心封闭结构的可读性，提示只能从左侧斩开 `Copper(74,5..6)` 进入。

---

## 4. 中继灯充能脉冲环循环帧（4 帧）

- **输出文件**：`art/mirror_relay_tether_lamp.png`
- **尺寸规格**：`128×32`（横排 4 帧 × 1 行，每帧 `32×32`，无缝脉冲循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：中继琥珀 `#F0A948`、裂隙青白 `#BCEFF2`、磨砂古铜 `#A87B52`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (128x32 total, 4 equal 32x32 frames) of a compact pedestal bronze relay aura ring pulsing outward from faint amber spark to bright glowing diamond-hex energy ring (#F0A948, #BCEFF2) on a riveted brass base (#A87B52), seamless looping animation used behind a support turret to telegraph poise reinforcement, crisp pixel grid, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：高辨识度琥珀脉冲，提醒玩家从东侧镜背暗廊绕背先拆 `relay(81,9)`。

---

## 5. 出口远景朝圣长阶与失重天桥剪影（预告 `stairs` / `skyline`）

- **输出文件**：`art/mirror_bg_stairs_silhouette.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=80..98` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：背廊暗青 `#2B3B4C`、冷铜绿 `#3F706E`、琥珀灯 `#E6AD59`、镜面高光 `#F2C294`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of monumental ascending stone pilgrimage staircases leading toward a lofty broken skybridge and slender brass bell-spire arches (#2B3B4C, #3F706E) with tiny distant warm amber beacon lanterns (#E6AD59) and thin diagonal light shafts (#F2C294), clean crisp pixel grid, flat low-contrast distant skyline hinting at the next ascending stair courtyard and optional skybridge trial, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the silhouette.
```
- **质检要点**：向右上攀升的台阶与断开的天桥轮廓鲜明，清晰预告下一房 `stairs`（长枪阶庭）与可选试炼 `skyline`（失重天桥）。
