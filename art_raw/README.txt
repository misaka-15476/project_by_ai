《CHRONO-ECHO // 时序回响》原始美术图集投放目录 (art_raw)
====================================================

请将 Gemini 生成的 8 张 PNG 图集放入本目录：
  E:\Entertainment\game\art_raw\

支持无前缀命名（如 Hero_Master.png）或编号前缀命名（如 01_Hero_Master.png），不区分大小写：

  1. Hero_Master.png        (8x8 网格，品红 #FF00FF 抠图)
  2. Enemies_Master.png     (6x6 网格，品红 #FF00FF 抠图)
  3. Archon_Master.png      (4x4 网格，品红 #FF00FF 抠图)
  4. Tileset_Master.png     (8x8 网格，品红 #FF00FF 抠图)
  5. Props_Master.png       (6x6 网格，品红 #FF00FF 抠图)
  6. VFX_Master.png         (8x8 网格，品红 #FF00FF 抠图)
  7. Background_Far.png     (1x2 网格，不透明背景层，默认跳过抠图)
  8. Background_Near.png    (1x2 网格，不透明背景层，默认跳过抠图)

切片与质检命令：
  python E:\Entertainment\game\tools\slice_atlases.py

可选参数：
  --tolerance 85            调整 #FF00FF 色键容差（默认 85）
  --only Hero_Master        仅处理指定图集
  --key-backgrounds         强制对 07-08 背景层也执行品红抠图
  --nearest-resize WxH      按最近邻采样将每个切片归一化到指定尺寸
  --self-test               运行自动化自检（不依赖真实图集）

质检（QC）输出：
  切片完成后，请检查暗色背景（#141824）的 QC 联系表 PNG：
  E:\Entertainment\game\ChronoEchoUnity\Assets\Art\Sliced\_QC\

重点检查边缘是否残留紫色溢色（spill/halo）、网格切分是否错位、空单元格是否正确跳过。
