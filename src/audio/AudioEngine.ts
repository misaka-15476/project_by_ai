import type { GameEvent } from '../core/contracts';

type AudioContextCtor = typeof AudioContext;

interface WebAudioWindow extends Window {
  AudioContext?: AudioContextCtor;
  webkitAudioContext?: AudioContextCtor;
}

const PENTATONIC_HZ: readonly number[] = [
  110.0, // A2
  130.81, // C3
  146.83, // D3
  164.81, // E3
  196.0, // G3
  220.0, // A3
  261.63, // C4
  329.63, // E4
];

const BOSS_SCALE_HZ: readonly number[] = [
  82.41, // E2
  98.0, // G2
  103.83, // G#2 (tension)
  110.0, // A2
  123.47, // B2
  146.83, // D3
  155.56, // D#3
  164.81, // E3
];

function clamp01(value: number): number {
  if (!Number.isFinite(value)) return 0;
  return Math.max(0, Math.min(1, value));
}

function getAudioContextCtor(): AudioContextCtor | null {
  if (typeof window === 'undefined') return null;
  const win = window as WebAudioWindow;
  return win.AudioContext ?? win.webkitAudioContext ?? null;
}

/**
 * Pure Web Audio API procedural SFX & dynamic ambient cyber-ink pulse engine.
 * Zero external audio assets. All operations fail safely as no-ops when Web Audio
 * is unavailable or blocked by autoplay policy.
 */
export class AudioEngine {
  private ctx: AudioContext | null = null;
  private masterGain: GainNode | null = null;
  private noiseBuffer: AudioBuffer | null = null;

  private muted = false;
  private volume = 0.65;
  private disposed = false;

  private musicActive = false;
  private musicBoss = false;
  private musicPhase2 = false;
  private seqTimer: number | null = null;
  private seqIntervalMs: number | null = null;
  private seqStep = 0;

  unlock(): void {
    if (this.disposed) return;

    try {
      if (this.ctx && this.ctx.state === 'running') {
        return;
      }

      if (!this.ctx) {
        const Ctor = getAudioContextCtor();
        if (!Ctor) return;
        this.ctx = new Ctor();
        this.masterGain = this.ctx.createGain();
        this.masterGain.gain.value = this.muted ? 0 : this.volume;
        this.masterGain.connect(this.ctx.destination);
        this.noiseBuffer = this.createNoiseBuffer(this.ctx);
      }

      if (this.ctx.state === 'running') {
        this.syncSequencer();
      } else if (this.ctx.state === 'suspended') {
        void this.ctx
          .resume()
          .then(() => {
            if (!this.disposed && !this.muted && this.musicActive) {
              this.syncSequencer();
            }
          })
          .catch(() => {
            // Ignore autoplay rejection; next user gesture will retry.
          });
      }
    } catch {
      // Safe no-op if audio subsystem is unavailable.
    }
  }

  setMuted(m: boolean): void {
    this.muted = Boolean(m);
    this.applyMasterGain();
    this.syncSequencer();
  }

  isMuted(): boolean {
    return this.muted;
  }

  toggleMute(): boolean {
    this.setMuted(!this.muted);
    return this.muted;
  }

  setVolume(v: number): void {
    this.volume = clamp01(v);
    this.applyMasterGain();
  }

  getVolume(): number {
    return this.volume;
  }

  updateMusicState(active: boolean, isBoss: boolean, phase2: boolean): void {
    if (this.disposed) return;
    const changed =
      this.musicActive !== active ||
      this.musicBoss !== isBoss ||
      this.musicPhase2 !== phase2;
    this.musicActive = active;
    this.musicBoss = isBoss;
    this.musicPhase2 = phase2;
    if (changed) {
      this.syncSequencer();
    }
  }

  playEvent(ev: GameEvent): void {
    if (this.disposed || this.muted) return;
    const ctx = this.getActiveContext();
    if (!ctx) return;

    try {
      const now = ctx.currentTime;
      switch (ev.type) {
        case 'jump':
          this.playTone(now, 210, 460, 0.11, 'triangle', 0.16);
          break;
        case 'land': {
          const intensity = clamp01(ev.intensity ?? 0.6);
          this.playTone(now, 130, 52, 0.08, 'sine', 0.08 + intensity * 0.1);
          this.playNoise(now, 0.05, 420, 'lowpass', 0.04 + intensity * 0.06);
          break;
        }
        case 'wall_jump':
          this.playTone(now, 280, 620, 0.12, 'triangle', 0.16);
          this.playNoise(now, 0.06, 1200, 'bandpass', 0.08);
          break;
        case 'dash':
          this.playNoise(now, 0.14, 1800, 'bandpass', 0.16, 420);
          this.playTone(now, 320, 120, 0.12, 'sawtooth', 0.08);
          break;
        case 'slash': {
          const pitchBoost = ev.fromEcho ? 1.18 : 1.0;
          this.playNoise(now, 0.09, 2600 * pitchBoost, 'highpass', 0.14);
          this.playTone(
            now,
            540 * pitchBoost,
            190 * pitchBoost,
            0.09,
            'sawtooth',
            ev.fromEcho ? 0.07 : 0.1,
          );
          break;
        }
        case 'parry': {
          // Resonant metallic gold chime.
          const intensity = 0.8 + clamp01(ev.intensity ?? 1) * 0.2;
          this.playTone(now, 987.77, 1046.5, 0.42, 'sine', 0.22 * intensity);
          this.playTone(now, 1480.0, 1567.98, 0.36, 'triangle', 0.16 * intensity);
          this.playTone(now, 2637.02, 2489.02, 0.24, 'sine', 0.1 * intensity);
          this.playTone(now, 180, 65, 0.14, 'sine', 0.18 * intensity);
          break;
        }
        case 'echo_record_start':
          this.playTone(now, 330, 660, 0.14, 'sine', 0.14);
          this.playTone(now + 0.05, 495, 740, 0.12, 'triangle', 0.09);
          break;
        case 'echo_spawn':
          this.playTone(now, 240, 720, 0.22, 'triangle', 0.16);
          this.playTone(now + 0.04, 480, 960, 0.18, 'sine', 0.12);
          break;
        case 'echo_clear':
          this.playTone(now, 520, 180, 0.16, 'sine', 0.11);
          break;
        case 'echo_bounce':
          this.playTone(now, 392, 784, 0.16, 'triangle', 0.18);
          this.playTone(now + 0.03, 587.33, 880, 0.12, 'sine', 0.1);
          break;
        case 'plate_toggle': {
          const pressed = ev.pressed !== false;
          this.playTone(
            now,
            pressed ? 280 : 380,
            pressed ? 440 : 210,
            0.09,
            'square',
            0.09,
          );
          break;
        }
        case 'crystal_pickup':
          this.playTone(now, 659.25, 659.25, 0.14, 'sine', 0.14);
          this.playTone(now + 0.05, 987.77, 1174.66, 0.22, 'triangle', 0.15);
          break;
        case 'enemy_hit':
          this.playTone(now, 220, 95, 0.09, 'sawtooth', 0.13);
          this.playNoise(now, 0.05, 900, 'bandpass', 0.09);
          break;
        case 'enemy_die':
          this.playTone(now, 260, 62, 0.22, 'sawtooth', 0.16);
          this.playNoise(now, 0.18, 1200, 'lowpass', 0.15, 220);
          break;
        case 'shield_block':
          this.playTone(now, 620, 380, 0.11, 'square', 0.12);
          this.playTone(now, 1240, 920, 0.09, 'triangle', 0.08);
          break;
        case 'shield_break':
          this.playNoise(now, 0.22, 2200, 'bandpass', 0.18, 400);
          this.playTone(now, 740, 140, 0.26, 'sawtooth', 0.16);
          this.playTone(now + 0.04, 1180, 320, 0.18, 'triangle', 0.12);
          break;
        case 'boss_phase2':
          // Deep sub-bass drop + metallic tension swell.
          this.playTone(now, 145, 36, 0.85, 'sine', 0.34);
          this.playTone(now, 190, 48, 0.72, 'sawtooth', 0.14);
          this.playNoise(now, 0.45, 900, 'lowpass', 0.18, 140);
          this.playTone(now + 0.18, 440, 220, 0.42, 'triangle', 0.12);
          break;
        case 'boss_stagger':
          this.playTone(now, 587.33, 293.66, 0.34, 'triangle', 0.2);
          this.playTone(now + 0.02, 880, 440, 0.28, 'sine', 0.16);
          break;
        case 'boss_die':
          this.playTone(now, 180, 32, 0.95, 'sawtooth', 0.22);
          this.playNoise(now, 0.65, 1600, 'lowpass', 0.2, 160);
          this.playArpeggio(now + 0.22, [220, 261.63, 329.63, 440, 659.25], 0.07, 0.14);
          break;
        case 'player_hit':
          this.playTone(now, 190, 72, 0.18, 'sawtooth', 0.2);
          this.playNoise(now, 0.11, 700, 'lowpass', 0.14);
          break;
        case 'player_die':
          this.playTone(now, 280, 64, 0.4, 'sawtooth', 0.2);
          this.playNoise(now, 0.24, 900, 'lowpass', 0.14, 180);
          break;
        case 'stage_clear':
          // Triumphant ascending arpeggio.
          this.playArpeggio(
            now,
            [392.0, 493.88, 587.33, 783.99, 987.77, 1174.66],
            0.075,
            0.16,
          );
          break;
        case 'checkpoint':
          this.playTone(now, 523.25, 523.25, 0.12, 'triangle', 0.14);
          this.playTone(now + 0.08, 783.99, 783.99, 0.24, 'sine', 0.15);
          break;
        case 'bullet_fire': {
          const base = ev.owner === 'enemy' ? 310 : 520;
          this.playTone(now, base, base * 0.45, 0.065, 'square', 0.055);
          break;
        }
        default: {
          const exhaustive: never = ev;
          void exhaustive;
          break;
        }
      }
    } catch {
      // Never allow audio synthesis errors to interrupt gameplay.
    }
  }

  dispose(): void {
    this.disposed = true;
    this.stopSequencer();
    if (this.ctx) {
      const ctx = this.ctx;
      this.ctx = null;
      this.masterGain = null;
      this.noiseBuffer = null;
      void ctx.close().catch(() => {
        // Ignore close errors.
      });
    }
  }

  private getActiveContext(): AudioContext | null {
    if (!this.ctx || !this.masterGain) return null;
    if (this.ctx.state !== 'running') return null;
    return this.ctx;
  }

  private applyMasterGain(): void {
    if (!this.ctx || !this.masterGain) return;
    try {
      const target = this.muted ? 0 : this.volume;
      this.masterGain.gain.setTargetAtTime(target, this.ctx.currentTime, 0.015);
    } catch {
      // No-op.
    }
  }

  private syncSequencer(): void {
    const shouldRun =
      !this.disposed &&
      !this.muted &&
      this.musicActive &&
      this.ctx !== null &&
      this.ctx.state === 'running';

    if (!shouldRun) {
      this.stopSequencer();
      return;
    }

    const intervalMs = this.musicPhase2 ? 185 : this.musicBoss ? 225 : 290;
    if (this.seqTimer !== null && this.seqIntervalMs === intervalMs) {
      return;
    }

    this.stopSequencer();
    this.seqIntervalMs = intervalMs;
    this.seqTimer = window.setInterval(() => {
      this.tickSequencer();
    }, intervalMs);
  }

  private stopSequencer(): void {
    if (this.seqTimer !== null) {
      window.clearInterval(this.seqTimer);
      this.seqTimer = null;
    }
    this.seqIntervalMs = null;
  }

  private tickSequencer(): void {
    if (this.disposed || this.muted || !this.musicActive) {
      this.stopSequencer();
      return;
    }
    const ctx = this.getActiveContext();
    if (!ctx) return;

    const step = this.seqStep++;
    const now = ctx.currentTime;
    const scale = this.musicBoss ? BOSS_SCALE_HZ : PENTATONIC_HZ;

    // Subtle sub-pulse on downbeats.
    if (step % 4 === 0) {
      const bassHz = this.musicPhase2 ? 55.0 : this.musicBoss ? 61.74 : 55.0;
      this.playTone(
        now,
        bassHz * (step % 8 === 0 ? 1 : 0.943),
        bassHz * 0.6,
        this.musicBoss ? 0.19 : 0.24,
        'sine',
        this.musicPhase2 ? 0.11 : this.musicBoss ? 0.085 : 0.055,
      );
    }

    // Sparse cyber-ink pluck arpeggio.
    const pattern: readonly number[] = this.musicBoss
      ? [0, -1, 3, 2, 0, -1, 5, 4]
      : [0, -1, 2, -1, 4, -1, 3, 1];
    const idx = pattern[step % pattern.length];
    if (idx !== undefined && idx >= 0) {
      const freq = scale[idx % scale.length];
      if (freq !== undefined) {
        this.playTone(
          now,
          freq * (this.musicPhase2 && step % 2 === 0 ? 2 : 1),
          freq,
          this.musicBoss ? 0.14 : 0.18,
          this.musicBoss ? 'triangle' : 'sine',
          this.musicPhase2 ? 0.045 : this.musicBoss ? 0.036 : 0.024,
        );
      }
    }

    // Light ink-brush hi-hat tick during boss / phase 2.
    if (this.musicBoss && (step % 2 === 1 || this.musicPhase2)) {
      this.playNoise(
        now,
        0.028,
        this.musicPhase2 ? 4600 : 3400,
        'highpass',
        this.musicPhase2 ? 0.032 : 0.02,
      );
    }
  }

  private playTone(
    startTime: number,
    startFreq: number,
    endFreq: number,
    durationSec: number,
    type: OscillatorType,
    peakGain: number,
  ): void {
    const ctx = this.ctx;
    const master = this.masterGain;
    if (!ctx || !master) return;

    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(Math.max(20, startFreq), startTime);
    if (Math.abs(endFreq - startFreq) > 0.5) {
      osc.frequency.exponentialRampToValueAtTime(
        Math.max(20, endFreq),
        startTime + durationSec,
      );
    }

    const safePeak = Math.max(0.0005, Math.min(0.6, peakGain));
    gain.gain.setValueAtTime(0.0001, startTime);
    gain.gain.linearRampToValueAtTime(safePeak, startTime + Math.min(0.012, durationSec * 0.2));
    gain.gain.exponentialRampToValueAtTime(0.0001, startTime + durationSec);

    osc.connect(gain);
    gain.connect(master);
    osc.start(startTime);
    osc.stop(startTime + durationSec + 0.02);
  }

  private playNoise(
    startTime: number,
    durationSec: number,
    startCutoffHz: number,
    filterType: BiquadFilterType,
    peakGain: number,
    endCutoffHz?: number,
  ): void {
    const ctx = this.ctx;
    const master = this.masterGain;
    const buffer = this.noiseBuffer;
    if (!ctx || !master || !buffer) return;

    const source = ctx.createBufferSource();
    source.buffer = buffer;

    const filter = ctx.createBiquadFilter();
    filter.type = filterType;
    filter.frequency.setValueAtTime(Math.max(60, startCutoffHz), startTime);
    if (endCutoffHz !== undefined) {
      filter.frequency.exponentialRampToValueAtTime(
        Math.max(60, endCutoffHz),
        startTime + durationSec,
      );
    }
    filter.Q.value = filterType === 'bandpass' ? 2.2 : 0.8;

    const gain = ctx.createGain();
    const safePeak = Math.max(0.0005, Math.min(0.5, peakGain));
    gain.gain.setValueAtTime(0.0001, startTime);
    gain.gain.linearRampToValueAtTime(safePeak, startTime + 0.006);
    gain.gain.exponentialRampToValueAtTime(0.0001, startTime + durationSec);

    source.connect(filter);
    filter.connect(gain);
    gain.connect(master);
    source.start(startTime);
    source.stop(startTime + durationSec + 0.02);
  }

  private playArpeggio(
    startTime: number,
    notesHz: readonly number[],
    stepSec: number,
    peakGain: number,
  ): void {
    for (let i = 0; i < notesHz.length; i++) {
      const hz = notesHz[i];
      if (hz === undefined) continue;
      this.playTone(
        startTime + i * stepSec,
        hz,
        hz * 1.005,
        0.26,
        i % 2 === 0 ? 'triangle' : 'sine',
        peakGain * (0.85 + i * 0.03),
      );
    }
  }

  private createNoiseBuffer(ctx: AudioContext): AudioBuffer {
    const sampleRate = ctx.sampleRate;
    const length = Math.max(1, Math.floor(sampleRate * 0.5));
    const buffer = ctx.createBuffer(1, length, sampleRate);
    const data = buffer.getChannelData(0);
    // Deterministic LCG noise so buffer creation is fast & self-contained.
    let state = 0x1a2b3c4d;
    for (let i = 0; i < length; i++) {
      state = (Math.imul(state, 1664525) + 1013904223) >>> 0;
      data[i] = (state / 0x80000000) - 1;
    }
    return buffer;
  }
}
