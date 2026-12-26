# 《时序回响》并行开发手册

## R3 联调 · 当前派发入口
本轮先读对应 TASK.md 顶部。只执行 R3，旧要求供回查。主集成保留核心战斗、第五区炮位、章节回放与 Unity 文件分发。旧版 AgentKit 不含新源码，请基于当前工作区副本复核。
|模块|状态|任务|
|---|---|---|
|[knight](../ChronoEchoUnity/Assets/Scripts/Core/Maps/knight/TASK.md)|优先返修|复现 HoldingRightCannotCheesePastLivingKnight 和 DeliberateFailureAndRecoveryClearsStage。记录整段最大横坐标、出口锁和死亡帧，区分被截击与墙体阻挡。验证可走到门前但活骑士不能通关，另测故意死亡一次后满血重生并一次击败。若需改旧测试交候选，不删死亡或门禁断言。不得重开永久安全台。|
|[shards](../ChronoEchoUnity/Assets/Scripts/Core/Maps/shards/TASK.md)|优先返修|CombatRouteKillOutriderFirstThenJammer 在 R10 到无人机台 R09 超时。先杀 outrider，保留无人机，测清理后的安全起跳点及规避窗口。交先杀追兵与先拆机两条从出生开始的路线。保留高台单发炮配置和救援锚点。|
|[Shield](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/TASK.md)|兼容复核|旧挑战 ReplayStandardStage(3,1410,1,1) 预期 1410，实际 1391。定位首个输入分歧与血量、死亡、结算变化，交兼容建议及独立挑战候选输入。不可改正式成绩基线或章内炮位。|
|[Archon](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Archon/TASK.md)|兼容复核|复现 ReplayStandardStage(4,1038,0,2)，定位第一次枪突、换相与旧输入分歧。旧独立挑战和 stage-4 章内战斗分别交路线，验证手动校准必需。保留现有两阶段与高台反制，血条名称交主集成。|
|[Jammer](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/TASK.md)|协查|配合 shards 定位先杀追兵后的干扰机位置、射击帧与跳跃落点。只交轨迹和调整建议，地图归 shards，禁止改其他房的干扰半径。|
|[Zhou](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/TASK.md)|协查|为 knight 交第一次截击、死亡后首招、主动下穿和绕背各一段输入。保持高台威胁。若重生状态残留，报出具体字段与帧号，先不改共享重生逻辑。|
|[prologue-home](../ChronoEchoUnity/Assets/Scripts/Core/Maps/prologue-home/TASK.md)|表现复核|检查室内雨线、金属台与晾衣架、炉灶与药锅重复、出门提示重叠。交入口和病榻截图及遮挡坐标，保持直走跳过可用。室内天气由主集成改。|
|[aqueduct](../ChronoEchoUnity/Assets/Scripts/Core/Maps/aqueduct/TASK.md)|引导小修|在 x20.5 观察 x44 闸门，按 16:9 与 4:3 截图验证。看不到时将观察提示移到同屏可见的位置，去掉 canal 内部 ID，保留桥下绕行和失误回梯。|
|[canal](../ChronoEchoUnity/Assets/Scripts/Core/Maps/canal/TASK.md)|引导小修|移除出口 roofs 内部 ID，确认过闸前阀门不可回返提醒清楚。交 x52 至 x92 两条路线的节奏差异说明，先不改碰撞与支线。|
|[stage-4](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-4/TASK.md)|证据补齐|OldChapterRouteReplayStatusCheck 在 Unity 测试输出缺 Routes/route_stage-4.txt。提交现有真实路线和校准前后截图，区分旧路线状态检查与实际通关。公共文件复制由主集成负责。|
|[stairs](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stairs/TASK.md)|主集成已修|保留单发瞭望炮。高低两线、外墙铜片、尖刺复活四条已过，补瞭望炮首次锁定和 R05 落地截图。|
|[vestry](../ChronoEchoUnity/Assets/Scripts/Core/Maps/vestry/TASK.md)|主集成已修|保留 watch 与 bell 单发节奏。验证观察柱遮蔽、两种弹体可读性、铜片路线和 R09 到 R07 起跳提示。|
|[resonance](../ChronoEchoUnity/Assets/Scripts/Core/Maps/resonance/TASK.md)|主集成已修|保留两座炮的独立单发节奏。补三次弹反、换侧和清场后走出讲台的实机证据，不降低弹反门槛。|
|[mirror](../ChronoEchoUnity/Assets/Scripts/Core/Maps/mirror/TASK.md)|主集成已修|保留上层单发掩护炮。复核断桥回收、双影过锁与断链窗口，提交不取铜片的完整输入。|
|[forge](../ChronoEchoUnity/Assets/Scripts/Core/Maps/forge/TASK.md)|主集成已修|已重录 1451 帧模块路线。实测熄灯窗口、先灯和先守卫两种顺序，报告灯效与实际受击是否同步。不得覆盖候选。|
|[red-shift](../ChronoEchoUnity/Assets/Scripts/Core/Maps/red-shift/TASK.md)|主集成已修|炉底新增三处短踏台。复核不冻结先灯和先地面两种路径及落台回收，保留地面净空。|
|[Relay](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Relay/TASK.md)|主集成已修|友军快照、断链和强化判定已接通。复核 casting 与 forge 的表现层灯线。章内首轮脉冲结束时支援先关再发弹，熄灯期间不得强化。|
|[Stalker](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/TASK.md)|主集成已修|两条出生实走追击已过。保留单向台安全下穿和失联距离缓冲，补尖刺下方不可下穿、玩家临时折返的录像。|
|[Turret](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/TASK.md)|主集成已修|SingleShot 用于特定跳跃、掩体、弹反炮位及旧挑战。保留其他位置的扇区与连射策略。对比 stairs 和 casting 的预警可读性，禁止批量改回连射。|
|[Hammer](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Hammer/TASK.md)|待验收|保留已修距离边界，联测 casting 的落锤和支援断链，检查前踏与锤头位置。|
|[stage-1](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-1/TASK.md)|主集成已修|首炮遮挡测试已恢复。提交反向阶梯教学路线与高手斜冲路线，保持两者均可行。|
|[stage-2](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-2/TASK.md)|主集成已修|下层炮线已调，复核单影和双影路线，记录中段换层时机。|
|[stage-3](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-3/TASK.md)|主集成已修|交地面与高廊两条新版输入。与 Shield 分开处理章内路线及旧独立挑战。|
|[pendulums](../ChronoEchoUnity/Assets/Scripts/Core/Maps/pendulums/TASK.md)|主集成已修|复核右井交药后返回上层的可读落点与炮火间隙，保持剧情坐标。|
|[rift](../ChronoEchoUnity/Assets/Scripts/Core/Maps/rift/TASK.md)|主集成已修|复核断轨无冲刺跨炮和落下复位，标明可见起跳点。|
|[roofs](../ChronoEchoUnity/Assets/Scripts/Core/Maps/roofs/TASK.md)|待验收|补瓦谷至烟囱上升和滑索衔接截图，验证失误回收。|
|[sluice-run](../ChronoEchoUnity/Assets/Scripts/Core/Maps/sluice-run/TASK.md)|待验收|补三闸分别错拍后从本段恢复的证据。|
|[sync](../ChronoEchoUnity/Assets/Scripts/Core/Maps/sync/TASK.md)|待验收|交双影错序与 V 清空后的恢复输入，确认两门反馈可区分。|
|[stacks](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stacks/TASK.md)|待验收|复核药包与蓝纸选项和借阅廊捷径，提交不接委托路线。|
|[counterpoint](../ChronoEchoUnity/Assets/Scripts/Core/Maps/counterpoint/TASK.md)|待验收|交两影加本体三板时序表及错序恢复证据。|
|[casting](../ChronoEchoUnity/Assets/Scripts/Core/Maps/casting/TASK.md)|待验收|复核中继断链当帧的重锤受击及上下线切换，保持连射炮和可选饼篮。|
|[stage-5](../ChronoEchoUnity/Assets/Scripts/Core/Maps/stage-5/TASK.md)|待验收|补圈外预录入圈后双闸通行证据，检查旧影可继续运行。|
|[skyline](../ChronoEchoUnity/Assets/Scripts/Core/Maps/skyline/TASK.md)|待验收|交两次残影弹跳和失误回收输入，保持两次门槛。|

---

## 敌人复核 R2 · 本轮派发入口

每位作者只认领下表一个模块，打开对应 TASK.md 顶部 R2，按验收条目复测。原手册首轮排期与 R1 任务保留作历史参考。使用含首轮敌人源码、专项测试、地图与报告的最新工作区。初版 f66ce21 工程包仅作对照，独立工作树不会自动带入主目录未提交的文件。

|优先级|任务卡|本轮交付|单换新增失败数|
|---|---|---|---|
|P0|[Turret](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Turret/TASK.md)|先恢复 Unity 编译，再校准炮塔火力|22|
|P0|[Zhou](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Zhou/TASK.md)|消除决斗区永久安全高台|2|
|P0|[Hammer](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Hammer/TASK.md)|修复靠近后反复空砸|1|
|P1|[Stalker](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Stalker/TASK.md)|补齐三格高台追击与退路|1|
|P1|[Jammer](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Jammer/TASK.md)|五房联测与干扰窗口校准|6|
|待集成|[Relay](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Relay/TASK.md)|核对断链规则，待共享接入后复验|1|
|P2|[Archon](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Archon/TASK.md)|保持已通过的首领行为，补兼容与周衡设计审查|1|
|P2|[Shield](../ChronoEchoUnity/Assets/Scripts/Core/Enemies/Shield/TASK.md)|保留盾卫行为，补旧挑战与精英协作方案|1|

优先修复 Turret 测试编译，其余模块可并行处理行为和 .NET 验证。Relay 等待主集成接线，Archon 仅向 Zhou 提供审查意见。新增失败数为单独换入当前行为相对旧行为的差量，存在重叠，不能相加。

主集成负责中继友军快照与实际强化窗口、非 Boss 决策哈希、视图和预警、训练场档位、Boss 名称、动画接入及正式回放。保留旧版挑战，核验单换、组合和章节通关。首验 417 项中 34 项失败，81 项敌人专项全过，原工程 Unity 仍有炮塔测试编译阻塞。隔离副本通过不代表原工程已修复。

---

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
