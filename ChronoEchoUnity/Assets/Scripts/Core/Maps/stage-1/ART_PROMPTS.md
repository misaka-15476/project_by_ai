# `stage-1`（墨境初醒 · 反向阶梯）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\stage-1\art\`）。
> 全部 4 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环冷雨石砌 × 工业哥特像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#D8D6C9` 骨白、`#45D6CF` 时序青、`#DD534E` 敌对朱红、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **抠图底色规则**：需要透明叠加的剪影、瓦片、掩体、灯具必须使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无光晕溢到品红底、无地面阴影）。

---

## 1. 出口远景双拱引水桥剪影（预告 `aqueduct`）

- **输出文件**：`art/stage_1_bg_aqueduct_silhouette.png`
- **尺寸规格**：`640×384`（单张视差远景剪影，挂载于右端 `x=40..56` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加在现有雨夜天空前）
- **色板**：雾蓝灰 `#4A606E`、冷雨石 `#354550`、微亮灯带 `#E0B46C`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (640x384) of a massive weathered stone double-arch aqueduct bridge spanning horizontally and fading into cool cyan-blue rain mist tones (#4A606E, #354550), tiny muted amber bridge lanterns (#E0B46C) evenly spaced along the top parapet span, East Ring industrial gothic palette, clean crisp pixel grid, flat distant layer with NO foreground clutter, NO characters, NO sky gradient, NO anti-aliasing, solid flat #FF00FF magenta background around and through the bridge arches.
```
- **质检要点**：两个桥拱洞内部也必须是纯 `#FF00FF` 方便完全镂空，灯带不要有发光羽化溢色。

---

## 2. 反向阶梯木檐与防弹石雨檐瓦片（4 段）

- **输出文件**：`art/stage_1_eave_platforms.png`
- **尺寸规格**：`128×32`（横排 4 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：青灰石瓦 `#4E5E6C`、湿冷铁边 `#7D93A3`、暗青苔 `#344643`、旧木托架 `#5E4637`
- **Gemini Prompt**：
```text
4-tile horizontal pixel art platform sheet (128x32 total, 4 equal 32x32 tiles in one row): first 2 tiles are thin one-way wet wooden step eaves with iron brackets (#5E4637, #7D93A3), last 2 tiles are thick sturdy wet East Ring slate roof eaves and stone battlement ledges (#4E5E6C, #344643) with subtle rain drips, crisp bright walkable top edge strictly aligned along the top row, clear visual distinction between thin one-way steps and heavy solid stone eaves, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：前 2 段清晰传达「可下穿单向踏板」，后 2 段清晰传达「厚实防弹雨檐」。

---

## 3. 掩体石垛（`(43,10..11)` 挡首炮视觉地标）

- **输出文件**：`art/stage_1_cover_parapet.png`
- **尺寸规格**：`32×64`（单张，两格高）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：灰岩 `#5A6570`、受光顶边 `#8FA1B0`、旧铜钉 `#9C7244`、微焦弹痕 `#2D2322`
- **Gemini Prompt**：
```text
2D side-view pixel art sturdy stone parapet cover block (32x64, two tiles tall) with bolted dark brass corner plates (#9C7244), weathered gray ashlar stone (#5A6570), crisp bright top edge (#8FA1B0), and a subtle scorch chip mark (#2D2322) on its RIGHT vertical face from absorbing deflected turret energy bolts, East Ring rainy gothic industrial palette, dark outer outline (#10131F), NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：弹痕必须位于**右侧立面**（朝向 `s1-t1(49,11)` 炮塔），让玩家第一眼懂「这里挡首炮」。

---

## 4. 反向折返指路石灯（观景岭与石檐地标，2 帧）

- **输出文件**：`art/stage_1_signpost_lantern.png`
- **尺寸规格**：`64×64`（横排 2 帧 × 1 行，每帧 `32×64`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铁黑柱 `#2D353C`、暖琥珀芯 `#F2C16B`、高光 `#FFE5A6`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (64x64 total, 2 equal 32x64 frames) of a small wrought-iron street signpost lantern pointing LEFT with a wrought-iron arrow arm and a warm amber glass flame (#F2C16B) hanging underneath, iron post (#2D353C), dark outline (#10131F), frame 1 steady dim flame, frame 2 slightly brighter warm pulse (#FFE5A6) inside the glass panes (no fuzzy outer glow halo bleeding onto background), bottom-aligned, crisp pixel art, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：箭头指向**左侧**（引导玩家在观景岭向左登反向阶梯），玻璃外不要画半透明光晕以防抠图紫边。
