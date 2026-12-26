# 东环旧城实际输入验收
普通版 Playtests/Walk224234。将 docs/playtest/route_*.txt 和本目录 walk_*.txt 放入独立测试副本 CHRONO-ECHO_Data/Routes，分别使用 -walkHigh、-walkLow、-walkStreet。每次启动新进程，从 TestSlot 空档开始 CreateCampaign，序章起步，经过泵站出口即结束。按物理帧读取输入，通道使用与 B 相同的 UseCity 检查。禁止把这些回放放进发行包。
Pro 版 Playtests/Walk224657。测试副本保留 pro.flag，额外用 pro 子目录两条输入覆盖测试副本同名文件，运行 -walkStreet。首房被击退后补跳过墙，泵站增加 144 帧靠近压力板，自动使用 O、Y。Street3.log 为通过证据。-checkOverdrive 单独检查四招触发，不属于新档路线。普通版三路和 Pro 街道均零死亡，不代表完整章节难度。
