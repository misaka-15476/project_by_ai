# `sluice-run`（落雨竞渡 · 三闸竞渡）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\sluice-run\art\`）。
> 全部 6 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环冷雨石砌 × 铜管工业像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房落雨竞渡变体**：冷湿青岩 `#465562`、拱沿受光 `#869BAA`、深青苔 `#2F4240`、暗渠水 `#2B4B59`、白沫 `#B6D6DF`、铁锈口 `#6C4E3A`、湿钢板 `#5C7080`、亮顶沿 `#9DB7C9`、旧铜铆钉 `#A87B49`。
- **抠图底色规则**：全部 6 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 三闸升降铁水闸门扇与铜链（3 段）

- **用途**：装饰 `lock14(14,1..10)`、`lock40(40,1..10)`、`lock70(70,1..10)` 三座垂直水闸，强化开/闭状态与时序青导通语义。
- **输出文件**：`art/sluice_gate_leaf.png`
- **尺寸规格**：`96×64`（横排 3 段 × 1 行，每段 `32×64`：顶部卷扬链头 / 中段铆接闸板 / 底部密封橡胶铁边）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：工业暗蓝 `#283449`、金属中色 `#43536A`、金属亮部 `#758599`、铁锈棕 `#895447`、时序青 `#45D6CF`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art vertical sluice gate kit (96x64 total, 3 equal 32x64 tiles side by side: left=top hoist cap with thick rusted iron chains #895447, center=repeatable riveted dark blue steel gate leaf #283449/#43536A with vertical reinforcement ribs and crisp bevel highlights #758599, right=heavy bottom sealing lip with a subtle glowing chrono-cyan status slit #45D6CF), East Ring industrial gothic pixel art, dark crisp outer outline (#10131F), NO grid lines, NO anti-aliasing, NO text, NO characters, solid flat #FF00FF magenta background.
```
- **质检要点**：中段上下边缘必须可无缝竖向平铺以适配 `HeightTiles = 10`（`320px` 高），底部密封边平整。

---

## 2. 错位闸墩与实心门槛石砌组件（3 段）

- **用途**：装饰 Seg 1 堰墩 `(11..13,9..11)`、Seg 2 闸前墩 `(38..39,10..11)` 与三座闸门的 `R11` 实心门槛 `#`，与轻薄单向格栅形成鲜明材质对比。
- **输出文件**：`art/sluice_weir_pier.png`
- **尺寸规格**：`96×64`（横排 3 段 × 1 行，每段 `32×64`：左墩肩 / 中墩砌体 / 实心门槛块）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：冷湿青岩 `#465562`、受光顶沿 `#869BAA`、深青苔 `#2F4240`、深层阴影 `#191F30`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art solid stone sluice weir pier tileset (96x64 total, 3 equal 32x64 tiles: left beveled wet stone pier shoulder facing water, center heavy cut masonry block with dark mortar seams and damp moss #2F4240, right reinforced solid gate sill block with bolted iron edge cap), cool rain-soaked blue-gray stone (#465562), crisp lit top stone bevel (#869BAA), deep navy shadow (#191F30), crisp outer outline (#10131F), clearly solid and heavy, NO grid lines, NO anti-aliasing, NO characters, solid flat #FF00FF magenta background.
```
- **质检要点**：整体厚重坚实，玩家一眼能区分“不可穿透实心闸墩 `#`”与“可下穿/上跳单向格栅 `=`”。

---

## 3. 单向铁格栅踏板与续跑桥板（3 段）

- **用途**：覆盖全房单向台 `=`（包括 `R07` 高架桥、`R09` 错位中栅与三闸 `R09/R10` 门槛格栅/续跑台）。
- **输出文件**：`art/sluice_grate_runway.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左端 / 中段 / 右端，顶沿严格对齐第 0 行像素）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：湿钢板 `#5C7080`、亮顶沿 `#9DB7C9`、旧铜铆钉 `#A87B49`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art thin one-way iron grate runway sheet (96x32 total, 3 equal 32x32 tiles: left end bracket, center repeatable perforated grate plank, right end bracket), wet slate steel (#5C7080) with subtle aged brass rivets (#A87B49) and a crisp bright walkable top edge (#9DB7C9) strictly aligned along the very top pixel row, airy thin silhouette clearly distinct from heavy stone blocks so players know they can jump up through or drop down through it, NO borders, NO anti-aliasing, NO characters, solid flat #FF00FF magenta background.
```
- **质检要点**：高亮行走顶沿必须对齐最顶端像素行，下方镂空感强，保证 120Hz 碰撞面与视觉完全一致。

---

## 4. 排水槽暗铜尖刺与起跳预警沿（3 段）

- **用途**：替换/增强三段 `R11` 尖刺槽（`19..21`, `34..37`, `45..48`, `64..67`, `74..77`）及其两侧“起跳预览”警示边沿。
- **输出文件**：`art/sluice_trough_spikes.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`：左侧起跳警示沿 / 中段尖刺排 / 右侧落地警示沿）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铁锈铜 `#6C4E3A`、冷钢尖刃 `#9DB7C9`、琥珀警示漆 `#E6AD59`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art hazard trough sprite sheet (96x32 total, 3 equal 32x32 tiles: left=flat wet metal takeoff warning curb with diagonal amber hazard stripe #E6AD59, center=sharp riveted dark copper and cold steel drain spikes #6C4E3A/#9DB7C9 pointing straight upward from the floor, right=matching landing warning curb), crisp readable silhouette for a fast precision platformer, dark outer outline (#10131F), NO borders, NO anti-aliasing, NO blood, NO characters, solid flat #FF00FF magenta background.
```
- **质检要点**：尖刺轮廓锐利、高对比度，且左右警示条与 `15..18 / 30..33 / 41..44 / 58..63 / 71..73` 起跳预览区视觉语义一致。

---

## 5. 竞渡水道纵向落雨溢流与泡沫循环帧（4 帧）

- **用途**：挂载于三闸后方背景柱与排水口，营造“落雨竞渡”的持续动感并向右引导前进视线。
- **输出文件**：`art/sluice_rain_spillway.png`
- **尺寸规格**：`128×64`（横排 4 帧 × 1 行，每帧 `32×64`，无缝向下倾泻循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗渠水 `#2B4B59`、白沫 `#B6D6DF`、微弱时序青 `#45D6CF`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art sprite sheet (128x64 total, 4 equal 32x64 frames) of cool dark rainwater (#2B4B59) spilling rapidly downward as a thin misty waterfall curtain with crisp vertical pale cyan foam streaks (#B6D6DF) and tiny splashes at the bottom edge, faint East Ring chrono-cyan shimmer (#45D6CF), seamless looping animation for a dark industrial sluice background layer, low enough contrast not to obscure foreground players or gates, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background around the water column.
```
- **质检要点**：四帧循环流畅无跳帧，明度压低不抢前景尖刺和角色轮廓。

---

## 6. 出口远景滑索塔与 `stage-2` 双环钟厅剪影

- **用途**：挂载于东端 `x=70..85` 露台外侧视差层，预告离开 `sluice-run` 后乘滑索衔接主线 `stage-2`（双重因果）。
- **输出文件**：`art/sluice_bg_zipline_stage2.png`
- **尺寸规格**：`512×320`（单张视差远景剪影）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：雾蓝灰 `#3C515E`、暗铁楼体 `#283640`、琥珀窗灯 `#E6B86E`、微弱时序青 `#45D6CF`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of an East Ring industrial rain-drenched zipline launch tower sloping downward rightward toward a vast twin-ring clockwork hall complex (foreshadowing Dual Causality), riveted iron cables, wet slate roofs, tiny warm amber grate windows (#E6B86E) and one faint distant chrono-cyan ring beacon (#45D6CF), muted misty blue-gray palette (#3C515E, #283640), flat low-contrast background layer, NO characters, NO sky gradient, NO text, NO anti-aliasing, solid flat #FF00FF magenta background behind the skyline.
```
- **质检要点**：滑索钢缆自左上向右下倾斜，明确指引向右离开本房进入 `stage-2`。
