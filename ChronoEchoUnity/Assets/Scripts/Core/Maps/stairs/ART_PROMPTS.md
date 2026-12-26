# `stairs`（长枪阶庭 · 折返朝圣阶）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\stairs\art\`）。
> 全部 4 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环圣堂石砌 × 黄铜长枪纹章像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房圣堂/枪庭变体**：冷青石 `#4D5E6D`、受光石棱 `#9BB0C0`、旧铜长枪纹 `#B5844A`、深影石槽 `#242D3B`、圣堂暖灯 `#E6B86E`。
- **抠图底色规则**：全部 4 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 长枪纹章折返阶板（3 段单向台）

- **输出文件**：`art/stairs_spear_balustrade.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：冷青石 `#4D5E6D`、受光石棱 `#9BB0C0`、旧铜长枪纹 `#B5844A`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of East Ring Sanctum pilgrimage stair ledges carved from cool slate stone (#4D5E6D) inlaid with crisp weathered brass spearhead motifs (#B5844A) and hollow lattice undersides, bright clear walkable top stone edge (#9BB0C0) strictly aligned along the very top row, readable as jump-through/drop-through stairs, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：强区分“可下穿单向阶梯”与“实心承重石板 `R07`/`R09`”，并将长枪纹延续至下一房 `vestry`（钟鸣前厅）。

---

## 2. 阶庭低矮石墩 / 钟下掩体墩（`#(47,11)`、`#(84,6)`）

- **输出文件**：`art/stairs_cover_parapet.png`
- **尺寸规格**：`32×32`（单张方块）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：冷青石 `#4D5E6D`、受光石棱 `#9BB0C0`、深影石槽 `#242D3B`、旧铜铆条 `#B5844A`
- **Gemini Prompt**：
```text
2D side-view pixel art Sanctum stone parapet cover block (32x32 single tile) with chamfered top highlight (#9BB0C0), sturdy carved blue-gray slate masonry (#4D5E6D), recessed vertical spear relief (#242D3B), and riveted brass corner strap (#B5844A), crisp dark pixel outline (#10131F), clearly readable as solid bullet cover and barrier block, NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：厚重实心感，明确表达 `#(47,11)` 可隔离盾卫 `vanguard`、`#(84,6)` 可挡住钟下炮塔 `watch` 的平射火力。

---

## 3. 圣堂旧广播安全桩（`Gate(6,12)` 地标道具）

- **输出文件**：`art/stairs_broadcast_speaker.png`
- **尺寸规格**：`64×64`（单张静物道具）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：旧铜 `#B5844A`、金属亮部 `#758599`、工业暗蓝 `#283449`、琥珀安全灯 `#E6AD59`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art antique Sanctum brass horn broadcast pedestal (64x64 single prop), heavy riveted iron base (#283449, #758599), tall tarnished brass speaker horn facing right (#B5844A), faint warm amber safe-zone indicator lantern (#E6AD59) near its mid-column, subtle spear crest etching, crisp dark outline (#10131F), readable as a calm narrative interaction anchor in the vestibule, NO characters, NO floor shadow, NO text, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：位于前庭零敌情安全区 `Gate(6,12)`，让玩家第一眼确认“可安全停留收听旧广播”。

---

## 4. 东环圣堂远景钟楼剪影（预告 `vestry`）

- **输出文件**：`art/stairs_bg_vestry_belfry.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于阶庭中高段及出口 `x=76..96` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：雾蓝灰 `#3C515E`、湿石暗影 `#26333D`、旧铜暗金 `#B5844A`、暖窗灯 `#E6B86E`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of the towering East Ring Sanctum belfry and vestry spire (#26333D, #3C515E), featuring a massive hanging brass bell (#B5844A), tall arched clerestory windows glowing faintly amber (#E6B86E), slender spear-tipped lightning finials and subtle vertical stone buttresses fading into cool night mist, clean crisp pixel grid, flat low-contrast distant skyline hinting at the upcoming Vestry hall, NO characters, NO sky gradient, NO anti-aliasing, solid flat #FF00FF magenta background behind the architecture.
```
- **质检要点**：巨钟与长枪尖塔轮廓清晰，强化前庭“远看圣堂”及出口预告下一房 `vestry`（钟鸣前厅）。
