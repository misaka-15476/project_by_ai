# 《CHRONO-ECHO // 时序回响》Codex 交接文档（Handoff Brief）

> **最新交接** 请先读 [环路试玩版交接](CODEX_HANDOFF_RING.md)。下文保留早期版本背景。

> **交接时间**：2026-12-19
> **主工程目录**：`E:\Entertainment\game`
> **美术生产原则**：**所有新增/返修美术母图统一使用网页版 Gemini 生成**（沿用 `docs/ASTRA_ART_AND_UNITY_BLUEPRINT.md` 中的统一色板、纯 `#FF00FF` 底色与网格规范），再经 `tools/slice_atlases.py` 切图并在 `art_raw/_QC/` 做深色底（`#141824`）质检，禁止用程序化几何图形替代正式像素美术。

---

## 一、当前项目全貌与可运行交付物

| 模块 | 路径 | 当前状态 |
|---|---|---|
| **Unity 2022.3.62f3c1 正式工程** | `E:\Entertainment\game\ChronoEchoUnity\` | 已配置 `asmdef` 四层隔离（Core 零 `UnityEngine`）、URP 2D、Input System、Scene Builder、Gizmos、Validator/Replay 编辑器窗口 |
| **Unity Windows 独立可执行版** | `E:\Entertainment\game\CHRONO-ECHO_Unity版\CHRONO-ECHO.exe` | **已打包并通过实机启动与截图验收**（207.4 MB，嵌入全部 284 张真实 Gemini 像素切片，`Player.log` 0 报错，RTX 4060 实测 165 FPS） |
| **Web v1 验证基线 & 离线单文件** | `E:\Entertainment\game\src\` / `CHRONO-ECHO_离线单文件版.html` | 已保留作为确定性/玩法对照基线（220,300 字节，零外部依赖，0 `innerHTML` / 0 `eval`） |
| **8 张 Gemini 像素母图（原件）** | `E:\Entertainment\game\assert\` & `art_raw\` | 全部 8 张质检合格，无返工需求 |
| **284 张切片产物（Unity 加载）** | `ChronoEchoUnity\Assets\Resources\Art\Sliced\` | 全部 284/284 PNG 与 `.png.meta` 已按精确 PPU（`Point` / 无压缩）导入 Unity |
| **深色底 QC 质检图** | `E:\Entertainment\game\art_raw\_QC\` | 已移出 `Resources/`，防止打包膨胀；`Background_Near` 暗品红残边已减少 99.15% |
| **切图自动化脚本** | `E:\Entertainment\game\tools\slice_atlases.py` | 支持 PNG/JPEG、按行抠图（`Background_Far` 仅第 1 行）、防紫边溢出、路径穿越防护、`--self-test` |
| **一键启动器（纯 ASCII + CRLF）** | `双击直接运行_CHRONO-ECHO.bat` / `打开Unity工程_2022.3.bat` / `运行全套自动化测试.bat` | 已修复 CP932 日文控制台中文编码闪退问题，实测 `CMD_EXIT=0` 正常拉起 Unity EXE |
| **完整蓝图 & 宣讲脚本** | `docs/ASTRA_ART_AND_UNITY_BLUEPRINT.md`、`INTERVIEW_PITCH.md`、`ChronoEchoUnity/README_UNITY.md` | 包含 8 套 Gemini Prompt、架构图与 5 分钟面试演示稿 |

---

## 二、已通过的验证基线（交接时实测）

- **Unity Windows 打包**：`D:\2022.3.62f3c1\Editor\Unity.exe -batchmode -quit -nographics -executeMethod ChronoEcho.Editor.ChronoEchoSceneBuilder.BuildWindowsStandalone` → **`UNITY_EXIT_CODE=0`**（重打 8.3s）。
- **Unity `dotnet test`（NUnit）**：`dotnet test ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj --no-restore` → **50 / 50 通过，0 错误，0 警告（260ms）**。
- **Web `npm test`（Vitest）**：`49 / 49 通过（1.13s）`；`npm run typecheck` **0 错误**；`npm run build` **25 模块（338ms）**。
- **切图脚本自测**：`python tools\slice_atlases.py --self-test` → **`[PASS] slice_atlases self-test`**。
- **已修复的核心安全与工程红线（勿回退！）**：
  1. `SafeJson.cs` / `levelValidator.ts`：64KB O(1) 前置拒收、严格 8 层嵌套（拒绝第 9 层空 `{}`/`[]`）、Unicode 转义 `\u005f\u005fproto\u005f\u005f` 拦截、保留 ID 拒绝、单一权威 `GOAL`、反向闸门覆盖 spawn/checkpoint 拒收。
  2. 确定性：`Mulberry32` + `Fnv1aHasher` + `FIXED_STEP_EPS = 1e-9`（30/60/144Hz 等墙钟 1s 精确 120 tick），`Turbo 1.25×` 同样 30/60/144Hz 一致。
  3. 物理与输入：子弹半径 CCD、极大有限坐标（`1e20`）防护、hitstop/slowMo 下 **dash 与 slash 方向独立锁存**、失焦同步清空 Core 锁存输入。
  4. 成绩隔离：非 `Standard` 或非官方未篡改关卡（`MatchesBuiltinStageIntegrity`）禁止覆盖标准最佳成绩。
  5. **视觉可读性**：`ParallaxBackground2D.cs` 中 Layer 3（`Background_Near_r1_c0`）必须保持**单帧非平铺边缘暗角**，不可改回三联水平平铺（否则画面正中会出现竖直黑柱）。
  6. **Windows `.bat` 规范**：当前宿主控制台为 CP932（日文 Shift-JIS），所有 `.bat` 必须保持 **纯 ASCII + CRLF (`\r\n`)**。

---

## 三、推荐 Codex 接下来直接推进的高价值优化项

1. **Unity 实机手感与视觉精修（最高性价比）**
   - 逐帧校对 `Hero_Master` / `Enemies_Master` / `Archon_Master` 各切片的 **Pivot 脚底对齐** 与 **动画帧率**（尤其 Stage 4 Boss 二阶段裂甲、碎裂钟环、长枪突刺衔接与能量盾位置）。
   - 为 `ChronoEchoUnity` 接入 **URP 2D Global/Point Light + 轻量 Bloom**（仅作用于青色时序能量、朱红危险源、弹反火花、检查点琥珀灯），进一步放大工业废墟层次感。
   - 用 Unity **UI Toolkit / TextMeshPro** 替换 `GameBootstrap.cs` 中现有的 `OnGUI` HUD，提升面试演示的 UI 精致度与多分辨率自适应。
2. **玩法与内容扩充（如需新美术 → 统一写 Prompt 让用户用网页版 Gemini 生成！）**
   - **Boss Rush 模式** 或 **新章节/新机制**（如可破坏墙、反弹激光棱镜、第二位时间守护者 Boss）。
   - 如需补充新角色/新场景/新 UI 图标，**先参考 `docs/ASTRA_ART_AND_UNITY_BLUEPRINT.md` 的 12 色板与统一风格前缀产出纯 `#FF00FF` 底 Prompt，交由用户在网页版 Gemini 生成**，下载后走 `tools/slice_atlases.py` 切图 + `art_raw/_QC/` 质检。
3. **测试与工程展示闭环**
   - 在 Unity `2022.3.62f3c1` 中补齐 **PlayMode 冒烟测试** 与 **IL2CPP 构建验证**（如本机安装了 IL2CPP 模块）。
   - 将 **PB Golden Ghost（金色最佳幽灵）** 从 Web 端同步移植到 Unity `Core` + `WorldPresenter` + `SaveStore`。
   - 为 `CHRONO-ECHO_Unity版` 补齐一份 **一页式 A4 作品集展示页 / 简历量化数据清单**（实测帧率、P50/P99、对象池峰值、50/50 NUnit 截图）。

---

## 四、给 Codex 的快速启动命令

```powershell
# 1. 重建并打包 Unity Windows EXE（自动生成 Main.unity）
Start-Process -FilePath "D:\2022.3.62f3c1\Editor\Unity.exe" -ArgumentList @("-batchmode","-quit","-nographics","-projectPath","`"E:\Entertainment\game\ChronoEchoUnity`"","-executeMethod","ChronoEcho.Editor.ChronoEchoSceneBuilder.BuildWindowsStandalone","-logFile","`"E:\Entertainment\game\ChronoEchoUnity\Logs\batch_build.log`"") -Wait -PassThru

# 2. 跑全量纯 C# 核心 NUnit 测试
dotnet test "E:\Entertainment\game\ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj" --no-restore

# 3. 切新 Gemini 母图并输出深色底 QC
python "E:\Entertainment\game\tools\slice_atlases.py" --self-test
python "E:\Entertainment\game\tools\slice_atlases.py"
```
