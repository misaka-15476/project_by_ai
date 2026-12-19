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
        private Transform _root;
        private int _appliedZone = -1;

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

            ApplyZone(_presenter.CurrentZone);
        }

        private void ApplyZone(int zone)
        {
            _appliedZone = zone;
            bool hasZone = zone >= 0 && zone < _zoneFar.Length && _zoneFar[zone] != null;
            for (int j = 0; j < 3; j++)
            {
                if (_panels[0, j])
                {
                    _panels[0, j].sprite = _defaultSprites[0];
                    _panels[0, j].color = hasZone ? Color.clear
                        : _defaultFallback[0] ? new Color(0.06f, 0.08f, 0.14f) : DefaultTints[0];
                }
                if (_panels[1, j])
                {
                    _panels[1, j].sprite = hasZone ? _zoneFar[zone] : _defaultSprites[1];
                    _panels[1, j].color = hasZone ? new Color(0.72f, 0.75f, 0.82f, 1.0f)
                        : _defaultFallback[1] ? Color.clear : DefaultTints[1];
                }
                if (_panels[2, j])
                {
                    bool hasNear = hasZone && _zoneNear[zone] != null;
                    _panels[2, j].sprite = hasNear ? _zoneNear[zone] : _defaultSprites[2];
                    _panels[2, j].color = hasNear ? new Color(0.56f, 0.60f, 0.68f, 0.88f)
                        : _defaultFallback[2] ? Color.clear : DefaultTints[2];
                }
            }
        }

        private void OnDisable() { if (_root) _root.gameObject.SetActive(false); }
        private void OnEnable() { if (_root) _root.gameObject.SetActive(true); }

        private void LateUpdate()
        {
            if (!_root || !_rig || !_rig.TargetCamera) return;
            if (_presenter && _presenter.CurrentZone != _appliedZone)
                ApplyZone(_presenter.CurrentZone);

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
