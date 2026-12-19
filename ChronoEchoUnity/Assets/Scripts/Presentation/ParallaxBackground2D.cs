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
        private Transform _root;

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
            // Dim background layers for crisp Dead Cells / Celeste figure-ground readability
            Color[] layerTints =
            {
                new Color(0.58f, 0.64f, 0.78f, 1.0f),   // Layer 0: Storm sky (calm & moody)
                new Color(0.42f, 0.48f, 0.62f, 0.95f),  // Layer 1: Ruined clocktower skyline
                new Color(0.30f, 0.35f, 0.46f, 0.85f),  // Layer 2: Clockwork industrial midground (recessed behind playfield)
                new Color(0.06f, 0.08f, 0.12f, 0.38f),  // Layer 3: Subtle dark corner frame (never obstructs center)
            };

            for (int i = 0; i < 4; i++)
            {
                Sprite sprite = _presenter.Animations.Background(i, out bool fallback);
                int panelCount = i == 3 ? 1 : 3;
                for (int j = 0; j < panelCount; j++)
                {
                    SpriteRenderer sr = new GameObject("Layer" + i + "_" + j).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(_root, false);
                    sr.sprite = sprite;
                    sr.sortingLayerName = i < 2 ? "BackgroundFar" : i == 2 ? "BackgroundMid" : "Foreground";
                    sr.sortingOrder = i - 10;
                    if (fallback)
                    {
                        sr.color = i == 0 ? new Color(0.06f, 0.08f, 0.14f) : Color.clear;
                    }
                    else
                    {
                        sr.color = layerTints[i];
                    }
                    _panels[i, j] = sr;
                }
            }
        }

        private void OnDisable() { if (_root) _root.gameObject.SetActive(false); }
        private void OnEnable() { if (_root) _root.gameObject.SetActive(true); }

        private void LateUpdate()
        {
            if (!_root || !_rig || !_rig.TargetCamera) return;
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
                    // Reflect alternate panels so both edges share the same texels.
                    sr.flipX = (index & 1) != 0;
                    sr.transform.localScale = new Vector3(scale, scale, 1f);
                    sr.transform.position = new Vector3(pos.x + (index * width - scroll), pos.y, 0f);
                }
            }
        }
    }
}
