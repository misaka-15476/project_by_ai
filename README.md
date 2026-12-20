# CHRONO-ECHO // 时序回响

## Windows 试玩 · v0.7.1

[下载 Windows 64 位试玩包](https://github.com/misaka-15476/project_by_ai/releases/download/v0.7.1/CHRONO-ECHO-v0.7.1-Win64.zip) · [本版说明](docs/V071.md)

完整解压后运行 CHRONO-ECHO.exe。玩家只需下载这一个文件。GitHub 的 Source code 和 Code → Download ZIP 是开发用源码，不含可执行程序。Unity 工程位于 ChronoEchoUnity，获取当前开发版本可使用浅克隆。

~~~sh
git clone --depth 1 --branch codex/v0.7.1 https://github.com/misaka-15476/project_by_ai.git
~~~

## 早期网页版

**赛博水墨 2D 动作平台闯关 · 专为实习面试宣讲打造**

零黑盒引擎自研（纯 TypeScript + Canvas 2D + Web Audio API），融合 *Celeste* 级的平台移动手感、*Katana ZERO* 式的弹反顿帧反馈，以及核心机制 **Chrono-Echo（时序残影）**——将你过去的操作录制为可协作的紫电残影，实现踩影二段跳、踩压机关门与双人夹击破盾。

---

## 🎮 操作说明 (Controls)

| 按键 | 功能 | 说明 |
| --- | --- | --- |
| `A` / `D` 或 `←` / `→` | 移动 | 含地面/空中加减速与松手急停 |
| `W` / `S` 或 `↑` / `↓` | 方向控制 | 用于 8 向冲刺瞄准、4 向斩击与下穿透单向平台 |
| `Space` | 跳跃 / 贴墙跳 | 支持 **Coyote Time** (12 ticks) 与 **Jump Buffer** (14 ticks) |
| `Shift` | 8 向冲刺 | 冲刺途中含 CCD 防穿墙，拾取能量晶石或踩残影刷新 |
| `J` / `鼠标左键` | 斩击 / 弹反 | 4 向挥刀，可弹反敌方子弹与 Boss 长枪突刺 |
| `E` | 时序残影 (Echo) | 首次按开始录制（最多 360 帧 / 3s），再按召唤残影回放 |
| `R` | 快速重开 | 一键重置当前关卡 |
| `F2` | Tech X-Ray 透视面板 | 显示碰撞箱、射线、对象池水位、状态哈希与 30/60/144Hz 验证 |
| `F3` | 实时沙盒编辑器 | 编辑地形/机关/敌人，即时试玩与 JSON 导入导出 |
| `Esc` / `P` | 暂停 | 打开原生 `<dialog>` 暂停菜单 |

---

## ✨ 玩法亮点 (Gameplay Highlights)

- **Chrono-Echo 时序残影**：按下 `E` 将角色轨迹与斩击记录进预分配 `TypedArray` 缓冲区，召唤后残影以相同轨迹回放并在终点驻留 2.5 秒：
  - **踩影二段跳**：下落至残影头顶可触发弹性踩踏并刷新冲刺。
  - **机关协同**：让残影踩住压力板保持闸门开启，本体冲刺穿过。
  - **破盾夹击**：本体与残影各自拥有独立命中去重键 (`eventId:targetId`)，可双线夹击破盾。
- **Parry 弹反与顿帧反馈**：斩击命中敌方子弹或 Boss 突刺会触发 **Hitstop 顿帧**（6 ticks）+ 确定性慢动作窗口，将光弹自动锁定并高速反射回敌方单位。
- **4 个递进关卡 + 双阶段 Boss**：
  1. `stage-1` 墨境初醒（基础移动、贴墙连跳、残影踩影与弹反教学）
  2. `stage-2` 双重因果（压力板 / 闸门机关与残影协同）
  3. `stage-3` 破盾连斩（炮塔、盾卫、潜行刃协同与连晶冲刺）
  4. `stage-4` 终局：`ARCHON-0` 墨骸执行者（双阶段 AI、长枪突刺弹反与失衡硬直）

---

## 🛠️ 工程亮点 (Engineering Highlights)

1. **120Hz 固定步长确定性仿真 + 30/60/144Hz 回放自证**
   - 主循环采用累加器驱动固定步长 `FIXED_DT = 1/120`，单帧最多 `MAX_SUBSTEPS = 6` 子步。
   - 仿真层零 DOM/Audio 依赖，采用 `Mulberry32` 可重置伪随机数与 `FNV-1a` 状态哈希（`computeWorldHash()`）。
   - 内置 `verifyMultiHzDeterminism()`，在 30Hz / 60Hz / 144Hz 三种渲染节奏下重放同一输入序列，逐 tick 比对状态哈希并输出 `stepP99Ms`。
2. **CCD 防穿墙与物理手感调优**
   - 角色移动与子弹更新均采用子步/线段射线投射（`moveAndCollide` + `raycastWorld`），高速冲刺与弹反光弹不会穿透 1 格（32px）实体墙。
   - 实现 Celeste 风格的向上顶角修正（Corner Correction）、土狼时间与输入缓冲。
3. **预分配对象池（ObjectPool）**
   - 子弹池容量 `128`，粒子池与残影帧缓冲预分配，避免高频战斗中的反复对象创建与回收抖动。
4. **Tech X-Ray 透视 HUD (`F2`)**
   - 实时渲染 AABB 碰撞箱、弹反 CCD 射线、对象池活跃/峰值水位、P50/P99 帧耗时、实时状态哈希与一键确定性自证按钮。
5. **实时沙盒编辑器 + JSON 安全校验 (`F3`)**
   - 支持可视化放置地形、压力板、闸门、晶石与敌人，并实时切换到试玩模式。
   - 导入 JSON 前强制执行多重防御：`64KB` 体积限制、最大嵌套深度 `8`、`__proto__` / `constructor` / `prototype` 原型污染拦截、XSS/危险 URL 过滤、实体数量 DoS 限制与**全新对象重建**（避免外部引用污染）。
   - `localStorage` 存档读写容错处理损坏 JSON、`QuotaExceededError` 与非法键名。
6. **程序化 Web Audio 音效与 Verlet 披风物理**
   - 无外部音频文件依赖，基于 Web Audio API 动态合成跳跃、斩击、弹反金属共鸣、残影召唤等音效。
   - 渲染层使用 Verlet 积分驱动角色披风飘动，营造水墨流线质感。
7. **Modern Web `<dialog>` 规范**
   - 暂停、通关、编辑器导入导出弹窗采用原生 `<dialog>` 语义化实现，支持焦点管理与键盘无障碍操作。

---

## 🚀 快速开始 (Quick Start)

```bash
# 安装依赖
npm install

# 启动本地开发服务器
npm run dev

# 类型检查
npm run typecheck

# 运行 Vitest 单元测试套件（校验器 / 确定性 / 物理与残影 / 存档容错）
npm test

# 生产构建
npm run build
```

---

## 🧱 架构边界 (Architecture)

```mermaid
flowchart LR
  subgraph Input["输入与外部边界"]
    KB["键盘 / 鼠标"]
    JSON["自定义关卡 JSON"]
    LS["localStorage"]
  end

  subgraph Security["安全与校验层"]
    VAL["levelValidator.ts\n(64KB / 深度8 / 防原型污染 / XSS)"]
    SAVE["saveStore.ts\n(容错 / 键名白名单)"]
  end

  subgraph Sim["确定性仿真层 (120Hz, 无 DOM/Audio)"]
    WORLD["GameWorld\n(Mulberry32 / FNV-1a / ObjectPool)"]
    PHYS["physics.ts\n(CCD / Raycast / Corner Correction)"]
    PLAYER["PlayerController"]
    ECHO["ChronoEchoSystem\n(TypedArray 缓冲)"]
    AI["EnemyEntity & BossArchon"]
    REPLAY["replay.ts\n(30/60/144Hz 自证)"]
  end

  subgraph Presentation["表现与交互层 (只读 WorldView)"]
    RENDER["Canvas 2D Renderer\n(水墨渲染 / Verlet 披风 / X-Ray)"]
    AUDIO["Web Audio API\n(程序化音效)"]
    UI["HUD / Editor / <dialog> 弹窗"]
  end

  KB --> WORLD
  JSON --> VAL --> WORLD
  SAVE <--> LS
  WORLD --> PHYS
  WORLD --> PLAYER
  WORLD --> ECHO
  WORLD --> AI
  REPLAY --> WORLD
  WORLD -->|"readonly WorldView + GameEvent[]"| RENDER
  WORLD -->|"GameEvent[]"| AUDIO
  WORLD -->|"TelemetrySnapshot"| UI
  UI -->|"EditorCommand"| WORLD
```

- `src/core/`：冻结契约 (`contracts.ts`)、确定性物理 (`physics.ts`)、PRNG (`prng.ts`)、哈希 (`hash.ts`) 与对象池 (`pool.ts`)。
- `src/game/`：核心游戏世界 (`world.ts`)、玩家控制 (`player.ts`)、时序残影 (`echo.ts`)、敌人与 Boss AI、回放自证 (`replay.ts`)。
- `src/content/`：4 个内置关卡 (`levels.ts`) 与安全校验器 (`levelValidator.ts`)。
- `src/storage/`：带防御与降级策略的存档读写 (`saveStore.ts`)。
- `tests/`：覆盖安全校验、多帧率确定性、物理 CCD、残影生命周期与存档容错的 Vitest 用例。

## Repository

[project_by_ai](https://github.com/misaka-15476/project_by_ai)  
Well,just a product subscribe to AI to play with
