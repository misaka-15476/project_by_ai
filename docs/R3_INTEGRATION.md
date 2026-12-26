# R3 主集成复验

本地证据路径相对仓库根目录。并行开发期间的历史 DLL 结果不作为本轮基线。

- 重新编译 dotnet test ChronoEchoUnity/DotNetTests --no-restore，两次全量均为 492/492。日志 Playtests/mainR3.log。
- 存活周衡重生时按完整初始定义重建，已倒地周衡保留。17 个私有字段进入状态哈希，新增逐字段测试。旧周衡状态哈希需要重新采样。
- 独立关 route3.txt 使用 Shield 的 930 帧无伤解，route4_v02.txt 使用 Archon A 段 1067 帧。保留通关、帧数、生命、死亡与三种帧率一致性断言。
- 章节统一使用 docs/playtest/route_<房间ID>.txt。aqueduct、canal、shards、knight 引入同名 R3 主线，forge 引入本房录像，stage-4 使用 Archon B 段。其余 13 室从地图通关测试录入。独立关 route1.txt、route2.txt 不变。
- 章节输入按顺序为 MoveX、MoveY、JumpPressed、DashPressed、SlashPressed、EchoPressed、Freeze、AttackHeld、JumpHeld、CancelEcho、AimX、AimY。兼容旧 6 至 8 列，缺第 9 列时默认持续按跳。移动量用固定文化格式读浮点数。
- Windows 实机 Playtests/R3Verified/chapter.log 与 CHRONO-ECHO_Data/summary.png。将 route_*.txt 复制到游戏数据目录 Routes，确保没有 module.txt，启动参数 -checkChapter。自动输入跑通序章和 19 室，0 死亡，收到纸条并回读结算存档。235.60 秒为自动主线路线，未做支线、试炼、记忆铜片或人工时长评估。
- 后续独立截图构建 Playtests/R3Screen 使用 -checkAqueduct 与 module.txt 内容 map:aqueduct。第一趟走到桥冠停留，第二趟恢复标准输入。1280×720 和 960×720 下 t720 的玩家位置均为 x=36.13，闸门右边缘分别为 72.1%、79.4%。t750 铜板开启，t1452 出口显示暗渠泵站提示。六张图位于 CHRONO-ECHO_Data/aqueduct-宽度-帧号.png，合图 compare.png。最快路线会提前落到桥腹，首次出现观察提示时仍可能看不到门。
