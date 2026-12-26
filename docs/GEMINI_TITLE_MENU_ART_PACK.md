# Gemini 美术资源任务包 — 开始菜单界面背景（v1.4.0）

> **接入方式**：代码（`GameBootstrap.Keybinds.cs` 与 `GameBootstrap.cs`）已预埋自动加载逻辑。
> 将 Gemini 生成的图片按下方**精确文件名**放入：
> `E:\Entertainment\game\ChronoEchoUnity\Assets\Resources\Art\Sliced\UI\`
> 即可自动替换开始菜单背景与标题徽章，无需改代码！

---

## 任务清单（1 张必选 + 1 张可选）

### 1. `title_bg.png`（必选）— 开始菜单全屏主视觉背景
- **放置路径**：`Assets/Resources/Art/Sliced/UI/title_bg.png`
- **建议尺寸**：`1920×1080`（16:9 宽屏，PNG，不需透明）
- **构图要求**：画面上方与左右两侧展示宏伟的雨夜蒸汽钟楼城与青金色巨型时钟齿轮；**中下方保留略微深沉留白区域**，方便叠加半透明毛玻璃关卡卡片与按钮，确保文字清晰可读。
- **Gemini Prompt**：
  > 16:9 widescreen atmospheric 2D pixel art title screen background for a dark Victorian steampunk action-platformer game called CHRONO-ECHO, towering gothic clocktower silhouette and giant glowing brass-and-electric-cyan astrolabe gears rising through a misty rain-soaked industrial city skyline at twilight, subtle glowing amber streetlamps and cyan chrono-time energy ribbons drifting in the sky, darker moody misty lower-center foreground to keep UI buttons legible, crisp detailed 32-bit indie game key art style inspired by Hollow Knight and Dead Cells, no text, no letters, no logo, no characters.

### 2. `title_logo.png`（可选）— 开始菜单左上角时序徽章
- **放置路径**：`Assets/Resources/Art/Sliced/UI/title_logo.png`
- **建议尺寸**：`512×128`（透明底 PNG）
- **Gemini Prompt**：
  > 2D pixel art ornate steampunk clockwork emblem banner crest, weathered dark bronze astrolabe ring with glowing electric-cyan hourglass core and delicate golden filigree wings, horizontal badge decoration for a game title header, crisp 16-bit pixel art, isolated on solid flat magenta background, no text, no letters.

---

## 放入后的验收方式
将 `title_bg.png`（及可选 `title_logo.png`）打包或直接发给我，我会帮你导入设置、实机截屏预览开始菜单与按键自定义界面，并发布 **`v1.4.0 PRO`**！
