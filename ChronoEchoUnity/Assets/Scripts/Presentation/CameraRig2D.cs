using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Orthographic 2D camera rig with critically-damped look-ahead, level-bounds clamping,
    /// and squared trauma-based screen shake. Shares WorldPresenter.WorldToUnity coordinates.
    /// </summary>
    public sealed class CameraRig2D : MonoBehaviour
    {
        [SerializeField] private Camera _targetCamera;
        [SerializeField] private float _lookAheadUnits = 2.2f;
        [SerializeField] private float _lookAheadSmoothTime = 0.22f;
        [SerializeField] private float _followSmoothTime = 0.14f;
        [SerializeField] private float _cameraZ = -10f;
        [SerializeField] private float _maxShakeUnits = 0.42f;
        [SerializeField] private float _traumaDecayPerSec = 2.4f;

        private Vector2 _currentPos;
        private Vector2 _velPos;
        private float _currentLookAhead;
        private float _velLookAhead;
        private float _trauma;
        private float _shakeClock;
        private bool _initialized;

        public Camera TargetCamera
        {
            get
            {
                if (_targetCamera == null)
                {
                    _targetCamera = GetComponent<Camera>();
                    if (_targetCamera == null)
                    {
                        _targetCamera = Camera.main;
                    }
                }
                return _targetCamera;
            }
            set => _targetCamera = value;
        }

        public bool ShakeEnabled { get; set; } = true;

        public void AddShake(float amount)
        {
            if (!ShakeEnabled || amount <= 0f) return;
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        public void SnapTo(WorldView view)
        {
            if (view == null || view.Level == null || view.Player == null) return;
            Camera cam = TargetCamera;
            if (cam == null) return;

            float levelHeightPx = view.Level.Height * GameConstants.TileSize;
            PlayerView p = view.Player;
            Vector3 playerUnity = WorldPresenter.SimRectToUnityCenter(p.X, p.Y, p.W, p.H, levelHeightPx);

            int facing = p.Facing == 0 ? 1 : (p.Facing > 0 ? 1 : -1);
            _currentLookAhead = facing * _lookAheadUnits;
            _velLookAhead = 0f;
            _velPos = Vector2.zero;
            _trauma = 0f;

            Vector2 desired = new Vector2(playerUnity.x + _currentLookAhead, playerUnity.y + 0.35f);
            _currentPos = ClampToLevelBounds(desired, view.Level, cam);
            _initialized = true;

            cam.transform.position = new Vector3(_currentPos.x, _currentPos.y, _cameraZ);
        }

        public void UpdateCamera(WorldView view, float alpha, float dt)
        {
            if (view == null || view.Level == null || view.Player == null) return;
            Camera cam = TargetCamera;
            if (cam == null) return;

            if (!_initialized)
            {
                SnapTo(view);
                return;
            }

            float safeDt = Mathf.Clamp(dt, 0.0001f, 0.05f);
            float t = Mathf.Clamp01(alpha);
            PlayerView p = view.Player;
            float px = Mathf.Lerp(p.PrevX, p.X, t);
            float py = Mathf.Lerp(p.PrevY, p.Y, t);
            float levelHeightPx = view.Level.Height * GameConstants.TileSize;
            Vector3 playerUnity = WorldPresenter.SimRectToUnityCenter(px, py, p.W, p.H, levelHeightPx);

            int facing = p.Facing == 0 ? 1 : (p.Facing > 0 ? 1 : -1);
            float targetLookAhead = facing * _lookAheadUnits;
            _currentLookAhead = Mathf.SmoothDamp(_currentLookAhead, targetLookAhead, ref _velLookAhead, _lookAheadSmoothTime, Mathf.Infinity, safeDt);

            Vector2 desired = new Vector2(playerUnity.x + _currentLookAhead, playerUnity.y + 0.35f);
            Vector2 clampedTarget = ClampToLevelBounds(desired, view.Level, cam);

            float nextX = Mathf.SmoothDamp(_currentPos.x, clampedTarget.x, ref _velPos.x, _followSmoothTime, Mathf.Infinity, safeDt);
            float nextY = Mathf.SmoothDamp(_currentPos.y, clampedTarget.y, ref _velPos.y, _followSmoothTime, Mathf.Infinity, safeDt);
            _currentPos = ClampToLevelBounds(new Vector2(nextX, nextY), view.Level, cam);

            // Trauma-based squared screen shake (purely visual)
            Vector2 shakeOffset = Vector2.zero;
            if (ShakeEnabled && _trauma > 0.0001f)
            {
                _shakeClock += safeDt * 38f;
                float shake = _trauma * _trauma * _maxShakeUnits;
                float nx = Mathf.PerlinNoise(_shakeClock, 1.37f) * 2f - 1f;
                float ny = Mathf.PerlinNoise(7.13f, _shakeClock) * 2f - 1f;
                shakeOffset = new Vector2(nx * shake, ny * shake);
                _trauma = Mathf.Max(0f, _trauma - _traumaDecayPerSec * safeDt);
            }

            cam.transform.position = new Vector3(_currentPos.x + shakeOffset.x, _currentPos.y + shakeOffset.y, _cameraZ);
        }

        private static Vector2 ClampToLevelBounds(Vector2 pos, LevelData level, Camera cam)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * Mathf.Max(0.5f, cam.aspect);
            float levelW = Mathf.Max(1f, level.Width);
            float levelH = Mathf.Max(1f, level.Height);

            float cx;
            if (levelW <= halfW * 2f)
            {
                cx = levelW * 0.5f;
            }
            else
            {
                cx = Mathf.Clamp(pos.x, halfW, levelW - halfW);
            }

            float cy;
            if (levelH <= halfH * 2f)
            {
                cy = levelH * 0.5f;
            }
            else
            {
                cy = Mathf.Clamp(pos.y, halfH, levelH - halfH);
            }

            return new Vector2(cx, cy);
        }
    }
}
