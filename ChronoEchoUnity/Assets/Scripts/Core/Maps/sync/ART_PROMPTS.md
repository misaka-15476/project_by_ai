# `sync`（双生锁室）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\sync\art\`）。
> 全部 6 张均为**非阻塞增强素材**，现有工程逻辑已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环钟楼 × 黄铜机械像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房双生锁机械变体**：深铜 `#6E5034`、亮黄铜 `#C69853`、湿钢 `#5C7080`、亮顶沿 `#9DB7C9`、锁定红琥珀 `#D95B43`、亮金芯 `#FFE29A`、暗木书架 `#252A36`、暖阅览灯 `#E6B86E`。
- **抠图底色规则**：全部 6 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影，透明窗洞/空隙内亦须保持纯 `#FF00FF`）。

---

## 1. 顶层观锁窗黄铜拱窗框与横棂（3 段）

- **输出文件**：`art/sync_watch_window_frame.png`
- **尺寸规格**：`192×96`（横排 3 段 × 1 行，每段 `64×96`：左窗柱拱角 / 中段窗楣与细横棂 / 右窗柱拱角）
- **背景要求**：**纯 `#FF00FF` 品红底**（窗框内部开窗区域保持纯 `#FF00FF` 透明透出双闸）
- **色板**：深铜 `#6E5034`、亮黄铜 `#C69853`、冷钢 `#43536A`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art architectural observation window frame sheet (192x96 total, 3 equal 64x96 tiles: left riveted steel-and-brass arched window jamb, center upper lintel with ultra-thin brass horizontal mullion, right arched jamb) for a twin-lock mechanical clockwork chamber in East Ring gothic industrial style, palette #43536A cold steel, #6E5034 dark bronze, #C69853 bright brass trim, #10131F crisp outline, wide open empty viewing aperture showing through clearly, NO glass fog, NO grid lines, NO anti-aliasing, NO text, NO characters, solid flat #FF00FF magenta background everywhere outside the frame and inside the open window cavity.
```
- **质检要点**：拼合后窗洞必须开阔通透（`R02..R04` 可无遮挡直视 `door0` 与 `door1`），内部窗洞不得填色或加反光遮挡。

---

## 2. 双生锁同步状态灯牌（2×2 状态网格）

- **输出文件**：`art/sync_twin_lock_indicators.png`
- **尺寸规格**：`128×64`（2 列 × 2 行，每格 `64×32`：左上=双锁紧闭 / 右上=仅前锁开 / 左下=仅后锁开 / 右下=双锁同步齐开）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铸铁 `#283449`、锁定红琥珀 `#D95B43`、半开暖黄 `#E6AD59`、同步青 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2x2 grid pixel art sprite sheet (128x64 total, 4 equal 64x32 horizontal mechanical twin-lamp wall plaques) housed in dark riveted cast-iron frames (#283449, #10131F outline) each containing TWO side-by-side circular indicator lenses connected by a brass conduit: top-left both lamps locked dull crimson-amber (#D95B43); top-right left lamp bright chrono-cyan (#45D6CF) and right lamp crimson-amber; bottom-left left lamp crimson-amber and right lamp warm amber (#E6AD59); bottom-right BOTH lamps glowing bright chrono-cyan (#45D6CF) with a lit connecting bridge bar, crisp hand-crafted pixel grid, NO text, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：4 格灯珠位置严格对齐，只看色相与亮度即可瞬间区分“双闭 / 单前 / 单后 / 双开”。

---

## 3. 双压板差异化纹路（`pad0` 长驻 / `pad1` 短驻）

- **输出文件**：`art/sync_plate_glyphs.png`
- **尺寸规格**：`192×64`（3 列 × 2 行，每格 `64×32`：上行=`pad0` 菱形长纹 / 下行=`pad1` 圆环短纹；列为 未压 / 本体踩下 / 残影驻留）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗钢底 `#283449`、长驻青纹 `#45D6CF`、短驻琥珀 `#E6AD59`、亮边 `#9DB7C9`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3x2 grid pixel art pressure plate sprite sheet (192x64 total, 6 equal 64x32 low-profile side-view floor plates) for a twin-lock time-echo puzzle room. Top row (pad0, long-hold plate): engraved elongated diamond motif in #283449 iron bezel — column 1 unpressed dim steel, column 2 depressed slightly glowing warm amber (#E6AD59), column 3 depressed glowing bright chrono-cyan (#45D6CF) for echo hold. Bottom row (pad1, short-hold plate): engraved twin short-dash circle motif — column 1 unpressed dim steel, column 2 depressed warm amber (#E6AD59), column 3 depressed bright chrono-cyan (#45D6CF). Crisp top edge (#9DB7C9), #10131F outline, NO text, NO grid lines, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：两行板面高度一致且低平，一眼区分 `pad0`（长纹）与 `pad1`（短纹），与残影青色视觉语言统一。

---

## 4. 短折梯乙板与中轴格栅门槛（3 段）

- **输出文件**：`art/sync_grate_switchback_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：湿钢 `#5C7080`、亮顶沿 `#9DB7C9`、铜铆钉 `#A87B49`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left cap, center span, right cap) of thin industrial iron grate catwalk platforms (#5C7080) with subtle brass corner rivets (#A87B49) and delicate hanging steel brackets underneath, very crisp bright walkable top edge (#9DB7C9) strictly aligned on row 0, airy perforated silhouette unmistakably different from thick solid stone walls, #10131F outer outline, NO borders, NO anti-aliasing, NO text, solid flat #FF00FF magenta background.
```
- **质检要点**：强化 `R05` / `R07` / `R09` 单向可上穿、可 `↓+跳` 下穿语义，与 `R11` 实心 `#` 门槛形成强烈轮廓对比。

---

## 5. 右向引导灯带循环帧（4 帧 · 灯带引入书架）

- **输出文件**：`art/sync_stacks_lightstrip.png`
- **尺寸规格**：`128×32`（横排 4 帧 × 1 行，每帧 `32×32`，无缝向右脉冲循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：导轨暗铁 `#283449`、暖琥珀灯 `#E6AD59`、亮金芯 `#FFE29A`、微青尾光 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art animation strip (128x32 total, 4 equal 32x32 seamless looping tiles) of a slender riveted dark-iron wall conduit (#283449) carrying a rhythmic RIGHTWARD-moving warm amber light pulse (#E6AD59 body, #FFE29A bright core) with a subtle tiny trailing chrono-cyan spark (#45D6CF), leading the player's eye rightward from a lock chamber toward a grand library, clean hand-crafted pixel grid, #10131F outline, NO borders, NO text, NO anti-aliasing, solid flat #FF00FF magenta background above and below the strip.
```
- **质检要点**：光脉冲方向明确**向右**（衔接东侧出口 `G(24,11)` 与 `stacks` 回声书库）。

---

## 6. 出口远景书架拱廊剪影（预告 `stacks`）

- **输出文件**：`art/sync_bg_stacks_archway.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于东侧出口 `x=17..28` 背景层）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：雾蓝灰 `#3C515E`、暗木书架 `#252A36`、暖阅览灯 `#E6B86E`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of the East Ring Echo Library stacks seen through a tall gothic archway: towering multi-tier iron-and-wood bookshelves (#252A36), rolling ladder silhouettes, arched gallery balconies in muted blue-gray mist (#3C515E), and tiny scattered warm amber reading lamps (#E6B86E), flat low-contrast distant layer so foreground gates and exit stay dominant, NO characters, NO foreground clutter, NO sky gradient, NO text, NO anti-aliasing, solid flat #FF00FF magenta background behind the arches.
```
- **质检要点**：整体低对比度、不抢前景双闸 `door0/door1` 与出口 `G(24,11)` 视觉焦点。
