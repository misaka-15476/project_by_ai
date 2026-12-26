# Gemini 美术资源任务包 — 双 Boss 新技能特效 & 大钟厅扩建布景（v1.2.0）

> **接入方式**：代码（`WorldPresenter.BossSkills.cs` 与 `WorldPresenter.cs`）已预埋自动加载逻辑。
> 将 Gemini 生成并抠除背景（透明底 PNG，建议 `Filter Mode = Point`）的素材按下方**精确文件名**放入：
> `E:\Entertainment\game\ChronoEchoUnity\Assets\Resources\Art\Sliced\BossSkills\`
> 即可自动替换程序化特效，无需改代码！

---

## 统一画风规范（建议每条 Prompt 保持一致）
- **风格**：16-bit / 32-bit 暗黑蒸汽钟楼朋克像素艺术（Dark Victorian Clockwork Pixel Art），与《空洞骑士 / 死亡细胞》可读性一致
- **配色**：
  - 摆锤骑士（Zhou）：古铜金 `#E5A93C`、灯火琥珀 `#FF8A2B`、冷钢蓝 `#3D5A73`
  - 东环执鸣（ARCHON-0）：时序青 `#2EE6FF`、警戒绯红 `#FF3B4E`、圣堂暖金 `#FFD166`
- **背景**：纯透明背景（若 Gemini 输出纯色背景，请要求纯黑/纯绿底后抠图，保持边缘无白边、无抗锯齿模糊）

---

## 任务清单（共 16 张，覆盖双 Boss 全部 12 项专属技能 + 大钟厅布景）

### A. 倒数第二个 Boss：摆锤骑士（Zhou）技能特效（8 张）

#### 1. `boss_zhou_cyclone.png` — 钟摆飓风斩 · 旋转风暴环
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_zhou_cyclone.png`
- **建议尺寸**：`128×96` px（居中对称，透明底）
- **Gemini Prompt**：
  > 2D side-scroller pixel art VFX sprite, spinning bronze-gold and cyan kinetic whirlwind slash ring with flying clockwork sparks and crescent blade arcs, crisp hard-edged 16-bit pixel art, vibrant amber-gold core with bright teal wind streaks, isolated on solid flat magenta background for easy transparency, no characters, no text, game asset sprite.

#### 2. `boss_zhou_cyclone_trail.png` — 钟摆飓风斩 · 高速冲锋气浪拖尾
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_zhou_cyclone_trail.png`
- **建议尺寸**：`96×48` px（水平方向，透明底）
- **Gemini Prompt**：
  > 2D pixel art horizontal kinetic dash shock-trail VFX, fierce golden-amber and white wind-shear speed lines tapering to the left with tiny bronze ember sparks, crisp 16-bit indie action game sprite, isolated on solid flat magenta background, no text, no characters.

#### 3. `boss_zhou_meteor_beam.png` — 十二灯审判砸 · 垂直金色审判光柱
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_zhou_meteor_beam.png`
- **建议尺寸**：`64×256` px（垂直光柱，透明底）
- **Gemini Prompt**：
  > 2D pixel art vertical golden judgment light pillar VFX, dramatic cathedral spotlight beam with crisp glowing amber core, brass clockwork dust motes and sharp vertical energy streaks, 16-bit dark steampunk action game attack telegraph beam, isolated on solid flat magenta background, no text.

#### 4. `boss_zhou_meteor_ring.png` — 十二灯审判砸 · 地面冲击锁定法阵
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_zhou_meteor_ring.png`
- **建议尺寸**：`128×32` px（扁平透视椭圆，透明底）
- **Gemini Prompt**：
  > 2D pixel art foreshortened ground impact target ring VFX, glowing fiery orange-gold clockwork gear sigil ellipse seen from side-scroller perspective with crackling embers at the rim, crisp 16-bit pixel art, isolated on solid flat magenta background, no text.

#### 5. `boss_zhou_boomerang.png` — 黄铜摆锤回旋 · 旋转巨锤光轮
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_zhou_boomerang.png`
- **建议尺寸**：`96×96` px（圆形旋转光轮，透明底）
- **Gemini Prompt**：
  > 2D pixel art spinning brass clockwork pendulum hammer chakram VFX, glowing amber-gold circular motion blur blade wheel with riveted bronze core and sparks, 16-bit action platformer boss projectile sprite, isolated on solid flat magenta background, no text.

#### 6. `boss_zhou_lantern_rain.png` — 十二灯火雨 · 顶部爆燃灯火预警环
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_zhou_lantern_rain.png`
- **建议尺寸**：`96×96` px（居中火焰光环，透明底）
- **Gemini Prompt**：
  > 2D pixel art glowing amber oil-lantern fire burst ring VFX, blazing golden-orange circular flame sigil with falling ember droplets and wrought-iron spark trails, 16-bit gothic steampunk game effect, isolated on solid flat magenta background, no text.

#### 7. `boss_zhou_tremor_wave.png` — 震地连环三连波 · 裂地金红震波纹
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_zhou_tremor_wave.png`
- **建议尺寸**：`160×48` px（横向贴地震波，透明底）
- **Gemini Prompt**：
  > 2D pixel art ground-shattering seismic shockwave VFX, jagged molten orange-gold and white impact fissure ripples bursting outward horizontally from center, crisp 16-bit boss slam effect sprite, isolated on solid flat magenta background, no text.

#### 8. `boss_zhou_bull_shield.png` — 重甲冲撞铁壁 · 金红冲锋护盾墙
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_zhou_bull_shield.png`
- **建议尺寸**：`64×128` px（竖直弧形冲锋盾，透明底）
- **Gemini Prompt**：
  > 2D pixel art curved heavy armored kinetic ramming energy shield VFX, blazing vermilion-orange and gold wind-breaker barrier wall with pressurized steam sparks on the edges, 16-bit boss charge effect, isolated on solid flat magenta background, no text.

---

### B. 最终 Boss：东环执鸣（ARCHON-0）技能特效（7 张）

#### 9. `boss_archon_blink_rift.png` — 时序闪现十字斩 · 青红时空裂隙环
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_archon_blink_rift.png`
- **建议尺寸**：`128×128` px（居中圆形裂隙，透明底）
- **Gemini Prompt**：
  > 2D pixel art chrono-time teleportation rift VFX, shattered clock-face portal ring glowing electric cyan and crimson-red with sharp glitching geometric shards and energy arcs, crisp 16-bit boss skill sprite, isolated on solid flat magenta background, no characters, no text.

#### 10. `boss_archon_cross_slash.png` — 时序闪现十字斩 · 高能光刃斩击
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_archon_cross_slash.png`
- **建议尺寸**：`160×32` px（水平细长光刃，程序会自动叠加 ±32° 形成十字斩，透明底）
- **Gemini Prompt**：
  > 2D pixel art razor-sharp horizontal energy blade slash streak VFX, blinding white-gold core edged with crimson-vermilion and electric cyan lightning sparks, sleek tapered lance-cut arc, crisp 16-bit indie game VFX sprite, isolated on solid flat magenta background, no text.

#### 11. `boss_archon_orbital_beam.png` — 圣堂星轨光雨 · 垂直星轨光矛柱
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_archon_orbital_beam.png`
- **建议尺寸**：`48×256` px（垂直光矛激光柱，透明底）
- **Gemini Prompt**：
  > 2D pixel art vertical orbital laser spear beam VFX, piercing crimson-gold energy column with thin bright white core and rhythmic diamond chrono-rings descending along the shaft, crisp 16-bit sci-fi gothic boss attack beam, isolated on solid flat magenta background, no text.

#### 12. `boss_archon_spiral_nova.png` — 时序螺旋星环 · 青金星环法阵
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_archon_spiral_nova.png`
- **建议尺寸**：`160×160` px（居中旋转星环，透明底）
- **Gemini Prompt**：
  > 2D pixel art rotating celestial astrolabe chrono-ring VFX, intricate electric cyan and gold concentric clockwork magic circle with six radial starburst emitters, crisp 16-bit gothic sci-fi boss aura sprite, isolated on solid flat magenta background, no text.

#### 13. `boss_archon_tri_thrust.png` — 极速三连影枪 · 绯红残影突刺流光
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_archon_tri_thrust.png`
- **建议尺寸**：`160×48` px（水平高速枪影流光，透明底）
- **Gemini Prompt**：
  > 2D pixel art ultra-fast horizontal crimson-red phantom lance thrust afterimage VFX, sharp needle-like scarlet and white speed-cone streaks with cyan chrono-sparks, crisp 16-bit action game dash-pierce sprite, isolated on solid flat magenta background, no text.

#### 14. `boss_archon_sweep_beam.png` — 审判双扫光束 · 高能绯红扫射激光
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_archon_sweep_beam.png`
- **建议尺寸**：`256×32` px（水平长激光束，程序会自动随枪尖角度旋转扫射，透明底）
- **Gemini Prompt**：
  > 2D pixel art continuous horizontal crimson-vermilion judgment laser beam VFX, intense glowing white-hot center line wrapped in jagged ruby energy arcs and golden runes, crisp 16-bit boss beam sprite, isolated on solid flat magenta background, no text.

#### 15. `boss_archon_mirage_clone.png` — 时停回响分身阵 · 青色时序幻影分身
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_archon_mirage_clone.png`
- **建议尺寸**：`96×128` px（竖直持枪幻影剪影，透明底）
- **Gemini Prompt**：
  > 2D pixel art holographic electric-cyan chrono-echo phantom knight silhouette holding an energy lance aimed forward, semi-transparent glitching pixel scanlines and bright teal glowing visor, dark gothic sci-fi boss mirage clone sprite, isolated on solid flat magenta background, no text.

---

### C. 十二灯大钟厅扩建场地专属布景（1 张）

#### 16. `boss_knight_grand_chandelier.png` — 十二灯大钟厅 · 穹顶巨型青铜十二灯吊架
- **放置路径**：`Assets/Resources/Art/Sliced/BossSkills/boss_knight_grand_chandelier.png`
- **建议尺寸**：`256×128` px（背景中景吊灯，透明底）
- **Gemini Prompt**：
  > 2D pixel art grand dark Victorian clocktower wrought-iron and tarnished bronze chandelier holding twelve warm glowing amber oil lamps suspended by heavy chains, atmospheric gothic steampunk background prop for a boss arena, crisp 16-bit pixel art, isolated on solid flat magenta background, no text.

---

## 放入后的验收方式
将上述 PNG 放入 `E:\Entertainment\game\ChronoEchoUnity\Assets\Resources\Art\Sliced\BossSkills\`（或打包成 ZIP 发给我），我会帮你自动去底、设置 `Point` 像素无损导入 `.meta` 并重新出包！
