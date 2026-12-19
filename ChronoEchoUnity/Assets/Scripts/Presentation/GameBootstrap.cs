using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Main runtime entry point for 《CHRONO-ECHO // 时序回响》.
    /// Drives fixed-step 120Hz GameEngine, bridges Input System & Legacy Input,
    /// isolates official built-in stage scores (P0-01), flushes inputs on focus loss,
    /// and renders the Cyber-Industrial OnGUI HUD & F2 Tech X-Ray Telemetry panel.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private WorldPresenter _presenter;
        [SerializeField] private CameraRig2D _cameraRig;
        [SerializeField] private AudioSynthUnity _audio;
        [SerializeField] private int _defaultStageIndex = 0;
        private ChallengeModifier _selectedChallenge = ChallengeModifier.Standard;
        private static readonly string[] ChallengeLabels = { "标准模式", "一刀修罗 · 1 HP", "超频速通 · 1.25x" };

        private GameEngine _engine;
        private ISaveStorage _storage;
        private SaveData _saveData;
        private WorldView _currentView;
        private TelemetrySnapshot _lastTelemetry;
        private DeterminismReport _lastDeterminismReport;

        private string _levelOrigin = "builtin"; // "builtin" | "custom" | "editor"
        private int _selectedStageIndex;
        private bool _showXRay;
        private bool _clearHandled;
        private bool _lastClearWasNewBest;
        private float _lastAlpha;
        private int _telemetryCounter;

        // Buffered input state (latched per frame, consumed strictly once per fixed tick)
        private float _heldMoveX;
        private float _heldMoveY;
        private bool _heldJump;
        private bool _pendingJump;
        private bool _pendingDash;
        private bool _pendingSlash;
        private bool _pendingEcho;

        // Cached OnGUI textures & styles
        private Texture2D _texBgDark;
        private Texture2D _texBgPanel;
        private Texture2D _texBgCard;
        private Texture2D _texCyan;
        private Texture2D _texCrimson;
        private Texture2D _texAmber;
        private Texture2D _texViolet;
        private Texture2D _texBarTrack;
        private GUIStyle _panelStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _monoStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _accentButtonStyle;
        private bool _guiReady;

        public WorldView CurrentView => _currentView;
        // Exposed for TechXRayGizmos & ReplayInspectorWindow read/debug inspection;
        // HandleStageCleared enforces full built-in content integrity so external mutations cannot forge official records.
        public GameEngine Engine => _engine;
        public float LastAlpha => _lastAlpha;
        public string LevelOrigin => _levelOrigin;
        public DeterminismReport LastDeterminismReport => _lastDeterminismReport;

        public bool ShowXRay
        {
            get => _showXRay;
            set
            {
                _showXRay = value;
                if (_presenter != null)
                {
                    _presenter.ShowXRay = value;
                }
            }
        }

        private void Awake()
        {
            EnsureComponents();

            _storage = new UnityPlayerPrefsStorage();
            _saveData = SaveStore.LoadSaveData(_storage);

            _audio.EnsureInitialized();
            _audio.Muted = _saveData.Muted;
            _audio.Volume = _saveData.Volume;

            _presenter.EnsureInitialized();
            _presenter.ShowXRay = _showXRay;

            int count = BuiltinLevels.BuiltinStages.Count;
            _selectedStageIndex = count > 0 ? Mathf.Clamp(_defaultStageIndex, 0, count - 1) : 0;
            LevelData initialLevel = count > 0
                ? BuiltinLevels.BuiltinStages[_selectedStageIndex].Clone()
                : BuiltinLevels.CreateBlankEditableLevel();

            _levelOrigin = "builtin";
            _engine = new GameEngine(initialLevel, GameConstants.DefaultSeed, GameMode.Title);
            _currentView = _engine.GetWorldView();
            _lastTelemetry = _engine.GetTelemetry(new ParticlePoolStats(0, 0, _presenter.ParticleCapacity));

            _presenter.ResetVisuals();
            _presenter.Present(_currentView, 0f, 0f, Array.Empty<GameEvent>(), _cameraRig);
            _cameraRig.SnapTo(_currentView);
        }

        private void EnsureComponents()
        {
            if (_presenter == null) _presenter = GetComponent<WorldPresenter>();
            if (_presenter == null) _presenter = gameObject.AddComponent<WorldPresenter>();

            if (_audio == null) _audio = GetComponent<AudioSynthUnity>();
            if (_audio == null) _audio = gameObject.AddComponent<AudioSynthUnity>();

            if (_cameraRig == null) _cameraRig = FindObjectOfType<CameraRig2D>();
            if (_cameraRig == null)
            {
                Camera cam = Camera.main;
                if (cam == null)
                {
                    GameObject camGo = new GameObject("Main Camera");
                    camGo.tag = "MainCamera";
                    cam = camGo.AddComponent<Camera>();
                    cam.orthographic = true;
                    cam.orthographicSize = 8.5f;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = ProceduralPixelArtFactory.Hex("#0F131D");
                    camGo.AddComponent<AudioListener>();
                }
                _cameraRig = cam.gameObject.GetComponent<CameraRig2D>();
                if (_cameraRig == null) _cameraRig = cam.gameObject.AddComponent<CameraRig2D>();
                _cameraRig.TargetCamera = cam;
            }
        }

        public bool LoadBuiltinStage(string stageId)
        {
            LevelData level = BuiltinLevels.GetStageById(stageId);
            if (level == null || _engine == null) return false;

            for (int i = 0; i < BuiltinLevels.BuiltinStages.Count; i++)
            {
                if (BuiltinLevels.BuiltinStages[i].Id == stageId)
                {
                    _selectedStageIndex = i;
                    break;
                }
            }

            _levelOrigin = "builtin";
            StartLevelInternal(level);
            return true;
        }

        public bool LoadCustomLevel(LevelData level, string origin = "custom")
        {
            if (level == null || _engine == null) return false;
            Result<LevelData> validated = LevelValidator.ValidateLevel(level);
            if (!validated.Ok || validated.Value == null)
            {
                Debug.LogWarning("[CHRONO-ECHO] Rejected invalid custom level: " + validated.Error);
                return false;
            }

            // P0-01: Never allow custom/editor levels to impersonate builtin origin
            _levelOrigin = string.Equals(origin, "editor", StringComparison.OrdinalIgnoreCase) ? "editor" : "custom";
            StartLevelInternal(validated.Value.Clone());
            return true;
        }

        private void StartLevelInternal(LevelData level)
        {
            FlushInputs();
            _clearHandled = false;
            _lastClearWasNewBest = false;
            _lastDeterminismReport = null;

            _engine.GetWorld().Challenge = _selectedChallenge;
            _engine.LoadLevel(level, GameMode.Playing);
            _currentView = _engine.GetWorldView();
            _presenter.ResetVisuals();
            _presenter.Present(_currentView, 0f, 0f, Array.Empty<GameEvent>(), _cameraRig);
            _cameraRig.SnapTo(_currentView);
        }

        public void RestartStage()
        {
            if (_engine == null) return;
            FlushInputs();
            _clearHandled = false;
            _lastClearWasNewBest = false;
            _engine.Restart();
            _currentView = _engine.GetWorldView();
            _presenter.ResetVisuals();
            _presenter.Present(_currentView, 0f, 0f, Array.Empty<GameEvent>(), _cameraRig);
            _cameraRig.SnapTo(_currentView);
        }

        public void ReturnToTitle()
        {
            if (_engine == null) return;
            FlushInputs();
            _clearHandled = false;
            _engine.SetMode(GameMode.Title);
            _currentView = _engine.GetWorldView();
            _cameraRig.SnapTo(_currentView);
        }

        public void RunDeterminismVerification()
        {
            if (_engine == null) return;
            _lastDeterminismReport = _engine.VerifyDeterminism();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                FlushInputs();
                if (_engine != null)
                {
                    _engine.HandleVisibilityPause();
                    _currentView = _engine.GetWorldView();
                }
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                FlushInputs();
                if (_engine != null)
                {
                    _engine.HandleVisibilityPause();
                    _currentView = _engine.GetWorldView();
                }
            }
        }

        private void FlushInputs()
        {
            _heldMoveX = 0f;
            _heldMoveY = 0f;
            _heldJump = false;
            _pendingJump = false;
            _pendingDash = false;
            _pendingSlash = false;
            _pendingEcho = false;
        }

        private void Update()
        {
            if (_engine == null) return;

            PollHotkeys();
            PollGameplayInputs();

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
            EngineTickResult tickRes = _engine.Tick(dt, ConsumeInputForTick);
            _lastAlpha = tickRes.Alpha;
            _currentView = _engine.GetWorldView();

            if (tickRes.Events != null && tickRes.Events.Count > 0)
            {
                for (int i = 0; i < tickRes.Events.Count; i++)
                {
                    _audio.PlayEvent(tickRes.Events[i]);
                }
            }

            if (_currentView.Cleared && !_clearHandled)
            {
                HandleStageCleared(_currentView);
            }

            _presenter.Present(_currentView, _lastAlpha, dt, tickRes.Events, _cameraRig);
            _cameraRig.UpdateCamera(_currentView, _lastAlpha, dt);

            _telemetryCounter++;
            if (_showXRay || _telemetryCounter >= 6)
            {
                _telemetryCounter = 0;
                _lastTelemetry = _engine.GetTelemetry(new ParticlePoolStats(
                    _presenter.ParticleActiveCount,
                    _presenter.ParticlePeakActive,
                    _presenter.ParticleCapacity));
            }
        }

        private void HandleStageCleared(WorldView view)
        {
            _clearHandled = true;
            _lastClearWasNewBest = false;

            // P0-01 / P1-04: Official score isolation + content-integrity verification.
            // Even though Engine is readable for debug gizmos/inspector tools, ONLY unmodified
            // built-in stages (exact grid, spawn, goal, and canonical definition) with builtin origin persist records.
            LevelData officialBuiltin = view.Level != null
                ? BuiltinLevels.GetStageById(view.Level.Id)
                : null;
            bool isOfficialBuiltin =
                view.Challenge == ChallengeModifier.Standard &&
                string.Equals(_levelOrigin, "builtin", StringComparison.Ordinal) &&
                officialBuiltin != null &&
                MatchesBuiltinStageIntegrity(view.Level, officialBuiltin);

            if (isOfficialBuiltin && _saveData != null)
            {
                var result = SaveStore.RecordStageCompletion(
                    _saveData,
                    view.Level.Id,
                    view.ElapsedSec,
                    view.Rank,
                    view.DeathCount,
                    view.ParryCount);
                _saveData = result.Updated;
                _lastClearWasNewBest = result.IsNewBest;
                SaveStore.SaveSaveData(_saveData, _storage);
            }
        }

        private static bool MatchesBuiltinStageIntegrity(LevelData candidate, LevelData builtin)
        {
            if (candidate == null || builtin == null) return false;
            if (!string.Equals(candidate.Id, builtin.Id, StringComparison.Ordinal)) return false;
            if (candidate.Width != builtin.Width || candidate.Height != builtin.Height) return false;
            if (candidate.Spawn.Tx != builtin.Spawn.Tx || candidate.Spawn.Ty != builtin.Spawn.Ty) return false;
            if (candidate.Goal.Tx != builtin.Goal.Tx || candidate.Goal.Ty != builtin.Goal.Ty) return false;
            if (candidate.ParTimeSec != builtin.ParTimeSec) return false;

            if (candidate.Grid == null || builtin.Grid == null || candidate.Grid.Length != builtin.Grid.Length)
            {
                return false;
            }
            for (int i = 0; i < builtin.Grid.Length; i++)
            {
                if (candidate.Grid[i] != builtin.Grid[i]) return false;
            }

            string candidateCanonical = SafeJson.Stringify(LevelValidator.LevelToJsonObject(candidate), false);
            string builtinCanonical = SafeJson.Stringify(LevelValidator.LevelToJsonObject(builtin), false);
            return string.Equals(candidateCanonical, builtinCanonical, StringComparison.Ordinal);
        }

        private InputFrame ConsumeInputForTick(int tick)
        {
            int fallbackFacing = (_currentView != null && _currentView.Player != null && _currentView.Player.Facing != 0)
                ? (_currentView.Player.Facing > 0 ? 1 : -1)
                : 1;

            float aimX = Mathf.Abs(_heldMoveX) > 0.01f || Mathf.Abs(_heldMoveY) > 0.01f ? _heldMoveX : fallbackFacing;
            float aimY = _heldMoveY;

            InputFrame frame = new InputFrame
            {
                Tick = tick,
                MoveX = _heldMoveX,
                MoveY = _heldMoveY,
                JumpHeld = _heldJump,
                JumpPressed = _pendingJump,
                DashPressed = _pendingDash,
                SlashPressed = _pendingSlash,
                EchoPressed = _pendingEcho,
                AimX = aimX,
                AimY = aimY,
            };

            // One-shot edges consumed strictly once
            _pendingJump = false;
            _pendingDash = false;
            _pendingSlash = false;
            _pendingEcho = false;
            return frame;
        }

        private void PollHotkeys()
        {
            if (WasF2Pressed())
            {
                ShowXRay = !ShowXRay;
            }
            if (WasMutePressed())
            {
                ToggleMute();
            }

            GameMode mode = _currentView != null ? _currentView.Mode : GameMode.Title;

            if (mode == GameMode.Playing || mode == GameMode.Paused || mode == GameMode.Victory)
            {
                if (WasRestartPressed())
                {
                    RestartStage();
                    return;
                }
            }

            if (WasPausePressed())
            {
                if (mode == GameMode.Playing)
                {
                    FlushInputs();
                    _engine.SetMode(GameMode.Paused);
                    _currentView = _engine.GetWorldView();
                }
                else if (mode == GameMode.Paused)
                {
                    FlushInputs();
                    _engine.SetMode(GameMode.Playing);
                    _currentView = _engine.GetWorldView();
                }
            }

            if (mode == GameMode.Title)
            {
                int digit = GetPressedStageDigit();
                if (digit >= 1 && digit <= BuiltinLevels.BuiltinStages.Count)
                {
                    _selectedStageIndex = digit - 1;
                }
                if (WasConfirmPressed())
                {
                    StartSelectedBuiltinStage();
                }
            }
        }

        private void PollGameplayInputs()
        {
            if (_currentView == null || _currentView.Mode != GameMode.Playing || _currentView.Cleared)
            {
                _heldMoveX = 0f;
                _heldMoveY = 0f;
                _heldJump = false;
                return;
            }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                _heldMoveX = 0f;
                _heldMoveY = 0f;
                _heldJump = false;
                return;
            }

            float mx = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mx -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mx += 1f;

            float my = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) my -= 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) my += 1f;

            _heldMoveX = mx;
            _heldMoveY = my;
            _heldJump = kb.spaceKey.isPressed || kb.zKey.isPressed || kb.kKey.isPressed;

            if (kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame)
                _pendingJump = true;
            if (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame)
                _pendingDash = true;
            if (kb.jKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame))
                _pendingSlash = true;
            if (kb.eKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame)
                _pendingEcho = true;
#else
            float mx = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) mx -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) mx += 1f;

            float my = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) my -= 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) my += 1f;

            _heldMoveX = mx;
            _heldMoveY = my;
            _heldJump = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Z) || Input.GetKey(KeyCode.K);

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.K))
                _pendingJump = true;
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) || Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.X))
                _pendingDash = true;
            if (Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.C) || Input.GetMouseButtonDown(0))
                _pendingSlash = true;
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.U) || Input.GetKeyDown(KeyCode.Q))
                _pendingEcho = true;
#endif
        }

        private static bool WasF2Pressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F2);
#endif
        }

        private static bool WasMutePressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.M);
#endif
        }

        private static bool WasRestartPressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        private static bool WasPausePressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#endif
        }

        private static bool WasConfirmPressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space);
#endif
        }

        private static int GetPressedStageDigit()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Keyboard kb = Keyboard.current;
            if (kb == null) return 0;
            if (kb.digit1Key.wasPressedThisFrame) return 1;
            if (kb.digit2Key.wasPressedThisFrame) return 2;
            if (kb.digit3Key.wasPressedThisFrame) return 3;
            if (kb.digit4Key.wasPressedThisFrame) return 4;
            if (kb.digit5Key.wasPressedThisFrame) return 5;
            return 0;
#else
            if (Input.GetKeyDown(KeyCode.Alpha1)) return 1;
            if (Input.GetKeyDown(KeyCode.Alpha2)) return 2;
            if (Input.GetKeyDown(KeyCode.Alpha3)) return 3;
            if (Input.GetKeyDown(KeyCode.Alpha4)) return 4;
            if (Input.GetKeyDown(KeyCode.Alpha5)) return 5;
            return 0;
#endif
        }

        private void ToggleMute()
        {
            _audio.Muted = !_audio.Muted;
            if (_saveData != null)
            {
                _saveData.Muted = _audio.Muted;
                SaveStore.SaveSaveData(_saveData, _storage);
            }
        }

        private void StartSelectedBuiltinStage()
        {
            if (BuiltinLevels.BuiltinStages.Count == 0) return;
            int idx = Mathf.Clamp(_selectedStageIndex, 0, BuiltinLevels.BuiltinStages.Count - 1);
            LoadBuiltinStage(BuiltinLevels.BuiltinStages[idx].Id);
        }

        // -------------------------------------------------------------------
        // Cyber-Industrial OnGUI HUD & Tech X-Ray Overlay
        // -------------------------------------------------------------------

        private void EnsureGuiStyles()
        {
            if (_guiReady) return;
            _guiReady = true;

            _texBgDark = MakeSwatch(new Color(0.063f, 0.075f, 0.122f, 0.90f));
            _texBgPanel = MakeSwatch(new Color(0.098f, 0.122f, 0.188f, 0.92f));
            _texBgCard = MakeSwatch(new Color(0.157f, 0.204f, 0.286f, 0.90f));
            _texCyan = MakeSwatch(ProceduralPixelArtFactory.HeroCyan);
            _texCrimson = MakeSwatch(ProceduralPixelArtFactory.HostileVermilion);
            _texAmber = MakeSwatch(ProceduralPixelArtFactory.AmberWarn);
            _texViolet = MakeSwatch(ProceduralPixelArtFactory.EchoViolet);
            _texBarTrack = MakeSwatch(new Color(0.08f, 0.10f, 0.16f, 0.95f));

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _texBgPanel, textColor = ProceduralPixelArtFactory.BoneWhite },
                padding = new RectOffset(10, 10, 8, 8),
            };
            _cardStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _texBgCard, textColor = ProceduralPixelArtFactory.BoneWhite },
                padding = new RectOffset(10, 10, 8, 8),
            };
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = ProceduralPixelArtFactory.CyanHighlight },
            };
            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = ProceduralPixelArtFactory.BoneWhite },
            };
            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = ProceduralPixelArtFactory.HeroCyan },
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                normal = { textColor = ProceduralPixelArtFactory.BoneWhite },
            };
            _monoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = ProceduralPixelArtFactory.CyanHighlight },
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { background = _texBgCard, textColor = ProceduralPixelArtFactory.BoneWhite },
                hover = { background = _texBgPanel, textColor = ProceduralPixelArtFactory.CyanHighlight },
            };
            _accentButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { background = _texCyan, textColor = ProceduralPixelArtFactory.OutlineDark },
                hover = { background = _texAmber, textColor = ProceduralPixelArtFactory.OutlineDark },
            };
        }

        private static Texture2D MakeSwatch(Color c)
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color[] cols = { c, c, c, c };
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            if (_currentView == null) return;
            EnsureGuiStyles();

            GameMode mode = _currentView.Mode;

            if (mode == GameMode.Title)
            {
                DrawTitleScreen();
            }
            else
            {
                DrawTopHudBar();
                DrawBossBar();

                if (mode == GameMode.Paused)
                {
                    DrawPauseOverlay();
                }
                else if (mode == GameMode.Victory || _currentView.Cleared)
                {
                    DrawVictoryOverlay();
                }
            }

            if (_showXRay)
            {
                DrawTechXRayPanel();
            }
        }

        private void DrawTitleScreen()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            const float w = 1160f;
            const float h = 540f;
            float scale = Mathf.Min(1f, Screen.width / (w + 24f), Screen.height / (h + 24f));
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(Screen.width, Screen.height) * 0.5f);
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.DrawTexture(box, _texBgDark);
            GUILayout.BeginArea(new Rect(box.x + 18f, box.y + 16f, box.width - 36f, box.height - 32f));

            GUILayout.Label("CHRONO-ECHO // 时序回响", _titleStyle);
            GUILayout.Label("120Hz 确定性时序残影动作平台  ·  Unity 2022.3 LTS", _subtitleStyle);
            GUILayout.Space(14f);

            // Built-in stage cards
            GUILayout.BeginHorizontal();
            IReadOnlyList<LevelData> stages = BuiltinLevels.BuiltinStages;
            for (int i = 0; i < stages.Count; i++)
            {
                LevelData st = stages[i];
                bool selected = i == _selectedStageIndex;
                StageRecord rec = null;
                if (_saveData != null && _saveData.Stages != null)
                {
                    _saveData.Stages.TryGetValue(st.Id, out rec);
                }

                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = selected ? ProceduralPixelArtFactory.HeroCyan : Color.white;
                GUILayout.BeginVertical(_cardStyle, GUILayout.Width(220f), GUILayout.Height(196f));
                GUI.backgroundColor = prevBg;

                GUILayout.Label("STAGE 0" + (i + 1), _headerStyle);
                GUILayout.Label(st.Name, _labelStyle);
                GUILayout.Label(st.Subtitle, _monoStyle);
                GUILayout.Space(4f);
                GUILayout.Label("目标时间: " + st.ParTimeSec.ToString("F0") + "s", _labelStyle);

                if (rec != null)
                {
                    GUILayout.Label("标准最佳: " + rec.BestRank + " · " + rec.BestTimeSec.ToString("F2") + "s", _monoStyle);
                    GUILayout.Label("弹反: " + rec.BestParries + (rec.Deathless ? " · 无伤" : string.Empty), _monoStyle);
                }
                else
                {
                    GUILayout.Label("尚未通关", _labelStyle);
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button(selected ? "已选中" : "选择关卡", _buttonStyle, GUILayout.Height(24f)))
                {
                    _selectedStageIndex = i;
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(12f);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < ChallengeLabels.Length; i++)
            {
                var challenge = (ChallengeModifier)i;
                var style = challenge == _selectedChallenge ? _accentButtonStyle : _buttonStyle;
                if (GUILayout.Button(ChallengeLabels[i], style, GUILayout.Height(32f)))
                    _selectedChallenge = challenge;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(16f);

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("开始闯关  [Enter / Space]", _accentButtonStyle, GUILayout.Width(260f), GUILayout.Height(40f)))
            {
                StartSelectedBuiltinStage();
            }
            GUILayout.Space(12f);
            if (GUILayout.Button(_showXRay ? "关闭透视 [F2]" : "技术透视 [F2]", _buttonStyle, GUILayout.Width(130f), GUILayout.Height(40f)))
            {
                ShowXRay = !ShowXRay;
            }
            GUILayout.Space(8f);
            if (GUILayout.Button(_audio.Muted ? "静音: 开 [M]" : "静音: 关 [M]", _buttonStyle, GUILayout.Width(115f), GUILayout.Height(40f)))
            {
                ToggleMute();
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.Label("操控: A/D 移动  |  Space/Z/K 跳跃  |  Shift/L/X 冲刺  |  J/C/左键 斩击与弹反  |  E/U 残影录制与释放  |  R 重开  |  F2 透视", _subtitleStyle);

            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private void DrawTopHudBar()
        {
            if (_currentView == null || Screen.width <= 20) return;
            if (Screen.width >= 280 && Screen.height >= 82)
            {
                Rect badge = new Rect(10f, 50f, 260f, 28f);
                GUI.DrawTexture(badge, _texBgPanel);
                GUI.Label(badge, $" STYLE {_currentView.DynamicStyleRank}  ×{_currentView.StyleCombo}  {_currentView.StylePoints} pts", _headerStyle);
            }
            Rect bar = new Rect(0f, 0f, Screen.width, 46f);
            GUI.DrawTexture(bar, _texBgDark);

            PlayerView p = _currentView.Player;
            LevelData lv = _currentView.Level;

            GUILayout.BeginArea(new Rect(10f, 6f, Screen.width - 20f, 34f));
            GUILayout.BeginHorizontal();

            string originTag = _levelOrigin == "builtin" ? "[官方]" : ("[" + _levelOrigin.ToUpperInvariant() + "]");
            GUILayout.Label((lv != null ? lv.Name : "STAGE") + " " + originTag, _headerStyle, GUILayout.Width(170f));

            GUILayout.Label("TIME " + _currentView.ElapsedSec.ToString("F2") + "s", _monoStyle, GUILayout.Width(96f));
            GUILayout.Label("RANK " + _currentView.Rank, _headerStyle, GUILayout.Width(68f));

            if (p != null)
            {
                GUILayout.Label("HP " + p.Hp + "/" + p.MaxHp, _labelStyle, GUILayout.Width(64f));
                GUILayout.Label(p.DashReady ? "DASH READY" : "DASH CD", _monoStyle, GUILayout.Width(86f));

                string echoText = p.EchoState == EchoState.Recording
                    ? "ECHO REC " + p.EchoRecordTicks + "/" + p.EchoMaxTicks
                    : (p.EchoState == EchoState.Active ? "ECHO ACTIVE" : "ECHO IDLE [E]");
                GUILayout.Label(echoText, _monoStyle, GUILayout.Width(135f));

                // Compact Echo progress bar
                Rect echoBarRect = GUILayoutUtility.GetRect(78f, 14f, GUILayout.Width(78f));
                echoBarRect.y += 6f;
                GUI.DrawTexture(echoBarRect, _texBarTrack);
                float ratio = p.EchoState == EchoState.Recording
                    ? (p.EchoMaxTicks > 0 ? Mathf.Clamp01(p.EchoRecordTicks / (float)p.EchoMaxTicks) : 0f)
                    : (p.EchoState == EchoState.Active && _currentView.Echo != null ? Mathf.Clamp01(_currentView.Echo.Progress) : 0f);
                if (ratio > 0.001f)
                {
                    GUI.DrawTexture(new Rect(echoBarRect.x, echoBarRect.y, echoBarRect.width * ratio, echoBarRect.height), _texViolet);
                }
            }

            GUILayout.Label("PARRY " + _currentView.ParryCount + "  DEATH " + _currentView.DeathCount, _labelStyle, GUILayout.Width(138f));

            GUILayout.FlexibleSpace();

            if (GUILayout.Button(_audio.Muted ? "M:静音" : "M:音效", _buttonStyle, GUILayout.Width(64f), GUILayout.Height(26f)))
            {
                ToggleMute();
            }
            if (GUILayout.Button(_showXRay ? "F2:开" : "F2:透视", _buttonStyle, GUILayout.Width(68f), GUILayout.Height(26f)))
            {
                ShowXRay = !ShowXRay;
            }
            if (GUILayout.Button("R:重开", _buttonStyle, GUILayout.Width(60f), GUILayout.Height(26f)))
            {
                RestartStage();
            }
            if (GUILayout.Button("标题", _buttonStyle, GUILayout.Width(52f), GUILayout.Height(26f)))
            {
                ReturnToTitle();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawBossBar()
        {
            BossView boss = _currentView.Boss;
            if (boss == null || !boss.Active || !boss.Alive) return;

            float w = Mathf.Min(520f, Screen.width - 80f);
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - 76f, w, 58f);
            GUI.DrawTexture(box, _texBgDark);

            string status = boss.StaggerTimer > 0f
                ? "STAGGERED"
                : (boss.ShieldActive ? "SHIELDED" : (string.IsNullOrEmpty(boss.State) ? "ACTIVE" : boss.State.ToUpperInvariant()));
            string title = (string.IsNullOrEmpty(boss.Name) ? "ARCHON-0" : boss.Name)
                + "  //  PHASE " + boss.Phase + "  [" + status + "]   HP " + boss.Hp + "/" + boss.MaxHp;

            GUI.Label(new Rect(box.x + 12f, box.y + 6f, box.width - 24f, 20f), title, _headerStyle);

            Rect track = new Rect(box.x + 12f, box.y + 30f, box.width - 24f, 16f);
            GUI.DrawTexture(track, _texBarTrack);
            float fill = boss.MaxHp > 0 ? Mathf.Clamp01(boss.Hp / (float)boss.MaxHp) : 0f;
            Texture2D fillTex = boss.StaggerTimer > 0f ? _texAmber : _texCrimson;
            GUI.DrawTexture(new Rect(track.x, track.y, track.width * fill, track.height), fillTex);
        }

        private void DrawPauseOverlay()
        {
            Rect box = new Rect((Screen.width - 320f) * 0.5f, (Screen.height - 210f) * 0.5f, 320f, 210f);
            GUI.DrawTexture(box, _texBgDark);
            GUILayout.BeginArea(new Rect(box.x + 20f, box.y + 18f, box.width - 40f, box.height - 36f));

            GUILayout.Label("PAUSED // 时序暂停", _headerStyle);
            GUILayout.Space(14f);
            if (GUILayout.Button("继续游戏  [Esc]", _accentButtonStyle, GUILayout.Height(34f)))
            {
                FlushInputs();
                _engine.SetMode(GameMode.Playing);
                _currentView = _engine.GetWorldView();
            }
            GUILayout.Space(8f);
            if (GUILayout.Button("重开本关  [R]", _buttonStyle, GUILayout.Height(30f)))
            {
                RestartStage();
            }
            GUILayout.Space(8f);
            if (GUILayout.Button("返回标题", _buttonStyle, GUILayout.Height(30f)))
            {
                ReturnToTitle();
            }

            GUILayout.EndArea();
        }

        private void DrawVictoryOverlay()
        {
            Rect box = new Rect((Screen.width - 420f) * 0.5f, (Screen.height - 310f) * 0.5f, 420f, 310f);
            GUI.DrawTexture(box, _texBgDark);
            GUILayout.BeginArea(new Rect(box.x + 22f, box.y + 18f, box.width - 44f, box.height - 36f));

            GUILayout.Label("STAGE CLEAR // 时序同步完成", _headerStyle);
            GUILayout.Label(_currentView.Level != null ? _currentView.Level.Name : string.Empty, _subtitleStyle);
            GUILayout.Space(10f);

            GUILayout.Label("评级 RANK:  " + _currentView.Rank + (_lastClearWasNewBest ? "   ★ NEW BEST!" : string.Empty), _headerStyle);
            GUILayout.Label("通关时间:  " + _currentView.ElapsedSec.ToString("F2") + "s  (目标 " + (_currentView.Level != null ? _currentView.Level.ParTimeSec.ToString("F0") : "0") + "s)", _labelStyle);
            GUILayout.Label("死亡次数:  " + _currentView.DeathCount + "   |   弹反次数:  " + _currentView.ParryCount + "   |   残影弹跳:  " + _currentView.EchoBounceCount, _labelStyle);

            if (_levelOrigin != "builtin")
            {
                GUILayout.Space(4f);
                GUILayout.Label("注: 自定义/编辑器关卡成绩已隔离，不计入官方纪录 (P0-01)。", _monoStyle);
            }

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (_levelOrigin == "builtin" && _selectedStageIndex + 1 < BuiltinLevels.BuiltinStages.Count)
            {
                if (GUILayout.Button("下一关", _accentButtonStyle, GUILayout.Height(34f)))
                {
                    _selectedStageIndex++;
                    StartSelectedBuiltinStage();
                }
            }
            if (GUILayout.Button("重玩本关 [R]", _buttonStyle, GUILayout.Height(34f)))
            {
                RestartStage();
            }
            if (GUILayout.Button("返回标题", _buttonStyle, GUILayout.Height(34f)))
            {
                ReturnToTitle();
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawTechXRayPanel()
        {
            float w = 315f;
            float h = Mathf.Min(Screen.height - 64f, 465f);
            Rect panel = new Rect(Screen.width - w - 10f, 54f, w, h);
            GUI.DrawTexture(panel, _texBgPanel);

            GUILayout.BeginArea(new Rect(panel.x + 10f, panel.y + 8f, panel.width - 20f, panel.height - 16f));
            GUILayout.Label("TECH X-RAY TELEMETRY [F2]", _headerStyle);

            if (_lastTelemetry != null)
            {
                GUILayout.Label("FPS: " + _lastTelemetry.Fps.ToString("F1") + "  |  P50/P99: " + _lastTelemetry.FrameP50Ms.ToString("F2") + "/" + _lastTelemetry.FrameP99Ms.ToString("F2") + " ms", _monoStyle);
                GUILayout.Label("Tick: " + _lastTelemetry.Tick + "  |  Substeps: " + _lastTelemetry.FixedStepsLastFrame + " (120Hz)", _monoStyle);
                GUILayout.Label("State Hash: 0x" + Fnv1aHasher.ToHexHash(_lastTelemetry.StateHash), _monoStyle);
                GUILayout.Label("Bullet Pool: " + _lastTelemetry.BulletPoolActive + " / peak " + _lastTelemetry.BulletPoolPeak + " / cap " + _lastTelemetry.BulletPoolCap, _monoStyle);
                GUILayout.Label("VFX Pool:    " + _lastTelemetry.ParticlePoolActive + " / peak " + _lastTelemetry.ParticlePoolPeak + " / cap " + _lastTelemetry.ParticlePoolCap, _monoStyle);
                GUILayout.Label("Entities: " + _lastTelemetry.EntityCount + "  |  Echo: " + _lastTelemetry.EchoState + " (" + _lastTelemetry.EchoFrames + "f)", _monoStyle);
            }

            GUILayout.Space(8f);
            if (GUILayout.Button("验证 30/60/144Hz 确定性", _accentButtonStyle, GUILayout.Height(30f)))
            {
                RunDeterminismVerification();
            }

            if (_lastDeterminismReport != null)
            {
                DeterminismReport r = _lastDeterminismReport;
                GUILayout.Space(6f);

                Color prev = GUI.contentColor;
                GUI.contentColor = r.Passed ? ProceduralPixelArtFactory.CyanHighlight : ProceduralPixelArtFactory.HostileVermilion;
                GUILayout.Label("RESULT: " + (r.Passed ? "PASS (DETERMINISTIC)" : "FAIL"), _headerStyle);
                GUI.contentColor = prev;

                string recMatch = r.MatchesRecording.HasValue ? (r.MatchesRecording.Value ? "MATCH" : "MISMATCH") : "N/A (Showcase)";
                string firstDiv = r.FirstDivergenceTick.HasValue ? ("Tick " + r.FirstDivergenceTick.Value) : "None";

                GUILayout.Label("Source: " + r.Source + "   |   Ticks: " + r.TicksVerified, _monoStyle);
                GUILayout.Label("Cadence: " + (r.CadenceConsistent ? "CONSISTENT" : "DIVERGED"), _monoStyle);
                GUILayout.Label("Recording Match: " + recMatch, _monoStyle);
                GUILayout.Label("First Divergence: " + firstDiv, _monoStyle);
                GUILayout.Label("30Hz:  " + (r.Hashes != null ? r.Hashes.Hz30 : "-"), _monoStyle);
                GUILayout.Label("60Hz:  " + (r.Hashes != null ? r.Hashes.Hz60 : "-"), _monoStyle);
                GUILayout.Label("144Hz: " + (r.Hashes != null ? r.Hashes.Hz144 : "-"), _monoStyle);
                GUILayout.Label("Step P99: " + r.StepP99Ms.ToString("F4") + " ms", _monoStyle);

                if (!string.IsNullOrEmpty(r.Error))
                {
                    GUILayout.Label("Error: " + r.Error, _labelStyle);
                }
            }

            GUILayout.EndArea();
        }

        private void OnDestroy()
        {
            DestroySwatch(ref _texBgDark);
            DestroySwatch(ref _texBgPanel);
            DestroySwatch(ref _texBgCard);
            DestroySwatch(ref _texCyan);
            DestroySwatch(ref _texCrimson);
            DestroySwatch(ref _texAmber);
            DestroySwatch(ref _texViolet);
            DestroySwatch(ref _texBarTrack);
        }

        private static void DestroySwatch(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
