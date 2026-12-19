import { MemoryStorage } from './MemoryStorage';
import { describe, expect, it } from 'vitest';
import {
  FIXED_DT,
  PLAYER_H,
  PLAYER_W,
  TILE_SIZE,
  TileType,
  createEmptyInput,
  type GameEvent,
  type LevelData,
} from '../src/core/contracts';
import { isPointOrRectOnSpike, moveAndCollide, raycastWorld } from '../src/core/physics';
import { ChronoEchoSystem } from '../src/game/echo';
import { GameEngine } from '../src/game/engine';
import { PlayerController } from '../src/game/player';
import { GameWorld } from '../src/game/world';
import {
  SAVE_STORAGE_KEY,
  createDefaultSaveData,
  loadSaveData,
  recordStageCompletion,
  saveSaveData,
} from '../src/storage/saveStore';

function buildTestArena(width = 24, height = 12): LevelData {
  const grid = new Array<number>(width * height).fill(TileType.EMPTY);
  for (let x = 0; x < width; x++) {
    grid[x] = TileType.SOLID;
    grid[(height - 1) * width + x] = TileType.SOLID;
  }
  for (let y = 0; y < height; y++) {
    grid[y * width] = TileType.SOLID;
    grid[y * width + (width - 1)] = TileType.SOLID;
  }
  const goal = { tx: width - 3, ty: height - 2 };
  grid[goal.ty * width + goal.tx] = TileType.GOAL;

  return {
    version: 1,
    id: 'test-arena',
    name: 'Test Arena',
    subtitle: 'Physics & Echo Tests',
    width,
    height,
    grid,
    spawn: { tx: 2, ty: height - 2 },
    goal,
    plates: [],
    gates: [],
    crystals: [],
    checkpoints: [],
    enemies: [],
    boss: null,
    hints: [],
    parTimeSec: 20,
  };
}


describe('physics CCD', () => {
  it('prevents high-speed dash/move from tunneling through a 1-tile (32px) solid wall', () => {
    const level = buildTestArena(24, 12);
    const wallTx = 10;
    for (let ty = 1; ty < level.height - 1; ty++) {
      level.grid[ty * level.width + wallTx] = TileType.SOLID;
    }
    const wallLeft = wallTx * TILE_SIZE;

    // Extreme velocity moving 160px in a single tick (5x a 32px wall)
    const startX = wallLeft - PLAYER_W - 12;
    const startY = (level.height - 2) * TILE_SIZE - PLAYER_H;
    const res = moveAndCollide(
      level,
      [],
      { x: startX, y: startY, w: PLAYER_W, h: PLAYER_H },
      160 / FIXED_DT,
      0,
      FIXED_DT,
    );

    expect(res.hitX).toBe(true);
    expect(res.x + PLAYER_W).toBeLessThanOrEqual(wallLeft + 0.001);
    expect(res.vx).toBe(0);
  });

  it('deactivates a fast enemy bullet on a 1-tile solid wall without tunneling through', () => {
    const level = buildTestArena(24, 12);
    const wallTx = 10;
    for (let ty = 1; ty < level.height - 1; ty++) {
      level.grid[ty * level.width + wallTx] = TileType.SOLID;
    }
    const wallLeft = wallTx * TILE_SIZE;

    const world = new GameWorld(level);
    const bullet = world.bullets.acquire();
    expect(bullet).not.toBeNull();
    if (!bullet) return;

    bullet.id = 1;
    bullet.x = wallLeft - 16;
    bullet.y = 6 * TILE_SIZE;
    bullet.prevX = bullet.x;
    bullet.prevY = bullet.y;
    bullet.vx = 12000; // 100px per tick at 120Hz -> > 3x wall thickness
    bullet.vy = 0;
    bullet.radius = 5;
    bullet.owner = 'enemy';
    bullet.parried = false;
    bullet.active = true;
    bullet.lifeTicks = 120;

    expect(world.bullets.activeCount).toBe(1);
    world.step(createEmptyInput(0));
    expect(world.bullets.activeCount).toBe(0);
  });

  it('collides and deactivates a radius-5 bullet grazing a wall bottom edge at y=416 from y=417', () => {
    // Wall tile at ty=12 spans y=[384..416], tx=23 spans x=[736..768]
    const level = buildTestArena(30, 16);
    level.grid[12 * level.width + 23] = TileType.SOLID;

    const world = new GameWorld(level);
    const bullet = world.bullets.acquire();
    expect(bullet).not.toBeNull();
    if (!bullet) return;

    bullet.id = 1;
    bullet.x = 700;
    bullet.y = 417; // 1px below wall bottom (y=416), well within radius=5
    bullet.prevX = 700;
    bullet.prevY = 417;
    bullet.vx = 150 / FIXED_DT; // Travels (700, 417) -> (850, 417) in 1 tick
    bullet.vy = 0;
    bullet.radius = 5;
    bullet.owner = 'enemy';
    bullet.parried = false;
    bullet.active = true;
    bullet.lifeTicks = 120;

    expect(world.bullets.activeCount).toBe(1);
    world.step(createEmptyInput(0));
    expect(world.bullets.activeCount).toBe(0);
  });

  it('returns cleanly without hanging when given huge finite coordinates (1e20)', () => {
    const level = buildTestArena(24, 12);

    const moveRes = moveAndCollide(
      level,
      [],
      { x: 1e20, y: 1e20, w: PLAYER_W, h: PLAYER_H },
      500,
      0,
      FIXED_DT,
    );
    expect(moveRes.hitX).toBe(false);
    expect(moveRes.hitY).toBe(false);
    expect(moveRes.vx).toBe(0);
    expect(moveRes.vy).toBe(0);

    const rayRes = raycastWorld(level, [], 1e20, 1e20, 1e20 + 100, 1e20);
    expect(rayRes.hit).toBe(false);

    const spikeRes = isPointOrRectOnSpike(level, {
      x: 1e20,
      y: 1e20,
      w: PLAYER_W,
      h: PLAYER_H,
    });
    expect(spikeRes).toBe(false);
  });
});

describe('Chrono-Echo mechanics & lifecycle', () => {
  it('triggers head-bounce once when falling onto Echo, refreshes dash, ignores ascending, and enforces cooldown', () => {
    const echo = new ChronoEchoSystem();
    const player = new PlayerController(100, 100);
    const events: GameEvent[] = [];

    // Activate echo with 6 recorded frames at (100, 200)
    echo.handleToggle(player, events);
    player.x = 100;
    player.y = 200;
    for (let i = 0; i < 6; i++) {
      echo.recordFrame(player, events);
    }
    echo.handleToggle(player, events); // spawn echo at (100, 200)
    expect(echo.state).toBe('active');

    // Ascending across Echo top edge must NOT trigger bounce
    player.x = 100;
    player.prevY = 200 - PLAYER_H + 6;
    player.y = 200 - PLAYER_H - 4;
    player.vy = -200;
    player.dashReady = false;
    expect(echo.checkHeadBounce(player, events)).toBe(false);
    expect(player.dashReady).toBe(false);

    // Falling onto Echo top edge MUST trigger bounce and refresh dash
    player.prevY = 200 - PLAYER_H - 6;
    player.y = 200 - PLAYER_H + 2;
    player.vy = 280;
    player.dashReady = false;
    expect(echo.checkHeadBounce(player, events)).toBe(true);
    expect(player.dashReady).toBe(true);
    expect(player.vy).toBeLessThan(0);
    expect(echo.bounceCooldownTicks).toBeGreaterThan(0);

    // Immediate re-trigger during cooldown must be blocked
    player.prevY = 200 - PLAYER_H - 6;
    player.y = 200 - PLAYER_H + 2;
    player.vy = 280;
    player.dashReady = false;
    expect(echo.checkHeadBounce(player, events)).toBe(false);
  });

  it('deduplicates Echo slash hits per (eventId, targetId)', () => {
    const echo = new ChronoEchoSystem();
    expect(echo.canHitTarget(7, 'enemy:t1')).toBe(true);
    echo.markTargetHit(7, 'enemy:t1');
    expect(echo.canHitTarget(7, 'enemy:t1')).toBe(false);
    expect(echo.canHitTarget(7, 'enemy:t2')).toBe(true);
    expect(echo.canHitTarget(8, 'enemy:t1')).toBe(true);
  });

  it('destroys Echo immediately on player death, respawnAtCheckpoint(), and restartStage()', () => {
    const level = buildTestArena();
    const world = new GameWorld(level);

    const activateEcho = () => {
      const start = createEmptyInput(world.tick);
      start.echoPressed = true;
      world.step(start);
      for (let i = 0; i < 8; i++) {
        world.step(createEmptyInput(world.tick));
      }
      const spawn = createEmptyInput(world.tick);
      spawn.echoPressed = true;
      world.step(spawn);
      expect(world.echo.state).toBe('active');
    };

    // 1. Player death clears Echo immediately
    activateEcho();
    const spikeTx = 10;
    const spikeTy = level.height - 2;
    world.level.grid[spikeTy * world.level.width + spikeTx] = TileType.SPIKE;
    world.player.x = spikeTx * TILE_SIZE + 6;
    world.player.y = spikeTy * TILE_SIZE + 2;
    world.player.vx = 0;
    world.player.vy = 0;
    world.step(createEmptyInput(world.tick));
    expect(world.player.alive).toBe(false);
    expect(world.echo.state).toBe('idle');

    // 2. respawnAtCheckpoint() clears Echo immediately
    world.respawnAtCheckpoint();
    activateEcho();
    world.respawnAtCheckpoint();
    expect(world.echo.state).toBe('idle');

    // 3. restartStage() clears Echo immediately
    activateEcho();
    world.restartStage();
    expect(world.echo.state).toBe('idle');
  });

  it('prioritizes death over stage clear on the same frame', () => {
    const level = buildTestArena();
    // Put goal at (10, 10) and a spike immediately adjacent at (11, 10)
    const tx = 10;
    const ty = level.height - 2;
    level.goal = { tx, ty };
    level.grid[ty * level.width + tx] = TileType.GOAL;
    level.grid[ty * level.width + (tx + 1)] = TileType.SPIKE;

    const world = new GameWorld(level);
    // Straddle both goal (320..352) and spike (357..379) rects simultaneously
    world.player.x = tx * TILE_SIZE + 20; // 340..360
    world.player.y = ty * TILE_SIZE + 2; // 322..352
    world.player.vx = 0;
    world.player.vy = 0;

    world.step(createEmptyInput(0));
    expect(world.player.alive).toBe(false);
    expect(world.cleared).toBe(false);
    expect(world.mode).toBe('playing');
  });

  it('preserves echoPressed edge input during hitstop and starts recording on the next active tick', () => {
    const level = buildTestArena();
    const world = new GameWorld(level);
    world.hitstopTicks = 2;

    const pressEcho = createEmptyInput(0);
    pressEcho.echoPressed = true;
    world.step(pressEcho); // hitstop tick 1 -> latched
    expect(world.echo.state).toBe('idle');

    world.step(createEmptyInput(1)); // hitstop tick 2 -> still latched
    expect(world.echo.state).toBe('idle');

    world.step(createEmptyInput(2)); // first active tick -> consumes latched echoPressed
    expect(world.echo.state).toBe('recording');
  });

  it('preserves upward dash direction pressed during hitstop and released before resume', () => {
    const level = buildTestArena();
    const world = new GameWorld(level);
    world.hitstopTicks = 2;

    const upDash = createEmptyInput(0);
    upDash.moveY = -1;
    upDash.dashPressed = true;
    world.step(upDash); // hitstop tick 1 -> latches dash + moveY=-1

    world.step(createEmptyInput(1)); // hitstop tick 2 -> key already released
    expect(world.player.dashing).toBe(false);

    world.step(createEmptyInput(2)); // first active tick -> executes latched upward dash
    expect(world.player.dashing).toBe(true);
    expect(world.player.vy).toBeLessThan(0);
  });

  it('preserves upward dash direction pressed during a slowMo skip tick and released before resume', () => {
    const level = buildTestArena();
    const world = new GameWorld(level);
    world.slowMoTicks = 3; // odd -> first tick is skipped

    const upDash = createEmptyInput(0);
    upDash.moveY = -1;
    upDash.dashPressed = true;
    world.step(upDash); // skipped slow-mo tick -> latches dash + moveY=-1
    expect(world.player.dashing).toBe(false);

    world.step(createEmptyInput(1)); // active slow-mo tick (slowMoTicks=2 -> even) with key released
    expect(world.player.dashing).toBe(true);
    expect(world.player.vy).toBeLessThan(0);
  });

  it('keeps latched upward dash direction separate from a subsequent rightward slash during hitstop', () => {
    const level = buildTestArena();
    const world = new GameWorld(level);
    world.hitstopTicks = 2;

    const upDash = createEmptyInput(0);
    upDash.moveX = 0;
    upDash.moveY = -1;
    upDash.dashPressed = true;
    world.step(upDash); // hitstop tick 1 -> latches upward dash

    const rightSlash = createEmptyInput(1);
    rightSlash.moveX = 1;
    rightSlash.moveY = 0;
    rightSlash.slashPressed = true;
    world.step(rightSlash); // hitstop tick 2 -> latches rightward slash without overwriting dash dir
    expect(world.player.dashing).toBe(false);

    world.step(createEmptyInput(2)); // active tick -> executes both with their own directions
    expect(world.player.dashing).toBe(true);
    expect(world.player.vx).toBe(0);
    expect(world.player.vy).toBe(-560);
    expect(world.player.slashTicks).toBeGreaterThan(0);
    expect(world.player.slashDirX).toBe(1);
    expect(world.player.slashDirY).toBe(0);
  });

  it('does not let a slowMo-latched rightward slash overwrite a fresh active-tick upward dash', () => {
    const level = buildTestArena();
    const world = new GameWorld(level);
    world.slowMoTicks = 3; // odd -> first tick is skipped

    const rightSlash = createEmptyInput(0);
    rightSlash.moveX = 1;
    rightSlash.moveY = 0;
    rightSlash.slashPressed = true;
    world.step(rightSlash); // skipped slow-mo tick -> latches rightward slash
    expect(world.player.dashing).toBe(false);

    const upDash = createEmptyInput(1);
    upDash.moveX = 0;
    upDash.moveY = -1;
    upDash.dashPressed = true;
    world.step(upDash); // active tick -> fresh upward dash + latched rightward slash
    expect(world.player.dashing).toBe(true);
    expect(world.player.vx).toBe(0);
    expect(world.player.vy).toBe(-560);
    expect(world.player.slashTicks).toBeGreaterThan(0);
    expect(world.player.slashDirX).toBe(1);
    expect(world.player.slashDirY).toBe(0);
  });

  it('resets plates and gates on respawnAtCheckpoint() when even spawn is blocked by a closed inverted gate', () => {
    const level = buildTestArena();
    level.plates = [{ id: 'p1', tx: 8, ty: level.height - 2, widthTiles: 2 }];
    level.gates = [
      {
        id: 'g-inv',
        tx: level.spawn.tx,
        ty: level.spawn.ty - 1,
        heightTiles: 2,
        plateId: 'p1',
        inverted: true,
      },
    ];
    const world = new GameWorld(level);
    // Stand on plate long enough to close the inverted gate over spawn
    world.player.x = 8 * TILE_SIZE + 4;
    world.player.y = (level.height - 1) * TILE_SIZE - PLAYER_H;
    for (let i = 0; i < 60; i++) {
      world.step(createEmptyInput(i));
    }
    expect(world.getClosedGateSolids().length).toBe(1);

    // Respawning must reset plates/gates so spawn is unobstructed
    world.respawnAtCheckpoint();
    expect(world.getClosedGateSolids().length).toBe(0);
  });

  it('rejects NaN spawn coordinates and dangling gate placement without plates in editor commands', () => {
    const level = buildTestArena();
    const engine = new GameEngine(level, undefined, 'editor');
    const origSpawn = { ...engine.getCurrentLevel().spawn };

    const nanRes = engine.applyEditorCommand({
      type: 'place_entity',
      tool: 'spawn',
      tx: Number.NaN,
      ty: 5,
    });
    expect(nanRes).toBe(false);
    expect(engine.getCurrentLevel().spawn).toEqual(origSpawn);

    const danglingGateRes = engine.applyEditorCommand({
      type: 'place_entity',
      tool: 'gate',
      tx: 10,
      ty: 5,
    });
    expect(danglingGateRes).toBe(false);
    expect(engine.getCurrentLevel().gates.length).toBe(0);
  });
});

describe('saveStore resilience', () => {
  it('falls back to default save on corrupted JSON', () => {
    const storage = new MemoryStorage();
    storage.setItem(SAVE_STORAGE_KEY, '{not valid json!!!');
    const loaded = loadSaveData(storage);
    expect(loaded).toEqual(createDefaultSaveData());
  });

  it('strips/ignores prototype pollution keys in stages', () => {
    const storage = new MemoryStorage();
    const raw =
      '{"version":1,"muted":true,"volume":0.5,"stages":{"__proto__":{"polluted":true},"stage-1":{"bestTimeSec":15,"bestRank":"S","deathless":true,"bestParries":3}},"customLevels":[]}';
    storage.setItem(SAVE_STORAGE_KEY, raw);

    const loaded = loadSaveData(storage);
    expect(({} as Record<string, unknown>).polluted).toBeUndefined();
    expect(Object.prototype.hasOwnProperty.call(loaded.stages, '__proto__')).toBe(false);
    expect(loaded.stages['stage-1']).toEqual({
      bestTimeSec: 15,
      bestRank: 'S',
      deathless: true,
      bestParries: 3,
    });
    expect(loaded.muted).toBe(true);
    expect(loaded.volume).toBe(0.5);
  });

  it('returns false without throwing when setItem throws QuotaExceededError', () => {
    const storage = new MemoryStorage();
    const err = new Error('Quota exceeded');
    err.name = 'QuotaExceededError';
    storage.throwOnSet = err;

    const ok = saveSaveData(createDefaultSaveData(), storage);
    expect(ok).toBe(false);
  });

  it('tracks best time, best rank, deathless, and best parries in recordStageCompletion', () => {
    const base = createDefaultSaveData();

    const first = recordStageCompletion(base, 'stage-1', 30, 'B', 1, 1);
    expect(first.isNewBest).toBe(true);
    expect(first.updated.stages['stage-1']).toEqual({
      bestTimeSec: 30,
      bestRank: 'B',
      deathless: false,
      bestParries: 1,
    });

    const fasterDeathless = recordStageCompletion(first.updated, 'stage-1', 20, 'S', 0, 2);
    expect(fasterDeathless.isNewBest).toBe(true);
    expect(fasterDeathless.updated.stages['stage-1']).toEqual({
      bestTimeSec: 20,
      bestRank: 'S',
      deathless: true,
      bestParries: 2,
    });

    const slowerHigherParry = recordStageCompletion(
      fasterDeathless.updated,
      'stage-1',
      45,
      'C',
      3,
      5,
    );
    expect(slowerHigherParry.isNewBest).toBe(false);
    expect(slowerHigherParry.updated.stages['stage-1']).toEqual({
      bestTimeSec: 20,
      bestRank: 'S',
      deathless: true,
      bestParries: 5,
    });
  });
});
