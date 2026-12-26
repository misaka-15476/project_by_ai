using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        private GUIStyle _puzzleTagStyle;

        private void DrawPuzzleOverlay()
        {
            if (_currentView == null || _currentView.Level == null || _cityMap) return;
            var nodes = _currentView.PuzzleNodes;
            var gates = _currentView.Gates;
            bool hasNodes = nodes != null && nodes.Count > 0;
            bool isPuzzleRoom = OldCity.IsPuzzle(_currentView.Level.Id) || hasNodes;
            if (!isPuzzleRoom) return;

            var cam = _cameraRig != null ? _cameraRig.TargetCamera : null;
            if (cam == null) return;

            if (_puzzleTagStyle == null)
            {
                _puzzleTagStyle = new GUIStyle(_subtitleStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    wordWrap = false,
                };
            }
            _puzzleTagStyle.fontSize = Mathf.Clamp(Screen.width / 82, 11, 16);
            float levelHeightPx = _currentView.Level.Height * GameConstants.TileSize;

            void DrawBadge(float worldX, float worldY, string text, Color bg, Color fg)
            {
                Vector3 wp = new Vector3(worldX / GameConstants.TileSize, (levelHeightPx - worldY) / GameConstants.TileSize, 0f);
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z < 0f || sp.x < -40f || sp.x > Screen.width + 40f || sp.y < 0f || sp.y > Screen.height) return;
                float sx = sp.x;
                float sy = Screen.height - sp.y;
                float w = _puzzleTagStyle.CalcSize(new GUIContent(text)).x + 14f;
                float h = _puzzleTagStyle.fontSize + 8f;
                Rect r = new Rect(Mathf.Clamp(sx - w * 0.5f, 4f, Screen.width - w - 4f), Mathf.Clamp(sy - h * 0.5f, 52f, Screen.height - 52f), w, h);
                var oldCol = GUI.color;
                GUI.color = bg;
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = fg;
                GUI.Label(r, text, _puzzleTagStyle);
                GUI.color = oldCol;
            }

            // 1. Node badges: Roman numerals I/II/III above Chime Bells, freeze/timer status above Levers, target cue above Prisms
            if (hasNodes)
            {
                bool frozen = _currentView.FreezeTicks > 0;
                for (int i = 0; i < nodes.Count; i++)
                {
                    var n = nodes[i];
                    float cx = n.X + n.W * 0.5f;
                    float topY = n.Y - 14f;
                    if (n.Kind == PuzzleNodeKind.ChimeBell)
                    {
                        string roman = n.Order == 1 ? "I" : n.Order == 2 ? "II" : n.Order == 3 ? "III" : n.Order.ToString();
                        bool isNext = !n.Active && n.Order == n.ChimeProgress + 1;
                        Color bg = n.Active
                            ? new Color(0.06f, 0.42f, 0.46f, 0.92f)
                            : isNext ? new Color(0.45f, 0.34f, 0.08f, 0.92f) : new Color(0.08f, 0.10f, 0.16f, 0.80f);
                        Color fg = n.Active ? new Color(0.55f, 1f, 1f, 1f) : isNext ? new Color(1f, 0.92f, 0.52f, 1f) : new Color(0.75f, 0.80f, 0.88f, 0.9f);
                        string label = n.Active ? $"✦ {roman}" : isNext ? $"▶ {roman}" : roman;
                        DrawBadge(cx, topY, label, bg, fg);
                    }
                    else if (n.Kind == PuzzleNodeKind.LeverTimed)
                    {
                        string label = n.Active
                            ? (frozen ? "❄ 时停锁表" : $"发条 {(n.TimerRatio * 3.5f):0.0}s")
                            : "发条拉杆";
                        Color bg = n.Active
                            ? (frozen ? new Color(0.08f, 0.48f, 0.58f, 0.94f) : new Color(0.06f, 0.36f, 0.34f, 0.90f))
                            : new Color(0.10f, 0.11f, 0.16f, 0.78f);
                        DrawBadge(cx, topY - 4f, label, bg, Color.white);
                    }
                    else if (n.Kind == PuzzleNodeKind.PrismTarget)
                    {
                        string label = n.Active ? "✦ 已充能" : "弹反光棱";
                        Color bg = n.Active ? new Color(0.06f, 0.44f, 0.48f, 0.92f) : new Color(0.14f, 0.12f, 0.24f, 0.84f);
                        DrawBadge(cx, topY, label, bg, n.Active ? new Color(0.6f, 1f, 1f, 1f) : new Color(0.82f, 0.86f, 1f, 0.95f));
                    }
                    else if (n.Kind == PuzzleNodeKind.LeverToggle)
                    {
                        string label = n.Active ? "齿轮 · 开" : "齿轮 · 关";
                        Color bg = n.Active ? new Color(0.06f, 0.38f, 0.36f, 0.88f) : new Color(0.10f, 0.11f, 0.16f, 0.78f);
                        DrawBadge(cx, topY, label, bg, Color.white);
                    }
                }
            }

            // 2. Logic Gate header runes (AND / XOR / CHIME SEAL)
            if (gates != null)
            {
                int chimeProg = hasNodes ? nodes[0].ChimeProgress : 0;
                for (int i = 0; i < gates.Count; i++)
                {
                    var g = gates[i];
                    if (g.OpenAmount > 0.85f || string.IsNullOrEmpty(g.PlateId)) continue;
                    string tag = null;
                    if (g.PlateId == "chime:all") tag = $"三音钟序锁 {chimeProg}/3";
                    else if (g.PlateId.Contains("&!")) tag = "发条 ∧ 避板";
                    else if (g.PlateId.Contains("&")) tag = "AND 串联";
                    else if (g.PlateId.Contains("^")) tag = "XOR 互斥";
                    else if (g.PlateId == "pr1") tag = "光棱封印";
                    if (tag == null) continue;
                    DrawBadge(g.X + g.W * 0.5f, g.Y + g.H * 0.42f, tag,
                        new Color(0.24f, 0.12f, 0.38f, 0.90f), new Color(0.90f, 0.82f, 1f, 1f));
                }
            }
        }
    }
}
