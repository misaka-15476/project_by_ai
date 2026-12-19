import { expect, it } from 'vitest';
import { createEmptyInput, type Challenge } from '../src/core/contracts';
import { getStageById } from '../src/content/levels';
import { validateLevel } from '../src/content/levelValidator';
import { GameEngine } from '../src/game/engine';
import { GameWorld } from '../src/game/world';
import { MemoryStorage } from './MemoryStorage';
import { SAVE_STORAGE_KEY, createDefaultSaveData, loadSaveData, saveSaveData, recordStageCompletion } from '../src/storage/saveStore';

const level = getStageById('stage-5')!;

// A full input-only route. Wait for the first shot before closing on the shield.
function route(i: number) {
  const f = createEmptyInput(i);
  f.echoPressed = [1, 15, 260, 295].includes(i);
  f.jumpPressed = [16, 1073, 1265].includes(i);
  f.jumpHeld = true;
  f.moveX = i >= 95 && (i < 260 || (i >= 295 && i < 550) || i >= 730) ? 1 : 0;
  f.slashPressed = i > 500 && i % 30 === 0;
  f.dashPressed = i === 1353;
  return f;
}

it('validates and clears the gauntlet without damage via echo, dual gates, reflection and both gaps', () => {
  expect(validateLevel(level).ok).toBe(true);
  const w = new GameWorld(level);
  let dual = false;
  for (let i = 0; i < 1500 && !w.cleared; i++) {
    w.step(route(i));
    if (w.getClosedGateSolids().length === 0) dual = true;
  }
  expect(dual).toBe(true);
  expect(w.toWorldView()).toMatchObject({
    cleared: true, deathCount: 0, echoBounceCount: 1, enemiesKilled: 2,
    player: { hp: 3 }, parryCount: 2, stylePoints: 1300, peakStyleCombo: 5,
  });
});

it.each<Challenge>(['standard', 'turbo', 'glass_cannon'])('matches every replay hash and wall clock at 30/60/144 Hz in %s', challenge => {
  const hashes = [30, 60, 144].map(hz => {
    const engine = new GameEngine(level, 42, 'playing', challenge);
    for (let i = 0; i < hz * 8; i++) engine.tick(1 / hz, route);
    const w = engine.getWorld();
    expect(w.tick).toBe(challenge === 'turbo' ? 1200 : 960);
    expect(w.dynamicStyleRank).toBe('A');
    expect(engine.verifyDeterminism().passed).toBe(true);
    return w.computeWorldHash();
  });
  expect(new Set(hashes).size).toBe(1);
});

function hit(w: GameWorld) {
  Object.assign(w.bullets.acquire()!, { active: true, owner: 'enemy', x: w.player.x + 10, y: w.player.y + 15 });
  w.step(createEmptyInput(w.tick));
}

it('resets the chain on damage but keeps score and peak', () => {
  const w = new GameWorld(level);
  for (let i = 0; i < 100; i++) w.step(route(i));
  expect(w.styleCombo).toBe(1);
  hit(w);
  expect(w.toWorldView()).toMatchObject({ stylePoints: 150, peakStyleCombo: 1, styleCombo: 0,
    styleDecayTicks: 0, dynamicStyleRank: 'D', player: { hp: 2 } });
});

it('expires after exactly 540 ticks, including hitstop', () => {
  const w = new GameWorld(level);
  for (let i = 0; i <= 90; i++) w.step(route(i));
  expect(w.styleDecayTicks).toBe(540);
  w.hitstopTicks = 540;
  for (let i = 0; i < 539; i++) w.step(createEmptyInput(w.tick));
  expect(w.styleCombo).toBe(1);
  w.step(createEmptyInput(w.tick));
  expect(w.styleCombo).toBe(0);
});

it('glass cannon dies on one hit and respawns and restarts with one HP', () => {
  const w = new GameWorld(level, 1, 'playing', 'glass_cannon');
  hit(w);
  expect(w.deathCount).toBe(1);
  w.respawnAtCheckpoint();
  expect(w.player.hp).toBe(1);
  w.restartStage();
  expect(w.player.maxHp).toBe(1);
});

it('samples ticks 0,12,... and bounds the trace even while frozen', () => {
  const w = new GameWorld(level);
  for (let i = 0; i < 24; i++) w.step(route(i));
  expect(w.trace).toHaveLength(2);
  w.hitstopTicks = 8000;
  for (let i = 0; i < 8000; i++) w.step(createEmptyInput(w.tick));
  expect(w.trace).toHaveLength(600);
  w.restartStage();
  expect(w.trace).toHaveLength(0);
});

const point = { x: 24, y: 66, facing: 1 as const };
it('keeps the fastest trace across rank improvements and independent challenges', () => {
  const a = recordStageCompletion(createDefaultSaveData(), level.id, 12, 'A', 0, 1, [point]).updated;
  const b = recordStageCompletion(a, level.id, 13, 'S', 0, 2, []).updated;
  const c = recordStageCompletion(b, level.id, 9, 'S', 0, 1, Array(700).fill(point), 'turbo').updated;
  const storage = new MemoryStorage();
  expect(saveSaveData(c, storage)).toBe(true);
  const stages = loadSaveData(storage).stages;
  expect(stages[level.id]?.ghost).toEqual([point]);
  expect(stages[level.id]?.bestTimeSec).toBe(12);
  expect(stages['turbo:stage-5']?.ghost).toHaveLength(600);
});

it('discards corrupted ghosts without losing a valid best, and recovers from malformed JSON', () => {
  const data = recordStageCompletion(createDefaultSaveData(), level.id, 10, 'S', 0, 0).updated;
  const store = new MemoryStorage();
  store.setItem(SAVE_STORAGE_KEY, '{');
  expect(loadSaveData(store)).toEqual(createDefaultSaveData());
  for (const bad of [null, { ...point, facing: 0 }, { ...point, x: 1e30 }, { ...point, y: '0' }, { ...point, extra: 1 }]) {
    const raw = JSON.stringify(data).replace('"bestRank"', '"ghost":[' + JSON.stringify(bad) + '],"bestRank"');
    store.setItem(SAVE_STORAGE_KEY, raw);
    expect(loadSaveData(store)).toEqual(data);
  }
});
