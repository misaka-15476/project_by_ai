# 东环执鸣 · Archon

读 docs/AGENT_KIT.md。行为入口 **BossArchon.cs**，识别方式为 LevelData.Boss 独立 BossArchon。当前实现为24 血，半血换相，枪突、扇射、相位盾与失衡。下列为精修要求，时长是第一轮调参起点，单位为 120 Hz 逻辑 tick。

## 战斗设计

- 感知与决策采用两阶段决策表，记录上两招与边界距离；长枪换边，远距布弹，角落先退回中轴。先处理死亡、受控与冻结，再处理已承诺的招式，最后才做新决策。
- 攻击编排为枪尖拉后 62，扇片展开 78，换相停手 120；二阶段改变节奏和角度，破盾给稳定输出窗。在 REPORT.md 逐招列触发距离、预警、锁向时刻、有效帧、碰撞范围、恢复、冷却、可弹反性和可打断性。
- 低档一次只教一种威胁。中档引入第二种距离选择，高档增加换位或有条件连段。每次连段结束留可惩罚的空窗。保留原始血量作为对照。
- 场景测试覆盖弹反、交叉破盾、双影同击不误判、换相不叠伤、击败后必须手动校准。联测 stage-4。单独记录静止、持续后退、跳过头顶、反复贴边四条行为轨迹，报告是否存在无限循环。

## 美术交接

- 现用参考 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Archon_Master/Archon_Master_r0_c0.png`。战后另见同一 Sliced 下 M1/M1_Archon0.png。
- 制作单 docs/GEMINI_ENEMIES.md，原件约定目录 `art_raw/v0.8-enemies/Archon/`。原件由制作人提供，可能尚未生成。先用旧图完成判定，禁止自行调用网页版生成。
- 新切片仅放 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Archon/`，按动作名与两位序号排序。提交帧表、锚点、攻击有效帧与脚底对齐预览。拒收串格、底色残边、朝向跳变、预警与判定错位。

双击 Playtest.cmd 构建，交回 Playtests/enemy-Archon.zip、源码提交、动作测试与未决接口清单。共享战斗和渲染修改交由总集成处理。
