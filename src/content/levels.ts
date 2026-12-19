import {
  MIN_LEVEL_WIDTH,
  MIN_LEVEL_HEIGHT,
  TileType,
  cloneLevelData,
  type BossDef,
  type CheckpointDef,
  type CrystalDef,
  type EnemyDef,
  type GateDef,
  type HintDef,
  type LevelData,
  type PlateDef,
} from '../core/contracts';

interface LevelMeta {
  id: string;
  name: string;
  subtitle: string;
  width: number;
  height: number;
  spawn: { tx: number; ty: number };
  goal: { tx: number; ty: number };
  plates?: PlateDef[];
  gates?: GateDef[];
  crystals?: CrystalDef[];
  checkpoints?: CheckpointDef[];
  enemies?: EnemyDef[];
  boss?: BossDef | null;
  hints?: HintDef[];
  parTimeSec: number;
}

function buildFromRows(meta: LevelMeta, rows: readonly string[]): LevelData {
  if (rows.length !== meta.height) {
    throw new Error(
      `Level "${meta.id}" row count mismatch: expected ${meta.height}, got ${rows.length}.`,
    );
  }

  const grid: number[] = [];
  for (let y = 0; y < meta.height; y++) {
    const row = rows[y];
    if (row === undefined || row.length !== meta.width) {
      throw new Error(
        `Level "${meta.id}" row ${y} width mismatch: expected ${meta.width}, got ${row?.length ?? 0}.`,
      );
    }
    for (let x = 0; x < meta.width; x++) {
      const ch = row[x];
      if (ch === '#') grid.push(TileType.SOLID);
      else if (ch === '^') grid.push(TileType.SPIKE);
      else if (ch === '=') grid.push(TileType.ONEWAY);
      else if (ch === 'G') grid.push(TileType.GOAL);
      else grid.push(TileType.EMPTY);
    }
  }

  // Ensure goal tile matches TileType.GOAL
  const goalIdx = meta.goal.ty * meta.width + meta.goal.tx;
  if (goalIdx >= 0 && goalIdx < grid.length && grid[goalIdx] === TileType.EMPTY) {
    grid[goalIdx] = TileType.GOAL;
  }

  return {
    version: 1,
    id: meta.id,
    name: meta.name,
    subtitle: meta.subtitle,
    width: meta.width,
    height: meta.height,
    grid,
    spawn: { tx: meta.spawn.tx, ty: meta.spawn.ty },
    goal: { tx: meta.goal.tx, ty: meta.goal.ty },
    plates: meta.plates ?? [],
    gates: meta.gates ?? [],
    crystals: meta.crystals ?? [],
    checkpoints: meta.checkpoints ?? [],
    enemies: meta.enemies ?? [],
    boss: meta.boss ?? null,
    hints: meta.hints ?? [],
    parTimeSec: meta.parTimeSec,
  };
}

// ---------------------------------------------------------------------------
// Stage 1: 墨境初醒 · Ink Awakening (56 x 18)
// ---------------------------------------------------------------------------
// Ruler:
//          01234567890123456789012345678901234567890123456789012345
const STAGE_1 = buildFromRows(
  {
    id: 'stage-1',
    name: '墨境初醒',
    subtitle: 'Ink Awakening',
    width: 56,
    height: 18,
    spawn: { tx: 3, ty: 14 },
    goal: { tx: 53, ty: 11 },
    crystals: [
      { id: 's1-c1', tx: 18, ty: 12 },
      { id: 's1-c2', tx: 35, ty: 7 },
    ],
    checkpoints: [{ id: 's1-cp1', tx: 31, ty: 8 }],
    enemies: [{ id: 's1-t1', kind: 'turret', tx: 49, ty: 11, facing: -1 }],
    hints: [
      { tx: 3, ty: 12, text: 'A/D 移动 · Space 跳跃' },
      { tx: 13, ty: 12, text: 'Shift 8向冲刺' },
      { tx: 25, ty: 13, text: '贴墙连跳' },
      { tx: 30, ty: 6, text: 'E 录制/召唤残影 · 踩影二段跳' },
      { tx: 43, ty: 9, text: 'J / 左键 斩击弹反' },
    ],
    parTimeSec: 28,
  },
  [
    //01234567890123456789012345678901234567890123456789012345
    '########################################################', // 0
    '#                                                      #', // 1
    '#                                                      #', // 2
    '#                                                      #', // 3
    '#                                                      #', // 4
    '#                                    ######            #', // 5
    '#                       #            ######            #', // 6
    '#                       #            ######            #', // 7
    '#                       #            ######            #', // 8
    '#                       #    ########                  #', // 9
    '#                       #    ########                  #', // 10
    '#                       #    ########                G #', // 11
    '#                       #    ########     ##############', // 12
    '#                            ########     ##############', // 13
    '#         ^^                 ########     ##############', // 14
    '###############     #################     ##############', // 15
    '###############^^^^^#################^^^^^##############', // 16
    '########################################################', // 17
  ],
);

// ---------------------------------------------------------------------------
// Stage 2: 双重因果 · Dual Causality (60 x 18)
// ---------------------------------------------------------------------------
// Ruler:
//          012345678901234567890123456789012345678901234567890123456789
const STAGE_2 = buildFromRows(
  {
    id: 'stage-2',
    name: '双重因果',
    subtitle: 'Dual Causality',
    width: 60,
    height: 18,
    spawn: { tx: 3, ty: 14 },
    goal: { tx: 57, ty: 14 },
    plates: [
      { id: 's2-p1', tx: 9, ty: 14, widthTiles: 2 },
      { id: 's2-p2', tx: 48, ty: 14, widthTiles: 2 },
    ],
    gates: [
      { id: 's2-g1', tx: 16, ty: 11, heightTiles: 4, plateId: 's2-p1' },
      { id: 's2-g2', tx: 54, ty: 11, heightTiles: 4, plateId: 's2-p2' },
    ],
    crystals: [
      { id: 's2-c1', tx: 24, ty: 11 },
      { id: 's2-c2', tx: 31, ty: 7 },
    ],
    checkpoints: [{ id: 's2-cp1', tx: 20, ty: 14 }],
    enemies: [
      { id: 's2-t1', kind: 'turret', tx: 32, ty: 14, facing: -1 },
      { id: 's2-t2', kind: 'turret', tx: 41, ty: 14, facing: -1 },
      { id: 's2-t3', kind: 'turret', tx: 51, ty: 9, facing: -1 },
    ],
    hints: [
      { tx: 3, ty: 12, text: 'E 录制残影踩住机关，冲刺穿过闸门' },
      { tx: 22, ty: 8, text: '上方捷径：冲刺夺晶' },
      { tx: 46, ty: 11, text: '弹反掩护 · 残影开门' },
    ],
    parTimeSec: 34,
  },
  [
    //012345678901234567890123456789012345678901234567890123456789
    '############################################################', // 0
    '#                                                          #', // 1
    '#                                                          #', // 2
    '#                                                          #', // 3
    '#               #                                     #    #', // 4
    '#               #                                     #    #', // 5
    '#               #                =============        #    #', // 6
    '#               #                                     #    #', // 7
    '#               #                                     #    #', // 8
    '#               #         ===                         #    #', // 9
    '#               #                                  ===#    #', // 10
    '#                                                          #', // 11
    '#                             ====     ====                #', // 12
    '#                                                          #', // 13
    '#                          ^^         ^^                 G #', // 14
    '############################################################', // 15
    '############################################################', // 16
    '############################################################', // 17
  ],
);

// ---------------------------------------------------------------------------
// Stage 3: 破盾连斩 · Aegis Breakers (64 x 18)
// ---------------------------------------------------------------------------
// Ruler:
//          0123456789012345678901234567890123456789012345678901234567890123
const STAGE_3 = buildFromRows(
  {
    id: 'stage-3',
    name: '破盾连斩',
    subtitle: 'Aegis Breakers',
    width: 64,
    height: 18,
    spawn: { tx: 3, ty: 14 },
    goal: { tx: 61, ty: 11 },
    crystals: [
      { id: 's3-c1', tx: 45, ty: 11 },
      { id: 's3-c2', tx: 48, ty: 10 },
    ],
    checkpoints: [{ id: 's3-cp1', tx: 39, ty: 14 }],
    enemies: [
      { id: 's3-e1', kind: 'shield', tx: 14, ty: 14, patrolRange: 3, facing: -1 },
      { id: 's3-t1', kind: 'turret', tx: 20, ty: 11, facing: -1 },
      { id: 's3-e2', kind: 'stalker', tx: 30, ty: 14, patrolRange: 4, facing: -1 },
      { id: 's3-t2', kind: 'turret', tx: 35, ty: 7, facing: -1 },
      { id: 's3-e3', kind: 'shield', tx: 55, ty: 11, patrolRange: 2, facing: -1 },
      { id: 's3-t3', kind: 'turret', tx: 59, ty: 8, facing: -1 },
    ],
    hints: [
      { tx: 4, ty: 12, text: '残影夹击破盾 或 弹反子弹破盾' },
      { tx: 26, ty: 10, text: '潜行刃 + 炮塔协同' },
      { tx: 42, ty: 12, text: '连晶冲刺越过深渊' },
    ],
    parTimeSec: 38,
  },
  [
    //0123456789012345678901234567890123456789012345678901234567890123
    '################################################################', // 0
    '#                                                              #', // 1
    '#                                                              #', // 2
    '#                                                              #', // 3
    '#                                                              #', // 4
    '#                                                              #', // 5
    '#                                                              #', // 6
    '#                                                              #', // 7
    '#                                 =====                        #', // 8
    '#                                                          ====#', // 9
    '#                                                              #', // 10
    '#                         ======                             G #', // 11
    '#                  ####                            #############', // 12
    '#                                             ==   #############', // 13
    '#                                                  #############', // 14
    '###########################################        #############', // 15
    '###########################################^^^^^^^^#############', // 16
    '################################################################', // 17
  ],
);

// ---------------------------------------------------------------------------
// Stage 4: 终局 · ARCHON-0 墨骸执行者 (40 x 16)
// ---------------------------------------------------------------------------
// Ruler:
//          0123456789012345678901234567890123456789
const STAGE_4 = buildFromRows(
  {
    id: 'stage-4',
    name: '终局：墨骸执行者',
    subtitle: 'ARCHON-0',
    width: 40,
    height: 16,
    spawn: { tx: 4, ty: 13 },
    goal: { tx: 36, ty: 13 },
    crystals: [
      { id: 's4-c1', tx: 13, ty: 9 },
      { id: 's4-c2', tx: 26, ty: 9 },
    ],
    checkpoints: [{ id: 's4-cp1', tx: 4, ty: 13 }],
    enemies: [],
    boss: {
      id: 'archon-0',
      tx: 22,
      ty: 13,
      arenaLeftTx: 2,
      arenaRightTx: 37,
    },
    hints: [{ tx: 11, ty: 6, text: '弹反光弹使首领失衡 · 残影协同输出' }],
    parTimeSec: 45,
  },
  [
    //0123456789012345678901234567890123456789
    '########################################', // 0
    '#                                      #', // 1
    '#                                      #', // 2
    '#                                      #', // 3
    '#                                      #', // 4
    '#                                      #', // 5
    '#                                      #', // 6
    '#                                      #', // 7
    '#                                      #', // 8
    '#                                      #', // 9
    '#                                      #', // 10
    '#    ======                  ======    #', // 11
    '#                                      #', // 12
    '#                                   G  #', // 13
    '########################################', // 14
    '########################################', // 15
  ],
);

// Four-tile ascent, paired locks, reflection lane and two sprint gaps.
const STAGE_5 = buildFromRows({
  id: 'stage-5', name: '时序回廊', subtitle: 'Chrono Gauntlet',
  width: 80, height: 18, spawn: { tx: 6, ty: 14 }, goal: { tx: 76, ty: 10 },
  plates: [
    { id: 'echo', tx: 15, ty: 10, widthTiles: 3 },
    { id: 'runner', tx: 22, ty: 10, widthTiles: 7 },
  ],
  gates: [
    { id: 'lock-a', tx: 26, ty: 1, heightTiles: 10, plateId: 'echo' },
    { id: 'lock-b', tx: 27, ty: 1, heightTiles: 10, plateId: 'runner' },
  ],
  enemies: [
    { id: 'guard', kind: 'shield', tx: 39, ty: 10, facing: -1, patrolRange: 2 },
    { id: 'gun', kind: 'turret', tx: 45, ty: 10, facing: -1 },
    { id: 'ambush', kind: 'stalker', tx: 59, ty: 10, facing: -1, patrolRange: 2 },
    { id: 'pursuit', kind: 'stalker', tx: 71, ty: 10, facing: -1, patrolRange: 2 },
  ],
  checkpoints: [{ id: 'entry', tx: 30, ty: 10 }, { id: 'sprint', tx: 48, ty: 10 }],
  crystals: [{ id: 'relay', tx: 54, ty: 8 }, { id: 'finish', tx: 66, ty: 8 }],
  hints: [
    { tx: 6, ty: 9, text: '原地按两次 E · 跳起落在残影头顶' },
    { tx: 19, ty: 7, text: '残影守左板 · 本体踩右板' },
    { tx: 36, ty: 7, text: '迎弹按 J · 反射破盾' },
    { tx: 60, ty: 6, text: '跳过尖刺 · 冲刺穿越潜影' },
  ],
  parTimeSec: 22,
}, Array.from({ length: 18 }, (_, y) =>
  Array.from({ length: 80 }, (_, x) => {
    if (x === 0 || x === 79 || y === 0 || y >= 15) return '#';
    if (y < 11) return ' ';
    if (x < 12) return x >= 5 && y === 11 ? '=' : ' ';
    if ((x >= 52 && x < 55) || (x >= 64 && x < 67)) return y === 11 ? ' ' : '^';
    return '#';
  }).join('')
));

export const BUILTIN_LEVELS: readonly LevelData[] = [
  STAGE_1,
  STAGE_2,
  STAGE_3,
  STAGE_4,
  STAGE_5,
];

export function getStageById(id: string): LevelData | undefined {
  for (let i = 0; i < BUILTIN_LEVELS.length; i++) {
    const level = BUILTIN_LEVELS[i];
    if (level && level.id === id) {
      return cloneLevelData(level);
    }
  }
  return undefined;
}

export function createBlankEditableLevel(): LevelData {
  const width = Math.max(28, MIN_LEVEL_WIDTH);
  const height = Math.max(14, MIN_LEVEL_HEIGHT);
  const grid: number[] = new Array<number>(width * height).fill(TileType.EMPTY);

  for (let x = 0; x < width; x++) {
    grid[x] = TileType.SOLID;
    grid[(height - 1) * width + x] = TileType.SOLID;
    grid[(height - 2) * width + x] = TileType.SOLID;
  }
  for (let y = 0; y < height; y++) {
    grid[y * width] = TileType.SOLID;
    grid[y * width + (width - 1)] = TileType.SOLID;
  }

  const spawn = { tx: 3, ty: height - 3 };
  const goal = { tx: width - 4, ty: height - 3 };
  grid[goal.ty * width + goal.tx] = TileType.GOAL;

  return {
    version: 1,
    id: 'custom-new',
    name: '新关卡',
    subtitle: 'Custom Stage',
    width,
    height,
    grid,
    spawn,
    goal,
    plates: [],
    gates: [],
    crystals: [],
    checkpoints: [],
    enemies: [],
    boss: null,
    hints: [],
    parTimeSec: 30,
  };
}
