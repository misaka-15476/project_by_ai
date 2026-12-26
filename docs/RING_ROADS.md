# 第一章环路试玩

在章节模式下进入第一章。19 间主线房保留原来的向右通关条件，也可在入口落地后持续向左退回上一间。序章、试炼、独立训练不接入返程。已结算或错过的支线不会因折返重置。

## 捷径

首次走主线到达右侧房间，跳到西侧入口上方两格的格栅，向左走通。之后从左侧房间的东侧高台向右即可抄近路。下加跳回到地面走原路。Tab 行程日志第五页可看线索。捷径直接连接两间房，不含独立中间房。

|路径|西端|东端|绕过|
|---|---|---|---|
|泄水暗渠|stage-1|roofs|aqueduct、canal|
|书库夹层|stage-2|pendulums|sync、stacks|
|运煤斜巷|stage-3|knight|forge、casting|
|逆轨支线|stage-5|mirror|rift、shards|
|钟楼检修道|mirror|vestry|stairs|

## 存档边界

CampaignPoint 下的 Roads 记录捷径、通关、战利品、记忆铜片、敌人击破和检查点。房间与敌人 ID 需稳定。旧档没有的击破记录无法还原。已通关的机关门保持开启。存活敌人重新布阵，残影、弹体、招式和未解机关的瞬时状态不跨房。Boss 剧情仍遵循原章节规则。

## 复验

- 在 ChronoEchoUnity 运行 dotnet test DotNetTests --no-restore。RingAtlasTests 覆盖通路和持久化。
- Windows 开发测试目录中以 -checkRoads 启动。每条捷径从独立测试档的远端开始，实际输入通过格栅，序列化重读后返回，再走地面退一房。共 15 段。
- -checkChapter 需要在 CHRONO-ECHO_Data/Routes 下提供路线文件。验证序章至章末主线。发布试玩包排除录制文件、测试截图和模块入口文件。
- 手测时重点检查房间内部逆向高差、平台下穿及过界镜头。F2 可辅助查看攻击范围。
