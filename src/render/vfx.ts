// Cyber-Ink VFX particle & floating combat text system for CHRONO-ECHO // 时序回响.
// Pure presentation layer: never mutates WorldView or simulation RNG.

import type { GameEvent } from '../core/contracts';
import { ObjectPool } from '../core/pool';

export type ParticleKind = 'spark' | 'ink' | 'ring' | 'afterimage' | 'trail';

export interface Particle {
  x: number;
  y: number;
  vx: number;
  vy: number;
  life: number;
  maxLife: number;
  size: number;
  color: string;
  kind: ParticleKind;
  gravity: number;
  drag: number;
  alpha: number;
  // Auxiliary visual fields for rings, directional streaks, and afterimages
  endSize: number;
  angle: number;
  w: number;
  h: number;
  facing: -1 | 1;
}

export interface FloatingText {
  x: number;
  y: number;
  vy: number;
  life: number;
  maxLife: number;
  text: string;
  color: string;
  scale: number;
}

export interface VfxPoolStats {
  active: number;
  peak: number;
  cap: number;
}

const PARTICLE_CAPACITY = 420;
const FLOATING_TEXT_CAPACITY = 24;

// Presentation-only RNG helpers (strictly isolated from simulation).
function randRange(min: number, max: number): number {
  return min + Math.random() * (max - min);
}

function randAngle(): number {
  return Math.random() * Math.PI * 2;
}

function createParticle(): Particle {
  return {
    x: 0,
    y: 0,
    vx: 0,
    vy: 0,
    life: 0,
    maxLife: 1,
    size: 2,
    color: '#22e6ff',
    kind: 'spark',
    gravity: 0,
    drag: 0,
    alpha: 1,
    endSize: 0,
    angle: 0,
    w: 20,
    h: 30,
    facing: 1,
  };
}

function resetParticle(p: Particle): void {
  p.x = 0;
  p.y = 0;
  p.vx = 0;
  p.vy = 0;
  p.life = 0;
  p.maxLife = 1;
  p.size = 2;
  p.color = '#22e6ff';
  p.kind = 'spark';
  p.gravity = 0;
  p.drag = 0;
  p.alpha = 1;
  p.endSize = 0;
  p.angle = 0;
  p.w = 20;
  p.h = 30;
  p.facing = 1;
}

function createFloatingText(): FloatingText {
  return {
    x: 0,
    y: 0,
    vy: -42,
    life: 0,
    maxLife: 0.85,
    text: '',
    color: '#fde047',
    scale: 1,
  };
}

function resetFloatingText(ft: FloatingText): void {
  ft.x = 0;
  ft.y = 0;
  ft.vy = -42;
  ft.life = 0;
  ft.maxLife = 0.85;
  ft.text = '';
  ft.color = '#fde047';
  ft.scale = 1;
}

export class VfxSystem {
  private readonly particles: ObjectPool<Particle>;
  private readonly texts: ObjectPool<FloatingText>;

  constructor() {
    this.particles = new ObjectPool<Particle>(
      createParticle,
      resetParticle,
      PARTICLE_CAPACITY,
    );
    this.texts = new ObjectPool<FloatingText>(
      createFloatingText,
      resetFloatingText,
      FLOATING_TEXT_CAPACITY,
    );
  }

  getPoolStats(): VfxPoolStats {
    return {
      active: this.particles.activeCount,
      peak: this.particles.peakActive,
      cap: this.particles.capacity,
    };
  }

  reset(): void {
    this.particles.releaseAll();
    this.particles.resetPeak();
    this.texts.releaseAll();
    this.texts.resetPeak();
  }

  spawnParticle(
    x: number,
    y: number,
    vx: number,
    vy: number,
    maxLife: number,
    size: number,
    color: string,
    kind: ParticleKind,
    gravity = 0,
    drag = 0,
    alpha = 1,
    endSize = 0,
    angle = 0,
  ): Particle | null {
    const p = this.particles.acquire();
    if (!p) {
      return null;
    }
    p.x = x;
    p.y = y;
    p.vx = vx;
    p.vy = vy;
    p.life = maxLife;
    p.maxLife = Math.max(0.01, maxLife);
    p.size = size;
    p.color = color;
    p.kind = kind;
    p.gravity = gravity;
    p.drag = drag;
    p.alpha = alpha;
    p.endSize = endSize;
    p.angle = angle;
    return p;
  }

  spawnAfterimage(
    x: number,
    y: number,
    w: number,
    h: number,
    facing: -1 | 1,
    color: string,
    life = 0.22,
    alpha = 0.52,
  ): void {
    const p = this.particles.acquire();
    if (!p) {
      return;
    }
    p.x = x;
    p.y = y;
    p.vx = 0;
    p.vy = 0;
    p.life = life;
    p.maxLife = Math.max(0.01, life);
    p.size = w;
    p.color = color;
    p.kind = 'afterimage';
    p.gravity = 0;
    p.drag = 0;
    p.alpha = alpha;
    p.w = w;
    p.h = h;
    p.facing = facing;
  }

  spawnRing(
    x: number,
    y: number,
    startRadius: number,
    endRadius: number,
    color: string,
    life = 0.34,
    alpha = 0.9,
  ): void {
    this.spawnParticle(
      x,
      y,
      0,
      0,
      life,
      startRadius,
      color,
      'ring',
      0,
      0,
      alpha,
      endRadius,
    );
  }

  spawnFloatingText(
    x: number,
    y: number,
    text: string,
    color: string,
    scale = 1,
    life = 0.9,
  ): void {
    let ft = this.texts.acquire();
    if (!ft) {
      // Evict the popup with the lowest remaining life so important combat callouts always show.
      const active = this.texts.getActiveItems();
      let oldest: FloatingText | undefined;
      for (let i = 0; i < active.length; i++) {
        const cand = active[i];
        if (cand && (!oldest || cand.life < oldest.life)) {
          oldest = cand;
        }
      }
      if (oldest) {
        this.texts.release(oldest);
        ft = this.texts.acquire();
      }
    }
    if (!ft) {
      return;
    }
    ft.x = x + randRange(-8, 8);
    ft.y = y - 14;
    ft.vy = -44;
    ft.life = life;
    ft.maxLife = Math.max(0.1, life);
    ft.text = text;
    ft.color = color;
    ft.scale = scale;
  }

  onEvent(ev: GameEvent): void {
    switch (ev.type) {
      case 'jump': {
        for (let i = 0; i < 8; i++) {
          const spread = randRange(-75, 75);
          this.spawnParticle(
            ev.x + randRange(-8, 8),
            ev.y,
            spread,
            randRange(-25, 20),
            randRange(0.2, 0.36),
            randRange(2.5, 5),
            i % 2 === 0 ? '#7bf3ff' : '#cbd5e1',
            'ink',
            90,
            4.5,
            0.75,
          );
        }
        break;
      }

      case 'land': {
        const power = Math.min(2, Math.max(0.5, ev.intensity ?? 1));
        const count = Math.round(7 * power);
        for (let i = 0; i < count; i++) {
          const dir = i % 2 === 0 ? 1 : -1;
          this.spawnParticle(
            ev.x + randRange(-6, 6),
            ev.y,
            dir * randRange(35, 115) * power,
            randRange(-45, -8) * power,
            randRange(0.22, 0.42),
            randRange(2.5, 5.5),
            i % 3 === 0 ? '#22e6ff' : '#94a3b8',
            'ink',
            220,
            5.0,
            0.68,
          );
        }
        break;
      }

      case 'wall_jump': {
        const away = -(ev.wallDir ?? 1);
        for (let i = 0; i < 11; i++) {
          this.spawnParticle(
            ev.x,
            ev.y + randRange(-10, 10),
            away * randRange(60, 190),
            randRange(-110, 40),
            randRange(0.2, 0.38),
            randRange(2.2, 4.8),
            i % 2 === 0 ? '#22e6ff' : '#f8fafc',
            i % 3 === 0 ? 'spark' : 'ink',
            180,
            4.2,
            0.85,
          );
        }
        this.spawnRing(ev.x, ev.y, 4, 24, '#22e6ff', 0.22, 0.7);
        break;
      }

      case 'dash': {
        const dx = ev.dirX ?? 1;
        const dy = ev.dirY ?? 0;
        const len = Math.hypot(dx, dy) || 1;
        const nx = dx / len;
        const ny = dy / len;
        this.spawnRing(ev.x, ev.y, 6, 34, '#22e6ff', 0.24, 0.85);
        this.spawnAfterimage(
          ev.x - 10,
          ev.y - 15,
          20,
          30,
          nx < 0 ? -1 : 1,
          '#22e6ff',
          0.26,
          0.58,
        );
        for (let i = 0; i < 16; i++) {
          const speed = randRange(90, 260);
          const jitterX = randRange(-45, 45);
          const jitterY = randRange(-45, 45);
          this.spawnParticle(
            ev.x + randRange(-8, 8),
            ev.y + randRange(-10, 10),
            -nx * speed + jitterX,
            -ny * speed + jitterY,
            randRange(0.18, 0.36),
            randRange(2.2, 4.5),
            i % 3 === 0 ? '#f8fafc' : '#22e6ff',
            i % 2 === 0 ? 'trail' : 'spark',
            0,
            5.5,
            0.9,
          );
        }
        break;
      }

      case 'slash': {
        const dx = ev.dirX ?? 1;
        const dy = ev.dirY ?? 0;
        const baseAngle = Math.atan2(dy, dx);
        const primary = ev.fromEcho ? '#c084fc' : '#22e6ff';
        const highlight = ev.fromEcho ? '#f3e8ff' : '#f8fafc';
        for (let i = 0; i < 10; i++) {
          const a = baseAngle + randRange(-0.95, 0.95);
          const spd = randRange(75, 210);
          this.spawnParticle(
            ev.x + Math.cos(a) * randRange(8, 20),
            ev.y + Math.sin(a) * randRange(8, 20),
            Math.cos(a) * spd,
            Math.sin(a) * spd,
            randRange(0.14, 0.26),
            randRange(2, 4),
            i % 3 === 0 ? highlight : primary,
            i % 2 === 0 ? 'trail' : 'spark',
            0,
            6.0,
            0.9,
          );
        }
        break;
      }

      case 'parry': {
        const mult = Math.min(1.6, Math.max(1, ev.intensity ?? 1));
        // Double golden shockwave rings
        this.spawnRing(ev.x, ev.y, 8, 72 * mult, '#fde047', 0.36, 0.98);
        this.spawnRing(ev.x, ev.y, 4, 44 * mult, '#ffffff', 0.22, 0.95);
        // Signature gold cross-sparks (cardinal + diagonal razor flares)
        for (let k = 0; k < 4; k++) {
          const angle = (k * Math.PI) / 2;
          for (let s = 0; s < 3; s++) {
            const spd = (170 + s * 95) * mult;
            this.spawnParticle(
              ev.x,
              ev.y,
              Math.cos(angle) * spd,
              Math.sin(angle) * spd,
              randRange(0.22, 0.38),
              randRange(3.2, 5.2),
              s === 0 ? '#ffffff' : '#fde047',
              'trail',
              0,
              4.8,
              1,
            );
          }
        }
        // Radial golden embers + cyan resonance sparks
        for (let i = 0; i < 20; i++) {
          const a = randAngle();
          const spd = randRange(85, 310) * mult;
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd,
            randRange(0.24, 0.52),
            randRange(2.2, 4.8),
            i % 4 === 0 ? '#22e6ff' : i % 3 === 0 ? '#ffffff' : '#facc15',
            'spark',
            180,
            3.5,
            0.95,
          );
        }
        this.spawnFloatingText(ev.x, ev.y - 8, 'PARRY!', '#fde047', 1.2, 0.95);
        break;
      }

      case 'echo_record_start': {
        this.spawnRing(ev.x, ev.y, 26, 6, '#c084fc', 0.3, 0.8);
        for (let i = 0; i < 12; i++) {
          const a = randAngle();
          this.spawnParticle(
            ev.x + Math.cos(a) * 18,
            ev.y + Math.sin(a) * 18,
            -Math.cos(a) * randRange(40, 90),
            -Math.sin(a) * randRange(40, 90) - 20,
            randRange(0.26, 0.44),
            randRange(2, 4),
            i % 2 === 0 ? '#c084fc' : '#e9d5ff',
            'spark',
            -30,
            3.0,
            0.85,
          );
        }
        break;
      }

      case 'echo_spawn': {
        this.spawnRing(ev.x, ev.y, 6, 48, '#a855f7', 0.34, 0.9);
        this.spawnRing(ev.x, ev.y, 4, 28, '#e9d5ff', 0.22, 0.85);
        for (let i = 0; i < 18; i++) {
          const a = randAngle();
          const spd = randRange(60, 210);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd,
            randRange(0.26, 0.5),
            randRange(2.5, 5.2),
            i % 3 === 0 ? '#e9d5ff' : '#a855f7',
            i % 2 === 0 ? 'spark' : 'ink',
            40,
            3.8,
            0.9,
          );
        }
        break;
      }

      case 'echo_clear': {
        for (let i = 0; i < 14; i++) {
          this.spawnParticle(
            ev.x + randRange(-10, 10),
            ev.y + randRange(-14, 14),
            randRange(-55, 55),
            randRange(-95, -20),
            randRange(0.3, 0.55),
            randRange(2.5, 5.0),
            i % 2 === 0 ? '#a855f7' : '#6b21a8',
            'ink',
            -40,
            2.5,
            0.75,
          );
        }
        break;
      }

      case 'echo_bounce': {
        this.spawnRing(ev.x, ev.y, 6, 52, '#c084fc', 0.32, 0.95);
        this.spawnRing(ev.x, ev.y, 4, 34, '#22e6ff', 0.24, 0.9);
        for (let i = 0; i < 16; i++) {
          const a = randRange(-Math.PI, 0);
          const spd = randRange(90, 240);
          this.spawnParticle(
            ev.x + randRange(-8, 8),
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd - 40,
            randRange(0.24, 0.45),
            randRange(2.4, 4.6),
            i % 2 === 0 ? '#c084fc' : '#22e6ff',
            i % 3 === 0 ? 'trail' : 'spark',
            160,
            3.5,
            0.92,
          );
        }
        this.spawnFloatingText(
          ev.x,
          ev.y - 10,
          'ECHO BOUNCE!',
          '#d8b4fe',
          1.08,
          0.95,
        );
        break;
      }

      case 'plate_toggle': {
        const col = ev.pressed ? '#facc15' : '#64748b';
        for (let i = 0; i < 8; i++) {
          this.spawnParticle(
            ev.x + randRange(-12, 12),
            ev.y,
            randRange(-60, 60),
            randRange(-95, -25),
            randRange(0.22, 0.4),
            randRange(2, 3.6),
            col,
            'spark',
            120,
            3.5,
            0.85,
          );
        }
        break;
      }

      case 'crystal_pickup': {
        this.spawnRing(ev.x, ev.y, 5, 44, '#34d399', 0.32, 0.92);
        for (let i = 0; i < 18; i++) {
          const a = randAngle();
          const spd = randRange(70, 230);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd,
            randRange(0.28, 0.54),
            randRange(2.6, 5.4),
            i % 3 === 0 ? '#d1fae5' : '#10b981',
            i % 2 === 0 ? 'spark' : 'ink',
            260,
            2.8,
            0.95,
          );
        }
        break;
      }

      case 'enemy_hit': {
        const power = Math.min(1.6, Math.max(0.8, ev.intensity ?? 1));
        const count = Math.round(14 * power);
        for (let i = 0; i < count; i++) {
          const a = randAngle();
          const spd = randRange(70, 240) * power;
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd - 30,
            randRange(0.22, 0.46),
            randRange(2.8, 6.2),
            i % 4 === 0 ? '#ffffff' : i % 3 === 0 ? '#18181b' : '#ff3355',
            i % 2 === 0 ? 'ink' : 'spark',
            380,
            3.0,
            0.95,
          );
        }
        this.spawnRing(ev.x, ev.y, 4, 28 * power, '#ff3355', 0.2, 0.85);
        break;
      }

      case 'enemy_die': {
        this.spawnRing(ev.x, ev.y, 8, 56, '#ff3355', 0.34, 0.95);
        this.spawnRing(ev.x, ev.y, 4, 32, '#f8fafc', 0.2, 0.8);
        for (let i = 0; i < 28; i++) {
          const a = randAngle();
          const spd = randRange(65, 310);
          const color =
            i % 5 === 0
              ? '#090b10'
              : i % 4 === 0
                ? '#fda4af'
                : i % 2 === 0
                  ? '#ff3355'
                  : '#9f1239';
          this.spawnParticle(
            ev.x + randRange(-6, 6),
            ev.y + randRange(-6, 6),
            Math.cos(a) * spd,
            Math.sin(a) * spd - 55,
            randRange(0.32, 0.68),
            randRange(3.2, 7.6),
            color,
            i % 3 === 0 ? 'spark' : 'ink',
            440,
            2.4,
            0.95,
          );
        }
        break;
      }

      case 'shield_block': {
        this.spawnRing(ev.x, ev.y, 6, 36, '#facc15', 0.24, 0.9);
        for (let i = 0; i < 14; i++) {
          const a = randAngle();
          const spd = randRange(90, 240);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd,
            randRange(0.18, 0.34),
            randRange(2.2, 4.2),
            i % 2 === 0 ? '#fde047' : '#ffffff',
            'spark',
            220,
            4.0,
            0.95,
          );
        }
        break;
      }

      case 'shield_break': {
        this.spawnRing(ev.x, ev.y, 10, 68, '#facc15', 0.38, 0.98);
        this.spawnRing(ev.x, ev.y, 6, 44, '#ffffff', 0.24, 0.9);
        for (let i = 0; i < 24; i++) {
          const a = randAngle();
          const spd = randRange(90, 320);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd - 45,
            randRange(0.3, 0.62),
            randRange(3, 6.2),
            i % 3 === 0 ? '#fef08a' : '#f59e0b',
            i % 2 === 0 ? 'spark' : 'ink',
            360,
            2.2,
            0.95,
          );
        }
        this.spawnFloatingText(
          ev.x,
          ev.y - 12,
          'SHIELD BREAK!',
          '#facc15',
          1.15,
          1.05,
        );
        break;
      }

      case 'boss_phase2': {
        this.spawnRing(ev.x, ev.y, 14, 150, '#ff1f4c', 0.55, 1);
        this.spawnRing(ev.x, ev.y, 10, 108, '#facc15', 0.42, 0.95);
        this.spawnRing(ev.x, ev.y, 6, 70, '#ffffff', 0.28, 0.9);
        for (let i = 0; i < 42; i++) {
          const a = randAngle();
          const spd = randRange(95, 390);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd - 35,
            randRange(0.4, 0.85),
            randRange(3.5, 8.2),
            i % 4 === 0 ? '#facc15' : i % 3 === 0 ? '#0b0d14' : '#ff1f4c',
            i % 2 === 0 ? 'ink' : 'trail',
            260,
            2.1,
            0.98,
          );
        }
        this.spawnFloatingText(ev.x, ev.y - 26, 'PHASE II!', '#ff3355', 1.35, 1.25);
        break;
      }

      case 'boss_stagger': {
        this.spawnRing(ev.x, ev.y, 10, 88, '#fde047', 0.4, 0.95);
        for (let i = 0; i < 24; i++) {
          const a = randAngle();
          const spd = randRange(80, 280);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd - 50,
            randRange(0.32, 0.65),
            randRange(2.8, 5.6),
            i % 2 === 0 ? '#fde047' : '#c084fc',
            'spark',
            240,
            2.6,
            0.95,
          );
        }
        this.spawnFloatingText(ev.x, ev.y - 24, 'STAGGER!', '#fde047', 1.28, 1.1);
        break;
      }

      case 'boss_die': {
        this.spawnRing(ev.x, ev.y, 16, 190, '#ff1f4c', 0.68, 1);
        this.spawnRing(ev.x, ev.y, 10, 140, '#fde047', 0.52, 0.95);
        this.spawnRing(ev.x, ev.y, 6, 95, '#22e6ff', 0.38, 0.9);
        for (let i = 0; i < 56; i++) {
          const a = randAngle();
          const spd = randRange(80, 420);
          this.spawnParticle(
            ev.x + randRange(-14, 14),
            ev.y + randRange(-18, 18),
            Math.cos(a) * spd,
            Math.sin(a) * spd - 65,
            randRange(0.45, 1.05),
            randRange(3.5, 9.0),
            i % 5 === 0
              ? '#090b10'
              : i % 3 === 0
                ? '#fde047'
                : i % 2 === 0
                  ? '#ff1f4c'
                  : '#f8fafc',
            i % 2 === 0 ? 'ink' : 'spark',
            320,
            1.8,
            0.98,
          );
        }
        this.spawnFloatingText(
          ev.x,
          ev.y - 30,
          'ARCHON FALLEN',
          '#fde047',
          1.35,
          1.5,
        );
        break;
      }

      case 'player_hit': {
        this.spawnRing(ev.x, ev.y, 6, 44, '#ff3355', 0.28, 0.92);
        for (let i = 0; i < 18; i++) {
          const a = randAngle();
          const spd = randRange(80, 260);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd - 35,
            randRange(0.24, 0.5),
            randRange(2.6, 5.8),
            i % 3 === 0 ? '#22e6ff' : '#ff3355',
            i % 2 === 0 ? 'ink' : 'spark',
            360,
            2.8,
            0.95,
          );
        }
        break;
      }

      case 'player_die': {
        this.spawnRing(ev.x, ev.y, 8, 72, '#ff3355', 0.42, 0.98);
        this.spawnRing(ev.x, ev.y, 4, 46, '#22e6ff', 0.3, 0.85);
        for (let i = 0; i < 32; i++) {
          const a = randAngle();
          const spd = randRange(70, 320);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd - 60,
            randRange(0.35, 0.78),
            randRange(3, 7.2),
            i % 4 === 0 ? '#0b0d14' : i % 3 === 0 ? '#22e6ff' : '#ff3355',
            i % 2 === 0 ? 'ink' : 'spark',
            380,
            2.2,
            0.96,
          );
        }
        break;
      }

      case 'stage_clear': {
        this.spawnRing(ev.x, ev.y, 10, 120, '#fde047', 0.55, 0.96);
        this.spawnRing(ev.x, ev.y, 6, 84, '#22e6ff', 0.42, 0.9);
        for (let i = 0; i < 34; i++) {
          const a = randRange(-Math.PI, 0);
          const spd = randRange(110, 340);
          this.spawnParticle(
            ev.x + randRange(-14, 14),
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd - 45,
            randRange(0.45, 0.95),
            randRange(2.8, 5.8),
            i % 3 === 0 ? '#22e6ff' : i % 2 === 0 ? '#fde047' : '#ffffff',
            'spark',
            260,
            1.9,
            0.96,
          );
        }
        const label = ev.rank ? `CLEAR // RANK ${ev.rank}` : 'STAGE CLEAR!';
        this.spawnFloatingText(ev.x, ev.y - 24, label, '#fde047', 1.25, 1.4);
        break;
      }

      case 'checkpoint': {
        this.spawnRing(ev.x, ev.y, 6, 56, '#34d399', 0.42, 0.92);
        for (let i = 0; i < 16; i++) {
          this.spawnParticle(
            ev.x + randRange(-10, 10),
            ev.y + randRange(-6, 8),
            randRange(-55, 55),
            randRange(-150, -45),
            randRange(0.38, 0.72),
            randRange(2.4, 4.8),
            i % 3 === 0 ? '#d1fae5' : '#34d399',
            i % 2 === 0 ? 'spark' : 'ink',
            -35,
            2.2,
            0.92,
          );
        }
        this.spawnFloatingText(
          ev.x,
          ev.y - 16,
          'CHECKPOINT',
          '#34d399',
          1.05,
          1.05,
        );
        break;
      }

      case 'bullet_fire': {
        const col =
          ev.owner === 'player'
            ? '#22e6ff'
            : ev.owner === 'echo'
              ? '#c084fc'
              : '#ff3355';
        for (let i = 0; i < 6; i++) {
          const a = randAngle();
          const spd = randRange(40, 130);
          this.spawnParticle(
            ev.x,
            ev.y,
            Math.cos(a) * spd,
            Math.sin(a) * spd,
            randRange(0.12, 0.24),
            randRange(1.8, 3.4),
            i === 0 ? '#ffffff' : col,
            'spark',
            0,
            6.5,
            0.9,
          );
        }
        break;
      }
    }
  }

  update(dt: number): void {
    const safeDt = Math.min(0.05, Math.max(0, dt));
    if (safeDt <= 0) {
      return;
    }

    this.particles.forEachActive((p) => {
      p.life -= safeDt;
      if (p.life <= 0) {
        this.particles.release(p);
        return;
      }
      if (p.kind !== 'ring' && p.kind !== 'afterimage') {
        if (p.drag > 0) {
          const damp = Math.exp(-p.drag * safeDt);
          p.vx *= damp;
          p.vy *= damp;
        }
        p.vy += p.gravity * safeDt;
        p.x += p.vx * safeDt;
        p.y += p.vy * safeDt;
      }
    });

    this.texts.forEachActive((ft) => {
      ft.life -= safeDt;
      if (ft.life <= 0) {
        this.texts.release(ft);
        return;
      }
      ft.y += ft.vy * safeDt;
      ft.vy *= Math.exp(-2.8 * safeDt);
    });
  }

  render(ctx: CanvasRenderingContext2D, camX: number, camY: number): void {
    const activeParticles = this.particles.getActiveItems();
    const activeTexts = this.texts.getActiveItems();
    if (activeParticles.length === 0 && activeTexts.length === 0) {
      return;
    }

    ctx.save();
    ctx.translate(-camX, -camY);

    for (let i = 0; i < activeParticles.length; i++) {
      const p = activeParticles[i];
      if (!p) {
        continue;
      }
      const t = Math.max(0, Math.min(1, p.life / p.maxLife));
      const invT = 1 - t;
      const drawAlpha = p.alpha * (p.kind === 'ring' ? t * t : t);
      if (drawAlpha <= 0.01) {
        continue;
      }

      ctx.globalAlpha = drawAlpha;

      switch (p.kind) {
        case 'ring': {
          const radius = p.size + (p.endSize - p.size) * (1 - (1 - invT) * (1 - invT));
          if (radius > 0.5) {
            ctx.strokeStyle = p.color;
            ctx.lineWidth = Math.max(1, 3.2 * t);
            ctx.beginPath();
            ctx.arc(p.x, p.y, radius, 0, Math.PI * 2);
            ctx.stroke();
          }
          break;
        }

        case 'afterimage': {
          // Stylized translucent ronin dash silhouette
          ctx.fillStyle = p.color;
          ctx.beginPath();
          ctx.moveTo(p.x + p.w * 0.5, p.y);
          ctx.lineTo(p.x + p.w, p.y + p.h * 0.35);
          ctx.lineTo(p.x + p.w * 0.85, p.y + p.h);
          ctx.lineTo(p.x + p.w * 0.15, p.y + p.h);
          ctx.lineTo(p.x, p.y + p.h * 0.35);
          ctx.closePath();
          ctx.fill();
          ctx.strokeStyle = '#f8fafc';
          ctx.lineWidth = 1;
          ctx.stroke();
          break;
        }

        case 'trail': {
          const speed = Math.hypot(p.vx, p.vy);
          const len = Math.max(p.size * 2.4, Math.min(34, speed * 0.095));
          const ang = speed > 1 ? Math.atan2(p.vy, p.vx) : p.angle;
          ctx.strokeStyle = p.color;
          ctx.lineWidth = Math.max(1, p.size * (0.45 + 0.55 * t));
          ctx.lineCap = 'round';
          ctx.beginPath();
          ctx.moveTo(p.x, p.y);
          ctx.lineTo(p.x - Math.cos(ang) * len, p.y - Math.sin(ang) * len);
          ctx.stroke();
          break;
        }

        case 'ink': {
          // Cyber-ink brush droplet (slightly stretched along velocity)
          const r = Math.max(0.8, p.size * (0.35 + 0.65 * t));
          const speed = Math.hypot(p.vx, p.vy);
          ctx.fillStyle = p.color;
          if (speed > 40) {
            const ang = Math.atan2(p.vy, p.vx);
            ctx.save();
            ctx.translate(p.x, p.y);
            ctx.rotate(ang);
            ctx.beginPath();
            ctx.ellipse(0, 0, r * 1.45, r * 0.72, 0, 0, Math.PI * 2);
            ctx.fill();
            ctx.restore();
          } else {
            ctx.beginPath();
            ctx.arc(p.x, p.y, r, 0, Math.PI * 2);
            ctx.fill();
          }
          break;
        }

        case 'spark': {
          // Sharp diamond cyber-spark
          const s = Math.max(1, p.size * (0.4 + 0.6 * t));
          ctx.fillStyle = p.color;
          ctx.beginPath();
          ctx.moveTo(p.x, p.y - s);
          ctx.lineTo(p.x + s * 0.7, p.y);
          ctx.lineTo(p.x, p.y + s);
          ctx.lineTo(p.x - s * 0.7, p.y);
          ctx.closePath();
          ctx.fill();
          break;
        }
      }
    }

    // Floating combat callout popups
    if (activeTexts.length > 0) {
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      for (let i = 0; i < activeTexts.length; i++) {
        const ft = activeTexts[i];
        if (!ft) {
          continue;
        }
        const t = Math.max(0, Math.min(1, ft.life / ft.maxLife));
        const popIn = t > 0.85 ? 1 + (1 - (1 - t) / 0.15) * 0.28 : 1;
        const fade = t < 0.25 ? t / 0.25 : 1;
        const pxSize = Math.round(12 * ft.scale * popIn);

        ctx.globalAlpha = fade;
        ctx.font = `800 ${pxSize}px ui-monospace, SFMono-Regular, Menlo, Consolas, monospace`;
        // Ink shadow outline for razor-sharp readability
        ctx.lineWidth = 3.5;
        ctx.strokeStyle = 'rgba(8, 10, 15, 0.92)';
        ctx.strokeText(ft.text, ft.x, ft.y);
        ctx.fillStyle = ft.color;
        ctx.fillText(ft.text, ft.x, ft.y);
      }
    }

    ctx.restore();
  }
}
