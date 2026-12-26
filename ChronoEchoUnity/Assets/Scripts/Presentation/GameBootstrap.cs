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
        private float _bossBarGhostRatio = 1f;
        private float _bossBarLastFill = 1f;
        private string _bossBarLastId;
        private float _bossBarHoldTimer;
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
            LoadAllKeyBindings();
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
            _crossing = false;
            _talk = null;
            _arrival = Time.unscaledTime;
            _enterTrial = _archiveOpen = _loggedMemory = false;
            FlushInputs();
            _binding = -1;
            _keybindOpen = false;
            _titlePage = TitleMenuPage.Main;
            _clearHandled = false;
            _noticeUntil = _strikeUntil = 0;
            _previousBest = 0;
            _audio.StopVoices();
            _lastClearWasNewBest = false;
            _lastDeterminismReport = null;

            _engine.GetWorld().Challenge = _selectedChallenge;
            if (!_module && _chapter != null && _levelOrigin == "chapter" && level.Chapter)
            {
                if (!OldCity.Side(level.Id)) level = ChapterPath.Connect(level);
                if (!_chapter.Trial) Roads.AddLedges(level);
            }
            bool pro=ProEdition && !_module && _chapter!=null && !_chapter.Trial && level.Id!="prologue-home";
            if(pro) GameWorld.Reinforce(level);
            _presenter.ClearPulse();
            if(pro) _presenter.LoadPulse();
            _engine.GetWorld().Pro=pro;
            _engine.LoadLevel(level, GameMode.Playing);
            _engine.GetWorld().CityExitBlocked=false;
            _transit=0; _landed=false; _swing=false; _bossAt=-10;
            RestoreRoad(_resumeRoad);
            _engine.GetWorld().ReadyPro(!OnRoad || Roads.TravelHp==0);
            _resumeRoad=false;
            SyncRing();
            _currentView = _engine.GetWorldView();
            _presenter.ResetVisuals();
            _presenter.Present(_currentView, 0f, 0f, Array.Empty<GameEvent>(), _cameraRig);
            _cameraRig.SnapTo(_currentView);

            if (FireStory(StorySignal.Enter)) SaveChapter();
            BeginRoomScene();
        }

        public void RestartStage()
        {
            CloseStoryUI();
            if (_engine == null) return;
            FlushInputs();
            _binding = -1;
            _keybindOpen = false;
            _titlePage = TitleMenuPage.Main;
            _clearHandled = false;
            _noticeUntil = _strikeUntil = 0;
            _previousBest = 0;
            _audio.StopVoices();
            _lastClearWasNewBest = false;
            _loggedMemory = false;
            _engine.Restart();
            RestoreRoad(false);
            _engine.GetWorld().ReadyPro(!OnRoad || Roads.TravelHp==0);
            SyncRing();
            _currentView = _engine.GetWorldView();
            _presenter.ResetVisuals();
            _presenter.Present(_currentView, 0f, 0f, Array.Empty<GameEvent>(), _cameraRig);
            _cameraRig.SnapTo(_currentView);
        }

        public void ReturnToTitle()
        {
            if (_module) { Application.Quit(); return; }
            CloseStoryUI();
            _save=null;
            RefreshSlots();
            _chapter = null;

            _talk = null;
            _crossing = false;
            if (_engine == null) return;
            FlushInputs();
            _binding = -1;
            _keybindOpen = false;
            _titlePage = TitleMenuPage.Main;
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
            if (!hasFocus && !_routeCheck && !_checkingRoads)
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
            if (pauseStatus && !_routeCheck && !_checkingRoads)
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

            if (_inspectAtlas != null) return;
            if (_transit>0) { Ride(); return; }
            if (_crossing)
            {
                _walkTime += Mathf.Min(.05f, Time.unscaledDeltaTime);
                _crossing = _presenter.WalkAcross(_cameraRig.TargetCamera, _walkTime);
                if (_routeCheck && _crossing && _walkTime >= .26f && _walkTime-Time.unscaledDeltaTime < .26f)
                    ScreenCapture.CaptureScreenshot("road-"+Room+".png");
                return;
            }
            if (_scene.Playing) { UpdateRoomScene(); return; }
            if (_talk==null && UpdateBook()) return;
            if (_talk==null && (WalkUse() || CityInput())) return;
            if (UpdateConversation()) return;
            PollHotkeys();
            if (_crossing || _slotsOpen || _scene.Playing) return;
            if (_currentView.Mode != GameMode.Paused) SaveVolume();
            PollGameplayInputs();
            var pw=_engine.GetWorld();
            if(pw.Pro && _currentView.Mode==GameMode.Playing)
            {
                if(KeyDown(_keys[KeySkill1])) pw.CastRequest=1;
                if(KeyDown(_keys[KeySkill2])) pw.CastRequest=2;
                if(KeyDown(_keys[KeySkill3])) pw.CastRequest=3;
                if(KeyDown(_keys[KeySkill4])) pw.CastRequest=4;
            }
            if (_checkingRoads)
            {
                _heldMoveX=_roadDirection;
                _heldMoveY=_roadDrop ? 1 : 0;
                _heldJump=_roadDirection<0 && !_roadDrop;
                if (_roadJump || _roadDrop) { _pendingJump=true; }
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
            bool checkpointRetry = _retry;
            EngineTickResult tickRes = _duel ? _engine.Tick(.05,DuelInput) : _routeCheck ? _engine.Tick(_module ? dt : .05,RouteInput) : _engine.Tick(dt, ConsumeInputForTick);
            _lastAlpha = tickRes.Alpha;
            SyncRing();
            bool wasDead = _currentView.Player != null && !_currentView.Player.Alive;
            _currentView = _engine.GetWorldView();
            if ((wasDead && _currentView.Player.Alive) || (checkpointRetry && !_retry))
            {
                _cameraRig.SnapTo(_currentView);
                _presenter.ResetVisuals();
                _audio.PlayRespawn();
                _noticeUntil = _strikeUntil = 0;
            }
            TrackGrid();
            RingStrike();
            _audio.UpdateMusic(_currentView);

            if (tickRes.Events != null && tickRes.Events.Count > 0)
            {
                for (int i = 0; i < tickRes.Events.Count; i++)
                {
                    _audio.PlayEvent(tickRes.Events[i]);
                    ShowFeedback(tickRes.Events[i]);
                    var kind=tickRes.Events[i].Type;
                    if (OnRoad && (kind==GameEventType.Checkpoint || kind==GameEventType.EnemyDie)) SaveChapter();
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
                    if (!_module && !_routeCheck) PlayerPrefs.SetInt(MemoryKey, PlayerPrefs.GetInt(MemoryKey,0) | (1<<memory));
                    PlayerPrefs.Save();
                    _notice = "记忆入藏 · " + (memory==Records.Length-1 && !ChapterRun.ArchiveComplete(PlayerPrefs.GetInt(MemoryKey,0))
                        ? "残缺的末页" : Records[memory].Split('｜')[0]);
                    _noticeUntil = _currentView.Tick + 240;
                }
            }
            if (OnRoad && !_currentView.Cleared && TryRoadExit()) return;
            if (_module && _currentView.Cleared && !_clearHandled && Campaign && _chapter.Extension==2 && _chapter.Index<4 && !_landed)
            {
                _transit=.001f;
                FlushInputs();
                return;
            }
            if (_currentView.Cleared && !_clearHandled)
            {
                int trial = Array.IndexOf(ChapterRun.Trials,_currentView.Level.Id);
                if (!_module && trial >= 0 && _currentView.Level.Chapter)
                {
                    PlayerPrefs.SetInt(SealKey, PlayerPrefs.GetInt(SealKey,0) | (1<<trial));
                    string key = TrialTimeKey(trial);
                    float previous = PlayerPrefs.GetFloat(key,float.MaxValue);
                    if (_currentView.ElapsedSec < previous) PlayerPrefs.SetFloat(key,_currentView.ElapsedSec);
                    PlayerPrefs.Save();
                }
                if (!OnRoad || !Roads.Get(Room).Cleared) FireStory(StorySignal.Exit);
                if (OnRoad)
                {
                    RecordRoad();
                    Roads.CityEntry=0;
                    Roads.FromEast = Roads.Upper = false;
                    Roads.TravelHp = 0;
                }
                if (!_module && Campaign && Room=="prologue-home") { SaveChapter(); BeginPassage(); return; }
                if (!_module && _chapter != null && _chapter.Advance(_currentView,_enterTrial))
                {
                    if (!_chapter.Trial && _save!=null)
                    {
                        Roads.FromEast=Roads.Upper=false;
                        Roads.TravelHp=Roads.Get(_chapter.RoomId).Cleared ? _currentView.Player.Hp : 0;
                    }
                    SaveChapter();
                    BeginPassage();
                    return;
                }
                if (!_module && _chapter != null) { _save.Current.Finished=true; SaveChapter(); }
                HandleStageCleared(_currentView);
            }

            _presenter.Present(_currentView, _lastAlpha, dt, tickRes.Events, _cameraRig);
            _presenter.ShowPulse(_engine.GetWorld(),_currentView,_audio.Muted?0:_audio.Volume);
            _presenter.RenderPortals(_currentView, OnRoad ? Roads : null, OnRoad && PumpReady);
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

            // Release the automated down+jump chord only after a physics step reads both.
            if (_checkingRoads) _roadJump=_roadDrop=false;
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
            if (_keybindOpen)
            {
                if (KeyDown(Key.Escape)) _keybindOpen = false;
                return;
            }
            if (_currentView.Mode == GameMode.Title)
            {
                if (KeyDown(Key.K)) { _keybindOpen = true; return; }
                if (_titlePage != TitleMenuPage.Main)
                {
                    if (KeyDown(Key.Escape)) { _titlePage = TitleMenuPage.Main; return; }
                    if (_titlePage == TitleMenuPage.Modes)
                    {
                        int d = GetPressedStageDigit();
                        if (d >= 1 && d <= BuiltinLevels.BuiltinStages.Count) { _selectedStageIndex = d - 1; return; }
                        if (WasConfirmPressed() || KeyDown(Key.P)) { StartSelectedBuiltinStage(); return; }
                        if (KeyDown(Key.T)) { StartTraining(); return; }
                        if (KeyDown(Key.Y)) { _levelOrigin = "training"; StartLevelInternal(BuiltinLevels.HuntYard()); return; }
                    }
                    return;
                }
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
            if (!_module && _chapter != null && _currentView.Mode == GameMode.Playing && _currentView.Player.Alive &&
                (KeyDown(Key.G) || Gamepad.current?.rightStickButton.wasPressedThisFrame == true))
            {
                if (_chapter.Trial && _chapter.LeaveTrial())
                {
                    if (!_chapter.Trial && _save!=null)
                    {
                        Roads.FromEast=Roads.Upper=false;
                        Roads.TravelHp=Roads.Get(_chapter.RoomId).Cleared ? _currentView.Player.Hp : 0;
                    }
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
            if (KeyDown(Key.F1))
            {
                _skillsGuideOpen = !_skillsGuideOpen;
                if (_skillsGuideOpen) _keybindOpen = false;
                FlushInputs();
                return;
            }
            if (_skillsGuideOpen && KeyDown(Key.Escape))
            {
                _skillsGuideOpen = false;
                FlushInputs();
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
                if (KeyDown(Key.Y)) { _levelOrigin="training"; StartLevelInternal(BuiltinLevels.HuntYard()); return; }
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
            _heldMoveX = Mathf.Clamp(move.x + (Held(_keys[KeyRight]) || Held(Key.RightArrow) ? 1 : 0)
                - (Held(_keys[KeyLeft]) || Held(Key.LeftArrow) ? 1 : 0), -1, 1);
            _heldMoveY = Mathf.Clamp(-move.y + (Held(_keys[KeyDownAct]) || Held(Key.DownArrow) ? 1 : 0)
                - (Held(_keys[KeyUp]) || Held(Key.UpArrow) ? 1 : 0), -1, 1);
            _heldJump = Held(_keys[KeyJump]) || pad?.buttonSouth.isPressed == true;
            _pendingJump |= Down(_keys[KeyJump]) || pad?.buttonSouth.wasPressedThisFrame == true;
            _pendingDash |= Down(_keys[KeyDash]) || pad?.buttonEast.wasPressedThisFrame == true;
            _pendingSlash |= Down(_keys[KeySlash]) || pad?.buttonWest.wasPressedThisFrame == true ||
                click;
            _pendingFreeze |= Down(_keys[KeyFreeze]) || pad?.rightShoulder.wasPressedThisFrame == true;
            _pendingCancel |= Down(_keys[KeyCancelEcho]) || pad?.leftShoulder.wasPressedThisFrame == true;
            _pendingEcho |= Down(_keys[KeyEcho]) || pad?.buttonNorth.wasPressedThisFrame == true;
        }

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

        private static bool WasF2Pressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F2);
#endif
        }

        private bool WasMutePressed() => KeyDown(_keys[KeyMute]);

        private bool WasRestartPressed() => KeyDown(_keys[KeyRestart]);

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
            "泵工手记｜东渠三号泵房值班记，老陈代笔。昨夜 23:58 收火铃刚落，暗渠水位又往上爬了三格。今早我跟老沈当年教的法子拧开排淤口，流出来的既不是上游新雪水，也不是雨水，还是三年前停摆那晚蓄在死槽里的旧水——连水里漂着的那半只木屐，这已经是第七回从我眼皮底下飘过去了。城钟司贴了封条不让动三号暗阀。封吧，等堤外那堵墙压不住了，看封条挡不挡得住水。",
            "屋脊来信｜夹在东环邮包夹层里的退信，收件人：中环白昼回廊抄录室·小满。“小满，东渠的雨看着一直没停，其实只是深谷里散不掉的青雾。昨天 23:59 征拍刚过，我蹲在湿瓦上啃郑嫂给的麦饼，发现自己把前天给你挑的蓝铜发卡塞进哪只口袋又忘了一半。别信上面公告说东环闹瘟疫，这里的人都在好好干活，只是灶上的水怎么也烧不开。等这趟急件送完，我攒够两张免拍通行券，一定上中环请你吃碗滚烫的面。”——背面铅笔补记：中环关口已封，原袋退回。",
            "借阅卡｜东环时序档案馆《总主轴疲劳测绘卷》借阅登记卡。【三年前·春】借阅人：顾明（字迹清瘦工整，横平竖直）。批注：申请调阅中环四号医用阻尼舱耗铜细则。【一年前·秋】归还人：顾明（笔画起落发虚，末笔拖出明显锯齿颤痕）。【十四天前】复借人：顾明（签名几近扭曲，按有一枚深蓝指印）。批注：主轴余期三十日。——图书管理员页脚铅笔小字：“顾主任自从三年前替家属连顶过数月三倍代拍，左手就再也没稳过。真可怜，每次来借书都把左手揣在兜里。”",
            "校钟规程｜城钟司校准署《东环子钟日常校对规程（节选）》。一、每日 23:58 鸣收火铃，23:59 启征拍，00:00 闭阀。凡持《免拍豁免印》者自动免除，差额按户籍簿顺延摊派至东环各坊。二、子钟双生锁板仅供双人核签，严禁单人以便携回响匣同时压合两板——若出现同源双轨强共振，子钟相位差将被自动归零，并向中央母钟发出“允许远程并网”的预热回波。三、如遇主轴自锁，切勿强行击毁执鸣机偶。——第三条整行被人用黑色钢笔重重划掉，墨迹尚未完全发旧。",
            "铸钟账簿｜东环巨型铸造厂七号高炉月度投料单（签核：城钟司驻厂监理）。十一月初三，白班：旧铜锭入炉四百二十斤，铸成引水阀舌十二件，余渣十八斤。正常。十一月初四，夜班：高炉同频豁免全开，旧铜锭入炉——零斤。成品出炉：滞留钟舌一枚，实收东环全区零点加征余量 60,000 分钟（折合每户补扣三倍清醒拍）。备注：成品不留东环，明晨装车经断裂星轨急调上城三号暗库。——页角有一行极轻的焦炭字：“他们说库里没铜了。那我们这三年炼出来的钟舌，全喂了鬼吗？”",
            "骑士遗言｜贴在三号泄压闸内侧钢板上的油污便条，字迹粗重。三年前主炉爆管那晚，老李头他们十一个加上刚满十四岁的阿铁，抢在我前头把总阀合上了。我把他们十二个塞进厂里剩下的工用阻尼舱，舱盖一扣，管子里的铜就一天不能断。上面说等风头过了派医生下来退频转院。我把三年攒的时券全托送信的小子递上去了，一封回信也没有。我知道我守着这根管子，全东环都在骂我疯了。骂吧。只要门后那十二盏蓝灯还亮着，谁过来动红漆管，我就拿摆锤跟谁拼命。——周衡。",
            "断轨报告｜东环高空磁浮星轨段事故勘察摘要（三年前停运前最后一份班次表）。05:58，四号货运专列自铸造厂吊笼满载高纯时铜发车，目的地并非中环修堤队，而是直发北崖高空无人索道。05:59，东堤上游冰坝崩裂，二级结构钳位强行启动，悬臂梁在半空锁死断裂。站台里滞留的旧日律频印记偶尔还会映出当年等车下班的矿工影子。勘察员附记：断裂车厢里散落着十余箱谷外海港商盟运来的陈年霉面粉——箱身贴纸写着“人道主义防灾援粮”，底下压着的收据却是“一折抵扣高纯时铜芯”。",
            "镜背刻字｜刻在镜背密道第三面抛光铜板背面的细窄凹痕，下刀角度恰好是老修表匠常用的十五度斜刃。“小迟，你要是真走到这儿，说明我留给你的双轨匣子已经顺手了。记住两件事：第一，影子永远只能重复你三秒前干过的事，破不了前面那道硬盾，最后那一刀得你自己递出去；第二，档案馆里那个姓顾的小子心肠不坏，只是太信纸上的死数。城里真要倒了，单靠砸烂一座子钟救不了东堤——往中环底下找，我替你们留了半条没写进公开账本的路。”——落款处刻着半截缺了小指的粗拙手印。",
            "守门人誓词｜机械圣堂入口铜碑铭文，下半段被激光高温补刻了三年前的紧急执行日志：【初代铭文】东环执鸣 ARCHON-0 奉全城《一分租约》之托，守护东环律频稳态。【三年前 05:59:12 异常日志】检测到钟枢议会发来未获东环代表复签之《强制清欠倒抽令》。若开放远程并网，东环低洼区将立即遭受毁灭性过载。【05:59:14 自主裁决】依据初代安全底线条款，本机切断上城远程接管通道并死锁主轴。警告任何后来持匣者：击毁本机并校准主轴，将立刻把东环交回中央母钟清欠网。",
            "末页｜拼齐东环十枚记忆铜片后，褪色药水显影出完整的两段亲笔手记：“小迟：五年前陆振霆查出我在偷抄三号暗库底账，把我秘密押往深渊时井。临行前我用你最熟的十五度斜凿法，在编号 C-07 的校准齿背面刻下了中环地下稳压旁路的三位解锁码，托陶老栓混进大修箱塞进了 ARCHON-0 胸腔里——我不怕别人抢走它，因为全城只有跟着我学过凿铜的你，一眼就能认出那道斜口笔锋。至于顾明……他当年刚进档案馆时曾帮我偷偷藏过半本账。三年前东桥塌了以后，他变了，大概是把命全押在病房里的孩子身上了。你要是在中环撞见他，别跟他吵大道理，把陆振霆藏在三号暗库里的实账摔在他桌上。他只要眼睛还没瞎，就会自己算明白。锅水总有一天会滚开的。替师父多吃两张郑嫂的热饼。——老沈，五年前绝笔。”"
        };
        private const string Fragment="残缺的末页｜“……五年前我被押进深渊时井前，偷偷托老陶把 C-07 塞进了东环执鸣的检修槽里。……[大段字迹被律雾水渍洇糊，需集齐东环全部十枚记忆铜片方可补全拼读]……小迟，如果有一天十枚铜片合拢，别恨顾明太久，也别替他原谅自己。指针走到 06:00 那天，替我去看看锅里的水是不是真的滚开了。”";
        private Vector2 _recordScroll;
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
            _recordScroll=GUILayout.BeginScrollView(_recordScroll,GUILayout.Width(708),GUILayout.Height(220));
            for(int i=2*_page;i<2*_page+2;i++)
            {
                bool unlocked = (records & (1<<i))!=0;
                bool partial = i==Records.Length-1 && !ChapterRun.ArchiveComplete(records);
                string[] item = (partial?Fragment:Records[i]).Split('｜');
                GUILayout.Label($"记录 {i+1:00}   "+(unlocked?item[0]:"尚未找回"),_headerStyle);
                GUILayout.Label(unlocked?item[1]:"在本区上层寻找封板，击碎后靠近宝匣。",new GUIStyle(_labelStyle){wordWrap=true,fontSize=16},GUILayout.Width(670));
            }
            GUILayout.EndScrollView();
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
        private bool _crossing;
        private float _walkTime;
        private static readonly string[] PassageRoutes = {
            "沿屋脊下到藏书井", "顺着摆轴下降到铸造层",
            "乘吊台升上高架", "穿过镜廊，踏上圣堂石阶"
        };

        private void BeginPassage(bool left=false, bool upper=false)
        {
            FlushInputs();
            var next = _chapter.BuildRoom();
            _presenter.KeepWestBank(_currentView.Level, next, _cameraRig.TargetCamera,left,upper);
            StartLevelInternal(next);
            _walkTime = 0;
            _crossing = _presenter.StartWalk(_currentView, _cameraRig.TargetCamera);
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

            if (_inspectAtlas != null) { DrawEnemySheets(); return; }
            if (_transit>0) { DrawRide(); return; }
            if (_slotsOpen || _journal) { DrawBook(); return; }
            if (_scene.Playing) { DrawRoomScene(); return; }
            if (_crossing) return;
            if (_saveFailed && _chapter!=null)
                GUI.Label(new Rect(20,Screen.height-44,520,30),"自动保存失败 · 请检查存储空间并从日志重试",_headerStyle);
            DrawRing();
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
                    DrawCity();
                    DrawPuzzleOverlay();
                    DrawPro();
                }

                if (_skillsGuideOpen)
                {
                    DrawSkillsGuideModal();
                }
                else if (mode == GameMode.Paused)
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
            DrawTitleBackdrop();

            int viewKey = _skillsGuideOpen ? 6 : _keybindOpen ? 5 : _archiveOpen ? 4 : (int)_titlePage + 1;
            float fade = BeginMenuFade(viewKey);
            Color savedColor = GUI.color;
            GUI.color = new Color(savedColor.r, savedColor.g, savedColor.b, savedColor.a * fade);

            if (_skillsGuideOpen)
            {
                DrawSkillsGuideModal();
                GUI.color = savedColor;
                return;
            }

            if (_keybindOpen)
            {
                DrawKeybindsModal();
                GUI.color = savedColor;
                return;
            }

            if (_archiveOpen)
            {
                const float aw = 1120f;
                const float ah = 540f;
                float ascale = Mathf.Min(1.5f, Screen.width / (aw + 28f), Screen.height / (ah + 28f));
                Matrix4x4 prev = GUI.matrix;
                GUI.matrix = Matrix4x4.identity;
                GUIUtility.ScaleAroundPivot(new Vector2(ascale, ascale), new Vector2(Screen.width, Screen.height) * 0.5f);
                Rect abox = new Rect((Screen.width - aw) * 0.5f, (Screen.height - ah) * 0.5f, aw, ah);
                GUI.DrawTexture(abox, _texGlassPanel);
                DrawFrame(abox, "UI_Panel_1_1");
                GUILayout.BeginArea(new Rect(abox.x + 22f, abox.y + 18f, abox.width - 44f, abox.height - 34f));
                DrawArchive();
                GUILayout.EndArea();
                GUI.matrix = prev;
                GUI.color = savedColor;
                return;
            }

            if (_titlePage == TitleMenuPage.Modes)
            {
                DrawModesSubmenu();
                GUI.color = savedColor;
                return;
            }

            if (_titlePage == TitleMenuPage.Settings)
            {
                DrawSettingsSubmenu();
                GUI.color = savedColor;
                return;
            }

            DrawCleanMainMenu();
            GUI.color = savedColor;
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
            if (p.EchoState == EchoState.Recording)
            {
                DrawEchoRecordingVignette(p);
            }
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 630f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            GUI.DrawTexture(new Rect(0, 0, width, 48), _texBgDark);
            GUI.Label(new Rect(14, 10, 145, 28), Room=="prologue-home"?"序章 · 东渠阁楼":Room=="stage-4"?"东环执鸣":_chapter==null?_currentView.Level.Name:$"{_chapter.Index+1}/{_chapter.Count}  {_currentView.Level.Name}", _headerStyle);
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
            if (_chapter != null && Room!="prologue-home" && Time.unscaledTime - _arrival < 1.65f)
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
                GUI.Label(new Rect(20,126,670,30),ChapterRun.TrialRules[trialId]+progress+(!_module && _chapter!=null?"    G / R3 离开试炼":""),_headerStyle);
            }
            else if (!_module && _chapter != null && _chapter.Extension == 2)
                GUI.Label(new Rect(20,126,510,30),_enterTrial?"出口通往试炼 · G / R3 取消":"G / R3 选择支线 · "+ChapterRun.TrialNames[_chapter.Index],_labelStyle);
            if (ratio > 0) GUI.DrawTexture(new Rect(432, 32, 178 * Mathf.Clamp01(ratio), 7), Art02.Tex("HUD_2_2"));
            GUI.Label(new Rect(654, 10, 110, 28), $"{_currentView.ElapsedSec + (_chapter?.Seconds ?? 0):F2} 秒", _labelStyle);
            GUI.Label(new Rect(758, 10, 142, 28), $"弹反 {_currentView.ParryCount + (_chapter?.Parries ?? 0)}   死亡 {_currentView.DeathCount + (_chapter?.Deaths ?? 0)}", _labelStyle);
            bool pause = GUI.Button(new Rect(width - 206, 9, 110, 30), "暂停 / 设置  Esc", _buttonStyle);
            bool retry = GUI.Button(new Rect(width - 88, 9, 74, 30), "重开 R", _buttonStyle);
            if (_chapter != null && !_chapter.Trial && _chapter.Extension > 0)
            {
                if (_chapter.Extension==2 && !_enterTrial && _chapter.Index<4 && Mathf.Abs(p.X-_currentView.GoalWorld.X)<7*GameConstants.TileSize)
                    GUI.Label(new Rect(0,Screen.height-86,Screen.width,30),PassageRoutes[_chapter.Index]+"  →  "+DistrictNames[_chapter.Index+1],_subtitleStyle);
            }
            string tip = _currentView.Tick < _noticeUntil ? _notice : NearbyHint(p);
            if (OnRoad && _currentView.Tick >= _noticeUntil) tip = RoadHint() ?? tip;
            if (_hintsEnabled && _currentView.Tick >= _noticeUntil && _currentView.DeathCount >= 2 && p.Alive &&
                _currentView.Level.Id == "stage-5" && p.X < 12 * GameConstants.TileSize)
                tip = $"站定按 {_keys[3]}，稍等再按 {_keys[3]}，按 {_keys[0]} 落到残影头上";
            if (!_module && _chapter!=null && _chapter.Extension==2 && !_chapter.Trial && _currentView.Tick<200 &&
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

        private void DrawEchoRecordingVignette(PlayerView p)
        {
            if (_presenter != null && _presenter.ReduceFlash) return;
            float pulse = 0.20f + 0.12f * Mathf.Sin(Time.unscaledTime * 8.5f);
            float sw = Screen.width, sh = Screen.height;
            Color prev = GUI.color;

            // Crisp outer cyan chrono-film edge frame
            GUI.color = new Color(0.18f, 0.92f, 1.0f, pulse);
            const float edge = 5f;
            GUI.DrawTexture(new Rect(0f, 0f, sw, edge), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, sh - edge, sw, edge), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, edge, edge, sh - edge * 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(sw - edge, edge, edge, sh - edge * 2f), Texture2D.whiteTexture);

            // Soft inner cyan glow halo
            GUI.color = new Color(0.12f, 0.80f, 0.96f, pulse * 0.35f);
            const float halo = 14f;
            GUI.DrawTexture(new Rect(edge, edge, sw - edge * 2f, halo), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(edge, sh - edge - halo, sw - edge * 2f, halo), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(edge, edge + halo, halo, sh - (edge + halo) * 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(sw - edge - halo, edge + halo, halo, sh - (edge + halo) * 2f), Texture2D.whiteTexture);

            // Subtle bottom-left recording badge
            float recSec = p.EchoRecordTicks * GameConstants.FixedDtF;
            GUI.color = new Color(0.04f, 0.10f, 0.16f, 0.78f);
            Rect badge = new Rect(16f, sh - 36f, 186f, 24f);
            GUI.DrawTexture(badge, Texture2D.whiteTexture);
            GUI.color = new Color(0.35f, 0.96f, 1.0f, 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 10f));
            GUI.Label(new Rect(badge.x + 8f, badge.y + 2f, badge.width - 12f, 20f), $"● REC  残影录制  {recSec:F1}s", _monoStyle);
            GUI.color = prev;
        }

        private void DrawBossBar()
        {
            BossView boss = _currentView.Boss;
            bool archonAlive = boss != null && boss.Active && boss.Alive;
            EnemyView knight = (!archonAlive && _currentView.Level != null && _currentView.Level.Id == "knight" &&
                _currentView.Enemies.Count > 0 && _currentView.Enemies[0].Alive) ? _currentView.Enemies[0] : null;
            if (!archonAlive && knight == null)
            {
                _bossBarLastId = null;
                return;
            }

            string barId;
            string title;
            float fill;
            bool staggered;

            if (archonAlive)
            {
                barId = "archon:" + boss.Id;
                string status = boss.State switch
                {
                    "telegraph_lance" => "长枪蓄力 · 突刺时按 " + KeyLabel(_keys[KeySlash]),
                    "lance_lunge" => "长枪突刺！",
                    "telegraph_volley" => "齐射蓄力 · 迎弹斩击",
                    "volley_fire" => "时序齐射！",
                    "telegraph_blink" => "瞬步交叉斩 · 蓄力",
                    "blink_strike" => "瞬步交叉斩！",
                    "telegraph_orbital" => "星轨齐落 · 蓄力",
                    "orbital_barrage" => "星轨弹幕！",
                    "telegraph_spiral" => "螺旋时序新星 · 蓄力",
                    "spiral_nova" => "螺旋新星！",
                    "telegraph_tri_thrust" => "三连雷霆枪 · 准备弹反",
                    "tri_thrust" => "三连突刺！",
                    "telegraph_sweep" => "圣堂横扫光束 · 跳避",
                    "sweep_beam" => "时序激光横扫！",
                    "telegraph_mirage" => "幻影合围 · 蓄力",
                    "mirage_converge" => "幻影齐聚斩！",
                    "stagger" => "失衡 · 全力进攻！",
                    _ => boss.ShieldActive ? "正面有盾 · 绕后或弹反" : "警戒"
                };
                title = $"墨骸执行者 ARCHON-0   /   阶段 {boss.Phase}     {status}     {boss.Hp}/{boss.MaxHp}";
                fill = boss.MaxHp > 0 ? Mathf.Clamp01(boss.Hp / (float)boss.MaxHp) : 0f;
                staggered = boss.StaggerTimer > 0f;
            }
            else
            {
                barId = "knight:" + knight.Id;
                int phase = knight.Hp <= knight.MaxHp / 2 ? 2 : 1;
                string status = knight.Stunned ? "失衡 · 破甲进攻！" : knight.Zhou switch
                {
                    EnemyEntity.ZhouAction.CycloneWindup => "旋风冲斩 · 蓄力",
                    EnemyEntity.ZhouAction.CycloneDash => "旋风突进！",
                    EnemyEntity.ZhouAction.MeteorWindup or EnemyEntity.ZhouAction.MeteorLeap => "陨星跃击 · 闪避！",
                    EnemyEntity.ZhouAction.MeteorCrash => "陨星震地！",
                    EnemyEntity.ZhouAction.BoomerangWindup or EnemyEntity.ZhouAction.BoomerangThrow => "飞刃回旋镖！",
                    EnemyEntity.ZhouAction.LanternWindup or EnemyEntity.ZhouAction.LanternRain => "提灯火雨！",
                    EnemyEntity.ZhouAction.TremorWindup or EnemyEntity.ZhouAction.TremorSlam => "震地三连浪！",
                    EnemyEntity.ZhouAction.BullWindup or EnemyEntity.ZhouAction.BullCharge => "重铠蛮牛冲锋！",
                    EnemyEntity.ZhouAction.SweepWindup => "大范围横扫 · 跳避",
                    EnemyEntity.ZhouAction.SlamWindup => "重锤砸地 · 准备躲避",
                    EnemyEntity.ZhouAction.InterceptWindup or EnemyEntity.ZhouAction.InterceptLunge => "截击突刺！",
                    EnemyEntity.ZhouAction.HighWindup or EnemyEntity.ZhouAction.HighLunge => "对空截杀！",
                    _ => phase == 2 ? "狂暴二阶段 · 双重震波" : "重甲巡戒"
                };
                title = $"摆锤骑士   /   阶段 {phase}     {status}     {knight.Hp}/{knight.MaxHp}";
                fill = knight.MaxHp > 0 ? Mathf.Clamp01(knight.Hp / (float)knight.MaxHp) : 0f;
                staggered = knight.Stunned;
            }

            // Smooth delayed white damage-trail bar
            if (_bossBarLastId != barId || fill > _bossBarGhostRatio)
            {
                _bossBarLastId = barId;
                _bossBarGhostRatio = fill;
                _bossBarLastFill = fill;
                _bossBarHoldTimer = 0f;
            }
            else
            {
                if (fill < _bossBarLastFill - 0.001f)
                {
                    _bossBarLastFill = fill;
                    _bossBarHoldTimer = 0.16f;
                }
                if (Event.current.type == EventType.Repaint && _bossBarGhostRatio > fill)
                {
                    if (_bossBarHoldTimer > 0f)
                        _bossBarHoldTimer = Mathf.Max(0f, _bossBarHoldTimer - Time.unscaledDeltaTime);
                    else
                        _bossBarGhostRatio = Mathf.MoveTowards(_bossBarGhostRatio, fill, Time.unscaledDeltaTime * 0.45f);
                }
            }

            float w = Mathf.Min(560f, Screen.width - 80f);
            float bottomOffset = ProEdition ? 104f : 78f;
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height - bottomOffset, w, 60f);
            GUI.DrawTexture(box, _texBgDark);

            GUI.Label(new Rect(box.x + 12f, box.y + 6f, box.width - 24f, 22f), title, _headerStyle);

            Rect track = new Rect(box.x + 12f, box.y + 32f, box.width - 24f, 16f);
            GUI.DrawTexture(new Rect(box.x - 50, box.y + 1f, 48, 56), Art02.Tex("HUD_3_0"), ScaleMode.ScaleToFit);
            GUI.DrawTexture(track, _texBarTrack);

            // White delayed damage-trail layer behind active HP bar
            if (_bossBarGhostRatio > fill + 0.002f)
            {
                Color prev = GUI.color;
                GUI.color = new Color(1.0f, 0.96f, 0.88f, 0.88f);
                GUI.DrawTexture(new Rect(track.x, track.y, track.width * _bossBarGhostRatio, track.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            Texture2D fillTex = staggered ? _texAmber : Art02.Tex("HUD_3_2");
            GUI.DrawTexture(new Rect(track.x, track.y, track.width * fill, track.height), fillTex);

            if (_bossBarGhostRatio > fill + 0.004f)
            {
                Color prev = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(track.x + track.width * fill - 1f, track.y, 2f, track.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }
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
            if (_keybindOpen)
            {
                DrawKeybindsModal();
                return;
            }
            Rect box = new Rect((Screen.width - 456f) * 0.5f, (Screen.height - 548f) * 0.5f, 456f, 548f);
            DrawFrame(box, "UI_Panel_1_1");
            GUILayout.BeginArea(new Rect(box.x + 20f, box.y + 18f, box.width - 40f, box.height - 36f));

            GUILayout.Label("时序暂停   /   设置", _headerStyle);
            if (GUILayout.Button("★ 主角神技指南（无限蓝量 · 极短CD） [F1]", _accentButtonStyle, GUILayout.Height(30f)))
            {
                _skillsGuideOpen = true;
            }
            if (GUILayout.Button("全部键位自定义 (18 项按键均可修改)", _buttonStyle, GUILayout.Height(30f)))
            {
                _keybindOpen = true;
            }
            GUILayout.Label($"{KeyLabel(_keys[KeyDownAct])}＋{KeyLabel(_keys[KeyJump])} 穿平台 · 全部键位支持自定义与冲突互换", _monoStyle);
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
            int expRooms = (_save != null && _save.Current != null && _save.Current.Roads != null && _save.Current.Roads.Rooms != null)
                ? Mathf.Min(OldCity.TotalWorldRooms, _save.Current.Roads.Rooms.Count) : 0;
            int expPct = Mathf.RoundToInt(expRooms * 100f / OldCity.TotalWorldRooms);
            int expFlags = (_save != null && _save.Current != null && _save.Current.Roads != null) ? _save.Current.Roads.CityFlags : 0;
            int globalSeals = GlobalExploreSeals() | (expFlags & OldCity.AllExploreSealsMask);
            bool allSeals = (globalSeals & OldCity.AllExploreSealsMask) == OldCity.AllExploreSealsMask;
            int stations = 0;
            for (int i = 0; i < OldCity.Stations.Length; i++)
                if (OldCity.Stations[i].Unlocked(expFlags)) stations++;

            float boxW = _chapter != null ? 510f : 440f;
            float boxH = _chapter != null ? 412f : 336f;
            Rect box = new Rect((Screen.width - boxW) * 0.5f, (Screen.height - boxH) * 0.5f, boxW, boxH);
            DrawFrame(box, "UI_Panel_1_2");
            GUILayout.BeginArea(new Rect(box.x + 24f, box.y + 20f, box.width - 48f, box.height - 38f));

            if (_module)
            {
                GUILayout.Label("独立试玩完成", _headerStyle);
                GUILayout.Label(_currentView.Level.Name, _subtitleStyle);
                GUILayout.Label($"用时 {_currentView.ElapsedSec:F2} 秒    死亡 {_currentView.DeathCount}    弹反 {_currentView.ParryCount}", _labelStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("重新试玩", _accentButtonStyle, GUILayout.Height(40))) TryModule();
                if (GUILayout.Button("退出  [Enter]", _buttonStyle, GUILayout.Height(40))) Application.Quit();
                GUILayout.EndArea();
                return;
            }
            if (_chapter != null)
            {
                bool trueEnding = allSeals || _chapter.Found >= 10;
                if (trueEnding)
                {
                    Color prevCol = GUI.color;
                    float shimmer = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3.5f);
                    GUI.color = new Color(1.0f, 0.88f * shimmer, 0.42f, 1.0f);
                    GUILayout.Label("✦ 时序归零 · 真结局达成 ✦", _headerStyle);
                    GUI.color = prevCol;
                }
                else
                {
                    GUILayout.Label("第一章完成 · 下城 · 东环子钟区", _headerStyle);
                }

                GUILayout.Label($"五区总用时  {_chapter.Seconds + _currentView.ElapsedSec:F2} 秒    ·    风格分  {_chapter.Style + _currentView.StylePoints}", _subtitleStyle);
                GUILayout.Label($"死亡  {_chapter.Deaths + _currentView.DeathCount}    弹反  {_chapter.Parries + _currentView.ParryCount}    残影弹跳  {_chapter.Bounces + _currentView.EchoBounceCount}", _labelStyle);
                int completed = 0;
                for (int i = 1; i <= 4; i++) if (EastRing.Phase(Story, i) == QuestPhase.Complete) completed++;
                GUILayout.Label($"东环支线  {completed} / 4    ·    记忆铜片  {_chapter.Found} / 10    ·    试炼印记  {Convert.ToString(_chapter.Seals, 2).Replace("0", "").Length} / 5", _labelStyle);
                GUILayout.Label($"全城探索  {expRooms} / {OldCity.TotalWorldRooms} 房 ({expPct}%)    ·    钟声驿站  {stations} / 3", _labelStyle);
                GUILayout.Label($"六探索纪念印记：{OldCity.FormatExploreSeals(globalSeals)}   (★跳跳乐 {OldCity.CountParkourSeals(globalSeals)}/3 · ◆解密 {OldCity.CountPuzzleSeals(globalSeals)}/3)", _monoStyle);
                GUILayout.Space(8f);

                if (trueEnding)
                {
                    Color prevCol = GUI.color;
                    GUI.color = new Color(0.95f, 0.90f, 0.65f, 0.96f);
                    GUILayout.Label("「六印同鸣，记忆归位。东环停摆的齿轮再度咬合——\n钟楼的回声不再困于过去，你已亲手走出时序的回环。」", _monoStyle);
                    GUI.color = prevCol;
                }
                else
                {
                    GUILayout.Label("下一站：水银港  ·  集齐 10 枚记忆铜片或全部 6 枚探索印记可唤醒【时序归零 · 真结局】", _monoStyle);
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("存档与区域回溯", _accentButtonStyle, GUILayout.Height(34))) { ReturnToTitle(); OpenSlots(); }
                GUILayout.Space(4f);
                if (GUILayout.Button("返回标题", _buttonStyle, GUILayout.Height(34))) ReturnToTitle();
                GUILayout.EndArea();
                return;
            }
            GUILayout.Label("STAGE CLEAR // 时序同步完成", _headerStyle);
            GUILayout.Label(_currentView.Level != null ? _currentView.Level.Name : string.Empty, _subtitleStyle);
            GUILayout.Space(8f);

            GUILayout.Label("评级 RANK:  " + _currentView.Rank + (_lastClearWasNewBest ? "   ★ NEW BEST!" : string.Empty), _headerStyle);
            GUILayout.Label("通关时间:  " + _currentView.ElapsedSec.ToString("F2") + "s  (目标 " + (_currentView.Level != null ? _currentView.Level.ParTimeSec.ToString("F0") : "0") + "s)", _labelStyle);
            GUILayout.Label("死亡次数:  " + _currentView.DeathCount + "   |   弹反次数:  " + _currentView.ParryCount + "   |   残影弹跳:  " + _currentView.EchoBounceCount, _labelStyle);

            GUILayout.Label($"最高连击  ×{_currentView.PeakStyleCombo}    风格分  {_currentView.StylePoints}", _labelStyle);
            if (_save != null && _save.Current != null && _save.Current.Roads != null)
            {
                GUILayout.Label($"全城探索：{expRooms}/{OldCity.TotalWorldRooms} 房 ({expPct}%)   |   六印记：{OldCity.FormatExploreSeals(globalSeals)}", _monoStyle);
                if (allSeals)
                    GUILayout.Label("✦ 六探索印记全满 · 已激活【时序归零】真结局资格与全套纪念外观！", _monoStyle);
            }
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
            foreach(var e in _currentView.Enemies)
                if(e.Alive && e.Kind==EnemyKind.Stalker && e.Id!="knight" && e.Id!="dojo-hammer")
                    GUILayout.Label($"{e.Id}   {e.State}   {e.HunterAction}   {e.Telegraph:P0}",_monoStyle);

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
