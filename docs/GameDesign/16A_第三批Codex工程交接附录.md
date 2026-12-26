# 16A｜《时序回响》第三批 Codex 工程交接附录

> **文档编号**：`DOC-16A`  
> **版本基线**：`v1.1`（对齐 `DEC-01`～`03` 裁决及 `codex/v0.6.1` / `ac9c6a4` 实际代码框架：全面复用 `StoryProgress`＋`CampaignStore`，统一全部稳定 ID 并消除 `BOSS_ARCHON0`/`QST_101`/`END_01_*` 等同义键混用）  
> **编码约束**：全部设计文档 ID 统一用短横线规范（`QST-101`, `CHR-001`, `BOS-02`, `EVT-012`, `ITM-002`, `LOC-D01`, `END-01`, `REC-01`），程序写入 `StoryProgress.Facts` 统一采用 `v0.6.1` 原生前缀键（`quest.*`, `choice.*`, `item.*`, `met.*`, `trust.*`, `fate.*`, `facility.*`, `scene.*`, `event.*`, `cond.*`），详见 [18_现有v0.5工程改造建议.md](file:///E:/Entertainment/game/docs/GameDesign/18_%E7%8E%B0%E6%9C%89v0.5%E5%B7%A5%E7%A8%8B%E6%94%B9%E9%80%A0%E5%BB%BA%E8%AE%AE.md) 第三节唯一映射表。

---

## 表 1｜正式剧情事件 ID 总表（第一章 M1 必接＋跨章锚点）`[正式设定]`

| 事件稳定 ID | 所属房间 ID | 触发条件 | 核心效果与状态写入 | 是否可跳过 | 跳过时原子结算 |
|---|---|---|---|---|---|
| `EVT_CH1_PROLOGUE_POT` | `prologue-home` | 进序章或与炉灶交互 | 验证 99℃ 不沸与 `F` 无效；交还操作权 | 是 | 置 `FLAG_PROLOGUE_DONE = true` |
| `EVT_CH1_TELEMETRY_PING` | `stage-1` | 首次按 `E` 录放残影 | 角落遥测桩闪绿灯，埋顾明追踪伏笔 | 无需跳过 | 自动写入 `GRID_D01 = 10` |
| `EVT_CH1_CHENBO_MEET` | `canal` | 与 `INT_CANAL_CHENBO` 交互 | 开启 `QST-101` 与 `QST-102` 线索 | 是 | 写入接取态 |
| `EVT_CH1_SEAM01_ZIPLINE` | `roofs` | 斩断末端滑索卡扣 | 过渡入 `stage-2`，硬切雨声为铜摆声 | 是 | 进入 `stage-2` |
| `EVT_CH1_GUMING_MEET` | `stacks` | 与 `INT_STACKS_GUMING` 交互 | 顾明赠药并给送卷井钥匙（6 句） | 是 | 置 `FLAG_GUMING_MET = true` |
| `EVT_CH1_SEAM02_CHUTE` | `pendulums` | 双板开井盖纵身跳入 | 坠入 `stage-3`，切 `Foundry_Theme` | 是 | 置 `GRID_D02 = 100` |
| `EVT_CH1_KNIGHT_INTRO` | `knight` | 首次进 `knight` 触发区 | 周衡 8 句战前冲突（二战改 1 句短句） | 是 | 立刻开战 |
| `EVT_CH1_KNIGHT_DEFEAT` | `knight` | `knight` HP 归零 | 周衡切跪姿不销毁、亮 12 蓝灯、`GRID_D03 = 100` | 是 | 开右侧 `SEAM-03` 吊笼 |
| `EVT_CH1_SEAM03_CAGE` | `knight` | 斩断吊笼配重锁链 | 急升冲顶入 `stage-5` 望见百米洪墙 | 是 | 结算 `QST-103` 阶段 2 |
| `EVT_CH1_SHARDS_COURIER` | `shards` | 拆单台干扰机后交谈陆小舟 | 结算 `QST-103` 转运与 `QST-104` 选择 | 是 | 持久化分支结果 |
| `EVT_CH1_SEAM04_BRIDGE` | `mirror` | 双影跨断桥踩上圣堂桥头 | 切 `Sanctum_Theme`、`GRID_D04 = 100` | 是 | 进入 `stairs` |
| `EVT-CH1-ARCHON0-UNLOCK` | `stage-4` | 击败 `BOS-02` (`archon-0`) | **仅解除旧自锁并升起主轴校准槽** | 无需跳过 | 置 `fate.BOS-02 = 1` |
| `EVT-CH1-CALIBRATE-TWIST` | `stage-4` | 玩家亲手交互/斩击主轴校准槽 | **触发 18 秒并网倒抽反转演出**，顾明接管清欠 | 是（随时） | 经 `SceneClock` 唯一提交点原子写入 8 项标准键（见表 8 与 `DOC-18`） |

---

## 表 2｜第一章 19 室＋5 试炼＋序章工程映射表 `[工程事实]` + `[待工程实现]`

| 序号 | 稳定房间 ID | 所属区 | `v0.5.2` 现状尺寸 `[工程事实]` | M1 重构建议尺寸 `[创作提案]` | 关键改动需求（`[待工程实现]`） | 关联档案 / 支线 / 接缝 |
|---|---|---|---|---|---|---|
| 00 | `prologue-home` | `LOC-D01` | 不存在（新增） | `48×14` | 新建序章阁楼＋99℃ 药锅交互 | 序章闭环 |
| 01 | `stage-1` | `LOC-D01` | `56×18` | 保留 `56×18` | 增遥测桩微闪＋木箱装饰 | 教学 |
| 02 | `aqueduct` | `LOC-D01` | `64×14`（0 敌） | `64×16` | 加 1 盾卫＋背景暗红管首闪 | `GRID_D01` 50% |
| 03 | `canal` | `LOC-D01` | `116×14`（0 敌） | `96×20` 三层 | 增下沉分洪暗阀＋1 盾 1 炮＋水位降层 | `REC-01` / `QST-101` / `GRID_D01` 100% |
| 04 | `roofs` | `LOC-D01` | `116×14` | `100×22` 阶梯 | 末端加 `SEAM-01` 滑索卡扣＋陆小舟气泡 | `REC-02` / `SEAM-01` |
| T1 | `sluice-run` | `LOC-D01` | `86×14` | 保留 | 保持零主线状态写入 `[工程事实]` | `SEAL-01` |
| 05 | `stage-2` | `LOC-D02` | `60×18` | 保留 `60×18` | 增顾明便利贴＋顶部记录仪灯 | `GRID_D02` 30% |
| 06 | `sync` | `LOC-D02` | `28×14` | 保留 `28×14` | 增地底暗红导流槽亮效 | `GRID_D02` 70% |
| 07 | `stacks` | `LOC-D02` | `116×14` | `98×20` 三层 | 替换顾明 NPC＋加药检柜与复写蓝纸架＋2 盾 | `REC-03` / `QST-102` / `QST-104` |
| 08 | `pendulums` | `LOC-D02` | `116×14`（0 敌） | `92×22` 下沉 | 加老妇事件＋井口 `TRN-05` 寄药筒＋1 盾 1 炮＋`SEAM-02` | `REC-04` / `QST-102` / `SEAM-02` / `GRID_D02` 100% |
| T2 | `counterpoint` | `LOC-D02` | `64×14` | 保留 | 保持只读隔离 | `SEAL-02` |
| 09 | `stage-3` | `LOC-D03` | `64×18` | 保留 `64×18` | 增“保住三号闸”墙标＋红回流管 | `GRID_D03` 25% |
| 10 | `forge` | `LOC-D03` | `28×14`（0 地刺） | 保留 `28×14` | 加 `ITM-020A` 备件箱 | `GRID_D03` 60% |
| 11 | `casting` | `LOC-D03` | `116×14` | `96×20` 双层 | 替换郑嫂饼篮＋阿铁工牌＋双层铁索吊台 | `REC-05` / `QST-103` |
| 12 | `knight` | `LOC-D03` | `36×14` | `36×16` | 战后非销毁跪姿＋红漆管＋12 蓝灯＋`SEAM-03` 吊笼 | `REC-06` / `QST-103` / `SEAM-03` / `GRID_D03` 100% |
| T3 | `red-shift` | `LOC-D03` | `46×14` | 保留 | 保持只读隔离 | `SEAL-03` |
| 13 | `stage-5` | `LOC-D04` | `80×18` | 保留 `80×18` | 入口远眺百米冰坝洪墙叠层 | `GRID_D04` 40% |
| 14 | `rift` | `LOC-D04` | `84×14` | `84×18` | 增倾角商盟货运车厢中景件 | 商盟伏笔 |
| 15 | `shards` | `LOC-D04` | `116×14`（1 干扰机） | `98×20` 错层 | **严保单台干扰机**＋替换陆小舟双态交互 | `REC-07` / `QST-103` / `QST-104` / `GRID_D04` 80% |
| 16 | `mirror` | `LOC-D04` | `116×14` | `98×18` 镜廊 | 增铜镜反射墙＋圣堂框景＋`SEAM-04` 断桥 | `REC-08` / `SEAM-04` / `GRID_D04` 100% |
| T4 | `skyline` | `LOC-D04` | `96×14` | 保留 | 保持只读隔离 | `SEAL-04` |
| 17 | `stairs` | `LOC-D05` | `116×14` | `96×22` 阶梯 | 改四级抬升石阶＋替换圣堂自锁广播碑 | `REC-09` / `GRID_MAIN` 待机 |
| 18 | `vestry` | `LOC-D05` | `116×14` | `88×18` 精炼 | 接入 `REC-10` 三态正式文本 | `REC-10`（十齿判定已实现 `[工程事实]`） |
| T5 | `resonance` | `LOC-D05` | `54×14` | 保留 | 保持只读隔离 | `SEAL-05` |
| 19 | `stage-4` | `LOC-D05` | `40×16` | 保留 `40×16` | 战后升起校准槽＋18 秒反转＋逃生井＋`TRN-05` 纸条 | `EVT_CH1_CALIBRATE_TWIST` / `ITM-002` |

---

## 表 3｜第一章四条支线 `StoryProgress` 映射总表（直接复用 `v0.6.1` `QuestPhase` `[正式设定]`）

> 严格复用 `StoryProgress.Facts`（`quest.QST-101`～`quest.QST-104` 存 `QuestPhase` 枚举，分支细节存 `choice.QST-10x`，严禁另建第二套存档系统）。

| 稳定支线 ID | `StoryProgress` 主键 (`QuestPhase`) | 分支辅键 (`choice.*` / `item.*`) | 触发房间 | 即时存档 | 离房未推进处理 | 下游读取模块 |
|---|---|---|---|---|---|---|
| `QST-101` | `quest.QST-101` (`Hidden→Offered/Active→Complete/Missed`) | `choice.QST-101` (`1`=全开, `2`=半开) | `canal` | 是（操阀瞬间） | 离 `canal` → `Missed` | Ch2 来信、`COND_FLOOD` |
| `QST-102` | `quest.QST-102` (`Hidden→Active→Carrying→Complete/Missed`) | `item.ITM-005` (`1`), `choice.QST-102` (`1`=全留, `2`=分药) | `stacks`→`pendulums` | 是（取药＆投筒） | 离 `pendulums` 未投筒 → `Missed` | `fate.CHR-002`、西巷老人 |
| `QST-103` | `quest.QST-103` (`Hidden→Carrying→Deferred→Missed/Failed`) | `item.ITM-006` (`1`), `choice.QST-103_pipe` (`0`=保管, `1`=毁管) | `casting`→`knight`→`shards` | 是（每阶段） | 离 `casting`/`shards` 未交 → `Missed`；毁红漆管 → `Failed` | Ch2 `QST-202`→`ALLY_ZHOU` |
| `QST-104` | `quest.QST-104` (`Hidden→Active→Complete/Missed`) | `item.ITM-007` (`0/1`), `choice.QST-104` (`1`=公开工联, `2`=保密总馆, `3`=无纸纯救人) | `stacks`→`shards` | 是（对话选完） | 离 `shards` 未交谈 → `Missed` | `fate.CHR-013`、Ch3 举证加分 |

---

## 表 4｜第一章 NPC 与交互点配置表（替换 `v0.5.2` 5 处临时通讯点 `[待工程实现]`）

| 交互点 ID | 房间 ID | 对应 `v0.5.2` 槽位 | 正式角色 / 物件 ID | 交互类型 | 触发范围与条件 |
|---|---|---|---|---|---|
| `INT_HOME_POT` | `prologue-home` | 新增 | 99℃ 药锅 | 场景交互＋气泡 | 靠近按 `Enter`/`E` |
| `INT_HOME_ASUI` | `prologue-home` | 新增 | `CHR-002` 阿穗 | 短对话（3 句） | 靠近交互 |
| `INT_CANAL_CHENBO` | `canal` | **原通讯点 #1** | `CHR-010` 陈伯 | 对话＋支线接取 | 入口左侧；单向可重听简句 |
| `INT_CANAL_VALVE` | `canal` | 新增 | 3 号分洪止回阀 | 机关操作＋二选一 | 残影压棘轮＋本体斩销后交互 |
| `INT_STACKS_GUMING` | `stacks` | **原通讯点 #2** | `CHR-003` 顾明 | 6 句主线对话 | 入口阅读台 |
| `INT_STACKS_HERBS` | `stacks` | 新增 | 药检查封柜 | 物品拾取 | 击碎封锁木板交互得 `ITM-005` |
| `INT_PEND_ELDER` | `pendulums` | 新增 | 西巷咳血老妇 | 分歧选择 | 仅在持有 `ITM-005` 时激活 |
| `INT_PEND_TUBE` | `pendulums` | 新增 | 井口 `TRN-05` 气动筒 | 投筒寄药 | 携药靠近投递，零回返！ |
| `INT_CAST_BASKET` | `casting` | **原通讯点 #3** | `CHR-014` 饼篮＋`ITM-006` | 留信＋支线接取 | 入口长凳拾取阿铁工牌 |
| `INT_SHARDS_XIAOZHOU` | `shards` | **原通讯点 #4** | `CHR-013` 陆小舟 | 双态对话（拆机前后） | 拆毁单台干扰机后交接 `QST-103/104` |
| `INT_STAIRS_STELE` | `stairs` | **原通讯点 #5** | 圣堂自锁旧广播碑 | 音频文本＋温婆急报 | 入口石碑交互 |
| `INT_BOSS_CALIBRATE` | `stage-4` | 新增 | 东环主轴校准槽 | 主线必点反转触发 | 仅在 `archon-0` 击败后升起 |

---

## 表 5｜跨章节永久状态变量表（直接复用 `v0.6.1` `StoryProgress.Facts` `[工程事实]` + `[正式设定]`）

| `StoryProgress` 标准键 | 值域 | 默认值 | 写入时机 | 读取范围 | 二周目重置？ |
|---|---|---|---|---|---|
| `facility.GRID_D01`～`D04` | `0/1/2` | `0` | 第 I～IV 区预热与合闸 | `stage-4` 窗外亮灯 | 是 |
| `facility.GRID_MAIN` | `0/1/2` | `0` | `stairs` 待机 / `stage-4` 清欠激活 | Ch2～6 世界氛围 | 是 |
| `facility.LOST_17` | `0/17` | `0` | `EVT-CH1-CALIBRATE-TWIST` | Ch3/5 顾明罪责对话 | 是 |
| `fate.CHR-002` | `0/1/2/3` | `0` | Ch1 结束（`1`=脆稳 / `2`=稳态 / `3`=最佳） | Ch2～6 气动信、终章 | 是 |
| `fate.CHR-013` | `0/1/2` | `0` | `shards`（`1`=存活 / `2`=受伤停工） | Ch1 附注、Ch2～5 情报 | 是 |
| `fate.CHR-003` | `0/1/2/3` | `0` | `1`=Ch3 动摇 / `2`=Ch5 主动转向 / `3`=Ch5 战死 | Ch4～6 与终局 | 是 |
| `cond.BYPASS` | `0/1` | `0` | Ch4 主线拧开旁路阀 | `END-03/04` 判定 | 是 |
| `cond.FLOOD` | `0/1` | `0` | 按 `DOC-16` 1.1 公式求值 | `END-02/03/04` 判定 | 是 |
| `cond.MED` | `0/1` | `0` | Ch3 `QST-302` 飞轮备电 | `END-02/03/04` 判定 | 是 |
| `cond.ALLY` | `0/1` | `0` | 三同盟支柱达 ≥2 项 | `END-03/04` 判定 | 是 |
| `cond.EXT` | `0/1` | `0` | Ch2/4 证据＋Ch5 `QST-501` | `END-04` 判定 | 是 |
| `MemoryKey`（全局共享） | bitmask | `0` | 任意模式拾取记忆铜片 `[工程事实]` | 档案柜＆《末页》解锁 | **否（跨周目继承）** |
| `SealKey`（全局共享） | bitmask | `0` | 任意模式通关试炼 `[工程事实]` | 荣誉界面 | **否（跨周目继承）** |

---

## 表 6｜四区暗红回流管网状态表 `[正式设定]` / `[待工程实现]`

| 管网段 ID | 对应区域 | 预热节点（50%） | 完全亮红节点（100%） | 视觉表现（背景层） |
|---|---|---|---|---|
| `GRID_D01` | 雨雾钟城 | `aqueduct` 压板 `sluice` | `canal` 主水闸 `valve0` | 暗渠顶横向黑铁粗管由灰暗转暗红脉冲 |
| `GRID_D02` | 时序档案馆 | `sync` 双板归零 | `pendulums` 双板掀开竖井盖 | 地板导流槽与天井立柱铜管亮暗红 |
| `GRID_D03` | 巨型铸造厂 | `forge` 拆中继灯 | `knight` 击败周衡闸室分压 | 高炉顶粗排管由橙红转深猩红 |
| `GRID_D04` | 断裂星轨 | `stage-5` 双板＋`shards` 拆干扰机 | `mirror` 双板合闸 | 断轨下方悬空输电铜缆全线通红 |
| `GRID_MAIN` | 机械圣堂 | `stairs` 踏上顶阶（待机） | `stage-4` 玩家亲手完成校准 | 落地花窗外四区红管按 D01→D04 顺序爆亮直冲中环！ |

---

## 表 7｜`SEAM-01`～`04` 实体过渡机关需求表 `[待工程实现]`

| 接缝 ID | 连接房间 | 玩家操作动作 | 镜头与过渡时长 | 声音切换要求 | 跳过/异常保底 |
|---|---|---|---|---|---|
| `SEAM-01` | `roofs` → `stage-2` | 挥刀斩断屋脊东端锈死滑索卡扣 | 1.25s 斜向滑行切入档案馆侧窗 | 进窗瞬间雨声硬切归零，起铜摆滴答 | 跳过直落 `stage-2` 出生点 |
| `SEAM-02` | `pendulums` → `stage-3` | 双影踩板掀开送卷竖井盖纵身跳下 | 1.25s 垂直俯冲＋落地微震屏＋火星 | 钟摆声切 144 BPM 重工业 `Foundry_Theme` | 跳过直落 `stage-3` 出生点 |
| `SEAM-03` | `knight` → `stage-5` | 推开左侧矿用成品吊笼并斩断配重锁链 | 1.50s 镜头急升冲破厂顶 | 炉火轰鸣骤变高空寒风＋`Rift_Theme` | 跳过直落 `stage-5` 远眺高台 |
| `SEAM-04` | `mirror` → `stairs` | 双影踩跳跨越最后供能断桥落上旗桥 | 1.25s 水平推镜凸显圣堂管风琴剪影 | 金属铁轨切庄严管风琴 `Sanctum_Theme` | 跳过直落 `stairs` 出生点 |

---

## 表 8｜核心演出分镜与触发时序表（M1 三大重点演出）`[待工程实现]`

| 演出 ID | 位置 | 总时长 | 触发方式 | 可跳过？ | 跳过必保状态写入 |
|---|---|---|---|---|---|
| `CUT_PROLOGUE_INTRO` | `prologue-home` | 15 秒交权（含 99℃ 锅） | 开局自动 | 是 | 赋予控制权、加载 `ITM-001` |
| `CUT_KNIGHT_AFTERMATH` | `knight` | 8 秒（周衡跪姿＋12 蓝灯） | `knight` HP=0 | 是 | 周衡置跪姿、亮 12 蓝灯、开 `SEAM-03` |
| `CUT_CH1_TWIST_18S` | `stage-4` | **18 秒**（详见 `DOC-08` 3.6 节按秒表） | 击败 `BOS-02` 后玩家亲手校准 | **全程可跳过** | **经 `SceneClock` 唯一提交点原子写入 8 项标准键**：`facility.GRID_D01..04=2`、`facility.GRID_MAIN=2`、`fate.BOS-02=2`、`item.ITM-002=1`、`fate.CHR-002`、`scene.CH1_QUESTS_SEALED=1`、`facility.ESCAPE_SHAFT=1`、`scene.CH1_TWIST_DONE=1` |

---

## 表 9｜全部技能、功能齿轮与解锁条件速查表（M2/M3 `[待工程实现]`）

| 稳定 ID | 类别 / 槽位 | 解锁章节与条件 | 新增按键？ | 参数化改动核心点 | 优先级 |
|---|---|---|---|---|---|
| `SKL-BLD-01` | 刃术（永久） | Ch2 胜严沧 | 否（弹反窗内 `J`+方向） | `ParrySurgeWindow = 18`, 48px 位移 | `P1` |
| `SKL-ECH-01` | 回响术（永久） | Ch3 初遇反拍剑卫 | 否（`V`） | 消影 64px 无伤诱空音爆，144 tick CD | `P1` |
| `SKL-BLD-02` | 刃术（永久） | Ch4 胜旧日老沈 | 否（连段命中快蓄） | `QuickChargeWindow = 24`, 蓄力折半 30t | `P2` |
| `SKL-ESC-01` | 擒纵术（永久） | Ch4 拧开旁路阀 | 否（`F` 期间斩击） | 冻结标记解冻反冲，回能封顶 30% | `P2` |
| `GER-D01` | `SLOT-DRV` 主动轮 | Ch2 开放工作台即赠 | 否 | 弹反回能 +90、弹反窗 +2t；轻斩收招 +2t | `P1` |
| `GER-D02` | `SLOT-DRV` 主动轮 | Ch2 `QST-202` / 商铺 | 否 | 重击附 40px 破韧短波；蓄力增至 72t | `P1` |
| `GER-D03` | `SLOT-DRV` 主动轮 | Ch3 白昼回廊探索 | 否 | 空中命中滞空 +8t；禁用地面重击 | `P2` |
| `GER-F01` | `SLOT-FLW` 从动轮 | Ch2 水银港探索 | 否 | `Cross`/`Sync` 窗 24t→36t 返冲刺；录影缩 2.4s | `P1` |
| `GER-F02` | `SLOT-FLW` 从动轮 | Ch3/4 探索 | 否 | 踩影返冲刺＋0.5s 仅踩虚影；槽数限 1 槽 | `P2` |
| `GER-F03` | `SLOT-FLW` 从动轮 | Ch4 深渊时井探索 | 否 | `V` 消影 56px 偏转消弹；0.8s 禁录 CD | `P2` |
| `GER-E01` | `SLOT-ESC` 擒纵轮 | Ch2 末 / Ch3 初 | 否 | 135px 紫圈内享 1.5s 缓冲；自然回充 -15% | `P1` |
| `GER-E02` | `SLOT-ESC` 擒纵轮 | Ch3 总院探索 | 否 | 满能降 360、冻结改 0.55s 短频快循环 | `P2` |
| `GER-E03` | `SLOT-ESC` 擒纵轮 | Ch4/5 探索 | 否 | 完美闪避回能 +120、`Riposte` +1 削韧 | `P2` |

---

## 表 10｜第一章正式档案 ID 与存储位映射表（对接 `GameBootstrap.Records`）`[工程事实]` + `[待工程实现]`

| 位索引 (`MemoryKey`) | 稳定 ID | 所在房 ID | 列表简示标题（完整正文见 `DOC-15` 第三节） | 特殊解锁判定 |
|---|---|---|---|---|
| `bit 0` | `REC-01` | `canal` | 泵工手记 | 拾取即开 |
| `bit 1` | `REC-02` | `roofs` | 屋脊来信 | 拾取即开 |
| `bit 2` | `REC-03` | `stacks` | 借阅卡 | 拾取即开 |
| `bit 3` | `REC-04` | `pendulums` | 校钟规程 | 拾取即开 |
| `bit 4` | `REC-05` | `casting` | 铸钟账簿 | 拾取即开 |
| `bit 5` | `REC-06` | `knight` | 骑士遗言 | 拾取即开 |
| `bit 6` | `REC-07` | `shards` | 断轨报告 | 拾取即开 |
| `bit 7` | `REC-08` | `mirror` | 镜背刻字 | 拾取即开 |
| `bit 8` | `REC-09` | `stairs` | 守门人誓词 | 拾取即开 |
| `bit 9` | `REC-10` | `vestry` | 末页（三态：`LOCKED` / `FRAGMENT` / `COMPLETE`） | **`v0.5.2` 已实现 `ArchiveComplete(mask)==0x3FF` 判断 `[工程事实]`** |

---

## 表 11｜结局判定条件唯一总表（对齐 `DOC-16` `[正式设定]`）

| 结局稳定 ID | 操杆台可用判定逻辑 | 记忆铜片 / 试炼权重 | 关键子变量叠加规则 |
|---|---|---|---|
| `END-01` | `true`（恒定可用） | `0` | 林迟永驻母钟；若 `COND_MED` 为真则顾念苏醒 |
| `END-02` | `true`（恒定可用） | `0` | **若 `COND_MED == true` 顾念凭 48h 飞轮备电存活**；若 `COND_FLOOD == false` 东渠半淹 |
| `END-03` | `COND_BYPASS && COND_FLOOD && COND_MED && COND_ALLY` | `0` | `fate.CHR-003` 决定顾明存活受审或战死补位 |
| `END-04` | `END-03_UNLOCKED && COND_EXT` | `0` | 破除外界封山、重建通海大桥、看第一轮真日落 |

---

## 表 12｜第一章 M1 美术与 BGM 复用/缺失速查表 `[工程事实]` + `[待工程实现]`

| 资源类别 | 稳定资源 ID / 现有资产名 | 复用状态 | 需求摘要与交付方式 |
|---|---|---|---|
| **BGM（零新增即高配！）** | `ARCHON_0.ogg`、`Furnace_Pursuit.ogg`、`Protocol_Collapse.ogg`、`Broken_Clockwork.ogg`、`Temporal_Rush.ogg` | **现成可立即盘活 `[工程事实]`** | 分别接入执鸣一阶段、周衡战、战后 18 秒反转、序章保底、试炼房 |
| **BGM（M1 理想增量）** | `BGM-NEW-01` (`Prologue_Kettle99`)、`BGM-NEW-02` (`Knight_TwelveLamps`) | 缺失（制作人网页版 Gemini 生成） | 序章温情曲＋周衡战后 12 蓝灯沉思曲 |
| **战斗 SFX** | `Assets/Resources/Audio/SFX/*.wav`（36 枚） | **全部保留 `[工程事实]`** | 严禁 Python 程序合成替代 |
| **图集 1（Boss 战后补件）** | `ART-CHR-M1_BossAfter_Sheet.png` | 缺失（制作人生成） | 周衡战后跪姿 4 帧＋`ARCHON-0` 跪毁与校准槽 4 帧 |
| **图集 2（NPC 与序章件）** | `ART-CHR-M1_NpcPrologue_Sheet.png` | 缺失（制作人生成） | 99℃ 药锅、阿穗病榻、陈伯、顾明、陆小舟、老妇、饼篮、`TRN-05`、`C-07` |
| **图集 3（环境与接缝件）** | `ART-PRP-M1_SeamGrid_Sheet.png` | 缺失（制作人生成） | 四区暗红回流管（灭/亮）、百米洪墙远景、红漆管＋12 蓝灯、`SEAM-01`～`04` 实体件 |
| **图集 4（UI 纸条/档案框）** | `ART-UI-M1_LetterArchive.png` | 缺失（制作人生成） | 气动纸条信纸 UI 框＋档案卡框（理想版另增 3 张 CG 与半身立绘） |

---

## 表 13｜工程实现优先级与依赖关系路线图 `[待工程实现]`

```mermaid
flowchart LR
    P0A["M1-P0-1: 独立QuestState架构\n+ 5处正式NPC替换"] --> P0B["M1-P0-2: QST-101~104\n单向流程与即时存档"]
    P0A --> P0C["M1-P0-3: BGM盘活切歌\n(ARCHON_0 / Furnace / Collapse)"]
    P0B --> P0D["M1-P0-4: stage-4 校准槽\n+ 18秒反转 + 8项跳过原子结算"]
    P0D --> P1A["M1-P1-1: 序章 prologue-home\n+ 99度药锅交互"]
    P0D --> P1B["M1-P1-2: SEAM-01~04\n实体过渡机关"]
    P0D --> P1C["M1-P1-3: knight 跪姿\n+ 12蓝灯 + 10条正式档案正文"]
    P1A --> P1D["M1-P1-4: 9间平底房垂直重构\n+ 更新91项回归与人工体验验收"]
    P1D --> M2["M2 里程碑: 第二~三章\n+ 三槽功能齿轮系统 + 新反制敌兵"]
```

---

## 表 14｜阶段 B 裁决归档表（`DEC-01`～`03` 已正式结案 `[正式设定]`）

| 决策 ID | 最终制作人裁决 | 执行约束 |
|---|---|---|
| `DEC-01` | **批准方案 A**（M1 分两批重构全部 9 间探索房） | M1-A 优先重构 `canal`/`stacks`/`pendulums`/`stairs` 并同时保活全部四支线、周衡跪姿、管网、`SEAM-01`～`04` 与反转；M1-B 完成 `roofs`/`casting`/`shards`/`mirror`/`vestry`。 |
| `DEC-02` | **批准方案 A**（彻底放弃双影换位与本体空间瞬移） | 含第五章限定房间版本一并废止，改用机械因果谜题（双轨平台/远端控制器/同步吊笼）。 |
| `DEC-03` | **批准方案 A**（首批 4 张核心像素图集＋2 首理想 BGM） | 首批 NPC 先用静态精灵，半身像/表情差分/3 张 CG 于第一章完整人工试玩验收后分批补齐。 |
