# 铜甲盾卫 · Shield

读 docs/AGENT_KIT.md。行为入口 **Brain.cs**，识别方式为 EnemyKind.Shield。当前实现为巡逻、举盾逼近、背击或反弹破盾，眩晕 240 tick。下列为精修要求，时长是第一轮调参起点，单位为 120 Hz 逻辑 tick。

## 战斗设计

- 感知与决策采用守线模型，记录防守中心与最近威胁方向；后方声源延迟转身，出盾不得反转。先处理死亡、受控与冻结，再处理已承诺的招式，最后才做新决策。
- 攻击编排为近距缩肩盾击 42，中距蹬地冲锋 66，撞墙失衡 80；守门时短推不无限追。在 REPORT.md 逐招列触发距离、预警、锁向时刻、有效帧、碰撞范围、恢复、冷却、可弹反性和可打断性。
- 低档一次只教一种威胁。中档引入第二种距离选择，高档增加换位或有条件连段。每次连段结束留可惩罚的空窗。保留原始血量作为对照。
- 场景测试覆盖诱冲绕背、反弹破盾、台沿止步、残影在背后时不原地抖动。联测 canal、stage-3。单独记录静止、持续后退、跳过头顶、反复贴边四条行为轨迹，报告是否存在无限循环。

## 美术交接

- 现用参考 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies_Master/Enemies_Master_r2_c0.png`。
- 制作单 docs/GEMINI_ENEMIES.md，原件约定目录 `art_raw/v0.8-enemies/Shield/`。原件由制作人提供，可能尚未生成。先用旧图完成判定，禁止自行调用网页版生成。
- 新切片仅放 `ChronoEchoUnity/Assets/Resources/Art/Sliced/Enemies/Shield/`，按动作名与两位序号排序。提交帧表、锚点、攻击有效帧与脚底对齐预览。拒收串格、底色残边、朝向跳变、预警与判定错位。

双击 Playtest.cmd 构建，交回 Playtests/enemy-Shield.zip、源码提交、动作测试与未决接口清单。共享战斗和渲染修改交由总集成处理。
