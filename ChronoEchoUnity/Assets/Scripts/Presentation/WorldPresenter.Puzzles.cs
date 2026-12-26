using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Renders interactive Chrono-Puzzle contraptions (Toggle/Timed Levers, Parry Prism Receivers,
    /// Sequential Resonance Chime Bells, Countdown Bars, and Logic Gate Rune Overlays)
    /// using bespoke Gemini sprites in Resources/Art/Sliced/Puzzles/.
    /// </summary>
    public sealed partial class WorldPresenter
    {
        private readonly List<SpriteRenderer> _puzzleNodeRenderers = new List<SpriteRenderer>(16);
        private readonly List<SpriteRenderer> _puzzleOverlayRenderers = new List<SpriteRenderer>(16);
        private static readonly Dictionary<string, Sprite> _puzzleSpriteCache = new Dictionary<string, Sprite>();

        private static Sprite LoadPuzzleSprite(string name)
        {
            if (!_puzzleSpriteCache.TryGetValue(name, out Sprite s))
            {
                s = Resources.Load<Sprite>("Art/Sliced/Puzzles/" + name);
                _puzzleSpriteCache[name] = s;
            }
            return s;
        }

        private void RenderPuzzleNodes(WorldView view, float levelHeightPx)
        {
            int nIdx = 0;
            int oIdx = 0;

            // 1. Render all interactive PuzzleNodes (Levers, Prisms, Resonance Bells)
            if (view.PuzzleNodes != null && view.PuzzleNodes.Count > 0)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(_visualTime * 5.2f);
                for (int i = 0; i < view.PuzzleNodes.Count; i++)
                {
                    PuzzleNodeView n = view.PuzzleNodes[i];
                    Vector3 center = SimRectToUnityCenter(n.X, n.Y, n.W, n.H, levelHeightPx);
                    string spriteName;
                    float wTiles = 1.65f, hTiles = 1.65f;
                    Color tint = Color.white;
                    float rot = 0f;

                    if (n.Kind == PuzzleNodeKind.PrismTarget)
                    {
                        spriteName = n.Active ? "puzzle_prism_on" : "puzzle_prism_off";
                        wTiles = 1.75f; hTiles = 1.75f;
                        if (n.Active) tint = new Color(0.88f, 1f, 1f, 1f);
                    }
                    else if (n.Kind == PuzzleNodeKind.ChimeBell)
                    {
                        spriteName = "puzzle_chime_bell";
                        wTiles = 1.85f; hTiles = 2.65f;
                        if (n.Active)
                        {
                            tint = new Color(0.65f, 1f, 1f, 1f);
                            rot = Mathf.Sin(_visualTime * 14f) * 8f;
                        }
                        else if (n.Order == n.ChimeProgress + 1)
                        {
                            // Subtle golden-cyan beckoning glow on the NEXT bell in sequence!
                            tint = Color.Lerp(new Color(0.85f, 0.88f, 0.92f, 1f), new Color(1f, 0.92f, 0.55f, 1f), pulse);
                        }
                        else
                        {
                            tint = new Color(0.65f, 0.68f, 0.74f, 0.92f);
                        }
                    }
                    else
                    {
                        spriteName = n.Active ? "puzzle_lever_on" : "puzzle_lever_off";
                    }

                    Sprite sp = LoadPuzzleSprite(spriteName);
                    SpriteRenderer sr = GetOrAddRenderer(_puzzleNodeRenderers, nIdx++, "PuzzleNode", _propsRoot, "Props", 4);
                    sr.gameObject.SetActive(true);
                    sr.sprite = sp != null ? sp : _art.WhitePixel;
                    sr.color = tint;
                    sr.transform.position = center;
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, rot);
                    Fit(sr, wTiles, hTiles);

                    // Countdown bar above timed levers or active chime sequence window
                    if (n.TimerRatio > 0.01f)
                    {
                        SpriteRenderer bar = GetOrAddRenderer(_puzzleOverlayRenderers, oIdx++, "PuzzleTimer", _vfxRoot, "VFX", 25);
                        bar.gameObject.SetActive(true);
                        bar.sprite = _art.WhitePixel;
                        bar.color = view.FreezeTicks > 0
                            ? new Color(0.35f, 0.95f, 1f, 0.95f) // Cyan glow while TimeFreeze pauses timer!
                            : Color.Lerp(new Color(1f, 0.35f, 0.22f, 0.92f), new Color(0.32f, 0.96f, 0.85f, 0.92f), n.TimerRatio);
                        bar.transform.position = center + new Vector3(0f, hTiles * 0.58f, 0f);
                        bar.transform.rotation = Quaternion.identity;
                        Fit(bar, 1.8f * n.TimerRatio, 0.16f);
                    }
                }
            }

            // 2. Render bespoke rune-sealed Logic Gate sprite on puzzle-room gates
            if (view.Level != null && OldCity.IsPuzzle(view.Level.Id) && view.Gates != null)
            {
                Sprite logicGate = LoadPuzzleSprite("puzzle_logic_gate");
                if (logicGate != null)
                {
                    for (int i = 0; i < view.Gates.Count; i++)
                    {
                        GateView g = view.Gates[i];
                        float closedFrac = 1f - g.OpenAmount;
                        if (closedFrac <= 0.04f) continue;
                        float closedH = g.H * closedFrac;
                        Vector3 pos = SimRectToUnityCenter(g.X, g.Y, g.W, closedH, levelHeightPx);
                        SpriteRenderer sr = GetOrAddRenderer(_puzzleOverlayRenderers, oIdx++, "LogicGate", _propsRoot, "Tiles", 6);
                        sr.gameObject.SetActive(true);
                        sr.sprite = logicGate;
                        sr.color = Color.white;
                        sr.transform.position = pos;
                        sr.transform.rotation = Quaternion.identity;
                        Fit(sr, g.W / GameConstants.TileSize * 1.15f, closedH / GameConstants.TileSize);
                    }
                }
            }

            HideTail(_puzzleNodeRenderers, nIdx);
            RenderPuzzleCircuitWires(view, levelHeightPx, ref oIdx);
            HideTail(_puzzleOverlayRenderers, oIdx);
        }

        private void PlaceCircuitSegment(ref int oIdx, Vector3 a, Vector3 b, float thickness, Color col)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return;
            SpriteRenderer sr = GetOrAddRenderer(_puzzleOverlayRenderers, oIdx++, "CircuitWire", _propsRoot, "BackgroundMid", 5);
            sr.gameObject.SetActive(true);
            sr.sprite = _art.WhitePixel;
            sr.color = col;
            sr.transform.position = (a + b) * 0.5f;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, ang);
            Fit(sr, len, thickness);
        }

        private void RenderPuzzleCircuitWires(WorldView view, float levelHeightPx, ref int oIdx)
        {
            if (view.Gates == null || view.Gates.Count == 0) return;
            bool isPuzzleRoom = view.Level != null && (OldCity.IsPuzzle(view.Level.Id) || (view.PuzzleNodes != null && view.PuzzleNodes.Count > 0));
            if (!isPuzzleRoom) return;

            float pulse = 0.78f + 0.22f * Mathf.Sin(_visualTime * 6f);

            for (int g = 0; g < view.Gates.Count; g++)
            {
                GateView gate = view.Gates[g];
                if (string.IsNullOrEmpty(gate.PlateId)) continue;
                Vector3 gateAnchor = SimRectToUnityCenter(gate.X, gate.Y + gate.H * 0.65f, gate.W, 12f, levelHeightPx);

                string expr = gate.PlateId;
                if (expr == "chime:all" && view.PuzzleNodes != null)
                {
                    for (int n = 0; n < view.PuzzleNodes.Count; n++)
                    {
                        var node = view.PuzzleNodes[n];
                        if (node.Kind != PuzzleNodeKind.ChimeBell) continue;
                        Vector3 src = SimRectToUnityCenter(node.X, node.Y + node.H * 0.5f, node.W, 8f, levelHeightPx);
                        Color col = node.Active
                            ? new Color(0.28f, 0.96f, 1f, 0.85f * pulse)
                            : new Color(0.42f, 0.34f, 0.26f, 0.42f);
                        Vector3 elbow = new Vector3(gateAnchor.x - 0.8f, src.y, 0f);
                        PlaceCircuitSegment(ref oIdx, src, elbow, 0.09f, col);
                        PlaceCircuitSegment(ref oIdx, elbow, gateAnchor, 0.09f, col);
                    }
                    continue;
                }

                string[] atoms = expr.Split('&', '^', '|');
                for (int a = 0; a < atoms.Length; a++)
                {
                    string raw = atoms[a];
                    if (string.IsNullOrEmpty(raw)) continue;
                    bool negated = raw[0] == '!';
                    string id = negated ? raw.Substring(1) : raw;

                    Vector3 src = Vector3.zero;
                    bool found = false;
                    bool active = false;

                    if (view.Plates != null)
                    {
                        for (int p = 0; p < view.Plates.Count; p++)
                        {
                            if (view.Plates[p].Id == id)
                            {
                                src = SimRectToUnityCenter(view.Plates[p].X, view.Plates[p].Y, view.Plates[p].W, view.Plates[p].H, levelHeightPx);
                                active = view.Plates[p].Pressed;
                                found = true;
                                break;
                            }
                        }
                    }
                    if (!found && view.PuzzleNodes != null)
                    {
                        for (int n = 0; n < view.PuzzleNodes.Count; n++)
                        {
                            if (view.PuzzleNodes[n].Id == id)
                            {
                                src = SimRectToUnityCenter(view.PuzzleNodes[n].X, view.PuzzleNodes[n].Y, view.PuzzleNodes[n].W, view.PuzzleNodes[n].H, levelHeightPx);
                                active = view.PuzzleNodes[n].Active;
                                found = true;
                                break;
                            }
                        }
                    }
                    if (!found) continue;

                    Color col = negated
                        ? (active ? new Color(1f, 0.32f, 0.22f, 0.90f * pulse) : new Color(0.32f, 0.86f, 0.56f, 0.55f))
                        : (active ? new Color(0.24f, 0.95f, 1f, 0.92f * pulse) : new Color(0.48f, 0.34f, 0.22f, 0.48f));

                    // Orthogonal L-shaped conduit wire along the floor/wall for clean readability
                    Vector3 elbow = new Vector3(src.x, Mathf.Min(src.y, gateAnchor.y) - 0.12f - a * 0.14f, 0f);
                    Vector3 elbow2 = new Vector3(gateAnchor.x, elbow.y, 0f);
                    PlaceCircuitSegment(ref oIdx, src, elbow, 0.09f, col);
                    PlaceCircuitSegment(ref oIdx, elbow, elbow2, 0.09f, col);
                    PlaceCircuitSegment(ref oIdx, elbow2, gateAnchor, 0.09f, col);
                }
            }
        }
    }
}
