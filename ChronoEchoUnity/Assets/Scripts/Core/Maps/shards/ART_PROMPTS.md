# `shards`（碎星高架 · 裂片高架）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\shards\art\`）。
> 全部 5 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环断裂高架 × 玻璃反光信号塔像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房裂片高架 / 救援窝 / 镜背反光变体**：碎裂钢青 `#556C7E`、玻璃高光 `#B6E6F2`、暖帆布 `#A87B56`、救援暖灯 `#F2C478`、干扰紫琥 `#C968B0`、旧铜框架 `#9F7546`。
- **抠图底色规则**：全部 5 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 裂片高架单向断轨格栅（3 段）

- **输出文件**：`art/shards_fractured_rail_platforms.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：碎裂钢青 `#556C7E`、玻璃高光 `#B6E6F2`、旧铜框架 `#9F7546`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left broken end, center truss, right broken end) of elevated fractured steel railway viaduct grates (#556C7E) with brass rivets (#9F7546), delicate pale cyan reflected sky highlights (#B6E6F2) along the crisp walkable top edge strictly aligned on the top pixel row, airy jump-through/drop-through silhouette connecting cleanly from rift viaduct tracks, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：清晰区分可下穿 `=` 断轨台与实心 `#` 残桥板（`R12(64..75)` 与 `R08(75..78)`）。

---

## 2. 桥下救援窝生活感布景（4 件道具）

- **输出文件**：`art/shards_rescue_alcove_props.png`
- **尺寸规格**：`128×32`（横排 4 件 × 1 行，每件 `32×32`，底部对齐地面）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暖帆布 `#A87B56`、救援暖灯 `#F2C478`、铁锈棕 `#895447`、工业暗蓝 `#283449`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
4-prop horizontal pixel art sheet (128x32 total, 4 equal 32x32 tiles bottom-aligned) for a sheltered under-bridge rescue nook: (1) patched warm canvas rain-tarp awning (#A87B56), (2) wooden supply crate with coiled rope and glowing amber lantern (#F2C478), (3) brass signal-worker toolchest and small tin thermos, (4) folded canvas cot bedroll (#283449, #A87B56); warm cozy lived-in contrast under cold industrial steel beams, NO characters, NO borders, NO ground shadows, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：挂载于 `R16(60..72)` 与 `R18(55..75)` 桥下救援窝，体现《Alice in Cradle》式安全避难生活感与上桥战场的冷暖反差。

---

## 3. 信号塔水坝反光立面（对齐 `Stamp("Dam", 90, 6, 8, 4)`）

- **输出文件**：`art/shards_signal_dam_glass_frame.png`
- **尺寸规格**：`256×128`（单张建筑立面，精确对应 `8×4` 格 `x=86..94, y=2..6`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：玻璃高光 `#B6E6F2`、时序青 `#45D6CF`、碎裂钢青 `#556C7E`、旧铜框架 `#9F7546`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2D side-view pixel art architectural facade (256x128) of an East Ring upper signal-tower dam chamber framed in riveted iron and weathered brass (#556C7E, #9F7546) inlaid with tall cracked mirror-glass sluice panes reflecting faint cyan starlight (#45D6CF, #B6E6F2), subtle hollow doorway bay at the left edge for a breakable copper seal, crisp industrial pixel grid foreshadowing a mirrored corridor ahead, NO characters, NO text, NO anti-aliasing, solid flat #FF00FF magenta background outside the facade.
```
- **质检要点**：左侧预留与 `Copper(86, 3..4)` 铜木封板衔接的破口位，玻璃裂面反光自然预告下一房 `mirror`（镜背密道）。

---

## 4. 干扰无人机 EMP 脉冲弧光帧（4 帧）

- **输出文件**：`art/shards_jammer_pulse_ring.png`
- **尺寸规格**：`128×32`（横排 4 帧 × 1 行，每帧 `32×32`，无缝循环）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：干扰紫琥 `#C968B0`、时序青 `#45D6CF`、琥珀灯 `#E6AD59`、亮白芯 `#EEF7FF`
- **Gemini Prompt**：
```text
4-frame horizontal pixel art VFX sprite sheet (128x32 total, 4 equal 32x32 frames) of crackling electromagnetic interference static arcs and broken concentric pulse ticks in magenta-violet (#C968B0), cyan (#45D6CF) and amber warning sparks (#E6AD59), seamless looping signal-jammer aura effect, crisp hard-edged pixel art, NO soft glow gradients, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：色相与普通炮塔橙红弹幕清晰区分，辅助玩家从高台 `R08(51..57)` 直观识别 `dojo-drone(68, 8)` 的 `135px` 干扰圈。

---

## 5. 出口远景镜背折廊与星轨碎塔剪影（预告 `mirror`）

- **输出文件**：`art/shards_bg_mirror_ridge.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于东端 `x=82..98` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：深层阴影 `#191F30`、工业暗蓝 `#283449`、碎裂钢青 `#556C7E`、玻璃高光 `#B6E6F2`、琥珀灯 `#E6AD59`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of tilted broken skybridge viaduct arches (#283449, #556C7E) beside giant angled mirror-glass gallery walls catching sharp pale cyan diagonal reflections (#B6E6F2) and tiny distant amber beacon lights (#E6AD59), clean crisp pixel grid, low-contrast background skyline foreshadowing a mirrored secret passage ahead, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background behind the silhouettes.
```
- **质检要点**：倾斜镜面折廊剪影辨识度高，清晰预告 `shards` → `mirror`（镜背密道）过渡。
