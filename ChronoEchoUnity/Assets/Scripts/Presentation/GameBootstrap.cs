using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using Key = UnityEngine.InputSystem.Key;
#endif

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Main runtime entry point for 《CHRONO-ECHO // 时序回响》.
    /// Drives fixed-step 120Hz GameEngine, bridges Input System & Legacy Input,
    /// isolates official built-in stage scores (P0-01), flushes inputs on focus loss,
    /// and renders the Cyber-Industrial OnGUI HUD & F2 Tech X-Ray Telemetry panel.
    /// </summary>
    public sealed partial class GameBootstrap : MonoBehaviour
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
        private bool _pendingEcho, _pendingCancel, _pendingFreeze;
        private ChapterRun _chapter;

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
        private bool _hintsEnabled;
        private string _notice;
        private int _noticeUntil;
        private float _previousBest;
        private const string HintKey = "ChronoEcho.Hints";
        private const string ShakeKey = "ChronoEcho.Shake";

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
            InitCampaign();
            _saveData = SaveStore.LoadSaveData(_storage);

            _audio.EnsureInitialized();
            _audio.Muted = _saveData.Muted;
            _audio.Volume = _saveData.Volume;
            _audio.MusicLevel = PlayerPrefs.GetFloat("CE.Music", 0.46f);
            // Preserve valid swaps, repair duplicates and old bindings that shadow F/G/V.
            var defaults = (Key[])_keys.Clone();
            for (int i=0; i<_keys.Length; i++)
            {
                Key saved = (Key)PlayerPrefs.GetInt("CE.Key"+i, (int)defaults[i]);
                _keys[i] = Bindable(saved) && Array.IndexOf(_keys,saved,0,i)<0 ? saved : Key.None;
            }
            for (int i=0; i<_keys.Length; i++)
                if (_keys[i]==Key.None)
                    foreach (var fallback in defaults)
                        if (Array.IndexOf(_keys,fallback)<0) { _keys[i]=fallback; break; }
            _presenter.ReduceFlash = PlayerPrefs.GetInt("CE.Flash", 0) == 1;
            _hintsEnabled = PlayerPrefs.GetInt(HintKey, 1) != 0;
            _cameraRig.ShakeEnabled = PlayerPrefs.GetInt(ShakeKey, 1) != 0;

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
            CloseStoryUI();
            if (_levelOrigin != "chapter") { _chapter = null; _save=null; }
            _passage = null;
            _talk = null;
            _arrival = Time.unscaledTime;
            _enterTrial = _archiveOpen = _loggedMemory = false;
            FlushInputs();
            _binding = -1;
            _clearHandled = false;
            _noticeUntil = _strikeUntil = 0;
            _previousBest = 0;
            _audio.StopVoices();
            _lastClearWasNewBest = false;
            _lastDeterminismReport = null;

            _engine.GetWorld().Challenge = _selectedChallenge;
            _engine.LoadLevel(level, GameMode.Playing);
            _currentView = _engine.GetWorldView();
            _presenter.ResetVisuals();
            _presenter.Present(_currentView, 0f, 0f, Array.Empty<GameEvent>(), _cameraRig);
            _cameraRig.SnapTo(_currentView);
            RefreshTerminal();
            if (FireStory(StorySignal.Enter)) SaveChapter();
            BeginRoomScene();
        }

        public void RestartStage()
        {
            CloseStoryUI();
            if (_engine == null) return;
            FlushInputs();
            _binding = -1;
            _clearHandled = false;
            _noticeUntil = _strikeUntil = 0;
            _previousBest = 0;
            _audio.StopVoices();
            _lastClearWasNewBest = false;
            _loggedMemory = false;
            _engine.Restart();
            _currentView = _engine.GetWorldView();
            _presenter.ResetVisuals();
            _presenter.Present(_currentView, 0f, 0f, Array.Empty<GameEvent>(), _cameraRig);
            _cameraRig.SnapTo(_currentView);
        }

        public void ReturnToTitle()
        {
            CloseStoryUI();
            _save=null;
            RefreshSlots();
            _chapter = null;
            RefreshTerminal();
            _talk = null;
            _passage = null;
            if (_engine == null) return;
            FlushInputs();
            _binding = -1;
            _clearHandled = false;
            _noticeUntil = _strikeUntil = 0;
            _previousBest = 0;
            _audio.StopVoices();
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
                CloseStoryUI();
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
                CloseStoryUI();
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
            _attackHeld = false;
            _heldJump = false;
            _pendingJump = false;
            _pendingDash = false;
            _pendingSlash = false;
            _retry = false;
            _pendingEcho = _pendingCancel = _pendingFreeze = false;
        }

        private void Update()
        {
            if (_engine == null) return;

            if (_passage != null)
            {
                if (Time.unscaledTime >= _passageEnd || WasConfirmPressed() || Gamepad.current?.buttonSouth.wasPressedThisFrame == true)
                    StartLevelInternal(_passage);
                return;
            }
            if (_scene.Playing) { UpdateRoomScene(); return; }
            if (_talk==null && UpdateBook()) return;
            if (UpdateConversation()) return;
            PollHotkeys();
            if (_passage != null || _slotsOpen || _scene.Playing) return;
            if (_currentView.Mode != GameMode.Paused) SaveVolume();
            PollGameplayInputs();

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
            bool checkpointRetry = _retry;
            EngineTickResult tickRes = _engine.Tick(dt, ConsumeInputForTick);
            _lastAlpha = tickRes.Alpha;
            bool wasDead = _currentView.Player != null && !_currentView.Player.Alive;
            _currentView = _engine.GetWorldView();
            if ((wasDead && _currentView.Player.Alive) || (checkpointRetry && !_retry))
            {
                _cameraRig.SnapTo(_currentView);
                _presenter.ResetVisuals();
                _audio.PlayRespawn();
                _noticeUntil = _strikeUntil = 0;
            }
            _audio.UpdateMusic(_currentView);

            if (tickRes.Events != null && tickRes.Events.Count > 0)
            {
                for (int i = 0; i < tickRes.Events.Count; i++)
                {
                    _audio.PlayEvent(tickRes.Events[i]);
                    ShowFeedback(tickRes.Events[i]);
                    var kind=tickRes.Events[i].Type;
                    if ((kind==GameEventType.Checkpoint && FireStory(StorySignal.Checkpoint)) ||
                        (kind==GameEventType.BossDie && FireStory(StorySignal.BossDown))) SaveChapter();
                }
            }

            if (_currentView.MemoryTaken && !_loggedMemory && _levelOrigin!="custom" && _levelOrigin!="editor")
            {
                int memory = Array.IndexOf(ChapterRun.Routes,_currentView.Level.Id);
                if (memory >= 0)
                {
                    _loggedMemory = true;
                    if (_chapter!=null && !_chapter.Trial)
                    {
                        _chapter.Memories |= 1<<memory;
                        FireStory(StorySignal.Pickup);
                        SaveChapter();
                    }
                    PlayerPrefs.SetInt(MemoryKey, PlayerPrefs.GetInt(MemoryKey,0) | (1<<memory));
                    PlayerPrefs.Save();
                    _notice = "记忆入藏 · " + (memory==Records.Length-1 && !ChapterRun.ArchiveComplete(PlayerPrefs.GetInt(MemoryKey,0))
                        ? "残缺的末页" : Records[memory].Split('｜')[0]);
                    _noticeUntil = _currentView.Tick + 240;
                }
            }
            if (_currentView.Cleared && !_clearHandled)
            {
                int trial = Array.IndexOf(ChapterRun.Trials,_currentView.Level.Id);
                if (trial >= 0 && _currentView.Level.Chapter)
                {
                    PlayerPrefs.SetInt(SealKey, PlayerPrefs.GetInt(SealKey,0) | (1<<trial));
                    string key = TrialTimeKey(trial);
                    float previous = PlayerPrefs.GetFloat(key,float.MaxValue);
                    if (_currentView.ElapsedSec < previous) PlayerPrefs.SetFloat(key,_currentView.ElapsedSec);
                    PlayerPrefs.Save();
                }
                FireStory(StorySignal.Exit);
                if (_chapter != null && _chapter.Advance(_currentView,_enterTrial))
                {
                    SaveChapter();
                    BeginPassage();
                    return;
                }
                if (_chapter != null) { _save.Current.Finished=true; SaveChapter(); }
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
                if (_saveData.Stages.TryGetValue(view.Level.Id, out StageRecord previous))
                    _previousBest = previous.BestTimeSec;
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
                CancelEcho = _pendingCancel,
                Freeze = _pendingFreeze,
                RetryCheckpoint = _retry,
                AttackHeld = _attackHeld,
                AimX = aimX,
                AimY = aimY,
            };

            // One-shot edges consumed strictly once
            _pendingJump = false;
            _pendingDash = false;
            _pendingSlash = false;
            _retry = false;
            _pendingEcho = _pendingCancel = _pendingFreeze = false;
            return frame;
        }

        private void PollHotkeys()
        {
            if (_binding >= 0) { CaptureBinding(); return; }
            if (_currentView.Mode == GameMode.Title)
            {
                if (KeyDown(Key.H)) { _archiveOpen = !_archiveOpen; return; }
                if (_archiveOpen)
                {
                    int choice = GetPressedStageDigit();
                    if (choice >= 1 && choice <= 5) _page = choice-1;
                    if (WasPausePressed()) _archiveOpen = false;
                    else if (WasConfirmPressed()) StartTrial(_page);
                    return;
                }
            }
            if (_chapter != null && _currentView.Mode == GameMode.Playing && _currentView.Player.Alive &&
                (KeyDown(Key.G) || Gamepad.current?.rightStickButton.wasPressedThisFrame == true))
            {
                if (_chapter.Trial && _chapter.LeaveTrial())
                {
                    SaveChapter();
                    BeginPassage();
                }
                else if (_chapter.Extension == 2) _enterTrial = !_enterTrial;
                return;
            }
            if (_currentView.Mode == GameMode.Paused && KeyDown(Key.Backspace))
            { RetryCheckpoint(); return; }
            var pad = Gamepad.current;
            if (_currentView.Mode == GameMode.Title && pad != null)
            {
                int n = BuiltinLevels.BuiltinStages.Count;
                int step = pad.dpad.left.wasPressedThisFrame ? -1 : pad.dpad.right.wasPressedThisFrame ? 1 : 0;
                if (n > 0) _selectedStageIndex = (_selectedStageIndex + n + step) % n;
                if (pad.rightShoulder.wasPressedThisFrame)
                    _selectedChallenge = (ChallengeModifier)(((int)_selectedChallenge + 1) % 3);
            }
            if (_currentView.Mode == GameMode.Paused && pad?.buttonWest.wasPressedThisFrame == true)
            { RetryCheckpoint(); return; }
            if ((_currentView.Mode == GameMode.Paused || _currentView.Cleared) && pad?.buttonEast.wasPressedThisFrame == true)
            { ReturnToTitle(); return; }
            if (_currentView.Cleared && (WasConfirmPressed() || pad?.buttonSouth.wasPressedThisFrame == true))
            {
                if (_levelOrigin == "builtin" && _selectedStageIndex + 1 < BuiltinLevels.BuiltinStages.Count)
                { _selectedStageIndex++; StartSelectedBuiltinStage(); }
                else ReturnToTitle();
                return;
            }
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

            if (WasPausePressed() || pad?.startButton.wasPressedThisFrame == true)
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
                if (KeyDown(Key.B)) { PracticeBoss(); return; }
                if (KeyDown(Key.N) || pad?.leftShoulder.wasPressedThisFrame == true) { ContinueChapter(); return; }
                if (KeyDown(Key.T) || pad?.buttonNorth.wasPressedThisFrame == true) { StartTraining(); return; }
                if (KeyDown(Key.P) || pad?.buttonWest.wasPressedThisFrame == true) { StartSelectedBuiltinStage(); return; }
                int digit = GetPressedStageDigit();
                if (digit >= 1 && digit <= BuiltinLevels.BuiltinStages.Count)
                {
                    _selectedStageIndex = digit - 1;
                }
                if (WasConfirmPressed() || pad?.buttonSouth.wasPressedThisFrame == true)
                {
                    StartChapter();
                }
            }
        }

        // Windows builds use Both. Keep the original keyboard backend alongside Gamepad.current.
#if ENABLE_LEGACY_INPUT_MANAGER
        private static readonly Dictionary<Key, KeyCode> LegacyKeys = new Dictionary<Key, KeyCode>();
        private static KeyCode LegacyKey(Key key)
        {
            if (key == Key.Enter) return KeyCode.Return;
            if (!LegacyKeys.TryGetValue(key, out KeyCode code))
            {
                Enum.TryParse(key.ToString(), true, out code);
                LegacyKeys[key] = code;
            }
            return code;
        }
#endif
        private static bool KeyDown(Key key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(LegacyKey(key));
#else
            return Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
#endif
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

            var pad = Gamepad.current;
#if ENABLE_LEGACY_INPUT_MANAGER
            bool Held(Key k) => Input.GetKey(LegacyKey(k));
            bool click = Input.GetMouseButtonDown(0) && Input.mousePosition.y < Screen.height - 64;
#else
            bool Held(Key k) => Keyboard.current != null && Keyboard.current[k].isPressed;
            bool click = Mouse.current?.leftButton.wasPressedThisFrame == true && Mouse.current.position.ReadValue().y < Screen.height - 64;
#endif
            bool Down(Key k) => KeyDown(k);
            _attackHeld = Held(_keys[2]) || Held(Key.C) || pad?.buttonWest.isPressed == true ||
                (Mouse.current?.leftButton.isPressed == true && Mouse.current.position.ReadValue().y < Screen.height - 64);
            var move = pad == null ? Vector2.zero : pad.leftStick.ReadValue() + pad.dpad.ReadValue();
            _heldMoveX = Mathf.Clamp(move.x + (Held(Key.D) || Held(Key.RightArrow) ? 1 : 0)
                - (Held(Key.A) || Held(Key.LeftArrow) ? 1 : 0), -1, 1);
            _heldMoveY = Mathf.Clamp(-move.y + (Held(Key.S) || Held(Key.DownArrow) ? 1 : 0)
                - (Held(Key.W) || Held(Key.UpArrow) ? 1 : 0), -1, 1);
            _heldJump = Held(_keys[0]) || Held(Key.Z) || Held(Key.K) || pad?.buttonSouth.isPressed == true;
            _pendingJump |= Down(_keys[0]) || Down(Key.Z) || Down(Key.K) || pad?.buttonSouth.wasPressedThisFrame == true;
            _pendingDash |= Down(_keys[1]) || Down(Key.RightShift) || Down(Key.L) || Down(Key.X) || pad?.buttonEast.wasPressedThisFrame == true;
            _pendingSlash |= Down(_keys[2]) || Down(Key.C) || pad?.buttonWest.wasPressedThisFrame == true ||
                click;
            _pendingFreeze |= Down(Key.F) || pad?.rightShoulder.wasPressedThisFrame == true;
            _pendingCancel |= Down(Key.V) || pad?.leftShoulder.wasPressedThisFrame == true;
            _pendingEcho |= Down(_keys[3]) || Down(Key.U) || Down(Key.Q) || pad?.buttonNorth.wasPressedThisFrame == true;
        }

        private readonly Key[] _keys = { Key.Space, Key.LeftShift, Key.J, Key.E };
        private readonly string[] _actions = { "跳跃", "冲刺", "斩击", "残影" };
        private int _binding = -1;
        private bool _retry, _attackHeld;

        private void RetryCheckpoint()
        {
            FlushInputs();
            _retry = true;
            _engine.SetMode(GameMode.Playing);
            _currentView = _engine.GetWorldView();
            _presenter.ResetVisuals();
            _audio.StopVoices();
        }

        private static bool Bindable(Key k) =>
            k == Key.Space || k == Key.LeftShift ||
            ((int)k >= (int)Key.A && (int)k <= (int)Key.Z && !"WASDZKLXCUQMRPFGV".Contains(k.ToString()));

        private void CaptureBinding()
        {
            var kb = Keyboard.current;
            if (kb == null || KeyDown(Key.Escape)) { _binding = -1; return; }
            foreach (var key in kb.allKeys)
            {
                var k = key.keyCode;
                if (Bindable(k))
                {
                    if (!KeyDown(k)) continue;
                    if (Array.IndexOf(_keys, k) < 0)
                    {
                        _keys[_binding] = k;
                        PlayerPrefs.SetInt("CE.Key" + _binding, (int)k);
                    }
                    _binding = -1;
                    return;
                }
            }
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

        private bool _volumeDirty;
        private void SaveVolume()
        {
            if (!_volumeDirty) return;
            SaveStore.SaveSaveData(_saveData, _storage);
            _volumeDirty = false;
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

        private const string MemoryKey = "CE.v05.records", SealKey = "CE.v05.seals";
        private bool _archiveOpen, _enterTrial, _loggedMemory;
        private int _page;
        private static readonly string[] RoomNames = ChapterRun.RoomNames;
        private static readonly string[] DistrictNames = { "雨雾钟城", "时序档案馆", "巨型铸造厂", "断裂星轨", "机械圣堂" };
        private static readonly string[] Records = {
            "泵工手记｜水位线昨夜向上爬了三格。今晨开闸，流出来的却是昨天的雨。",
            "屋脊来信｜送信人每天走同一条路。今天他在对面屋顶看见自己，手里拿着一封尚未写完的信。",
            "借阅卡｜借出者和归还者签了同一个名字。两种笔迹，一种年轻，一种已经发抖。",
            "校钟规程｜左摆记录，右摆重复。若两摆同时停住，请立刻离开档案馆，不要回应自己的脚步。",
            "铸钟账簿｜这一炉没有铜。工人把城里每个人遗失的一分钟熔成了钟舌。",
            "骑士遗言｜我答应守门直到换班。后来才知道，接替我的那个人被锁在了上一秒。",
            "断轨报告｜列车仍按时进站。车窗后空空荡荡，站台却挤满了乘客的影子。",
            "镜背刻字｜把手放在镜上。那只迟疑了一瞬才伸过来的手，才是你的。",
            "守门人誓词｜执行者奉命留住最后一声钟响。它不曾问过，城里还有没有人愿意听。",
            "末页｜十枚齿轮合拢时，指针终于向前走了一格。钟城的雨第一次落到了地上。"
        };

        private string TrialTimeKey(int zone) => "CE.v05.trial."+zone+"."+(int)_selectedChallenge;

        private void StartTrial(int zone)
        {
            _levelOrigin = "trial";
            StartLevelInternal(BuiltinLevels.TrialRoom(zone));
        }

        private void DrawArchive()
        {
            int records = PlayerPrefs.GetInt(MemoryKey,0);
            int seals = PlayerPrefs.GetInt(SealKey,0);
            GUILayout.Label("钟城档案    /    记忆与试炼", _titleStyle);
            GUILayout.BeginHorizontal();
            for(int i=0;i<5;i++)
                if(GUILayout.Button($"{i+1}  {DistrictNames[i]}",i==_page?_accentButtonStyle:_buttonStyle,GUILayout.Height(38))) _page=i;
            GUILayout.EndHorizontal();
            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Art02.Tex(ChapterRun.Areas[_page]+"_Far"),GUILayout.Width(384),GUILayout.Height(216));
            GUILayout.BeginVertical();
            for(int i=2*_page;i<2*_page+2;i++)
            {
                bool unlocked = (records & (1<<i))!=0;
                bool partial = i==Records.Length-1 && !ChapterRun.ArchiveComplete(records);
                string[] item = partial ? new[] { "残缺的末页", "集齐十枚记忆齿轮后可阅读完整记录。" } : Records[i].Split('｜');
                GUILayout.Label($"记录 {i+1:00}   "+(unlocked?item[0]:"尚未找回"),_headerStyle);
                GUILayout.Label(unlocked?item[1]:"在本区上层寻找封板，击碎后靠近宝匣。",new GUIStyle(_labelStyle){wordWrap=true},GUILayout.Width(686),GUILayout.Height(54));
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            float best = PlayerPrefs.GetFloat(TrialTimeKey(_page),0);
            if (best>0) GUILayout.Label($"当前难度最快纪录   {best:F2} 秒",_labelStyle);
            GUILayout.Label(ChapterRun.TrialNames[_page]+((seals&(1<<_page))!=0?"   ·   已获印记":"   ·   未完成"),_headerStyle);
            GUILayout.Label(ChapterRun.TrialRules[_page]+"    /    独立练习不会覆盖章节存档",_labelStyle);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            for(int i=0;i<2;i++)
            {
                int route = 2*_page+i;
                if(GUILayout.Button("练习 · "+RoomNames[route], _buttonStyle, GUILayout.Height(40)))
                {
                    _levelOrigin="practice";
                    StartLevelInternal(new ChapterRun{Index=_page,Extension=i+1}.BuildRoom());
                }
            }
            if(GUILayout.Button("开始试炼 [Enter]",_accentButtonStyle,GUILayout.Height(40))) StartTrial(_page);
            if(GUILayout.Button("返回 [H]",_buttonStyle,GUILayout.Height(40))) _archiveOpen=false;
            GUILayout.EndHorizontal();
        }

        private float _arrival;
        private float _passageEnd;
        private LevelData _passage;
        private static readonly string[] PassageRoutes = {
            "沿屋脊下到藏书井", "顺着摆轴下降到铸造层",
            "乘吊台升上高架", "穿过镜廊，踏上圣堂石阶"
        };

        private void BeginPassage()
        {
            FlushInputs();
            _passage = _chapter.BuildRoom();
            bool crossing = ChapterRun.Zone(_currentView.Level.Id) != _chapter.Index;
            _passageEnd = Time.unscaledTime + (crossing ? 1.25f : .38f);
        }

        private void DrawPassage()
        {
            int previous = ChapterRun.Zone(_currentView.Level.Id);
            bool crossing = previous != _chapter.Index;
            float remaining = _passageEnd - Time.unscaledTime;
            float elapsed = (crossing ? 1.25f : .38f) - remaining;
            Color saved = GUI.color;
            GUI.color = new Color(1,1,1,Mathf.Clamp01(elapsed*6));
            float x = Screen.width*.5f, y = Screen.height*.5f;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),_texBgDark);
            GUI.DrawTexture(new Rect(x-36,y-96,72,72), Art02.Tex("Chapter_Gate_1_" + Mathf.Clamp((int)(elapsed*18),0,5)));
            GUI.Label(new Rect(0,y-16,Screen.width,40), DistrictNames[_chapter.Index]+"  /  "+_passage.Name, _titleStyle);
            if (crossing)
                GUI.Label(new Rect(0,y+33,Screen.width,26),PassageRoutes[previous]+"     ·     空格跳过",_subtitleStyle);
            GUI.color = saved;
        }

        [Serializable]
        private class Contact
        {
            public string Room, Speaker, Line, Task;
            public Contact(string room, string speaker, string line, string task)
            {
                Room=room; Speaker=speaker; Line=line; Task=task;
            }
        }
        // Temporary radio contacts, editable without changing chapter logic.
        [SerializeField] private Contact[] _contacts = {
            new Contact("canal","泵站值守员","听见水声了吗？抬头，旧引水槽就在上面。","找回泵工手记"),
            new Contact("stacks","书库管理员","书架上有块封板。那张借阅卡就夹在背后。","找回借阅卡"),
            new Contact("casting","吊台工","避开锤头，走上层。账簿还锁在吊台上。","找回铸钟账簿"),
            new Contact("shards","站台值守员","高架断了几截。顺着补给点走，别漏了车站的记录。","找回断轨报告"),
            new Contact("stairs","守门人","上面的封板后，留着一份誓词。","找回守门人誓词")
        };
        private Contact _talk;
        private int _pageInTalk;
        private bool TalkPressed() => KeyDown(Key.Enter) || Gamepad.current?.leftStickButton.wasPressedThisFrame == true;
        private Contact ContactFor(string room)
        {
            foreach (var entry in _contacts)
                if (entry != null && entry.Room==room) return entry;
            return null;
        }

        private void RefreshTerminal()
        {
            bool active=_chapter!=null && !_chapter.Trial && _chapter.Extension>0;
            bool link=active && _chapter.Extension==2;
            bool enabled=active && (link || ContactFor(_currentView.Level.Id)!=null);
            string id=active ? ChapterRun.Routes[2*_chapter.Index] : "";
            _presenter.SetTerminal(_currentView,enabled,enabled && Story.Read((link?"facility.":"met.")+id)>0);
        }

        private Contact NearbyContact()
        {
            if (_chapter == null || _chapter.Trial || _chapter.Extension == 0 || !_currentView.Player.Alive) return null;
            var p = _currentView.Player;
            if (Mathf.Abs(p.X+p.W/2-_currentView.SpawnWorld.X) > 3*GameConstants.TileSize ||
                Mathf.Abs(p.Y+p.H/2-_currentView.SpawnWorld.Y) > 2*GameConstants.TileSize) return null;
            return ContactFor(_currentView.Level.Id);
        }

        private int _choice;
        private bool UpdateConversation()
        {
            if (_currentView.Mode != GameMode.Playing || _currentView.Cleared) { if (_talk!=null) CloseStoryUI(); return false; }
            if (_talk == null)
            {
                if (!TalkPressed() || (_talk = NearbyContact()) == null) return false;
                FlushInputs();
                _pageInTalk = _choice = 0;
                if (FireStory(StorySignal.Talk)) { SaveChapter(); RefreshTerminal(); }
                _audio.SetStoryMix(.5f);
                return true;
            }
            bool offered=RadioJobs.Phase(Story,_chapter.Index)==QuestPhase.Offered;
            if (CancelUI()) _talk=null;
            else if (_pageInTalk==0)
            {
                if (TalkPressed() || ConfirmUI()) _pageInTalk=1;
            }
            else
            {
                if (PageStep()!=0) _choice=1-_choice;
                if (TalkPressed() || ConfirmUI())
                {
                    if (offered)
                    {
                        FireStory(_choice==0 ? StorySignal.Accept : StorySignal.Later);
                        if ((_chapter.Memories & (1<<(_chapter.Index*2)))!=0) FireStory(StorySignal.Pickup);
                        SaveChapter();
                    }
                    _talk=null;
                }
            }
            if (_talk==null) { FlushInputs(); _audio.SetStoryMix(1); }
            return true;
        }

        private void DrawConversation()
        {
            float x=Screen.width*.5f, y=Screen.height-154;
            GUI.DrawTexture(new Rect(x-266,y,532,132),_texBgPanel);
            GUI.DrawTexture(new Rect(x-266,y,4,132),_texCyan);
            GUI.Label(new Rect(x-244,y+12,476,24),"通讯  /  "+_talk.Speaker,_headerStyle);
            var phase=RadioJobs.Phase(Story,_chapter.Index);
            bool choose=_pageInTalk>0 && phase==QuestPhase.Offered;
            string line=_pageInTalk==0 ? _talk.Line : phase==QuestPhase.Deferred ?
                "下一房间找到替代记录后，通过出口即可补交。" : Status[(int)phase]+"    "+_talk.Task;
            GUI.Label(new Rect(x-244,y+41,476,28),line,_labelStyle);
            if (choose)
                GUI.Label(new Rect(x-252,y+69,504,24),_choice==0?"◆  本房接取          ◇  下一房补交":"◇  本房接取          ◆  下一房补交",_headerStyle);
            GUI.Label(new Rect(x-244,y+97,476,24),(choose?"← → 选择    Enter / A 确认":"Enter / A 继续")+"    Esc / B 关闭",_subtitleStyle);
        }

        private void PracticeBoss()
        {
            _levelOrigin = "practice";
            StartLevelInternal(new ChapterRun { Index=4 }.BuildRoom());
        }

        private void StartTraining()
        {
            _levelOrigin = "training";
            _selectedChallenge = ChallengeModifier.Standard;
            StartLevelInternal(BuiltinLevels.Training());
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
            _buttonStyle.normal.background = Art02.Tex("UI_Panel_0_0");
            _buttonStyle.hover.background = Art02.Tex("UI_Panel_0_1");
            _buttonStyle.active.background = Art02.Tex("UI_Panel_0_2");
            _buttonStyle.border = new RectOffset(0,0,0,0);
            _buttonStyle.normal.textColor = Color.white;
            _buttonStyle.hover.textColor = Color.white;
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

            if (_slotsOpen || _journal) { DrawBook(); return; }
            if (_scene.Playing) { DrawRoomScene(); return; }
            if (_passage != null) { DrawPassage(); return; }
            if (_saveFailed && _chapter!=null)
                GUI.Label(new Rect(20,Screen.height-44,520,30),"自动保存失败 · 请检查存储空间并从日志重试",_headerStyle);
            if (_talk != null) { DrawConversation(); return; }
            GameMode mode = _currentView.Mode;

            if (mode == GameMode.Title)
            {
                DrawTitleScreen();
            }
            else
            {
                if (mode == GameMode.Playing && !_currentView.Cleared)
                {
                    DrawTopHudBar();
                    DrawBossBar();
                }

                if (mode == GameMode.Paused)
                {
                    var oldMatrix = GUI.matrix;
                    float factor = Mathf.Min(1.6f, Screen.width / 480f, Screen.height / 530f);
                    GUIUtility.ScaleAroundPivot(new Vector2(factor, factor), new Vector2(Screen.width, Screen.height) * 0.5f);
                    DrawPauseOverlay();
                    GUI.matrix = oldMatrix;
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
            float scale = Mathf.Min(1.6f, Screen.width / (w + 24f), Screen.height / (h + 24f));
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(Screen.width, Screen.height) * 0.5f);
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.DrawTexture(box, _texBgDark);
            GUILayout.BeginArea(new Rect(box.x + 18f, box.y + 16f, box.width - 36f, box.height - 32f));

            if (_archiveOpen)
            {
                DrawArchive();
                GUILayout.EndArea();
                GUI.matrix = previous;
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("CHRONO-ECHO // 时序回响", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button($"存档 0{_slot+1}  [Tab]",_buttonStyle,GUILayout.Width(176),GUILayout.Height(38))) OpenSlots();
            if (GUILayout.Button("钟城档案与试炼 [H]",_buttonStyle,GUILayout.Width(220),GUILayout.Height(38))) _archiveOpen=true;
            GUILayout.EndHorizontal();
            GUILayout.Label("第一章 · 逆钟之城   /   五区十九室 + 五项试炼     1–5 单区选择    B 首领练习    N 继续章节", _subtitleStyle);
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
                    GUILayout.Label("弹反: " + rec.BestParries + (rec.Deathless ? " · 零死亡" : string.Empty), _monoStyle);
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
            if (GUILayout.Button("新周目  [Enter / Space]", _accentButtonStyle, GUILayout.Width(210f), GUILayout.Height(40f)))
            {
                StartChapter();
            }
            if ((_status[_slot]==SlotStatus.Ready || _status[_slot]==SlotStatus.Backup) && GUILayout.Button("继续 [N]", _buttonStyle, GUILayout.Width(100), GUILayout.Height(40))) ContinueChapter();
            if (GUILayout.Button("单区练习 [P]", _buttonStyle, GUILayout.Width(134), GUILayout.Height(40))) StartSelectedBuiltinStage();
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
            if (GUILayout.Button("训练场 [T]", _buttonStyle, GUILayout.Width(120), GUILayout.Height(40))) StartTraining();
            if (GUILayout.Button("退出", _buttonStyle, GUILayout.Width(90), GUILayout.Height(40))) Application.Quit();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.Label($"A/D 移动   ·   {_keys[0]} 跳跃   ·   {_keys[1]} 冲刺   ·   {_keys[2]} 斩击与弹反   ·   {_keys[3]} 残影   ·   Esc 设置   ·   R 重开   ·   F2 透视", _subtitleStyle);

            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private int _strikeUntil;
        private string _strikeLabel, _strikeIcon;

        private void ShowFeedback(GameEvent ev)
        {
            if (ev.Type == GameEventType.Slash && !ev.FromEcho)
            {
                _strikeIcon = ev.Strike switch
                {
                    StrikeKind.Second => "0_1", StrikeKind.Finisher => "0_2",
                    StrikeKind.Rising => "0_3", StrikeKind.Plunge => "0_4",
                    StrikeKind.Dash => "0_5", StrikeKind.Charged => "1_0",
                    StrikeKind.Riposte => "1_2", _ => "0_0"
                };
                _strikeLabel = ev.Strike switch
                {
                    StrikeKind.First => "一段 · 快斩",
                    StrikeKind.Second => "二段 · 逆斩",
                    StrikeKind.Finisher => "三段 · 终结",
                    StrikeKind.Air => "空中斩",
                    StrikeKind.Plunge => "下劈",
                    StrikeKind.Rising => "上挑",
                    StrikeKind.Dash => "冲刺斩",
                    StrikeKind.Charged => "蓄力重斩",
                    StrikeKind.Riposte => "闪避反击",
                    _ => ""
                };
                _strikeUntil = _currentView.Tick + 48;
            }
            if (ev.Type == GameEventType.Execute || ev.Type == GameEventType.Cross || ev.Type == GameEventType.PerfectDodge)
            {
                _strikeIcon = ev.Type == GameEventType.Execute ? "1_4" : ev.Type == GameEventType.Cross ? "1_3" : "1_1";
                _strikeLabel = ev.Type == GameEventType.Execute ? "处决" : ev.Type == GameEventType.Cross ? "残影夹击" : "精准闪避 · 按斩击反击";
                _strikeUntil = _currentView.Tick + 54;
            }
            string cause = ev.Source switch
            {
                DamageSource.Spike => "尖刺",
                DamageSource.Fall => "坠落",
                DamageSource.Enemy => "敌人碰撞",
                DamageSource.Boss => "首领撞击",
                DamageSource.Projectile => "弹体",
                _ => "受击"
            };
            string text = ev.Type switch
            {
                GameEventType.PerfectDodge => "精准闪避 · 立即反击",
                GameEventType.Cross => "残影夹击",
                GameEventType.Execute => "处决",
                GameEventType.PoiseBreak => "失衡 · 蓄力处决",
                GameEventType.HammerWarn => "重锤蓄力 · 跳起或冲刺",
                GameEventType.JamLock => "干扰蓄力 · 离开紫圈或精准闪避",
                GameEventType.ShieldBlock => _currentView.Level.Id=="knight" ? "重甲格挡 · 蓄力重击或绕背" : "正面被挡 · 反射炮弹或绕背",
                GameEventType.ShieldBreak => "护盾破碎 · 追击！",
                GameEventType.BossPhase2 => "第二阶段 · 留意五发齐射",
                GameEventType.BossStagger => "首领失衡 · 趁现在进攻",
                GameEventType.PlayerDie => cause + " · 返回复活点",
                GameEventType.PlayerHit => cause + " · 冲刺脱离",
                GameEventType.Checkpoint => "检查点已激活",
                GameEventType.Parry => "弹反成功",
                _ => null
            };
            if (text == null) return;
            _notice = text;
            _noticeUntil = _currentView.Tick + (ev.Type == GameEventType.Parry ? 72 : 156);
        }

        private string NearbyHint(PlayerView p)
        {
            if (!_hintsEnabled) return null;
            var hints = _currentView.Level.Hints;
            if (hints == null) return null;
            float x = (p.X + p.W * 0.5f) / GameConstants.TileSize;
            float y = (p.Y + p.H * 0.5f) / GameConstants.TileSize;
            float best = 42f;
            string text = null;
            foreach (var hint in hints)
            {
                float dx = x - hint.Tx;
                float dy = y - hint.Ty;
                float distance = dx * dx + dy * dy * 0.35f;
                if (distance >= best) continue;
                best = distance;
                text = hint.Text;
            }
            return text?.Replace("Space", _keys[0].ToString()).Replace("Shift ", _keys[1] + " ")
                .Replace("J ", _keys[2] + " ").Replace("E ", _keys[3] + " ");
        }

        private void DrawTopHudBar()
        {
            if (Screen.width <= 20 || Screen.height <= 20) return;
            var p = _currentView.Player;
            var e = _currentView.Echo;
            if (p == null) return;
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 630f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            GUI.DrawTexture(new Rect(0, 0, width, 48), _texBgDark);
            GUI.Label(new Rect(16, 10, 180, 28), _chapter == null ? _currentView.Level.Name : $"{_chapter.Index+1}/{_chapter.Count}  {_currentView.Level.Name}", _headerStyle);
            GUI.DrawTexture(new Rect(170, 7, 28, 32), Art02.Tex("HUD_0_0"), ScaleMode.ScaleToFit);
            GUI.DrawTexture(new Rect(284, 9, 26, 28), Art02.Tex("HUD_1_0"), ScaleMode.ScaleToFit);
            string icon = e.Active ? (e.PlaybackRemainingTicks > 0 ? "Echo_UI_0_2" : "Echo_UI_1_0") :
                p.EchoState == EchoState.Recording ? "Echo_UI_0_0" : "Echo_UI_1_2";
            GUI.DrawTexture(new Rect(395, 7, 30, 32), Art02.Tex(icon), ScaleMode.ScaleToFit);
            GUI.Label(new Rect(204, 10, 110, 28), $"生命  {p.Hp} / {p.MaxHp}", _labelStyle);
            GUI.Label(new Rect(315, 10, 100, 28), p.DashReady ? "冲刺就绪" : "冲刺恢复中", _labelStyle);

            string echo = _keys[3] + "  录制残影";
            float ratio = 0f;
            if (p.EchoState == EchoState.Recording)
            {
                echo = $"录制 {p.EchoRecordTicks * GameConstants.FixedDtF:F1}s  ·  {_keys[3]} 释放  V 取消";
                ratio = p.EchoRecordTicks / (float)Math.Max(1, p.EchoMaxTicks);
            }
            else if (e.Active)
            {
                string phase = e.PlaybackRemainingTicks > 0 ? "回放" : "停留";
                float left = (e.PlaybackRemainingTicks + e.HoldRemainingTicks) * GameConstants.FixedDtF;
                echo = $"残影{phase}  ·  剩余 {left:F1}s";
                ratio = 1f - e.Progress;
            }
            if (p.JamTicks > 0 && !e.Active) echo = "干扰中  ·  V 仍可清除";
            GUI.Label(new Rect(430, 4, 224, 26), echo, _headerStyle);
            GUI.DrawTexture(new Rect(432, 32, 178, 7), Art02.Tex("HUD_2_1"));
            if (_currentView.Level.Chapter || _currentView.Level.Id == "dojo")
            {
            int charge = _currentView.Energy / 6;
            bool frozen = _currentView.FreezeTicks > 0;
            GUI.DrawTexture(new Rect(16,48,24,24), Art02.Tex(_currentView.Partner != null ? "Chrono_Status_0_5" : "Chrono_Status_0_2"));
            GUI.Label(new Rect(44,46,310,28), (p.JamTicks > 0 ? "冻结与录制受阻" : frozen ? $"冻结 {_currentView.FreezeTicks/120f:F1}s" : $"F 冻结 {charge}%") +
                (_currentView.Partner != null ? "  双影 · V 清除" : ""), _labelStyle);
            if (_chapter != null)
            {
                GUI.Label(new Rect(width-235,112,230,26),"Tab / View   行程日志   ·   0"+(_slot+1),_labelStyle);
                int found = _chapter.Found;
                GUI.DrawTexture(new Rect(364, 48, 22, 22), Art02.Tex("Sanctum_Relics_1_0"), ScaleMode.ScaleToFit);
                GUI.Label(new Rect(390, 46, 120, 28), $"记忆 {found}/10", _labelStyle);
            }
            if (_chapter != null && Time.unscaledTime - _arrival < 1.65f)
            {
                float age = Time.unscaledTime - _arrival;
                Color saved = GUI.color;
                GUI.color = new Color(1,1,1,Mathf.Clamp01((1.65f-age)*3));
                GUI.DrawTexture(new Rect(width-246,56,224,54),_texBgPanel);
                GUI.DrawTexture(new Rect(width-242,57,52,52), Art02.Tex("Chapter_Gate_1_" + Mathf.Clamp((int)(age*10),0,5)));
                GUI.Label(new Rect(width-182,72,156,28),DistrictNames[_chapter.Index],_headerStyle);
                GUI.color = saved;
            }
            }
            int trialId = Array.IndexOf(ChapterRun.Trials,_currentView.Level.Id);
            if (trialId >= 0 && _currentView.Level.Chapter)
            {
                string progress = trialId==3 ? $"  {_currentView.EchoBounceCount}/2" :
                    trialId==4 ? $"  {_currentView.ParryCount}/3" : "";
                GUI.Label(new Rect(20,126,670,30),ChapterRun.TrialRules[trialId]+progress+(_chapter!=null?"    G / R3 离开试炼":""),_headerStyle);
            }
            else if (_chapter != null && _chapter.Extension == 2)
                GUI.Label(new Rect(20,126,510,30),_enterTrial?"出口通往试炼 · G / R3 取消":"G / R3 选择支线 · "+ChapterRun.TrialNames[_chapter.Index],_labelStyle);
            if (_currentView.Level.Id=="knight" && _currentView.Enemies.Count>0)
            {
                var knight = _currentView.Enemies[0];
                GUI.Label(new Rect(width/2-140,108,280,26),$"摆锤骑士   {knight.Hp}/{knight.MaxHp}   "+(knight.Stunned?"失衡":knight.Telegraph>0 && knight.Sweeping?"横扫":knight.Hp<=12?"双重震波":"重甲"),_headerStyle);
            }
            if (ratio > 0) GUI.DrawTexture(new Rect(432, 32, 178 * Mathf.Clamp01(ratio), 7), Art02.Tex("HUD_2_2"));
            GUI.Label(new Rect(654, 10, 110, 28), $"{_currentView.ElapsedSec + (_chapter?.Seconds ?? 0):F2} 秒", _labelStyle);
            GUI.Label(new Rect(758, 10, 142, 28), $"弹反 {_currentView.ParryCount + (_chapter?.Parries ?? 0)}   死亡 {_currentView.DeathCount + (_chapter?.Deaths ?? 0)}", _labelStyle);
            bool pause = GUI.Button(new Rect(width - 206, 9, 110, 30), "暂停 / 设置  Esc", _buttonStyle);
            bool retry = GUI.Button(new Rect(width - 88, 9, 74, 30), "重开 R", _buttonStyle);
            if (_chapter != null && !_chapter.Trial && _chapter.Extension > 0)
            {
                var phase=RadioJobs.Phase(Story,_chapter.Index);
                var contact = NearbyContact();
                if (contact != null && (phase==QuestPhase.Hidden || phase==QuestPhase.Offered))
                    GUI.Label(new Rect(20,157,400,26),"Enter / L3  接听通讯  ·  "+contact.Speaker,_headerStyle);
                else if (phase==QuestPhase.Active || phase==QuestPhase.Carrying || phase==QuestPhase.Deferred)
                    GUI.Label(new Rect(20,157,400,26),phase==QuestPhase.Carrying?"记录已取得 · 通过出口交付":
                        phase==QuestPhase.Active?"可选委托 · 找回本房记忆":"补交 · 在"+ChapterRun.RoomNames[_chapter.Index*2+1]+"找回记录",_headerStyle);
                if (_chapter.Extension==2 && !_enterTrial && _chapter.Index<4 && Mathf.Abs(p.X-_currentView.GoalWorld.X)<7*GameConstants.TileSize)
                    GUI.Label(new Rect(0,Screen.height-86,Screen.width,30),PassageRoutes[_chapter.Index]+"  →  "+DistrictNames[_chapter.Index+1],_subtitleStyle);
            }
            string tip = _currentView.Tick < _noticeUntil ? _notice : NearbyHint(p);
            if (_hintsEnabled && _currentView.Tick >= _noticeUntil && _currentView.DeathCount >= 2 && p.Alive &&
                _currentView.Level.Id == "stage-5" && p.X < 12 * GameConstants.TileSize)
                tip = $"站定按 {_keys[3]}，稍等再按 {_keys[3]}，按 {_keys[0]} 落到残影头上";
            if (_chapter!=null && _chapter.Extension==2 && !_chapter.Trial && _currentView.Tick<200 &&
                _currentView.Tick>=_noticeUntil && Story.Read("facility."+ChapterRun.Routes[_chapter.Index*2])>0)
                tip="通讯线路已恢复";
            if (p.JamTicks > 0) tip = $"时序干扰  {p.JamTicks/120f:F1}s";
            if (p.ChargeTicks >= 18)
            {
                GUI.DrawTexture(new Rect(284,40,108,5),_texBarTrack);
                GUI.DrawTexture(new Rect(284,40,108*Mathf.Clamp01(p.ChargeTicks/60f),5),p.ChargeTicks>=60?_texAmber:_texCyan);
                if (p.JamTicks==0 && _currentView.Tick>=_noticeUntil)
                    tip = p.ChargeTicks >= 60 ? "已蓄满 · 松开重击" : $"蓄力 {p.ChargeTicks * 100 / 60}%";
            }
            if (!string.IsNullOrEmpty(tip) && !_showXRay)
            {
                GUI.DrawTexture(new Rect(width / 2 - 206, 62, 412, 38), Art02.Tex("UI_Panel_1_3"));
                GUI.DrawTexture(new Rect(width / 2 - 191, 69, 24, 24), Art02.Tex("Tutorial_2_0"), ScaleMode.ScaleToFit);
                GUI.Label(new Rect(width / 2 - 159, 68, 350, 28), tip, _headerStyle);
            }
            if (_currentView.StyleCombo > 0)
                GUI.Label(new Rect(18, 62, 274, 32), $"连击  {_currentView.DynamicStyleRank}  ×{_currentView.StyleCombo}   {_currentView.StylePoints} 分", _headerStyle);
            if (!_showXRay)
            {
                DrawGateLabels(scale, width);
                if (_currentView.Tick < _strikeUntil)
                {
                    GUI.DrawTexture(new Rect(18, 94, 24, 24), Art02.Get("Combat_UI_" + _strikeIcon).texture);
                    GUI.Label(new Rect(48, 92, 238, 28), _strikeLabel, _headerStyle);
                }
            }
            GUI.matrix = previous;
            if (pause)
            {
                FlushInputs();
                _engine.SetMode(GameMode.Paused);
                _currentView = _engine.GetWorldView();
            }
            if (retry) RestartStage();
        }

        private void DrawGateLabels(float scale, float width)
        {
            var gates = _currentView.Gates;
            if (gates.Count == 0) return;
            Camera cam = _cameraRig.TargetCamera;
            float height = _currentView.Level.Height * GameConstants.TileSize;
            void Tag(float x, float y, string text, bool active)
            {
                Vector3 pos = cam.WorldToScreenPoint(WorldPresenter.WorldToUnity(x, y, height));
                float left = pos.x / scale - 22;
                float top = (Screen.height - pos.y) / scale - 27;
                if (left < 0 || left + 44 > width || top < 105) return;
                GUI.DrawTexture(new Rect(left, top, 44, 24), _texBgDark);
                GUI.Label(new Rect(left + 2, top, 42, 24), text, active ? _headerStyle : _labelStyle);
            }
            for (int i = 0; i < _currentView.Plates.Count; i++)
            {
                var plate = _currentView.Plates[i];
                string id = (i + 1).ToString();
                Tag(plate.X + plate.W / 2, plate.Y - 37, "板 " + id, plate.Pressed);
                for (int j = 0; j < gates.Count; j++)
                {
                    var gate = gates[j];
                    if (gate.PlateId != plate.Id) continue;
                    Tag(gate.X + gate.W / 2, gate.Y + gate.H - 56 - (j % 2) * 24,
                        id + (gate.Open ? " 开" : " 锁"), gate.Open);
                }
            }
        }

        private void DrawBossBar()
        {
            BossView boss = _currentView.Boss;
            if (boss == null || !boss.Active || !boss.Alive) return;

            float w = Mathf.Min(520f, Screen.width - 80f);
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - 76f, w, 58f);
            GUI.DrawTexture(box, _texBgDark);

            string status = boss.State switch
            {
                "telegraph_lance" => "长枪蓄力 · 突刺时按 " + _keys[2],
                "lance_lunge" => "突刺！",
                "telegraph_volley" => "齐射蓄力 · 迎弹斩击",
                "volley_fire" => "齐射",
                "stagger" => "失衡 · 进攻",
                _ => boss.ShieldActive ? "正面有盾 · 绕后" : "警戒"
            };
            string title = $"墨骸执行者   /   阶段 {boss.Phase}     {status}     {boss.Hp}/{boss.MaxHp}";

            GUI.Label(new Rect(box.x + 12f, box.y + 6f, box.width - 24f, 20f), title, _headerStyle);

            Rect track = new Rect(box.x + 12f, box.y + 30f, box.width - 24f, 16f);
            GUI.DrawTexture(new Rect(box.x - 50, box.y, 48, 56), Art02.Tex("HUD_3_0"), ScaleMode.ScaleToFit);
            GUI.DrawTexture(track, _texBarTrack);
            float fill = boss.MaxHp > 0 ? Mathf.Clamp01(boss.Hp / (float)boss.MaxHp) : 0f;
            Texture2D fillTex = boss.StaggerTimer > 0f ? _texAmber : Art02.Tex("HUD_3_2");
            GUI.DrawTexture(new Rect(track.x, track.y, track.width * fill, track.height), fillTex);
        }

        // Keep corners fixed in screen units, independent of the source JPEG dimensions.
        private static void DrawFrame(Rect box, string id)
        {
            var texture = Art02.Tex(id);
            const float edge = 18f;
            for (int y = 0; y < 3; y++)
            for (int x = 0; x < 3; x++)
            {
                float px = x == 0 ? box.x : x == 1 ? box.x + edge : box.xMax - edge;
                float py = y == 0 ? box.y : y == 1 ? box.y + edge : box.yMax - edge;
                var dst = new Rect(px, py, x == 1 ? box.width - edge * 2 : edge, y == 1 ? box.height - edge * 2 : edge);
                var uv = new Rect(x == 0 ? 0 : x == 1 ? .22f : .78f, y == 0 ? .78f : y == 1 ? .22f : 0,
                    x == 1 ? .56f : .22f, y == 1 ? .56f : .22f);
                GUI.DrawTextureWithTexCoords(dst, texture, uv);
            }
        }

        private void DrawPauseOverlay()
        {
            Rect box = new Rect((Screen.width - 456f) * 0.5f, (Screen.height - 514f) * 0.5f, 456f, 514f);
            DrawFrame(box, "UI_Panel_1_1");
            GUILayout.BeginArea(new Rect(box.x + 20f, box.y + 18f, box.width - 40f, box.height - 36f));

            GUILayout.Label("时序暂停   /   设置", _headerStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 4; i++)
                if (GUILayout.Button(_binding == i ? "按新键" : _actions[i] + " " + _keys[i], _buttonStyle, GUILayout.Height(27))) _binding = i;
            GUILayout.EndHorizontal();
            GUILayout.Label("下＋跳跃穿平台 · F/G/V 保留 · 手柄 A 跳 B 冲 X 斩 Y 残影", _monoStyle);
            if (GUILayout.Button(_presenter.ReduceFlash ? "减少闪光   开" : "减少闪光   关", _buttonStyle, GUILayout.Height(28)))
            {
                _presenter.ReduceFlash = !_presenter.ReduceFlash;
                PlayerPrefs.SetInt("CE.Flash", _presenter.ReduceFlash ? 1 : 0);
            }
            if (GUILayout.Button("回检查点  [Backspace]  ·  计一次死亡", _buttonStyle, GUILayout.Height(28))) RetryCheckpoint();
            GUILayout.Space(12f);
            GUILayout.Label($"音乐   {Mathf.RoundToInt(_audio.MusicLevel * 100)}%", _labelStyle);
            float music = GUILayout.HorizontalSlider(_audio.MusicLevel, 0f, 1f);
            if (!Mathf.Approximately(music, _audio.MusicLevel))
            {
                _audio.MusicLevel = music;
                PlayerPrefs.SetFloat("CE.Music", music);
            }
            GUILayout.Label($"总音量   {Mathf.RoundToInt(_audio.Volume * 100)}%", _labelStyle);
            float volume = GUILayout.HorizontalSlider(_audio.Volume, 0f, 1f);
            if (!Mathf.Approximately(volume, _audio.Volume))
            {
                _audio.Volume = volume;
                _saveData.Volume = volume;
                _volumeDirty = true;
            }
            if (_volumeDirty && Event.current.rawType == EventType.MouseUp) SaveVolume();
            if (GUILayout.Button(_audio.Muted ? "恢复声音  [M]" : "静音  [M]", _buttonStyle, GUILayout.Height(28f))) ToggleMute();
            if (GUILayout.Button(_hintsEnabled ? "教学提示   开" : "教学提示   关", _buttonStyle, GUILayout.Height(28f)))
            {
                _hintsEnabled = !_hintsEnabled;
                PlayerPrefs.SetInt(HintKey, _hintsEnabled ? 1 : 0);
            }
            if (GUILayout.Button(_cameraRig.ShakeEnabled ? "镜头震动   开" : "镜头震动   关", _buttonStyle, GUILayout.Height(28f)))
            {
                _cameraRig.ShakeEnabled = !_cameraRig.ShakeEnabled;
                PlayerPrefs.SetInt(ShakeKey, _cameraRig.ShakeEnabled ? 1 : 0);
            }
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
            DrawFrame(box, "UI_Panel_1_2");
            GUILayout.BeginArea(new Rect(box.x + 22f, box.y + 18f, box.width - 44f, box.height - 36f));

            if (_chapter != null)
            {
                GUILayout.Label("第一章完成 · 逆钟之城", _headerStyle);
                GUILayout.Label($"五区总用时  {_chapter.Seconds + _currentView.ElapsedSec:F2} 秒", _subtitleStyle);
                GUILayout.Label($"死亡  {_chapter.Deaths + _currentView.DeathCount}    弹反  {_chapter.Parries + _currentView.ParryCount}", _labelStyle);
                GUILayout.Label($"残影弹跳  {_chapter.Bounces + _currentView.EchoBounceCount}    风格分  {_chapter.Style + _currentView.StylePoints}", _labelStyle);
                int completed=0;
                for(int i=0;i<5;i++) if (RadioJobs.Phase(Story,i)==QuestPhase.Complete) completed++;
                GUILayout.Label($"通讯委托  {completed} / 5",_labelStyle);
                GUILayout.Label($"记忆齿轮  {_chapter.Found} / 10    试炼印记  {Convert.ToString(_chapter.Seals,2).Replace("0","").Length} / 5", _labelStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("存档与区域回溯", _accentButtonStyle, GUILayout.Height(34))) { ReturnToTitle(); OpenSlots(); }
                if (GUILayout.Button("返回标题", _buttonStyle, GUILayout.Height(34))) ReturnToTitle();
                GUILayout.EndArea();
                return;
            }
            GUILayout.Label("STAGE CLEAR // 时序同步完成", _headerStyle);
            GUILayout.Label(_currentView.Level != null ? _currentView.Level.Name : string.Empty, _subtitleStyle);
            GUILayout.Space(10f);

            GUILayout.Label("评级 RANK:  " + _currentView.Rank + (_lastClearWasNewBest ? "   ★ NEW BEST!" : string.Empty), _headerStyle);
            GUILayout.Label("通关时间:  " + _currentView.ElapsedSec.ToString("F2") + "s  (目标 " + (_currentView.Level != null ? _currentView.Level.ParTimeSec.ToString("F0") : "0") + "s)", _labelStyle);
            GUILayout.Label("死亡次数:  " + _currentView.DeathCount + "   |   弹反次数:  " + _currentView.ParryCount + "   |   残影弹跳:  " + _currentView.EchoBounceCount, _labelStyle);

            GUILayout.Label($"最高连击  ×{_currentView.PeakStyleCombo}    风格分  {_currentView.StylePoints}", _labelStyle);
            if (_previousBest > 0)
                GUILayout.Label($"相较此前最佳  {_currentView.ElapsedSec - _previousBest:+0.00;-0.00;0.00} 秒", _labelStyle);
            if (_levelOrigin == "builtin" && _currentView.Challenge != ChallengeModifier.Standard)
                GUILayout.Label("挑战成绩不计入标准纪录", _monoStyle);
            if (_levelOrigin == "builtin" && _selectedStageIndex == BuiltinLevels.BuiltinStages.Count - 1)
                GUILayout.Label("时序试炼完成 · 返回标题可挑战其他模式", _headerStyle);
            if (_levelOrigin == "custom" || _levelOrigin == "editor")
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
            SaveVolume();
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
