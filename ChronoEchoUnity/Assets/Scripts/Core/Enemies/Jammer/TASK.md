# 干扰无人机 · Jammer

## R3 联调 · 协查 · 当前任务

配合 shards 定位先杀追兵后的干扰机位置、射击帧与跳跃落点。只交轨迹和调整建议，地图归 shards，禁止改其他房的干扰半径。

本轮只补证据和候选建议，不改玩法源码。 主集成负责共享代码、正式回放与最终验收。旧任务书仅供回查，勿重复施工。
在本目录 REPORT.md 追加 R3 复验，注明源码版本、输入、预期与实测、首个分歧帧、证据位置。候选输入放本目录 route_Jammer_R3.txt，注明起始房间。未实测写待验证，不修改共享测试或其他模块。

---

## 敌人复核 R2 · P1 · 五房联测与干扰窗口校准

> 本轮以本节为准。下方 R1 为历史目标。先读本目录 REPORT.md 和根目录 docs/AGENT_KIT.md。当前任务仅限 Jammer，不要重做整个模块。

**工作文件**  本目录 `Brain.cs` 与 `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_JammerTests.cs`。首验文件指纹依次为 `e29dc71feb13`、`4072f97da560`（SHA-256，统一 LF，前 12 位）。若工作区缺首轮源码或专项测试，先核对分发版本，不要在旧 AgentKit 上覆盖首轮成果。

### 复现与验收

**复现。** 单换本模块影响 stage-5、stairs、skyline、mirror、shards 共六项。默认训练场是首档，必须用章节入口测高档位移动。

- [ ] 按房记录改动前后首个分歧 tick、无人机坐标、玩家落点、干扰圈边界、预录残影存续及死亡原因。区分旧输入失效、平台不可达、持续封锁。
- [ ] stage-5 与 mirror 验证圈外预录后穿圈开门；skyline 保证可完成两次残影弹跳；shards 覆盖先杀游猎者和先拆机；stairs 证明高台可近身，重锤与无人机组合仍有换层窗口。
- [ ] 击破或失衡后检查实际干扰状态，禁止无限后退、穿墙换位、换位开火重叠。每房交一份从出生开始的可通关输入。mirror 两个仅组合失败的用例与 Turret 协查，禁止擅改地图和其他敌人。

### 本模块单独替换后新增的 6 项失败

同一批地图，逐个替换 f66ce21 的旧敌人行为。以下开始于首验结果，逐项注明已修复、旧输入过期或待共享接入。公共 ChapterRoute 基线已失败，不归单一模块。

- [ ] `Map_mirrorTests.UpperCopperVaultOpensAndGrantsRelicThenClears`
- [ ] `Map_shardsTests.CombatRouteKillOutriderFirstThenJammer`
- [ ] `Map_skylineTests.MainlinePreRecordJammerCrossingClearsStage`
- [ ] `Map_stage_5Tests.AlternateDualEchoFastLineClearsStage`
- [ ] `Map_stage_5Tests.MainlineSpiralTowerClearsStage`
- [ ] `Map_stairsTests.LowGroundSwitchbackPassesHammerAndClears`

仅多模块组合时失败，协查用例如下。

- [ ] `Map_mirrorTests.BrokenBridgeRecoveryLedgeCatchesFallAndReachesGoal`
- [ ] `Map_mirrorTests.MainlineDoubleEchoSkipCopperClearsStage`

### 交回主集成

- 仅改上述专属代码、专项测试、本目录报告与候选输入。主集成负责 GameWorld、EnemyEntity、共享哈希与视图、训练场、动画切片、公共测试和正式回放。保留原断言，禁止按测试名写特例。
- 根目录运行 `dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_JammerTests"`，再跑上列关联用例和全量测试。Unity EditMode 与 .NET 分开记录。炮塔编译阻塞尚在时，其他模块继续做核心测试并注明阻塞。
- 仅在独立工作区构建 Playtest.cmd。多名作者共用工程时交主集成串行构建。需要实测时提交预警、命中或脱险、恢复三段证据，区分自动输入、启动截图与人工试玩。
- 在本目录 REPORT.md 追加“R2 复验”，保留首轮记录。给出改动、可复现输入、前后数值、逐项结果、未决接口和证据路径。候选回放命名 `route_<房间ID>_Jammer_R2.txt`。未实测项标待验证，不合并、不推送。

---

## R1 原任务与设计参考

读 docs/AGENT_KIT.md。行为入口 **Brain.cs**，识别方式为 dojo-drone，Turret。当前实现为范围干扰与定向弹，已有残影继续运行。下列为精修要求，时长是第一轮调参起点，单位为 120 Hz 逻辑 tick。

## 战斗设计

- 感知与决策采用巡航锚点加短距避让，检测顶障与狭道，玩家接近时斜退一次后露核，不能无限风筝。先处理死亡、受控与冻结，再处理已承诺的招式，最后才做新决策。
- 攻击编排为紫环内收 60 后射击，横移刹停 42，露核 80；高阶换位与开火互斥。在 REPORT.md 逐招列触发距离、预警、锁向时刻、有效帧、碰撞范围、恢复、冷却、可弹反性和可打断性。
- 低档一次只教一种威胁。中档引入第二种距离选择，高档增加换位或有条件连段。每次连段结束留可惩罚的空窗。保留原始血量作为对照。
- 场景测试覆盖圈外录影后入圈、边界反复跨越、背靠墙仍够得着、击破即时解除。联测 shards、skyline。单独记录静止、持续后退、跳过头顶、反复贴边四条行为轨迹，报告是否存在无限循环。

## 美术交接

- 现用参考 `ChronoEchoUnity/Assets/Resources/Art/Sliced/V03/Jammer_Drone_0_0.png`。
- 制作单 docs/GEMINI_ENEMIES.md，原件约定目录 `art_raw/v0.8-enemies/Jammer/`。原件由制作人提供，可能尚未生成。先用旧图完成判定，禁止自行调用网页版生成。
- 新切片仅放 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Jammer/`，按动作名与两位序号排序。提交帧表、锚点、攻击有效帧与脚底对齐预览。拒收串格、底色残边、朝向跳变、预警与判定错位。

双击 Playtest.cmd 构建，交回 Playtests/enemy-Jammer.zip、源码提交、动作测试与未决接口清单。共享战斗和渲染修改交由总集成处理。
