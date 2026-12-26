# `stage-4`（东环圣堂 · 东环执鸣）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\stage-4\art\`）。
> 全部 6 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环冷雨石砌 × 工业哥特机械圣堂像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#D8D6C9` 骨白、`#45D6CF` 时序青、`#DD534E` 敌对朱红、`#895447` 铁锈棕、`#E6AD59` 琥珀铜灯。
- **抠图底色规则**：需要透明叠加的剪影、瓦片、灯具、框架与道具必须使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化光晕溢到品红底、无地面投影）。

---

## 1. 圣堂后殿穹顶与主轴远景剪影

- **输出文件**：`art/stage_4_bg_sanctum_apse.png`
- **尺寸规格**：`640×384`（单张视差远景剪影，置于 `stage-4` 大厅中央 `x=0..40` 后景）
- **背景要求**：**纯 `#FF00FF` 品红底**（拱窗与穹顶镂空处保持纯品红）
- **色板**：暗铁蓝 `#191F30`、工业钢蓝 `#283449`、石肋灰 `#43536A`、微亮铜边 `#895447`、冷青雾光 `#45D6CF`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax background silhouette (640x384) of a colossal East Ring mechanical gothic sanctum apse interior: towering riveted iron cathedral arches symmetrical around a massive vertical brass clockwork main shaft at the exact center, high stained-iron rose window struts hollowed out, faint muted cyan conduit lines running downward toward the floor center, cool industrial dark blue and muted steel palette (#191F30, #283449, #43536A, #895447, subtle #45D6CF accents), crisp clean pixel grid, flat distant layer with NO foreground platforms, NO characters, NO text, NO anti-aliasing, NO sky gradient, solid flat #FF00FF magenta background around and inside every hollow arch and window opening.
```
- **质检要点**：正中主轴竖线需居中对齐（与房间 `x=20` `Socket` 轴呼应），镂空窗格内部纯 `#FF00FF` 无残边。

---

## 2. 四区回流灯组（东渠 / 档案馆 / 铸造厂 / 星轨）

- **输出文件**：`art/stage_4_four_district_return_lamps.png`
- **尺寸规格**：`128×64`（横排 4 格 × 1 行，每格 `32×64`，对应四区熄灭 / 待机 / 接通状态可叠加复用）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铸铁灯框 `#283449`、深轮廓 `#10131F`、旧铜导管 `#895447`、熄灭灰 `#43536A`、待机琥珀 `#E6AD59`、回流时序青 `#45D6CF`、过载朱红 `#DD534E`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (128x64 total, 4 equal 32x64 tiles in one row) of tall East Ring gothic brass conduit pressure lamps mounted on vertical iron pipes, representing the four district return lines feeding the sanctum main axis: tile 1 unlit dormant glass (#43536A), tile 2 dim amber standby tube (#E6AD59), tile 3 bright steady chrono-cyan active return conduit (#45D6CF), tile 4 high-intensity crimson warning lock state (#DD534E). Dark iron housing (#283449), aged copper collars (#895447), crisp #10131F pixel outline, bottom-aligned, NO glowing outer bloom bleeding onto background, NO text, NO characters, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：灯玻璃外严禁羽化光晕，确保 4 格对齐同一基准线（挂于中轴两侧高处 `R03..R04`）。

---

## 3. 两翼单向闪避带铜格栅瓦片（4 段）

- **输出文件**：`art/stage_4_wing_platforms.png`
- **尺寸规格**：`128×32`（横排 4 段 × 1 行，每段 `32×32`，顶沿严格对齐，用于 `R11` 与 `R08` 两翼 `=` 平台）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：亮铁顶边 `#758599`、微弱青导光 `#45D6CF`、暗蓝格栅 `#283449`、铜铆支架 `#895447`、轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-tile horizontal pixel art one-way platform sheet (128x32 total, 4 equal 32x32 tiles in one row) of sleek thin East Ring sanctum brass-and-iron openwork catwalk grates: crisp bright walkable top rail strictly along the top pixel edge (#758599 with subtle #45D6CF trim dots), thin hollow wrought-iron filigree lattice underneath (#283449, #895447) clearly communicating pass-through one-way platforms (bullets and jumps pass straight through), left endcap, two seamless middle spans, right endcap. Crisp pixel art, dark #10131F outline, NO heavy solid stone blocks, NO drop shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：视觉必须轻薄通透，与实心地板 `#` 形成强烈对比，清晰传达「可上穿、可 ↓+跳 下穿、不可挡枪」。

---

## 4. 中轴校准槽圣堂地板瓦片（4 段）

- **输出文件**：`art/stage_4_calibration_slot_floor.png`
- **尺寸规格**：`128×32`（横排 4 段 × 1 行，每段 `32×32`，用于 `R14` 实心地面与 `Socket(20,14)` 两侧引导槽）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：圣堂青灰石 `#283449`、厚重高光沿 `#758599`、深石缝 `#191F30`、铜嵌导轨 `#895447` / `#E6AD59`、槽芯青缝 `#45D6CF`
- **Gemini Prompt**：
```text
4-tile horizontal pixel art solid floor tileset (128x32 total, 4 equal 32x32 tiles in one row) for a grand East Ring mechanical sanctum arena floor: tile 1 heavy carved ashlar stone slab with iron edge rivets, tile 2 left-to-right inlaid brass calibration rail channel pointing inward, tile 3 central recessed bronze calibration socket groove with subtle horizontal chrono-cyan hairline slit (#45D6CF) flush along the walkable floor surface, tile 4 right-to-left inlaid brass calibration rail channel. Thick solid grounded masonry look (#191F30, #283449, #758599, #895447, #E6AD59), crisp top edge aligned identically across all 4 tiles, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：顶沿像素完全平齐，第 3 格与 `Socket(20,14)` 视觉无缝衔接，让玩家一眼识别中轴校准槽位置。

---

## 5. 战后东侧逃生井口门框

- **输出文件**：`art/stage_4_escape_well_arch.png`
- **尺寸规格**：`96×128`（单张，3×4 格高，框住东侧 `Goal(36,13)` 战后井口并衔接 `Tube/Letter(34,14)`）
- **背景要求**：**纯 `#FF00FF` 品红底**（门洞中心内部纯 `#FF00FF` 镂空，避免挡住出口与角色）
- **色板**：厚钢石框 `#283449`、高光棱边 `#758599`、铁锈铜栓 `#895447`、出口导引青灯 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art gothic industrial escape shaft arch frame (96x128) for the right exit of an East Ring mechanical sanctum: heavy riveted dark steel-and-stone rectangular bulkhead frame (#283449, #758599, #895447) surrounding a hollow dark vertical exit portal, with small upward-pointing chrono-cyan chevron indicator lights (#45D6CF) inlaid symmetrically up the inner jambs and a tiny brass pressure dial above the lintel. Dark #10131F crisp outer outline, bottom-aligned, NO glowing outer bloom, NO text, NO characters, NO anti-aliasing, solid flat #FF00FF magenta background around the frame and inside the hollow center portal.
```
- **质检要点**：门洞中间必须完全镂空（纯 `#FF00FF`），让 `Goal(36,13)` 与后方竖井光柱清晰透出。

---

## 6. 校准齿 C-07 剧情道具（斜凿痕特写，2 帧）

- **输出文件**：`art/stage_4_gear_c07_prop.png`
- **尺寸规格**：`64×64`（横排 2 帧 × 1 行，每帧 `32×64`，供战后校准演出与章末展示）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：旧黄铜齿身 `#E6AD59`、暗铜阴影 `#895447`、骨白高光 `#D8D6C9`、斜凿痕冷青微光 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (64x64 total, 2 equal 32x64 frames) of a thick vintage precision brass calibration gear (C-07) floating vertically in center view: heavy notched teeth (#E6AD59, #895447), crisp bone-white bevel highlight (#D8D6C9), and a distinct hand-carved 15-degree diagonal chisel mark across its lower-right face. Frame 1 resting brass sheen with subtle dark chisel groove, frame 2 faint chrono-cyan glint (#45D6CF) inside the diagonal chisel scar only (no fuzzy halo outside sprite). Crisp #10131F pixel outline, NO text, NO letters, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：**斜凿痕必须在两帧中清晰可见**（呼应师父老沈 15° 斜口凿痕剧情），无溢色光晕。
