import { AudioEngine } from './audio/AudioEngine';
import { BUILTIN_LEVELS } from './content/levels';
import {
  DEFAULT_SEED,
  TileType,
  cloneLevelData,
  type DeterminismReport,
  type EditorTool,
  type GameEvent,
  type GameMode,
  type InputFrame,
  type LevelData,
  type SaveData,
  type TelemetrySnapshot,
  type WorldView,
} from './core/contracts';
import { GameEngine } from './game/engine';
import { GameRenderer } from './render/renderer';
import {
  loadSaveData,
  recordKey, recordStageCompletion,
  saveSaveData,
} from './storage/saveStore';
import { EditorController } from './ui/EditorController';
import { HudController } from './ui/HudController';

export interface ChronoEchoDebugApi {
  readonly getView: () => WorldView;
  readonly getTelemetry: () => TelemetrySnapshot;
  readonly verifyDeterminism: () => DeterminismReport;
  readonly getMode: () => GameMode;
  readonly setStage: (id: string) => boolean;
}

declare global {
  interface Window {
    __CHRONO_ECHO_DEBUG__?: ChronoEchoDebugApi;
  }
}

const MAX_CUSTOM_LEVELS = 5;
const TELEMETRY_INTERVAL_FRAMES = 6;
const SCROLL_GUARD_CODES: ReadonlySet<string> = new Set([
  'Space',
  'ArrowUp',
  'ArrowDown',
  'ArrowLeft',
  'ArrowRight',
]);

function isTextInputTarget(target: EventTarget | null): boolean {
  const check = (el: EventTarget | null): boolean => {
    if (!(el instanceof HTMLElement)) return false;
    if (
      el instanceof HTMLInputElement ||
      el instanceof HTMLTextAreaElement ||
      el instanceof HTMLSelectElement
    ) {
      return true;
    }
    return el.isContentEditable;
  };
  return check(target) || check(document.activeElement);
}

function bootstrap(): void {
  const canvasEl = document.getElementById('game-canvas');
  if (!(canvasEl instanceof HTMLCanvasElement)) {
    throw new Error('Missing #game-canvas element.');
  }
  const canvas: HTMLCanvasElement = canvasEl;
  const appEl = document.getElementById('app');

  const initialLevel = BUILTIN_LEVELS[0];
  if (!initialLevel) {
    throw new Error('BUILTIN_LEVELS is empty.');
  }

  let saveData: SaveData = loadSaveData();
  const engine = new GameEngine(initialLevel, DEFAULT_SEED, 'title');
  const renderer = new GameRenderer(canvas);
  const audio = new AudioEngine();
  audio.setMuted(saveData.muted);
  audio.setVolume(saveData.volume);

  // UI & editor session state
  const picker = document.querySelector<HTMLSelectElement>('#challenge')!;
  picker.value = 'standard';
  picker.addEventListener('change', () => {
    const value = picker.value;
    engine.getWorld().challenge = value === 'glass_cannon' || value === 'turbo' ? value : 'standard';
    hud.renderStageCards(getAllStages(), saveData, engine.getWorld().challenge);
  });

  let selectedStageId = initialLevel.id;
  let levelOrigin: 'builtin' | 'custom' | 'editor' = 'builtin';
  let editorModified = false;
  let xrayOpen = false;
  let editorOpen = false;
  let editorPlaytesting = false;
  let editorSnapshot: LevelData | null = null;
  let modeBeforeEditor: 'title' | 'playing' = 'title';
  let activeTool: EditorTool = 'solid';
  let hoverTile: { tx: number; ty: number } | null = null;

  // Pointer painting state (editor mode)
  let paintButton: 'left' | 'right' | null = null;
  let lastPaintedTileKey = '';

  // Keyboard & mouse gameplay input state
  const heldCodes = new Set<string>();
  let pendingJump = false;
  let pendingDash = false;
  let pendingSlash = false;
  let pendingEcho = false;
  let pendingMouseSlashAim: { x: number; y: number } | null = null;

  // Main loop timing state
  let lastFrameTime = 0;
  let frameCounter = 0;

  const getAllStages = (): LevelData[] => [
    ...BUILTIN_LEVELS,
    ...saveData.customLevels,
  ];

  const isBuiltinStageId = (id: string): boolean =>
    BUILTIN_LEVELS.some((b) => b.id === id);

  const ensureNonBuiltinCustomId = (rawId: string): string => {
    if (!isBuiltinStageId(rawId)) {
      return rawId;
    }
    const base = `custom-${rawId}`.slice(0, 32);
    if (!isBuiltinStageId(base)) {
      return base;
    }
    return `custom-lvl-${Date.now().toString(36)}`.slice(0, 32);
  };

  const findStageWithOrigin = (
    id: string,
  ): { level: LevelData; origin: 'builtin' | 'custom' } | undefined => {
    for (let i = 0; i < BUILTIN_LEVELS.length; i++) {
      const stage = BUILTIN_LEVELS[i];
      if (stage && stage.id === id) {
        return { level: cloneLevelData(stage), origin: 'builtin' };
      }
    }
    for (let i = 0; i < saveData.customLevels.length; i++) {
      const stage = saveData.customLevels[i];
      if (stage && stage.id === id) {
        return { level: cloneLevelData(stage), origin: 'custom' };
      }
    }
    return undefined;
  };

  const flushInput = (): void => {
    heldCodes.clear();
    pendingJump = false;
    pendingDash = false;
    pendingSlash = false;
    pendingEcho = false;
    pendingMouseSlashAim = null;
  };

  const stopEditorPaint = (): void => {
    paintButton = null;
    lastPaintedTileKey = '';
  };

  const resetPresentation = (): void => {
    renderer.getVfx().reset();
    renderer.resetCamera(engine.getWorldView());
  };

  const isDialogOpen = (): boolean =>
    hud.isAnyDialogOpen() || editor.isDialogOpen();

  const isEditorPaintingActive = (): boolean =>
    engine.getWorld().mode === 'editor' && !editorPlaytesting;

  const startStageById = (id: string): boolean => {
    const found = findStageWithOrigin(id);
    if (!found) return false;
    const { level, origin } = found;

    selectedStageId = level.id;
    levelOrigin = origin;
    editorModified = false;
    audio.unlock();
    flushInput();
    stopEditorPaint();
    hoverTile = null;

    if (editorOpen) {
      editorOpen = false;
      editorPlaytesting = false;
      editorSnapshot = null;
      editor.setPlaytesting(false);
      editor.setVisible(false);
    }

    lastFrameTime = 0;
    engine.loadLevel(level, 'playing');
    resetPresentation();
    return true;
  };

  const enterEditor = (): void => {
    flushInput();
    stopEditorPaint();
    hoverTile = null;
    modeBeforeEditor = engine.getWorld().mode === 'title' ? 'title' : 'playing';
    editorOpen = true;
    editorPlaytesting = false;
    editorSnapshot = null;
    editor.setPlaytesting(false);
    editor.setVisible(true);
    engine.setMode('editor');
    resetPresentation();
  };

  const exitEditor = (): void => {
    flushInput();
    stopEditorPaint();
    hoverTile = null;
    editorOpen = false;
    editorPlaytesting = false;
    editorSnapshot = null;
    editor.setPlaytesting(false);
    editor.setVisible(false);
    lastFrameTime = 0;
    if (levelOrigin !== 'builtin') {
      engine.setMode('title');
      hud.renderStageCards(getAllStages(), saveData, engine.getWorld().challenge);
    } else {
      engine.setMode(modeBeforeEditor);
    }
    resetPresentation();
  };

  const toggleEditor = (): void => {
    if (editorOpen) {
      exitEditor();
    } else {
      enterEditor();
    }
  };

  const toggleXRay = (): void => {
    xrayOpen = !xrayOpen;
    if (xrayOpen) {
      hud.updateTelemetry(engine.getTelemetry(renderer.getVfx().getPoolStats()));
    }
  };

  const toggleMute = (): void => {
    audio.unlock();
    const muted = audio.toggleMute();
    saveData = { ...saveData, muted };
    const saved = saveSaveData(saveData);
    if (!saved) {
      hud.showToast('当前进度/关卡已应用，但浏览器存储不可用', 'error');
    } else {
      hud.showToast(muted ? '音效已静音' : '音效已开启', 'info');
    }
  };

  const resumeGame = (): void => {
    audio.unlock();
    flushInput();
    lastFrameTime = 0;
    engine.setMode('playing');
  };

  const pauseGame = (): void => {
    flushInput();
    stopEditorPaint();
    engine.setMode('paused');
  };

  const togglePause = (): void => {
    const mode = engine.getWorld().mode;
    if (mode === 'playing') {
      pauseGame();
    } else if (mode === 'paused') {
      resumeGame();
    }
  };

  const restartStage = (): void => {
    audio.unlock();
    flushInput();
    stopEditorPaint();
    lastFrameTime = 0;
    engine.restart();
    resetPresentation();
  };

  const returnToTitle = (): void => {
    flushInput();
    stopEditorPaint();
    hoverTile = null;
    if (editorOpen) {
      editorOpen = false;
      editorPlaytesting = false;
      editorSnapshot = null;
      editor.setPlaytesting(false);
      editor.setVisible(false);
    }
    lastFrameTime = 0;
    engine.setMode('title');
    hud.renderStageCards(getAllStages(), saveData, engine.getWorld().challenge);
    resetPresentation();
  };

  const startNextStage = (): void => {
    const stages = getAllStages();
    const currentId = engine.getWorld().level.id;
    const idx = stages.findIndex((s) => s.id === currentId);
    const nextStage = idx >= 0 ? stages[idx + 1] : undefined;
    if (nextStage) {
      startStageById(nextStage.id);
    } else {
      returnToTitle();
    }
  };

  const toggleEditorPlaytest = (): void => {
    audio.unlock();
    flushInput();
    stopEditorPaint();
    hoverTile = null;
    lastFrameTime = 0;

    if (!editorPlaytesting) {
      editorSnapshot = cloneLevelData(engine.getCurrentLevel());
      editorPlaytesting = true;
      editor.setPlaytesting(true);
      engine.setMode('playing');
      resetPresentation();
      hud.showToast('开始试玩当前编辑关卡', 'info');
      return;
    }

    editorPlaytesting = false;
    editor.setPlaytesting(false);
    engine.setMode('editor');
    if (editorSnapshot !== null) {
      const currentJson = JSON.stringify(engine.getCurrentLevel());
      const snapshotJson = JSON.stringify(editorSnapshot);
      if (currentJson !== snapshotJson) {
        engine.applyEditorCommand({
          type: 'load_level',
          level: cloneLevelData(editorSnapshot),
        });
      }
      editorSnapshot = null;
    }
    resetPresentation();
    hud.showToast('已返回编辑模式', 'info');
  };

  const hud = new HudController({
    onStartGame: () => {
      if (!startStageById(selectedStageId)) {
        startStageById(initialLevel.id);
      }
    },
    onSelectStage: (levelId: string) => {
      startStageById(levelId);
    },
    onResume: () => {
      resumeGame();
    },
    onRestart: () => {
      restartStage();
    },
    onReturnTitle: () => {
      returnToTitle();
    },
    onNextStage: () => {
      startNextStage();
    },
    onToggleMute: () => {
      toggleMute();
    },
    onToggleXray: () => {
      toggleXRay();
    },
    onToggleEditor: () => {
      toggleEditor();
    },
    onPauseToggle: () => {
      togglePause();
    },
    onVerifyDeterminism: () => {
      const report = engine.verifyDeterminism();
      hud.showDeterminismReport(report);
      hud.showToast(
        report.passed
          ? '30/60/144Hz 确定性校验通过'
          : '确定性校验发现偏差',
        report.passed ? 'success' : 'error',
      );
    },
  });

  const editor = new EditorController({
    onToolChange: (tool: EditorTool) => {
      activeTool = tool;
    },
    onTogglePlaytest: () => {
      toggleEditorPlaytest();
    },
    onResetLevel: () => {
      flushInput();
      stopEditorPaint();
      editorPlaytesting = false;
      editorSnapshot = null;
      editor.setPlaytesting(false);
      engine.setMode('editor');
      const applied = engine.applyEditorCommand({ type: 'reset_level' });
      if (applied && (editorModified || levelOrigin === 'editor')) {
        levelOrigin = 'editor';
      }
      resetPresentation();
      hud.showToast('关卡已重置为初始布局', 'info');
    },
    onImportLevel: (level: LevelData) => {
      const cloned = cloneLevelData(level);
      cloned.id = ensureNonBuiltinCustomId(cloned.id);
      flushInput();
      stopEditorPaint();
      editorPlaytesting = false;
      editorSnapshot = null;
      editor.setPlaytesting(false);
      engine.setMode('editor');
      const loaded = engine.applyEditorCommand({ type: 'load_level', level: cloned });
      if (!loaded) {
        hud.showToast('关卡导入校验未通过', 'error');
        return;
      }

      levelOrigin = 'custom';
      editorModified = false;

      const filtered = saveData.customLevels.filter((l) => l.id !== cloned.id);
      const nextCustom = [cloned, ...filtered].slice(0, MAX_CUSTOM_LEVELS);
      saveData = { ...saveData, customLevels: nextCustom };
      const saved = saveSaveData(saveData);
      hud.renderStageCards(getAllStages(), saveData, engine.getWorld().challenge);

      selectedStageId = cloned.id;
      resetPresentation();
      if (!saved) {
        hud.showToast('当前进度/关卡已应用，但浏览器存储不可用', 'error');
      } else {
        hud.showToast(`已导入关卡「${cloned.name}」`, 'success');
      }
    },
    onExitEditor: () => {
      exitEditor();
    },
    getCurrentLevelJson: () =>
      JSON.stringify(engine.getCurrentLevel(), null, 2),
  });

  activeTool = editor.getActiveTool();

  // -------------------------------------------------------------------------
  // HiDPI ResizeObserver
  // -------------------------------------------------------------------------
  const resizeTarget = appEl ?? canvas.parentElement ?? document.documentElement;
  const syncCanvasSize = (): void => {
    const rect = resizeTarget.getBoundingClientRect();
    const w = Math.max(1, Math.round(rect.width || window.innerWidth));
    const h = Math.max(1, Math.round(rect.height || window.innerHeight));
    renderer.resize(w, h);
  };
  syncCanvasSize();

  if (typeof ResizeObserver !== 'undefined') {
    const resizeObserver = new ResizeObserver(() => {
      syncCanvasSize();
    });
    resizeObserver.observe(resizeTarget);
  }
  window.addEventListener('resize', syncCanvasSize);

  // -------------------------------------------------------------------------
  // Editor Tile / Entity Painting
  // -------------------------------------------------------------------------
  const applyEditorAt = (
    tx: number,
    ty: number,
    button: 'left' | 'right',
    isDrag: boolean,
  ): void => {
    const lvl = engine.getWorld().level;
    if (tx < 0 || tx >= lvl.width || ty < 0 || ty >= lvl.height) {
      return;
    }

    const tileKey = `${tx},${ty},${button}`;
    if (isDrag && tileKey === lastPaintedTileKey) {
      return;
    }
    lastPaintedTileKey = tileKey;

    const markEdited = (applied: boolean): void => {
      if (applied) {
        levelOrigin = 'editor';
        editorModified = true;
      }
    };

    if (button === 'right') {
      markEdited(engine.applyEditorCommand({ type: 'erase_at', tx, ty }));
      markEdited(
        engine.applyEditorCommand({
          type: 'set_tile',
          tx,
          ty,
          tile: TileType.EMPTY,
        }),
      );
      return;
    }

    switch (activeTool) {
      case 'solid':
        markEdited(
          engine.applyEditorCommand({
            type: 'set_tile',
            tx,
            ty,
            tile: TileType.SOLID,
          }),
        );
        break;
      case 'oneway':
        markEdited(
          engine.applyEditorCommand({
            type: 'set_tile',
            tx,
            ty,
            tile: TileType.ONEWAY,
          }),
        );
        break;
      case 'spike':
        markEdited(
          engine.applyEditorCommand({
            type: 'set_tile',
            tx,
            ty,
            tile: TileType.SPIKE,
          }),
        );
        break;
      case 'erase':
        markEdited(engine.applyEditorCommand({ type: 'erase_at', tx, ty }));
        markEdited(
          engine.applyEditorCommand({
            type: 'set_tile',
            tx,
            ty,
            tile: TileType.EMPTY,
          }),
        );
        break;
      case 'plate':
      case 'gate':
      case 'crystal':
      case 'turret':
      case 'shield':
      case 'stalker':
      case 'spawn':
      case 'goal':
        if (!isDrag) {
          const applied = engine.applyEditorCommand({
            type: 'place_entity',
            tool: activeTool,
            tx,
            ty,
          });
          markEdited(applied);
          if (!applied && activeTool === 'gate' && engine.getCurrentLevel().plates.length === 0) {
            hud.showToast('请先放置压板再放置闸门', 'info');
          }
        }
        break;
    }
  };

  // -------------------------------------------------------------------------
  // Keyboard & Pointer Input Handling
  // -------------------------------------------------------------------------
  window.addEventListener('keydown', (e: KeyboardEvent) => {
    if (isTextInputTarget(e.target) || isDialogOpen()) {
      flushInput();
      return;
    }

    const code = e.code;

    if (code === 'F2') {
      e.preventDefault();
      if (!e.repeat) toggleXRay();
      return;
    }
    if (code === 'F3') {
      e.preventDefault();
      if (!e.repeat) toggleEditor();
      return;
    }
    if (code === 'KeyM') {
      if (!e.repeat) toggleMute();
      return;
    }

    const mode = engine.getWorld().mode;

    if (code === 'Escape') {
      if (!e.repeat) {
        if (mode === 'playing' || mode === 'paused') {
          togglePause();
        } else if (mode === 'editor') {
          exitEditor();
        }
      }
      return;
    }

    if (code === 'KeyR' && mode === 'playing') {
      if (!e.repeat) {
        restartStage();
      }
      return;
    }

    if (mode !== 'playing') {
      return;
    }

    if (SCROLL_GUARD_CODES.has(code)) {
      e.preventDefault();
    }

    heldCodes.add(code);

    if (!e.repeat) {
      audio.unlock();
      if (code === 'Space' || code === 'KeyW' || code === 'ArrowUp') {
        pendingJump = true;
      } else if (
        code === 'ShiftLeft' ||
        code === 'ShiftRight' ||
        code === 'KeyL' ||
        code === 'KeyK'
      ) {
        pendingDash = true;
      } else if (code === 'KeyJ' || code === 'KeyZ') {
        pendingMouseSlashAim = null;
        pendingSlash = true;
      } else if (code === 'KeyE' || code === 'KeyX') {
        pendingEcho = true;
      }
    }
  });

  window.addEventListener('keyup', (e: KeyboardEvent) => {
    heldCodes.delete(e.code);
  });

  canvas.addEventListener('contextmenu', (e: MouseEvent) => {
    e.preventDefault();
  });

  canvas.addEventListener('pointerdown', (e: PointerEvent) => {
    if (isDialogOpen()) return;
    audio.unlock();

    if (isEditorPaintingActive()) {
      const pos = renderer.screenToWorld(e.clientX, e.clientY);
      hoverTile = { tx: pos.tx, ty: pos.ty };
      if (e.button === 0) {
        paintButton = 'left';
        lastPaintedTileKey = '';
        try {
          canvas.setPointerCapture(e.pointerId);
        } catch {
          // Ignore pointer capture failures on synthetic events.
        }
        applyEditorAt(pos.tx, pos.ty, 'left', false);
      } else if (e.button === 2) {
        paintButton = 'right';
        lastPaintedTileKey = '';
        try {
          canvas.setPointerCapture(e.pointerId);
        } catch {
          // Ignore pointer capture failures on synthetic events.
        }
        applyEditorAt(pos.tx, pos.ty, 'right', false);
      }
      return;
    }

    if (engine.getWorld().mode !== 'playing') {
      return;
    }

    if (e.button === 0) {
      const pos = renderer.screenToWorld(e.clientX, e.clientY);
      const player = engine.getWorld().player;
      const pcx = player.x + player.w * 0.5;
      const pcy = player.y + player.h * 0.5;
      const dx = pos.x - pcx;
      const dy = pos.y - pcy;
      const len = Math.hypot(dx, dy);
      if (len > 1e-4) {
        pendingMouseSlashAim = { x: dx / len, y: dy / len };
      } else {
        pendingMouseSlashAim = null;
      }
      pendingSlash = true;
    } else if (e.button === 2) {
      pendingEcho = true;
    }
  });

  canvas.addEventListener('pointermove', (e: PointerEvent) => {
    if (!isEditorPaintingActive()) {
      hoverTile = null;
      return;
    }

    const pos = renderer.screenToWorld(e.clientX, e.clientY);
    hoverTile = { tx: pos.tx, ty: pos.ty };
    if (paintButton !== null) {
      applyEditorAt(pos.tx, pos.ty, paintButton, true);
    }
  });

  const handlePointerRelease = (e: PointerEvent): void => {
    stopEditorPaint();
    try {
      if (canvas.hasPointerCapture(e.pointerId)) {
        canvas.releasePointerCapture(e.pointerId);
      }
    } catch {
      // Ignore release errors.
    }
  };

  canvas.addEventListener('pointerup', handlePointerRelease);
  canvas.addEventListener('pointercancel', handlePointerRelease);
  canvas.addEventListener('pointerleave', () => {
    if (paintButton === null) {
      hoverTile = null;
    }
  });

  // -------------------------------------------------------------------------
  // Visibility & Focus Safety (Prevent dt spikes & stuck keys)
  // -------------------------------------------------------------------------
  window.addEventListener('blur', () => {
    flushInput();
    stopEditorPaint();
    audio.updateMusicState(false, false, false);
    engine.handleVisibilityPause();
    lastFrameTime = 0;
  });

  document.addEventListener('visibilitychange', () => {
    flushInput();
    stopEditorPaint();
    if (document.hidden) {
      audio.updateMusicState(false, false, false);
      engine.handleVisibilityPause();
    }
    lastFrameTime = 0;
  });

  // -------------------------------------------------------------------------
  // Simulation Input Builder
  // -------------------------------------------------------------------------
  const buildInputFrame = (tick: number): InputFrame => {
    if (isDialogOpen()) {
      flushInput();
    }

    const left = heldCodes.has('KeyA') || heldCodes.has('ArrowLeft');
    const right = heldCodes.has('KeyD') || heldCodes.has('ArrowRight');
    const up = heldCodes.has('KeyW') || heldCodes.has('ArrowUp');
    const down = heldCodes.has('KeyS') || heldCodes.has('ArrowDown');

    const moveX = (right ? 1 : 0) - (left ? 1 : 0);
    const moveY = (down ? 1 : 0) - (up ? 1 : 0);
    const jumpHeld =
      heldCodes.has('Space') || heldCodes.has('KeyW') || heldCodes.has('ArrowUp');

    const jumpPressed = pendingJump;
    const dashPressed = pendingDash;
    const slashPressed = pendingSlash;
    const echoPressed = pendingEcho;

    pendingJump = false;
    pendingDash = false;
    pendingSlash = false;
    pendingEcho = false;

    let aimX: number;
    let aimY: number;

    if (slashPressed && pendingMouseSlashAim !== null) {
      aimX = pendingMouseSlashAim.x;
      aimY = pendingMouseSlashAim.y;
      pendingMouseSlashAim = null;
    } else {
      pendingMouseSlashAim = null;
      if (moveX !== 0 || moveY !== 0) {
        const len = Math.hypot(moveX, moveY) || 1;
        aimX = moveX / len;
        aimY = moveY / len;
      } else {
        aimX = engine.getWorld().player.facing;
        aimY = 0;
      }
    }

    return {
      tick,
      moveX,
      moveY,
      jumpHeld,
      jumpPressed,
      dashPressed,
      slashPressed,
      echoPressed,
      aimX,
      aimY,
    };
  };

  // -------------------------------------------------------------------------
  // Simulation Event Dispatch
  // -------------------------------------------------------------------------
  const handleStageClear = (view: WorldView): void => {
    flushInput();
    stopEditorPaint();

    if (levelOrigin !== 'builtin' || editorPlaytesting) {
      hud.showVictory(view, false, false);
      hud.showToast('编辑/自定义关卡不计入正式成绩', 'info');
      return;
    }

    const result = recordStageCompletion(
      saveData,
      view.level.id,
      view.elapsedSec,
      view.rank,
      view.deathCount,
      view.parryCount,
      engine.getWorld().trace, view.challenge,
    );
    saveData = result.updated;
    const saved = saveSaveData(saveData);
    if (!saved) {
      hud.showToast('当前进度/关卡已应用，但浏览器存储不可用', 'error');
    }

    const stages = getAllStages();
    hud.renderStageCards(stages, saveData, engine.getWorld().challenge);
    const idx = stages.findIndex((s) => s.id === view.level.id);
    const hasNext = idx >= 0 && idx + 1 < stages.length;
    hud.showVictory(view, result.isNewBest, hasNext);
  };

  const dispatchEvents = (events: readonly GameEvent[], view: WorldView): void => {
    for (let i = 0; i < events.length; i++) {
      const ev = events[i];
      if (!ev) continue;
      audio.playEvent(ev);
      renderer.onEvent(ev);
      if (ev.type === 'stage_clear') {
        handleStageClear(view);
      }
    }
  };

  // -------------------------------------------------------------------------
  // Read-only Debug / Telemetry Hook
  // -------------------------------------------------------------------------
  window.__CHRONO_ECHO_DEBUG__ = Object.freeze<ChronoEchoDebugApi>({
    getView: () => engine.getWorldView(),
    getTelemetry: () => engine.getTelemetry(renderer.getVfx().getPoolStats()),
    verifyDeterminism: () => engine.verifyDeterminism(),
    getMode: () => engine.getWorld().mode,
    setStage: (id: string) => startStageById(id),
  });

  // -------------------------------------------------------------------------
  // Initial Render & Main requestAnimationFrame Loop
  // -------------------------------------------------------------------------
  hud.renderStageCards(getAllStages(), saveData, engine.getWorld().challenge);
  const initialView = engine.getWorldView();
  renderer.resetCamera(initialView);
  hud.updateHud(initialView, audio.isMuted());
  hud.updateScreens(initialView.mode, xrayOpen, editorOpen);

  const loop = (now: number): void => {
    let rawDt = 0;
    if (lastFrameTime === 0) {
      lastFrameTime = now;
    } else {
      rawDt = Math.max(0, (now - lastFrameTime) / 1000);
      lastFrameTime = now;
    }

    const tickResult = engine.tick(rawDt, buildInputFrame);
    const view = engine.getWorldView();

    if (tickResult.events.length > 0) {
      dispatchEvents(tickResult.events, view);
    }

    const isBossActive =
      view.boss !== null && view.boss.active && view.boss.alive;
    const isBossPhase2 =
      isBossActive && view.boss !== null && view.boss.phase === 2;
    audio.updateMusicState(
      view.mode === 'playing',
      isBossActive,
      isBossPhase2,
    );

    const editorOverlayActive = view.mode === 'editor' && !editorPlaytesting;
    renderer.render(view, tickResult.alpha, rawDt, {
      ghost: levelOrigin === 'builtin' && !editorOpen && view.mode === 'playing'
        ? saveData.stages[recordKey(view.level.id, view.challenge)]?.ghost : undefined,
      showXRay: xrayOpen,
      editorMode: editorOverlayActive,
      editorTool: activeTool,
      hoverTile: editorOverlayActive ? hoverTile : null,
    });

    hud.updateHud(view, audio.isMuted());
    hud.updateScreens(view.mode, xrayOpen, editorOpen);

    frameCounter++;
    if (xrayOpen && frameCounter % TELEMETRY_INTERVAL_FRAMES === 0) {
      hud.updateTelemetry(engine.getTelemetry(renderer.getVfx().getPoolStats()));
    }

    window.requestAnimationFrame(loop);
  };

  window.requestAnimationFrame(loop);
}

if (document.readyState === 'loading') {
  document.addEventListener('DOMContentLoaded', bootstrap, { once: true });
} else {
  bootstrap();
}
