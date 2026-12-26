using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    [DefaultExecutionOrder(500)]
    public sealed class ParallaxBackground2D : MonoBehaviour
    {
        [SerializeField] private CameraRig2D _rig;
        [SerializeField] private WorldPresenter _presenter;
        private readonly float[] _speed = { 0f, 0.15f, 0.35f, 1.05f };
        private readonly SpriteRenderer[,] _panels = new SpriteRenderer[4, 3];
        private readonly Sprite[] _defaultSprites = new Sprite[4];
        private readonly bool[] _defaultFallback = new bool[4];
        private readonly Sprite[] _zoneFar = new Sprite[5];
        private readonly Sprite[] _zoneNear = new Sprite[5];
        private readonly Dictionary<string, Sprite> _roomBg = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Sprite> _roomSilhouette = new Dictionary<string, Sprite>();
        private Transform _root;
        private int _appliedZone = -1;
        private string _appliedLevelId = string.Empty;
        private bool _usingRoomBg;
        private bool _usingRoomSilhouette;

        private static readonly Color[] DefaultTints =
        {
            new Color(0.58f, 0.64f, 0.78f, 1.0f),   // Layer 0: Storm sky (calm & moody)
            new Color(0.42f, 0.48f, 0.62f, 0.95f),  // Layer 1: Ruined clocktower skyline
            new Color(0.30f, 0.35f, 0.46f, 0.85f),  // Layer 2: Clockwork industrial midground
            new Color(0.06f, 0.08f, 0.12f, 0.38f),  // Layer 3: Subtle dark corner frame (never obstructs center)
        };

        public void Bind(CameraRig2D rig, WorldPresenter presenter)
        {
            _rig = rig;
            _presenter = presenter;
        }

        private void Start()
        {
            if (!_presenter || !_rig) return;
            _presenter.EnsureInitialized();
            _root = new GameObject("Parallax").transform;
            _root.SetParent(transform, false);

            for (int z = 0; z < ChapterRun.Areas.Length && z < 5; z++)
            {
                string area = ChapterRun.Areas[z];
                _zoneFar[z] = Resources.Load<Sprite>("Art/Sliced/V05/" + area + "_Far");
                _zoneNear[z] = Resources.Load<Sprite>("Art/Sliced/V05/" + area + "_Near");
            }

            RegisterRoomBg("prologue-home", "Art/Sliced/Maps/prologue-home/bg_attic");
            RegisterRoomBg("stage-1", "Art/Sliced/Maps/stage-1/bg_aqueduct");
            RegisterRoomBg("aqueduct", "Art/Sliced/Maps/aqueduct/bg_pump_station");
            RegisterRoomBg("canal", "Art/Sliced/Maps/canal/bg_roofs_silhouette");
            RegisterRoomBg(OldCity.FurnaceWell, "Art/Sliced/Expansion/bg_furnace_well");
            RegisterRoomBg(OldCity.SpireShaft, "Art/Sliced/Expansion/bg_spire_shaft");
            RegisterRoomBg(OldCity.PendulumChasm, "Art/Sliced/Expansion/bg_pendulum_chasm");
            RegisterRoomBg(OldCity.SlagGauntlet, "Art/Sliced/Expansion/bg_slag_gauntlet");
            RegisterRoomBg(OldCity.WhiteSpire, "Art/Sliced/Expansion/bg_chrono_white_spire");
            RegisterRoomBg(OldCity.ChronoVault, "Art/Sliced/Puzzles/bg_chrono_vault");
            RegisterRoomBg(OldCity.PrismChamber, "Art/Sliced/Puzzles/bg_prism_chamber");
            RegisterRoomBg(OldCity.ChimeSanctum, "Art/Sliced/Puzzles/bg_chime_sanctum");

            RegisterRoomSilhouette("roofs", "Art/Sliced/Maps/roofs/roofs_bg_archive_dome");
            RegisterRoomSilhouette("sluice-run", "Art/Sliced/Maps/sluice-run/sluice_bg_zipline_stage2");
            RegisterRoomSilhouette("stage-2", "Art/Sliced/Maps/stage-2/stage_2_bg_dual_rings");
            RegisterRoomSilhouette("sync", "Art/Sliced/Maps/sync/sync_bg_stacks_archway");
            RegisterRoomSilhouette("stacks", "Art/Sliced/Maps/stacks/stacks_bg_pendulums_dome");
            RegisterRoomSilhouette("pendulums", "Art/Sliced/Maps/pendulums/pendulums_bg_foundry_slope");
            RegisterRoomSilhouette("counterpoint", "Art/Sliced/Maps/counterpoint/counterpoint_bg_archive_to_forge");
            RegisterRoomSilhouette("stage-3", "Art/Sliced/Maps/stage-3/stage_3_bg_forge_silhouette");
            RegisterRoomSilhouette("casting", "Art/Sliced/Maps/casting/casting_bg_knight_hall_silhouette");
            RegisterRoomSilhouette("red-shift", "Art/Sliced/Maps/red-shift/redshift_exit_corridor_silhouette");
            RegisterRoomSilhouette("stage-5", "Art/Sliced/Maps/stage-5/stage_5_bg_spiral_rift");
            RegisterRoomSilhouette("rift", "Art/Sliced/Maps/rift/rift_bg_shards_viaduct");
            RegisterRoomSilhouette("shards", "Art/Sliced/Maps/shards/shards_bg_mirror_ridge");
            RegisterRoomSilhouette("mirror", "Art/Sliced/Maps/mirror/mirror_bg_stairs_silhouette");
            RegisterRoomSilhouette("skyline", "Art/Sliced/Maps/skyline/skyline_bg_stairs_silhouette");
            RegisterRoomSilhouette("stairs", "Art/Sliced/Maps/stairs/stairs_bg_vestry_belfry");
            RegisterRoomSilhouette("vestry", "Art/Sliced/Maps/vestry/vestry_bg_sanctum_dome");
            RegisterRoomSilhouette("resonance", "Art/Sliced/Maps/resonance/resonance_bg_sanctum_gate");
            RegisterRoomSilhouette("stage-4", "Art/Sliced/Maps/stage-4/stage_4_bg_sanctum_apse");

            for (int i = 0; i < 4; i++)
            {
                Sprite sprite = _presenter.Animations.Background(i, out bool fallback);
                _defaultSprites[i] = sprite;
                _defaultFallback[i] = fallback;
                int panelCount = i == 3 ? 1 : 3;
                for (int j = 0; j < panelCount; j++)
                {
                    SpriteRenderer sr = new GameObject("Layer" + i + "_" + j).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(_root, false);
                    sr.sprite = sprite;
                    sr.sortingLayerName = i < 2 ? "BackgroundFar" : i == 2 ? "BackgroundMid" : "Foreground";
                    sr.sortingOrder = i - 10;
                    sr.color = fallback ? (i == 0 ? new Color(0.06f, 0.08f, 0.14f) : Color.clear) : DefaultTints[i];
                    _panels[i, j] = sr;
                }
            }

            ApplyZone(_presenter.CurrentZone, _presenter.CurrentLevelId);
        }

        private void RegisterRoomBg(string levelId, string resourcePath)
        {
            Sprite s = Resources.Load<Sprite>(resourcePath);
            if (s != null) _roomBg[levelId] = s;
        }

        private void RegisterRoomSilhouette(string levelId, string resourcePath)
        {
            Sprite s = Resources.Load<Sprite>(resourcePath);
            if (s != null) _roomSilhouette[levelId] = s;
        }

        private void ApplyZone(int zone, string levelId)
        {
            _appliedZone = zone;
            _appliedLevelId = levelId ?? string.Empty;
            Sprite roomSprite = null;
            _usingRoomBg = !string.IsNullOrEmpty(_appliedLevelId) && _roomBg.TryGetValue(_appliedLevelId, out roomSprite) && roomSprite != null;
            Sprite silSprite = null;
            _usingRoomSilhouette = !_usingRoomBg && !string.IsNullOrEmpty(_appliedLevelId) && _roomSilhouette.TryGetValue(_appliedLevelId, out silSprite) && silSprite != null;

            bool hasZone = zone >= 0 && zone < _zoneFar.Length && _zoneFar[zone] != null;
            for (int j = 0; j < 3; j++)
            {
                if (_panels[0, j])
                {
                    _panels[0, j].sprite = _defaultSprites[0];
                    _panels[0, j].color = (_usingRoomBg || hasZone) ? Color.clear
                        : _defaultFallback[0] ? new Color(0.06f, 0.08f, 0.14f) : DefaultTints[0];
                }
                if (_panels[1, j])
                {
                    if (_usingRoomBg)
                    {
                        _panels[1, j].sprite = roomSprite;
                        _panels[1, j].color = _appliedLevelId == "prologue-home"
                            ? new Color(0.76f, 0.74f, 0.72f, 1.0f)
                            : new Color(0.68f, 0.72f, 0.78f, 1.0f);
                    }
                    else
                    {
                        _panels[1, j].sprite = hasZone ? _zoneFar[zone] : _defaultSprites[1];
                        _panels[1, j].color = hasZone ? new Color(0.72f, 0.75f, 0.82f, 1.0f)
                            : _defaultFallback[1] ? Color.clear : DefaultTints[1];
                    }
                }
                if (_panels[2, j])
                {
                    if (_usingRoomSilhouette)
                    {
                        _panels[2, j].sprite = silSprite;
                        _panels[2, j].color = j == 0 ? new Color(0.84f, 0.88f, 0.94f, 0.90f) : Color.clear;
                    }
                    else
                    {
                        bool hasNear = hasZone && _zoneNear[zone] != null;
                        _panels[2, j].sprite = hasNear ? _zoneNear[zone] : _defaultSprites[2];
                        _panels[2, j].color = _usingRoomBg ? Color.clear
                            : hasNear ? new Color(0.56f, 0.60f, 0.68f, 0.88f)
                            : _defaultFallback[2] ? Color.clear : DefaultTints[2];
                    }
                }
            }
        }

        private void OnDisable() { if (_root) _root.gameObject.SetActive(false); }
        private void OnEnable() { if (_root) _root.gameObject.SetActive(true); }

        private void LateUpdate()
        {
            if (!_root || !_rig || !_rig.TargetCamera) return;
            if (_presenter && (_presenter.CurrentZone != _appliedZone || _presenter.CurrentLevelId != _appliedLevelId))
                ApplyZone(_presenter.CurrentZone, _presenter.CurrentLevelId);

            Camera cam = _rig.TargetCamera;
            Vector3 pos = cam.transform.position;
            float height = 2f * cam.orthographicSize;
            float viewWidth = height * cam.aspect;
            for (int i = 0; i < 4; i++)
            {
                SpriteRenderer first = _panels[i, 0];
                if (!first || !first.sprite) continue;
                Sprite s = first.sprite;
                Vector2 size = s.rect.size / s.pixelsPerUnit;

                if (i == 3)
                {
                    // Single non-tiling screen-anchored vignette frame so pillars never bisect the center!
                    float fx = viewWidth / size.x;
                    float fy = height / size.y;
                    first.flipX = false;
                    first.transform.localScale = new Vector3(fx, fy, 1f);
                    first.transform.position = new Vector3(pos.x, pos.y, 0f);
                    continue;
                }

                if (i == 2 && _usingRoomSilhouette)
                {
                    // Single centered cutout silhouette floating in front of the moody sky/far layer.
                    float sFit = Mathf.Min(viewWidth / size.x, (height * 0.88f) / size.y);
                    first.flipX = false;
                    first.transform.localScale = new Vector3(sFit, sFit, 1f);
                    first.transform.position = new Vector3(pos.x + viewWidth * 0.08f, pos.y - height * 0.04f, 0f);
                    for (int j = 1; j < 3; j++)
                    {
                        if (_panels[i, j]) _panels[i, j].color = Color.clear;
                    }
                    continue;
                }

                if (i == 1 && _usingRoomBg)
                {
                    // World-anchored attic backdrop in prologue-home so stove/ladder/window match room anchors.
                    if (_appliedLevelId == "prologue-home")
                    {
                        float rx = 48f / size.x;
                        float ry = 14f / size.y;
                        first.flipX = false;
                        first.transform.localScale = new Vector3(rx, ry, 1f);
                        first.transform.position = new Vector3(24f, 7f, 0f);
                    }
                    else
                    {
                        // Single viewport-fitted misty rain backdrop (gentle non-repeating cover).
                        float sFit = Mathf.Max(height / size.y, viewWidth / size.x) * 1.06f;
                        first.flipX = false;
                        first.transform.localScale = new Vector3(sFit, sFit, 1f);
                        first.transform.position = new Vector3(pos.x, pos.y, 0f);
                    }
                    for (int j = 1; j < 3; j++)
                    {
                        if (_panels[i, j]) _panels[i, j].color = Color.clear;
                    }
                    continue;
                }

                float scale = Mathf.Max(height / size.y, viewWidth / size.x);
                float width = size.x * scale;
                float scroll = pos.x * _speed[i];
                int tile = Mathf.RoundToInt(scroll / width);
                for (int j = 0; j < 3; j++)
                {
                    int index = tile + j - 1;
                    SpriteRenderer sr = _panels[i, j];
                    if (!sr) continue;
                    // Seamless V05 zone art tiles directly; legacy art mirrors alternate panels.
                    sr.flipX = _appliedZone < 0 && (index & 1) != 0;
                    sr.transform.localScale = new Vector3(scale, scale, 1f);
                    sr.transform.position = new Vector3(pos.x + (index * width - scroll), pos.y, 0f);
                }
            }
        }
    }
}
