import {
  DEFAULT_SEED,
  type Challenge, FIXED_DT,
  FIXED_STEP_EPS,
  MAX_SUBSTEPS,
  createEmptyInput,
  type DeterminismReport,
  type InputFrame,
  type LevelData,
  type ReplayData,
} from '../core/contracts';
import { toHexHash } from '../core/hash';
import { GameWorld } from './world';

export const MAX_REPLAY_TICKS = 36000;

function cloneInputFrame(input: InputFrame, tickOverride?: number): InputFrame {
  return {
    tick: tickOverride !== undefined ? tickOverride : input.tick,
    moveX: input.moveX,
    moveY: input.moveY,
    jumpHeld: input.jumpHeld,
    jumpPressed: input.jumpPressed,
    dashPressed: input.dashPressed,
    slashPressed: input.slashPressed,
    echoPressed: input.echoPressed,
    aimX: input.aimX,
    aimY: input.aimY,
  };
}

export class ReplayRecorder {
  private challenge: Challenge = 'standard';
  private levelId = '';
  private seed: number = DEFAULT_SEED;
  private inputs: InputFrame[] = [];
  private truncated = false;

  reset(levelId: string, seed: number = DEFAULT_SEED, challenge: Challenge = 'standard'): void {
    this.challenge = challenge;
    this.levelId = levelId;
    this.seed = seed >>> 0;
    this.inputs = [];
    this.truncated = false;
  }

  record(input: InputFrame): void {
    if (this.inputs.length >= MAX_REPLAY_TICKS) {
      this.truncated = true;
      return;
    }
    this.inputs.push(cloneInputFrame(input, this.inputs.length));
  }

  finalize(finalHash: number): ReplayData {
    const copied: InputFrame[] = new Array(this.inputs.length);
    for (let i = 0; i < this.inputs.length; i++) {
      const frame = this.inputs[i];
      copied[i] = frame ? cloneInputFrame(frame, i) : createEmptyInput(i);
    }
    return {
      challenge: this.challenge,
      levelId: this.levelId,
      seed: this.seed >>> 0,
      ticks: copied.length,
      inputs: copied,
      finalHash: finalHash >>> 0,
      truncated: this.truncated,
    };
  }

  isTruncated(): boolean {
    return this.truncated;
  }

  getInputs(): readonly InputFrame[] {
    return this.inputs;
  }

  getTicks(): number {
    return this.inputs.length;
  }

  getLevelId(): string {
    return this.levelId;
  }

  getSeed(): number {
    return this.seed;
  }
}

/**
 * Generates a deterministic showcase input sequence exercising run, jump,
 * wall/air movement, dash, slash, and Chrono-Echo record/playback.
 */
export function createShowcaseReplayInputs(ticks: number = 360): InputFrame[] {
  const count = Math.max(1, Math.min(MAX_REPLAY_TICKS, Math.floor(ticks)));
  const frames: InputFrame[] = new Array(count);
  for (let t = 0; t < count; t++) {
    const f = createEmptyInput(t);
    // Run right, jump, record echo, dash, slash, deploy echo, backtrack & slash
    if (t < 120) {
      f.moveX = 1;
      f.aimX = 1;
      f.aimY = 0;
    } else if (t < 210) {
      f.moveX = 1;
      f.aimX = 1;
      f.aimY = -0.25;
    } else if (t < 270) {
      f.moveX = -1;
      f.aimX = -1;
      f.aimY = 0;
    } else {
      f.moveX = 1;
      f.aimX = 1;
      f.aimY = 0;
    }

    // Echo record start at tick 18, deploy at tick 150
    if (t === 18 || t === 150) {
      f.echoPressed = true;
    }

    // Jumps with held arc
    if (t === 36 || t === 120 || t === 210 || t === 290) {
      f.jumpPressed = true;
    }
    if (
      (t >= 36 && t < 58) ||
      (t >= 120 && t < 142) ||
      (t >= 210 && t < 232) ||
      (t >= 290 && t < 312)
    ) {
      f.jumpHeld = true;
    }

    // Dashes
    if (t === 75 || t === 185 || t === 320) {
      f.dashPressed = true;
    }

    // Slashes (including parry-capable swings)
    if (t === 60 || t === 105 || t === 168 || t === 245 || t === 335) {
      f.slashPressed = true;
    }

    frames[t] = f;
  }
  return frames;
}

interface CadenceRunResult {
  hashes: Uint32Array;
  finalHash: number;
  stepP99Ms: number;
}

function nowMs(): number {
  return typeof globalThis.performance !== 'undefined' ? globalThis.performance.now() : 0;
}

function runCadencePass(
  level: LevelData,
  seed: number,
  inputs: readonly InputFrame[],
  frameDt: number,
  challenge: Challenge = 'standard',
  measureTimings: boolean
): CadenceRunResult {
  const totalTicks = inputs.length;
  const world = new GameWorld(level, seed, 'playing', challenge);
  const hashes = new Uint32Array(totalTicks);
  const timings = measureTimings ? new Float64Array(totalTicks) : null;

  let accumulator = 0;
  let tickIndex = 0;
  let guardFrames = 0;
  const maxFrames = totalTicks * 12 + 1024;

  while (tickIndex < totalTicks && guardFrames < maxFrames) {
    guardFrames++;
    accumulator += frameDt * (challenge === 'turbo' ? 1.25 : 1);
    let substeps = 0;

    while (
      accumulator + FIXED_STEP_EPS >= FIXED_DT &&
      tickIndex < totalTicks &&
      substeps < MAX_SUBSTEPS
    ) {
      const input = inputs[tickIndex] ?? createEmptyInput(tickIndex);
      if (timings !== null) {
        const t0 = nowMs();
        world.step(input);
        timings[tickIndex] = Math.max(0, nowMs() - t0);
      } else {
        world.step(input);
      }
      hashes[tickIndex] = world.computeWorldHash() >>> 0;
      tickIndex++;
      substeps++;
      accumulator -= FIXED_DT;
      if (accumulator < 0) {
        accumulator = 0;
      }
    }

    if (accumulator > MAX_SUBSTEPS * FIXED_DT) {
      accumulator = MAX_SUBSTEPS * FIXED_DT;
    }
  }

  let stepP99Ms = 0;
  if (timings !== null && totalTicks > 0) {
    const sorted = Array.from(timings).sort((a, b) => a - b);
    const p99Idx = Math.min(sorted.length - 1, Math.max(0, Math.floor((sorted.length - 1) * 0.99)));
    stepP99Ms = sorted[p99Idx] ?? 0;
  }

  const finalHash =
    totalTicks > 0 ? (hashes[totalTicks - 1] ?? world.computeWorldHash()) >>> 0 : world.computeWorldHash() >>> 0;

  return {
    hashes,
    finalHash,
    stepP99Ms,
  };
}

function formatHex(hash: number): string {
  return `0x${toHexHash(hash >>> 0)}`;
}

export function verifyMultiHzDeterminism(
  level: LevelData,
  replay: ReplayData,
  source: 'recorded' | 'showcase' = 'recorded'
): DeterminismReport {
  const levelId = replay.levelId || level.id;
  const totalTicks = replay.inputs.length;
  const resolvedSource: 'recorded' | 'showcase' = source;
  const truncated =
    Boolean(replay.truncated) ||
    (typeof replay.ticks === 'number' && replay.ticks > replay.inputs.length);

  if (totalTicks === 0) {
    return {
      passed: false,
      levelId,
      ticksVerified: 0,
      firstDivergenceTick: null,
      hashes: {
        hz30: '0x00000000',
        hz60: '0x00000000',
        hz144: '0x00000000',
      },
      stepP99Ms: 0,
      cadenceConsistent: false,
      matchesRecording: resolvedSource === 'recorded' ? false : null,
      truncated,
      source: resolvedSource,
      error: 'Replay has 0 recorded input ticks.',
    };
  }

  const seed = (replay.seed ?? DEFAULT_SEED) >>> 0;
  const run30 = runCadencePass(level, seed, replay.inputs, 1 / 30, replay.challenge, false);
  const run60 = runCadencePass(level, seed, replay.inputs, 1 / 60, replay.challenge, true);
  const run144 = runCadencePass(level, seed, replay.inputs, 1 / 144, replay.challenge, false);

  let firstDivergenceTick: number | null = null;
  for (let i = 0; i < totalTicks; i++) {
    const h30 = run30.hashes[i];
    const h60 = run60.hashes[i];
    const h144 = run144.hashes[i];
    if (h30 !== h60 || h60 !== h144) {
      firstDivergenceTick = i;
      break;
    }
  }

  const cadenceConsistent = firstDivergenceTick === null;
  const expectedHash = replay.finalHash >>> 0;
  const matchesRecording: boolean | null =
    resolvedSource === 'recorded'
      ? cadenceConsistent &&
        run30.finalHash === expectedHash &&
        run60.finalHash === expectedHash &&
        run144.finalHash === expectedHash
      : null;

  const passed = cadenceConsistent && matchesRecording !== false && !truncated;

  let error: string | undefined;
  if (!cadenceConsistent) {
    error = `Multi-Hz divergence detected at tick ${firstDivergenceTick}.`;
  } else if (matchesRecording === false) {
    error = `Verified final hash ${formatHex(run60.finalHash)} does not match recorded hash ${formatHex(expectedHash)}.`;
  } else if (truncated) {
    error = `Replay recording was truncated at ${MAX_REPLAY_TICKS} ticks.`;
  }

  const report: DeterminismReport = {
    passed,
    levelId,
    ticksVerified: totalTicks,
    firstDivergenceTick,
    hashes: {
      hz30: formatHex(run30.finalHash),
      hz60: formatHex(run60.finalHash),
      hz144: formatHex(run144.finalHash),
    },
    stepP99Ms: Number(run60.stepP99Ms.toFixed(4)),
    cadenceConsistent,
    matchesRecording,
    truncated,
    source: resolvedSource,
  };
  if (error !== undefined) {
    report.error = error;
  }
  return report;
}
