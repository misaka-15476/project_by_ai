# `pendulums`（双摆天井 · 双井交叉）美术生成提示词

> 供 **Gemini App** 读取并生成到本文件夹下对应的 `art/` 子目录（`E:\Entertainment\game\ChronoEchoUnity\Assets\Scripts\Core\Maps\pendulums\art\`）。
> 全部 4 张均为**非阻塞增强素材**，现有工程已可完整游玩；生成后可交由 `E:\Entertainment\game\tools\slice_atlases.py` 切图并在 `art_raw\_QC\` 深色底（`#141824`）质检。

---

## 统一风格与色板规范

- **风格**：《CHRONO-ECHO // 时序回响》东环钟楼井 × 黄铜配重像素风（16-bit / 32-bit 手绘像素艺术，清晰像素网格，无平滑抗锯齿，无文字/水印，无角色）。
- **核心共享色板**：`#10131F` 最深轮廓、`#191F30` 深层阴影、`#283449` 工业暗蓝、`#43536A` 金属中间色、`#758599` 金属亮部、`#45D6CF` 时序青、`#895447` 铁锈棕、`#E6AD59` 琥珀灯。
- **本房钟摆/黄铜/炉光变体**：熟铁 `#3D4956`、亮顶钢沿 `#A8BDC9`、旧黄铜 `#B88A46`、受光铜边 `#E3BC73`、余烬橙 `#D96B38`、暖灰石墩 `#58636E`。
- **抠图底色规则**：全部 4 张均使用**绝对纯色 `#FF00FF` 品红背景**（无渐变、无羽化溢色、无地面阴影）。

---

## 1. 双井升降悬吊格栅踏板（3 段）

- **输出文件**：`art/pendulums_counterweight_beam.png`
- **尺寸规格**：`96×32`（横排 3 段 × 1 行，每段 `32×32`，顶沿严格对齐）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：熟铁 `#3D4956`、亮顶钢沿 `#A8BDC9`、旧黄铜 `#B88A46`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
3-tile horizontal pixel art one-way platform sheet (96x32 total, 3 equal 32x32 tiles: left end, center, right end) of clocktower counterweight iron catwalk grates (#3D4956) with compact riveted brass pulley brackets (#B88A46) underneath and crisp bright walkable top steel lip (#A8BDC9) strictly aligned along the very top row, airy perforated silhouette clearly readable as jump-through/drop-through well platforms, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：强化左井上升（`R09/R07/R05`）与右井返回阶（`R14/R16/R18`）可上穿下穿的通透语义。

---

## 2. 右井战术挡墩与防堵分隔石（2 枚）

- **输出文件**：`art/pendulums_baffle_plinth.png`
- **尺寸规格**：`64×32`（横排 2 格 × 1 行，每格 `32×32`：左格为 `#(77,18)` 悬挑配重挡板，右格为 `#(73,19)` 气动筒分隔石墩）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：暖灰石墩 `#58636E`、旧黄铜 `#B88A46`、受光铜边 `#E3BC73`、熟铁 `#3D4956`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-tile horizontal pixel art solid block sheet (64x32 total, two distinct 32x32 blocks side-by-side): left block is a heavy riveted iron-and-brass pendulum counterweight baffle (#3D4956, #B88A46) with thick chamfered sides readable as overhead bullet cover; right block is a sturdy beveled gray masonry curb plinth (#58636E) with brass corner cap (#E3BC73) readable as a floor divider protecting a pneumatic mail tube. Crisp dark outline (#10131F), NO characters, NO floor shadow, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：厚重实心感，明确区分 `#(77,18)` 挡炮线与 `#(73,19)` 隔开守卫 `shaft-guard` 与气动筒 `Tube(75,20)` 的功能语义。

---

## 3. 同步双摆闸门立柱（2 扇）

- **输出文件**：`art/pendulums_twin_seal_gate.png`
- **尺寸规格**：`64×96`（横排 2 扇 × 1 行，每扇 `32×96` 可垂直平铺：`seal0` 与 `seal1`）
- **背景要求**：**纯 `#FF00FF` 品红底**
- **色板**：熟铁 `#3D4956`、旧黄铜 `#B88A46`、时序青 `#45D6CF`、琥珀灯 `#E6AD59`、深轮廓 `#10131F`
- **Gemini Prompt**：
```text
2-piece horizontal pixel art vertical sluice gate sheet (64x96 total, two 32x96 narrow industrial clocktower lock gates side-by-side): left gate features vertical twin iron bars with a small glowing cyan medallion emblem (#45D6CF) linked to valve 0; right gate features staggered brass-rimmed counterweight bars with a small warm amber medallion emblem (#E6AD59) linked to valve 1. Crisp vertical silhouette readable as synchronized double-echo gates, NO text, NO borders, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：双门纹章色差（青/琥珀）清楚提示分别绑定 `valve0` 与 `valve1`，需双残影同时踩住才能同步升起。

---

## 4. 东端出口远景熔炉攻防坡剪影（预告 `stage-3`）

- **输出文件**：`art/pendulums_bg_foundry_slope.png`
- **尺寸规格**：`512×320`（单张视差远景剪影，挂载于右端 `x=78..92` 外侧）
- **背景要求**：**纯 `#FF00FF` 品红底**（便于作为视差剪影层叠加）
- **色板**：工业暗蓝 `#283449`、铁锈棕 `#895447`、余烬橙 `#D96B38`、琥珀灯 `#E6AD59`
- **Gemini Prompt**：
```text
2D side-scroller pixel art distant parallax silhouette (512x320) of East Ring industrial foundry terraces and sloped iron bridges (#283449, #895447) rising toward the right, distant crane gantries, brick smokestacks and subtle warm amber/ember furnace slits (#D96B38, #E6AD59) glowing inside arched bays, clean crisp pixel grid, flat low-contrast skyline foreshadowing a forge combat ramp district, NO characters, NO sky gradient, NO foreground clutter, NO anti-aliasing, solid flat #FF00FF magenta background.
```
- **质检要点**：阶梯状熔炉坡道与暖橙炉光预告下一房 `stage-3`（破盾连斩 · 熔炉攻防坡）。
