# CHRONO-ECHO 时序回响 · 环路试玩版交接

本次交接对应 2026-12-22 本地 Windows 构建。项目根目录为 E:/Entertainment/game，Unity 工程为 ChronoEchoUnity。旧 CODEX_HANDOFF.md 保留早期项目背景。最新任务以制作人在新对话里的要求为准，下文的待办是建议。

## 接手前先确认

- 工作分支 codex/parallel-kit，交接时 HEAD 为 e7a6114。写交接文件前 git status --short 有 551 行，涉及多位 agent 的已修改和未跟踪文件。环路版依赖本机工作区，单独拉取 HEAD 无法复现。先核对 git status、git diff 和未跟踪文件，保留其他人的成果。此轮没有提交、推送或发布 Release。
- 制作人自己调度外部 agent，Codex 负责主集成、验收与重点返修。需要分派时参考 docs/AGENT_KIT.md 和各模块 REPORT.md。先核对实际代码与运行证据，历史报告的通过数可能已过期。
- 由制作人操作网页版 Gemini 生成美术和 BGM，Codex 负责提示词、质检、切图、导入和修正建议。不要代登或操作 Gemini。战斗音效保留原版。敌人资源参阅 docs/ENEMY_ART_QC.md、ENEMY_ART_RETAKES.md 和 GEMINI_V081.md（均在 docs 下）。
- 当前重点为探索层次、地图衔接、敌人决策和攻击可读性。希望走过连续地形自然跨房，避免主线传送门。参考空洞骑士、奥日等的探索节奏，保持原创。第一章普通首玩 20～30 分钟仍待真人计时。世界观《借来的一分钟》与第一章东环设定见 docs/GameDesign/，优先读 00、11、16A、18，设计提案与实装分开核查。

## 当前可玩版本

[Windows 试玩 ZIP](Playtests/ChronoEcho-Ring-Roads.zip) 共 275648640 字节，SHA-256 为 6C6ABA6B13F60E3087174C8C7774A8CABE772D1C416D7DD6D43D065DA9DF755E。完整解压后启动 CHRONO-ECHO.exe，选章节模式，建议用空槽。Playtests/RingBuild 是验收构建，RingVerify 是解压复验目录，都含测试产物。对外只交付精简 ZIP，避免把调试信息、Routes、截图、日志、module.txt 或多份构建一同发布。

### 地图与状态

- 序章后有 19 个主线房间、18 处相邻连接。地面向右仍需满足通关条件，落地后持续向左可从西侧退回。序章和独立试炼未开放倒走。当前仍按房间切换，镜头拼接过境。
- 从东端房间入口上方两格的格栅向左首次打通，之后从西端房间东侧上层向右返程。下加跳回地面。Tab 第五页“检修捷径”提供线索。
- 五条环线为 stage-1 ↔ roofs、stage-2 ↔ pendulums、stage-3 ↔ knight、stage-5 ↔ mirror、mirror ↔ vestry。各捷径直接连接两个房间，暂无独立内部场景。详见 [环路规则](docs/RING_ROADS.md) 和 [前期通路](docs/CONNECTED_ROADS.md)。
- 存档按房间 ID 记录通关、已击败敌人、宝箱、铜片、检查点和捷径。已通关门保持打开。存活敌人重置位置和生命，残影、飞弹、招式前摇不跨房。旧档缺失的击破历史无法还原。折返不会主动重开已错过的支线。维持房间、敌人和检查点 ID 稳定。
- 章末击败执鸣后还要手动校准主轴。修改折返时特别检查周衡、执鸣战后状态、演出跳过与重复奖励。

### 工程入口

以下相对 ChronoEchoUnity/Assets/Scripts。单房模块与章节模式通路有区别，验收连接请进章节模式。

| 位置 | 用途 |
| --- | --- |
| Core/Maps/MapLibrary.cs、ChapterPath.cs、RingAtlas.cs | 房间注册、章节出口、拓扑、格栅与房间记录恢复 |
| Core/CampaignStore.cs、GameWorld.cs | 存档、世界模拟、检查点与机关 |
| Presentation/GameBootstrap.Roads.cs、GameBootstrap.Campaign.cs | 过界输入、存取、行程日志与环路测试 |
| Presentation/WorldPresenter.Crossing.cs | 双向过渡视图与相机 |
| Core/Enemies/、Core/EnemyEntity.cs、Core/HammerZone.cs | 各敌人模块、共享状态及锤击范围 |
| Presentation/GameBootstrap.RingCheck.cs、GameBootstrap.Module.cs | 章节回放及独立敌人验收 |
| ../Tests/EditMode/RingAtlasTests.cs、RoadCombatTests.cs | 环路状态与战斗回归 |

战斗本轮重点为 Zhou 周衡与 Hammer 重锤卫士的攻击计时、横扫和重击范围，Shield 盾卫的盾击、冲锋与墙体阻隔，Archon 执鸣的戟刃突刺与弹反。F2 可检查范围。已改善受击闪烁打断攻击显示的问题。尚未逐招逐帧完成人工判定验收。

## 实测证据与复跑

- [核心测试](Playtests/road.log) 513 项通过，0 失败、0 跳过。属于 .NET 测试。Unity 2022.3.62f3c1 [Windows 构建](Playtests/RingBuild/build.log) 成功。
- [Windows 主线自动输入](Playtests/RingBuild/chapter.log) 从序章到章末结算，20 房、0 死亡。只验证录制路线，无法推断玩家实际难度和时长。
- [五环路](Playtests/RingBuild/loops.log) 共 15 段通过。每条使用隔离测试档从远端起步，实机通过上层、序列化后重读、反向穿越上层、下层退一房。没有全程人工逆走 19 房，也没有覆盖所有关机重启场景。
- ZIP 完整性校验通过。解压后对 Zhou、Archon、Hammer、Shield 分别运行独立模块，均记录动画帧和 running=True。见 Playtests/RingVerify/ 下同名 .log 和 .png。窗口模式截图正常，隐藏游戏窗口曾得到黑图。敌人测试设置玩家临时无敌，不能替代伤害测试。

从项目根目录运行 PowerShell。复测使用新的构建目录，保留旧验收证据。

```powershell
dotnet test ChronoEchoUnity/DotNetTests --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
$out = Join-Path $PWD ('Playtests/Ring-' + (Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $out | Out-Null
$env:CHRONO_BUILD_PATH = "$out/CHRONO-ECHO.exe"
$env:CHRONO_USE_CURRENT_SCENE = '1'
& 'D:/2022.3.62f3c1/Editor/Unity.exe' -batchmode -quit -nographics -projectPath "$PWD/ChronoEchoUnity" -executeMethod ChronoEcho.Editor.ChronoEchoSceneBuilder.BuildWindowsStandalone -logFile "$out/build.log" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Check build.log' }
New-Item -ItemType Directory -Path "$out/CHRONO-ECHO_Data/Routes" | Out-Null
Copy-Item docs/playtest/route_*.txt "$out/CHRONO-ECHO_Data/Routes"
& "$out/CHRONO-ECHO.exe" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -checkRoads -logFile "$out/loops.log" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Check loops.log' }
& "$out/CHRONO-ECHO.exe" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -checkChapter -logFile "$out/chapter.log" | Out-Null
Select-String -Path "$out/loops.log","$out/chapter.log" -Pattern 'All five|Campaign completed|Stalled|Exception|Error:'
```

首次环境缺依赖时去掉 --no-restore。敌人独立复测仅在测试副本 CHRONO-ECHO_Data/module.txt 写入 enemy:Zhou（或其他对应 ID），用 -checkModule -checkEnemyArt 启动，逐次另存 attack.png，结束清除测试入口。正常试玩包不要带该文件。

## 建议下一轮顺序

1. 先读制作人的试玩反馈。若无新优先级，先补主线连续逆走测试，从第一条环线逐房检查高差、平台下穿、镜头和回程软锁。覆盖中途退出再启动、跨区后返回、捷径两端与旧档。验证折返不重复发奖励或触发剧情。
2. 逐张打磨地图，优先做一条有上下出口、可回看的地标和多步残影机关的完整环路，实机验收后再推广。当前五条是高低通路，独立捷径房、竖向跨房、探索迷雾地图仍待开发。
3. 重点敌人逐招核对预警、首个有效帧、收招、墙体、弹反和冻结恢复，再迭代追击、预判、撤退与组合攻击。后续再统一 NPC 美术和交互。路线失效先定位玩法原因，勿仅更新回放掩盖卡关。
