# `stage-5`（时序回廊 · 螺旋轨塔）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\stage-5\art\`）。
> 全部 6 张均为**非阻塞增强素材**，现有工程已可完整游玩并通过 120Hz 自动化测试；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在深色底 `#141824` 下质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环铸铁导轨 × 工业哥特钟塔像素风（16-bit / 32-bit 手绘像素艺术，清晰硬边像素网格，无抗锯齿模糊，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#D8D6C9` 骨白、`#45D6CF` 时序青、`#DD534E` 敌对朱红、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **抠图底色规则**：全部 6 张素材均需叠加到现有场景，必须使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无雾化羽化边缘、无发光光晕溢色到品红底、无地面投影）。

---

## 1. 双联时序闸门框架（`lock-a` / `lock-b`，`x=26..27`）

- **输出文件**：`art/stage_5_twin_chrono_gate.png`
- **尺寸规格**：`128×160`（横排 2 帧 × 1 行，每帧 `64×160`：左帧双闸闭合锁死、右帧开启收起；对应 `2` 格宽 × `10` 格高缩略纹理）
- **背景要求**：**纯 `#FF00FF` 品红底**（门框中间通道与镂空处也必须为纯 `#FF00FF`）
- **色板**：暗蓝铁 `#283449`、旧铜齿轮 `#9C7244`、时序青 `#45D6CF`、琥珀指示灯 `#E6AD59`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (128x160 total, 2 equal 64x160 frames side by side) of a tall narrow twin-track gothic industrial iron chrono gate housing for a spiral rail tower. Left vertical channel corresponds to Echo plate lock-a, right channel corresponds to Runner plate lock-b, crowned with twin brass clockwork rail gears. Frame 1 (left): vertical interlocking iron shutter blades closed down both tracks, dim bronze indicators (#9C7244). Frame 2 (right): shutter blades retracted cleanly upward inside the top lintel, crisp solid cyan rail beacons (#45D6CF) and tiny amber rivets (#E6AD59). Palette: #10131F dark outline, #283449 iron shadow, #43536A mid metal, #9C7244 aged brass. Crisp pixel grid, NO soft outer glow halo, NO anti-aliasing, NO text, NO characters, solid flat #FF00FF magenta background including hollow doorway interiors.
```
- **质检要点**：左右两条轨道闸门分隔清晰，开启态无紫边溢色。

---

## 2. 实心防弹回折轨桥瓦片（`R07 36..45,7`）

- **输出文件**：`art/stage_5_armored_rail_bridge.png`
- **尺寸规格**：`128×64`（横排 4 段 × 1 行，每段 `32×64`：左端锚墩、中段 A、中段 B、右端卸坡墩；下 `32px` 为厚实钢石防弹梁，上 `32px` 为湿滑铁轨与低矮护栏）
- **背景要求**：**纯 `#FF00FF` 品红底**（护栏镂空处与桥体外围严格 `#FF00FF`）
- **色板**：冷雨钢 `#354550`、金属中灰 `#43536A`、亮轨顶 `#758599`、铁锈棕 `#895447`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-tile horizontal pixel art bridge sheet (128x64 total, 4 equal 32x64 tiles in one row: left pier cap, middle span A, middle span B, right drop-off endcap) for a heavy armored switchback rail girder blocking upward turret fire in East Ring industrial gothic style. Lower 32 pixels of each tile are thick riveted dark steel-and-masonry box beam (#354550, #43536A, #895447 rust streaks) unmistakably solid and bullet-blocking; upper 32 pixels feature crisp wet iron rail tread aligned strictly at y=32 (#758599 highlight) with low open wrought-iron safety rail posts behind it. Crisp pixel grid, NO anti-aliasing, NO borders, NO ground shadow, NO characters, solid flat #FF00FF magenta background around and behind railing openings.
```
- **质检要点**：`y=32` 行走轨面严格齐平，跨 4 段无缝衔接；厚实下梁与薄单向钢格踏台形成强烈视觉对比。

---

## 3. 单向透空导轨踏台（`R11 5..11` / `R07 14..19` / `R08` / `R06` / `R05`）

- **输出文件**：`art/stage_5_oneway_rail_catwalk.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左端、中段、右端；顶部 `8px` 薄铁格行走面，下方悬空细撑脚）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：金属中灰 `#43536A`、高光刃边 `#758599`、旧铜铆钉 `#9C7244`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of a thin lightweight perforated iron rail catwalk in East Ring industrial style. Top edge (y=0..7) is a sleek flat grate deck highlighted crisp steel (#758599) with tiny brass rivets (#9C7244); thin slanted wire bracing brackets extend lightly beneath leaving most of the lower area empty so players immediately read it as a jump-through one-way platform. Dark outline (#10131F), mid metal (#43536A), crisp pixel grid, NO soft shadows, NO anti-aliasing, NO text, solid flat #FF00FF magenta background.
```
- **质检要点**：明显薄于实心防弹轨桥 `stage_5_armored_rail_bridge.png`，确保一眼区分实地与单向台。

---

## 4. 顶站机房甲板与干扰屏蔽灯柱（`R09 67..71`、`dojo-drone` 区）

- **输出文件**：`art/stage_5_jammer_deck_props.png`
- **尺寸规格**：`128×64`（左 `64×64` 干扰机停泊信号塔架，右 `64×64` 顶站机房检修控制台与闪烁预警灯）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗蓝铁 `#283449`、干扰朱红 `#DD534E`、琥珀指示灯 `#E6AD59`、骨白刻度 `#D8D6C9`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
Pixel art prop sheet (128x64 total) showing two East Ring industrial gothic machine-room structures side by side: LEFT half (0..63px, 64x64) is a riveted iron docking mast and brass antenna frame holding a dimmed crimson signal ring (#DD534E) designed to visually mark a jammer drone station. RIGHT half (64..127px, 64x64) is a compact analog clockwork rail control console with tiny amber gauges (#E6AD59), bone-white dial face (#D8D6C9), and coiled copper conduits. Palette: #10131F outline, #283449 dark blue iron, #43536A mid steel. Crisp pixel grid, NO outer glow halo bleeding onto background, NO anti-aliasing, NO text, NO characters, solid flat #FF00FF magenta background.
```
- **质检要点**：朱红信号环清晰传达「干扰/封禁残影与冻结」风险，与时序青安全压板形成冷暖语义对照。

---

## 5. 双影联动铜制压板（`echo` 3 格宽 / `runner` 7 格宽可扩展）

- **输出文件**：`art/stage_5_rail_plate_sheet.png`
- **尺寸规格**：`128×32`（横排 2 帧 × 1 行，每帧 `64×32`：左帧弹起暗态、右帧踩下青光激活态，支持水平平铺）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：深铁底座 `#191F30`、铁锈铜框 `#895447`、金属灰 `#43536A`、激活青 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (128x32 total, 2 equal 64x32 frames) of a tileable industrial brass-and-iron spiral-rail pressure plate flush with the bottom edge. Frame 1 (left): steel tread raised 4 pixels above recessed housing (#43536A top, #895447 copper bezel, #191F30 socket), dark recessed slot. Frame 2 (right): tread depressed firmly flush with floor revealing a crisp solid chrono cyan power bar (#45D6CF) across the track slot. Bottom-aligned, crisp pixel grid, NO soft outer glow, NO anti-aliasing, NO text, solid flat #FF00FF magenta background.
```
- **质检要点**：弹起/下压高度差 `>= 4px`，左右边缘可无缝平铺以适配 `3` 格与 `7` 格宽度。

---

## 6. 出口远景「逆流断轨 `rift`」螺旋塔剪影背景层

- **输出文件**：`art/stage_5_bg_spiral_rift.png`
- **尺寸规格**：`640×384`（单张视差远景剪影，置于全房后景并向右衔接 `rift`）
- **背景要求**：**纯 `#FF00FF` 品红底**（镂空天光与螺旋塔缝隙严格纯 `#FF00FF`）
- **色板**：雾蓝灰 `#4A606E`、冷雨石 `#354550`、微青导轨 `#3B7E84`、琥珀远灯 `#E0B46C`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (640x384) of a soaring East Ring gothic spiral rail tower transitioning on the right side into shattered suspended broken viaduct rails drifting across empty air, previewing a rift crossing ahead. Muted slate blue-gray tones (#4A606E, #354550) with crisp thin cyan rail guide trims (#3B7E84) curving upward in a spiral silhouette and tiny amber signal beacons (#E0B46C) dotting the tower edges. Crisp pixel grid, NO sky gradient, NO anti-aliasing, NO text, NO characters, solid flat #FF00FF magenta background around and inside hollow arch openings.
```
- **质检要点**：右侧断轨悬空剪影一目了然，向右平稳衔接下一房 `rift`（逆流断轨）。
