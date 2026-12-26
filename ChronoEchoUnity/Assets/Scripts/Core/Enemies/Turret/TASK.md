# 律频防盗炮塔 · Turret

## R3 联调 · 主集成已修 · 当前任务

SingleShot 用于特定跳跃、掩体、弹反炮位及旧挑战。保留其他位置的扇区与连射策略。对比 stairs 和 casting 的预警可读性，禁止批量改回连射。

本轮只补证据和候选建议，不改玩法源码。 主集成负责共享代码、正式回放与最终验收。旧任务书仅供回查，勿重复施工。
在本目录 REPORT.md 追加 R3 复验，注明源码版本、输入、预期与实测、首个分歧帧、证据位置。候选输入放本目录 route_Turret_R3.txt，注明起始房间。未实测写待验证，不修改共享测试或其他模块。

---

## 敌人复核 R2 · P0 · 先恢复 Unity 编译，再校准炮塔火力

> 本轮以本节为准。下方 R1 为历史目标。先读本目录 REPORT.md 和根目录 docs/AGENT_KIT.md。当前任务仅限 Turret，不要重做整个模块。

**工作文件**  本目录 `Brain.cs` 与 `ChronoEchoUnity/Assets/Tests/EditMode/Enemy_TurretTests.cs`。首验文件指纹依次为 `c7558fc3118e`、`8c2848374a7b`（SHA-256，统一 LF，前 12 位）。若工作区缺首轮源码或专项测试，先核对分发版本，不要在旧 AgentKit 上覆盖首轮成果。

### 复现与验收

**第一步单独交付编译修复。** 在 Unity 2022.3.62f3c1 的正式测试程序集中复现 CS0200。Enemy_TurretTests.cs 的 CreateArena 和 RelayIsUnaffectedAndStillUsesFiringCycle 直接赋值 level.Chapter（首验第 24、412 行）。.NET 将测试和核心编进同一程序集，不能替代 Unity 验证。

- [ ] 用已有章节房间构造带 Chapter 标记的测试样本，按需复制空场的网格、出生点、出口、尺寸并清空无关实体。保留测试的区域等级、relay 配对和普通场分支。禁止开放生产 setter、使用反射绕过、关闭测试程序集或删断言。
- [ ] 先交两处构造修复及 Unity EditMode 10 项测试与 Windows 构建结果，通知主集成消除其他模块的构建阻塞。随后另行处理行为调参。
- [ ] 分组排查下方 22 项。优先验证 stage-1 掩体首炮、rift 跨炮和 resonance 三次弹反。分别记录首发时刻、锁向、遮挡、双发间隔和可通行窗口。分清评级变化与哈希不一致。
- [ ] 保留最后 20 tick 锁向、双发 36 tick 间隔、三轮过热、bell 大弹与弹反。不得为通过回放让炮塔永久停火。给受影响房间提交可复跑输入；只在多敌组合失败的路线与 Jammer 联测。

### 本模块单独替换后新增的 22 项失败

同一批地图，逐个替换 f66ce21 的旧敌人行为。以下开始于首验结果，逐项注明已修复、旧输入过期或待共享接入。公共 ChapterRoute 基线已失败，不归单一模块。

- [ ] `CampaignTests.ReplayStandardStage(1,868,0,2)`
- [ ] `CampaignTests.ReplayStandardStage(2,929,0,3)`
- [ ] `CampaignTests.ReplayStandardStage(3,1410,1,1)`
- [ ] `CampaignTests.ReplayStandardStage(5,1449,0,3)`
- [ ] `GauntletTests.GauntletOpensBothGatesAndClearsWithoutDamage`
- [ ] `GauntletTests.IdenticalHashesAtAllCadences(GlassCannon,960)`
- [ ] `GauntletTests.IdenticalHashesAtAllCadences(Standard,960)`
- [ ] `GauntletTests.IdenticalHashesAtAllCadences(Turbo,1200)`
- [ ] `Map_pendulumsTests.RightShaftDescentTubeProtectionAndEscapeToTop`
- [ ] `Map_resonanceTests.DeliberateFailureAndRecoveryClearsStage`
- [ ] `Map_resonanceTests.MainlineZeroDashNoHitThreeParryClear`
- [ ] `Map_riftTests.MainlineBrokenRailIslandRouteClearsStageNoDash`
- [ ] `Map_stage_1Tests.TeachingJumpIsSafeAndFirstShotHitsCover`
- [ ] `Map_stage_2Tests.AlternateLowerCombatRouteClearsStage`
- [ ] `Map_stage_3Tests.MainlineGroundAndGalleryRouteClearsStage`
- [ ] `Map_stairsTests.DeliberateSpikeFailureRespawnsAtRest44AndClears`
- [ ] `Map_stairsTests.LowGroundSwitchbackPassesHammerAndClears`
- [ ] `Map_stairsTests.MainlineHighRoadDismantlesDroneFirstSkipCopperAndClears`
- [ ] `Map_stairsTests.OuterWallCopperRouteOpensVaultAndClears`
- [ ] `Map_vestryTests.DeliberateFailureAtSpikesRespawnsAndClears`
- [ ] `Map_vestryTests.MainlineSkipCopperAndClearStage`
- [ ] `Map_vestryTests.UpperCopperVaultOpensAndGrantsRelicThenClears`

仅多模块组合时失败，协查用例如下。

- [ ] `Map_mirrorTests.BrokenBridgeRecoveryLedgeCatchesFallAndReachesGoal`
- [ ] `Map_mirrorTests.MainlineDoubleEchoSkipCopperClearsStage`
- [ ] `Map_resonanceTests.AlternateHighPlatformFlankAndSanctuaryRingClear`

### 交回主集成

- 仅改上述专属代码、专项测试、本目录报告与候选输入。主集成负责 GameWorld、EnemyEntity、共享哈希与视图、训练场、动画切片、公共测试和正式回放。保留原断言，禁止按测试名写特例。
- 根目录运行 `dotnet test ChronoEchoUnity/DotNetTests --filter "FullyQualifiedName~Enemy_TurretTests"`，再跑上列关联用例和全量测试。Unity EditMode 与 .NET 分开记录。炮塔编译阻塞尚在时，其他模块继续做核心测试并注明阻塞。
- 仅在独立工作区构建 Playtest.cmd。多名作者共用工程时交主集成串行构建。需要实测时提交预警、命中或脱险、恢复三段证据，区分自动输入、启动截图与人工试玩。
- 在本目录 REPORT.md 追加“R2 复验”，保留首轮记录。给出改动、可复现输入、前后数值、逐项结果、未决接口和证据路径。候选回放命名 `route_<房间ID>_Turret_R2.txt`。未实测项标待验证，不合并、不推送。

---

## R1 原任务与设计参考

读 docs/AGENT_KIT.md。行为入口 **Brain.cs**，识别方式为 普通 Turret，含 bell 变体。当前实现为SharedFiringCycle，蓄力定向弹，bell 大弹。下列为精修要求，时长是第一轮调参起点，单位为 120 Hz 逻辑 tick。

## 战斗设计

- 感知与决策采用固定底座扇区追踪，遮挡断瞄，记录热量，失去目标回扫；保留 bell 半径。先处理死亡、受控与冻结，再处理已承诺的招式，最后才做新决策。
- 攻击编排为单射收光 48，双射间隔 36，末 20 tick 固定射线，三轮后散热 110。在 REPORT.md 逐招列触发距离、预警、锁向时刻、有效帧、碰撞范围、恢复、冷却、可弹反性和可打断性。
- 低档一次只教一种威胁。中档引入第二种距离选择，高档增加换位或有条件连段。每次连段结束留可惩罚的空窗。保留原始血量作为对照。
- 场景测试覆盖掩体阻断、弹反回击、跨身骗瞄、近距离不瞬发；中继不得随之改变。联测 stage-1、vestry。单独记录静止、持续后退、跳过头顶、反复贴边四条行为轨迹，报告是否存在无限循环。

## 美术交接

- 现用参考 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies_Master/Enemies_Master_r0_c0.png`。
- 制作单 docs/GEMINI_ENEMIES.md，原件约定目录 `art_raw/v0.8-enemies/Turret/`。原件由制作人提供，可能尚未生成。先用旧图完成判定，禁止自行调用网页版生成。
- 新切片仅放 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Turret/`，按动作名与两位序号排序。提交帧表、锚点、攻击有效帧与脚底对齐预览。拒收串格、底色残边、朝向跳变、预警与判定错位。

双击 Playtest.cmd 构建，交回 Playtests/enemy-Turret.zip、源码提交、动作测试与未决接口清单。共享战斗和渲染修改交由总集成处理。
