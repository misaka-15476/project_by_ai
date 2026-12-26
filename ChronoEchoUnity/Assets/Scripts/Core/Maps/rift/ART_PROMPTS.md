# `rift`（逆流断轨 · 断轨跳岛）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\rift\art\`）。
> 全部 **5 张**均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环逆流断轨 × 工业高架铁路像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房断轨/高架变体**：断裂旧轨钢 `#4B5B6E`、冷青反光轨沿 `#9BB7C9`、风化木枕 `#5D473A`、逆流警示红 `#C95248`、救援护轨灰 `#384656`。
- **抠图底色规则**：全部 5 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 悬空断节轨枕单向平台（3 段）

- **输出文件**：`art/rift_sleeper_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左断口 / 中段轨枕 / 右断口，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：断裂旧轨钢 `#4B5B6E`、冷青反光轨沿 `#9BB7C9`、风化木枕 `#5D473A`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: jagged broken left end, center cross-tie rail section, jagged broken right end) of thin suspended old industrial railway sleepers (#5D473A) bolted onto cracked steel I-beams (#4B5B6E), bright crisp walkable top rail edge (#9BB7C9) strictly aligned along the very top row, dangling loose rivets and tiny broken wires underneath, clear airy silhouette showing players can jump up through them, dark outer outline (#10131F), NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：顶沿高亮清楚，明确区分悬空单向轨枕（`=`）与厚实实心桥墩（`#`）。

---

## 2. 实心防弹桥墩掩体块（3 段）

- **输出文件**：`art/rift_cover_pier.png`
- **尺寸规格**：`96×64`（横排 3 段 × 1 行，每段 `32×64`：西掩体墩 / 中槽护墩 / 东掩体墩）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：工业暗蓝 `#283449`、金属中间色 `#43536A`、金属亮部 `#758599`、铁锈棕 `#895447`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art solid cover pier sheet (96x64 total, 3 equal 32x64 sturdy vertical steel-and-concrete railway parapet piers: intact left blast shield pier, scarred center bullet-blocking column with scorch marks, intact right blast shield pier), thick bolted armor plates (#43536A, #283449), rusted bracket base (#895447), crisp light top cap (#758599) indicating solid walkable cover, East Ring industrial gothic style, NO grid lines, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：体量厚重扎实，与 `rail-gun(49,11)` 炮线交汇时让玩家一眼认出“这是挡弹掩体”。

---

## 3. 高架防炮钢梁（无冲刺奖励线底梁）

- **输出文件**：`art/rift_viaduct_beam.png`
- **尺寸规格**：`128×32`（横排 4 段 × 1 行，每段 `32×32` 无缝模块化实心钢梁）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗钢梁 `#2E3A4B`、铆钉铜 `#895447`、冷亮轨面 `#8DA8BA`、时序青反光 `#45D6CF`
- **Gemini Prompt**：
```text
4-tile horizontal pixel art seamless solid viaduct steel girder sheet (128x32 total, 4 equal 32x32 tiles) for an elevated East Ring broken-rail overpass, heavy riveted box-beam underside (#2E3A4B) with diagonal truss cutouts, rusted flange bolts (#895447), crisp lit steel top track surface (#8DA8BA) and subtle faint cyan energy trace (#45D6CF) hinting at the high no-dash bypass route, dark pixel outline (#10131F), NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：用于装饰 `R05(46..52 #)` 隔炮钢梁，上沿亮面提示可奔跑通过，下沿厚重阻挡炮线。

---

## 4. 下方救援轨碎刺床与护轨警示（2 格）

- **输出文件**：`art/rift_rescue_rail_spikes.png`
- **尺寸规格**：`64×32`（横排 2 格 × 1 行，断裂翘起的锋利旧轨碎刺）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铁锈断钢 `#6B423D`、锋利亮刃 `#B8C8D4`、警示红斑 `#C95248`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-tile horizontal pixel art floor hazard sprite (64x32 total, 2 equal 32x32 tiles) of jagged upturned shattered railway track shards and twisted rebar spikes emerging from broken ballast, sharp pale metallic tips (#B8C8D4), rusted dark bases (#6B423D) with tiny high-contrast warning red enamel flakes (#C95248) for instant gameplay readability, crisp pixel art outline (#10131F), NO glow fog, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：只铺设于 `(70..71, 12)` 等极窄危险口袋，与安全救援轨 `R13` 形成强烈对比。

---

## 5. 出口远景碎星高架剪影（预告 `shards`）

- **输出文件**：`art/rift_bg_shards_viaduct.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=62..84` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：雾蓝灰 `#3C515E`、远桥暗铁 `#23303B`、琥珀信号灯 `#E6B86E`、微弱时序青星屑 `#45D6CF`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of shattered elevated railway viaduct piers fading into misty blue-gray air (#3C515E, #23303B), floating fractured track segments ascending toward the upper right, tiny glowing amber station beacon lamps (#E6B86E) and sparse tiny pale cyan star-dust motes (#45D6CF) previewing the next broken-viaduct stage, flat low-contrast distant layer, NO characters, NO sky gradient, NO anti-aliasing, solid flat #FF00FF magenta background behind the skyline.
```
- **质检要点**：低对比度远景剪影，从 `bridge-62` 到 `G(80,11)` 视觉自然向右上方延展至 `shards`（碎星高架）。
