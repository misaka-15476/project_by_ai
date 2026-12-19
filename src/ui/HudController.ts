import { challenges, type Challenge } from '../core/contracts';
import { recordKey } from '../storage/saveStore';
import type {
  DeterminismReport,
  GameMode,
  LevelData,
  RankGrade,
  SaveData,
  TelemetrySnapshot,
  WorldView,
} from '../core/contracts';

export interface HudCallbacks {
  onSelectStage: (levelId: string) => void;
  onStartGame: () => void;
  onResume: () => void;
  onRestart: () => void;
  onReturnTitle: () => void;
  onNextStage: () => void;
  onToggleMute: () => void;
  onToggleXray: () => void;
  onToggleEditor: () => void;
  onPauseToggle: () => void;
  onVerifyDeterminism: () => void;
}

const RANK_CLASS_MAP: Readonly<Record<RankGrade, string>> = {
  S: 'rank-s',
  A: 'rank-a',
  B: 'rank-b',
  C: 'rank-c',
};

function formatTime(sec: number): string {
  const safe = Number.isFinite(sec) ? Math.max(0, sec) : 0;
  const mins = Math.floor(safe / 60);
  const rem = safe - mins * 60;
  const whole = Math.floor(rem);
  const centis = Math.floor((rem - whole) * 100);
  return `${String(mins).padStart(2, '0')}:${String(whole).padStart(2, '0')}.${String(centis).padStart(2, '0')}`;
}

function formatHex32(value: number): string {
  return `0x${(value >>> 0).toString(16).padStart(8, '0').toUpperCase()}`;
}

function getEl<T extends HTMLElement>(id: string): T | null {
  return document.getElementById(id) as T | null;
}

function setTextIfChanged(el: HTMLElement | null, value: string): void {
  if (el && el.textContent !== value) {
    el.textContent = value;
  }
}

function isPointOutsideDialog(dialog: HTMLDialogElement, x: number, y: number): boolean {
  const r = dialog.getBoundingClientRect();
  return x < r.left || x > r.right || y < r.top || y > r.bottom;
}

/**
 * Safe DOM HUD & Overlay Controller.
 * Zero HTML string injection APIs: builds elements solely via createElement + textContent.
 */
export class HudController {
  private readonly callbacks: HudCallbacks;
  private readonly cleanups: Array<() => void> = [];

  private readonly hudEl = getEl<HTMLElement>('hud');
  private readonly styleEl = getEl<HTMLElement>('style');
  private readonly hudStageEl = getEl<HTMLElement>('hud-stage');
  private readonly hudTimerEl = getEl<HTMLElement>('hud-timer');
  private readonly hudRankEl = getEl<HTMLElement>('hud-rank');
  private readonly echoGaugeFillEl = getEl<HTMLElement>('echo-gauge-fill');
  private readonly hpPipsEl = getEl<HTMLElement>('hp-pips');
  private readonly dashIndicatorEl = getEl<HTMLElement>('dash-indicator');
  private readonly parryCountEl = getEl<HTMLElement>('parry-count');
  private readonly deathCountEl = getEl<HTMLElement>('death-count');

  private readonly btnMute = getEl<HTMLButtonElement>('btn-mute');
  private readonly btnXray = getEl<HTMLButtonElement>('btn-xray');
  private readonly btnEditor = getEl<HTMLButtonElement>('btn-editor');
  private readonly btnRestart = getEl<HTMLButtonElement>('btn-restart');
  private readonly btnPause = getEl<HTMLButtonElement>('btn-pause');

  private readonly bossHudEl = getEl<HTMLElement>('boss-hud');
  private readonly bossPhaseEl = getEl<HTMLElement>('boss-phase');
  private readonly bossStatusEl = getEl<HTMLElement>('boss-status');
  private readonly bossHpFillEl = getEl<HTMLElement>('boss-hp-fill');

  private readonly titleScreenEl = getEl<HTMLElement>('title-screen');
  private readonly stageGridEl = getEl<HTMLElement>('stage-grid');
  private readonly btnStart = getEl<HTMLButtonElement>('btn-start');
  private readonly btnOpenPitch = getEl<HTMLButtonElement>('btn-open-pitch');

  private readonly pauseScreenEl = getEl<HTMLElement>('pause-screen');
  private readonly btnResume = getEl<HTMLButtonElement>('btn-resume');
  private readonly btnPauseRestart = getEl<HTMLButtonElement>('btn-pause-restart');
  private readonly btnPauseStages = getEl<HTMLButtonElement>('btn-pause-stages');
  private readonly btnPauseXray = getEl<HTMLButtonElement>('btn-pause-xray');
  private readonly btnPauseEditor = getEl<HTMLButtonElement>('btn-pause-editor');

  private readonly victoryScreenEl = getEl<HTMLElement>('victory-screen');
  private readonly victoryStageEl = getEl<HTMLElement>('victory-stage');
  private readonly victoryRankEl = getEl<HTMLElement>('victory-rank');
  private readonly victoryBestEl = getEl<HTMLElement>('victory-best');
  private readonly victoryTimeEl = getEl<HTMLElement>('victory-time');
  private readonly victoryParEl = getEl<HTMLElement>('victory-par');
  private readonly victoryParriesEl = getEl<HTMLElement>('victory-parries');
  private readonly victoryDeathsEl = getEl<HTMLElement>('victory-deaths');
  private readonly btnNextStage = getEl<HTMLButtonElement>('btn-next-stage');
  private readonly btnRetryStage = getEl<HTMLButtonElement>('btn-retry-stage');
  private readonly btnVictoryTitle = getEl<HTMLButtonElement>('btn-victory-title');

  private readonly xrayPanelEl = getEl<HTMLElement>('xray-panel');
  private readonly telTickEl = getEl<HTMLElement>('tel-tick');
  private readonly telFpsEl = getEl<HTMLElement>('tel-fps');
  private readonly telP50El = getEl<HTMLElement>('tel-p50');
  private readonly telP99El = getEl<HTMLElement>('tel-p99');
  private readonly telStepsEl = getEl<HTMLElement>('tel-steps');
  private readonly telPoolBulletsEl = getEl<HTMLElement>('tel-pool-bullets');
  private readonly telPoolParticlesEl = getEl<HTMLElement>('tel-pool-particles');
  private readonly telEntitiesEl = getEl<HTMLElement>('tel-entities');
  private readonly telHashEl = getEl<HTMLElement>('tel-hash');
  private readonly btnVerifyDet = getEl<HTMLButtonElement>('btn-verify-det');
  private readonly detReportEl = getEl<HTMLElement>('det-report');

  private readonly toastEl = getEl<HTMLElement>('toast');
  private readonly pitchDialogEl = getEl<HTMLDialogElement>('pitch-dialog');

  private selectedStageId = '';
  private stageCardMap = new Map<string, HTMLButtonElement>();
  private hpPipEls: HTMLDivElement[] = [];
  private toastTimer: number | null = null;

  // Cached values to minimize DOM churn.
  private lastRank: RankGrade | '' = '';
  private lastHp = -1;
  private lastMaxHp = -1;
  private lastDashReady: boolean | null = null;
  private lastEchoWidth = '';
  private lastBossVisible: boolean | null = null;
  private lastBossPhase: 1 | 2 | 0 = 0;
  private lastBossStatus = '';
  private lastBossHpWidth = '';
  private lastMuted: boolean | null = null;

  constructor(callbacks: HudCallbacks) {
    this.callbacks = callbacks;
    this.bindEvents();
  }

  renderStageCards(levels: readonly LevelData[], save: SaveData, challenge: Challenge = 'standard'): void {
    const grid = this.stageGridEl;
    if (!grid) return;

    while (grid.firstChild) {
      grid.removeChild(grid.firstChild);
    }
    this.stageCardMap.clear();

    if (!this.selectedStageId && levels.length > 0 && levels[0]) {
      this.selectedStageId = levels[0].id;
    }

    for (let i = 0; i < levels.length; i++) {
      const level = levels[i];
      if (!level) continue;

      const card = document.createElement('button');
      card.type = 'button';
      card.className = 'stage-card';
      card.setAttribute('role', 'listitem');
      card.dataset.levelId = level.id;
      if (level.id === this.selectedStageId) {
        card.classList.add('selected');
      }

      const top = document.createElement('div');
      top.className = 'stage-card-top';

      const idx = document.createElement('span');
      idx.className = 'stage-card-index';
      idx.textContent = `STAGE ${String(i + 1).padStart(2, '0')}`;
      top.appendChild(idx);

      const key = recordKey(level.id, challenge);
      const rec = Object.hasOwn(save.stages, key)
        ? save.stages[key]
        : undefined;
      if (rec) {
        const badge = document.createElement('span');
        badge.className = `rank-badge ${RANK_CLASS_MAP[rec.bestRank]}`;
        badge.textContent = rec.bestRank;
        top.appendChild(badge);
      }

      const title = document.createElement('div');
      title.className = 'stage-card-title';
      title.textContent = level.name;

      const meta = document.createElement('div');
      meta.className = 'stage-card-meta';
      meta.textContent = rec
        ? `最佳 ${formatTime(rec.bestTimeSec)}${rec.deathless ? ' · 无伤' : ''}`
        : `目标 ${formatTime(level.parTimeSec)}`;

      card.appendChild(top);
      card.appendChild(title);
      card.appendChild(meta);

      const onClick = (): void => {
        this.selectedStageId = level.id;
        for (const [id, btn] of this.stageCardMap) {
          btn.classList.toggle('selected', id === level.id);
        }
        this.callbacks.onSelectStage(level.id);
      };
      card.addEventListener('click', onClick);
      this.stageCardMap.set(level.id, card);
      grid.appendChild(card);
    }
  }

  updateHud(view: WorldView, muted: boolean): void {
    setTextIfChanged(this.styleEl, `STYLE ${view.dynamicStyleRank} ×${view.styleCombo} · ${view.stylePoints}`);
    setTextIfChanged(this.hudStageEl, view.level.id.replace(/^stage-0?/i, '').toUpperCase() || view.level.id);
    setTextIfChanged(this.hudTimerEl, formatTime(view.elapsedSec));

    if (this.hudRankEl && this.lastRank !== view.rank) {
      this.lastRank = view.rank;
      this.hudRankEl.textContent = view.rank;
      this.hudRankEl.className = `rank-badge ${RANK_CLASS_MAP[view.rank]}`;
    }

    // Echo gauge fill.
    const player = view.player;
    let echoRatio = 1;
    if (player.echoState === 'recording' && player.echoMaxTicks > 0) {
      echoRatio = Math.max(0, Math.min(1, player.echoRecordTicks / player.echoMaxTicks));
    } else if (player.echoState === 'active') {
      echoRatio = Math.max(0, Math.min(1, 1 - view.echo.progress));
    }
    const echoWidth = `${(echoRatio * 100).toFixed(1)}%`;
    if (this.echoGaugeFillEl && this.lastEchoWidth !== echoWidth) {
      this.lastEchoWidth = echoWidth;
      this.echoGaugeFillEl.style.width = echoWidth;
    }

    // HP pips.
    if (this.hpPipsEl && (this.lastHp !== player.hp || this.lastMaxHp !== player.maxHp)) {
      this.lastHp = player.hp;
      this.lastMaxHp = player.maxHp;
      if (this.hpPipEls.length !== player.maxHp) {
        while (this.hpPipsEl.firstChild) {
          this.hpPipsEl.removeChild(this.hpPipsEl.firstChild);
        }
        this.hpPipEls = [];
        for (let i = 0; i < player.maxHp; i++) {
          const pip = document.createElement('div');
          pip.className = 'hp-pip';
          this.hpPipsEl.appendChild(pip);
          this.hpPipEls.push(pip);
        }
      }
      for (let i = 0; i < this.hpPipEls.length; i++) {
        const pip = this.hpPipEls[i];
        if (pip) {
          pip.classList.toggle('empty', i >= player.hp);
        }
      }
    }

    // Dash indicator.
    if (this.dashIndicatorEl && this.lastDashReady !== player.dashReady) {
      this.lastDashReady = player.dashReady;
      this.dashIndicatorEl.textContent = player.dashReady ? 'READY' : 'WAIT';
      this.dashIndicatorEl.classList.toggle('ready', player.dashReady);
    }

    setTextIfChanged(this.parryCountEl, String(view.parryCount));
    setTextIfChanged(this.deathCountEl, String(view.deathCount));

    if (this.btnMute && this.lastMuted !== muted) {
      this.lastMuted = muted;
      this.btnMute.classList.toggle('active', !muted);
      while (this.btnMute.firstChild) {
        this.btnMute.removeChild(this.btnMute.firstChild);
      }
      const keySpan = document.createElement('span');
      keySpan.textContent = 'M';
      this.btnMute.appendChild(keySpan);
      this.btnMute.appendChild(document.createTextNode(muted ? ' 静音' : ' 音效'));
    }

    // Boss bar.
    const boss = view.boss;
    const bossVisible = boss !== null && boss.active && boss.alive && view.mode !== 'title';
    if (this.bossHudEl && this.lastBossVisible !== bossVisible) {
      this.lastBossVisible = bossVisible;
      this.bossHudEl.classList.toggle('hidden', !bossVisible);
    }

    if (bossVisible && boss) {
      if (this.bossPhaseEl && this.lastBossPhase !== boss.phase) {
        this.lastBossPhase = boss.phase;
        this.bossPhaseEl.textContent = boss.phase === 2 ? 'PHASE II' : 'PHASE I';
        this.bossPhaseEl.classList.toggle('phase-2', boss.phase === 2);
      }

      const statusLabel =
        boss.staggerTimer > 0
          ? 'STAGGER'
          : boss.shieldActive
            ? 'SHIELD'
            : boss.state.toUpperCase();
      if (this.bossStatusEl && this.lastBossStatus !== statusLabel) {
        this.lastBossStatus = statusLabel;
        this.bossStatusEl.textContent = statusLabel;
        this.bossStatusEl.classList.toggle('staggered', boss.staggerTimer > 0);
      }

      const ratio = boss.maxHp > 0 ? Math.max(0, Math.min(1, boss.hp / boss.maxHp)) : 0;
      const bossWidth = `${(ratio * 100).toFixed(1)}%`;
      if (this.bossHpFillEl && this.lastBossHpWidth !== bossWidth) {
        this.lastBossHpWidth = bossWidth;
        this.bossHpFillEl.style.width = bossWidth;
      }
    }
  }

  updateScreens(mode: GameMode, xrayOpen: boolean, editorOpen: boolean): void {
    this.titleScreenEl?.classList.toggle('hidden', mode !== 'title');
    this.pauseScreenEl?.classList.toggle('hidden', mode !== 'paused');
    this.victoryScreenEl?.classList.toggle('hidden', mode !== 'victory');
    this.hudEl?.classList.toggle('hidden', mode === 'title');
    this.xrayPanelEl?.classList.toggle('hidden', !xrayOpen);
    this.btnXray?.classList.toggle('active', xrayOpen);
    this.btnEditor?.classList.toggle('active', editorOpen);
    if (mode === 'title') {
      this.lastBossVisible = false;
      this.bossHudEl?.classList.add('hidden');
    }
  }

  showVictory(view: WorldView, isNewBest: boolean, hasNext: boolean): void {
    setTextIfChanged(this.victoryStageEl, `${challenges[view.challenge]} · ${view.level.name} — ${view.level.subtitle}`);
    if (this.victoryRankEl) {
      this.victoryRankEl.textContent = view.rank;
      this.victoryRankEl.className = `rank-badge rank-lg ${RANK_CLASS_MAP[view.rank]}`;
    }
    this.victoryBestEl?.classList.toggle('hidden', !isNewBest);
    setTextIfChanged(this.victoryTimeEl, formatTime(view.elapsedSec));
    setTextIfChanged(this.victoryParEl, formatTime(view.level.parTimeSec));
    setTextIfChanged(this.victoryParriesEl, String(view.parryCount));
    setTextIfChanged(this.victoryDeathsEl, String(view.deathCount));
    if (this.btnNextStage) {
      this.btnNextStage.classList.toggle('hidden', !hasNext);
      this.btnNextStage.disabled = !hasNext;
    }
  }

  updateTelemetry(tel: TelemetrySnapshot): void {
    setTextIfChanged(this.telTickEl, `T: ${tel.tick}`);
    setTextIfChanged(this.telFpsEl, String(Math.round(tel.fps)));
    setTextIfChanged(this.telP50El, `${tel.frameP50Ms.toFixed(2)}ms`);
    setTextIfChanged(this.telP99El, `${tel.frameP99Ms.toFixed(2)}ms`);
    setTextIfChanged(this.telStepsEl, String(tel.fixedStepsLastFrame));
    setTextIfChanged(this.telPoolBulletsEl, `${tel.bulletPoolActive}/${tel.bulletPoolPeak} (cap ${tel.bulletPoolCap})`);
    setTextIfChanged(this.telPoolParticlesEl, `${tel.particlePoolActive}/${tel.particlePoolPeak} (cap ${tel.particlePoolCap})`);
    setTextIfChanged(this.telEntitiesEl, String(tel.entityCount));
    setTextIfChanged(this.telHashEl, formatHex32(tel.stateHash));
  }

  showDeterminismReport(report: DeterminismReport): void {
    const el = this.detReportEl;
    if (!el) return;

    el.classList.remove('pass', 'fail');
    el.classList.add(report.passed ? 'pass' : 'fail');

    const sourceLabel = report.source === 'recorded' ? '真实录制' : '演示回放';
    const cadenceLabel = report.cadenceConsistent ? '一致' : '不一致';
    const recordingLabel =
      report.matchesRecording === null
        ? 'N/A'
        : report.matchesRecording
          ? '一致'
          : '不匹配';
    const statusHeader = `[${report.passed ? 'PASS' : 'FAIL'}] ${report.levelId}${report.truncated ? ' [已截断]' : ''}`;

    const lines: string[] = [
      statusHeader,
      `Source: ${sourceLabel}`,
      `Ticks Verified: ${report.ticksVerified}`,
      `Cadence (30/60/144Hz): ${cadenceLabel}`,
      `Recording Match: ${recordingLabel}`,
      `First Divergence: ${report.firstDivergenceTick === null ? 'NONE' : report.firstDivergenceTick}`,
      `30Hz : ${report.hashes.hz30}`,
      `60Hz : ${report.hashes.hz60}`,
      `144Hz: ${report.hashes.hz144}`,
      `Step P99: ${report.stepP99Ms.toFixed(3)}ms`,
    ];
    if (report.truncated) {
      lines.push('Truncated: YES');
    }
    if (report.error) {
      lines.push(`Error: ${report.error}`);
    }
    el.textContent = lines.join('\n');
  }

  showToast(msg: string, variant: 'info' | 'success' | 'error' = 'info'): void {
    const el = this.toastEl;
    if (!el) return;

    el.textContent = msg;
    el.classList.remove('hidden', 'accent-cyan', 'accent-jade', 'accent-vermilion');
    if (variant === 'success') {
      el.classList.add('accent-jade');
      el.style.borderColor = 'rgba(52, 245, 168, 0.55)';
    } else if (variant === 'error') {
      el.classList.add('accent-vermilion');
      el.style.borderColor = 'rgba(255, 51, 85, 0.6)';
    } else {
      el.classList.add('accent-cyan');
      el.style.borderColor = 'rgba(103, 243, 255, 0.45)';
    }

    if (this.toastTimer !== null) {
      window.clearTimeout(this.toastTimer);
    }
    this.toastTimer = window.setTimeout(() => {
      el.classList.add('hidden');
      this.toastTimer = null;
    }, 2600);
  }

  openPitchDialog(): void {
    const dialog = this.pitchDialogEl;
    if (!dialog || dialog.open) return;
    if (typeof dialog.showModal === 'function') {
      dialog.showModal();
    } else {
      dialog.setAttribute('open', '');
    }
  }

  isAnyDialogOpen(): boolean {
    if (this.pitchDialogEl?.open) return true;
    const jsonDialog = getEl<HTMLDialogElement>('json-dialog');
    return Boolean(jsonDialog?.open);
  }

  dispose(): void {
    if (this.toastTimer !== null) {
      window.clearTimeout(this.toastTimer);
      this.toastTimer = null;
    }
    for (const cleanup of this.cleanups) {
      cleanup();
    }
    this.cleanups.length = 0;
    this.stageCardMap.clear();
    this.hpPipEls = [];
  }

  private bindEvents(): void {
    this.on(this.btnStart, 'click', () => this.callbacks.onStartGame());
    this.on(this.btnOpenPitch, 'click', () => this.openPitchDialog());
    this.on(this.btnMute, 'click', () => this.callbacks.onToggleMute());
    this.on(this.btnXray, 'click', () => this.callbacks.onToggleXray());
    this.on(this.btnEditor, 'click', () => this.callbacks.onToggleEditor());
    this.on(this.btnRestart, 'click', () => this.callbacks.onRestart());
    this.on(this.btnPause, 'click', () => this.callbacks.onPauseToggle());

    this.on(this.btnResume, 'click', () => this.callbacks.onResume());
    this.on(this.btnPauseRestart, 'click', () => this.callbacks.onRestart());
    this.on(this.btnPauseStages, 'click', () => this.callbacks.onReturnTitle());
    this.on(this.btnPauseXray, 'click', () => this.callbacks.onToggleXray());
    this.on(this.btnPauseEditor, 'click', () => this.callbacks.onToggleEditor());

    this.on(this.btnNextStage, 'click', () => this.callbacks.onNextStage());
    this.on(this.btnRetryStage, 'click', () => this.callbacks.onRestart());
    this.on(this.btnVictoryTitle, 'click', () => this.callbacks.onReturnTitle());
    this.on(this.btnVerifyDet, 'click', () => this.callbacks.onVerifyDeterminism());

    if (this.pitchDialogEl) {
      this.bindNativeDialog(this.pitchDialogEl);
    }
  }

  private bindNativeDialog(dialog: HTMLDialogElement): void {
    this.on(dialog, 'close', () => {
      dialog.returnValue = '';
    });

    // Pointer-based light-dismiss fallback only when closedby is unsupported.
    if (
      typeof HTMLDialogElement !== 'undefined' &&
      !('closedBy' in HTMLDialogElement.prototype)
    ) {
      let pressedOutside = false;
      this.on(dialog, 'pointerdown', (ev: Event) => {
        const pe = ev as PointerEvent;
        pressedOutside = isPointOutsideDialog(dialog, pe.clientX, pe.clientY);
      });
      this.on(dialog, 'pointerup', (ev: Event) => {
        const pe = ev as PointerEvent;
        if (pressedOutside && isPointOutsideDialog(dialog, pe.clientX, pe.clientY)) {
          dialog.close();
        }
        pressedOutside = false;
      });
    }
  }

  private on(
    el: EventTarget | null,
    type: string,
    listener: EventListener,
  ): void {
    if (!el) return;
    el.addEventListener(type, listener);
    this.cleanups.push(() => el.removeEventListener(type, listener));
  }
}
