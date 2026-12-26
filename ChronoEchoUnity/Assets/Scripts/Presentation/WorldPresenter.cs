using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Pure presentation layer consuming readonly WorldView + interpolation alpha + GameEvents.
    /// Renders tilemap, props, player + 6-node Verlet scarf, Chrono-Echo + path trail,
    /// enemies, ARCHON-0 Boss (with shield & lance telegraph), pooled bullets, pooled VFX particles,
    /// and optional runtime X-Ray debug lines.
    /// </summary>
    public sealed partial class WorldPresenter : MonoBehaviour
    {
        private const int ScarfNodeCount = 6;
        private const float ScarfSegLenUnits = 5.4f / GameConstants.TileSize;
        private const int DefaultParticleCap = 256;
        private const int MaxXRayLines = 96;

        [SerializeField] private SpriteOverrideConfig _spriteOverrides = new SpriteOverrideConfig();

        private ProceduralPixelArtFactory _art;
        private Material _lineMaterial;
        public SpriteAnimationLibrary Animations { get; private set; }
        private SpriteAnimationLibrary.Motion _playerMotion, _echoMotion;
        private SpriteRenderer _scan;
        private readonly List<(string id, string state, float start)> _enemyTimes =
            new List<(string, string, float)>();
        private readonly System.Random _random = new System.Random(7);
        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        private Transform _tilesRoot;
        private Transform _propsRoot;
        private Transform _actorsRoot;
        private Transform _vfxRoot;
        private Transform _xrayRoot;

        // Cached tile renderers (rebuilt only when level grid changes)
        private readonly List<SpriteRenderer> _tileBacks = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _tileRenderers = new List<SpriteRenderer>(512);
        private readonly List<SpriteRenderer> _decorRenderers = new List<SpriteRenderer>(48);
        private string _builtLevelKey = string.Empty;
        public int CurrentZone { get; private set; } = -1;
        public string CurrentLevelId { get; private set; } = string.Empty;
        private readonly List<SpriteRenderer> _mapArtRenderers = new List<SpriteRenderer>(24);
        private readonly Dictionary<string, Sprite> _mapArtCache = new Dictionary<string, Sprite>();

        // Dynamic entity renderer pools (zero GC churn per frame)
        private readonly List<float> _plateDepth = new List<float>();
        private readonly List<SpriteRenderer> _plateRenderers = new List<SpriteRenderer>(16);
        private readonly List<SpriteRenderer> _gateRenderers = new List<SpriteRenderer>(16);
        private readonly List<SpriteRenderer> _crystalRenderers = new List<SpriteRenderer>(24);
        private readonly List<SpriteRenderer> _checkpointRenderers = new List<SpriteRenderer>(16);
        private readonly List<SpriteRenderer> _enemyRenderers = new List<SpriteRenderer>(32);
        private readonly List<SpriteRenderer> _enemyShieldRenderers = new List<SpriteRenderer>(32);
        private readonly List<SpriteRenderer> _bulletRenderers = new List<SpriteRenderer>(128);
        private readonly List<LineRenderer> _xrayLines = new List<LineRenderer>(MaxXRayLines);

        private SpriteRenderer _goalRenderer;
        private readonly List<SpriteRenderer> _weather = new List<SpriteRenderer>();
        private static readonly Color[] WeatherColors = {
            new Color(.53f,.77f,.96f,.38f),new Color(.91f,.79f,.45f,.65f),
            new Color(1,.42f,.12f,.85f),new Color(.55f,.93f,1,.7f),new Color(1,.84f,.6f,.5f)
        };

        private void RenderWeather(WorldView view, float height)
        {
            int zone = CurrentZone;
            int count = zone < 0 ? 0 : ReduceFlash ? 12 : zone == 0 ? 84 : 42;
            float time = view.Tick/120f;
            for (int i=0;i<count;i++)
            {
                var sr = GetOrAddRenderer(_weather,i,"Atmosphere",_propsRoot,"BackgroundMid",8);
                sr.gameObject.SetActive(true);
                sr.sprite = _art.WhitePixel;
                float phase = i * 2.39996f;
                float drift = (1+i%5*.15f)*time;
                float velocity = zone==0 ? 370 : zone==2 ? -58 : zone==3 ? -17 : zone==4 ? 26 : 9;
                float y = Mathf.Repeat(i*113+velocity*drift,height);
                float x = view.Player.X + Mathf.Repeat(i*269-view.Player.X*.32f+Mathf.Sin(phase+time)*14 -
                    (zone==0 ? y*.2f : 0),1400)-700;
                sr.transform.position=WorldToUnity(x,y,height);
                sr.transform.rotation=Quaternion.Euler(0,0,zone==0 ? -12 : zone==3 ? 45 : 0);
                sr.color=WeatherColors[zone];
                Fit(sr,.035f+i%3*.009f,zone==0 ? .32f : zone==2 ? .09f : .05f);
            }
            HideTail(_weather,count);
        }
        private SpriteRenderer _cacheCoverRenderer, _cacheChestRenderer, _memoryGearRenderer;
        private float _cacheOpenTime = -1f;
        private bool _wasCacheOpen;
        private SpriteRenderer _playerRenderer;
        private Vector3 _rideStart;
        private float _ridePhase;
        public void RideDevice(int zone,float t)
        {
            if(_ridePhase==0 || t<_ridePhase) _rideStart=_playerRenderer.transform.position;
            _ridePhase=t;
            _playerScarfLine.gameObject.SetActive(false);
            Vector3 offset=zone==0?new Vector3(3*t,-3*t,0):
                zone==1?Vector3.down*(6*t*t):zone==2?Vector3.up*(8*t):
                new Vector3(3*t,3*Mathf.Sin(Mathf.PI*t),0);
            _playerRenderer.transform.position=_rideStart+offset;
        }
        private int _cosmeticSkin;
        public int CosmeticSkin
        {
            get => _cosmeticSkin;
            set
            {
                if (_cosmeticSkin == value) return;
                _cosmeticSkin = value;
                ApplyCosmeticSkin();
            }
        }

        private void ApplyCosmeticSkin()
        {
            if (_playerScarfLine == null || _echoScarfLine == null) return;
            Color pStart, pEnd, eStart, eEnd;
            if (_cosmeticSkin == 1) // 圣白幻光（征服时序白宫纪念）
            {
                pStart = new Color(0.96f, 0.98f, 1.00f, 1f);
                pEnd = new Color(1.00f, 0.88f, 0.56f, 0.95f);
                eStart = new Color(1.00f, 0.92f, 0.66f, 0.92f);
                eEnd = new Color(0.90f, 0.96f, 1.00f, 0.80f);
            }
            else if (_cosmeticSkin == 2) // 紫晶星纹（三座解密殿堂解封纪念）
            {
                pStart = new Color(0.76f, 0.42f, 1.00f, 1f);
                pEnd = new Color(0.24f, 0.94f, 1.00f, 0.95f);
                eStart = new Color(0.64f, 0.36f, 1.00f, 0.92f);
                eEnd = new Color(0.32f, 0.96f, 1.00f, 0.85f);
            }
            else // 时序青（默认）
            {
                pStart = ProceduralPixelArtFactory.HeroCyan;
                pEnd = ProceduralPixelArtFactory.CyanHighlight;
                eStart = ProceduralPixelArtFactory.EchoViolet;
                eEnd = ProceduralPixelArtFactory.CyanHighlight;
            }
            _playerScarfLine.startColor = pStart;
            _playerScarfLine.endColor = pEnd;
            _echoScarfLine.startColor = eStart;
            _echoScarfLine.endColor = eEnd;
            if (_echoPathLine != null)
            {
                _echoPathLine.startColor = new Color(eStart.r, eStart.g, eStart.b, 0.55f);
                _echoPathLine.endColor = new Color(eEnd.r, eEnd.g, eEnd.b, 0.85f);
            }
        }

        private SpriteRenderer _playerSlashRenderer;
        private LineRenderer _playerScarfLine;

        private SpriteAnimationLibrary.Motion _partnerMotion;
        private readonly List<SpriteRenderer> _warnings = new List<SpriteRenderer>();
        private SpriteRenderer _partnerRenderer;
        private SpriteRenderer _echoRenderer, _pathStart, _pathEnd;
        private SpriteRenderer _echoSlashRenderer;
        private LineRenderer _echoScarfLine;
        private LineRenderer _echoPathLine;

        private SpriteRenderer _bossRenderer;
        private Transform _assembly;
        private readonly SpriteRenderer[] _parts = new SpriteRenderer[9];
        private SpriteRenderer _bossShieldRenderer;
        private LineRenderer _bossLanceLine;
        private readonly List<LineRenderer> _jamFields = new List<LineRenderer>();
        private LineRenderer _relayLink;
        private SpriteRenderer _charge;
        public bool ReduceFlash { get; set; }

        // 6-node Verlet scarf chains (purely visual, never touches simulation state)
        private readonly Vector2[] _playerScarfPos = new Vector2[ScarfNodeCount];
        private readonly Vector2[] _playerScarfOld = new Vector2[ScarfNodeCount];
        private bool _playerScarfReady;

        private readonly Vector2[] _echoScarfPos = new Vector2[ScarfNodeCount];
        private readonly Vector2[] _echoScarfOld = new Vector2[ScarfNodeCount];
        private bool _echoScarfReady;

        // Pooled burst particles (honest telemetry for F2 Tech X-Ray)
        private struct ParticleSlot
        {
            public bool Active;
            public int FxRow;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Life;
            public float MaxLife;
            public float Size;
            public float Gravity;
            public Color Color;
            public SpriteRenderer Renderer;
        }

        private ParticleSlot[] _particles = Array.Empty<ParticleSlot>();
        private int _particleActive;
        private int _particlePeak;
        private float _visualTime;
        private bool _initialized;

        public bool ShowXRay { get; set; }
        public int ParticleActiveCount => _particleActive;
        public int ParticlePeakActive => _particlePeak;
        public int ParticleCapacity => _particles.Length;

        /// <summary>
        /// Canonical coordinate converter from simulation pixels (Y-down, 32 px/tile)
        /// to Unity world units (Y-up, 1 unit/tile). Shared by CameraRig2D, WorldPresenter, and TechXRayGizmos.
        /// </summary>
        public static Vector3 WorldToUnity(float xPx, float yPx, float levelHeightPx)
        {
            return new Vector3(
                xPx / GameConstants.TileSize,
                (levelHeightPx - yPx) / GameConstants.TileSize,
                0f);
        }

        /// <summary>
        /// Converts a simulation AABB (top-left xPx, yPx, width wPx, height hPx) to its Unity center.
        /// </summary>
        public static Vector3 SimRectToUnityCenter(float xPx, float yPx, float wPx, float hPx, float levelHeightPx)
        {
            return WorldToUnity(xPx + wPx * 0.5f, yPx + hPx * 0.5f, levelHeightPx);
        }

        /// <summary>
        /// Converts a simulation pixel direction/velocity vector (Y-down) to Unity space (Y-up).
        /// </summary>
        public static Vector2 SimDirToUnity(float dx, float dy)
        {
            return new Vector2(dx / GameConstants.TileSize, -dy / GameConstants.TileSize);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _art = new ProceduralPixelArtFactory(_spriteOverrides, false);
            Animations = new SpriteAnimationLibrary(_art);
            Shader lineShader = Shader.Find("Sprites/Default");
            if (lineShader == null)
            {
                lineShader = Shader.Find("Unlit/Color");
            }
            _lineMaterial = new Material(lineShader) { name = "ChronoEcho_LineMat" };

            _tilesRoot = CreateChildRoot("TilesRoot");
            _propsRoot = CreateChildRoot("PropsRoot");
            _actorsRoot = CreateChildRoot("ActorsRoot");
            _vfxRoot = CreateChildRoot("VfxRoot");
            _xrayRoot = CreateChildRoot("XRayRoot");

            _goalRenderer = CreateSpriteObject("ExitPortal", _propsRoot, "Props", 1, _art.GoalOpen);
            _cacheCoverRenderer = CreateSpriteObject("BreakableCover", _propsRoot, "Props", 4, _art.WhitePixel);
            _cacheCoverRenderer.gameObject.SetActive(false);
            _cacheChestRenderer = CreateSpriteObject("RelicChest", _propsRoot, "Props", 2, _art.WhitePixel);
            _cacheChestRenderer.gameObject.SetActive(false);
            _memoryGearRenderer = CreateSpriteObject("MemoryGear", _propsRoot, "Props", 5, _art.WhitePixel);
            _memoryGearRenderer.gameObject.SetActive(false);

            _playerRenderer = CreateSpriteObject("Player_ECHO07", _actorsRoot, "Player", 10, _art.Hero);
            _playerSlashRenderer = CreateSpriteObject("PlayerSlash", _vfxRoot, "VFX", 20, _art.SlashArc);
            _playerSlashRenderer.gameObject.SetActive(false);
            _playerScarfLine = CreateLineObject("PlayerScarf", _actorsRoot, "Player", 8, 0.14f, 0.04f, ProceduralPixelArtFactory.HeroCyan, ProceduralPixelArtFactory.CyanHighlight);
            _playerScarfLine.positionCount = ScarfNodeCount;

            _partnerRenderer = CreateSpriteObject("FirstEcho", _actorsRoot, "Echo", 9, _art.Echo);
            _pathStart = CreateSpriteObject("RecordStart", _actorsRoot, "Echo", 11, _art.Particle);
            _pathEnd = CreateSpriteObject("RecordEnd", _actorsRoot, "Echo", 11, _art.Particle);
            _pathStart.color = new Color(.3f, 1f, .9f, .9f);
            _pathEnd.color = new Color(1f, .72f, .3f, .9f);
            _pathStart.transform.rotation = Quaternion.Euler(0, 0, 45);
            Fit(_pathStart, .24f, .24f);
            Fit(_pathEnd, .38f, .12f);
            _echoRenderer = CreateSpriteObject("ChronoEcho", _actorsRoot, "Echo", 10, _art.Echo);
            _echoRenderer.gameObject.SetActive(false);
            _scan = CreateSpriteObject("Scan", _echoRenderer.transform, "Echo", 11, _art.WhitePixel);
            _scan.transform.localScale = new Vector3(0.78f, 0.035f, 1f) / _art.WhitePixel.bounds.size.x;
            _echoSlashRenderer = CreateSpriteObject("EchoSlash", _vfxRoot, "VFX", 18, _art.SlashArc);
            _echoSlashRenderer.color = ProceduralPixelArtFactory.EchoViolet;
            _echoSlashRenderer.gameObject.SetActive(false);
            _echoScarfLine = CreateLineObject("EchoScarf", _actorsRoot, "Echo", 8, 0.12f, 0.03f, ProceduralPixelArtFactory.EchoViolet, ProceduralPixelArtFactory.CyanHighlight);
            _echoScarfLine.positionCount = ScarfNodeCount;
            _echoScarfLine.gameObject.SetActive(false);

            _echoPathLine = CreateLineObject("EchoPathTrail", _actorsRoot, "Echo", 2, 0.06f, 0.06f, new Color(0.55f, 0.35f, 0.96f, 0.45f), new Color(0.27f, 0.84f, 0.81f, 0.85f));
            _echoPathLine.gameObject.SetActive(false);
            ApplyCosmeticSkin();

            _assembly = new GameObject("ARCHON-0").transform;
            _assembly.SetParent(_actorsRoot, false);
            string[] names = { "Halo", "LegR", "LegL", "ArmL", "Torso", "Head", "ArmR", "Lance", "Core" };
            for (int i = 0; i < names.Length; i++)
                _parts[i] = CreateSpriteObject(names[i], _assembly, "Boss", i + 2, null);
            _bossRenderer = CreateSpriteObject("Boss_ARCHON0", _actorsRoot, "Boss", 10, _art.BossArchon);
            _bossRenderer.gameObject.SetActive(false);
            _bossShieldRenderer = CreateSpriteObject("BossShield", _actorsRoot, "Boss", 12, _art.ShieldArc);
            _bossShieldRenderer.color = ProceduralPixelArtFactory.HostileVermilion;
            _bossShieldRenderer.gameObject.SetActive(false);
            _bossLanceLine = CreateLineObject("BossLanceTelegraph", _vfxRoot, "VFX", 25, 0.08f, 0.03f, ProceduralPixelArtFactory.HostileVermilion, ProceduralPixelArtFactory.AmberWarn);
            _charge = CreateSpriteObject("LanceCharge", _vfxRoot, "VFX", 24, Art02.Get("Boss_VFX_0_0"));
            _relayLink = CreateLineObject("RelayLink", _vfxRoot, "VFX", 13, .06f, .035f,
                ProceduralPixelArtFactory.AmberWarn, ProceduralPixelArtFactory.AmberWarn);
            _relayLink.positionCount = 2;
            _relayLink.gameObject.SetActive(false);
            _bossLanceLine.positionCount = 2;
            _charge.gameObject.SetActive(false);
            _bossLanceLine.gameObject.SetActive(false);

            InitParticlePool(DefaultParticleCap);
        }

        public void ResetVisuals()
        {
            if (!_keepBank) HideTail(_westBank,0);
            _keepBank = false;
            EnsureInitialized();
            _playerMotion = _echoMotion = _partnerMotion = default;
            _finishUntil = 0;
            _cacheOpenTime = -1f;
            _wasCacheOpen = false;
            _enemyTimes.Clear();
            _plateDepth.Clear();
            _playerScarfReady = false;
            _echoScarfReady = false;
            _particleActive = 0;
            _particlePeak = 0;
            for (int i = 0; i < _particles.Length; i++)
            {
                _particles[i].Active = false;
                if (_particles[i].Renderer != null)
                {
                    _particles[i].Renderer.gameObject.SetActive(false);
                }
            }
        }

        public void Present(WorldView view, float alpha, float dt, IReadOnlyList<GameEvent> events, CameraRig2D cameraRig)
        {
            if (view == null || view.Level == null) return;
            EnsureInitialized();

            float safeDt = view.Mode == GameMode.Paused ? 0f : Mathf.Clamp(dt, 0f, 0.05f);
            _visualTime += safeDt;
            float t = Mathf.Clamp01(alpha);
            float levelHeightPx = view.Level.Height * GameConstants.TileSize;

            EnsureTilemapBuilt(view.Level, levelHeightPx);
            ProcessEvents(events, levelHeightPx, cameraRig);
            UpdateParticles(safeDt);

            RenderProps(view, levelHeightPx, safeDt);
            RenderPuzzleNodes(view, levelHeightPx);
            RenderWeather(view,levelHeightPx);
            RenderPlayer(view.Player, t, safeDt, levelHeightPx);
            RenderEcho(view.Echo, t, safeDt, levelHeightPx);
            var partner = view.Partner;
            _partnerRenderer.enabled = partner != null;
            if (partner != null)
            {
                _partnerMotion.Advance(partner.Anim, safeDt);
                _partnerRenderer.sprite = partner.SlashActive ? CombatPose(partner.Strike, Mathf.Min(5,_partnerMotion.SlashFrame)) : Animations.Hero(_partnerMotion,true);
                _partnerRenderer.color = new Color(.65f,.86f,1,.8f);
                Vector3 pos = SimRectToUnityCenter(Mathf.Lerp(partner.PrevX,partner.X,t),
                    Mathf.Lerp(partner.PrevY,partner.Y,t),partner.W,partner.H,levelHeightPx);
                _partnerRenderer.transform.localScale = new Vector3(partner.Facing,1,1);
                if (partner.SlashActive) Fit(_partnerRenderer, partner.Facing * 1.22f, 1.4f);
                _partnerRenderer.transform.position = AlignFeet(_partnerRenderer,pos,partner.H,partner.Grounded,_partnerMotion.Index);
            }
            else _partnerMotion = default;
            ReflectHall(view.Level.Id=="mirror",levelHeightPx);
            RenderEnemies(view.Enemies, t, levelHeightPx);
            RenderBoss(view.Boss, t, levelHeightPx);
            RenderBossSkills(view, t, levelHeightPx);
            RenderBullets(view.Bullets, t, levelHeightPx);
            RenderXRayOverlay(view, t, levelHeightPx);
        }

        private readonly List<SpriteRenderer> _reflections=new List<SpriteRenderer>();
        private void ReflectHall(bool active,float height)
        {
            if(!active)
            {
                foreach(var piece in _reflections) piece.enabled=false;
                return;
            }
            void Reflect(int index,SpriteRenderer actor)
            {
                var glass=GetOrAddRenderer(_reflections,index,"CopperMirror",_actorsRoot,"Player",1);
                glass.enabled=actor.enabled && actor.gameObject.activeSelf;
                if(!glass.enabled) return;
                glass.sprite=actor.sprite;
                var position=actor.transform.position;
                position.y=2*(height/32f-12)-position.y;
                glass.transform.position=position;
                var scale=actor.transform.localScale;
                glass.transform.localScale=new Vector3(scale.x,-scale.y,1);
                glass.color=new Color(.95f,.76f,.58f,.48f);
            }
            Reflect(0,_playerRenderer); Reflect(1,_echoRenderer); Reflect(2,_partnerRenderer);
        }

        private void EnsureTilemapBuilt(LevelData level, float levelHeightPx)
        {
            CurrentZone = level.Chapter ? ChapterRun.Zone(level.Id) : -1;
            CurrentLevelId = level.Id ?? string.Empty;
            string key = level.Id + ":" + level.Chapter + ":" + level.Width + "x" + level.Height + ":" + ComputeQuickGridHash(level.Grid);
            if (_builtLevelKey == key) return;
            _builtLevelKey = key;

            int needed = 0, backs = 0;
            int[] grid = level.Grid ?? Array.Empty<int>();
            for (int ty = 0; ty < level.Height; ty++)
            {
                int row = ty * level.Width;
                for (int tx = 0; tx < level.Width; tx++)
                {
                    int idx = row + tx;
                    if (idx < 0 || idx >= grid.Length) continue;
                    TileType tile = (TileType)grid[idx];
                    if (tile != TileType.Solid && tile != TileType.OneWay && tile != TileType.Spike) continue;

                    SpriteRenderer sr = GetOrAddRenderer(_tileRenderers, needed, "Tile", _tilesRoot, "Tiles", tile == TileType.Spike ? 3 : 1);
                    sr.gameObject.SetActive(true);
                    sr.transform.position = WorldToUnity((tx + 0.5f) * GameConstants.TileSize, (ty + 0.5f) * GameConstants.TileSize, levelHeightPx);
                    sr.transform.localScale = Vector3.one;
                    sr.color = Color.white;

                    sr.sprite = Animations.Tile(level, tx, ty, tile);
                    float height = tile == TileType.OneWay ? .45f : 1f;
                    sr.transform.position += Vector3.up * ((1f-height)*.5f);
                    Fit(sr, 1f, height);
                    sr.sortingOrder = tile == TileType.Spike ? 3 : 1;

                    // One continuous backing per run seals transparent corners and sampling seams.
                    if (tile != TileType.Spike && (tx == 0 || grid[idx-1] != (int)tile))
                    {
                        int length = 1;
                        while (tx+length < level.Width && idx+length < grid.Length && grid[idx+length] == (int)tile) length++;
                        float depth = tile == TileType.OneWay ? .14f : 1f;
                        var back = GetOrAddRenderer(_tileBacks, backs++, "Terrain", _tilesRoot, "Tiles", 0);
                        back.gameObject.SetActive(true);
                        back.sprite = _art.WhitePixel;
                        back.color = new Color32(31,34,46,255);
                        back.transform.position = sr.transform.position + new Vector3((length-1)*.5f,(height-depth)*.5f,0);
                        Fit(back,length,depth);
                    }
                    needed++;
                }
            }

            HideTail(_tileBacks, backs);
            for (int i = needed; i < _tileRenderers.Count; i++)
            {
                _tileRenderers[i].gameObject.SetActive(false);
            }

            int decorUsed = 0;
            if (level.Chapter && CurrentZone >= 0 && CurrentLevelId != "prologue-home" && CurrentLevelId != "stage-1" && CurrentLevelId != "aqueduct" && CurrentLevelId != "canal" && CurrentLevelId != "roofs" && CurrentLevelId != "sluice-run" && CurrentLevelId != "stage-2" && CurrentLevelId != "sync" && CurrentLevelId != "stacks" && CurrentLevelId != "pendulums" && CurrentLevelId != "counterpoint" && CurrentLevelId != "stage-3" && CurrentLevelId != "casting" && CurrentLevelId != "red-shift" && CurrentLevelId != "stage-5" && CurrentLevelId != "rift" && CurrentLevelId != "shards" && CurrentLevelId != "mirror" && CurrentLevelId != "skyline" && CurrentLevelId != "stairs" && CurrentLevelId != "vestry" && CurrentLevelId != "resonance" && CurrentLevelId != "stage-4")
            {
                for (int tx = 4; tx < level.Width - 4; tx += 7)
                {
                    if (Mathf.Abs(tx - level.Spawn.Tx) < 2 || Mathf.Abs(tx - level.Goal.Tx) < 3) continue;
                    for (int ty = level.Height - 3; ty >= 2; ty--)
                    {
                        int here = ty * level.Width + tx;
                        int below = (ty + 1) * level.Width + tx;
                        if (here >= grid.Length || below >= grid.Length) continue;
                        if (grid[here] != (int)TileType.Empty || grid[below] != (int)TileType.Solid) continue;
                        int variant = Mathf.Abs((tx * 31 + ty * 17 + CurrentZone * 13) % 6);
                        string propId = CurrentZone == 4 ? $"Sanctum_Relics_0_{variant}" : $"Zone_Props_{CurrentZone}_{variant}";
                        SpriteRenderer propSr = GetOrAddRenderer(_decorRenderers, decorUsed++, "ZoneProp", _propsRoot, "Props", 0);
                        propSr.gameObject.SetActive(true);
                        propSr.sprite = Art02.Get(propId);
                        propSr.color = new Color(0.76f, 0.78f, 0.84f, 0.90f);
                        propSr.transform.position = WorldToUnity((tx + 0.5f) * GameConstants.TileSize, (ty + 0.42f) * GameConstants.TileSize, levelHeightPx);
                        Fit(propSr, 1.35f, 1.35f);
                        break;
                    }
                }
            }
            // The old lamp was suspended off the lip of the forge. Give the new
            // lantern carrier a short mounting bracket without altering collision.
            if (level.Id == "forge")
            {
                foreach (var unit in level.Enemies)
                {
                    if (unit.Id != "relay" || unit.Tx != 24 || unit.Ty != 8) continue;
                    var bracket = GetOrAddRenderer(_decorRenderers, decorUsed++, "RelayMount", _propsRoot, "Props", 0);
                    bracket.gameObject.SetActive(true);
                    bracket.sprite = Animations.Tile(level, unit.Tx, unit.Ty+1, TileType.OneWay);
                    bracket.color = Color.gray;
                    Fit(bracket, 1f, .25f);
                    bracket.transform.position = WorldToUnity(24.65f*32, 9*32+1, levelHeightPx);
                }
            }
            HideTail(_decorRenderers, decorUsed);
        }

        private static int ComputeQuickGridHash(int[] grid)
        {
            if (grid == null) return 0;
            unchecked
            {
                int h = 17;
                for (int i = 0; i < grid.Length; i++)
                {
                    h = h * 31 + grid[i];
                }
                return h;
            }
        }

        private void RenderProps(WorldView view, float levelHeightPx, float dt)
        {
            // Plates
            IReadOnlyList<PlateView> plates = view.Plates;
            int used = 0;
            for (int i = 0; i < plates.Count; i++)
            {
                var plate = plates[i];
                int count = Mathf.Max(1, Mathf.RoundToInt(plate.W / GameConstants.TileSize));
                float cell = plate.W / count;
                float height = plate.Pressed ? 8 : 13;
                for (int col = 0; col < count; col++)
                {
                    int piece = count == 1 ? 3 : col == 0 ? 0 : col == count - 1 ? 2 : 1;
                    var sr = GetOrAddRenderer(_plateRenderers, used++, "Plate", _propsRoot, "Props", 2);
                    sr.gameObject.SetActive(true);
                    sr.sprite = Art02.Get($"Mechanism_{(plate.Pressed ? 1 : 0)}_{piece}");
                    sr.transform.position = SimRectToUnityCenter(plate.X + col * cell, plate.Y + plate.H - height + 7, cell, height, levelHeightPx);
                    Fit(sr, cell / GameConstants.TileSize, height / GameConstants.TileSize);
                }
            }
            HideTail(_plateRenderers, used);

            int gateParts = 0;
            foreach (var gate in view.Gates)
            {
                float length = (gate.H - 24) * (1 - gate.OpenAmount);
                int segments = Mathf.CeilToInt(length / GameConstants.TileSize);
                for (int k = 0; k <= segments + 1; k++)
                {
                    bool top = k == 0, bottom = k == segments + 1;
                    float h = top || bottom ? 12 : length / segments;
                    float y = gate.Y + (top ? 0 : bottom ? 12 + length : 12 + (k - 1) * h);
                    var sr = GetOrAddRenderer(_gateRenderers, gateParts++, "Gate", _propsRoot, "Props", 3);
                    sr.gameObject.SetActive(true);
                    sr.sprite = Art02.Get(gate.Open && top ? "Mechanism_2_3" : top ? "Mechanism_2_0" : bottom ? "Mechanism_2_2" : "Mechanism_2_1");
                    sr.transform.position = SimRectToUnityCenter(gate.X, y, gate.W, h, levelHeightPx);
                    Fit(sr, gate.W / GameConstants.TileSize, h / GameConstants.TileSize);
                }
            }
            HideTail(_gateRenderers, gateParts);

            // Dash Crystals
            IReadOnlyList<CrystalView> crystals = view.Crystals;
            for (int i = 0; i < crystals.Count; i++)
            {
                CrystalView c = crystals[i];
                SpriteRenderer sr = GetOrAddRenderer(_crystalRenderers, i, "Crystal", _propsRoot, "Props", 4);
                sr.gameObject.SetActive(true);
                sr.sprite = Animations.Prop(4, c.Active ? 0 : 1, c.Active ? _art.CrystalActive : _art.CrystalEmpty);
                float bob = c.Active ? Mathf.Sin(_visualTime * 4.5f + i) * 0.12f : 0f;
                Vector3 pos = WorldToUnity(c.X, c.Y, levelHeightPx);
                sr.transform.position = new Vector3(pos.x, pos.y + bob, 0f);
                float pulse = c.Active ? 1f + Mathf.Sin(_visualTime * 6f + i) * 0.06f : 0.72f + c.RespawnRatio * 0.25f;
                sr.transform.localScale = new Vector3(pulse, pulse, 1f);
            }
            HideTail(_crystalRenderers, crystals.Count);

            // Checkpoints
            IReadOnlyList<CheckpointView> checkpoints = view.Checkpoints;
            for (int i = 0; i < checkpoints.Count; i++)
            {
                CheckpointView cp = checkpoints[i];
                SpriteRenderer sr = GetOrAddRenderer(_checkpointRenderers, i, "Checkpoint", _propsRoot, "Props", 2);
                sr.gameObject.SetActive(true);
                sr.sprite = Art02.Get(cp.Activated ? "Mechanism_3_1" : "Mechanism_3_0");
                sr.transform.position = WorldToUnity(cp.X, cp.Y + 7, levelHeightPx);
                Fit(sr, 0.8f, 1f);
            }
            HideTail(_checkpointRenderers, checkpoints.Count);

            // Breakable cover and optional memory cache (v0.5 district rooms)
            int cacheIdx = view.Level.Chapter ? Array.IndexOf(ChapterRun.Routes, view.Level.Id) : -1;
            if (cacheIdx >= 0)
            {
                if (view.CacheOpen && !_wasCacheOpen) _cacheOpenTime = _visualTime;
                else if (!view.CacheOpen) _cacheOpenTime = -1f;
                _wasCacheOpen = view.CacheOpen;
                float openAge = _cacheOpenTime >= 0f ? _visualTime - _cacheOpenTime : 0f;

                var anchor = ChapterRun.CacheAnchor(cacheIdx);
                float cx = anchor.Tx * GameConstants.TileSize;
                float cy = anchor.Ty * GameConstants.TileSize;
                int bRow = Mathf.Clamp(ChapterRun.Zone(view.Level.Id), 0, 3);
                int bFrame = !view.CacheOpen ? 0 : Mathf.Clamp(1 + (int)(openAge * 14f), 1, 5);
                _cacheCoverRenderer.gameObject.SetActive(true);
                _cacheCoverRenderer.sprite = Art02.Get($"Breakables_{bRow}_{bFrame}");
                _cacheCoverRenderer.transform.position = SimRectToUnityCenter(cx, cy, 32f, 64f, levelHeightPx);
                Fit(_cacheCoverRenderer, 1.25f, 2.0f);

                int cFrame = !view.CacheOpen ? 0 : Mathf.Clamp(1 + (int)(openAge * 10f), 1, 5);
                _cacheChestRenderer.gameObject.SetActive(true);
                _cacheChestRenderer.sprite = Art02.Get($"Sanctum_Relics_3_{cFrame}");
                _cacheChestRenderer.transform.position = SimRectToUnityCenter(cx + 64f, cy + 20f, 48f, 44f, levelHeightPx);
                Fit(_cacheChestRenderer, 1.4f, 1.4f);

                _memoryGearRenderer.gameObject.SetActive(!view.MemoryTaken);
                if (!view.MemoryTaken)
                {
                    _memoryGearRenderer.sprite = Art02.Get($"Sanctum_Relics_1_{(int)(_visualTime * 10f) % 6}");
                    Vector3 gearPos = SimRectToUnityCenter(cx + 64f, cy + 4f, 48f, 32f, levelHeightPx);
                    _memoryGearRenderer.transform.position = new Vector3(gearPos.x, gearPos.y + Mathf.Sin(_visualTime * 4f) * 0.1f, 0f);
                    Fit(_memoryGearRenderer, 0.85f, 0.85f);
                }
            }
            else
            {
                _cacheCoverRenderer.gameObject.SetActive(false);
                _cacheChestRenderer.gameObject.SetActive(false);
                _memoryGearRenderer.gameObject.SetActive(false);
            }

            bool sealedByBoss = !view.GoalReady;
            _goalRenderer.gameObject.SetActive(!view.Level.Chapter || sealedByBoss);
            _goalRenderer.sprite = Animations.Prop(3, sealedByBoss ? 0 : (int)(_visualTime * 9f) % 6,
                sealedByBoss ? _art.GoalSealed : _art.GoalOpen);
            _goalRenderer.transform.position = WorldToUnity(view.GoalWorld.X, view.GoalWorld.Y, levelHeightPx);
            float goalPulse = sealedByBoss ? 1f : 1f + Mathf.Sin(_visualTime * 3.5f) * 0.03f;
            _goalRenderer.transform.localScale = new Vector3(goalPulse, goalPulse, 1f);
            if (view.Level.Chapter)
            {
                // A closed shutter marks an unmet combat/quest condition. Open roads have no portal.
                _goalRenderer.sprite = Animations.Tile(view.Level, view.Level.Goal.Tx, view.Level.Goal.Ty, TileType.Solid);
                _goalRenderer.transform.position += Vector3.up;
                Fit(_goalRenderer, 1f, 3f);
            }
            RenderMapArt(view, levelHeightPx);
        }

        private Sprite LoadMapArt(string path)
        {
            if (!_mapArtCache.TryGetValue(path, out Sprite s))
            {
                s = Resources.Load<Sprite>("Art/Sliced/Maps/" + path);
                _mapArtCache[path] = s;
            }
            return s;
        }

        private void PlaceMapArt(ref int idx, string path, float tx, float ty, float w, float h, float levelHeightPx, string layer, int order, Color tint)
        {
            Sprite s = LoadMapArt(path);
            if (!s) return;
            SpriteRenderer sr = GetOrAddRenderer(_mapArtRenderers, idx++, "MapArt", _propsRoot, layer, order);
            sr.gameObject.SetActive(true);
            sr.sprite = s;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
            sr.color = tint;
            sr.flipX = false;
            sr.transform.position = WorldToUnity((tx + 0.5f) * GameConstants.TileSize, (ty + 0.5f) * GameConstants.TileSize, levelHeightPx);
            Fit(sr, w, h);
        }

        private void RenderMapArt(WorldView view, float levelHeightPx)
        {
            int idx = 0;
            string id = CurrentLevelId;
            if (id == "prologue-home")
            {
                int sf = (int)(_visualTime * 6f) % 4;
                PlaceMapArt(ref idx, "prologue-home/kettle_steam_" + sf, 10f, 10.0f, 1.0f, 2.2f, levelHeightPx, "BackgroundMid", 2, new Color(1f, 1f, 1f, 0.85f));
                PlaceMapArt(ref idx, "prologue-home/sickbed", 18.6f, 11.15f, 3.0f, 1.65f, levelHeightPx, "BackgroundMid", 1, new Color(0.88f, 0.84f, 0.80f, 0.96f));
                PlaceMapArt(ref idx, "prologue-home/stool", 15.8f, 11.55f, 0.95f, 0.78f, levelHeightPx, "BackgroundMid", 1, new Color(0.90f, 0.86f, 0.82f, 0.96f));
                PlaceMapArt(ref idx, "prologue-home/drying_rack_1", 16f, 6.92f, 3.1f, 0.72f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.92f, 0.88f, 0.96f));
                PlaceMapArt(ref idx, "prologue-home/drying_rack_2", 20.5f, 4.92f, 4.1f, 0.72f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.92f, 0.88f, 0.96f));
                int bf = (int)(_visualTime * 3f) % 2;
                PlaceMapArt(ref idx, "prologue-home/milk_teeth_box_" + bf, 33f, 5.15f, 0.95f, 0.74f, levelHeightPx, "Props", 2, Color.white);
            }
            else if (id == "stage-1")
            {
                int lf = (int)(_visualTime * 3f) % 2;
                PlaceMapArt(ref idx, "stage-1/signpost_lantern_" + lf, 17.2f, 10.65f, 1.55f, 2.7f, levelHeightPx, "Props", 1, Color.white);
                PlaceMapArt(ref idx, "stage-1/signpost_lantern_" + lf, 16.0f, 4.75f, 1.3f, 2.25f, levelHeightPx, "Props", 1, Color.white);
                PlaceMapArt(ref idx, "stage-1/parapet_cover", 43.0f, 10.5f, 1.25f, 2.15f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-1/roof_eaves_strip", 47.5f, 5.15f, 8.2f, 1.35f, levelHeightPx, "Tiles", 2, new Color(0.92f, 0.95f, 0.98f, 0.96f));
            }
            else if (id == "aqueduct")
            {
                PlaceMapArt(ref idx, "aqueduct/arch_trim_0", 17.5f, 8.8f, 3.0f, 3.0f, levelHeightPx, "BackgroundMid", 1, new Color(0.84f, 0.88f, 0.92f, 0.85f));
                PlaceMapArt(ref idx, "aqueduct/arch_trim_1", 22.0f, 7.65f, 6.2f, 1.6f, levelHeightPx, "BackgroundMid", 1, new Color(0.84f, 0.88f, 0.92f, 0.85f));
                PlaceMapArt(ref idx, "aqueduct/arch_trim_2", 26.5f, 8.8f, 3.0f, 3.0f, levelHeightPx, "BackgroundMid", 1, new Color(0.84f, 0.88f, 0.92f, 0.85f));
                PlaceMapArt(ref idx, "aqueduct/return_grate_1", 31.0f, 8.15f, 5.0f, 0.85f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "aqueduct/return_grate_1", 53.5f, 8.15f, 7.2f, 0.85f, levelHeightPx, "Tiles", 2, Color.white);
                int wf = (int)(_visualTime * 8f) % 4;
                PlaceMapArt(ref idx, "aqueduct/water_culvert_" + wf, 32.8f, 10.9f, 2.2f, 1.25f, levelHeightPx, "Props", 2, new Color(0.95f, 0.98f, 1f, 0.95f));
                PlaceMapArt(ref idx, "aqueduct/water_culvert_" + wf, 57.5f, 10.9f, 2.2f, 1.25f, levelHeightPx, "Props", 2, new Color(0.95f, 0.98f, 1f, 0.95f));
            }
            else if (id == "canal")
            {
                PlaceMapArt(ref idx, "canal/baffle_block", 19.0f, 17.0f, 1.15f, 1.15f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "canal/shaft_grate_0", 16.5f, 13.98f, 3.1f, 1.32f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.98f, 1f, 0.94f));
                PlaceMapArt(ref idx, "canal/shaft_grate_2", 27.5f, 13.98f, 3.1f, 1.32f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.98f, 1f, 0.94f));
                PlaceMapArt(ref idx, "canal/shaft_grate_1", 16.5f, 15.98f, 3.1f, 1.32f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.98f, 1f, 0.94f));
                PlaceMapArt(ref idx, "canal/shaft_grate_1", 27.5f, 15.98f, 3.1f, 1.32f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.98f, 1f, 0.94f));
                int jf = (int)(_visualTime * 10f) % 4;
                PlaceMapArt(ref idx, "canal/sluice_jet_" + jf, 55.8f, 8.85f, 2.8f, 1.6f, levelHeightPx, "Props", 2, new Color(0.95f, 0.98f, 1f, 0.95f));
                PlaceMapArt(ref idx, "canal/sluice_jet_" + jf, 85.5f, 10.6f, 2.8f, 1.6f, levelHeightPx, "Props", 2, new Color(0.95f, 0.98f, 1f, 0.95f));
            }
            else if (id == "roofs")
            {
                PlaceMapArt(ref idx, "roofs/roofs_slate_eave_platforms", 31.0f, 6.2f, 6.5f, 1.15f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "roofs/roofs_rain_shed_canopy", 73.0f, 2.7f, 11.5f, 2.8f, levelHeightPx, "BackgroundMid", 2, new Color(0.92f, 0.95f, 0.98f, 0.95f));
                PlaceMapArt(ref idx, "roofs/roofs_chimney_masonry_bracket", 79.0f, 7.3f, 3.4f, 1.3f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "roofs/roofs_zipline_pylon", 85.5f, 2.6f, 2.4f, 3.8f, levelHeightPx, "Props", 1, Color.white);
            }
            else if (id == "sluice-run")
            {
                int wf = (int)(_visualTime * 8f) % 4;
                PlaceMapArt(ref idx, "sluice-run/sluice_rain_spillway_" + wf, 18.0f, 6.0f, 2.2f, 9.0f, levelHeightPx, "BackgroundMid", 1, new Color(0.85f, 0.92f, 0.98f, 0.65f));
                PlaceMapArt(ref idx, "sluice-run/sluice_rain_spillway_" + wf, 46.0f, 6.0f, 2.2f, 9.0f, levelHeightPx, "BackgroundMid", 1, new Color(0.85f, 0.92f, 0.98f, 0.65f));
                PlaceMapArt(ref idx, "sluice-run/sluice_weir_pier", 12.0f, 10.2f, 3.2f, 2.6f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.97f, 1f, 0.96f));
                PlaceMapArt(ref idx, "sluice-run/sluice_gate_wheel", 14.0f, 1.2f, 2.4f, 2.4f, levelHeightPx, "Props", 1, Color.white);
                PlaceMapArt(ref idx, "sluice-run/sluice_grate_runway", 35.0f, 8.95f, 4.2f, 0.45f, levelHeightPx, "Tiles", 2, Color.white);
            }
            else if (id == "stage-2")
            {
                PlaceMapArt(ref idx, "stage-2/stage_2_central_bridge_tiles", 32.0f, 7.2f, 9.2f, 2.6f, levelHeightPx, "BackgroundMid", 2, new Color(0.92f, 0.95f, 0.98f, 0.92f));
                PlaceMapArt(ref idx, "stage-2/stage_2_pillar", 24.0f, 13.5f, 1.3f, 2.2f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-2/stage_2_pillar", 35.0f, 13.5f, 1.3f, 2.2f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-2/stage_2_turret_pedestal", 52.0f, 10.2f, 3.2f, 1.7f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-2/stage_2_dual_lock_gate_0", 16.0f, 11.2f, 2.2f, 3.6f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "stage-2/stage_2_dual_lock_gate_1", 54.0f, 11.2f, 2.2f, 3.6f, levelHeightPx, "BackgroundMid", 2, Color.white);
            }
            else if (id == "sync")
            {
                PlaceMapArt(ref idx, "sync/sync_watch_window_frame", 10.5f, 3.8f, 9.5f, 4.8f, levelHeightPx, "BackgroundMid", 2, new Color(0.90f, 0.94f, 0.98f, 0.92f));
                PlaceMapArt(ref idx, "sync/sync_stacks_lightstrip", 21.0f, 10.8f, 8.0f, 0.65f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "sync/sync_grate_switchback_platforms", 15.5f, 9.05f, 4.5f, 0.65f, levelHeightPx, "Tiles", 2, Color.white);
            }
            else if (id == "stacks")
            {
                PlaceMapArt(ref idx, "stacks/stacks_gu_archive_desk", 6.2f, 10.7f, 2.1f, 2.5f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "stacks/stacks_baffle_bookshelf", 63.5f, 8.5f, 2.2f, 2.5f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stacks/stacks_baffle_bookshelf", 71.5f, 8.5f, 2.0f, 2.3f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stacks/stacks_book_cart", 66.5f, 16.5f, 2.2f, 2.0f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "stacks/stacks_shelf_grate_platforms", 19.0f, 8.95f, 5.2f, 1.0f, levelHeightPx, "Tiles", 2, Color.white);
            }
            else if (id == "pendulums")
            {
                PlaceMapArt(ref idx, "pendulums/pendulums_counterweight_beam", 34.0f, 7.15f, 7.2f, 1.15f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "pendulums/pendulums_twin_seal_gate_0", 51.0f, 10.0f, 1.6f, 4.2f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "pendulums/pendulums_twin_seal_gate_1", 52.0f, 10.0f, 1.6f, 4.2f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "pendulums/pendulums_baffle_plinth", 73.0f, 19.0f, 1.6f, 1.0f, levelHeightPx, "Tiles", 2, Color.white);
            }
            else if (id == "counterpoint")
            {
                PlaceMapArt(ref idx, "counterpoint/counterpoint_triple_gate_lintel", 35.0f, 1.5f, 4.2f, 2.4f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "counterpoint/counterpoint_alto_treble_grates", 14.5f, 7.15f, 6.2f, 1.0f, levelHeightPx, "Tiles", 2, Color.white);
                int gf = (int)(_visualTime * 6f) % 4;
                PlaceMapArt(ref idx, "counterpoint/counterpoint_resonator_glyphs_" + gf, 21.0f, 10.8f, 2.6f, 0.7f, levelHeightPx, "Props", 2, Color.white);
                PlaceMapArt(ref idx, "counterpoint/counterpoint_resonator_glyphs_" + gf, 32.0f, 10.8f, 2.6f, 0.7f, levelHeightPx, "Props", 2, Color.white);
            }
            else if (id == "stage-3")
            {
                PlaceMapArt(ref idx, "stage-3/stage_3_shield_parapet", 9.0f, 13.5f, 1.25f, 2.2f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-3/stage_3_shield_parapet", 36.0f, 13.5f, 1.25f, 2.2f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-3/stage_3_furnace_platforms", 37.0f, 8.2f, 9.2f, 1.4f, levelHeightPx, "Tiles", 2, Color.white);
            }
            else if (id == "casting")
            {
                PlaceMapArt(ref idx, "casting/casting_chain_catwalk_tiles", 65.0f, 10.1f, 6.8f, 1.15f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "casting/casting_slag_trough_islands", 22.0f, 11.1f, 5.5f, 1.0f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "casting/casting_slag_spikes", 13.5f, 12.2f, 2.4f, 1.0f, levelHeightPx, "Props", 1, Color.white);
                PlaceMapArt(ref idx, "casting/casting_red_pipe_exit", 88.0f, 9.2f, 9.5f, 2.2f, levelHeightPx, "BackgroundMid", 2, Color.white);
            }
            else if (id == "red-shift")
            {
                PlaceMapArt(ref idx, "red-shift/redshift_furnace_core_bg", 24.0f, 7.6f, 8.0f, 7.2f, levelHeightPx, "BackgroundMid", 1, new Color(0.86f, 0.80f, 0.78f, 0.88f));
                PlaceMapArt(ref idx, "red-shift/redshift_deflector_wings", 24.0f, 9.1f, 10.5f, 2.2f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "red-shift/redshift_shock_platforms", 12.0f, 9.95f, 5.2f, 0.85f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "red-shift/redshift_shock_platforms", 34.0f, 9.95f, 5.2f, 0.85f, levelHeightPx, "Tiles", 2, Color.white);
                int ef = (int)(_visualTime * 8f) % 4;
                PlaceMapArt(ref idx, "red-shift/redshift_ember_vent_" + ef, 24.0f, 7.6f, 1.8f, 2.1f, levelHeightPx, "Props", 2, Color.white);
            }
            else if (id == "stage-5")
            {
                PlaceMapArt(ref idx, "stage-5/stage_5_twin_chrono_gate_0", 26.0f, 6.2f, 1.8f, 4.4f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "stage-5/stage_5_twin_chrono_gate_1", 27.2f, 6.2f, 1.8f, 4.4f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "stage-5/stage_5_armored_rail_bridge", 40.5f, 7.1f, 9.8f, 2.4f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "stage-5/stage_5_oneway_rail_catwalk", 69.0f, 9.15f, 5.2f, 0.9f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-5/stage_5_console", 74.5f, 9.1f, 2.0f, 1.8f, levelHeightPx, "Props", 1, Color.white);
            }
            else if (id == "rift")
            {
                PlaceMapArt(ref idx, "rift/rift_cover_pier_0", 39.0f, 10.5f, 1.3f, 2.2f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "rift/rift_cover_pier_2", 56.0f, 10.5f, 1.3f, 2.2f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "rift/rift_viaduct_beam", 48.5f, 5.15f, 8.2f, 1.25f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "rift/rift_sleeper_platforms", 12.5f, 7.1f, 4.2f, 0.85f, levelHeightPx, "Tiles", 2, Color.white);
            }
            else if (id == "shards")
            {
                PlaceMapArt(ref idx, "shards/shards_fractured_rail_platforms", 54.0f, 8.1f, 7.0f, 1.0f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "shards/shards_rescue_alcove_props", 66.0f, 15.0f, 10.0f, 2.4f, levelHeightPx, "BackgroundMid", 2, new Color(0.95f, 0.90f, 0.84f, 0.92f));
                PlaceMapArt(ref idx, "shards/shards_signal_dam_glass_frame", 90.0f, 4.5f, 8.5f, 4.5f, levelHeightPx, "BackgroundMid", 2, Color.white);
            }
            else if (id == "mirror")
            {
                PlaceMapArt(ref idx, "mirror/mirror_back_grate_platforms", 35.0f, 8.15f, 5.4f, 0.95f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "mirror/mirror_seal_threshold_blocks", 51.5f, 11.1f, 2.3f, 1.1f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "mirror/mirror_vault_copper_facade", 77.5f, 5.2f, 7.6f, 3.2f, levelHeightPx, "BackgroundMid", 2, Color.white);
                int mf = (int)(_visualTime * 6f) % 4;
                PlaceMapArt(ref idx, "mirror/mirror_relay_tether_lamp_" + mf, 81.0f, 8.6f, 1.5f, 1.5f, levelHeightPx, "Props", 2, Color.white);
            }
            else if (id == "skyline")
            {
                PlaceMapArt(ref idx, "skyline/skyline_launch_beam_trim", 32.0f, 9.8f, 3.8f, 2.4f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "skyline/skyline_suspended_deck", 42.0f, 8.05f, 5.2f, 0.55f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "skyline/skyline_suspended_deck", 58.0f, 4.05f, 6.8f, 0.55f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "skyline/skyline_broken_bridge_cables", 76.0f, 5.5f, 7.5f, 3.8f, levelHeightPx, "BackgroundMid", 2, Color.white);
                int jf = (int)(_visualTime * 5f) % 4;
                PlaceMapArt(ref idx, "skyline/skyline_jammer_ring_pulse_" + jf, 58.0f, 8.0f, 8.4f, 8.4f, levelHeightPx, "BackgroundMid", 3, new Color(0.8f, 0.7f, 1f, 0.36f));
            }
            else if (id == "stairs")
            {
                PlaceMapArt(ref idx, "stairs/stairs_broadcast_speaker", 6.0f, 10.6f, 1.2f, 2.6f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "stairs/stairs_cover_parapet", 47.0f, 11.0f, 1.15f, 1.15f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stairs/stairs_cover_parapet", 84.0f, 6.0f, 1.15f, 1.15f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stairs/stairs_spear_balustrade", 84.5f, 10.2f, 7.5f, 1.2f, levelHeightPx, "Tiles", 2, Color.white);
            }
            else if (id == "vestry")
            {
                PlaceMapArt(ref idx, "vestry/vestry_prayer_pillar", 59.0f, 10.5f, 1.25f, 2.25f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "vestry/vestry_bell_grate_platforms", 69.0f, 7.2f, 8.8f, 1.3f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "vestry/vestry_bell_grate_platforms", 79.0f, 10.2f, 4.8f, 0.9f, levelHeightPx, "Tiles", 2, Color.white);
            }
            else if (id == "resonance")
            {
                PlaceMapArt(ref idx, "resonance/resonance_stone_lectern", 15.0f, 10.95f, 1.25f, 1.15f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "resonance/resonance_chime_platforms", 27.5f, 6.2f, 8.2f, 0.95f, levelHeightPx, "Tiles", 2, Color.white);
                int bf = (int)(_visualTime * 4f) % 4;
                PlaceMapArt(ref idx, "resonance/resonance_hanging_bell_" + bf, 27.0f, 2.2f, 3.0f, 3.8f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceMapArt(ref idx, "resonance/resonance_hanging_bell_" + ((bf + 2) % 4), 43.0f, 2.2f, 3.0f, 3.8f, levelHeightPx, "BackgroundMid", 2, Color.white);
            }
            else if (id == "stage-4")
            {
                PlaceMapArt(ref idx, "stage-4/stage_4_wing_platforms", 13.0f, 8.15f, 7.2f, 0.8f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-4/stage_4_wing_platforms", 26.0f, 8.15f, 7.2f, 0.8f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stage-4/stage_4_escape_well_arch", 36.0f, 11.4f, 3.6f, 4.6f, levelHeightPx, "BackgroundMid", 2, Color.white);
                int gf = (int)(_visualTime * 2f) % 2;
                bool bossDead = view.Boss != null && !view.Boss.Alive;
                PlaceMapArt(ref idx, "stage-4/stage_4_gear_c07_prop_" + gf, 20.0f, 13.55f, 1.15f, 1.15f, levelHeightPx, "Props", 1,
                    bossDead ? new Color(1f, 0.96f, 0.86f, 0.96f) : new Color(0.55f, 0.52f, 0.48f, 0.48f));
                for (int l = 0; l < 4; l++)
                    PlaceMapArt(ref idx, "stage-4/stage_4_four_district_return_lamps_" + l, 14.0f + l * 4.0f, 4.6f, 1.0f, 2.6f, levelHeightPx, "BackgroundMid", 2, Color.white);
            }
            else if (id == "knight")
            {
                int bf = (int)(_visualTime * 4f) % 4;
                // Grand Hall of Twelve Lamps: flanking swinging belfry bells & vaulted stone arches
                PlaceMapArt(ref idx, "resonance/resonance_hanging_bell_" + bf, 14.5f, 3.8f, 2.8f, 3.6f, levelHeightPx, "BackgroundMid", 2, new Color(0.92f, 0.88f, 0.82f, 0.92f));
                PlaceMapArt(ref idx, "resonance/resonance_hanging_bell_" + ((bf + 2) % 4), 35.5f, 3.8f, 2.8f, 3.6f, levelHeightPx, "BackgroundMid", 2, new Color(0.92f, 0.88f, 0.82f, 0.92f));
                PlaceMapArt(ref idx, "aqueduct/arch_trim_0", 25.0f, 3.6f, 4.4f, 4.2f, levelHeightPx, "BackgroundMid", 1, new Color(0.86f, 0.84f, 0.82f, 0.82f));
                int lf = (int)(_visualTime * 3f) % 2;
                PlaceMapArt(ref idx, "stage-1/signpost_lantern_" + lf, 8.0f, 8.9f, 1.3f, 2.2f, levelHeightPx, "Props", 1, Color.white);
                PlaceMapArt(ref idx, "stage-1/signpost_lantern_" + ((lf + 1) % 2), 37.5f, 11.9f, 1.3f, 2.2f, levelHeightPx, "Props", 1, Color.white);
                // Bespoke Gemini centerpiece chandelier in Resources/Art/Sliced/BossSkills/
                Sprite chandelier = LoadBossSkillSprite("boss_knight_grand_chandelier");
                if (chandelier != null)
                {
                    SpriteRenderer sr = GetOrAddRenderer(_mapArtRenderers, idx++, "KnightChandelier", _propsRoot, "BackgroundMid", 3);
                    sr.sprite = chandelier;
                    sr.color = Color.white;
                    sr.transform.position = WorldToUnity(25.0f * GameConstants.TileSize, 2.8f * GameConstants.TileSize, levelHeightPx);
                    sr.transform.rotation = Quaternion.identity;
                    Fit(sr, 7.5f, 4.0f);
                    sr.gameObject.SetActive(true);
                }
            }
            else if (id == OldCity.Tower)
            {
                int bf = (int)(_visualTime * 4f) % 4;
                PlaceMapArt(ref idx, "resonance/resonance_hanging_bell_" + bf, 17.5f, 3.8f, 2.8f, 3.6f, levelHeightPx, "BackgroundMid", 2, new Color(0.92f, 0.90f, 0.86f, 0.92f));
                PlaceMapArt(ref idx, "resonance/resonance_hanging_bell_" + ((bf + 2) % 4), 26.5f, 9.6f, 2.4f, 3.1f, levelHeightPx, "BackgroundMid", 2, new Color(0.88f, 0.86f, 0.82f, 0.88f));
                PlaceMapArt(ref idx, "stairs/stairs_cover_parapet", 12.5f, 17.0f, 2.05f, 1.1f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "stairs/stairs_cover_parapet", 21.5f, 11.0f, 2.05f, 1.1f, levelHeightPx, "Tiles", 2, Color.white);
                int lf = (int)(_visualTime * 3f) % 2;
                PlaceMapArt(ref idx, "stage-1/signpost_lantern_" + lf, 7.5f, 26.8f, 1.4f, 2.4f, levelHeightPx, "Props", 1, Color.white);
            }
            else if (id == OldCity.Pool)
            {
                PlaceMapArt(ref idx, "aqueduct/arch_trim_0", 10.0f, 8.8f, 3.0f, 3.0f, levelHeightPx, "BackgroundMid", 1, new Color(0.84f, 0.88f, 0.92f, 0.85f));
                PlaceMapArt(ref idx, "aqueduct/arch_trim_1", 14.5f, 7.65f, 6.2f, 1.6f, levelHeightPx, "BackgroundMid", 1, new Color(0.84f, 0.88f, 0.92f, 0.85f));
                PlaceMapArt(ref idx, "aqueduct/arch_trim_2", 19.0f, 8.8f, 3.0f, 3.0f, levelHeightPx, "BackgroundMid", 1, new Color(0.84f, 0.88f, 0.92f, 0.85f));
                PlaceMapArt(ref idx, "canal/baffle_block", 20.5f, 17.0f, 2.05f, 1.12f, levelHeightPx, "Tiles", 2, Color.white);
                int wf = (int)(_visualTime * 8f) % 4;
                PlaceMapArt(ref idx, "aqueduct/water_culvert_" + wf, 23.0f, 16.9f, 2.2f, 1.25f, levelHeightPx, "Props", 2, new Color(0.95f, 0.98f, 1f, 0.94f));
                PlaceMapArt(ref idx, "aqueduct/water_culvert_" + wf, 40.5f, 16.9f, 2.2f, 1.25f, levelHeightPx, "Props", 2, new Color(0.95f, 0.98f, 1f, 0.94f));
            }
            else if (id == OldCity.Shaft)
            {
                PlaceMapArt(ref idx, "canal/baffle_block", 14.5f, 29.0f, 2.05f, 1.12f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "canal/baffle_block", 23.5f, 29.0f, 2.05f, 1.12f, levelHeightPx, "Tiles", 2, Color.white);
                PlaceMapArt(ref idx, "canal/shaft_grate_1", 15.0f, 18.05f, 3.4f, 1.25f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.98f, 1f, 0.92f));
                PlaceMapArt(ref idx, "canal/shaft_grate_1", 17.0f, 22.05f, 3.4f, 1.25f, levelHeightPx, "Tiles", 2, new Color(0.95f, 0.98f, 1f, 0.92f));
                int jf = (int)(_visualTime * 10f) % 4;
                PlaceMapArt(ref idx, "canal/sluice_jet_" + jf, 24.5f, 17.6f, 2.6f, 1.5f, levelHeightPx, "Props", 2, new Color(0.95f, 0.98f, 1f, 0.92f));
            }
            else if (id == OldCity.FurnaceWell || id == OldCity.SpireShaft || OldCity.IsParkour(id))
            {
                RenderExpansionProps(ref idx, id, levelHeightPx);
            }
            HideTail(_mapArtRenderers, idx);
        }

        private Vector3 AlignFeet(SpriteRenderer actor, Vector3 center, float height, bool grounded, int frameIndex)
        {
            if (!grounded || _art.IsOverride(actor.sprite)) return center;
            var frame = actor.sprite;
            float sole = frame.rect.height == 252 ? 110f : frameIndex / 8 == 1 ? 112f : 115f;
            float offset = sole * actor.transform.localScale.y / frame.pixelsPerUnit;
            return center + Vector3.up * (offset - height / (2f*GameConstants.TileSize));
        }

        private SpriteRenderer _terminal;
        public void SetTerminal(WorldView view,bool visible,bool linked)
        {
            if (!visible)
            {
                if (_terminal!=null) _terminal.gameObject.SetActive(false);
                return;
            }
            if (_terminal==null) _terminal=CreateSpriteObject("Radio",_actorsRoot,"VFX",8,_art.WhitePixel);
            _terminal.gameObject.SetActive(true);
            _terminal.sprite=Art02.Get(linked?"Chrono_Status_0_5":"Chrono_Status_0_2");
            _terminal.color=linked?ProceduralPixelArtFactory.HeroCyan:ProceduralPixelArtFactory.AmberWarn;
            _terminal.transform.position=WorldToUnity(view.SpawnWorld.X+34,view.SpawnWorld.Y-42,
                view.Level.Height*GameConstants.TileSize);
            Fit(_terminal,.72f,.72f);
        }

        public void SetStoryPose(SpriteAnimationLibrary.Motion motion)
        {
            _playerRenderer.sprite=Animations.Hero(motion,false);
        }

        private void RenderPlayer(PlayerView p, float alpha, float dt, float levelHeightPx)
        {
            if (p == null)
            {
                _playerRenderer.gameObject.SetActive(false);
                _playerScarfLine.gameObject.SetActive(false);
                _playerSlashRenderer.gameObject.SetActive(false);
                return;
            }

            float px = Mathf.Lerp(p.PrevX, p.X, alpha);
            float py = Mathf.Lerp(p.PrevY, p.Y, alpha);
            Vector3 center = SimRectToUnityCenter(px, py, p.W, p.H, levelHeightPx);
            int facing = p.Facing == 0 ? 1 : (p.Facing > 0 ? 1 : -1);

            _playerMotion.Advance(p.Alive ? p.Anim : PlayerAnimState.Dead, dt);
            _ridePhase=0;
            _playerRenderer.sprite = Animations.Hero(_playerMotion, false);
            _playerRenderer.gameObject.SetActive(p.Alive || _playerMotion.Age < 8f / 24f);
            _playerRenderer.transform.position = center;
            float sx = (p.SquashX > 0.05f ? p.SquashX : 1f) * facing;
            float sy = p.SquashY > 0.05f ? p.SquashY : 1f;
            _playerRenderer.transform.localScale = new Vector3(sx, sy, 1f);

            int combatFrame = Mathf.Clamp((int)((14 - p.SlashTimer * 120 + .01f) * 6 / 14), 0, 5);
            if (p.Alive && (p.Strike != StrikeKind.None || p.ChargeTicks >= 18 || p.CounterTicks > 36 || _finishUntil > _visualTime))
            {
                _playerRenderer.sprite = _finishUntil > _visualTime ? Art02.Get("Hero_Finish_0_" + Mathf.Clamp(5 - (int)((_finishUntil - _visualTime)*20),0,5))
                    : p.Strike != StrikeKind.None ? CombatPose(p.Strike, combatFrame)
                    : p.CounterTicks > 36 ? Art02.Get("Hero_Dash_1_" + (54-p.CounterTicks)/3)
                    : Art02.Get(p.ChargeTicks < 60 ? "Hero_Charge_0_" + (p.ChargeTicks-18)/7 : "Hero_Charge_1_" + (int)(_visualTime*10)%6);
                Fit(_playerRenderer, facing * 1.22f, 1.4f);
            }
            // Keep the sole on the collision plane even during landing squash.
            center = AlignFeet(_playerRenderer,center,p.H,p.Grounded && p.Alive,_playerMotion.Index);
            _playerRenderer.transform.position = center;
            // Invuln blink & dash glow
            bool blinkOff = !ReduceFlash && p.InvulnTimer > 0f && (Mathf.FloorToInt(_visualTime * 24f) % 2 == 0);
            if (p.Dashing)
            {
                _playerRenderer.color = ProceduralPixelArtFactory.CyanHighlight;
            }
            else if (blinkOff)
            {
                _playerRenderer.color = new Color(1f, 1f, 1f, 0.35f);
            }
            else
            {
                _playerRenderer.color = Color.white;
            }

            // 6-node Verlet scarf anchored at player neck
            Vector2 neckAnchor = new Vector2(center.x - facing * 0.14f, center.y + 0.18f);
            UpdateVerletScarf(_playerScarfPos, _playerScarfOld, ref _playerScarfReady, neckAnchor, facing, dt);
            _playerScarfLine.gameObject.SetActive(p.Alive);
            if (p.Alive)
            {
                ApplyScarfToLine(_playerScarfLine, _playerScarfPos);
            }

            // Slash arc VFX
            bool showSlash = p.Alive && p.SlashTimer > 0f;
            _playerSlashRenderer.gameObject.SetActive(showSlash);
            if (showSlash)
            {
                _playerSlashRenderer.sprite = Blade(p.Strike, combatFrame);
                Vector2 dir = SimDirToUnity(p.SlashDirX, p.SlashDirY);
                if (dir.sqrMagnitude < 0.0001f) dir = new Vector2(facing, 0f);
                dir.Normalize();
                float deg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                _playerSlashRenderer.transform.position = center + new Vector3(dir.x * 0.45f, dir.y * 0.45f, 0f);
                _playerSlashRenderer.transform.rotation = Quaternion.Euler(0f, 0f, deg);
                _playerSlashRenderer.transform.localScale = Vector3.one * 1.9f;
                _playerSlashRenderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(p.SlashTimer * 8f));
            }
        }

        private static Sprite CombatPose(StrikeKind strike, int frame)
        {
            string row = strike switch
            {
                StrikeKind.Air => "Hero_Air_0", StrikeKind.Plunge => "Hero_Air_1",
                StrikeKind.Rising => "Hero_Air_2", StrikeKind.Dash => "Hero_Dash_0",
                StrikeKind.Riposte => "Hero_Dash_2", StrikeKind.Charged => "Hero_Charge_2",
                StrikeKind.Second => "Hero_Chain_1", StrikeKind.Finisher => "Hero_Chain_2",
                _ => "Hero_Chain_0"
            };
            return Art02.Get(row + "_" + frame);
        }

        private static Sprite Blade(StrikeKind strike, int frame)
        {
            int row = strike == StrikeKind.Dash ? 3 : strike == StrikeKind.Second || strike == StrikeKind.Rising ? 1 :
                strike == StrikeKind.Finisher || strike == StrikeKind.Charged ? 2 : 0;
            return Art02.Get($"Blade_FX_{row}_{frame}");
        }

        private void RenderEcho(EchoView echo, float alpha, float dt, float levelHeightPx)
        {
            var samples = echo?.RecordingPath;
            bool preview = samples != null && samples.Count > 0;
            _pathStart.enabled = _pathEnd.enabled = preview;
            if (preview)
            {
                _pathStart.sprite = Art02.Get("Echo_Path_0_5");
                _pathEnd.sprite = Art02.Get("Echo_Path_1_5");
                Fit(_pathStart,.48f,.48f);
                Fit(_pathEnd,.48f,.48f);
                Vec2 first = samples[0], last = samples[samples.Count - 1];
                _pathStart.transform.position = WorldToUnity(first.X, first.Y, levelHeightPx);
                _pathEnd.transform.position = WorldToUnity(last.X, last.Y, levelHeightPx);
            }
            if (echo == null)
            {
                _echoMotion = default;
                _echoRenderer.gameObject.SetActive(false);
                _echoScarfLine.gameObject.SetActive(false);
                _echoSlashRenderer.gameObject.SetActive(false);
                _echoPathLine.gameObject.SetActive(false);
                return;
            }

            // Recorded path trail LineRenderer (shown during recording or active replay)
            IReadOnlyList<Vec2> path = echo.RecordingPath;
            if (path != null && path.Count >= 2)
            {
                _echoPathLine.gameObject.SetActive(true);
                int stride = Mathf.Max(1, path.Count / 64);
                int pts = (path.Count + stride - 1) / stride;
                if (pts < 2) pts = 2;
                _echoPathLine.positionCount = pts;
                int outIdx = 0;
                for (int i = 0; i < path.Count && outIdx < pts; i += stride)
                {
                    Vec2 pt = path[i];
                    _echoPathLine.SetPosition(outIdx++, WorldToUnity(pt.X, pt.Y, levelHeightPx));
                }
                if (outIdx < pts)
                {
                    Vec2 last = path[path.Count - 1];
                    _echoPathLine.SetPosition(outIdx, WorldToUnity(last.X, last.Y, levelHeightPx));
                }
            }
            else
            {
                _echoPathLine.gameObject.SetActive(false);
            }

            if (!echo.Active)
            {
                _echoMotion = default;
                _echoRenderer.gameObject.SetActive(false);
                _echoScarfLine.gameObject.SetActive(false);
                _echoSlashRenderer.gameObject.SetActive(false);
                _echoScarfReady = false;
                return;
            }

            float ex = Mathf.Lerp(echo.PrevX, echo.X, alpha);
            float ey = Mathf.Lerp(echo.PrevY, echo.Y, alpha);
            Vector3 center = SimRectToUnityCenter(ex, ey, echo.W, echo.H, levelHeightPx);
            int facing = echo.Facing == 0 ? 1 : (echo.Facing > 0 ? 1 : -1);

            _echoMotion.Advance(echo.Anim, dt);
            _echoRenderer.sprite = Animations.Hero(_echoMotion, true);
            _echoRenderer.gameObject.SetActive(true);
            _echoRenderer.transform.position = center;
            _echoRenderer.transform.localScale = new Vector3(facing, 1f, 1f);
            if (echo.SlashActive)
            {
                _echoRenderer.sprite = CombatPose(echo.Strike, Mathf.Min(5, _echoMotion.SlashFrame));
                Fit(_echoRenderer, facing * 1.22f, 1.4f);
            }
            center = AlignFeet(_echoRenderer,center,echo.H,echo.Grounded,_echoMotion.Index);
            _echoRenderer.transform.position = center;
            float shimmer = 0.72f + Mathf.Sin(_visualTime * 18f) * 0.14f;
            _echoRenderer.color = new Color(0.82f, 0.42f, 1f, shimmer);
            _scan.transform.localPosition = new Vector3(0f, Mathf.Repeat(_visualTime * 1.8f, 1f) - 0.5f, 0f);
            _scan.color = new Color(0.85f, 0.63f, 1f, shimmer * 0.7f);

            Vector2 neck = new Vector2(center.x - facing * 0.14f, center.y + 0.18f);
            UpdateVerletScarf(_echoScarfPos, _echoScarfOld, ref _echoScarfReady, neck, facing, dt);
            _echoScarfLine.gameObject.SetActive(true);
            ApplyScarfToLine(_echoScarfLine, _echoScarfPos);

            _echoSlashRenderer.gameObject.SetActive(echo.SlashActive);
            if (echo.SlashActive)
            {
                _echoSlashRenderer.sprite = Blade(echo.Strike, Mathf.Min(5, _echoMotion.SlashFrame));
                Vector2 dir = SimDirToUnity(echo.SlashDirX, echo.SlashDirY);
                if (dir.sqrMagnitude < 0.0001f) dir = new Vector2(facing, 0f);
                dir.Normalize();
                float deg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                _echoSlashRenderer.transform.position = center + new Vector3(dir.x * 0.45f, dir.y * 0.45f, 0f);
                _echoSlashRenderer.transform.rotation = Quaternion.Euler(0f, 0f, deg);
            }
        }

        private void ShowJamField(int index, Vector3 center, float progress)
        {
            if (index == _jamFields.Count)
            {
                var color = ProceduralPixelArtFactory.EchoViolet;
                var ring = CreateLineObject("JamField", _vfxRoot, "VFX", 12, .04f, .04f, color, color);
                ring.loop = true;
                ring.useWorldSpace = false;
                ring.positionCount = 64;
                for (int k=0; k<64; k++)
                {
                    float angle = k * Mathf.PI / 32;
                    ring.SetPosition(k, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) *
                        (GameWorld.JamRadius / GameConstants.TileSize));
                }
                _jamFields.Add(ring);
            }
            var field = _jamFields[index];
            field.gameObject.SetActive(true);
            field.transform.position = center;
            field.widthMultiplier = 1f + progress;
            Color tint = ProceduralPixelArtFactory.EchoViolet;
            tint.a = .35f + progress * .5f;
            field.startColor = field.endColor = tint;
        }

        private void RenderEnemies(IReadOnlyList<EnemyView> enemies, float alpha, float levelHeightPx)
        {
            int count = enemies != null ? enemies.Count : 0;
            int jamCount = 0;
            Vector3? relay = null, guard = null;
            for (int i = 0; i < count; i++)
            {
                EnemyView e = enemies[i];
                var warn = GetOrAddRenderer(_warnings,i,"Warning",_actorsRoot,"VFX",20);
                bool hammerWarn = e.Id=="dojo-hammer" || e.Id=="knight";
                bool lockOn = e.Id=="dojo-drone";
                warn.gameObject.SetActive(e.Alive && e.Telegraph > 0 && !e.Stunned && (hammerWarn || lockOn || e.Kind == EnemyKind.Stalker));
                if (warn.gameObject.activeSelf)
                {
                    int sign = hammerWarn ? 0 : lockOn ? 1 : 2;
                    warn.sprite = Art02.Get($"Threat_Signs_{sign}_{Mathf.Min(5,(int)(e.Telegraph*6))}");
                    warn.transform.position = WorldToUnity(e.X+e.W/2+(e.Sweeping ? e.Facing*64 : sign==2 ? e.Facing*70 : 0), e.Y+(lockOn ? e.H/2 : e.H), levelHeightPx);
                    if (hammerWarn) warn.transform.position = WorldToUnity(e.DangerX,e.DangerY+e.H/2,levelHeightPx);
                    Fit(warn,e.Sweeping ? 4f : hammerWarn ? 170f/32 : lockOn ? 1.6f : 3f,1.2f);
                    if(sign==2)
                    {
                        bool rising=e.HunterAction==HunterMove.Rising;
                        bool leap=e.HunterAction==HunterMove.Pounce;
                        float reach=rising?26:leap?110:e.HunterAction==HunterMove.Thrust?118:34;
                        warn.transform.position=WorldToUnity(e.X+e.W/2+e.Facing*reach/2,
                            e.Y+e.H-(rising?54:leap?28:0),levelHeightPx);
                        Fit(warn,reach/32f,rising?2.5f:leap?1.8f:1.1f);
                    }
                }
                SpriteRenderer sr = GetOrAddRenderer(_enemyRenderers, i, "Enemy", _actorsRoot, "Enemies", 5);
                SpriteRenderer shieldSr = GetOrAddRenderer(_enemyShieldRenderers, i, "EnemyShieldArc", _actorsRoot, "Enemies", 7);

                string state = e.Alive ? e.State : "dead";
                if (_enemyTimes.Count <= i) _enemyTimes.Add((e.Id, state, _visualTime));
                if (_enemyTimes[i].id != e.Id || _enemyTimes[i].state != state)
                    _enemyTimes[i] = (e.Id, state, _visualTime);
                float age = _visualTime - _enemyTimes[i].start;
                if (!e.Alive && e.Id == "knight" && !EnemyAtlas.Has("Zhou"))
                {
                    shieldSr.gameObject.SetActive(false);
                    sr.gameObject.SetActive(true);
                    sr.sprite = Art02.Get("M1_Zhou" + Mathf.Clamp((int)(age * 8), 0, 3));
                    sr.color = Color.white;
                    // The 680 x 765 sheets share a ground line at row 704.
                    const float height = 2.4f;
                    Fit(sr, (e.Facing < 0 ? -1 : 1) * height * 680f / 765f, height);
                    sr.transform.position = WorldToUnity(e.X + e.W / 2, e.Y + e.H, levelHeightPx)
                        + Vector3.up * (height * (704f / 765f - .5f));
                    continue;
                }
                if (!e.Alive && e.Id != "knight" && age >= 0.42f)
                {
                    sr.gameObject.SetActive(false);
                    shieldSr.gameObject.SetActive(false);
                    continue;
                }

                sr.gameObject.SetActive(true);
                float ex = Mathf.Lerp(e.PrevX, e.X, alpha);
                float ey = Mathf.Lerp(e.PrevY, e.Y, alpha);
                Vector3 center = SimRectToUnityCenter(ex, ey, e.W, e.H, levelHeightPx);
                int facing = e.Facing == 0 ? 1 : (e.Facing > 0 ? 1 : -1);

                if (!EnemyAtlas.Draw(sr, e, age, facing, center))
                {
                    sr.sprite = Animations.Enemy(e, age);
                    sr.transform.position = center;
                    sr.transform.localScale = new Vector3(facing, 1f, 1f);

                    if (lockOn && e.Alive && !e.Stunned && e.Telegraph > 0)
                        ShowJamField(jamCount++, center, e.Telegraph);
                    if (e.Reinforced) guard = center;
                    if (e.Alive && e.Id == "relay") relay = center;

                    if (e.Id == "dojo-dummy")
                    {
                        sr.sprite = Art02.Get("Training_Props_0_" + (e.HitFlash > 0 ? 3 : 0));
                        Fit(sr, 1, 1.15f);
                    }
                    if (e.Id == "relay")
                    {
                        int pose = !e.Alive ? 3 : e.Telegraph > 0 ? 2 : 0;
                        sr.sprite = Art02.Get($"Relay_Warden_{pose}_{(int)(age*12)%6}");
                        Fit(sr, facing*1.5f,1.5f);
                    }
                    if (e.Id == "knight")
                    {
                        int frame = e.Telegraph > 0 ? Mathf.Min(5, (int)(6 * e.Telegraph)) : (int)(age * 10) % 6;
                        string atlas = (e.Stunned || e.HitFlash > 0f) ? "Knight_Reactions" : "Pendulum_Knight";
                        int row = e.Stunned ? 1 : e.HitFlash > 0f ? 0 : e.Telegraph > 0 ? 2 : e.State == "recover" ? 3 : 0;
                        sr.sprite = Art02.Get($"{atlas}_{row}_{frame}");
                        Fit(sr, facing * 2.1f, 2.1f);
                    }
                    else if (e.Id == "dojo-hammer" || e.Id == "dojo-drone")
                    {
                        bool hammer = e.Id == "dojo-hammer";
                        int frame = !e.Alive ? Mathf.Min(5,(int)(age * 24)) : e.Telegraph > 0 ? Mathf.Min(5,(int)(6*e.Telegraph)) : (int)(age*10)%6;
                        string atlas = hammer ? "Hammer_Guard" : "Jammer_Drone";
                        int row = e.Telegraph > 0 ? 2 : e.State == "recover" ? 3 : 0;
                        if (e.Stunned || !e.Alive) { atlas = "Enemy_Reactions"; row = (hammer ? 0 : 2) + (e.Alive ? 0 : 1); }
                        sr.sprite = Art02.Get($"{atlas}_{row}_{frame}");
                        Fit(sr, facing * (hammer ? 1.6f : 1.1f), hammer ? 1.6f : 1.1f);
                    }
                }
                if (e.HitFlash > 0f) sr.color = ProceduralPixelArtFactory.CyanHighlight;
                else if (e.Stunned) sr.color = ProceduralPixelArtFactory.AmberWarn;
                else if (e.Telegraph > 0f) sr.color = Color.Lerp(Color.white, ProceduralPixelArtFactory.HostileVermilion, 0.55f);
                else sr.color = Color.white;

                bool showShield = e.Alive && e.Kind == EnemyKind.Shield && e.ShieldActive;
                shieldSr.gameObject.SetActive(showShield);
                if (showShield)
                {
                    shieldSr.sprite = Animations.Fx(7, 4 + (int)(_visualTime * 10f) % 4, _art.ShieldArc);
                    shieldSr.transform.position = center + new Vector3(facing * 0.48f, 0f, 0f);
                    shieldSr.transform.localScale = new Vector3(facing, 0.85f, 1f);
                    shieldSr.color = ProceduralPixelArtFactory.HeroCyan;
                }
            }
            HideTailLines(_jamFields, jamCount);
            _relayLink.gameObject.SetActive(relay.HasValue && guard.HasValue);
            if (relay.HasValue && guard.HasValue)
            {
                _relayLink.SetPosition(0,relay.Value);
                _relayLink.SetPosition(1,guard.Value);
            }
            HideTail(_warnings,count);
            HideTail(_enemyRenderers, count);
            HideTail(_enemyShieldRenderers, count);
        }

        private static void Fit(SpriteRenderer sr, float width, float height)
        {
            Vector2 size = sr.sprite.rect.size / sr.sprite.pixelsPerUnit;
            sr.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
        }

        private void Piece(int slot, int index, float x, float y, float size, float angle = 0f)
        {
            SpriteRenderer sr = _parts[slot];
            sr.sprite = Animations.Part(index);
            sr.transform.localPosition = new Vector3(x, y, 0f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            sr.color = _bossRenderer.color;
            Fit(sr, size, size);
        }

        private void Assemble(BossView boss, int phase, int facing, Vector3 position)
        {
            if (EnemyAtlas.Has("Archon") && !_art.IsOverride(_art.BossArchon))
            {
                _bossRenderer.gameObject.SetActive(true);
                _assembly.gameObject.SetActive(true);
                _assembly.position = position;
                _assembly.localScale = new Vector3(facing, 1, 1);
                EnemyAtlas.DrawBoss(_bossRenderer, _parts, boss, _visualTime, facing);
                return;
            }
            foreach (var part in _parts) part.enabled = true;
            bool modular = Animations.HasBody(phase);
            _bossRenderer.gameObject.SetActive(!modular);
            _assembly.gameObject.SetActive(modular);
            if (!modular) return;
            _assembly.position = position;
            _assembly.localScale = new Vector3(facing, 1f, 1f);
            float pulse = Mathf.Sin(_visualTime * 7f);
            bool charge = boss.State == "telegraph_lance" || boss.State == "lance_lunge";
            float aim = charge ? Mathf.Atan2(-Mathf.Sin(boss.LanceAngle),
                facing * Mathf.Cos(boss.LanceAngle)) : 0.18f;
            float reach = boss.State == "lance_lunge" ? 1.15f : 0.7f;
            Piece(0, 12 + phase, 0f, 0.28f, 2.35f, _visualTime * (phase == 1 ? -65f : 26f));
            Piece(1, 8, -0.22f, -0.55f, 1.05f);
            Piece(2, 9, 0.21f, -0.55f, 1.05f);
            Piece(3, 6 + phase, -0.43f, 0.08f, 0.91f, -10f);
            Piece(4, phase, 0f, 0.16f, 1.1f);
            Piece(5, 2 + phase, 0.08f, 0.74f + pulse * 0.015f, 0.69f);
            Piece(6, 4 + phase, 0.37f, 0.08f, 0.89f, charge ? 55f : 15f);
            Piece(7, charge ? 11 : 10, 0.48f + Mathf.Cos(aim) * reach,
                -0.13f + Mathf.Sin(aim) * reach, 2.35f, aim * Mathf.Rad2Deg);
            if (_parts[7].sprite == _art.WhitePixel)
            {
                Fit(_parts[7], 2.35f, 0.06f);
                _parts[7].color = charge ? Color.red : Color.white;
            }
            _parts[8].enabled = phase == 1;
            if (phase == 1) Piece(8, 15, 0.17f, 0.16f, 0.52f + pulse * 0.05f);
        }

        private void RenderBoss(BossView boss, float alpha, float levelHeightPx)
        {
            if (boss == null || !boss.Active || !boss.Alive)
            {
                _assembly.gameObject.SetActive(false);
                _bossRenderer.gameObject.SetActive(false);
                _bossShieldRenderer.gameObject.SetActive(false);
                _charge.gameObject.SetActive(false);
            _bossLanceLine.gameObject.SetActive(false);
                return;
            }

            float bx = Mathf.Lerp(boss.PrevX, boss.X, alpha);
            float by = Mathf.Lerp(boss.PrevY, boss.Y, alpha);
            Vector3 center = SimRectToUnityCenter(bx, by, boss.W, boss.H, levelHeightPx);
            int facing = boss.Facing == 0 ? -1 : (boss.Facing > 0 ? 1 : -1);

            Vector3 jitter = boss.StaggerTimer > 0f
                ? new Vector3(Mathf.Sin(_visualTime * 55f) * 0.08f, 0f, 0f)
                : Vector3.zero;
            _bossRenderer.transform.position = center + jitter;
            _bossRenderer.transform.localScale = new Vector3(facing, 1f, 1f);

            if (boss.HitFlash > 0f) _bossRenderer.color = Color.white;
            else if (boss.StaggerTimer > 0f) _bossRenderer.color = ProceduralPixelArtFactory.AmberWarn;
            else if (boss.Phase >= 2) _bossRenderer.color = Color.Lerp(Color.white, ProceduralPixelArtFactory.HostileVermilion, 0.35f);
            else _bossRenderer.color = Color.white;

            int phase = boss.Phase >= 2 ? 1 : 0;
            Assemble(boss, phase, facing, center + jitter);
            // Boss front shield arc
            _bossShieldRenderer.gameObject.SetActive(boss.ShieldActive);
            if (boss.ShieldActive)
            {
                _bossShieldRenderer.transform.position = center + new Vector3(facing * 0.92f, 0f, 0f);
                _bossShieldRenderer.sprite = phase == 1 && !_art.IsOverride(_art.ShieldArc)
                    ? Animations.Part(14) : _art.ShieldArc;
                _bossShieldRenderer.color = phase == 1 ? Color.white : ProceduralPixelArtFactory.HostileVermilion;
                Fit(_bossShieldRenderer, facing * 1.55f, 1.85f);
            }

            // Boss lance telegraph line
            bool showTelegraph = boss.State == "telegraph_lance" && boss.Telegraph > 0.01f;
            _charge.gameObject.SetActive(showTelegraph && !ReduceFlash);
            _bossLanceLine.gameObject.SetActive(showTelegraph);
            if (showTelegraph)
            {
                // LanceAngle is atan2(dy, dx) in Y-down simulation space -> negate sin for Y-up Unity
                Vector3 dir = new Vector3(Mathf.Cos(boss.LanceAngle), -Mathf.Sin(boss.LanceAngle), 0f);
                Vector3 start = center + dir * 0.8f;
                Vector3 end = center + dir * 11.5f;
                _charge.sprite = Art02.Get("Boss_VFX_0_" + Mathf.Clamp((int)(boss.Telegraph * 6), 0, 5));
                _charge.transform.position = start + dir;
                _charge.flipX = dir.x > 0;
                Fit(_charge, 2, 1);
                _bossLanceLine.SetPosition(0, start);
                _bossLanceLine.SetPosition(1, end);
                float pulseWidth = 0.05f + Mathf.Clamp01(boss.Telegraph) * 0.09f;
                _bossLanceLine.startWidth = pulseWidth;
                _bossLanceLine.endWidth = pulseWidth * 0.4f;
            }
        }

        private void RenderBullets(IReadOnlyList<BulletView> bullets, float alpha, float levelHeightPx)
        {
            int used = 0;
            int count = bullets != null ? bullets.Count : 0;
            for (int i = 0; i < count; i++)
            {
                BulletView b = bullets[i];
                if (!b.Active) continue;

                SpriteRenderer sr = GetOrAddRenderer(_bulletRenderers, used, "Bullet", _vfxRoot, "VFX", 15);
                sr.gameObject.SetActive(true);
                float bx = Mathf.Lerp(b.PrevX, b.X, alpha);
                float by = Mathf.Lerp(b.PrevY, b.Y, alpha);
                sr.transform.position = WorldToUnity(bx, by, levelHeightPx);

                if (b.Parried || b.Owner == BulletOwner.Player) sr.sprite = _art.BulletParried;
                else if (b.Owner == BulletOwner.Echo) sr.sprite = _art.BulletEcho;
                else sr.sprite = _art.BulletEnemy;

                bool friendly = b.Parried || b.Owner != BulletOwner.Enemy;
                sr.sprite = Animations.Fx(6, (friendly ? 4 : 0) + (int)(_visualTime * 18f) % 4, sr.sprite);
                sr.flipX = friendly ? b.X > b.PrevX : b.X < b.PrevX;
                sr.color = b.Owner == BulletOwner.Echo ? ProceduralPixelArtFactory.EchoViolet : Color.white;
                float scale = Mathf.Clamp((b.Radius * 2f) / 14f, 0.7f, 1.8f);
                Fit(sr, scale * 0.55f, scale * 0.55f);
                if (!friendly && pulse!=null && b.Radius>=8)
                {
                    sr.sprite=effects[5,(int)(_visualTime*20)%8];
                    Fit(sr,b.Radius*.082f,b.Radius*.082f);
                }
                else if (b.Radius == 9f)
                {
                    sr.sprite = Art02.Get($"Clock_Ring_{(friendly ? 2 : 1)}_{(int)(_visualTime*16)%6}");
                    Fit(sr,.8f,.8f);
                }
                used++;
            }
            HideTail(_bulletRenderers, used);
        }

        private void RenderXRayOverlay(WorldView view, float alpha, float levelHeightPx)
        {
            if (!ShowXRay)
            {
                HideTailLines(_xrayLines, 0);
                return;
            }

            int lineIdx = 0;

            // Player AABB (cyan)
            if (view.Player != null)
            {
                float px = Mathf.Lerp(view.Player.PrevX, view.Player.X, alpha);
                float py = Mathf.Lerp(view.Player.PrevY, view.Player.Y, alpha);
                DrawXRayRect(ref lineIdx, px, py, view.Player.W, view.Player.H, levelHeightPx, ProceduralPixelArtFactory.HeroCyan);
            }

            // Echo AABB (violet)
            if (view.Echo != null && view.Echo.Active)
            {
                float ex = Mathf.Lerp(view.Echo.PrevX, view.Echo.X, alpha);
                float ey = Mathf.Lerp(view.Echo.PrevY, view.Echo.Y, alpha);
                DrawXRayRect(ref lineIdx, ex, ey, view.Echo.W, view.Echo.H, levelHeightPx, ProceduralPixelArtFactory.EchoViolet);
            }

            // Enemies AABBs (vermilion)
            for (int i = 0; i < view.Enemies.Count; i++)
            {
                EnemyView e = view.Enemies[i];
                if (!e.Alive) continue;
                float ex = Mathf.Lerp(e.PrevX, e.X, alpha);
                float ey = Mathf.Lerp(e.PrevY, e.Y, alpha);
                DrawXRayRect(ref lineIdx, ex, ey, e.W, e.H, levelHeightPx, ProceduralPixelArtFactory.HostileVermilion);
                var hit=e.HitArea;
                if (hit.W>0) DrawXRayRect(ref lineIdx,hit.X,hit.Y,hit.W,hit.H,levelHeightPx,Color.yellow);
                if ((e.Id=="knight" || e.Id=="dojo-hammer") && e.Telegraph>0 && !e.Stunned)
                {
                    var zone=HammerZone.Bounds(e.DangerX,e.DangerY,e.Sweeping);
                    DrawXRayRect(ref lineIdx,zone.X,zone.Y,zone.W,zone.H,levelHeightPx,Color.yellow);
                }
            }

            // Boss AABB (crimson)
            if (view.Boss != null && view.Boss.Active && view.Boss.Alive)
            {
                var blade=view.Boss.Blade;
                if (blade.W>0) DrawXRayRect(ref lineIdx,blade.X,blade.Y,blade.W,blade.H,levelHeightPx,Color.yellow);
                float bx = Mathf.Lerp(view.Boss.PrevX, view.Boss.X, alpha);
                float by = Mathf.Lerp(view.Boss.PrevY, view.Boss.Y, alpha);
                DrawXRayRect(ref lineIdx, bx, by, view.Boss.W, view.Boss.H, levelHeightPx, ProceduralPixelArtFactory.AmberWarn);
            }

            // Turret LOS debug rays
            for (int i = 0; i < view.Rays.Count; i++)
            {
                RayDebug r = view.Rays[i];
                Color col = r.Hit ? ProceduralPixelArtFactory.HostileVermilion : ProceduralPixelArtFactory.CyanHighlight;
                DrawXRaySegment(ref lineIdx, WorldToUnity(r.X1, r.Y1, levelHeightPx), WorldToUnity(r.X2, r.Y2, levelHeightPx), col);
            }

            // Plate -> Gate wiring
            for (int g = 0; g < view.Gates.Count; g++)
            {
                GateView gate = view.Gates[g];
                for (int p = 0; p < view.Plates.Count; p++)
                {
                    PlateView plate = view.Plates[p];
                    if (plate.Id != gate.PlateId) continue;
                    Vector3 a = SimRectToUnityCenter(plate.X, plate.Y, plate.W, plate.H, levelHeightPx);
                    Vector3 b = SimRectToUnityCenter(gate.X, gate.Y, gate.W, gate.H, levelHeightPx);
                    DrawXRaySegment(ref lineIdx, a, b, plate.Pressed ? ProceduralPixelArtFactory.HeroCyan : ProceduralPixelArtFactory.AmberWarn);
                    break;
                }
            }

            HideTailLines(_xrayLines, lineIdx);
        }

        private void DrawXRayRect(ref int idx, float xPx, float yPx, float wPx, float hPx, float levelHeightPx, Color col)
        {
            if (idx >= MaxXRayLines) return;
            LineRenderer lr = GetOrAddXRayLine(idx++);
            lr.gameObject.SetActive(true);
            lr.positionCount = 5;
            lr.startColor = col;
            lr.endColor = col;
            Vector3 tl = WorldToUnity(xPx, yPx, levelHeightPx);
            Vector3 tr = WorldToUnity(xPx + wPx, yPx, levelHeightPx);
            Vector3 br = WorldToUnity(xPx + wPx, yPx + hPx, levelHeightPx);
            Vector3 bl = WorldToUnity(xPx, yPx + hPx, levelHeightPx);
            lr.SetPosition(0, tl);
            lr.SetPosition(1, tr);
            lr.SetPosition(2, br);
            lr.SetPosition(3, bl);
            lr.SetPosition(4, tl);
        }

        private void DrawXRaySegment(ref int idx, Vector3 a, Vector3 b, Color col)
        {
            if (idx >= MaxXRayLines) return;
            LineRenderer lr = GetOrAddXRayLine(idx++);
            lr.gameObject.SetActive(true);
            lr.positionCount = 2;
            lr.startColor = col;
            lr.endColor = col;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
        }

        private LineRenderer GetOrAddXRayLine(int idx)
        {
            while (_xrayLines.Count <= idx)
            {
                LineRenderer lr = CreateLineObject("XRayLine_" + _xrayLines.Count, _xrayRoot, "Foreground", 50, 0.045f, 0.045f, Color.cyan, Color.cyan);
                lr.gameObject.SetActive(false);
                _xrayLines.Add(lr);
            }
            return _xrayLines[idx];
        }

        private void ProcessEvents(IReadOnlyList<GameEvent> events, float levelHeightPx, CameraRig2D cameraRig)
        {
            if (events == null || events.Count == 0) return;

            for (int i = 0; i < events.Count; i++)
            {
                GameEvent ev = events[i];
                Vector3 pos = WorldToUnity(ev.X, ev.Y, levelHeightPx);

                if (ev.Type == GameEventType.EnemyHit && ev.FromEcho)
                    SpawnEffect(GameEventType.EnemyHit, pos, true);
                else SpawnEffect(ev.Type, pos);
                switch (ev.Type)
                {
                    case GameEventType.Jump:
                    case GameEventType.WallJump:
                        SpawnBurst(pos, 7, 1.5f, 3.6f, 0.24f, 0.14f, 6f, ProceduralPixelArtFactory.MetalLight);
                        break;
                    case GameEventType.Land:
                        SpawnBurst(pos, 6, 1.2f, 2.8f, 0.22f, 0.12f, 8f, ProceduralPixelArtFactory.BoneWhite);
                        if (cameraRig != null && ev.Intensity > 0.65f) cameraRig.AddShake(0.16f);
                        break;
                    case GameEventType.Dash:
                        SpawnBurst(pos, 12, 2.0f, 5.5f, 0.26f, 0.16f, 0f, ProceduralPixelArtFactory.HeroCyan);
                        if (cameraRig != null) cameraRig.AddShake(0.18f);
                        break;
                    case GameEventType.Slash:
                        SpawnBurst(pos, 6, 2.0f, 4.8f, 0.18f, 0.12f, 0f, ProceduralPixelArtFactory.CyanHighlight);
                        break;
                    case GameEventType.Parry:
                        SpawnBurst(pos, 22, 3.2f, 8.2f, 0.38f, 0.2f, 2f, ProceduralPixelArtFactory.AmberWarn);
                        SpawnBurst(pos, 10, 2.2f, 5.5f, 0.28f, 0.16f, 0f, ProceduralPixelArtFactory.CyanHighlight);
                        if (cameraRig != null) cameraRig.AddShake(0.55f);
                        break;
                    case GameEventType.EchoSpawn:
                    case GameEventType.EchoBounce:
                        SpawnBurst(pos, 14, 2.0f, 5.2f, 0.34f, 0.16f, -1f, ProceduralPixelArtFactory.EchoViolet);
                        break;
                    case GameEventType.EnemyHit:
                    case GameEventType.ShieldBlock:
                        SpawnBurst(pos, 9, 2.2f, 5.5f, 0.25f, 0.14f, 5f, ProceduralPixelArtFactory.HostileVermilion);
                        if (cameraRig != null) cameraRig.AddShake(0.22f);
                        break;
                    case GameEventType.EnemyDie:
                    case GameEventType.ShieldBreak:
                        SpawnBurst(pos, 18, 2.8f, 7.2f, 0.42f, 0.2f, 7f, ProceduralPixelArtFactory.HostileVermilion);
                        SpawnBurst(pos, 8, 1.5f, 4.5f, 0.36f, 0.16f, 6f, ProceduralPixelArtFactory.AmberWarn);
                        if (cameraRig != null) cameraRig.AddShake(0.42f);
                        break;
                    case GameEventType.BossPhase2:
                    case GameEventType.BossStagger:
                        SpawnBurst(pos, 28, 3.5f, 9.0f, 0.55f, 0.24f, 2f, ProceduralPixelArtFactory.HostileVermilion);
                        if (cameraRig != null) cameraRig.AddShake(0.75f);
                        break;
                    case GameEventType.BossDie:
                        SpawnBurst(pos, 40, 3.5f, 10.5f, 0.72f, 0.28f, 4f, ProceduralPixelArtFactory.AmberWarn);
                        SpawnBurst(pos, 24, 2.5f, 8.0f, 0.62f, 0.22f, 3f, ProceduralPixelArtFactory.CyanHighlight);
                        if (cameraRig != null) cameraRig.AddShake(0.95f);
                        break;
                    case GameEventType.PlayerHit:
                    case GameEventType.PlayerDie:
                        SpawnBurst(pos, 18, 2.5f, 6.8f, 0.42f, 0.18f, 6f, ProceduralPixelArtFactory.HostileVermilion);
                        if (cameraRig != null) cameraRig.AddShake(0.6f);
                        break;
                    case GameEventType.CrystalPickup:
                    case GameEventType.Checkpoint:
                    case GameEventType.StageClear:
                        SpawnBurst(pos, 16, 2.0f, 5.8f, 0.48f, 0.18f, -1.5f, ProceduralPixelArtFactory.CyanHighlight);
                        break;
                }
            }
        }

        private float _finishUntil;
        private void SpawnEffect(GameEventType type, Vector3 position, bool echoHit = false)
        {
            int row;
            switch (type)
            {
                case GameEventType.PerfectDodge: row = 20; break;
                case GameEventType.Pogo: row = 22; break;
                case GameEventType.Cross: row = 23; break;
                case GameEventType.ChargeReady: row = 24; break;
                case GameEventType.HammerSlam: row = 25; break;
                case GameEventType.PoiseBreak: row = 26; break;
                case GameEventType.Execute: row = 27; _finishUntil = _visualTime + .3f; break;
                case GameEventType.Dash: row = 2; break;
                case GameEventType.EnemyDie: row = 4; break;
                case GameEventType.ShieldBlock: row = 7; break;
                case GameEventType.EnemyHit: row = echoHit ? 14 : 8; break;
                case GameEventType.Parry: row = 9; break;
                case GameEventType.ShieldBreak: row = 10; break;
                case GameEventType.PlayerHit: row = 11; break;
                case GameEventType.EchoSpawn: row = 12; break;
                case GameEventType.EchoClear: row = 13; break;
                case GameEventType.EchoBounce: row = 15; break;
                case GameEventType.BossPhase2: row = 17; break;
                case GameEventType.BossStagger: row = 18; break;
                case GameEventType.BossDie: row = 19; break;
                default: return;
            }
            for (int i = 0; i < _particles.Length; i++)
            {
                ref ParticleSlot slot = ref _particles[i];
                if (slot.Active) continue;
                slot.Active = true;
                slot.FxRow = row;
                slot.Life = slot.MaxLife = row == 2 ? 0.16f : 0.32f;
                slot.Size = type == GameEventType.BossDie ? 3.5f : 1.65f;
                slot.Renderer.transform.position = position;
                slot.Renderer.color = Color.white;
                slot.Renderer.gameObject.SetActive(true);
                DrawEffect(ref slot);
                _particlePeak = Mathf.Max(_particlePeak, ++_particleActive);
                return;
            }
        }

        private void DrawEffect(ref ParticleSlot slot)
        {
            int frame = Mathf.Clamp((int)(8f * (1f - slot.Life / slot.MaxLife)), 0, 7);
            if (slot.FxRow == 7) frame = 4 + frame / 2;
            if (slot.FxRow >= 8)
            {
                int col = Mathf.Clamp((int)(6f * (1f - slot.Life / slot.MaxLife)), 0, 5);
                string atlas = slot.FxRow < 12 ? "Combat" : slot.FxRow < 16 ? "Echo" : "Boss";
                slot.Renderer.sprite = slot.FxRow == 12 || slot.FxRow == 13 || slot.FxRow == 23
                    ? Art02.Get($"Echo_Link_{(slot.FxRow == 12 ? 0 : slot.FxRow == 13 ? 3 : 2)}_{col}")
                    : slot.FxRow >= 20
                    ? Art02.Get($"{(slot.FxRow < 24 ? "Time" : "Impact")}_FX_{slot.FxRow % 4}_{col}")
                    : Art02.Get($"{atlas}_VFX_{slot.FxRow % 4}_{col}");
                slot.Renderer.color = new Color(1, 1, 1, ReduceFlash ? 0.32f : 0.9f);
            }
            else slot.Renderer.sprite = Animations.Fx(slot.FxRow, frame, _art.Particle);
            Fit(slot.Renderer, slot.Size, slot.Size);
        }

        private void InitParticlePool(int cap)
        {
            _particles = new ParticleSlot[cap];
            for (int i = 0; i < cap; i++)
            {
                SpriteRenderer sr = CreateSpriteObject("P_" + i, _vfxRoot, "VFX", 30, _art.Particle);
                sr.gameObject.SetActive(false);
                _particles[i] = new ParticleSlot
                {
                    Active = false,
                    Renderer = sr,
                };
            }
        }

        private void SpawnBurst(Vector3 pos, int count, float minSpeed, float maxSpeed, float life, float size, float gravity, Color color)
        {
            if (ReduceFlash) count /= 4;
            int spawned = 0;
            for (int i = 0; i < _particles.Length && spawned < count; i++)
            {
                if (_particles[i].Active) continue;
                float angle = (spawned / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + Range(-0.28f, 0.28f);
                float speed = Range(minSpeed, maxSpeed);

                _particles[i].FxRow = -1;
                _particles[i].Renderer.sprite = _art.Particle;
                _particles[i].Active = true;
                _particles[i].Pos = new Vector2(pos.x, pos.y);
                _particles[i].Vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);
                _particles[i].Life = life * Range(0.75f, 1.2f);
                _particles[i].MaxLife = _particles[i].Life;
                _particles[i].Size = size;
                _particles[i].Gravity = gravity;
                _particles[i].Color = color;

                SpriteRenderer sr = _particles[i].Renderer;
                sr.gameObject.SetActive(true);
                sr.transform.position = pos;
                sr.transform.localScale = Vector3.one * size;
                sr.color = color;

                _particleActive++;
                if (_particleActive > _particlePeak) _particlePeak = _particleActive;
                spawned++;
            }
        }

        private void UpdateParticles(float dt)
        {
            if (dt <= 0f || _particleActive <= 0) return;

            for (int i = 0; i < _particles.Length; i++)
            {
                if (!_particles[i].Active) continue;

                _particles[i].Life -= dt;
                if (_particles[i].Life <= 0f)
                {
                    _particles[i].Active = false;
                    _particles[i].Renderer.gameObject.SetActive(false);
                    _particleActive = Mathf.Max(0, _particleActive - 1);
                    continue;
                }

                if (_particles[i].FxRow >= 0)
                {
                    DrawEffect(ref _particles[i]);
                    continue;
                }

                _particles[i].Vel.y -= _particles[i].Gravity * dt;
                _particles[i].Vel *= Mathf.Clamp01(1f - dt * 2.5f);
                _particles[i].Pos += _particles[i].Vel * dt;

                float ratio = Mathf.Clamp01(_particles[i].Life / Mathf.Max(0.001f, _particles[i].MaxLife));
                SpriteRenderer sr = _particles[i].Renderer;
                sr.transform.position = new Vector3(_particles[i].Pos.x, _particles[i].Pos.y, 0f);
                sr.transform.localScale = Vector3.one * (_particles[i].Size * (0.4f + ratio * 0.6f));
                Color c = _particles[i].Color;
                c.a = ratio;
                sr.color = c;
            }
        }

        private void UpdateVerletScarf(Vector2[] pos, Vector2[] old, ref bool ready, Vector2 anchor, int facing, float dt)
        {
            if (!ready || Vector2.Distance(pos[0], anchor) > 3.5f)
            {
                for (int i = 0; i < ScarfNodeCount; i++)
                {
                    Vector2 p = anchor + new Vector2(-facing * i * ScarfSegLenUnits, -i * 0.02f);
                    pos[i] = p;
                    old[i] = p;
                }
                ready = true;
                return;
            }

            float safeDt = Mathf.Clamp(dt, 0.001f, 0.033f);
            pos[0] = anchor;
            old[0] = anchor;

            float flutter = Mathf.Sin(_visualTime * 11f) * 0.6f;
            Vector2 wind = new Vector2(-facing * 2.2f, -1.6f + flutter) * (safeDt * safeDt);

            for (int i = 1; i < ScarfNodeCount; i++)
            {
                Vector2 cur = pos[i];
                Vector2 vel = (cur - old[i]) * 0.86f;
                old[i] = cur;
                pos[i] = cur + vel + wind;
            }

            // 4 distance-constraint relaxation iterations
            for (int iter = 0; iter < 4; iter++)
            {
                pos[0] = anchor;
                for (int i = 1; i < ScarfNodeCount; i++)
                {
                    Vector2 delta = pos[i] - pos[i - 1];
                    float dist = delta.magnitude;
                    if (dist > 0.0001f)
                    {
                        pos[i] = pos[i - 1] + (delta / dist) * ScarfSegLenUnits;
                    }
                }
            }
        }

        private static void ApplyScarfToLine(LineRenderer lr, Vector2[] pos)
        {
            for (int i = 0; i < ScarfNodeCount; i++)
            {
                lr.SetPosition(i, new Vector3(pos[i].x, pos[i].y, 0f));
            }
        }

        private Transform CreateChildRoot(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        private static SpriteRenderer CreateSpriteObject(string name, Transform parent, string sortingLayer, int order, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = order;
            return sr;
        }

        private LineRenderer CreateLineObject(string name, Transform parent, string sortingLayer, int order, float startW, float endW, Color startCol, Color endCol)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = _lineMaterial;
            lr.useWorldSpace = true;
            lr.sortingLayerName = sortingLayer;
            lr.sortingOrder = order;
            lr.startWidth = startW;
            lr.endWidth = endW;
            lr.startColor = startCol;
            lr.endColor = endCol;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            return lr;
        }

        private static SpriteRenderer GetOrAddRenderer(List<SpriteRenderer> list, int idx, string prefix, Transform parent, string sortingLayer, int order)
        {
            while (list.Count <= idx)
            {
                SpriteRenderer sr = CreateSpriteObject(prefix + "_" + list.Count, parent, sortingLayer, order, null);
                sr.gameObject.SetActive(false);
                list.Add(sr);
            }
            return list[idx];
        }

        private static void HideTail(List<SpriteRenderer> list, int activeCount)
        {
            for (int i = activeCount; i < list.Count; i++)
            {
                if (list[i] != null && list[i].gameObject.activeSelf)
                {
                    list[i].gameObject.SetActive(false);
                }
            }
        }

        private static void HideTailLines(List<LineRenderer> list, int activeCount)
        {
            for (int i = activeCount; i < list.Count; i++)
            {
                if (list[i] != null && list[i].gameObject.activeSelf)
                {
                    list[i].gameObject.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            Animations?.ReleaseTiles();
            if (_art != null)
            {
                _art.Dispose();
                _art = null;
            }
            if (_lineMaterial != null)
            {
                Destroy(_lineMaterial);
                _lineMaterial = null;
            }
        }
    }
}
