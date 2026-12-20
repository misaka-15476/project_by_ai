# 律频防盗炮塔 · Turret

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
