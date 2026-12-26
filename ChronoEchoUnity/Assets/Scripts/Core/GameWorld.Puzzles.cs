#nullable enable
using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    public sealed partial class GameWorld
    {
        private sealed class PuzzleNodeRuntime
        {
            public readonly string Id;
            public readonly PuzzleNodeKind Kind;
            public readonly float X;
            public readonly float Y;
            public readonly float W;
            public readonly float H;
            public readonly int DurationTicks;
            public readonly int Order;
            public bool Active;
            public int TimerTicks;
            public int CooldownTicks;

            public PuzzleNodeRuntime(string id, PuzzleNodeKind kind, float x, float y, float w, float h, int durationTicks, int order)
            {
                Id = id;
                Kind = kind;
                X = x;
                Y = y;
                W = w;
                H = h;
                DurationTicks = durationTicks;
                Order = order;
            }

            public RectF GetRect() => new RectF(X, Y, W, H);
        }

        private const int ChimeSequenceWindowTicks = 540; // 4.5s window (paused by F TimeFreeze!)
        private readonly List<PuzzleNodeRuntime> _puzzleNodes = new List<PuzzleNodeRuntime>();
        private int _chimeProgress;
        private int _chimeTimerTicks;
        private bool _chimeSolved;

        private void InitPuzzleNodes()
        {
            const float tileSize = GameConstants.TileSize;
            _puzzleNodes.Clear();
            _chimeProgress = 0;
            _chimeTimerTicks = 0;
            _chimeSolved = false;
            if (Level.PuzzleNodes == null) return;
            for (int i = 0; i < Level.PuzzleNodes.Count; i++)
            {
                PuzzleNodeDef d = Level.PuzzleNodes[i];
                float w = tileSize;
                float h = d.Kind == PuzzleNodeKind.ChimeBell ? tileSize * 1.4f : tileSize;
                float px = d.Tx * tileSize;
                float py = (d.Ty + 1) * tileSize - h;
                _puzzleNodes.Add(new PuzzleNodeRuntime(d.Id, d.Kind, px, py, w, h, d.DurationTicks, d.Order));
            }
        }

        private void ResetPuzzleNodesToInitial()
        {
            _chimeProgress = 0;
            _chimeTimerTicks = 0;
            _chimeSolved = false;
            for (int i = 0; i < _puzzleNodes.Count; i++)
            {
                _puzzleNodes[i].Active = false;
                _puzzleNodes[i].TimerTicks = 0;
                _puzzleNodes[i].CooldownTicks = 0;
            }
        }

        private void UpdatePuzzleNodes(bool frozen, List<GameEvent> events)
        {
            if (_puzzleNodes.Count == 0) return;

            for (int i = 0; i < _puzzleNodes.Count; i++)
            {
                PuzzleNodeRuntime n = _puzzleNodes[i];
                if (n.CooldownTicks > 0) n.CooldownTicks--;

                // TimeFreeze (F) pauses countdown levers and timed prisms!
                if (!frozen && n.Active && n.DurationTicks > 0 && n.TimerTicks > 0)
                {
                    n.TimerTicks--;
                    if (n.TimerTicks <= 0)
                    {
                        n.Active = false;
                        events.Add(new GameEvent
                        {
                            Type = GameEventType.PlateToggle,
                            X = n.X + n.W * 0.5f,
                            Y = n.Y + n.H * 0.5f,
                            Id = n.Id,
                            Pressed = false,
                        });
                    }
                }
            }

            if (!frozen && _chimeProgress > 0 && !_chimeSolved)
            {
                _chimeTimerTicks--;
                if (_chimeTimerTicks <= 0)
                {
                    ResetChimeSequence();
                }
            }
        }

        private void ResetChimeSequence()
        {
            _chimeProgress = 0;
            _chimeTimerTicks = 0;
            for (int i = 0; i < _puzzleNodes.Count; i++)
            {
                if (_puzzleNodes[i].Kind == PuzzleNodeKind.ChimeBell)
                {
                    _puzzleNodes[i].Active = false;
                    _puzzleNodes[i].TimerTicks = 0;
                }
            }
        }

        private void ActivatePuzzleNode(PuzzleNodeRuntime n, List<GameEvent> events)
        {
            if (n.CooldownTicks > 0) return;
            n.CooldownTicks = 20;

            if (n.Kind == PuzzleNodeKind.LeverToggle)
            {
                n.Active = !n.Active;
                events.Add(new GameEvent
                {
                    Type = GameEventType.PlateToggle,
                    X = n.X + n.W * 0.5f,
                    Y = n.Y + n.H * 0.5f,
                    Id = n.Id,
                    Pressed = n.Active,
                });
                return;
            }

            if (n.Kind == PuzzleNodeKind.LeverTimed || n.Kind == PuzzleNodeKind.PrismTarget)
            {
                n.Active = true;
                n.TimerTicks = n.DurationTicks;
                events.Add(new GameEvent
                {
                    Type = GameEventType.PlateToggle,
                    X = n.X + n.W * 0.5f,
                    Y = n.Y + n.H * 0.5f,
                    Id = n.Id,
                    Pressed = true,
                });
                return;
            }

            if (n.Kind == PuzzleNodeKind.ChimeBell)
            {
                if (_chimeSolved) return;
                int expected = _chimeProgress + 1;
                if (n.Order == expected)
                {
                    n.Active = true;
                    _chimeProgress = expected;
                    _chimeTimerTicks = ChimeSequenceWindowTicks;
                    int maxOrder = 0;
                    for (int i = 0; i < _puzzleNodes.Count; i++)
                        if (_puzzleNodes[i].Kind == PuzzleNodeKind.ChimeBell && _puzzleNodes[i].Order > maxOrder)
                            maxOrder = _puzzleNodes[i].Order;
                    if (_chimeProgress >= maxOrder && maxOrder > 0)
                    {
                        _chimeSolved = true;
                        _chimeTimerTicks = 0;
                    }
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.PlateToggle,
                        X = n.X + n.W * 0.5f,
                        Y = n.Y + n.H * 0.5f,
                        Id = n.Id,
                        Pressed = true,
                    });
                }
                else
                {
                    // Struck out of order -> reset chime sequence!
                    ResetChimeSequence();
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.ShieldBlock,
                        X = n.X + n.W * 0.5f,
                        Y = n.Y + n.H * 0.5f,
                        Id = n.Id,
                    });
                }
            }
        }

        private void TriggerPuzzleNodesBySlash(RectF slashRect, List<GameEvent> events)
        {
            if (_puzzleNodes.Count == 0) return;
            for (int i = 0; i < _puzzleNodes.Count; i++)
            {
                PuzzleNodeRuntime n = _puzzleNodes[i];
                // PrismTarget strictly requires a parried projectile to reward deflection puzzles!
                if (n.Kind == PuzzleNodeKind.PrismTarget) continue;
                if (Physics2D.RectOverlap(slashRect, n.GetRect()))
                {
                    ActivatePuzzleNode(n, events);
                }
            }
        }

        private bool TriggerPuzzleNodesByBullet(float x1, float y1, float x2, float y2, float radius, bool parried, List<GameEvent> events)
        {
            if (_puzzleNodes.Count == 0 || !parried) return false;
            for (int i = 0; i < _puzzleNodes.Count; i++)
            {
                PuzzleNodeRuntime n = _puzzleNodes[i];
                if (SegmentIntersectsRect(x1, y1, x2, y2, n.GetRect(), radius + 4f))
                {
                    ActivatePuzzleNode(n, events);
                    return true;
                }
            }
            return false;
        }

        private bool IsSignalAtomActive(string atom)
        {
            if (string.IsNullOrEmpty(atom)) return false;
            bool negate = false;
            if (atom[0] == '!')
            {
                negate = true;
                atom = atom.Substring(1);
            }
            bool val = false;
            if (string.Equals(atom, "chime:all", StringComparison.Ordinal))
            {
                val = _chimeSolved;
            }
            else
            {
                for (int i = 0; i < _plates.Count; i++)
                {
                    if (string.Equals(_plates[i].Id, atom, StringComparison.Ordinal))
                    {
                        val = _plates[i].Pressed;
                        break;
                    }
                }
                if (!val)
                {
                    for (int i = 0; i < _puzzleNodes.Count; i++)
                    {
                        if (string.Equals(_puzzleNodes[i].Id, atom, StringComparison.Ordinal))
                        {
                            val = _puzzleNodes[i].Active;
                            break;
                        }
                    }
                }
            }
            return negate ? !val : val;
        }

        /// <summary>
        /// Evaluates simple or composite gate expressions:
        /// - "p1" (single plate or puzzle node)
        /// - "p1&amp;p2" (AND: both active simultaneously)
        /// - "p1^p2" (XOR: strictly one active)
        /// - "p1|p2" (OR: either active)
        /// - "!p1" (NOT prefix)
        /// - "chime:all" (I -> II -> III sequential bell lock solved)
        /// </summary>
        private bool EvaluateGateSignal(string expr)
        {
            if (string.IsNullOrEmpty(expr)) return false;
            if (expr.IndexOf('&') >= 0)
            {
                string[] parts = expr.Split('&');
                for (int i = 0; i < parts.Length; i++)
                    if (!IsSignalAtomActive(parts[i])) return false;
                return true;
            }
            if (expr.IndexOf('^') >= 0)
            {
                string[] parts = expr.Split('^');
                bool acc = false;
                for (int i = 0; i < parts.Length; i++)
                    acc ^= IsSignalAtomActive(parts[i]);
                return acc;
            }
            if (expr.IndexOf('|') >= 0)
            {
                string[] parts = expr.Split('|');
                for (int i = 0; i < parts.Length; i++)
                    if (IsSignalAtomActive(parts[i])) return true;
                return false;
            }
            return IsSignalAtomActive(expr);
        }

        private void HashPuzzleNodesInto(Fnv1aHasher h)
        {
            if (_puzzleNodes.Count == 0) return;
            h.Int(_puzzleNodes.Count).Int(_chimeProgress).Int(_chimeTimerTicks).Bool(_chimeSolved);
            for (int i = 0; i < _puzzleNodes.Count; i++)
            {
                PuzzleNodeRuntime n = _puzzleNodes[i];
                h.String(n.Id).Bool(n.Active).Int(n.TimerTicks).Int(n.CooldownTicks);
            }
        }

        private PuzzleNodeView[] BuildPuzzleNodeViews()
        {
            if (_puzzleNodes.Count == 0) return Array.Empty<PuzzleNodeView>();
            var views = new PuzzleNodeView[_puzzleNodes.Count];
            for (int i = 0; i < _puzzleNodes.Count; i++)
            {
                PuzzleNodeRuntime n = _puzzleNodes[i];
                float ratio = 0f;
                if (n.Kind == PuzzleNodeKind.ChimeBell && _chimeProgress > 0 && !_chimeSolved)
                    ratio = (float)_chimeTimerTicks / ChimeSequenceWindowTicks;
                else if (n.Active && n.DurationTicks > 0)
                    ratio = (float)n.TimerTicks / n.DurationTicks;
                views[i] = new PuzzleNodeView
                {
                    Id = n.Id,
                    Kind = n.Kind,
                    X = n.X,
                    Y = n.Y,
                    W = n.W,
                    H = n.H,
                    Active = n.Active,
                    TimerRatio = ratio,
                    Order = n.Order,
                    ChimeProgress = _chimeProgress,
                };
            }
            return views;
        }
    }
}
