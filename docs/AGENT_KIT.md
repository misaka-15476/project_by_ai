# 《时序回响》并行开发手册

本批交付地图库、敌人行为入口、试玩工具和设计任务。每张任务卡的目标都需要独立开发和验证。制作人分派，分支作者自测，主集成 Codex 验收后合并。首轮建议同时开 **canal、sync、Stalker、Shield** 四条线，分别验证立体回环、双影解谜、主动追击、正反面博弈。第二轮再铺开同区相邻房和精英。避免多个 agent 同时编辑一个 Unity 项目或一次生成 33 份 Library。

## 1　分配与复制

在仓库根目录打开 PowerShell。每条命令创建一个同级独立工作目录和 codex/ 分支，共享 Git 历史。仅运行要派发的条目。工具不启动 agent。新目录首次运行 Unity 会单独导入资源。

```powershell
powershell -ExecutionPolicy Bypass -File tools/New-AgentWorkspace.ps1 map canal
powershell -ExecutionPolicy Bypass -File tools/New-AgentWorkspace.ps1 enemy Stalker
```

分别让 agent 打开上级目录中的 agent-map-canal、agent-enemy-Stalker。其他 ID 区分大小写。-Base 可指定同一个已提交的基线。不要在工作中途切换主目录分支。外部 agent 可各自解压一份工程包，单独交回变更文件和 .meta，工程包没有 Git 历史，不使用工作树脚本。原始美术按需单发。

### 可复制给开发 agent

> 你负责本工作区中我指定的一个模块。先读 docs/AGENT_KIT.md 和模块目录 TASK.md，检查实际代码与场景约束。先跑基线，再按任务卡完成可玩实现、测试、单模块打包和实机验证。只动本模块和下述专属文件，不改共享接口，不调用网页版 Gemini，不删测试或降低断言。缺少共享接口就将最小改动方案与验证用例写进 REPORT.md，继续完成可独立实现的部分。提交本地 codex/ 分支，交回提交号、改动清单、试玩包路径、实测证据、失败用例与待集成项。不要推送或合并。最终验收由主集成 Codex 执行。

## 2　地图库

[地图入口](../ChronoEchoUnity/Assets/Scripts/Core/Maps/MapLibrary.cs)按稳定 ID 调用每个子目录的 Room.cs。点击表中 ID 阅读任务卡。当前为序章、19 间主线房与 5 间试炼。主线是单向的，房内可以折返。跨区用地标、玩家操作与抵达反馈衔接，试炼完成或放弃后汇入同一下一房。

|任务|房名|空间目标|离开方向|
|---|---|---|---|
|[prologue-home](../ChronoEchoUnity/Assets/Scripts/Core/Maps/prologue-home/TASK.md)|东渠阁楼 · 九十九度|阁楼家屋|stage-1|
|[stage-1](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-1/TASK.md)|墨境初醒|反向阶梯|aqueduct|
|[aqueduct](../ChronoEchoUnity/Assets/Scripts/Core/Maps/aqueduct/TASK.md)|雨巷引水桥|双拱过水桥|canal|
|[canal](../ChronoEchoUnity/Assets/Scripts/Core/Maps/canal/TASK.md)|暗渠泵站|竖井环泵|roofs|
|[roofs](../ChronoEchoUnity/Assets/Scripts/Core/Maps/roofs/TASK.md)|雨幕屋脊|锯齿屋脊|stage-2，可选先入 sluice-run|
|[sluice-run](../ChronoEchoUnity/Assets/Scripts/Core/Maps/sluice-run/TASK.md)|落雨竞渡|三闸竞渡|stage-2|
|[stage-2](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-2/TASK.md)|双重因果|双环交叠|sync|
|[sync](../ChronoEchoUnity/Assets/Scripts/Core/Maps/sync/TASK.md)|双生锁室|双生锁室|stacks|
|[stacks](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stacks/TASK.md)|回声书库|井字书架|pendulums|
|[pendulums](../ChronoEchoUnity/Assets/Scripts/Core/Maps/pendulums/TASK.md)|双摆天井|双井交叉|stage-3，可选先入 counterpoint|
|[counterpoint](../ChronoEchoUnity/Assets/Scripts/Core/Maps/counterpoint/TASK.md)|三声部|三声部|stage-3|
|[stage-3](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-3/TASK.md)|破盾连斩|熔炉攻防坡|forge|
|[forge](../ChronoEchoUnity/Assets/Scripts/Core/Maps/forge/TASK.md)|中继熔炉|中继熔炉|casting|
|[casting](../ChronoEchoUnity/Assets/Scripts/Core/Maps/casting/TASK.md)|浇铸吊台|悬链吊台|knight|
|[knight](../ChronoEchoUnity/Assets/Scripts/Core/Maps/knight/TASK.md)|摆锤骑士|十二灯闸厅|stage-5，可选先入 red-shift|
|[red-shift](../ChronoEchoUnity/Assets/Scripts/Core/Maps/red-shift/TASK.md)|余烬围场|余烬围场|stage-5|
|[stage-5](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-5/TASK.md)|时序回廊|螺旋轨塔|rift|
|[rift](../ChronoEchoUnity/Assets/Scripts/Core/Maps/rift/TASK.md)|逆流断轨|断轨跳岛|shards|
|[shards](../ChronoEchoUnity/Assets/Scripts/Core/Maps/shards/TASK.md)|碎星高架|裂片高架|mirror|
|[mirror](../ChronoEchoUnity/Assets/Scripts/Core/Maps/mirror/TASK.md)|镜背密道|背镜折廊|stairs，可选先入 skyline|
|[skyline](../ChronoEchoUnity/Assets/Scripts/Core/Maps/skyline/TASK.md)|失重天桥|失重天桥|stairs|
|[stairs](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stairs/TASK.md)|长枪阶庭|折返朝圣阶|vestry|
|[vestry](../ChronoEchoUnity/Assets/Scripts/Core/Maps/vestry/TASK.md)|钟鸣前厅|环钟前厅|stage-4，可选先入 resonance|
|[resonance](../ChronoEchoUnity/Assets/Scripts/Core/Maps/resonance/TASK.md)|回钟礼仪|回钟礼仪|stage-4|
|[stage-4](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-4/TASK.md)|东环圣堂 · 东环执鸣|圣堂决战|第一章结算|

### 地图编辑约定

- 房间主文件 `ChronoEchoUnity/Assets/Scripts/Core/Maps/<id>/Room.cs`。每行等宽，左上角 (0,0)，向右和向下为正，32 像素一格。`.` 空，`#` 实心，`^` 刺，`=` 单向平台，`G` 唯一出口。Spawn、敌人、机关、提示均用格坐标。每次 Build 返回全新数据。Copper 标记 32×64 封板左上角。
- 改现有地图直接编辑行和实体列表。门的 PlateId 必须对应本房唯一压板，反向门需专测重生。不得更改房间 ID、试炼次序、档案位或支线 ID。出生和出口若变更，报告新旧坐标并检查相邻镜头。新房注册、共享机关、跨房状态由总集成处理。
- 先画主路、支路和回收路线，再放敌人与装饰。谜题必须有观察、试验、改变条件、验证反馈和失败恢复。禁止用连续等长平走、强制等待或连续三次同构踩板填时长。战斗房可以用威胁排序代替谜题。检查连跳、下穿、双影、V 消影、冲刺逃课、断点复活、跳过所有可选内容。
- [ChapterRun](../ChronoEchoUnity/Assets/Scripts/Core/BuiltinLevels.cs) 负责串关。旧独立挑战保留其原始定义及成绩校验。验收新地图请进章节或模块包。剧情坐标见 GameBootstrap.EastRing.cs，规则见 EastRing.cs。试炼结算检查 TrialReady。相邻房视觉延续由双方各交一张接口截图。

## 3　敌人库

[训练场入口](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/EnemyLibrary.cs) 与 [分派及受击](../ChronoEchoUnity/Assets/Scripts/Core/EnemyEntity.cs)。行为位于 `ChronoEchoUnity/Assets/Scripts/Core/Enemies/<ID>/`。

|任务|单位|联测|行为文件|
|---|---|---|---|
|[Stalker](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/TASK.md)|四足游猎者|hunt-yard、shards|Hunter.cs|
|[Shield](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/TASK.md)|铜甲盾卫|canal、stage-3|Brain.cs|
|[Hammer](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Hammer/TASK.md)|重锤卫士|casting、red-shift|Brain.cs|
|[Turret](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/TASK.md)|律频防盗炮塔|stage-1、vestry|Brain.cs|
|[Jammer](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/TASK.md)|干扰无人机|shards、skyline|Brain.cs|
|[Relay](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Relay/TASK.md)|稳频中继灯|forge、casting|Brain.cs|
|[Zhou](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/TASK.md)|摆锤骑士周衡|knight|Brain.cs|
|[Archon](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Archon/TASK.md)|东环执鸣|stage-4|BossArchon.cs|

### 敌人开发约定

- 固定 120 Hz，感知仅使用当下可见位置、速度、距离、落点、前方墙沿及有限历史。行动顺序为巡逻或待机 → 警觉与定位 → 选招 → 预警并锁定 → 有效段 → 恢复。显示威胁的方向、停顿和范围必须与实际判定一致。禁止偷读输入与瞬移修位。每个高压招式至少给一种不消耗稀缺资源的反制。
- 非 Boss 通过同一个 partial EnemyEntity 编译，新增字段和私有方法用角色名作前缀，优先用各自的内部辅助类。Turret 和 Relay 共用 Enemies/FiringCycle.cs 的默认周期，各自可以在 Brain.cs 替换调用。周衡与重锤仍共享受击及重击基础逻辑。Archon 独立。通用碰撞、子弹、支援和伤害结算在 GameWorld.cs。
- Core 禁用 Unity API、系统时钟和非确定随机。改变未来决策的状态必须参加重置、HashInto 与回放验证。若需共享哈希、视图、事件或动画接线，随报告提供具体补丁和测试，主集成接入前标注未完成。不得让动画帧驱动物理。
- [游猎者美术单](GEMINI_V081.md) 和 [其他七类美术单](GEMINI_ENEMIES.md) 配合每个 TASK 的参考路径使用。原件留在 art_raw，切片带 .meta。美术缺失时用原素材测判定。保留原音效。参考游戏仅研究抽象机制，使用原创外观与布局。

## 4　边界与试玩

允许写本模块下的源码、REPORT.md，以及 ChronoEchoUnity/Assets/Tests/EditMode 下以自身类型和 ID 命名的唯一测试文件、对应独占资源目录。共享脚本、Main.unity、ProjectSettings、其他模块、共享回放与存档格式归总集成。交回新回放候选时放模块目录，说明旧回放从哪一帧开始失效。禁止提交 Playtests、Library、原始大图与日志。

1. .NET 8 运行 `dotnet test ChronoEchoUnity/DotNetTests`。Unity 2022.3.62f3c1 安装 Windows 构建支持，在 Test Runner 运行 EditMode。两套测试有重叠。新地图使旧路线失效要另交可通过的新输入序列，单纯改断言不予验收。
2. 关闭对应工作区的 Unity 编辑器。双击模块文件夹 **Playtest.cmd**，或在根目录执行以下命令。换机器时追加 `-Unity 'D:/实际路径/Editor/Unity.exe'`。同一工作目录只运行一个构建。

```powershell
powershell -ExecutionPolicy Bypass -File tools/Build-Module.ps1 map canal
powershell -ExecutionPolicy Bypass -File tools/Build-Module.ps1 enemy Stalker
```

3. 压缩包在 Playtests/map-canal.zip 或 Playtests/enemy-Stalker.zip。完整解压后运行 CHRONO-ECHO.exe。包内还可双击任意 map-*.cmd 或 enemy-*.cmd，更换同一编译版本的入口，关闭游戏后再切换。选择器会更新 CHRONO-ECHO_Data/module.txt，之后直接启动沿用上次选择。新源码或资源必须重建，只有完全相同的构建才可加 -ReuseBuild。一个包就能看同一版本全部模块，跨分支需先集成或各自出包。每次打包保留独立输出目录，旧包按需自行归档。
4. [启动逻辑](../ChronoEchoUnity/Assets/Scripts/Presentation/GameBootstrap.Module.cs) 使用内存战役槽，禁用跨房推进和正式收集写入。设置项仍与本机共享。pendulums 和 shards 预置顾明选择，knight 预置饼篮，shards 另预置周衡状态。单房不代表完整剧情前置。无 module.txt 时走普通启动。
5. A/D 移动，Z 跳，X 冲刺，C 攻击，Q 残影，F 冻结，V 消影，F2 调试，R 重试，返回标题会退出试玩。附加 -checkModule 自动启动约四秒、截图并退出，仅检查加载和计时。必须另做真实游玩。

## 5　合并门槛

作者提交 REPORT.md，写明基线、模块 ID、工作分支、改动文件、机制与关键数值、可复现输入、自动测试结果、试玩用时、截图与包路径、失败情况和接口需求。总集成依次检查文件越界、确定性、单模块手感、相邻房进出与敌人组合、支线及旧档，最后跑序章至结算与试炼。结论按通过、退修、待共享接入分别记录。未经总体验收不发布。
