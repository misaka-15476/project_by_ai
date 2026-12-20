#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChronoEcho.Core
{
    public readonly struct EchoSlashHitbox
    {
        public readonly bool Active;
        public readonly RectF Rect;
        public readonly float DirX;
        public readonly float DirY;
        public readonly int EventId;
        public readonly BulletOwner Owner;

        public EchoSlashHitbox(bool active, RectF rect, float dirX, float dirY, int eventId, BulletOwner owner)
        {
            Active = active;
            Rect = rect;
            DirX = dirX;
            DirY = dirY;
            EventId = eventId;
            Owner = owner;
        }
    }

    /// <summary>
    /// Deterministic Chrono-Echo recorder, pre-allocated SoA playback, kinematic head-bounce, and slash deduplication.
    /// Exact C# port of TypeScript src/game/echo.ts.
    /// </summary>
    public sealed class ChronoEchoSystem
    {
        private const int EchoMinRecordFrames = 6;
        private const int EchoHoldTicks = 300; // 2.5s hold at final pose after playback completes
        private const int EchoBounceCooldownTicks = 18;
        private const int EchoPathStride = 6;

        private const float SlashReachW = 48f;
        private const float SlashReachH = 44f;

        private readonly float[] _bufX = new float[GameConstants.EchoMaxFrames];
        private readonly float[] _bufY = new float[GameConstants.EchoMaxFrames];
        private readonly float[] _bufVx = new float[GameConstants.EchoMaxFrames];
        private readonly float[] _bufVy = new float[GameConstants.EchoMaxFrames];
        private readonly sbyte[] _bufFacing = new sbyte[GameConstants.EchoMaxFrames];
        private readonly bool[] _bufGrounded = new bool[GameConstants.EchoMaxFrames];
        private bool _grounded;
        private readonly byte[] _bufAnim = new byte[GameConstants.EchoMaxFrames];
        private readonly StrikeKind[] _strikes = new StrikeKind[GameConstants.EchoMaxFrames];
        public StrikeKind Strike { get; private set; }
        private readonly byte[] _bufSlashActive = new byte[GameConstants.EchoMaxFrames];
        private readonly float[] _bufSlashDirX = new float[GameConstants.EchoMaxFrames];
        private readonly float[] _bufSlashDirY = new float[GameConstants.EchoMaxFrames];
        private readonly int[] _bufSlashEventId = new int[GameConstants.EchoMaxFrames];

        public EchoState State = EchoState.Idle;
        public int RecordCount;
        public int PlayIndex;
        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public readonly float W = GameConstants.EchoW;
        public readonly float H = GameConstants.EchoH;
        public int Facing = 1;
        public PlayerAnimState Anim = PlayerAnimState.Idle;
        public bool SlashActive;
        public bool CanCounterLance { get; private set; }
        public float SlashDirX = 1f;
        public float SlashDirY;
        public int SlashEventId;
        public int BounceCooldownTicks;

        public readonly HashSet<string> HitRecords = new HashSet<string>();

        private int _holdTicks;
        private int _lastEmittedSlashEventId = -1;

        public void Reset(List<GameEvent>? events = null)
        {
            if (events != null && State != EchoState.Idle)
            {
                events.Add(new GameEvent
                {
                    Type = GameEventType.EchoClear,
                    X = X + W * 0.5f,
                    Y = Y + H * 0.5f,
                });
            }

            State = EchoState.Idle;
            RecordCount = 0;
            PlayIndex = 0;
            _holdTicks = 0;
            X = 0f;
            Y = 0f;
            PrevX = 0f;
            PrevY = 0f;
            Vx = 0f;
            Vy = 0f;
            Facing = 1;
            Anim = PlayerAnimState.Idle;
            SlashActive = false;
            SlashDirX = 1f;
            SlashDirY = 0f;
            SlashEventId = 0;
            Strike = StrikeKind.None;
            BounceCooldownTicks = 0;
            _lastEmittedSlashEventId = -1;
            HitRecords.Clear();
        }

        public void HandleToggle(PlayerController player, List<GameEvent> events)
        {
            if (!player.Alive)
            {
                return;
            }

            if (State == EchoState.Idle)
            {
                StartRecording(player, events);
            }
            else if (State == EchoState.Recording)
            {
                if (RecordCount >= EchoMinRecordFrames)
                {
                    SpawnEcho(events);
                }
                else
                {
                    State = EchoState.Idle;
                    RecordCount = 0;
                    PlayIndex = 0;
                    _holdTicks = 0;
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.EchoClear,
                        X = player.X + player.W * 0.5f,
                        Y = player.Y + player.H * 0.5f,
                    });
                }
            }
            else
            {
                // Active: clear current Echo and immediately start recording a new one.
                events.Add(new GameEvent
                {
                    Type = GameEventType.EchoClear,
                    X = X + W * 0.5f,
                    Y = Y + H * 0.5f,
                });
                SlashActive = false;
                StartRecording(player, events);
            }
        }

        public void RecordFrame(PlayerController player, List<GameEvent> events)
        {
            if (State != EchoState.Recording || !player.Alive)
            {
                return;
            }
            if (RecordCount >= GameConstants.EchoMaxFrames)
            {
                SpawnEcho(events);
                return;
            }

            int idx = RecordCount;
            _bufX[idx] = player.X;
            _bufY[idx] = player.Y;
            _bufVx[idx] = player.Vx;
            _bufVy[idx] = player.Vy;
            _bufFacing[idx] = (sbyte)(player.Facing < 0 ? -1 : 1);
            _bufGrounded[idx] = player.Grounded;
            _bufAnim[idx] = EncodeAnim(player.Anim);
            _strikes[idx] = player.Strike;
            _bufSlashActive[idx] = (byte)(player.CanCounterLance ? 2 : player.SlashTicks > 0 ? 1 : 0);
            _bufSlashDirX[idx] = player.SlashDirX;
            _bufSlashDirY[idx] = player.SlashDirY;
            _bufSlashEventId[idx] = player.SlashEventId;

            RecordCount++;

            if (RecordCount >= GameConstants.EchoMaxFrames)
            {
                SpawnEcho(events);
            }
        }

        public void StepPlayback(List<GameEvent> events)
        {
            if (BounceCooldownTicks > 0)
            {
                BounceCooldownTicks--;
            }

            if (State != EchoState.Active)
            {
                return;
            }

            PrevX = X;
            PrevY = Y;

            if (PlayIndex < RecordCount)
            {
                int idx = PlayIndex;
                ApplyFrame(idx);

                if (SlashActive && SlashEventId > 0 && SlashEventId != _lastEmittedSlashEventId)
                {
                    _lastEmittedSlashEventId = SlashEventId;
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.Slash,
                          Strike = Strike,
                        X = X + W * 0.5f,
                        Y = Y + H * 0.5f,
                        DirX = SlashDirX,
                        DirY = SlashDirY,
                        FromEcho = true,
                    });
                }

                PlayIndex++;
            }
            else
            {
                // Hold final recorded pose as a static violet holo-anchor for 2.5s.
                Vx = 0f;
                Vy = 0f;
                SlashActive = false;
                Anim = PlayerAnimState.Idle;
                _holdTicks++;

                if (_holdTicks > EchoHoldTicks)
                {
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.EchoClear,
                        X = X + W * 0.5f,
                        Y = Y + H * 0.5f,
                    });
                    State = EchoState.Idle;
                    PlayIndex = 0;
                    _holdTicks = 0;
                    SlashActive = false;
                    _lastEmittedSlashEventId = -1;
                    HitRecords.Clear();
                }
            }
        }

        public bool CheckHeadBounce(PlayerController player, List<GameEvent> events)
        {
            if (State != EchoState.Active ||
                BounceCooldownTicks > 0 ||
                !player.Alive ||
                player.Vy <= 0f)
            {
                return false;
            }

            bool horizOverlap = player.X + player.W > X - 4f && player.X < X + W + 4f;
            if (!horizOverlap)
            {
                return false;
            }

            float prevRel = (player.PrevY + player.H) - PrevY;
            float currRel = (player.Y + player.H) - Y;
            bool verticalCross = prevRel <= 8f && currRel >= -4f;
            if (!verticalCross)
            {
                return false;
            }

            BounceCooldownTicks = EchoBounceCooldownTicks;
            if (player.Y + player.H > Y)
            {
                player.Y = Y - player.H;
            }
            player.ApplyEchoBounce();

            events.Add(new GameEvent
            {
                Type = GameEventType.EchoBounce,
                X = X + W * 0.5f,
                Y = Y,
            });

            return true;
        }

        public bool CanHitTarget(int eventId, string targetId)
        {
            return !HitRecords.Contains(MakeHitKey(eventId, targetId));
        }

        public void MarkTargetHit(int eventId, string targetId)
        {
            HitRecords.Add(MakeHitKey(eventId, targetId));
        }

        public RectF GetRect()
        {
            return new RectF(X, Y, W, H);
        }

        public EchoSlashHitbox GetSlashHitbox()
        {
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            RectF rect;

            if (Math.Abs(SlashDirX) >= Math.Abs(SlashDirY))
            {
                if (SlashDirX >= 0f)
                {
                    rect = new RectF(
                        X + W * 0.35f,
                        cy - SlashReachH * 0.5f,
                        SlashReachW,
                        SlashReachH);
                }
                else
                {
                    rect = new RectF(
                        X + W * 0.65f - SlashReachW,
                        cy - SlashReachH * 0.5f,
                        SlashReachW,
                        SlashReachH);
                }
            }
            else if (SlashDirY < 0f)
            {
                rect = new RectF(
                    cx - SlashReachH * 0.5f,
                    Y + H * 0.65f - SlashReachW,
                    SlashReachH,
                    SlashReachW);
            }
            else
            {
                rect = new RectF(
                    cx - SlashReachH * 0.5f,
                    Y + H * 0.35f,
                    SlashReachH,
                    SlashReachW);
            }

            return new EchoSlashHitbox(
                State == EchoState.Active && SlashActive,
                rect,
                SlashDirX,
                SlashDirY,
                SlashEventId,
                BulletOwner.Echo);
        }

        public void HashInto(Fnv1aHasher h)
        {
            h.String(StateToString(State))
                .Int(RecordCount)
                .Int(PlayIndex)
                .Int(_holdTicks)
                .Float(X)
                .Float(Y)
                .Float(Vx)
                .Float(Vy)
                .Int(Facing)
                .String(PlayerController.AnimToString(Anim))
                .Bool(SlashActive)
                .Float(SlashDirX)
                .Float(SlashDirY)
                .Int(SlashEventId)
                .Int((int)Strike)
                .Int(BounceCooldownTicks)
                .Int(_lastEmittedSlashEventId)
                .Int(HitRecords.Count);
        }

        public EchoView ToView()
        {
            List<Vec2> recordingPath = new List<Vec2>();
            if (State == EchoState.Recording || State == EchoState.Active)
            {
                for (int i = 0; i < RecordCount; i += EchoPathStride)
                {
                    recordingPath.Add(new Vec2(_bufX[i] + W * 0.5f, _bufY[i] + H * 0.5f));
                }
                if (RecordCount > 0 && (RecordCount - 1) % EchoPathStride != 0)
                {
                    int last = RecordCount - 1;
                    recordingPath.Add(new Vec2(_bufX[last] + W * 0.5f, _bufY[last] + H * 0.5f));
                }
            }

            float progress = 0f;
            if (State == EchoState.Recording)
            {
                progress = (float)RecordCount / GameConstants.EchoMaxFrames;
            }
            else if (State == EchoState.Active)
            {
                int total = Math.Max(1, RecordCount + EchoHoldTicks);
                progress = Math.Min(1f, (float)(PlayIndex + _holdTicks) / total);
            }

            return new EchoView
            {
                Active = State == EchoState.Active,
                X = X,
                Y = Y,
                PrevX = PrevX,
                PrevY = PrevY,
                Vx = Vx,
                Vy = Vy,
                W = W,
                H = H,
                Facing = Facing,
                Grounded = State == EchoState.Active && _grounded,
                Anim = Anim,
                SlashActive = State == EchoState.Active && SlashActive,
                Strike = SlashActive ? Strike : StrikeKind.None,
                SlashDirX = SlashDirX,
                SlashDirY = SlashDirY,
                Progress = progress,
                PlaybackRemainingTicks = State == EchoState.Active ? Math.Max(0, RecordCount - PlayIndex) : 0,
                HoldRemainingTicks = State == EchoState.Active ? Math.Max(0, EchoHoldTicks - _holdTicks) : 0,
                RecordingPath = recordingPath,
            };
        }

        private void StartRecording(PlayerController player, List<GameEvent> events)
        {
            State = EchoState.Recording;
            RecordCount = 0;
            PlayIndex = 0;
            _holdTicks = 0;
            _lastEmittedSlashEventId = -1;
            HitRecords.Clear();
            events.Add(new GameEvent
            {
                Type = GameEventType.EchoRecordStart,
                X = player.X + player.W * 0.5f,
                Y = player.Y + player.H * 0.5f,
            });
        }

        private void SpawnEcho(List<GameEvent> events)
        {
            State = EchoState.Active;
            PlayIndex = 0;
            _holdTicks = 0;
            BounceCooldownTicks = 0;
            _lastEmittedSlashEventId = -1;
            HitRecords.Clear();

            ApplyFrame(0);
            PrevX = X;
            PrevY = Y;

            events.Add(new GameEvent
            {
                Type = GameEventType.EchoSpawn,
                X = X + W * 0.5f,
                Y = Y + H * 0.5f,
                Frames = RecordCount,
            });
        }

        private void ApplyFrame(int idx)
        {
            X = _bufX[idx];
            Y = _bufY[idx];
            Vx = _bufVx[idx];
            Vy = _bufVy[idx];
            Facing = _bufFacing[idx] < 0 ? -1 : 1;
            _grounded = _bufGrounded[idx];
            Anim = DecodeAnim(_bufAnim[idx]);
            SlashActive = _bufSlashActive[idx] != 0;
            CanCounterLance = _bufSlashActive[idx] == 2;
            SlashDirX = _bufSlashDirX[idx];
            SlashDirY = _bufSlashDirY[idx];
            SlashEventId = _bufSlashEventId[idx];
            Strike = _strikes[idx];
        }

        private static byte EncodeAnim(PlayerAnimState anim)
        {
            int code = (int)anim;
            if (code < 0 || code > 7)
            {
                return 0;
            }
            return (byte)code;
        }

        private static PlayerAnimState DecodeAnim(byte code)
        {
            if (code > 7)
            {
                return PlayerAnimState.Idle;
            }
            return (PlayerAnimState)code;
        }

        private static string StateToString(EchoState state)
        {
            switch (state)
            {
                case EchoState.Idle: return "idle";
                case EchoState.Recording: return "recording";
                case EchoState.Active: return "active";
                default: return "idle";
            }
        }

        private static string MakeHitKey(int eventId, string targetId)
        {
            return eventId.ToString(CultureInfo.InvariantCulture) + ":" + targetId;
        }
    }
}
