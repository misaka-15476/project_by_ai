import { getSampleCustomLevelJson, parseLevelJson } from '../content/levelValidator';
import type { EditorTool, LevelData } from '../core/contracts';

export interface EditorCallbacks {
  onToolChange: (tool: EditorTool) => void;
  onTogglePlaytest: () => void;
  onResetLevel: () => void;
  onImportLevel: (level: LevelData) => void;
  onExitEditor: () => void;
  getCurrentLevelJson: () => string;
}

const VALID_TOOLS: ReadonlySet<string> = new Set<EditorTool>([
  'solid',
  'oneway',
  'spike',
  'erase',
  'plate',
  'gate',
  'crystal',
  'turret',
  'shield',
  'stalker',
  'spawn',
  'goal',
]);

function getEl<T extends HTMLElement>(id: string): T | null {
  return document.getElementById(id) as T | null;
}

function isPointOutsideDialog(dialog: HTMLDialogElement, x: number, y: number): boolean {
  const r = dialog.getBoundingClientRect();
  return x < r.left || x > r.right || y < r.top || y > r.bottom;
}

/**
 * Live Level Editor toolbar & native JSON Import/Export modal controller.
 * Zero HTML injection APIs (strictly textContent & DOM APIs).
 */
export class EditorController {
  private readonly callbacks: EditorCallbacks;
  private readonly cleanups: Array<() => void> = [];

  private readonly editorBarEl = getEl<HTMLElement>('editor-bar');
  private readonly editorStatusEl = getEl<HTMLElement>('editor-status');
  private readonly btnPlay = getEl<HTMLButtonElement>('btn-editor-play');
  private readonly btnReset = getEl<HTMLButtonElement>('btn-editor-reset');
  private readonly btnJson = getEl<HTMLButtonElement>('btn-editor-json');
  private readonly btnExit = getEl<HTMLButtonElement>('btn-editor-exit');

  private readonly jsonDialogEl = getEl<HTMLDialogElement>('json-dialog');
  private readonly jsonTextareaEl = getEl<HTMLTextAreaElement>('json-textarea');
  private readonly jsonFeedbackEl = getEl<HTMLElement>('json-feedback');
  private readonly btnJsonExport = getEl<HTMLButtonElement>('btn-json-export');
  private readonly btnJsonCopy = getEl<HTMLButtonElement>('btn-json-copy');
  private readonly btnJsonSample = getEl<HTMLButtonElement>('btn-json-sample');
  private readonly btnJsonImport = getEl<HTMLButtonElement>('btn-json-import');

  private toolButtons: HTMLButtonElement[] = [];
  private activeTool: EditorTool = 'solid';
  private isPlaytesting = false;

  constructor(callbacks: EditorCallbacks) {
    this.callbacks = callbacks;
    this.bindEvents();
    this.syncToolHighlight();
    this.syncPlaytestUi();
  }

  getActiveTool(): EditorTool {
    return this.activeTool;
  }

  setVisible(visible: boolean): void {
    this.editorBarEl?.classList.toggle('hidden', !visible);
    if (!visible && this.jsonDialogEl?.open) {
      this.jsonDialogEl.close();
    }
  }

  setPlaytesting(playing: boolean): void {
    this.isPlaytesting = playing;
    this.syncPlaytestUi();
  }

  isDialogOpen(): boolean {
    return Boolean(this.jsonDialogEl?.open);
  }

  dispose(): void {
    for (const cleanup of this.cleanups) {
      cleanup();
    }
    this.cleanups.length = 0;
    this.toolButtons = [];
  }

  private syncToolHighlight(): void {
    for (const btn of this.toolButtons) {
      btn.classList.toggle('active', btn.dataset.tool === this.activeTool);
    }
  }

  private syncPlaytestUi(): void {
    if (this.btnPlay) {
      this.btnPlay.textContent = this.isPlaytesting ? '停止试玩' : '试玩';
    }
    if (this.editorStatusEl) {
      this.editorStatusEl.textContent = this.isPlaytesting
        ? '试玩模式 // 点击停止返回编辑'
        : `编辑模式 // 工具: ${this.activeTool.toUpperCase()} (左键放置)`;
    }
  }

  private setFeedback(message: string, kind: 'ok' | 'error' | 'info'): void {
    const el = this.jsonFeedbackEl;
    if (!el) return;
    el.textContent = message;
    el.classList.remove('ok', 'error');
    if (kind === 'ok') el.classList.add('ok');
    if (kind === 'error') el.classList.add('error');
  }

  private openJsonDialog(): void {
    const dialog = this.jsonDialogEl;
    if (!dialog || dialog.open) return;

    if (this.jsonTextareaEl && !this.jsonTextareaEl.value.trim()) {
      this.jsonTextareaEl.value = this.callbacks.getCurrentLevelJson();
    }
    this.setFeedback('编辑或粘贴关卡 JSON 后点击「导入并校验」。', 'info');

    if (typeof dialog.showModal === 'function') {
      dialog.showModal();
    } else {
      dialog.setAttribute('open', '');
    }
  }

  private handleExportCurrent(): void {
    if (!this.jsonTextareaEl) return;
    this.jsonTextareaEl.value = this.callbacks.getCurrentLevelJson();
    this.setFeedback('已导出当前关卡 JSON。', 'ok');
  }

  private handleCopyJson(): void {
    const text = this.jsonTextareaEl?.value ?? '';
    if (!text) {
      this.setFeedback('没有可复制的 JSON 内容。', 'error');
      return;
    }

    if (typeof navigator === 'undefined' || !navigator.clipboard?.writeText) {
      this.setFeedback('当前环境不支持剪贴板 API，请手动选中复制。', 'error');
      return;
    }

    void navigator.clipboard.writeText(text).then(
      () => {
        this.setFeedback('已复制到剪贴板。', 'ok');
      },
      () => {
        this.setFeedback('剪贴板写入失败，请手动 Ctrl+C 复制。', 'error');
      },
    );
  }

  private handleLoadSample(): void {
    if (!this.jsonTextareaEl) return;
    this.jsonTextareaEl.value = getSampleCustomLevelJson();
    this.setFeedback('已载入示例自定义关卡 JSON，点击「导入并校验」应用。', 'info');
  }

  private handleImportJson(): void {
    const raw = this.jsonTextareaEl?.value ?? '';
    const result = parseLevelJson(raw);
    if (!result.ok) {
      this.setFeedback(`校验失败：${result.error}`, 'error');
      return;
    }

    this.callbacks.onImportLevel(result.value);
    this.setFeedback(
      `校验通过：已导入「${result.value.name}」(${result.value.width}×${result.value.height})。`,
      'ok',
    );
  }

  private bindEvents(): void {
    if (this.editorBarEl) {
      const nodes = this.editorBarEl.querySelectorAll<HTMLButtonElement>('[data-tool]');
      this.toolButtons = Array.from(nodes);
      for (const btn of this.toolButtons) {
        this.on(btn, 'click', () => {
          const tool = btn.dataset.tool ?? '';
          if (!VALID_TOOLS.has(tool)) return;
          this.activeTool = tool as EditorTool;
          this.syncToolHighlight();
          this.syncPlaytestUi();
          this.callbacks.onToolChange(this.activeTool);
        });
      }
    }

    this.on(this.btnPlay, 'click', () => this.callbacks.onTogglePlaytest());
    this.on(this.btnReset, 'click', () => this.callbacks.onResetLevel());
    this.on(this.btnJson, 'click', () => this.openJsonDialog());
    this.on(this.btnExit, 'click', () => this.callbacks.onExitEditor());

    this.on(this.btnJsonExport, 'click', () => this.handleExportCurrent());
    this.on(this.btnJsonCopy, 'click', () => this.handleCopyJson());
    this.on(this.btnJsonSample, 'click', () => this.handleLoadSample());
    this.on(this.btnJsonImport, 'click', () => this.handleImportJson());

    if (this.jsonDialogEl) {
      this.bindNativeDialog(this.jsonDialogEl);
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
