# `roofs`（雨幕屋脊 · 锯齿屋脊）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\roofs\art\`）。
> 全部 5 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环冷雨石瓦 × 砖砌烟囱 × 琥珀信标像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房雨幕屋脊变体**：石板湿瓦 `#3D4E5E`、受光瓦沿 `#8EA5B8`、青苔暗缝 `#28373D`、旧氧化铜 `#7B6B56`、暗雨红砖 `#6E433B`、黄铜滑轮 `#B5844A`、雾蓝灰 `#3C515E`、暖穹顶光 `#E6B86E`。
- **抠图底色规则**：全部 5 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 雨湿石板瓦屋檐单向平台（3 段）

- **输出文件**：`art/roofs_slate_eave_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：石板湿瓦 `#3D4E5E`、受光瓦沿 `#8EA5B8`、青苔暗缝 `#28373D`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of rain-slicked slate rooftop eave ledges (#3D4E5E) with subtle dark moss trim (#28373D) and wooden rafter brackets underneath, crisp bright walkable top highlight (#8EA5B8) strictly aligned along the very top pixel row, thin airy overhang silhouette clearly readable as jump-through/drop-through rooftop eaves, dark outline (#10131F), NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：顶沿 1 像素级对齐，薄檐悬挑造型一眼区分于实心砖墙，强化 `R04/R06/R07/R08/R09/R10` 与瓦谷可下穿语义。

---

## 2. 雨棚铜片室顶棚与滴水檐（模块化 `4×2`）

- **输出文件**：`art/roofs_rain_shed_canopy.png`
- **尺寸规格**：`128×64`（横排 4 格 × 2 行，每格 `32×32`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：旧氧化铜 `#7B6B56`、湿铁架 `#3F4D5A`、琥珀铆钉 `#D49B4E`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art modular rooftop rain-shed canopy sheet (128x64 total, 4x2 grid of 32x32 tiles) crafted from riveted weathered bronze sheet panels (#7B6B56), dark wet iron truss beams (#3F4D5A), tiny amber brass rivets (#D49B4E), and crisp rain-drip edges along the overhanging lip, heavy enclosed architectural look contrasting against lighter slate eaves, dark outer outline (#10131F), NO characters, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：厚实密封质感突出 `R02(68..79 #)` 与 `R05(67..79 #)` 雨棚铜片室“不可从下方跳过”的物理语义。

---

## 3. 砖砌烟囱挡弹支架底座（3 段实心）

- **输出文件**：`art/roofs_chimney_masonry_bracket.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗雨红砖 `#6E433B`、灰浆边 `#4B5866`、深轮廓 `#10131F`、受光顶边 `#8EA5B8`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art solid masonry chimney bracket sheet (96x32 total, 3 equal 32x32 tiles: left corbel, center brick pillar cap, right corbel) built from damp dark red-brown bricks (#6E433B), cool blue-gray stone mortar (#4B5866), and a crisp wet stone coping top edge (#8EA5B8), dense heavy solid silhouette clearly readable as bullet-blocking cover beneath a rooftop turret, dark outer outline (#10131F), NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：厚重实体感明确表达 `R07(78..80 #)` 能替 `rest72(72,11)` 挡住上方 `watch(79,6)` 炮弹。

---

## 4. 高梁滑索起滑铁塔与琥珀信标灯

- **输出文件**：`art/roofs_zipline_pylon.png`
- **尺寸规格**：`64×96`（单张 `2×3` 格高架起滑铁塔）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：湿钢架 `#43536A`、黄铜滑轮 `#B5844A`、琥珀信号灯 `#E6AD59`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art industrial rooftop zipline launch pylon (64x96 single prop) with riveted dark blue-gray steel lattice (#43536A), overhead weathered brass pulley wheel (#B5844A), taut cable anchor bracket pointing rightward toward the exit, and a glowing warm amber signal lantern (#E6AD59) perched near the top, clean crisp pixel grid, dark outer outline (#10131F), NO characters, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：滑索缆绳与信号灯朝东，置于 `G(96,5)` 出口安全台 `R06(89..97 #)` 清晰预告 `SEAM-01` 滑索接入档案馆。

---

## 5. 东环雨幕锯齿屋脊与档案馆穹顶远景剪影

- **输出文件**：`art/roofs_bg_archive_dome.png`
- **尺寸规格**：`512×320`（单张视差远景剪影）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于视差叠加）
- **色板**：雾蓝灰 `#3C515E`、湿瓦暗檐 `#26333D`、暖穹顶光 `#E6B86E`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax skyline silhouette (512x320) of rain-drenched East Ring sawtooth slate rooftops (#26333D) and brick chimneys on the left rising toward a grand ribbed glass-and-iron Archive clockwork dome on the right fading in cool blue-gray mist (#3C515E), subtle taut iron zipline cables spanning across the gaps and tiny warm amber dome windows (#E6B86E), flat low-contrast distant layer, crisp pixel grid, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the skyline.
```
- **质检要点**：从左端锯齿屋脊平滑过渡到右端档案馆穹顶，直接呼应陆小舟台词“看见穹顶了吗？顺滑索下去就是档案馆。”并预告 `stage-2`。
