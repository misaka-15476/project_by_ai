# 《CHRONO-ECHO // 时序回响》 Unity 2022.3.53f1c1 LTS 工程指南

纯 C# 120Hz 确定性横版动作解谜核心 + **Unity 2022.3.53f1c1 LTS** 可玩工程迁移版。

---

## 1. 环境要求与打开工程

- **Unity 版本**：`2022.3.53f1c1 LTS`（请使用 Unity Hub 选择此版本打开）。
- **工程目录**：`E:\Entertainment\game\ChronoEchoUnity`
- **.NET SDK（无头测试可选）**：`.NET 8 SDK`（用于直接运行 `dotnet test`，无需启动 Unity 编辑器）。

打开步骤：
1. 启动 Unity Hub → `Open` → 选择 `E:\Entertainment\game\ChronoEchoUnity`。
2. 首次打开会导入资源并编译 `asmdef` 程序集，等待右下角编译进度条完成。

---

## 2. 一键构建主场景

在 Unity 编辑器顶部菜单栏执行：

```text
CHRONO-ECHO / 1. Build Playable Main Scene
```

该编辑器菜单会自动创建并配置可玩的主场景（含摄像机、网格/精灵渲染层、输入桥接、HUD、音效与 SceneView Gizmos 调试绘制）。构建完成后点击 **Play** 即可游玩全部 4 个内置关卡（`stage-1` ~ `stage-4` 首领战 **ARCHON-0**）。

---

## 3. 美术资源切片管线（已就绪 284 / 284 PNG）

本工程全部 **8 张 Gemini 像素艺术精灵表（Sprite Sheets）** 已完成去背抠图与逐帧切图：

- **切片输出目录**：`Assets/Resources/Art/Sliced/`（共 **284 / 284 张透明底 PNG**，可被 `Resources.Load` 或编辑器工具直接读取）。
- **暗底质检拼图（QC Contact Sheets）**：位于 `_QC/` 目录，用于在深色背景下核查抠图边缘、色键残留与对齐锚点。

当有新的原图放入 `art_raw/` 时，只需在终端重新执行 Python 色键切片脚本即可一键增量/全量重建：

```powershell
python E:\Entertainment\game\tools\slice_atlases.py
```

---

## 4. 运行 NUnit 确定性 / 安全 / 物理测试

所有核心测试严格遵守 **C# 9.0** 与 `namespace ChronoEcho.Tests { ... }` 规范，**同时兼容 Unity Test Framework（EditMode）与 `dotnet test`**：

- `Assets/Tests/EditMode/LevelValidatorTests.cs`：14 项 Astra 审计级 JSON 安全/Schema 测试（64KB 上限、嵌套深度、原型链污染含 `\u005f\u005fproto\u005f\u005f` 转义、XSS/危险 URL、越界/NaN/Infinity、实体 DoS、深拷贝隔离、保留字 ID、倒置闸门重叠检查、Goal 归一化等）。
- `Assets/Tests/EditMode/PhysicsAndEchoTests.cs`：19 项物理 CCD / Chrono-Echo / Hitstop 与 SlowMo 输入锁存 / 编辑器校验 / `SaveStore` 容灾测试。
- `Assets/Tests/EditMode/DeterminismTests.cs`：6 项 30/60/144Hz 比特级哈希一致性、篡改检测、截断检测及每秒严格 `120` tick 验证。

### 方式 A：命令行无头测试（推荐 CI / 快速回归）

```powershell
dotnet test E:\Entertainment\game\ChronoEchoUnity\DotNetTests\ChronoEcho.Core.Tests.csproj
```

### 方式 B：Unity Test Runner（EditMode）

在 Unity 编辑器中打开：`Window → General → Test Runner → EditMode → Run All`。

---

## 5. `asmdef` 程序集分层架构

```mermaid
flowchart LR
    Core["ChronoEcho.Core<br/>(Pure C# 120Hz Sim, Zero UnityEngine)"]
    Runtime["ChronoEcho.Runtime<br/>(MonoBehaviour Bridge, Rendering, Input, Audio)"]
    Editor["ChronoEcho.Editor<br/>(Scene Builder, Gizmos, Atlas Tools)"]
    Tests["ChronoEcho.Tests.EditMode<br/>(NUnit: Unity Test Framework & dotnet test)"]

    Runtime --> Core
    Editor --> Core
    Editor --> Runtime
    Tests --> Core
```

- **`ChronoEcho.Core`**：零 `UnityEngine` 依赖的纯 C# 确定性模拟层（固定步长 `1/120s`、`SafeJson`、`LevelValidator`、`Physics2D`、`ChronoEchoSystem`、`GameWorld`、`ReplayVerifier`、`SaveStore`、`ObjectPool`），可独立编译并在 `.NET` 中无头运行回放校验与单元测试。
- **`ChronoEcho.Runtime`**：仅负责表现层与平台桥接（精灵动画、粒子/拖尾、音频播放、输入采集、UI/HUD 与存储适配），严格通过 `WorldView` 快照与 `GameEvent` 事件列表消费核心状态。
- **`ChronoEcho.Editor`**：提供一键搭景菜单与 SceneView Gizmos 可视化（碰撞体、射线调试、闸门/踏板连线等）。
- **`ChronoEcho.Tests.EditMode`**：直接引用 `ChronoEcho.Core`，保证 Unity 编辑器与 CI 无头运行同一套测试源码。

---

## 6. Unity 实习面试亮点（Pitch Highlights）

1. **纯 C# 120Hz 确定性核心与多刷新率验证**：使用固定步长累加器（`FixedDt = 1/120s`）与 FNV-1a 状态哈希，通过 `ReplayVerifier` 在 **30Hz / 60Hz / 144Hz** 下达成比特级一致，可做回放防篡改、截断检测与离线回归。
2. **严格的 `asmdef` 四层解耦架构**：`Core` 层完全剥离 `UnityEngine`，既能缩短编译迭代时间、降低耦合，又让核心模拟能被 `dotnet test` 在毫秒级无头跑完。
3. **Astra 审计级工程鲁棒性**：手写零依赖 RFC 8259 `SafeJson` 与 `LevelValidator`（防原型污染含 Unicode 转义、防 XSS/DoS/越界/孤立闸门），并在物理层实现子步防隧穿 CCD、弹体膨胀射线检测与 Hitstop/SlowMo 期间的边沿输入方向锁存隔离。
4. **可视化编辑器工具链（Editor & Gizmos）**：提供菜单一键构建可玩主场景与 SceneView 调试 Gizmos，直观检视碰撞体、射线、触发机关与关卡布局。
5. **可复现的自动化美术管线**：配套 Python 色键抠图切片脚本 `slice_atlases.py`，自动生成 284 张透明底 PNG 与暗底 `_QC/` 质检拼图，实现美术资产与代码工程的高效迭代。
