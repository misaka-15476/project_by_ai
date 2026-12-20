# 稳频中继灯 · Relay

读 docs/AGENT_KIT.md。行为入口 **Brain.cs**，识别方式为 relay，Turret。当前实现为复用射击周期，GameWorld 对 forge-guard 等按窗口赋予强化。下列为精修要求，时长是第一轮调参起点，单位为 120 Hz 逻辑 tick。

## 战斗设计

- 感知与决策采用观察同伴存活与距离，连接、充能、断链、冷却；无友军切自保，需共享接口先报备。先处理死亡、受控与冻结，再处理已承诺的招式，最后才做新决策。
- 攻击编排为琥珀线脉冲 72 后强化，支援与射击错开，过载熄灯 96；禁连续无缝续盾。在 REPORT.md 逐招列触发距离、预警、锁向时刻、有效帧、碰撞范围、恢复、冷却、可弹反性和可打断性。
- 低档一次只教一种威胁。中档引入第二种距离选择，高档增加换位或有条件连段。每次连段结束留可惩罚的空窗。保留原始血量作为对照。
- 场景测试覆盖先杀灯、先杀护卫、同帧击破、断链不留霸体；兼测 casting 重锤。联测 forge、casting。单独记录静止、持续后退、跳过头顶、反复贴边四条行为轨迹，报告是否存在无限循环。

## 美术交接

- 现用参考 `ChronoEchoUnity/Assets/Resources/Art/Sliced/V04/Relay_Warden_0_0.png`。
- 制作单 docs/GEMINI_ENEMIES.md，原件约定目录 `art_raw/v0.8-enemies/Relay/`。原件由制作人提供，可能尚未生成。先用旧图完成判定，禁止自行调用网页版生成。
- 新切片仅放 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Relay/`，按动作名与两位序号排序。提交帧表、锚点、攻击有效帧与脚底对齐预览。拒收串格、底色残边、朝向跳变、预警与判定错位。

双击 Playtest.cmd 构建，交回 Playtests/enemy-Relay.zip、源码提交、动作测试与未决接口清单。共享战斗和渲染修改交由总集成处理。
