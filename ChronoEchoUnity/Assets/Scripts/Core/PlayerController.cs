#nullable enable
using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    public readonly struct SlashHitbox
    {
        public readonly bool Active;
        public readonly RectF Rect;
        public readonly float DirX;
        public readonly float DirY;
        public readonly int EventId;
        public readonly BulletOwner Owner;

        public SlashHitbox(bool active, RectF rect, float dirX, float dirY, int eventId, BulletOwner owner)
        {
            Active = active;
            Rect = rect;
            DirX = dirX;
            DirY = dirY;
            EventId = eventId;
            Owner = owner;
        }
    }

    public struct PlayerDirectionOverrides
    {
        public float? DashMoveX;
        public float? DashMoveY;
        public float? SlashMoveX;
        public float? SlashMoveY;
    }

    /// <summary>
    /// Deterministic Celeste/Katana-Zero player movement, 8-dir dash, wall-jump, and 4-dir melee slash.
    /// Exact C# port of TypeScript src/game/player.ts.
    /// </summary>
    public sealed class PlayerController
    {
        private const float Gravity = 1650f;
        private const float FallGravityMult = 1.25f;
        private const float MaxFallSpeed = 660f;
        private const float WallSlideMaxFall = 125f;

        private const float RunSpeed = 240f;
        private const float GroundAccel = 2600f;
        private const float GroundDecel = 2800f;
        private const float AirAccel = 1800f;
        private const float AirDecel = 1200f;

        private const float JumpVy = -595f;
        private const float JumpCutMult = 0.48f;
        private const float JumpCutThreshold = -120f;
        private const float EchoBounceVy = -635f;

        private const float WallJumpVx = 310f;
        private const float WallJumpVy = -550f;
        private const int WallJumpLockTicksMax = 12;

        private const float DashSpeed = 560f;
        private const int DashDurationTicks = 18;
        private const int DashCooldownTicksMax = 14;

        private const int SlashDurationTicks = 14;
        // Lance counters require a fresh cut. Ordinary hits keep the full active window.
        public bool CanCounterLance => SlashTicks > SlashDurationTicks - 7;
        private const int SlashCooldownTicksMax = 24;
        private const float SlashReachW = 48f;
        private const float SlashReachH = 44f;

        private const int InvulnDurationTicks = 72;
        private const int DropThroughTicksMax = 10;

        private const float InvSqrt2 = 0.7071067811865475f;

        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public readonly float W = GameConstants.PlayerW;
        public readonly float H = GameConstants.PlayerH;
        public int Facing = 1;
        public PlayerAnimState Anim = PlayerAnimState.Idle;
        public int Hp = 3;
        public int MaxHp = 3;
        public bool Grounded;
        public int OnWall;
        public bool DashReady = true;
        public bool Dashing;
        public int DashTicks;
        public int DashCooldownTicks;
        public float DashDirX = 1f;
        public float DashDirY;
        public int SlashTicks;
        public int SlashCooldownTicks;
        public float SlashDirX = 1f;
        public float SlashDirY;
        public float SlashAngle;
        public int SlashEventId;
        public int NextSlashId;
        public StrikeKind Strike { get; private set; }
        public int ChargeTicks, CounterTicks, JamTicks;
        private int _windup;
        private int _chainTicks;

        public bool Dodge(List<GameEvent> events)
        {
            if (!Dashing || DashTicks < 11 || CounterTicks > 0) return false;
            CounterTicks = 54;
            InvulnTicks = Math.Max(InvulnTicks, 24);
            events.Add(new GameEvent { Type = GameEventType.PerfectDodge, X = X + W/2, Y = Y + H/2 });
            return true;
        }
        private int _queuedTicks;
        private float _queuedX, _queuedY;
        private bool _bounced;
        private const int ChainWindow = 60;
        private const int InputBuffer = 6; // 50 ms at 120 Hz, shared by chain and dash.
        private int _dashBuffer;
        private float _bufferedDashX, _bufferedDashY;

        private void ClearDashBuffer()
        {
            _dashBuffer = 0;
            _bufferedDashX = _bufferedDashY = 0;
        }

        private void ClearChain()
        {
            _chainTicks = _queuedTicks = 0;
            _queuedX = _queuedY = 0;
        }

        public void OnStrikeDamage()
        {
            if (Strike != StrikeKind.Plunge || _bounced || Grounded || SlashTicks <= 0) return;
            _bounced = true;
            ApplyEchoBounce();
            Vy = -480f;
        }
        public int InvulnTicks;
        public bool Alive = true;
        public int CoyoteTicks;
        public int JumpBufferTicks;
        public int WallJumpLockTicks;
        public float SquashX = 1f;
        public float SquashY = 1f;
        public bool LastCornerNudge;

        private bool _jumpCutAllowed;
        private int _dropThroughTicks;

        public PlayerController(float spawnX, float spawnY, ChallengeModifier challenge = ChallengeModifier.Standard)
        {
            MaxHp = challenge == ChallengeModifier.GlassCannon ? 1 : 3;
            Reset(spawnX, spawnY);
        }

        public void Reset(float spawnX, float spawnY)
        {
            X = spawnX;
            Y = spawnY;
            PrevX = spawnX;
            PrevY = spawnY;
            Vx = 0f;
            Vy = 0f;
            Facing = 1;
            Anim = PlayerAnimState.Idle;
            Hp = MaxHp;
            Grounded = false;
            OnWall = 0;
            DashReady = true;
            Dashing = false;
            DashTicks = 0;
            DashCooldownTicks = 0;
            DashDirX = 1f;
            DashDirY = 0f;
            SlashTicks = 0;
            SlashCooldownTicks = 0;
            SlashDirX = 1f;
            SlashDirY = 0f;
            SlashAngle = 0f;
            SlashEventId = 0;
            NextSlashId = 0;
            ChargeTicks = CounterTicks = JamTicks = _windup = 0;
            Strike = StrikeKind.None;
            _bounced = false;
            ClearChain();
            ClearDashBuffer();
            InvulnTicks = 0;
            Alive = true;
            CoyoteTicks = 0;
            JumpBufferTicks = 0;
            WallJumpLockTicks = 0;
            SquashX = 1f;
            SquashY = 1f;
            LastCornerNudge = false;
            _jumpCutAllowed = false;
            _dropThroughTicks = 0;
        }

        public void Step(
            InputFrame input,
            LevelData level,
            IReadOnlyList<SolidRect> closedGates,
            List<GameEvent> events,
            float slowScale = 1f,
            PlayerDirectionOverrides? directionOverrides = null)
        {
            PrevX = X;
            PrevY = Y;
            LastCornerNudge = false;

            // Smooth squash & stretch recovery.
            SquashX += (1f - SquashX) * 0.2f;
            SquashY += (1f - SquashY) * 0.2f;
            if (Math.Abs(1f - SquashX) < 0.005f)
            {
                SquashX = 1f;
            }
            if (Math.Abs(1f - SquashY) < 0.005f)
            {
                SquashY = 1f;
            }

            if (!Alive)
            {
                Anim = PlayerAnimState.Dead;
                return;
            }

            float scale = Clamp(slowScale, 0.05f, 1f);
            float dt = GameConstants.FixedDtF * scale;

            if (InvulnTicks > 0)
            {
                InvulnTicks--;
            }
            if (DashCooldownTicks > 0)
            {
                DashCooldownTicks--;
            }
            if (SlashTicks > 0)
            {
                SlashTicks--;
            }
            if (SlashCooldownTicks > 0)
            {
                SlashCooldownTicks--;
            }
            if (WallJumpLockTicks > 0)
            {
                WallJumpLockTicks--;
            }
            if (_dropThroughTicks > 0)
            {
                _dropThroughTicks--;
            }

            if (Grounded)
            {
                CoyoteTicks = GameConstants.CoyoteTicks;
            }
            else if (CoyoteTicks > 0)
            {
                CoyoteTicks--;
            }

            if (input.JumpPressed)
            {
                JumpBufferTicks = GameConstants.JumpBufferTicks;
            }
            else if (JumpBufferTicks > 0)
            {
                JumpBufferTicks--;
            }

            float moveX = Clamp(input.MoveX, -1f, 1f);
            float moveY = Clamp(input.MoveY, -1f, 1f);

            if (!Dashing && WallJumpLockTicks == 0)
            {
                if (moveX > 0.1f)
                {
                    Facing = 1;
                }
                else if (moveX < -0.1f)
                {
                    Facing = -1;
                }
            }

            // Remember the press vector without changing locomotion or a simultaneous slash.
            float dashX = directionOverrides?.DashMoveX ?? moveX;
            float dashY = directionOverrides?.DashMoveY ?? moveY;
            if (input.DashPressed)
            {
                ClearDashBuffer();
                if (!Dashing && (!DashReady || DashCooldownTicks > 0))
                {
                    _dashBuffer = InputBuffer;
                    _bufferedDashX = Math.Abs(dashX) <= .2f && Math.Abs(dashY) <= .2f ? Facing : dashX;
                    _bufferedDashY = dashY;
                }
            }
            else if (_dashBuffer > 0)
            {
                if (!Dashing && DashReady && DashCooldownTicks == 0)
                {
                    input.DashPressed = true;
                    dashX = _bufferedDashX;
                    dashY = _bufferedDashY;
                    ClearDashBuffer();
                }
                else if (--_dashBuffer == 0) ClearDashBuffer();
            }

            if (CounterTicks > 0) CounterTicks--;
            if (JamTicks > 0) JamTicks--;
            bool heavy = _windup > 0 && --_windup == 0;
            if (heavy) input.SlashPressed = true;
            bool release = !input.AttackHeld && ChargeTicks >= 60;
            if (input.AttackHeld && _windup == 0)
            {
                ChargeTicks = Math.Min(120, ChargeTicks + 1);
                if (ChargeTicks == 18 || ChargeTicks == 60)
                    events.Add(new GameEvent { Type = ChargeTicks == 18 ? GameEventType.ChargeStart : GameEventType.ChargeReady, X = X, Y = Y });
            }
            else ChargeTicks = 0;
            if (release) _windup = 8;
            if (input.DashPressed && DashReady && DashCooldownTicks == 0)
            {
                ChargeTicks = _windup = 0;
                if (SlashTicks == 0) SlashCooldownTicks = 0;
            }
            // Melee slash trigger (4-way directional support).
            if (_chainTicks > 0) _chainTicks--;
            if (_queuedTicks > 0) _queuedTicks--;
            if (input.SlashPressed && _chainTicks > 0 && Grounded && SlashCooldownTicks > 0 && SlashCooldownTicks <= InputBuffer)
            {
                _queuedTicks = InputBuffer + 1;
                _queuedX = directionOverrides?.SlashMoveX ?? moveX;
                if (Math.Abs(_queuedX) <= 0.1f) _queuedX = Facing * 0.2f;
                _queuedY = directionOverrides?.SlashMoveY ?? moveY;
            }
            if (_windup == 0 && (input.SlashPressed || _queuedTicks > 0) && SlashCooldownTicks == 0)
            {
                float slashX = directionOverrides.HasValue && directionOverrides.Value.SlashMoveX.HasValue
                    ? Clamp(directionOverrides.Value.SlashMoveX.Value, -1f, 1f)
                    : moveX;
                float slashY = directionOverrides.HasValue && directionOverrides.Value.SlashMoveY.HasValue
                    ? Clamp(directionOverrides.Value.SlashMoveY.Value, -1f, 1f)
                    : moveY;

                if (!input.SlashPressed)
                {
                    slashX = _queuedX;
                    slashY = _queuedY;
                }
                _queuedTicks = 0;
                _queuedX = _queuedY = 0;
                float dirX = 0f;
                float dirY = 0f;
                if (slashY < -0.5f && Math.Abs(slashY) >= Math.Abs(slashX))
                {
                    dirY = -1f;
                }
                else if (slashY > 0.5f && Math.Abs(slashY) >= Math.Abs(slashX))
                {
                    dirY = 1f;
                }
                else if (slashX > 0.1f)
                {
                    dirX = 1f;
                }
                else if (slashX < -0.1f)
                {
                    dirX = -1f;
                }
                else
                {
                    dirX = Facing;
                }

                bool dashCut = Dashing || (input.DashPressed && DashReady && DashCooldownTicks == 0);
                bool onFloor = Grounded && !input.JumpPressed;
                Strike = heavy ? StrikeKind.Charged : CounterTicks > 0 ? StrikeKind.Riposte : dashCut ? StrikeKind.Dash
                    : dirY < 0 ? StrikeKind.Rising
                    : !onFloor ? (dirY > 0 ? StrikeKind.Plunge : StrikeKind.Air)
                    : dirY > 0 ? StrikeKind.First
                    : _chainTicks == 0 ? StrikeKind.First
                    : Strike == StrikeKind.First ? StrikeKind.Second : StrikeKind.Finisher;
                _chainTicks = dirY == 0 && (Strike == StrikeKind.First || Strike == StrikeKind.Second) ? ChainWindow : 0;
                if (Strike == StrikeKind.Riposte) CounterTicks = 0;
                _bounced = false;
                SlashDirX = dirX;
                SlashDirY = dirY;
                SlashAngle = (float)Math.Atan2(dirY, dirX);
                SlashTicks = SlashDurationTicks;
                SlashCooldownTicks = heavy ? 42 : SlashCooldownTicksMax;
                NextSlashId++;
                SlashEventId = NextSlashId;

                events.Add(new GameEvent
                {
                    Type = GameEventType.Slash,
                    Strike = Strike,
                    X = X + W * 0.5f,
                    Y = Y + H * 0.5f,
                    DirX = dirX,
                    DirY = dirY,
                    FromEcho = false,
                });
            }

            // 8-direction dash trigger.
            if (input.DashPressed && DashReady && DashCooldownTicks == 0 && !Dashing)
            {
                float dx = dashX > 0.2f ? 1f : (dashX < -0.2f ? -1f : 0f);
                float dy = dashY > 0.2f ? 1f : (dashY < -0.2f ? -1f : 0f);
                if (dx == 0f && dy == 0f)
                {
                    dx = Facing;
                    dy = 0f;
                }
                if (dx != 0f && dy != 0f)
                {
                    dx *= InvSqrt2;
                    dy *= InvSqrt2;
                }

                Dashing = true;
                DashReady = false;
                DashTicks = DashDurationTicks;
                DashDirX = dx;
                DashDirY = dy;
                if (dx > 0.1f)
                {
                    Facing = 1;
                }
                else if (dx < -0.1f)
                {
                    Facing = -1;
                }

                Vx = dx * DashSpeed;
                Vy = dy * DashSpeed;
                CoyoteTicks = 0;
                _jumpCutAllowed = false;

                if (Math.Abs(dx) >= Math.Abs(dy))
                {
                    SquashX = 1.35f;
                    SquashY = 0.72f;
                }
                else
                {
                    SquashX = 0.72f;
                    SquashY = 1.35f;
                }

                events.Add(new GameEvent
                {
                    Type = GameEventType.Dash,
                    X = X + W * 0.5f,
                    Y = Y + H * 0.5f,
                    DirX = dx,
                    DirY = dy,
                });
            }

            if (Dashing)
            {
                Vx = DashDirX * DashSpeed;
                Vy = DashDirY * DashSpeed;
                DashTicks--;
                if (DashTicks <= 0)
                {
                    Dashing = false;
                    DashCooldownTicks = DashCooldownTicksMax;
                    Vx *= 0.55f;
                    if (Vy < 0f)
                    {
                        Vy *= 0.5f;
                    }
                }
            }
            else
            {
                // Drop through one-way platform when holding down + pressing jump on a one-way ledge.
                bool droppedThrough = false;
                if (Grounded && moveY > 0.65f && input.JumpPressed && IsStandingOnlyOnOneWay(level, closedGates))
                {
                    _dropThroughTicks = DropThroughTicksMax;
                    Grounded = false;
                    CoyoteTicks = 0;
                    JumpBufferTicks = 0;
                    // Leave the one-way snap band even under slow motion, without tunnelling into a solid.
                    float clearance = Physics2D.OneWaySnapTolerancePx + 1f;
                    if (!Physics2D.OverlapsAnySolid(level, closedGates, X, Y + clearance, W, H))
                        Y += clearance;
                    droppedThrough = true;
                }

                // Jump & wall-jump resolution.
                if (!droppedThrough && JumpBufferTicks > 0)
                {
                    if (CoyoteTicks > 0)
                    {
                        Vy = JumpVy;
                        Grounded = false;
                        CoyoteTicks = 0;
                        JumpBufferTicks = 0;
                        _jumpCutAllowed = true;
                        SquashX = 0.76f;
                        SquashY = 1.28f;
                        events.Add(new GameEvent
                        {
                            Type = GameEventType.Jump,
                            X = X + W * 0.5f,
                            Y = Y + H,
                        });
                    }
                    else if (OnWall != 0)
                    {
                        int wallDir = OnWall;
                        Vx = -wallDir * WallJumpVx;
                        Vy = WallJumpVy;
                        Facing = -wallDir;
                        WallJumpLockTicks = WallJumpLockTicksMax;
                        JumpBufferTicks = 0;
                        _jumpCutAllowed = true;
                        SquashX = 0.78f;
                        SquashY = 1.26f;
                        events.Add(new GameEvent
                        {
                            Type = GameEventType.WallJump,
                            X = X + (wallDir == 1 ? W : 0f),
                            Y = Y + H * 0.5f,
                            WallDir = wallDir,
                        });
                    }
                }

                // Variable jump height cut on early release.
                if (!input.JumpHeld && _jumpCutAllowed && Vy < JumpCutThreshold)
                {
                    Vy *= JumpCutMult;
                    _jumpCutAllowed = false;
                }

                // Horizontal acceleration & deceleration.
                if (WallJumpLockTicks == 0)
                {
                    float targetVx = moveX * RunSpeed;
                    bool accelerating =
                        Math.Abs(moveX) > 0.05f &&
                        (SignF(moveX) == SignF(Vx) || Math.Abs(Vx) < 1f);
                    float rate = Grounded
                        ? (accelerating ? GroundAccel : GroundDecel)
                        : (accelerating ? AirAccel : AirDecel);
                    Vx = MoveToward(Vx, targetVx, rate * dt);
                }

                // Gravity & wall-slide cap.
                float grav = Vy > 0f ? Gravity * FallGravityMult : Gravity;
                Vy += grav * dt;

                if (!Grounded && OnWall != 0 && Vy > 0f && moveX * OnWall >= -0.1f)
                {
                    if (Vy > WallSlideMaxFall)
                    {
                        Vy = WallSlideMaxFall;
                    }
                }
                else if (Vy > MaxFallSpeed)
                {
                    Vy = MaxFallSpeed;
                }
            }

            bool wasGrounded = Grounded;
            float preImpactVy = Vy;
            // Aiming a plunge must not discard the platform under the player.
            bool dropOneWay = _dropThroughTicks > 0 || (Dashing && DashDirY > .65f);

            MoveResult result = Physics2D.MoveAndCollide(
                level,
                closedGates,
                new RectF(X, Y, W, H),
                Vx,
                Vy,
                dt,
                dropOneWay);

            X = result.X;
            Y = result.Y;
            Vx = result.Vx;
            Vy = result.Vy;
            Grounded = result.Grounded;
            OnWall = result.OnWall;
            LastCornerNudge = result.CornerCorrected;

            if (Grounded)
            {
                _jumpCutAllowed = false;
                if (!Dashing)
                {
                    DashReady = true;
                }
                if (!wasGrounded)
                {
                    float intensity = Clamp(preImpactVy / MaxFallSpeed, 0.15f, 1f);
                    SquashX = 1f + 0.25f * intensity;
                    SquashY = 1f - 0.22f * intensity;
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.Land,
                        X = X + W * 0.5f,
                        Y = Y + H,
                        Intensity = intensity,
                    });
                }
            }

            if (result.HitCeiling)
            {
                _jumpCutAllowed = false;
            }

            UpdateAnimState();
        }

        public RectF GetRect()
        {
            return new RectF(X, Y, W, H);
        }

        public SlashHitbox GetSlashHitbox()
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

            return new SlashHitbox(
                Alive && SlashTicks > 0,
                rect,
                SlashDirX,
                SlashDirY,
                SlashEventId,
                BulletOwner.Player);
        }

        public void RefreshDash()
        {
            DashReady = true;
            DashCooldownTicks = 0;
        }

        public void ApplyEchoBounce()
        {
            Vy = EchoBounceVy;
            Grounded = false;
            DashReady = true;
            Dashing = false;
            DashTicks = 0;
            CoyoteTicks = 0;
            _jumpCutAllowed = false;
            SquashX = 0.72f;
            SquashY = 1.34f;
            UpdateAnimState();
        }

        public bool Damage(int amount, List<GameEvent> events, float? knockX = null, DamageSource source = DamageSource.Unknown)
        {
            if (!Alive || InvulnTicks > 0 || amount <= 0)
            {
                return false;
            }

            ClearChain();
            ClearDashBuffer();
            ChargeTicks = CounterTicks = _windup = 0;
            Hp = Math.Max(0, Hp - amount);
            if (Hp <= 0)
            {
                Kill(events, source);
                return true;
            }

            InvulnTicks = InvulnDurationTicks;
            Dashing = false;
            DashTicks = 0;
            if (knockX.HasValue && knockX.Value != 0f)
            {
                Vx = SignF(knockX.Value) * 260f;
            }
            Vy = Math.Min(Vy, -240f);
            SquashX = 1.25f;
            SquashY = 0.78f;

            events.Add(new GameEvent
            {
                Type = GameEventType.PlayerHit,
                Source = source,
                X = X + W * 0.5f,
                Y = Y + H * 0.5f,
                Intensity = Clamp((float)amount / MaxHp, 0.25f, 1f),
            });

            return false;
        }

        public void Kill(List<GameEvent> events, DamageSource source = DamageSource.Unknown)
        {
            if (!Alive)
            {
                return;
            }
            ClearChain();
            ClearDashBuffer();
            Alive = false;
            Hp = 0;
            Vx = 0f;
            Vy = 0f;
            Dashing = false;
            DashTicks = 0;
            SlashTicks = 0;
            Anim = PlayerAnimState.Dead;
            events.Add(new GameEvent
            {
                Type = GameEventType.PlayerDie,
                Source = source,
                X = X + W * 0.5f,
                Y = Y + H * 0.5f,
            });
        }

        public void HashInto(Fnv1aHasher h)
        {
            h.Float(X)
                .Float(Y)
                .Float(Vx)
                .Float(Vy)
                .Int(Facing)
                .String(AnimToString(Anim))
                .Int(Hp)
                .Bool(Grounded)
                .Int(OnWall)
                .Bool(DashReady)
                .Bool(Dashing)
                .Int(DashTicks)
                .Int(DashCooldownTicks)
                .Float(DashDirX)
                .Float(DashDirY)
                .Int(SlashTicks)
                .Int(SlashCooldownTicks)
                .Float(SlashDirX)
                .Float(SlashDirY)
                .Int(SlashEventId)
                .Int(NextSlashId)
                .Int((int)Strike)
                .Int(_chainTicks).Int(_windup).Int(ChargeTicks).Int(CounterTicks).Int(JamTicks)
                .Int(_dashBuffer).Float(_bufferedDashX).Float(_bufferedDashY)
                .Int(_queuedTicks)
                .Float(_queuedX)
                .Float(_queuedY)
                .Bool(_bounced)
                .Int(InvulnTicks)
                .Bool(Alive)
                .Int(CoyoteTicks)
                .Int(JumpBufferTicks)
                .Int(WallJumpLockTicks)
                .Bool(_jumpCutAllowed)
                .Int(_dropThroughTicks);
        }

        public PlayerView ToView(EchoState echoState, int echoRecordTicks)
        {
            return new PlayerView
            {
                X = X,
                Y = Y,
                PrevX = PrevX,
                PrevY = PrevY,
                Vx = Vx,
                Vy = Vy,
                W = W,
                H = H,
                Facing = Facing,
                Anim = Anim,
                Hp = Hp,
                MaxHp = MaxHp,
                Grounded = Grounded,
                OnWall = OnWall,
                DashReady = Alive && DashReady && !Dashing && DashCooldownTicks == 0,
                Dashing = Dashing,
                DashDirX = DashDirX,
                DashDirY = DashDirY,
                ChargeTicks = ChargeTicks, CounterTicks = CounterTicks, JamTicks = JamTicks,
                SlashTimer = SlashTicks * GameConstants.FixedDtF,
                Strike = SlashTicks > 0 ? Strike : StrikeKind.None,
                SlashDirX = SlashDirX,
                SlashDirY = SlashDirY,
                SlashAngle = SlashAngle,
                InvulnTimer = InvulnTicks * GameConstants.FixedDtF,
                Alive = Alive,
                EchoState = echoState,
                EchoRecordTicks = echoRecordTicks,
                EchoMaxTicks = GameConstants.EchoMaxFrames,
                CoyoteTicks = CoyoteTicks,
                JumpBufferTicks = JumpBufferTicks,
                SquashX = SquashX,
                SquashY = SquashY,
            };
        }

        internal static string AnimToString(PlayerAnimState anim)
        {
            switch (anim)
            {
                case PlayerAnimState.Idle: return "idle";
                case PlayerAnimState.Run: return "run";
                case PlayerAnimState.Jump: return "jump";
                case PlayerAnimState.Fall: return "fall";
                case PlayerAnimState.Wall: return "wall";
                case PlayerAnimState.Dash: return "dash";
                case PlayerAnimState.Slash: return "slash";
                case PlayerAnimState.Dead: return "dead";
                default: return "idle";
            }
        }

        private void UpdateAnimState()
        {
            if (!Alive)
            {
                Anim = PlayerAnimState.Dead;
            }
            else if (Dashing)
            {
                Anim = PlayerAnimState.Dash;
            }
            else if (SlashTicks > 0)
            {
                Anim = PlayerAnimState.Slash;
            }
            else if (!Grounded && OnWall != 0 && Vy > 0f)
            {
                Anim = PlayerAnimState.Wall;
            }
            else if (!Grounded)
            {
                Anim = Vy < 0f ? PlayerAnimState.Jump : PlayerAnimState.Fall;
            }
            else if (Math.Abs(Vx) > 15f)
            {
                Anim = PlayerAnimState.Run;
            }
            else
            {
                Anim = PlayerAnimState.Idle;
            }
        }

        private bool IsStandingOnlyOnOneWay(LevelData level, IReadOnlyList<SolidRect> closedGates)
        {
            const float tileSize = GameConstants.TileSize;
            float footY = Y + H;
            int footTy = (int)Math.Floor((double)(footY + 1f) / tileSize);
            int minTx = (int)Math.Floor((double)(X + 1e-4f) / tileSize);
            int maxTx = (int)Math.Floor((double)(X + W - 1e-4f) / tileSize);

            bool hasOneWay = false;
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                TileType tile = Physics2D.GetTile(level, tx, footTy);
                if (tile == TileType.Solid)
                {
                    return false;
                }
                if (tile == TileType.OneWay)
                {
                    hasOneWay = true;
                }
            }

            if (closedGates != null)
            {
                for (int i = 0; i < closedGates.Count; i++)
                {
                    SolidRect g = closedGates[i];
                    if (X + 1e-4f < g.X + g.W &&
                        X + W - 1e-4f > g.X &&
                        footY + 1f > g.Y &&
                        footY <= g.Y + 2f)
                    {
                        return false;
                    }
                }
            }

            return hasOneWay;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static float SignF(float v)
        {
            if (v > 0f) return 1f;
            if (v < 0f) return -1f;
            return 0f;
        }

        private static float MoveToward(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta)
            {
                return target;
            }
            return current + SignF(target - current) * maxDelta;
        }
    }
}
