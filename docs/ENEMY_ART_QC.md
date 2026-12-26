# 敌人图集验收记录

原图在 ChronoEchoUnity/Assets/Scripts/Core/Enemies/<角色>/。运行 python tools/import_enemies.py 需要 Pillow 与 NumPy。每张 2048×2048 原稿按 4×4 分割，按投影低谷修正格线，统一比例缩放至 128 像素帧，16 帧一条。原稿不变。运行图在 Assets/Resources/Art/Sliced/Enemies。

本地 Playtests/EnemyArt 下 qc.csv 是原图切片框，similar.csv 检查跨图同姿势，阈值为轮廓异或面积比 5%。炮塔主要依靠炮口和散热颜色变化，轮廓相近可以接受。

## Windows 实机抽样

EnemyReview.cmd 可选 A 查看动作表，P 进战斗。A 按原图四行并排播放，跨行连招以实战为准。自动测试通过 -checkModule -checkEnemyArt 临时移动玩家并开启无敌，间隔约 0.1 秒采样 44 次。以下帧数为每个目标实际采样到的不同精灵名，含执鸣部件，不等于动作覆盖率。

|目标|图集|切片|实机采样|入口|
|---|---:|---:|---:|---|
|Stalker|8|128|21|hunt-yard|
|Shield|6|96|10|lab-Shield|
|Hammer|6|96|19|lab-Hammer|
|Turret|4|64|12|lab-Turret|
|Relay|4|64|17|forge|
|Jammer|4|64|12|lab-Jammer|
|Zhou|10|160|21|knight|
|Archon|10|160|27|stage-4|

## 边界与返修

52 张全部可在图集模式中查看。正常战斗按现有 AI 出招，未增加攻击判定。周衡投锤、执鸣三阶段等未实装技能只保留素材。Shield_03 蓄力与释放先用列盾和推进帧，反扫无独立判定，Hammer_03 第 9 帧未播放。盾卫返修后需将 EnemyAtlas.Pose 中盾击起始索引 8 / 24 改回 32 / 36，移除临时前移。详见 ENEMY_ART_RETAKES.md。

敌人专项与战斗集成测试 148/148 通过。扩展筛选 176/177，Map_shardsTests.CombatRouteKillOutriderFirstThenJammer 在 R10 到 DroneDeckR09 跳跃超时。没有进行整章人工通关或逐招人工验收。