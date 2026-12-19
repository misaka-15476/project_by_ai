# CHRONO-ECHO // 时序回响
## Unity 2D 企业级重构方案 & Gemini 美术资产生产规范

我查看了当前工程的 `src/core`、`src/game`、`src/content` 和 `tests`。现在这个项目已经积累了相当有价值的技术实现，包括 120Hz 固定步长仿真、CCD 连续碰撞检测、残影录制回放、弹反、双阶段 Boss、关卡安全校验和跨帧率确定性测试。

**建议保留这些经过验证的玩法与算法，全面升级美术资产、表现层、编辑器工具链和工程架构。**

最终将项目定位为：

> **《CHRONO-ECHO // 时序回响》是一款基于 Unity 2D URP 开发的赛博朋克像素动作平台游戏，以时序残影协作和精准弹反为核心玩法，采用独立于 Unity 引擎的 120Hz 确定性仿真架构，支持输入回放、状态哈希验证、自定义关卡与运行时技术透视。**

这会非常适合游戏客户端开发、Unity 开发、游戏玩法程序、技术美术相关方向的实习面试。

---

# 第一部分：美术升级总体方案

## 1.1 美术方向

建议采用 **「废墟工业 × 低饱和赛博朋克 × 手绘像素动画」** 的统一视觉风格。

美术关键词：

- 16-bit / 32-bit 手绘像素艺术
- 废弃的时间实验设施
- 巨型机械钟、工业管道、断裂电缆
- 深蓝黑色环境与暖色锈蚀金属
- 青色时序能量、朱红色敌对信号
- 不对称机械结构
- 有重量感的角色关键帧动画
- 克制的局部发光与环境叙事

### 如何降低「AI 味」和「程序味」

| 容易产生廉价感的设计 | 本项目采用的设计 |
|---|---|
| 角色由矩形、圆形拼接 | 有明确轮廓、服装结构和装备细节的像素角色 |
| 全屏高饱和霓虹灯 | 低饱和环境，局部高亮交互物 |
| 所有材质光滑干净 | 锈蚀、划痕、缺损、油污和维修痕迹 |
| 大量相同墙砖重复排列 | 多套边角、破损和随机变化 Tile |
| 所有攻击都是几何圆弧 | 手绘刀光、断裂像素、非对称冲击轮廓 |
| 背景只有渐变和网格 | 有空间纵深和故事线索的多层工业遗迹 |
| 动画匀速、机械插值 | 蓄力、爆发、拖尾、回收等关键姿态 |
| 所有物体都在发光 | 发光只服务于危险、交互和时序能力 |

### 统一世界观设计

**主角 ECHO-07**

一名从时间实验设施中苏醒的逃亡者。

- 深蓝灰短外套。
- 米白色非对称机械面罩。
- 一条短而破损的青色围巾。
- 右臂为机械义肢。
- 背部携带小型时序核心。
- 武器为带有青色能量刃的短刀。
- 身体稍微前倾，具有敏捷刺客的轮廓。

**Boss ARCHON-0**

负责维护时间设施秩序的失控机械审判者。

- 白色陶瓷装甲。
- 暗红色单眼。
- 背后悬浮破损机械钟环。
- 右臂为巨型时序长枪。
- 第二阶段装甲开裂，红色核心暴露，展开正面能量盾。

这样即使没有剧情对话，玩家也能从造型理解双方的关系。

---

## 1.2 统一色板

建议将以下色板固定下来，所有 Gemini 出图使用同一套。

| 用途 | HEX | 说明 |
|---|---|---|
| 最深轮廓 | `#10131F` | 角色和机械外轮廓 |
| 深层阴影 | `#191F30` | 背景暗部 |
| 工业暗蓝 | `#283449` | 钢铁墙体 |
| 金属中间色 | `#43536A` | 装甲、机械结构 |
| 金属亮部 | `#758599` | 边缘反光 |
| 骨白色 | `#D8D6C9` | 面罩、陶瓷装甲 |
| 主角青色 | `#45D6CF` | 主角、残影、时序能力 |
| 青色高光 | `#B1F5E5` | 弹反、能量刃 |
| 敌对朱红 | `#DD534E` | 敌人、危险提示 |
| 暗红阴影 | `#803944` | Boss 装甲裂缝 |
| 铁锈棕 | `#895447` | 环境老化 |
| 琥珀黄色 | `#E6AD59` | 检查点、机关提示 |
| 抠图专用 | `#FF00FF` | 仅用于待移除的背景 |

允许在上述颜色基础上增加少量过渡色，最终游戏图集建议控制在 24～36 种主要颜色。

---

# 第二部分：8 张合图美术资源清单

建议直接生产 **8 张母图**，覆盖四个现有关卡的主要视觉需求。

## 2.1 图集总表

| 编号 | 文件名 | 主要内容 | 建议母图尺寸 | 网格 | 切片数 |
|---|---|---|---|---|---:|
| 01 | `Hero_Master.png` | 主角全套动作 | 2048×2048 | 8×8 | 64 |
| 02 | `Enemies_Master.png` | 三种敌人及战斗动作 | 2048×2048 | 6×6 | 36 |
| 03 | `Archon_Master.png` | Boss 身体拆件、武器、阶段变化 | 2048×2048 | 4×4 | 16 |
| 04 | `Tileset_Master.png` | 地形、墙体、平台、尖刺 | 2048×2048 | 8×8 | 64 |
| 05 | `Props_Master.png` | 机关、检查点、交互道具、HUD | 2048×2048 | 6×6 | 36 |
| 06 | `VFX_Master.png` | 刀光、弹反、爆炸、残影特效 | 2048×2048 | 8×8 | 64 |
| 07 | `Background_Far.png` | 天空与远景工业城市 | 2048×2304 | 1×2 | 2 |
| 08 | `Background_Near.png` | 中景工业设施与前景遮挡 | 2048×2304 | 1×2 | 2 |
| | **合计** | | | | **284** |

这里的 284 是规划切片数量，并不意味着 Gemini 一次就能准确生成全部可用素材。尤其是连续动画和无缝 Tile，需要进行尺寸校正、逐帧检查和局部返修。

**生产建议：先生成 01 号主角图，再把它作为后续所有图集的风格参考图。**

---

# 第三部分：可以直接发送给 Gemini 的生图提示词

以下内容可以直接复制。

## 3.1 所有图集共用的风格前缀

每生成一张图，都先粘贴下面这段，再追加对应图集的专属提示词。

```text
You are a professional senior pixel artist creating production-ready
2D game assets for an original indie action platformer called
CHRONO-ECHO.

ART DIRECTION:

Hand-crafted 16-bit / 32-bit pixel art.
Dark industrial science-fiction ruins.
Abandoned temporal research facility.
Weathered steel, chipped ceramic armor, rust, broken machinery,
subtle atmospheric storytelling.

The visual identity must feel like a carefully art-directed indie game
created by a dedicated human pixel artist.

Use intentional pixel clusters, crisp hard edges, carefully designed
silhouettes, limited color ramps, selective outlining, asymmetrical
details and controlled contrast.

Primary palette:
#10131F #191F30 #283449 #43536A #758599 #D8D6C9
#45D6CF #B1F5E5 #DD534E #803944 #895447 #E6AD59

Cyan represents temporal energy and the protagonist.
Vermilion red represents enemies and danger.
Warm amber represents interactive machinery and checkpoints.

STRICT REQUIREMENTS:

Original character and environment designs.
Orthographic 2D side-view game assets.
Consistent pixel density across all sprites.
No anti-aliasing.
No smooth gradients on sprites.
No vector illustration.
No 3D rendering.
No photorealism.
No glossy mobile-game style.
No excessive neon.
No excessive bloom.
No blurry edges.
No random decorative particles.
No concept art presentation.
No written labels, letters, numbers, logos or watermarks.
No visible grid lines or cell borders.

For sprite sheets, every cell must contain one separate sprite,
with exact equal spacing and consistent alignment.

The background of every removable sprite sheet must be perfectly
flat solid chroma-key magenta #FF00FF, with no texture, no shadows,
no vignette and no lighting variation.

Never use magenta inside the actual artwork.

Output only the requested game asset image.
```

后续生成时上传第一张主角图，并追加：

```text
Use the attached image as the established art direction reference.
Preserve its pixel density, outline thickness, material rendering,
lighting direction and color palette.

Do not redesign the established visual language.
```

---

## 3.2 图集 01：主角全动作图集

**文件名：** `Hero_Master.png`

这是整个项目最重要的一张图。面试现场玩家对游戏品质的第一印象，主要来自角色的剪影、跑动、冲刺和攻击反馈。

### 切片安排

每行 8 格，从左到右排列，行号从上到下。

| 行 | 动画 | 帧数 | 命名 |
|---|---|---:|---|
| R1 | 待机呼吸、围巾摆动 | 8 | `hero_idle_00~07` |
| R2 | 奔跑完整循环 | 8 | `hero_run_00~07` |
| R3 | 起跳 4 帧、下落 4 帧 | 8 | `hero_jump_00~03`、`hero_fall_00~03` |
| R4 | 滑墙 4 帧、蹬墙跳 4 帧 | 8 | `hero_wall_00~03`、`hero_walljump_00~03` |
| R5 | 冲刺启动、爆发、收势 | 8 | `hero_dash_00~07` |
| R6 | 水平斩击 | 8 | `hero_slash_00~07` |
| R7 | 向上斩击 4 帧、向下斩击 4 帧 | 8 | `hero_slash_up_00~03`、`hero_slash_down_00~03` |
| R8 | 受击 3 帧、死亡 5 帧 | 8 | `hero_hurt_00~02`、`hero_dead_00~04` |

### Gemini 专属提示词

```text
TASK: Create a production-ready pixel art character animation
sprite sheet.

Canvas: 2048 x 2048 pixels.
Layout: exactly 8 columns and 8 rows.
Total: exactly 64 equally sized square cells.
Each cell occupies 256 x 256 pixels.

Each cell should look like a 64 x 64 native pixel-art sprite
enlarged by nearest-neighbor scaling.

CHARACTER DESIGN:

ECHO-07, an agile escaped temporal research subject.
A slim athletic masked swordsman.
Short asymmetric dark navy industrial jacket.
Off-white chipped mechanical half-mask.
Single narrow cyan visor.
Short torn turquoise scarf.
Mechanical right forearm.
Small circular temporal core on the upper back.
Compact dark boots.
A short mechanical blade with a cyan cutting edge.

The character must have a recognizable silhouette even at small size.
Use approximately 30 to 34 native pixels for standing body height.
Leave generous empty space around the character for attacks.

All sprites face RIGHT.
Maintain exactly the same costume, anatomy, proportions,
mask, scarf, weapon and character scale throughout all 64 frames.

Keep the standing foot baseline consistent at approximately
85 percent of each cell height.
Keep the body root horizontally centered.

ANIMATION ROWS, TOP TO BOTTOM:

Row 1: 8-frame subtle breathing idle loop, scarf gently moving.

Row 2: 8-frame fast athletic running cycle, clear contact,
passing and airborne poses, strong forward lean.

Row 3: first 4 frames jumping upward,
last 4 frames falling downward.

Row 4: first 4 frames sliding against a wall on the right,
last 4 frames pushing away from that wall.

Row 5: 8-frame horizontal dash to the right,
anticipation, compressed body, explosive extension,
streamlined dash and controlled recovery.

Row 6: 8-frame powerful horizontal sword attack,
anticipation, wind-up, fast strike, follow-through and recovery.

Row 7: first 4 frames sword attack upward,
last 4 frames sword attack downward.

Row 8: first 3 frames taking damage,
last 5 frames collapsing and breaking into mechanical fragments.

Every frame must represent a meaningful animation pose.
Do not repeat identical poses.

Do not paint large energy slash arcs, dash trails or explosions.
These effects will be provided by a separate VFX sheet.

Keep all artwork completely inside its own cell.

Perfect flat #FF00FF background.
No visible grid lines.
No text.
```

### Unity 使用方式

- 最终单帧规格建议 `64×64 px`。
- `Pixels Per Unit = 32`。
- 主角身体约 30～34 px 高。
- 保持现有逻辑碰撞体 `20×30 px`。
- 左右移动使用 `SpriteRenderer.flipX`。
- 八方向冲刺使用冲刺姿态和方向性拖尾组合。
- 残影直接复用主角图集，通过材质进行青色重映射。
- 弹反成功复用斩击动作和专属特效。

不需要额外绘制一套残影角色。

---

## 3.3 图集 02：三种敌人动画图集

**文件名：** `Enemies_Master.png`

对应当前源码中的三种敌人：

- `turret` — 自动炮塔。
- `shield` — 持盾机械守卫。
- `stalker` — 追猎机械兽。

### 切片安排

| 行 | 内容 | 帧数 |
|---|---|---:|
| R1 | 炮塔待机 3 帧、瞄准蓄力 3 帧 | 6 |
| R2 | 炮塔开火 3 帧、损毁 3 帧 | 6 |
| R3 | 持盾守卫行走 | 6 |
| R4 | 持盾防御 2 帧、破防 2 帧、死亡 2 帧 | 6 |
| R5 | 追猎者奔跑 | 6 |
| R6 | 追猎者扑击 3 帧、损毁 3 帧 | 6 |

### Gemini 专属提示词

```text
TASK: Create a pixel-art enemy animation sprite sheet for a
side-scrolling industrial science-fiction action game.

Square canvas.
Exactly 6 columns and 6 rows.
Exactly 36 equal square cells.
Each cell represents a 64 x 64 native pixel-art sprite.

Use a perfectly solid #FF00FF background.

All enemies face RIGHT.
Keep the same floor baseline and consistent pixel density.
Use dark steel, worn off-white armor, rust and small red sensor lights.

ENEMY A: Automated sentry turret.
Low heavy mechanical base, compact rotating cannon,
red targeting lens, exposed recoil mechanism,
worn armor plates and maintenance scratches.

Row 1: 3 idle scanning frames followed by
3 charging and aiming frames.

Row 2: 3 firing and recoil frames followed by
3 mechanical destruction frames.

ENEMY B: Armored shield sentinel.
Heavy humanoid security machine.
Large asymmetrical rectangular riot shield,
one glowing red eye, thick hydraulic legs,
exposed vulnerable machinery behind its armor.

Row 3: 6-frame heavy walking cycle with convincing weight.

Row 4: 2 blocking frames, 2 staggered guard-break frames,
2 collapsing destruction frames.

ENEMY C: Mechanical stalker.
Low-profile quadrupedal hunting machine,
long articulated legs, angular predator silhouette,
single red optical sensor, narrow armored spine.

Row 5: 6-frame fast quadrupedal running animation.

Row 6: 3 leaping attack frames followed by
3 mechanical destruction frames.

Maintain identical character design within each enemy type.
All animation poses should be clearly readable.
No projectiles, no explosion clouds, no separate VFX.

Exactly 36 separated sprites, no overlaps.
No labels and no grid lines.
```

### 注意事项

2048 无法被 6 整除。实际处理时建议优先让 Gemini 输出 `1920×1920` 或其他能被 6 整除的尺寸。若返回 2048，则按比例计算网格边界，逐格提取后统一为 `64×64`。

不要直接按 341 px 固定切割，否则后面几列会出现累积偏差。

---

## 3.4 图集 03：ARCHON-0 双阶段 Boss 拆件

**文件名：** `Archon_Master.png`

Boss 是面试演示中最适合展示技术和视觉结合的部分。

建议采用 **分层 Sprite 拆件 + Transform 层级动画 + 状态机驱动**，避免为一个大型 Boss 绘制上百帧完整动画。

### 切片安排

| 行列 | C1 | C2 | C3 | C4 |
|---|---|---|---|---|
| R1 | 完整躯干 | 破损躯干 | 头部正常 | 头部破损 |
| R2 | 左上臂 | 左前臂 | 右上臂 | 右前臂 |
| R3 | 左腿组件 | 右腿组件 | 时序长枪 | 展开长枪 |
| R4 | 机械钟环 | 破损钟环 | 正面能量盾 | 暴露核心 |

### Gemini 专属提示词

```text
TASK: Create a modular cutout pixel-art boss sprite sheet
for a 2D side-scrolling action game.

Canvas: 2048 x 2048 pixels.
Exactly 4 columns and 4 rows.
Exactly 16 equal square cells.
Each cell is 512 x 512 pixels and represents a
128 x 128 native pixel-art workspace.

BOSS DESIGN:

ARCHON-0, a towering mechanical temporal warden.

Ancient industrial machinery combined with ceremonial
off-white ceramic armor.
A single intimidating red eye.
Dark exposed mechanical joints.
Cracked armor plates.
A huge broken mechanical clock halo.
A mechanical temporal lance.
An unstable red energy core.

Elegant but threatening silhouette.
The boss must feel heavy, ancient and dangerous.

IMPORTANT:

This is a modular animation sprite sheet.
Draw isolated individual body parts only.
Do NOT draw a complete assembled character.
All parts belong to the same mechanical boss.
All parts share the same side-view perspective, facing RIGHT.
Keep physical scale consistent between parts.
Leave enough overlapping joint material for skeletal animation.
Do not scale small components to fill their entire cells.

ROW 1:
Cell 1: intact armored torso without head, arms or legs.
Cell 2: same torso with cracked armor and exposed machinery.
Cell 3: intact armored head with narrow red visor.
Cell 4: damaged version of the same head.

ROW 2:
Cell 1: isolated left upper arm.
Cell 2: isolated left forearm with mechanical hand.
Cell 3: isolated right upper arm.
Cell 4: isolated right weapon-holding forearm.

ROW 3:
Cell 1: complete articulated left leg assembly.
Cell 2: complete articulated right leg assembly.
Cell 3: retracted mechanical lance pointing horizontally right.
Cell 4: fully deployed mechanical lance pointing right.

ROW 4:
Cell 1: circular mechanical clock halo without numbers.
Cell 2: cracked and broken version of the same halo.
Cell 3: tall curved frontal energy barrier with segmented edges.
Cell 4: isolated unstable red mechanical energy core.

Flat solid #FF00FF background.
No shadows on the background.
No connector diagrams.
No labels.
No full-body preview.
No visible grid lines.
```

### Unity Boss Prefab 层级

```text
ArchonView
├── Shadow
├── HaloPivot
│   └── ClockHalo
├── RearArmPivot
│   ├── UpperArm
│   └── ForearmPivot
│       └── Forearm
├── RearLeg
├── FrontLeg
├── BodyPivot
│   ├── Torso
│   ├── Core
│   └── HeadPivot
│       └── Head
├── WeaponArmPivot
│   ├── UpperArm
│   └── ForearmPivot
│       ├── Forearm
│       └── LancePivot
│           └── Lance
├── ShieldPivot
│   └── EnergyShield
└── VFXSockets
    ├── Muzzle
    ├── LanceTip
    └── CoreCenter
```

### 对应现有 Boss 状态机

| 仿真状态 | 美术表现 |
|---|---|
| `intro` | 钟环启动，头部红眼亮起 |
| `idle` | 躯干轻微起伏，机械钟环缓慢旋转 |
| `telegraph_lance` | 长枪回收，身体下压，枪尖聚能 |
| `lance_lunge` | 长枪展开，身体前倾，拖尾爆发 |
| `telegraph_volley` | 核心蓄能，钟环加速 |
| `volley_fire` | 后坐力、弹幕发射 |
| `stagger` | 头部垂下，装甲震动，火花喷射 |
| `dead` | 钟环断裂，核心熄灭，零件脱落 |

当前源码中 Boss 生命值降至 `12 HP` 时进入第二阶段，可以直接驱动：

- 躯干切换破损版本。
- 头部装甲切换。
- 核心持续暴露。
- 钟环切换破损版本。
- 根据 `shieldActive` 显示正面能量盾。

Boss 的身体动画和枪尖表现由 Unity 负责，实际攻击判定始终由仿真层计算。

---

## 3.5 图集 04：工业废墟地形 Tile

**文件名：** `Tileset_Master.png`

### 切片安排

单格最终尺寸为 `32×32 px`。

| 行 | 内容 |
|---|---|
| R1 | 实心地形上左、上中、上右、中左、中心、中右、下左、下中 |
| R2 | 下右、四个内凹角、独立方块、水平窄条、垂直窄条 |
| R3 | 8 种实心墙体填充变化 |
| R4 | 8 种破损地表、裂纹、锈蚀变化 |
| R5 | 单向平台左、中、右、独立平台及其破损版本 |
| R6 | 上、下、左、右尖刺及四种破损变化 |
| R7 | 管线、通风口、铆钉板等 8 种背景墙 |
| R8 | 断裂边缘、悬挂电缆、警戒条、碎石等 8 种装饰 |

### Gemini 专属提示词

```text
TASK: Create a functional modular pixel-art industrial tileset
for a 2D side-view platformer.

Canvas: 2048 x 2048 pixels.
Exactly 8 columns and 8 rows.
Exactly 64 square tiles.
Every cell represents a 32 x 32 native pixel-art tile.

Style: abandoned temporal research facility.
Dark steel architecture, chipped concrete,
oxidized metal, bolts, maintenance panels,
broken conduits and faded industrial paint.

Use a clear visual hierarchy:
walkable upper surfaces are lighter and clearly outlined.
Solid ground interiors are darker.
Background walls have reduced contrast.
Dangerous spikes have sharp vermilion warning accents.

Tiles must work together as a seamless modular tilemap.
Maintain consistent edge coordinates.
Do not add padding to connecting solid tiles.
All full solid tiles must fill their cells edge to edge.

For transparent portions use flat solid #FF00FF.

ROW 1:
Top-left, top-middle, top-right,
middle-left, center, middle-right,
bottom-left, bottom-middle solid terrain tiles.

ROW 2:
Bottom-right solid terrain tile,
four different concave inner corners,
one isolated solid block,
one horizontal narrow strip,
one vertical narrow strip.

ROW 3:
Eight seamless solid wall interior variations.
Subtle surface details, no large isolated focal objects.

ROW 4:
Eight walkable top-surface variations with chipped edges,
cracks, rust and worn industrial metal.

ROW 5:
One-way thin metal platform left end, middle, right end,
isolated platform, followed by four damaged variations.
The walkable platform surface is located at the top of the tile.

ROW 6:
Upward, downward, leftward and rightward industrial spikes,
followed by four visually distinct damaged spike variations.

ROW 7:
Eight low-contrast industrial background wall tiles,
pipes, vents, riveted steel panels and cable conduits.

ROW 8:
Eight isolated environmental decoration tiles,
broken edges, hanging cables, caution stripes,
small debris and cracked maintenance panels.

No perspective.
No isometric view.
No characters.
No text.
No grid outlines.
No texture bleeding between cells.
```

### 现有关卡数据映射

现有 `TileType` 可以完整继承。

| 逻辑 ID | 原类型 | Unity 表现 |
|---:|---|---|
| 0 | `EMPTY` | 空白 |
| 1 | `SOLID` | 实心地形 Rule Tile |
| 2 | `SPIKE` | 尖刺危险 Tile |
| 3 | `ONEWAY` | 单向平台 |
| 4 | `GOAL` | 终点装置 Prefab |

其中其他朝向的尖刺先作为备用资产。现有仿真未支持的方向性规则，后续再独立扩展。

建议 Unity 使用 2D Tilemap Extras 的 Rule Tile 或自定义邻接规则处理地形拼接。

地形视觉随机变化可以由 `levelSeed + tileX + tileY` 派生独立的装饰随机值，避免消耗战斗仿真的随机数序列。

---

## 3.6 图集 05：机关、道具与 HUD

**文件名：** `Props_Master.png`

### 切片安排

| 行 | 内容 |
|---|---|
| R1 | 压力板 3 状态、反向压力板 3 状态 |
| R2 | 能量门关闭、开启过程、完全开启，共 6 帧 |
| R3 | 检查点未激活 2 帧、激活 4 帧 |
| R4 | 终点时序传送装置 6 帧 |
| R5 | 时序核心、储能罐、控制台、破损终端、警示灯、电缆箱 |
| R6 | 生命、冲刺、残影、弹反、计时、死亡次数 HUD 图标 |

### Gemini 专属提示词

```text
TASK: Create a production-ready pixel-art interactive objects
and HUD icons sprite sheet.

Exactly 6 columns and 6 rows.
Exactly 36 equal square cells.
Each cell represents a 64 x 64 native pixel-art workspace.

Use industrial machinery from an abandoned temporal research lab.
Dark steel, worn ceramic, subtle rust.
Amber indicates inactive or interactive mechanisms.
Cyan indicates activated temporal machinery.
Red indicates danger.

ROW 1:
A low mechanical pressure plate:
released, halfway pressed, fully pressed.
Then an alternate inverted pressure plate:
released, halfway pressed, fully pressed.

ROW 2:
Six frames of a vertical segmented industrial energy gate,
from completely closed to fully opened.
Keep its outer frame aligned across all frames.
The gate must be suitable for stacking vertically.

ROW 3:
A small mechanical checkpoint beacon.
Two inactive animation frames with dim amber light,
then four active animation frames with a cyan temporal core.

ROW 4:
Six animation frames of a circular temporal exit portal
with a mechanical metal frame and unstable cyan energy.
Maintain identical outer geometry.

ROW 5:
Six separate environmental props:
a temporal energy core,
a damaged cylindrical battery,
a maintenance console,
a broken terminal,
a warning light,
an industrial cable junction box.

ROW 6:
Six clean small pixel-art HUD icons:
health, dash charge, temporal echo,
sword parry, stopwatch, skull death counter.
Each icon must be visually distinct, readable at 16 x 16 pixels,
centered, and without any text.

Exactly one object per cell.
Solid #FF00FF background.
No shadows cast onto the background.
No labels or grid lines.
```

### 使用建议

- 门支持多格拼接，根据现有关卡的宽高数据生成表现。
- 压力板使用逻辑层的激活状态驱动动画。
- 被残影单独踩住时，可添加青色灯带。
- HUD 图标缩放到 `16×16` 或 `24×24`。
- 字体、血条、时间数字、菜单文字由 Unity UI 和 TextMeshPro 实现。

不要让生图模型绘制游戏中文字，后期维护和多语言适配都会非常困难。

---

## 3.7 图集 06：战斗与时序特效

**文件名：** `VFX_Master.png`

这一张对消除程序绘制感非常重要。

### 切片安排

| 行 | 特效 | 帧数 |
|---|---|---:|
| R1 | 青色水平刀光 | 8 |
| R2 | 弹反爆发 | 8 |
| R3 | 冲刺气流和速度拖尾 | 8 |
| R4 | 残影生成与消散 | 8 |
| R5 | 机械敌人爆炸 | 8 |
| R6 | 命中火花 4 帧、金属碎片 4 帧 | 8 |
| R7 | 敌方子弹 4 帧、反弹子弹 4 帧 | 8 |
| R8 | Boss 长枪蓄力 4 帧、护盾破裂 4 帧 | 8 |

### Gemini 专属提示词

```text
TASK: Create a hand-animated pixel-art combat VFX sprite sheet
for a fast 2D action platformer.

Canvas: 2048 x 2048 pixels.
Exactly 8 columns and 8 rows.
Exactly 64 equal square cells.
Each cell represents a 64 x 64 native pixel-art workspace.

Only isolated special effects.
No characters, weapons or environments.

Use bold graphic silhouettes and carefully placed pixel clusters.
Each sequence must show clear timing:
anticipation, impact, expansion, fragmentation and disappearance.

Use sharp hard-edged pixels.
No smooth transparency gradients.
No photographic fire.
No soft airbrush glow.
No excessive bloom.

Use negative space and broken irregular shapes.
Avoid perfect mathematical circles and uniform geometric shapes.

ROW 1:
8-frame cyan sword slash arc facing right.
A thin initial streak expands into a powerful crescent,
then breaks into small angular fragments.

ROW 2:
8-frame successful parry impact.
A tiny white contact point, explosive asymmetric starburst,
cyan sparks and broken energy fragments.

ROW 3:
8-frame fast horizontal dash wake moving to the right,
with tapered broken cyan streaks trailing behind.

ROW 4:
First 4 frames of temporal materialization,
last 4 frames of temporal disintegration.
Fragmented cyan pixels and short horizontal time distortions.

ROW 5:
8-frame mechanical explosion.
White-hot center, amber fragments,
dark smoke clusters and fading debris.

ROW 6:
4 frames of orange metal impact sparks,
4 frames of scattering steel fragments.

ROW 7:
4 frames of a small dangerous red energy projectile,
4 frames of its reflected cyan counterpart.
Keep projectiles centered and consistent in size.

ROW 8:
4 frames of red lance charging energy,
4 frames of a segmented energy shield shattering.

Every effect must remain completely inside its own cell.
Maintain consistent pivot points.

Perfectly solid #FF00FF background.
No visible grid or text.
```

### Unity 表现组合

| 事件 | 表现组合 |
|---|---|
| 普通斩击 | 主角斩击帧 + 刀光序列 + 音效 |
| 成功弹反 | 高亮帧 + 弹反序列 + 6 tick 顿帧 + 轻微震屏 |
| 冲刺 | 冲刺动作 + 拖尾 + 角色历史姿态 |
| 残影出现 | 青色材质 + 时序粒子 + 分解序列 |
| 敌人死亡 | 损毁动作 + 爆炸 + 4 tick 顿帧 |
| Boss 转阶段 | 破损装甲 + 核心亮起 + 屏幕振动 |
| 反弹子弹 | 红色弹体切换青色弹体 + 方向变化 |

现有的 `HITSTOP_PARRY_TICKS = 6`、`HITSTOP_KILL_TICKS = 4` 可以原样复用。

---

## 3.8 图集 07：天空与远景背景

**文件名：** `Background_Far.png`

建议采用上下两张连续横幅，每张独立为 16:9。

| 区域 | 内容 | 视差系数建议 |
|---|---|---:|
| 上半部分 | 阴沉天空、远方光源、云层 | 0.03 |
| 下半部分 | 远方工业城市、巨塔、烟囱 | 0.12 |

### Gemini 专属提示词

```text
TASK: Create a vertically stacked pair of pixel-art parallax
background layers for an original 2D industrial science-fiction
platformer.

The image contains exactly TWO equally sized horizontal panels,
one directly above the other.

Each panel has a 16:9 aspect ratio.
Preferred total canvas: 2048 x 2304 pixels.
Each individual panel: 2048 x 1152 pixels.

Both panels must look like 512 x 288 native pixel art
enlarged with nearest-neighbor scaling.

The two panels are independent background layers intended
to be composited in a game.

TOP PANEL — SKY LAYER:

A cold blue-gray overcast sky above an abandoned industrial city.
Layered pixel-art clouds, distant atmospheric haze,
a pale desaturated break in the clouds,
faint traces of a temporal anomaly.

Very low contrast.
Restrained illumination.
No buildings, no foreground structures.
Fill the entire top panel with sky artwork.
No magenta in the top panel.

BOTTOM PANEL — DISTANT CITY SILHOUETTE LAYER:

An expansive abandoned industrial city skyline.
Distant research towers, chimneys, giant cooling structures,
broken suspended bridges and a monumental damaged clock tower.

Use dark muted blue-gray silhouettes,
very low contrast and atmospheric depth.
Only a few tiny amber lights.

The skyline must have a varied recognizable silhouette.
The area above and between the structures must be perfectly
flat #FF00FF chroma-key background.

Both layers should be horizontally seamless for scrolling.
Match the left and right edges carefully.

Strict orthographic side-scrolling game composition.
No characters.
No playable platforms.
No interface.
No text.
No dividing line between panels.
```

---

## 3.9 图集 08：中景工业设施与前景遮挡

**文件名：** `Background_Near.png`

| 区域 | 内容 | 视差系数建议 |
|---|---|---:|
| 上半部分 | 中景实验室、工业管道、巨型机械 | 0.35 |
| 下半部分 | 前景电缆、横梁、损坏管道 | 1.15 |

### Gemini 专属提示词

```text
TASK: Create two transparent-ready pixel-art parallax layers
for an industrial science-fiction action platformer.

Exactly TWO equally sized horizontal panels stacked vertically.
Each panel is 16:9.

Preferred overall size: 2048 x 2304 pixels.
Each panel represents a 512 x 288 native pixel-art environment.

Both panels must use solid #FF00FF chroma-key background
wherever there is empty space.

TOP PANEL — MIDGROUND INDUSTRIAL FACILITY:

A large abandoned temporal research complex.
Massive cooling pipes, damaged mechanical elevators,
suspended maintenance bridges, giant industrial clock machinery,
broken windows, dark turbine housings and hanging cables.

The architecture should tell a story of a laboratory accident.
Add small signs of wear, repair and abandonment.

Use muted blue steel, faded rust and sparse warm amber lighting.
Medium-low contrast, darker than playable platforms.
Avoid creating obvious walkable foreground surfaces.

Keep open areas between structures so distant sky
and city layers can be visible behind them.

BOTTOM PANEL — FOREGROUND OCCLUSION LAYER:

Very dark foreground silhouettes.
Large disconnected hanging cables, broken overhead beams,
industrial pipes and occasional mechanical brackets.

Restrict most artwork to the outer edges,
upper corners and bottom edges.
Leave at least 75 percent of the central gameplay area empty.

Use near-black blue silhouettes.
No large bright objects.
No solid wall blocking the player.

Both panels must be suitable for horizontal repetition.
The left and right edges must connect naturally.

No characters, no UI, no text, no visible dividing lines.
```

---

# 第四部分：美术资产自动化处理规范

## 4.1 Gemini 出图后需要解决的问题

Gemini 生成合图存在几个现实限制：

1. 输出分辨率不一定严格符合提示词。
2. 网格数量可能错误。
3. 动画角色可能逐帧改变比例。
4. 背景可能接近洋红色，却没有严格等于 `#FF00FF`。
5. Tile 边缘未必真正无缝。

所以应该建立一条轻量级资产处理流水线。

```mermaid
flowchart LR
    A[Gemini 母图] --> B[检查网格与内容]
    B --> C[Python 自动切片]
    C --> D[纯色背景移除]
    D --> E[像素尺寸标准化]
    E --> F[锚点与接缝校正]
    F --> G[Unity 自动导入]
    G --> H[Sprite Atlas 打包]
    H --> I[角色与场景表现]
```

建议原始母图保留在 Unity 的 `Assets` 目录之外，避免未经处理的图片进入资源构建流程。

```text
ArtSource/
├── Gemini/
│   ├── Hero_Master.png
│   ├── Enemies_Master.png
│   ├── Archon_Master.png
│   ├── Tileset_Master.png
│   ├── Props_Master.png
│   ├── VFX_Master.png
│   ├── Background_Far.png
│   └── Background_Near.png
├── Corrected/
├── Palette/
├── Manifests/
└── Tools/
    └── slice_atlas.py
```

---

## 4.2 Python 自动切片脚本

下面这份脚本可以作为第一版离线资产工具使用，支持：

- 按比例划分不整除的网格。
- 自动移除洋红色背景。
- 最近邻缩放。
- 批量输出透明 PNG。
- 自动检查空白切片。
- 保留天空背景。

依赖：

```bash
pip install pillow numpy
```

`slice_atlas.py`

```python
from pathlib import Path

import numpy as np
from PIL import Image


ROOT = Path(__file__).resolve().parent.parent

SOURCE = ROOT / "Gemini"
OUTPUT = ROOT / "Processed"

# 文件名、列数、行数、目标单格宽高
SHEETS = {
    "Hero_Master":      (8, 8, 64, 64),
    "Enemies_Master":   (6, 6, 64, 64),
    "Archon_Master":    (4, 4, 128, 128),
    "Tileset_Master":   (8, 8, 32, 32),
    "Props_Master":     (6, 6, 64, 64),
    "VFX_Master":       (8, 8, 64, 64),
    "Background_Far":   (1, 2, 512, 288),
    "Background_Near":  (1, 2, 512, 288),
}


def remove_magenta(image, tolerance=55):
    pixels = np.array(image.convert("RGBA"))

    rgb = pixels[:, :, :3].astype(np.int32)

    key = np.array([255, 0, 255], dtype=np.int32)
    distance_sq = np.sum((rgb - key) ** 2, axis=2)

    mask = distance_sq <= tolerance ** 2

    pixels[mask] = [0, 0, 0, 0]

    return Image.fromarray(pixels)


def slice_sheet(name, columns, rows, target_w, target_h):
    source_path = SOURCE / f"{name}.png"

    if not source_path.exists():
        print(f"[MISSING] {source_path}")
        return

    output_dir = OUTPUT / name
    output_dir.mkdir(parents=True, exist_ok=True)

    with Image.open(source_path) as original:
        sheet = original.convert("RGBA")

    width, height = sheet.size

    expected_ratio = (columns * target_w) / (rows * target_h)
    actual_ratio = width / height

    if abs(actual_ratio / expected_ratio - 1) > 0.02:
        print(f"[CHECK ASPECT RATIO] {name}")
        return

    for row in range(rows):
        for col in range(columns):
            left = round(col * width / columns)
            right = round((col + 1) * width / columns)

            top = round(row * height / rows)
            bottom = round((row + 1) * height / rows)

            sprite = sheet.crop((left, top, right, bottom))

            preserve_sky = (
                name == "Background_Far" and row == 0
            )

            if not preserve_sky:
                sprite = remove_magenta(sprite)

            sprite = sprite.resize(
                (target_w, target_h),
                Image.Resampling.NEAREST
            )

            if sprite.getchannel("A").getbbox() is None:
                print(f"[EMPTY] {name} R{row + 1} C{col + 1}")

            filename = (
                f"{name}_r{row:02d}_c{col:02d}.png"
            )

            sprite.save(output_dir / filename)

    print(f"[OK] {name}: {columns * rows} sprites")


if __name__ == "__main__":
    for sheet_name, config in SHEETS.items():
        slice_sheet(sheet_name, *config)
```

这份脚本是按上述图集规范编写的示例，尚未对实际生成的母图运行。它不能自动修复模型画错网格、缺失动作帧、角色比例漂移或地形接缝问题。

推荐后续再增加 `atlas_manifest.json`，记录语义名称、动画帧顺序、锚点和每帧时长。

```json
{
  "sheet": "Hero_Master",
  "cellSize": [64, 64],
  "pixelsPerUnit": 32,
  "clips": [
    {
      "name": "hero_idle",
      "row": 0,
      "start": 0,
      "count": 8,
      "ticksPerFrame": 14,
      "loop": true
    },
    {
      "name": "hero_run",
      "row": 1,
      "start": 0,
      "count": 8,
      "ticksPerFrame": 8,
      "loop": true
    },
    {
      "name": "hero_slash",
      "row": 5,
      "start": 0,
      "count": 8,
      "frameTicks": [2, 2, 1, 1, 1, 2, 2, 3],
      "loop": false
    }
  ]
}
```

水平斩击的 8 帧总计 14 tick，正好与当前源码中的 `SLASH_DURATION_TICKS = 14` 对齐。

---

## 4.3 Unity Sprite Editor 导入设置

如果通过 Python 输出独立 PNG，使用 `Sprite Mode = Single`。如果输出标准化母图，使用 `Multiple` 并通过 Sprite Editor 网格切片。

| 参数 | 推荐值 |
|---|---|
| Texture Type | Sprite (2D and UI) |
| Sprite Mode | Single / Multiple |
| Pixels Per Unit | 32 |
| Filter Mode | Point |
| Compression | None |
| Generate Mip Maps | Off |
| Mesh Type | Full Rect |
| Wrap Mode | Clamp |
| sRGB | On |
| Alpha Is Transparency | On |
| Read/Write | Off |

### Sprite Pivot 规范

| 资源 | Pivot |
|---|---|
| 主角 | 脚底中心，初始建议 `(0.5, 0.15)` |
| 敌人 | 脚底或底座中心 |
| Boss 头部 | 颈部连接点 |
| Boss 手臂 | 肩关节、肘关节 |
| Boss 长枪 | 握持点 |
| 地形 Tile | `(0.5, 0.5)` |
| 刀光 | 挥击旋转中心 |
| 子弹 | `(0.5, 0.5)` |
| 爆炸 | `(0.5, 0.5)` |

Pivot 数值应以实际切片后的位置为准。角色各帧必须共享相同的逻辑基准点，避免播放动画时脚底抖动。

### Sprite Atlas 分组

```text
Atlas_Characters
Atlas_Enemies
Atlas_Archon
Atlas_Environment
Atlas_FX
Atlas_UI
```

建议保留 4 px 左右的图集间距，关闭旋转打包和紧密打包，减少像素边缘采样问题。

---

# 第五部分：Unity 2D 企业级工程架构

## 5.1 技术栈

建议以团队可稳定使用的 **Unity 6 LTS 系列**为基线，项目建立时锁定具体 Editor 补丁版本及 Package 版本，由 `ProjectVersion.txt` 和 `packages-lock.json` 记录。

| 模块 | 技术 |
|---|---|
| 引擎 | Unity 6 LTS |
| 编程语言 | C# |
| 渲染 | URP 2D Renderer |
| 像素显示 | Pixel Perfect Camera |
| 输入 | Unity Input System |
| 地图制作 | Tilemap + Rule Tile |
| 角色表现 | SpriteRenderer + 自定义帧动画 |
| Boss 表现 | 分层 Sprite + Transform 动画 |
| 物理 | 自研固定步长 AABB / CCD |
| 配置 | ScriptableObject |
| UI | uGUI + TextMeshPro |
| 编辑器工具 | Custom Editor + EditorWindow + Gizmos |
| 测试 | Unity Test Framework + NUnit |
| 性能分析 | Unity Profiler + ProfilerMarker |
| 资源管理 | Sprite Atlas，按需引入 Addressables |
| 版本管理 | Git + Git LFS |

架构重点是**确定性核心、引擎适配、数据驱动与自动化验证**。当前四关规模无需提前引入 ECS、复杂依赖注入框架或分布式资源系统。

---

## 5.2 总体架构

```mermaid
flowchart TB
    A[Unity Input System] --> B[InputAdapter]
    B --> C[GameSession]
    D[Level ScriptableObject] --> E[LevelCompiler]
    E --> C

    subgraph CORE[纯 C# 确定性仿真层]
        F[120Hz SimulationRunner]
        G[World]
        H[Player Motor]
        I[Echo System]
        J[Combat / Parry]
        K[Enemy / Boss FSM]
        L[Physics / CCD]
        M[Replay / State Hash]

        F --> G
        G --> H
        G --> I
        G --> J
        G --> K
        G --> L
        G --> M
    end

    C --> F

    G --> N[World Snapshot]
    G --> O[Game Events]

    N --> P[Unity Presentation]
    O --> P

    P --> Q[Sprite / Animation]
    P --> R[URP 2D / VFX]
    P --> S[Audio / Camera]
    P --> T[HUD / Debug]

    U[Unity Test Framework] --> CORE
    V[Custom Editor] --> D
```

### 核心边界

仿真层负责：

- 角色位置、速度。
- 重力、跳跃、冲刺。
- 碰撞和伤害。
- 敌人 AI 与 Boss 状态机。
- 残影录制与回放。
- 弹反判定。
- 压力板、门、检查点。
- 录制输入和状态哈希。

Unity 表现层负责：

- 展示角色。
- 播放动画。
- 灯光、粒子、特效。
- 摄像机跟随与震屏。
- UI、音效。
- 输入设备适配。
- 编辑器可视化。

**仿真层禁止依赖 `UnityEngine`。**

这样可以使核心玩法在没有场景、摄像机、动画和渲染的情况下独立执行和测试。

---

# 第六部分：工程目录与 asmdef 分层

## 6.1 推荐目录

```text
ChronoEcho/
├── Assets/
│   └── _Project/
│       ├── Bootstrap/
│       │   ├── GameBootstrap.cs
│       │   ├── CompositionRoot.cs
│       │   └── ChronoEcho.Bootstrap.asmdef
│       │
│       ├── Scripts/
│       │   ├── Core/
│       │   │   ├── Math/
│       │   │   ├── Physics/
│       │   │   ├── Determinism/
│       │   │   ├── Collections/
│       │   │   ├── Contracts/
│       │   │   └── ChronoEcho.Core.asmdef
│       │   │
│       │   ├── Simulation/
│       │   │   ├── World/
│       │   │   ├── Player/
│       │   │   ├── Echo/
│       │   │   ├── Combat/
│       │   │   ├── Enemies/
│       │   │   ├── Boss/
│       │   │   ├── Replay/
│       │   │   └── ChronoEcho.Simulation.asmdef
│       │   │
│       │   ├── Content/
│       │   │   ├── Definitions/
│       │   │   ├── Validation/
│       │   │   ├── Serialization/
│       │   │   └── ChronoEcho.Content.asmdef
│       │   │
│       │   ├── Application/
│       │   │   ├── GameSession.cs
│       │   │   ├── SimulationRunner.cs
│       │   │   ├── ReplayService.cs
│       │   │   └── ChronoEcho.Application.asmdef
│       │   │
│       │   ├── Infrastructure/
│       │   │   ├── Input/
│       │   │   ├── Persistence/
│       │   │   ├── Config/
│       │   │   └── ChronoEcho.Infrastructure.asmdef
│       │   │
│       │   └── Presentation/
│       │       ├── Characters/
│       │       ├── Animation/
│       │       ├── Rendering/
│       │       ├── Camera/
│       │       ├── Audio/
│       │       ├── UI/
│       │       ├── VFX/
│       │       ├── Debug/
│       │       └── ChronoEcho.Presentation.asmdef
│       │
│       ├── Editor/
│       │   ├── LevelDesignerWindow.cs
│       │   ├── LevelValidatorEditor.cs
│       │   ├── ReplayInspectorWindow.cs
│       │   ├── SpriteImportProcessor.cs
│       │   └── ChronoEcho.Editor.asmdef
│       │
│       ├── Tests/
│       │   ├── EditMode/
│       │   └── PlayMode/
│       │
│       ├── Art/
│       │   ├── Characters/
│       │   ├── Enemies/
│       │   ├── Environment/
│       │   ├── Backgrounds/
│       │   ├── VFX/
│       │   ├── Atlases/
│       │   └── Materials/
│       │
│       ├── Audio/
│       ├── Input/
│       ├── Data/
│       │   ├── Levels/
│       │   ├── Balance/
│       │   └── Animations/
│       ├── Prefabs/
│       ├── Scenes/
│       └── Settings/
│
├── ArtSource/
├── Tools/
├── Docs/
├── Packages/
└── ProjectSettings/
```

---

## 6.2 asmdef 依赖关系

| Assembly | 依赖 | 允许 UnityEngine |
|---|---|---|
| `ChronoEcho.Core` | 无项目依赖 | 否 |
| `ChronoEcho.Content` | Core | 否 |
| `ChronoEcho.Simulation` | Core、Content | 否 |
| `ChronoEcho.Application` | Core、Content、Simulation | 否 |
| `ChronoEcho.Infrastructure` | Application、Core、Content、Input System | 是 |
| `ChronoEcho.Presentation` | Core、Simulation、Application、渲染及 UI 包 | 是 |
| `ChronoEcho.Bootstrap` | 上述运行时模块 | 是 |
| `ChronoEcho.Editor` | 所需运行时模块 | 仅 Editor |
| `ChronoEcho.Tests.EditMode` | 核心业务模块、测试框架 | 测试使用 |
| `ChronoEcho.Tests.PlayMode` | 运行时模块、测试框架 | 测试使用 |

### Core.asmdef

```json
{
  "name": "ChronoEcho.Core",
  "rootNamespace": "ChronoEcho.Core",
  "references": [],
  "autoReferenced": false,
  "allowUnsafeCode": false,
  "noEngineReferences": true
}
```

### Simulation.asmdef

```json
{
  "name": "ChronoEcho.Simulation",
  "rootNamespace": "ChronoEcho.Simulation",
  "references": [
    "ChronoEcho.Core",
    "ChronoEcho.Content"
  ],
  "autoReferenced": false,
  "allowUnsafeCode": false,
  "noEngineReferences": true
}
```

`noEngineReferences: true` 非常值得在面试时展示。

如果开发者误将 `Time.deltaTime`、`UnityEngine.Random` 或 `Rigidbody2D` 引入仿真层，程序集编译就会暴露违规依赖。

---

# 第七部分：复用现有 120Hz 确定性核心

## 7.1 现有代码迁移对照表

| 当前 TypeScript 文件 | Unity C# 对应文件 | 迁移策略 |
|---|---|---|
| `core/contracts.ts` | `SimulationConstants.cs`、`Contracts.cs` | 保留常量与数据契约 |
| `core/physics.ts` | `KinematicSolver.cs`、`WorldRaycast.cs` | 原算法移植 |
| `core/hash.ts` | `StateHasher.cs` | 对齐编码和溢出语义 |
| `core/prng.ts` | `Mulberry32.cs` | 对齐无符号位运算 |
| `core/pool.ts` | `FixedPool<T>.cs` | 固定容量对象池 |
| `game/engine.ts` | `SimulationRunner.cs` | 复用累加器 |
| `game/world.ts` | `SimulationWorld.cs` | 保留更新顺序 |
| `game/player.ts` | `PlayerMotor.cs` | 原手感参数移植 |
| `game/echo.ts` | `EchoRecorder.cs`、`EchoPlayback.cs` | 保留缓存与回放规则 |
| `game/enemies.ts` | `EnemySystem.cs` | 状态机移植 |
| `game/boss.ts` | `ArchonController.cs` | 双阶段 FSM 移植 |
| `game/replay.ts` | `ReplayVerifier.cs` | 复用哈希验证 |
| `content/levels.ts` | `LevelAsset.cs` + `LevelDefinition.cs` | 关卡数据转换 |
| `content/levelValidator.ts` | `LevelValidator.cs` | 保留边界与安全规则 |
| `render/renderer.ts` | `WorldPresenter.cs` | Unity Sprite 重建 |
| `render/vfx.ts` | `VfxPresenter.cs` | Sprite 特效与对象池 |
| `render/xray.ts` | `DebugOverlay.cs` | Gizmos 与运行时 Overlay |
| `storage/saveStore.ts` | `SaveRepository.cs` | 本地文件持久化 |
| `audio/AudioEngine.ts` | `AudioService.cs` | Unity AudioSource |
| `ui/EditorController.ts` | `LevelDesignerWindow.cs` | Unity 编辑器工具 |

### 必须优先保留的参数

这些参数来自当前工程源码。

| 参数 | 实际值 |
|---|---:|
| 固定仿真频率 | 120 Hz |
| 单 Tick 时间 | 1/120 秒 |
| 最大帧时间 | 0.05 秒 |
| 每渲染帧最大补算 | 6 Tick |
| Tile 尺寸 | 32 px |
| 玩家碰撞体 | 20×30 px |
| 残影碰撞体 | 20×30 px |
| 土狼时间 | 12 Tick |
| 跳跃输入缓冲 | 14 Tick |
| 残影最大录制 | 360 Tick |
| 残影末帧驻留 | 300 Tick |
| 斩击持续 | 14 Tick |
| 斩击冷却 | 24 Tick |
| 弹反顿帧 | 6 Tick |
| 击杀顿帧 | 4 Tick |
| 默认随机种子 | `0xC4E02026` |

第一轮迁移先冻结参数，避免同时更换引擎和修改手感导致问题难以定位。

---

## 7.2 固定步长 SimulationRunner

建议由纯 C# 调度器持有累加器，在 Unity `Update()` 中传入真实经过时间。

```csharp
using System;

namespace ChronoEcho.Application
{
    public interface ISimulation
    {
        void Step();
    }

    public sealed class SimulationRunner
    {
        public const double FixedDt = 1.0 / 120.0;
        public const double MaxFrameDt = 0.05;
        public const int MaxSubsteps = 6;

        private const double Epsilon = 1e-9;

        private readonly ISimulation _simulation;
        private double _accumulator;

        public long Tick { get; private set; }

        public int StepsLastFrame { get; private set; }

        public double Alpha =>
            Math.Min(1.0, Math.Max(0.0, _accumulator / FixedDt));

        public SimulationRunner(ISimulation simulation)
        {
            _simulation = simulation
                ?? throw new ArgumentNullException(nameof(simulation));
        }

        public void Advance(double frameDt)
        {
            if (double.IsNaN(frameDt) ||
                double.IsInfinity(frameDt) ||
                frameDt < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frameDt));
            }

            _accumulator += Math.Min(frameDt, MaxFrameDt);

            StepsLastFrame = 0;

            while (_accumulator + Epsilon >= FixedDt &&
                   StepsLastFrame < MaxSubsteps)
            {
                _simulation.Step();

                _accumulator -= FixedDt;
                _accumulator = Math.Max(0.0, _accumulator);

                Tick++;
                StepsLastFrame++;
            }

            _accumulator = Math.Min(
                _accumulator,
                FixedDt * MaxSubsteps
            );
        }
    }
}
```

Unity 入口示意：

```csharp
private void Update()
{
    _inputAdapter.Pump();

    if (!_session.IsPaused)
    {
        _runner.Advance(Time.unscaledDeltaTime);
    }

    _worldPresenter.Render(
        _session.PreviousSnapshot,
        _session.CurrentSnapshot,
        (float)_runner.Alpha
    );

    _eventPresenter.Flush();
}
```

这里的 `_simulation.Step()` 由 `GameSession` 实现，它负责读取当前 Tick 的输入、更新 World、保存快照和收集事件。

### 不同帧率下的效果

| 渲染帧率 | 每帧平均仿真 Tick | 每秒正常仿真 Tick |
|---:|---:|---:|
| 30 FPS | 4 | 120 |
| 60 FPS | 2 | 120 |
| 120 FPS | 1 | 120 |
| 144 FPS | 0.833 | 120 |
| 240 FPS | 0.5 | 120 |

当游戏发生长时间卡顿时，保留现有 50 ms 上限与 6 Tick 补算限制，避免无限补算造成性能恶化。此时允许仿真时间落后于真实时间。

### 仿真坐标与 Unity 坐标

建议保留当前以像素为单位、Y 轴向下的核心坐标系，统一在表现边界转换。

```csharp
public static Vector3 ToUnity(double x, double y)
{
    return new Vector3(
        (float)(x / 32.0),
        (float)(-y / 32.0),
        0f
    );
}
```

如果仿真坐标表示碰撞盒左上角，则角色脚底锚点转换前还应加上 `(width / 2, height)`。

这样可以大幅降低碰撞、重力、关卡和弹道迁移时的出错概率。

---

## 7.3 确定性迁移最容易踩的坑

### ① TypeScript Number 与 C# float

TypeScript 的普通 `number` 使用双精度浮点。

直接全部转换成 C# `float` 会改变累计运算结果，进而影响碰撞、跳跃和状态哈希。

建议：

- 原来的普通 `number` 优先对应 `double`。
- 原来的 `Float32Array` 对应 `float[]`。
- `Uint32` 位运算使用 `uint`。
- 需要溢出回绕的位置显式使用 `unchecked`。
- 保留原始计算顺序、取整规则和哈希量化规则。

当前残影缓存确实使用了 `Float32Array`，因此这一部分要单独保留其精度截断行为。

### ② 随机数

复用当前 Mulberry32 算法，禁止在确定性业务中调用：

```csharp
UnityEngine.Random.Range(...)
```

装饰物、镜头抖动和粒子使用独立的表现随机源。

### ③ 容器遍历顺序

伤害结算、目标选择和实体更新必须采用稳定顺序。

```text
实体创建顺序
    ↓
稳定 EntityId
    ↓
固定顺序更新
    ↓
固定顺序结算
    ↓
固定顺序写入状态哈希
```

不要依赖 `Dictionary` 或 `HashSet` 的枚举顺序决定战斗结果。

### ④ 确定性能力的边界

当前工程的核心优势是相同输入、相同种子、不同渲染刷新率下的行为一致性。

Unity 迁移后还需要分别验证：

- TypeScript 与 C# 的一致性。
- Unity Editor 与 Windows Player 的一致性。
- Mono 与 IL2CPP 的一致性。
- 不同 CPU 架构的一致性。

在完成这些验证之前，面试中建议使用「跨渲染帧率确定性仿真」这一准确表述。严格跨平台位级一致性可以作为后续定点数方案的研究方向。

---

# 第八部分：Input System 输入架构

## 8.1 Input Actions

创建：

```text
ChronoEcho.inputactions

Gameplay
├── Move           Vector2
├── Jump           Button
├── Dash           Button
├── Slash          Button
├── Echo           Button
├── Restart        Button
└── Pause          Button

Debug
├── ToggleXRay     Button
├── ToggleEditor   Button
├── StepTick       Button
└── Replay         Button

UI
├── Navigate
├── Submit
└── Cancel
```

推荐按键：

| 操作 | 键盘 | 手柄 |
|---|---|---|
| 移动/方向 | WASD | 左摇杆 |
| 跳跃 | Space | A |
| 冲刺 | Shift | RT |
| 斩击/弹反 | J | X |
| 残影 | E | Y |
| 重开 | R | Back |
| 技术透视 | F2 | 调试组合键 |
| 关卡编辑 | F3 | 编辑器入口 |

---

## 8.2 输入命令结构

纯 C# 仿真层接收量化后的命令：

```csharp
[System.Flags]
public enum InputButtons : ushort
{
    None    = 0,
    Jump    = 1 << 0,
    Dash    = 1 << 1,
    Slash   = 1 << 2,
    Echo    = 1 << 3,
    Restart = 1 << 4
}

public struct InputFrame
{
    public sbyte MoveX;
    public sbyte MoveY;

    public InputButtons Held;
    public InputButtons Pressed;

    public sbyte DashX;
    public sbyte DashY;

    public sbyte SlashX;
    public sbyte SlashY;
}
```

### 必须复用现有的输入锁存逻辑

当前测试中已经包含很有价值的边界案例：

- 顿帧期间按下残影，恢复后仍能执行。
- 顿帧期间按下向上冲刺，随后松开方向键，冲刺方向仍然正确。
- 慢动作跳过输入处理的 Tick 时保留输入。
- 向上冲刺和向右斩击拥有互相独立的方向缓存。

Unity 迁移时需要保留这些行为。

```mermaid
flowchart LR
    A[设备输入事件] --> B[带时间戳输入队列]
    B --> C[分配到仿真 Tick]
    C --> D[按键边沿锁存]
    D --> E{当前可执行}
    E -->|可以| F[消费输入]
    E -->|顿帧或跳过| G[保留按键及方向]
    G --> E
    F --> H[写入回放记录]
```

特别注意 144 FPS 下存在没有执行仿真 Tick 的渲染帧，30 FPS 下单帧又可能执行 4 个 Tick。

输入边沿需要保留到对应 Tick，并且消费一次，防止丢失或重复触发。

---

# 第九部分：残影与弹反系统

## 9.1 Echo 残影系统

保留目前三个主要状态：

```text
Idle
  │
  │ 按下 E
  ▼
Recording
  │
  │ 再次按下 E / 录满 360 Tick
  ▼
Active
  │
  ├── 逐 Tick 回放
  ├── 最终姿态驻留 300 Tick
  └── 生命周期结束
  ▼
Idle
```

### 数据结构

```csharp
public sealed class EchoBuffer
{
    public const int Capacity = 360;

    public readonly float[] X = new float[Capacity];
    public readonly float[] Y = new float[Capacity];

    public readonly float[] VelocityX = new float[Capacity];
    public readonly float[] VelocityY = new float[Capacity];

    public readonly float[] SlashDirectionX =
        new float[Capacity];

    public readonly float[] SlashDirectionY =
        new float[Capacity];

    public readonly byte[] Animation =
        new byte[Capacity];

    public readonly byte[] Flags =
        new byte[Capacity];

    public readonly int[] SlashEventId =
        new int[Capacity];

    public int Count { get; private set; }

    public void Clear()
    {
        Count = 0;
    }
}
```

实际移植时应以 `echo.ts` 的全部字段、默认值、生命周期和读写顺序为准。

### 为什么值得保留 SoA 布局

当前 `TypedArray` 分字段存储的方式可以自然转换成 C# 的 Structure of Arrays。

优点包括：

- 初始化时一次性分配。
- 录制过程中无需逐帧创建对象。
- 容量明确。
- 方便清空和重复使用。
- 容易在调试窗口中查看历史轨迹。

### 残影玩法必须完整保留

| 玩法 | 实现 |
|---|---|
| 残影踏板 | 仅下降接触残影顶部时触发反弹 |
| 刷新冲刺 | 成功踩踏后恢复冲刺能力 |
| 压力板协作 | 玩家和残影共同参与压力板检测 |
| 残影斩击 | 回放历史攻击状态及方向 |
| 攻击去重 | `eventId + targetId` |
| 末帧驻留 | 回放结束后停留 300 Tick |
| 死亡清理 | 玩家死亡、重生、重开时立即清理 |

表现上建议采用专门的 `EchoMaterial`，进行青色双色重映射、有限透明度和像素化消散。

---

## 9.2 弹反系统

```mermaid
flowchart TD
    A[角色斩击输入] --> B[斩击有效状态]
    B --> C[目标检测]
    C --> D{目标类型}
    D -->|敌方子弹| E[执行弹道反射]
    D -->|Boss 突刺| F[执行 Boss 弹反规则]
    D -->|普通敌人| G[伤害结算]
    E --> H[ParrySuccess 事件]
    F --> H
    H --> I[6 Tick Hitstop]
    H --> J[弹反特效与震屏]
    H --> K[弹反统计]
```

关键原则：

1. 攻击方向由当前输入命令决定。
2. 判定窗口由仿真 Tick 决定。
3. 子弹所有权、方向、速度由核心更新。
4. 动画事件仅负责表现。
5. 区分斩击持续时间与具体目标的可弹反条件。
6. 同一攻击事件对同一目标只结算一次。
7. 保留原有死亡与通关同时发生时死亡优先的规则。

### 弹反手感建议

120Hz 下：

- 弹反顿帧 6 Tick，约 50 ms。
- 击杀顿帧 4 Tick，约 33 ms。
- 斩击持续 14 Tick，约 117 ms。

表现层可以在这段时间内播放白闪、震屏和火花，使用独立的表现时钟，仿真冻结行为则继续执行原本的规则。

---

# 第十部分：URP 2D 美术表现方案

## 10.1 渲染配置

建议使用：

```text
Universal Render Pipeline
└── 2D Renderer
    ├── Pixel Perfect Camera
    ├── Global Light 2D
    ├── Point Light 2D
    ├── Freeform Light 2D
    ├── Sprite Lit Materials
    ├── Sprite Unlit Materials
    └── Global Volume
```

### 推荐像素基准

| 参数 | 值 |
|---|---:|
| 参考分辨率 | 512×288 |
| PPU | 32 |
| 水平可见 Tile | 16 |
| 垂直可见 Tile | 9 |
| 正交相机 Size | 4.5 |
| 纹理过滤 | Point |
| 抗锯齿 | 关闭，优先保持像素边缘 |

512×288 是建议的画面密度，实际迁移时应检查四关的视野、跳跃距离和 Boss 预警区域，再决定是否扩大可视范围。

## 10.2 Sorting Layers

```text
00_Sky
01_DistantCity
02_Midground
03_BackgroundTile
04_Terrain
05_Devices
06_Enemies
07_Echo
08_Player
09_CombatVFX
10_Foreground
11_WorldUI
12_Debug
```

### 光照策略

- 全局环境光使用低饱和冷色。
- 主角保留较高的基础亮度。
- 检查点提供小范围琥珀色光源。
- 激活的机关使用青色局部照明。
- Boss 核心使用红色光源。
- 弹反瞬间短暂生成高亮点光。
- 背景尽量使用烘焙进像素画的明暗关系。

Bloom 建议保持很低，重点让发光效果具有明确来源。

---

## 10.3 四个关卡的美术差异化

使用上述八张母图就可以做出第一版四关视觉变化。

| 关卡 | 环境主题 | 色彩 | 标志性设计 |
|---|---|---|---|
| Stage 1 | 废弃实验入口 | 冷蓝、灰白 | 远方城市、损坏终端 |
| Stage 2 | 时序供能设施 | 青色、琥珀 | 压力板、电缆、能量门 |
| Stage 3 | 失控防御工厂 | 铁锈红、暗橙 | 炮塔、机械守卫、危险灯 |
| Stage 4 | 时间审判大厅 | 深蓝黑、暗红 | 巨型钟环、Boss 核心、稀疏光源 |

四关共享基础资源，通过背景组合、装饰密度、材质调色和光照变化构建区分度。

如果后续有额外出图预算，优先补一张 Boss 专属大厅背景。

---

# 第十一部分：ScriptableObject 数据驱动关卡

## 11.1 数据配置分层

```text
LevelAsset                 Unity 编辑器资产
    ↓
LevelCompiler              数据转换
    ↓
LevelValidator             验证和规范化
    ↓
LevelDefinition            纯 C# 关卡定义
    ↓
SimulationWorld            运行时可变状态
```

### LevelAsset.cs

```csharp
using System;
using UnityEngine;

[CreateAssetMenu(
    fileName = "Level_01",
    menuName = "ChronoEcho/Level"
)]
public sealed class LevelAsset : ScriptableObject
{
    public string levelId;

    [Range(20, 120)]
    public int width = 40;

    [Range(12, 40)]
    public int height = 18;

    public int seed;

    public Vector2Int spawn;
    public Vector2Int goal;

    public byte[] tiles;

    public EnemySpawnData[] enemies;
    public PlateData[] plates;
    public GateData[] gates;

    public Vector2Int[] checkpoints;

    public bool hasBoss;
    public Vector2Int bossSpawn;
}

[Serializable]
public struct EnemySpawnData
{
    public string id;
    public EnemyKind kind;
    public Vector2Int position;
}

public enum EnemyKind
{
    Turret,
    Shield,
    Stalker
}

[Serializable]
public struct PlateData
{
    public string id;
    public Vector2Int position;
}

[Serializable]
public struct GateData
{
    public string id;
    public string plateId;

    public Vector2Int position;
    public Vector2Int size;

    public bool inverted;
}
```

这是关卡资产骨架。最终字段需要对齐现有 `LevelDef`，包括原有关卡中真实存在的机关关联方式和坐标单位。

### 其他配置资产

```text
Data/
├── Levels/
│   ├── Stage_01.asset
│   ├── Stage_02.asset
│   ├── Stage_03.asset
│   └── Stage_04.asset
├── Balance/
│   ├── PlayerConfig.asset
│   ├── EnemyConfig.asset
│   ├── BossConfig.asset
│   └── EchoConfig.asset
└── Animations/
    ├── HeroAnimationSet.asset
    ├── EnemyAnimationSet.asset
    └── VfxAnimationSet.asset
```

加载关卡时将配置复制到纯 C# 数据对象，并生成配置指纹。

运行过程中不要直接修改原始 ScriptableObject 资产，否则可能出现多场景状态污染、编辑器运行残留和回放失配。

---

# 第十二部分：关卡安全校验与存档

目前的 `levelValidator.ts` 已经是很值得保留的工程亮点。

## 12.1 现有安全校验迁移清单

| 校验项 | Unity 迁移要求 |
|---|---|
| JSON 大小 | 最大 64 KiB，按 UTF-8 字节计算 |
| JSON 深度 | 最大 8 层 |
| 地图宽度 | 20～120 |
| 地图高度 | 12～40 |
| 敌人数量 | 最大 32 |
| 数值合法性 | 拒绝 NaN、Infinity 和越界值 |
| Tile 类型 | 严格白名单 |
| Tile 数组长度 | 必须与地图面积一致 |
| 出生点 | 禁止与危险区域、终点冲突 |
| 检查点 | 禁止放置在尖刺、实体内部 |
| 机关引用 | 禁止孤立门和无效压力板引用 |
| 终点 | 拒绝额外终点，按原规则规范化缺失标记 |
| 反向门 | 不允许覆盖出生点和检查点 |
| 保留属性名 | 保持旧 JSON 格式兼容性检查 |
| 文本字段 | 限长并限制不可信富文本 |
| 数据复制 | 校验后重建独立对象 |

Unity 的 C# 对象系统与 JavaScript 原型机制不同。原有 `__proto__`、`constructor` 等过滤规则可以作为旧数据兼容约束保留。

针对 Unity 另外增加：

- 禁止外部关卡指定任意脚本类型。
- 禁止动态反序列化任意对象类型。
- 禁止关卡直接指定本地文件路径。
- 资源通过受控 ID 查找。
- 检查实体 ID 重复。
- 读取时先限制大小和深度，再构造业务对象。
- 编辑器和运行时导入共用同一套验证器。

## 12.2 存档设计

```text
Application.persistentDataPath/
├── save_v1.json
├── save_v1.backup.json
├── Levels/
└── Replays/
```

保留原有：

- 最佳通关时间。
- 最佳评级。
- 无死亡通关。
- 最佳弹反次数。
- 关卡解锁进度。
- 损坏存档回退。

建议增加存档版本号、临时文件写入、替换前备份和升级迁移逻辑。

---

# 第十三部分：Unity Test Framework 自动化测试

这是整个项目从普通独立游戏 Demo 升级为工程作品的重要部分。

## 13.1 EditMode 测试

建议把当前三个测试文件完整迁移：

```text
tests/determinism.test.ts
tests/physics_echo.test.ts
tests/levelValidator.test.ts
```

对应如下。

```text
Tests/EditMode/
├── Determinism/
│   ├── FixedTickTests.cs
│   ├── MultiFrameRateTests.cs
│   ├── ReplayVerificationTests.cs
│   └── RandomSequenceTests.cs
├── Physics/
│   ├── DashCollisionTests.cs
│   ├── BulletCCDTests.cs
│   └── CollisionBoundaryTests.cs
├── Echo/
│   ├── EchoRecordingTests.cs
│   ├── EchoBounceTests.cs
│   └── EchoHitDedupTests.cs
├── Combat/
│   ├── ParryTests.cs
│   ├── HitstopInputTests.cs
│   └── BossPhaseTests.cs
├── Content/
│   ├── LevelValidationTests.cs
│   └── LevelImportTests.cs
└── Persistence/
    └── SaveRepositoryTests.cs
```

### 120Hz 测试示例

```csharp
using NUnit.Framework;
using ChronoEcho.Application;

public sealed class FixedTickTests
{
    private sealed class CounterSimulation : ISimulation
    {
        public int Count { get; private set; }

        public void Step()
        {
            Count++;
        }
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    [TestCase(144)]
    [TestCase(240)]
    public void OneSecond_ExecutesExactly120Ticks(int fps)
    {
        var simulation = new CounterSimulation();
        var runner = new SimulationRunner(simulation);

        for (int i = 0; i < fps; i++)
        {
            runner.Advance(1.0 / fps);
        }

        Assert.That(simulation.Count, Is.EqualTo(120));
        Assert.That(runner.Tick, Is.EqualTo(120));
    }
}
```

## 13.2 核心测试矩阵

| 测试 | 验收标准 |
|---|---|
| 30/60/144 FPS | 相同回放、相同 Tick 的状态哈希一致 |
| 高速冲刺 | 不穿透 32 px 实心墙体 |
| 高速子弹 | 不能穿过薄墙 |
| 子弹边缘擦碰 | 正确处理弹体半径 |
| 异常巨大坐标 | 有界返回，无死循环 |
| 残影踩踏 | 下落触发一次，上升不触发 |
| 残影攻击 | 相同事件与目标只伤害一次 |
| 死亡清理 | 立即清空残影和关联机关状态 |
| 顿帧输入 | 保留按键边沿与独立方向 |
| 死亡与通关同时发生 | 死亡优先 |
| 非法地图 | 返回明确错误，无未处理异常 |
| Replay 截断 | 验证失败 |
| Replay 哈希篡改 | 验证失败 |
| Boss 第二阶段 | HP 阈值与护盾行为符合原规则 |

## 13.3 PlayMode 测试

覆盖 Unity 对接后才会出现的问题：

- 关卡场景能否正常加载。
- 玩家 Prefab 能否正确绑定逻辑实体。
- 输入设备事件能否进入命令队列。
- 连续重开是否产生重复订阅。
- 残影销毁后是否存在残留表现。
- 特效对象池是否正常回收。
- Boss 转阶段时贴图是否正确切换。
- 暂停后恢复是否发生额外补算。
- 切换关卡时是否遗留上一关状态。

---

## 13.4 最重要的迁移验证：Golden Replay

强烈建议保留旧工程作为迁移过程中的参考实现。

```mermaid
flowchart LR
    A[旧版 TypeScript 仿真] --> B[导出输入与状态基准]
    B --> C[Golden Replay 文件]
    C --> D[Unity C# 仿真]
    D --> E[逐 Tick 比较]
    E --> F{一致}
    F -->|是| G[迁移通过]
    F -->|否| H[定位首个分歧 Tick]
    H --> I[检查数值与更新顺序]
```

基准文件建议包含：

```json
{
  "schemaVersion": 1,
  "simulationVersion": "legacy-v1",
  "levelId": "stage-1",
  "seed": 3303022630,
  "tickRate": 120,
  "inputs": [],
  "stateHashes": [],
  "snapshots": []
}
```

其中 seed 应由原实现直接导出，示例数据仅表示结构。

建议对四个关卡分别保存：

- 普通通关操作。
- 残影协作操作。
- 战斗与弹反操作。
- 死亡、重生和重开操作。
- Boss 转阶段操作。

**发生差异时定位第一个不一致的 Tick，输出对应实体、坐标、速度、技能计时器和随机数状态。**

这比只比较最终通关结果更容易定位迁移问题。

现有 FNV-1a 状态哈希可继续用于快速回归检查。它适合检测意外分歧，不能作为防作弊或数据真实性证明。

---

# 第十四部分：Custom Editor 与技术透视系统

这部分建议重点投入，面试时可以直接展现工具开发能力。

## 14.1 自定义关卡编辑器

菜单入口：

```text
ChronoEcho
├── Level Designer
├── Level Validator
├── Replay Inspector
├── Sprite Import Tools
└── Performance Dashboard
```

### Level Designer 界面草图

```text
┌──────────────────────────────────────────────────────────┐
│ CHRONO-ECHO / LEVEL DESIGNER                             │
├──────────────┬───────────────────────────┬───────────────┤
│ BRUSH        │                           │ INSPECTOR     │
│              │     Scene View            │               │
│ Solid        │                           │ Stage_02      │
│ Spike        │   □ □ □     ◇             │ Width  64     │
│ OneWay       │         □ □ □             │ Height 18     │
│ Spawn        │                           │ Seed          │
│ Goal         │   P      E      G         │               │
│ Enemy        │   ■■■■■■■■■■■■■           │ Gate ID       │
│ Plate        │                           │ Plate ID      │
│ Gate         │                           │ Inverted      │
│ Checkpoint   │                           │               │
├──────────────┴───────────────────────────┴───────────────┤
│ Validate   Play Test   Import JSON   Export JSON   Save  │
└──────────────────────────────────────────────────────────┘
```

建议支持：

- Tile 画笔及矩形填充。
- 实体放置。
- 压力板和门连线。
- 敌人巡逻范围显示。
- Undo / Redo。
- 实时关卡校验。
- 点击错误跳转对应坐标。
- 一键进入当前关卡测试。
- JSON 导入导出。

已有的 F3 玩家关卡编辑能力如果需要进入最终游戏构建，应保留独立的运行时编辑界面，共享关卡命令及验证服务。Unity `EditorWindow` 仅供开发环境使用。

---

## 14.2 F2 Tech X-Ray 技术透视

这是建议保留的面试演示核心。

```text
┌───────────────────────────────────────┐
│ CHRONO-ECHO // TECH X-RAY             │
├───────────────────────────────────────┤
│ Render FPS           144              │
│ Simulation           120 Hz           │
│ Tick                 018420           │
│ Steps This Frame     1                │
│ Interpolation        0.42             │
│                                       │
│ Simulation P50       -- ms            │
│ Simulation P99       -- ms            │
│ GC Alloc             -- B             │
│                                       │
│ Bullet Pool          12 / 128          │
│ Echo Buffer          247 / 360         │
│ Echo Hold            0 / 300           │
│                                       │
│ Player State         DASH             │
│ Coyote               0 / 12            │
│ Jump Buffer          0 / 14            │
│ Hitstop              0 / 6             │
│                                       │
│ World Hash           XXXXXXXX         │
│ Replay Verification  PENDING          │
└───────────────────────────────────────┘
```

以上为界面示意，性能数据需要通过 Unity 实机采样填写。

### 场景中的 Gizmos 颜色

| 颜色 | 含义 |
|---|---|
| 绿色 | 玩家 AABB |
| 青色 | 残影碰撞体与历史轨迹 |
| 红色 | 敌人攻击判定 |
| 黄色 | 玩家斩击范围 |
| 紫色 | CCD 扫掠范围 |
| 橙色 | 子弹运动轨迹 |
| 白色 | 地形碰撞边界 |
| 蓝色 | 压力板与门的逻辑关系 |

### Gizmos 示例

```csharp
#if UNITY_EDITOR
private void OnDrawGizmosSelected()
{
    if (_session == null)
        return;

    var player = _session.CurrentSnapshot.Player;

    Gizmos.color = Color.green;

    Vector3 center = ToUnity(
        player.X + 10.0,
        player.Y + 15.0
    );

    Vector3 size = new Vector3(
        20f / 32f,
        30f / 32f,
        0.01f
    );

    Gizmos.DrawWireCube(center, size);
}
#endif
```

最终游戏构建中的 F2 透视应使用运行时线框渲染或 Debug Mesh，确保脱离 Unity Editor 也能演示。

---

## 14.3 Replay Inspector

建议额外实现以下功能：

```text
Replay Inspector
├── Load Replay
├── Play / Pause
├── Step +1 Tick
├── Step +10 Ticks
├── Jump To Tick
├── Compare State
├── Run 30 / 60 / 144 FPS
└── Find First Divergence
```

面试现场可以直接加载一段残影协作与 Boss 弹反的操作记录，然后执行多帧率回放验证。

这是非常直观的技术证明。

---

# 第十五部分：性能优化与工程规范

## 15.1 性能验收目标

以下是建议验收指标，尚未经过 Unity 实测。

| 指标 | 目标 |
|---|---|
| 正常仿真频率 | 120 Hz |
| 仿真核心稳定运行 GC Alloc | 0 B/Tick |
| 单次仿真 P99 | 目标低于 1 ms，按指定测试机验证 |
| 子弹池 | 保留当前 128 容量基线 |
| 残影录制 | 预分配 360 Tick |
| VFX | 对象池复用 |
| 地形 | Tilemap 批量渲染 |
| 动画 | 共享 Sprite 帧资源 |
| 状态哈希 | 可配置采样或完整回放验证 |
| 压力测试 | 连续运行、频繁重开和高密度弹幕 |

### 核心循环禁止项

```text
每 Tick 创建 List
每 Tick 创建临时数组
每 Tick 使用 LINQ 查询
每 Tick 拼接调试字符串
每 Tick Instantiate / Destroy
每 Tick GetComponent / Find
仿真层读取 Unity 时间
仿真层读取 Transform
动画事件直接修改伤害
```

建议通过 `ProfilerMarker` 分别标记：

```text
ChronoEcho.Simulation.Step
ChronoEcho.Physics.CCD
ChronoEcho.Echo.Record
ChronoEcho.Echo.Playback
ChronoEcho.Combat.Resolve
ChronoEcho.Boss.Update
ChronoEcho.Replay.Hash
ChronoEcho.Presentation.Render
```

让性能优化拥有可测量的依据。

---

## 15.2 Git 与工程文档

建议最终仓库包含：

```text
Docs/
├── Architecture.md
├── Simulation.md
├── EchoSystem.md
├── CollisionCCD.md
├── Determinism.md
├── LevelFormat.md
├── ArtPipeline.md
├── TestReport.md
├── PerformanceReport.md
└── InterviewPitch.md
```

工程设置：

- Asset Serialization 使用 Force Text。
- `.meta` 文件纳入版本管理。
- 忽略 `Library/`、`Temp/`、`Logs/`、`obj/`。
- 对较大的 PNG、音频、PSD 使用 Git LFS。
- 提交 Package Manifest 和 Lock 文件。
- CI 执行 EditMode、PlayMode 测试和开发构建。
- 归档测试报告及性能基准。

---

# 第十六部分：推荐实施顺序

## 阶段一：冻结当前验证基线

**优先级 P0**

- [ ] 保存现有 TypeScript 工程。
- [ ] 导出四个关卡的数据。
- [ ] 导出输入回放。
- [ ] 保存状态哈希和关键 Tick 快照。
- [ ] 整理当前全部测试用例。
- [ ] 冻结物理参数和技能计时器。

## 阶段二：建立 Unity 工程骨架

**优先级 P0**

- [ ] 创建 Unity 2D URP 项目。
- [ ] 配置 Git、asmdef 和目录结构。
- [ ] 实现纯 C# Core。
- [ ] 移植 120Hz Runner。
- [ ] 移植物理、玩家和 World。
- [ ] 迁移基础 EditMode 测试。

## 阶段三：完整玩法迁移

**优先级 P0**

- [ ] 移植残影录制与回放。
- [ ] 移植弹反和攻击去重。
- [ ] 移植三种敌人。
- [ ] 移植 ARCHON-0 双阶段 Boss。
- [ ] 移植机关、检查点和存档。
- [ ] 执行 Golden Replay 对比验证。

## 阶段四：美术升级

**优先级 P0，可与前面阶段并行**

- [ ] 生成主角母图并确认风格。
- [ ] 生成剩余七张母图。
- [ ] Python 自动拆分与抠图。
- [ ] 手动修复动画和 Tile 接缝。
- [ ] 建立 Sprite Atlas。
- [ ] 完成 URP 2D 场景与视差背景。
- [ ] 实现 Boss 拆件动画与战斗特效。

## 阶段五：面试展示增强

**优先级 P1**

- [ ] F2 技术透视。
- [ ] 自定义关卡编辑器。
- [ ] Replay Inspector。
- [ ] 自动化测试报告。
- [ ] 性能测试报告。
- [ ] Windows 独立可执行版本。
- [ ] 录制 90 秒作品展示视频。

---

# 第十七部分：实习面试宣讲策略

建议演示时长控制在 3～5 分钟。

## 17.1 演示顺序

| 时间 | 演示内容 | 展示能力 |
|---|---|---|
| 0:00～0:30 | 跑动、跳跃、滑墙、冲刺 | 手感与角色控制器 |
| 0:30～1:00 | 残影踩踏、压力板协作 | 创意玩法与状态管理 |
| 1:00～1:40 | 弹反子弹、击破敌人 | 战斗系统与碰撞检测 |
| 1:40～2:20 | 双阶段 Boss | AI、状态机、动画表现 |
| 2:20～3:00 | F2 技术透视 | 调试与性能意识 |
| 3:00～3:40 | 多帧率回放验证 | 确定性架构 |
| 3:40～4:20 | 关卡编辑器与非法数据校验 | 工具开发、工程能力 |
| 4:20～5:00 | NUnit 测试与 Profiler | 自动化测试与优化能力 |

## 17.2 完成迁移后可使用的简历描述

**CHRONO-ECHO｜时序回响 — Unity 2D 动作平台游戏**

`Unity · C# · URP 2D · Input System · Editor Tools · NUnit`

- 设计并实现独立于 Unity 引擎的 120Hz 固定步长仿真框架，通过 asmdef 隔离仿真核心、游戏业务与表现层，支持输入录制、回放及跨渲染帧率状态哈希验证。
- 实现 AABB 连续碰撞检测、八方向冲刺、土狼时间、跳跃缓冲及顿帧输入锁存，处理高速穿墙、输入丢失等边界问题。
- 设计基于预分配 SoA 缓存的时序残影系统，支持 360 Tick 历史录制、残影踩踏、机关协作和攻击事件去重。
- 实现子弹弹反、Boss 突刺反制、双阶段 Boss 状态机及事件驱动的视觉反馈系统。
- 基于 ScriptableObject、Custom Editor 和 Gizmos 开发关卡制作工具，支持关卡数据验证、JSON 导入导出与碰撞可视化。
- 建立 Unity Test Framework 回归测试和运行时性能监控，覆盖确定性仿真、碰撞、残影、战斗及关卡数据安全。

正式写入简历时应只保留已经完成并验证通过的内容，性能数字以实测结果为准。

---

# 最终建议

这个项目最应该保留的竞争力有三项：

**第一，时序残影玩法。** 它同时具备视觉辨识度和实际机制深度，能够自然串联平台跳跃、解谜与战斗。

**第二，独立的确定性仿真核心。** 120Hz、CCD、输入锁存、回放验证和状态哈希可以构成一条完整的技术叙事。

**第三，开发工具与质量保障。** 关卡编辑器、F2 透视、Golden Replay、自动化测试和性能报告能够直接体现研发工程能力。

美术方面，建议你现在就将 **统一风格前缀 + 图集 01 提示词** 发给 Gemini 网页版，先确定 ECHO-07 的造型。确认后再依次生成敌人、Boss、地形、机关、特效和背景。

本次交付的是基于现有源码核对后的完整美术生产规范与 Unity 迁移设计，包含可复制的八套生图提示词和关键代码示例。当前工作区仍为原有 TypeScript 工程，尚未创建 Unity 工程、生成实际母图或执行 C# 测试。建议在新目录中实施 Unity 版本，保留旧实现直到核心回归验证完成。

