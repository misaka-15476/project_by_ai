# `stage-3`（破盾连斩 · 熔炉攻防坡）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\stage-3\art\`）。
> 全部 6 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环熔炉前哨 × 工业哥特像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#D8D6C9` 骨白、`#45D6CF` 时序青、`#DD534E` 敌对朱红、`#895447` 铁锈棕、`#E6AD59` 琥珀灯、熔炉余烬橘 `#D96B2B`、暗铜 `#8C5C38`。
- **抠图底色规则**：透明叠加的剪影、瓦片、掩体、管道、灯具必须使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化光晕溢色、无地面投影）。

---

## 1. 远景中继熔炉剪影与输能管线（预告 `forge`）

- **输出文件**：`art/stage_3_bg_forge_silhouette.png`
- **尺寸规格**：`640×384`（单张视差远景剪影，挂载于右端 `x=42..64` 东堡后方）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗钢灰 `#2D3542`、焦锈棕 `#5C3B2E`、炉口余烬橘 `#D96B2B`、微琥珀 `#E6AD59`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (640x384) of a colossal East Ring relay furnace complex with heavy vertical smokestacks, thick overhead copper energy conduits running horizontally toward the right, and faint glowing ember slits (#D96B2B, #E6AD59) inside dark riveted iron arches (#2D3542, #5C3B2E), industrial gothic palette, clean crisp pixel grid, flat distant layer with NO characters, NO sky gradient, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：右侧管道视觉动势须明显向右汇聚，预示下一房 `forge` 的中继熔炉；余烬光槽不要溢出柔光到 `#FF00FF`。

---

## 2. 熔炉攻防坡平台与单向炉顶走道瓦片（4 段）

- **输出文件**：`art/stage_3_furnace_platforms.png`
- **尺寸规格**：`128×32`（横排 4 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铸铁蓝灰 `#3A4656`、受光钢沿 `#758599`、铆钉铜 `#8C5C38`、炭黑 `#191F30`
- **Gemini Prompt**：
```text
4-tile horizontal pixel art platform sheet (128x32 total, 4 equal 32x32 tiles in one row): first 2 tiles are thin perforated cast-iron one-way catwalk grates with copper underside brackets (#3A4656, #8C5C38) for ballistic gallery and upper roof backline, last 2 tiles are heavy solid bolted furnace heat-shield roof slabs (#191F30, #43536A) with crisp bright walkable steel top edges (#758599), clear visual distinction between drop-through grates and bulletproof solid slabs, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：前 2 段铁格栅一眼可读「可下穿单向台」，后 2 段厚钢板一眼可读「防弹实体炉罩/烟道」。

---

## 3. 护墙掩体与隔墩石铁垛（`(9,13..14)` 与 `(36,13..14)`）

- **输出文件**：`art/stage_3_shield_parapet.png`
- **尺寸规格**：`32×64`（单张，两格高）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：锻钢板 `#43536A`、暗铜包角 `#8C5C38`、受光顶边 `#758599`、炮火焦痕 `#261A19`
- **Gemini Prompt**：
```text
2D side-view pixel art heavy riveted steel-and-ashlar blast parapet cover block (32x64, two tiles tall) reinforced with dark copper corner brackets (#8C5C38), gray-blue iron plates (#43536A), crisp top highlight (#758599), and a small scorch crater mark (#261A19) on its RIGHT vertical face from absorbing turret energy bolts, East Ring foundry aesthetic, dark outer outline (#10131F), NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：弹痕朝向**右侧**（面向 `s3-t1` 与 `s3-e2`），传达「躲在此处左侧安全」。

---

## 4. 铜质中继导向管段（横管 / 弯头 / 阀门，3 段）

- **输出文件**：`art/stage_3_conduit_pipes.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暗铜 `#8C5C38`、高光黄铜 `#C48F55`、铁锈影 `#5C3B2E`、时序青/琥珀指示灯 `#E6AD59`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art industrial conduit pipe sheet (96x32 total, 3 equal 32x32 tiles): tile 1 straight horizontal riveted copper pipe with a tiny amber pressure lens (#E6AD59), tile 2 90-degree bent copper elbow pipe, tile 3 heavy iron valve collar junction, dark outlines (#10131F), East Ring foundry palette (#8C5C38, #C48F55, #5C3B2E), crisp pixel art, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：沿东堡与高空走道铺设，视觉指引玩家去向下一房 `forge` 的中继灯。

---

## 5. 重锤空场警示地板镶边与破盾徽记（2 段）

- **输出文件**：`art/stage_3_hammer_court_decal.png`
- **尺寸规格**：`64×32`（横排 2 段 × 1 行，每段 `32×32`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：铁灰 `#3A4656`、暗朱红警示漆 `#B5453E`、余烬铜 `#B87039`、深缝 `#10131F`
- **Gemini Prompt**：
```text
2-tile horizontal pixel art floor trim decal sheet (64x32 total, 2 equal 32x32 tiles): tile 1 heavy foundry arena floor plate with cracked center and faint faded crimson hazard chevron paint (#B5453E) warning of heavy hammer slams, tile 2 cracked stone-iron threshold tile with a small weathered broken-shield brass emblem (#B87039) inset into the steel, East Ring industrial gothic style, crisp pixel art, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：低饱和度不抢前景敌人/弹幕对比度，提示 `dojo-hammer` 砸击落点区与破盾主题。

---

## 6. 出口熔炉门罩壁灯（`(59..62,9)` 下方，2 帧）

- **输出文件**：`art/stage_3_portal_lamp.png`
- **尺寸规格**：`64×32`（横排 2 帧 × 1 行，每帧 `32×32`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：黑铁罩 `#2D353C`、暖琥珀芯 `#E6AD59`、亮芯 `#FFE5A6`、暗铜边 `#8C5C38`
- **Gemini Prompt**：
```text
2-frame horizontal pixel art sprite sheet (64x32 total, 2 equal 32x32 frames) of a bolted industrial iron bulkhead wall lamp hanging beneath a furnace portal roof, dark copper cage (#8C5C38) enclosing a warm amber relay bulb (#E6AD59), frame 1 dim steady amber glow, frame 2 brighter pulse (#FFE5A6) strictly inside the glass bulb (no outer halo bleeding onto background), dark outline (#10131F), crisp pixel art, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：两帧呼吸灯严格限制在灯罩玻璃内，禁止柔光晕边污染品红底色。
