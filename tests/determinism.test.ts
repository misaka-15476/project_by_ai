import { describe, expect, it } from 'vitest';
import { DEFAULT_SEED, createEmptyInput, type InputFrame, type ReplayData } from '../src/core/contracts';
import { getStageById } from '../src/content/levels';
import { GameEngine } from '../src/game/engine';
import {
  createShowcaseReplayInputs,
  verifyMultiHzDeterminism,
} from '../src/game/replay';

function createCustomEchoSequence(ticks: number = 320): InputFrame[] {
  const frames: InputFrame[] = new Array(ticks);
  for (let t = 0; t < ticks; t++) {
    const f = createEmptyInput(t);

    // Move right and record an Echo, jump, dash, slash, deploy Echo, then attempt head-bounce
    if (t < 80) {
      f.moveX = 1;
      f.aimX = 1;
    } else if (t < 150) {
      f.moveX = -1;
      f.aimX = -1;
    } else if (t < 240) {
      f.moveX = 1;
      f.aimX = 1;
    } else {
      f.moveX = 0;
      f.aimX = 1;
    }

    // Start Echo recording at tick 10, spawn at tick 70
    if (t === 10 || t === 70) {
      f.echoPressed = true;
    }

    // Jumps (including fall-onto-echo timing window after spawn)
    if (t === 24 || t === 96 || t === 160 || t === 210) {
      f.jumpPressed = true;
    }
    if (
      (t >= 24 && t < 44) ||
      (t >= 96 && t < 116) ||
      (t >= 160 && t < 182) ||
      (t >= 210 && t < 230)
    ) {
      f.jumpHeld = true;
    }

    // Dashes
    if (t === 45 || t === 130 || t === 190) {
      f.dashPressed = true;
    }

    // Slashes
    if (t === 35 || t === 110 || t === 175 || t === 250) {
      f.slashPressed = true;
    }

    frames[t] = f;
  }
  return frames;
}

describe('multi-Hz determinism verification', () => {
  const stageIds = ['stage-1', 'stage-4'] as const;

  for (const stageId of stageIds) {
    it(`produces identical 30/60/144Hz hashes on ${stageId} for showcase replay`, () => {
      const level = getStageById(stageId);
      expect(level).toBeDefined();
      if (!level) return;

      const inputs = createShowcaseReplayInputs(360);
      const replay: ReplayData = {
        levelId: stageId,
        seed: DEFAULT_SEED,
        ticks: inputs.length,
        inputs,
        finalHash: 0,
      };

      const report = verifyMultiHzDeterminism(level, replay, 'showcase');
      expect(report.passed).toBe(true);
      expect(report.cadenceConsistent).toBe(true);
      expect(report.matchesRecording).toBeNull();
      expect(report.truncated).toBe(false);
      expect(report.source).toBe('showcase');
      expect(report.firstDivergenceTick).toBeNull();
      expect(report.hashes.hz30).toBe(report.hashes.hz60);
      expect(report.hashes.hz60).toBe(report.hashes.hz144);
      expect(report.ticksVerified).toBe(360);
      expect(report.stepP99Ms).toBeGreaterThanOrEqual(0);
    });

    it(`produces identical 30/60/144Hz hashes on ${stageId} for scripted Echo + combat sequence`, () => {
      const level = getStageById(stageId);
      expect(level).toBeDefined();
      if (!level) return;

      const inputs = createCustomEchoSequence(320);
      const replay: ReplayData = {
        levelId: stageId,
        seed: DEFAULT_SEED,
        ticks: inputs.length,
        inputs,
        finalHash: 0,
      };

      const report = verifyMultiHzDeterminism(level, replay, 'showcase');
      expect(report.passed).toBe(true);
      expect(report.cadenceConsistent).toBe(true);
      expect(report.truncated).toBe(false);
      expect(report.firstDivergenceTick).toBeNull();
      expect(report.hashes.hz30).toBe(report.hashes.hz60);
      expect(report.hashes.hz60).toBe(report.hashes.hz144);
      expect(report.ticksVerified).toBe(320);
      expect(report.stepP99Ms).toBeGreaterThanOrEqual(0);
    });
  }

  it('fails verification when recorded replay finalHash is tampered or replay is truncated', () => {
    const level = getStageById('stage-1');
    expect(level).toBeDefined();
    if (!level) return;

    const engine = new GameEngine(level, DEFAULT_SEED, 'playing');
    const showcase = createShowcaseReplayInputs(90);
    let idx = 0;
    while (engine.getWorld().tick < 90) {
      engine.tick(1 / 60, (tick) => showcase[idx++] ?? createEmptyInput(tick));
    }

    const recorded = engine.getRecorder().finalize(engine.getWorld().computeWorldHash());
    const validReport = verifyMultiHzDeterminism(level, recorded, 'recorded');
    expect(validReport.passed).toBe(true);
    expect(validReport.source).toBe('recorded');
    expect(validReport.cadenceConsistent).toBe(true);
    expect(validReport.matchesRecording).toBe(true);
    expect(validReport.truncated).toBe(false);

    const tampered: ReplayData = {
      ...recorded,
      finalHash: (recorded.finalHash ^ 0x1) >>> 0,
    };
    const tamperedReport = verifyMultiHzDeterminism(level, tampered, 'recorded');
    expect(tamperedReport.passed).toBe(false);
    expect(tamperedReport.cadenceConsistent).toBe(true);
    expect(tamperedReport.matchesRecording).toBe(false);
    expect(tamperedReport.error).toBeDefined();

    const tamperedZero: ReplayData = {
      ...recorded,
      finalHash: 0,
    };
    const defaultSourceZeroReport = verifyMultiHzDeterminism(level, tamperedZero);
    expect(defaultSourceZeroReport.source).toBe('recorded');
    expect(defaultSourceZeroReport.passed).toBe(false);
    expect(defaultSourceZeroReport.matchesRecording).toBe(false);
    expect(defaultSourceZeroReport.error).toBeDefined();

    const truncatedReplay: ReplayData = {
      ...recorded,
      truncated: true,
    };
    const truncatedReport = verifyMultiHzDeterminism(level, truncatedReplay, 'recorded');
    expect(truncatedReport.passed).toBe(false);
    expect(truncatedReport.truncated).toBe(true);
    expect(truncatedReport.error).toBeDefined();
  });

  it('executes exactly 120 simulation ticks per 1.0s wall-clock across 30Hz, 60Hz, and 144Hz', () => {
    const level = getStageById('stage-1');
    expect(level).toBeDefined();
    if (!level) return;

    const runOneSecondAtHz = (hz: number): number => {
      const engine = new GameEngine(level, DEFAULT_SEED, 'playing');
      const dt = 1 / hz;
      for (let i = 0; i < hz; i++) {
        engine.tick(dt, (tick) => createEmptyInput(tick));
      }
      return engine.getWorld().tick;
    };

    expect(runOneSecondAtHz(30)).toBe(120);
    expect(runOneSecondAtHz(60)).toBe(120);
    expect(runOneSecondAtHz(144)).toBe(120);
  });
});
