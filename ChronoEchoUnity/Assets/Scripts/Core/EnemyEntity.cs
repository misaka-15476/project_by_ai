#nullable enable
using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    public enum EnemyState
    {
        Idle = 0,
        Charge = 1,
        Recover = 2,
        Patrol = 3,
        Alert = 4,
        Stunned = 5,
        Telegraph = 6,
        Lunge = 7,
        Dead = 8,
    }

    public readonly struct EnemyDamageResult
    {
        public readonly int Dealt;
        public readonly bool Blocked;
        public readonly bool ShieldBroken;
        public readonly bool Killed;
        public readonly int KnockbackDir;

        public EnemyDamageResult(int dealt, bool blocked, bool shieldBroken, bool killed, int knockbackDir)
        {
            Dealt = dealt;
            Blocked = blocked;
            ShieldBroken = shieldBroken;
            Killed = killed;
            KnockbackDir = knockbackDir;
        }
    }

    public delegate void SpawnBulletCallback(
        float x,
        float y,
        float vx,
        float vy,
        BulletOwner owner,
        float radius = 5f);

    public struct EnemyUpdateContext
    {
        public LevelData Level;
        public IReadOnlyList<SolidRect> ExtraSolids;
        public RectF PlayerRect;
        public bool PlayerAlive;
        public List<GameEvent> Events;
        public List<RayDebug> Rays;
        public SpawnBulletCallback SpawnBullet;
    }

    /// <summary>
    /// Deterministic enemy AI state machines (Turret, Shield Sentinel, Stalker Assassin).
    /// Exact C# port of TypeScript src/game/enemies.ts.
    /// </summary>
    public sealed partial class EnemyEntity
    {
        private const float Gravity = 1050f;
        private const float MaxFallSpeed = 560f;

        // Turret constants (120Hz ticks)
        private const float TurretW = 26f;
        private const float TurretH = 26f;
        private const int TurretHp = 2;
        private const float TurretRange = 420f;
        private int TurretChargeTicks => 78 - 4 * _tier;
        private int TurretRecoverTicks => 108 - 8 * _tier;
        private const int TurretInitialCooldown = 42;
        private float TurretBoltSpeed => 320f + 18f * _tier;

        // Shield sentinel constants
        private const float ShieldW = 26f;
        private const float ShieldH = 34f;
        private const int ShieldHp = 3;
        private const float ShieldDefaultPatrolPx = 96f;
        private const float ShieldPatrolSpeed = 58f;
        private float ShieldAlertSpeed => 74f + 8f * _tier;
        private const float ShieldAlertRangeX = 210f;
        private const float ShieldAlertRangeY = 96f;
        private const int ShieldStunTicks = 240; // 2.0s

        // Stalker assassin constants
        private const float StalkerW = 22f;
        private const float StalkerH = 30f;
        private const int StalkerHp = 2;
        private const float StalkerDetectX = 280f;
        private const float StalkerDetectY = 112f;
        private int StalkerTelegraphTicks => 50 - 2 * _tier;
        private const int StalkerLungeTicks = 31; // ~0.26s
        private float StalkerLungeSpeed => 440f + 15f * _tier;
        private int StalkerRecoverTicks => 66 - 5 * _tier;

        private const int HitFlashMaxTicks = 12;
        private const int InvulnOnHitTicks = 14;

        public readonly string Id;
        public readonly EnemyKind Kind;
        public readonly float W;
        public readonly float H;
        public readonly int MaxHp;
        public readonly float HomeX;
        public readonly float HomeY;
        public readonly float PatrolRangePx;

        public float X;
        public float Y;
        public float PrevX;
        public float PrevY;
        public float Vx;
        public float Vy;
        public int Facing;
        public int Hp;
        public EnemyState State;
        public float Telegraph;
        public bool ShieldActive;
        public bool Stunned;
        public int Poise = 3;
        public int LastStrikeTick = -100;
        public bool LastEcho;
        public bool Hammer => Id == "dojo-hammer" || Id=="knight";
        public bool Drone => Id == "dojo-drone";
        public bool Dummy => Id == "dojo-dummy";
        public bool Alive = true;

        public int HitFlashTicks;
        public int InvulnTicks;

        private int _stateTicks;
        private int _cooldownTicks;
        private int _knightBeat;
        public bool Sweeping => (Id=="knight" || (Hammer && _tier == 4)) && (_knightBeat % 2)==1;
        private int _stunTicks;
        private float _aimDirX = -1f;
        private float _aimDirY;
        private bool _grounded;

        private readonly int _tier;

        public EnemyEntity(EnemyDef def, int tier = 0)
        {
            _tier = Math.Max(0, Math.Min(4, tier));
            const float tileSize = GameConstants.TileSize;
            Id = def.Id;
            Kind = def.Kind;
            Facing = def.Facing.HasValue && def.Facing.Value == 1 ? 1 : -1;
            PatrolRangePx = ResolvePatrolRangePx(def.PatrolRange);

            if (def.Kind == EnemyKind.Turret)
            {
                W = TurretW;
                H = TurretH;
                MaxHp = TurretHp;
                X = def.Tx * tileSize + (tileSize - W) * 0.5f;
                Y = def.Ty * tileSize + (tileSize - H) * 0.5f;
                State = EnemyState.Idle;
                ShieldActive = false;
                _cooldownTicks = TurretInitialCooldown;
            }
            else if (def.Kind == EnemyKind.Shield)
            {
                W = ShieldW;
                H = ShieldH;
                MaxHp = ShieldHp;
                X = def.Tx * tileSize + (tileSize - W) * 0.5f;
                Y = (def.Ty + 1) * tileSize - H;
                State = EnemyState.Patrol;
                ShieldActive = true;
            }
            else
            {
                W = StalkerW;
                H = StalkerH;
                MaxHp = StalkerHp;
                X = def.Tx * tileSize + (tileSize - W) * 0.5f;
                Y = (def.Ty + 1) * tileSize - H;
                State = EnemyState.Idle;
                ShieldActive = false;
                _cooldownTicks = 24;
            }

            if (Hammer) MaxHp = Id=="knight" ? 24 : 9;
            if (Drone) MaxHp = 4;
            if (Dummy) MaxHp = 6;
            if (Id == "relay") MaxHp = 5;
            if (Id == "forge-guard") MaxHp = 5;
            Hp = MaxHp;
            PrevX = X;
            PrevY = Y;
            HomeX = X + W * 0.5f;
            HomeY = Y + H * 0.5f;
            _aimDirX = Facing;
        }

        public RectF GetRect()
        {
            return new RectF(X, Y, W, H);
        }

        public Vec2 GetCenter()
        {
            return new Vec2(X + W * 0.5f, Y + H * 0.5f);
        }

        public bool IsHazardousContact()
        {
            if (!Alive || Stunned)
            {
                return false;
            }
            if (Kind == EnemyKind.Stalker)
            {
                return State == EnemyState.Lunge;
            }
            return Kind == EnemyKind.Shield;
        }

        public void Update(EnemyUpdateContext ctx)
        {
            PrevX = X;
            PrevY = Y;

            if (HitFlashTicks > 0)
            {
                HitFlashTicks--;
            }
            if (InvulnTicks > 0)
            {
                InvulnTicks--;
            }

            if (!Alive)
            {
                State = EnemyState.Dead;
                Vx = 0f;
                Vy = 0f;
                Telegraph = 0f;
                return;
            }

            if (Stunned && Kind != EnemyKind.Shield)
            {
                if (IsHunter) { Move=HunterMove.None; _followUp=false; Telegraph=0; }
                if (--_stunTicks <= 0) { Stunned = false; State = EnemyState.Idle; _cooldownTicks = 45; Poise = 3; }
                if (Hammer || Kind == EnemyKind.Stalker) { Vx *= 0.85f; ApplyGroundPhysics(ctx); }
                return;
            }
            if (Dummy) return;
            if (Id=="knight") { UpdateZhou(ctx); return; }
            if (Hammer) { UpdateHammer(ctx); return; }
            if (Drone) { UpdateJammer(ctx); return; }
            if (Id=="relay") { UpdateRelay(ctx); return; }
            if (Kind == EnemyKind.Turret)
            {
                UpdateTurret(ctx);
            }
            else if (Kind == EnemyKind.Shield)
            {
                UpdateShield(ctx);
            }
            else
            {
                UpdateStalker(ctx);
            }
        }

        private bool ChargeReady(EnemyUpdateContext ctx,float range,int frames,int cooldown)
        {
            float x = X + W/2, y = Y + H/2;
            float dx = ctx.PlayerRect.X + ctx.PlayerRect.W/2 - x;
            float dy = ctx.PlayerRect.Y + ctx.PlayerRect.H/2 - y;
            // Commit the knight to its facing so a dash can expose its back.
            if ((Id!="knight" && !Sweeping) || (State != EnemyState.Charge && State != EnemyState.Recover))
                Facing = dx > 0 ? 1 : -1;
            if (State != EnemyState.Charge)
            {
                if (_cooldownTicks > 0) { _cooldownTicks--; if (_cooldownTicks < 95) State = EnemyState.Idle; return false; }
                if (!ctx.PlayerAlive || Math.Abs(dx) > range) return false;
                State = EnemyState.Charge;
                _stateTicks = 0;
                ctx.Events.Add(new GameEvent { Type = Hammer ? GameEventType.HammerWarn : GameEventType.JamLock, X=x, Y=y });
            }
            Telegraph = ++_stateTicks / (float)frames;
            if (Telegraph < 1) return false;
            State = EnemyState.Recover;
            Telegraph = 0;
            _cooldownTicks = cooldown;
            return true;
        }

        private void HammerImpact(EnemyUpdateContext ctx)
        {
            float x=X+W/2,y=Y+H/2;
            if (Sweeping)
            {
                _knightBeat++;
                ctx.Events.Add(new GameEvent { Type=GameEventType.HammerSlam, Id="sweep", X=x+Facing*64, Y=y });
                return;
            }
            ctx.Events.Add(new GameEvent { Type = Hammer ? GameEventType.HammerSlam : GameEventType.JamFire, X=x, Y=y });
        }

        public void BreakPoise()
        {
            Stunned = true;
            State = EnemyState.Stunned;
            Telegraph = 0;
            _stunTicks = Math.Max(_stunTicks, 96);
            Poise = 3;
        }

        public void ApplyImpact(StrikeKind strike, float fromX)
        {
            if (!Alive || Hammer || Kind == EnemyKind.Turret || ShieldActive) return;
            if (strike != StrikeKind.Finisher && strike != StrikeKind.Dash) return;
            Stunned = true;
            State = EnemyState.Stunned;
            _stunTicks = Math.Max(_stunTicks, strike == StrikeKind.Finisher ? 30 : 15);
            Vx = (fromX <= X + W * 0.5f ? 1 : -1) * (strike == StrikeKind.Finisher ? 260f : 165f);
        }

        public EnemyDamageResult Damage(
            int amount,
            List<GameEvent> events,
            float fromX,
            bool isParriedBullet, bool fromEcho = false)
        {
            if (!Alive || amount <= 0)
            {
                return new EnemyDamageResult(0, false, false, false, 0);
            }
            if (!isParriedBullet && InvulnTicks > 0)
            {
                return new EnemyDamageResult(0, false, false, false, 0);
            }

            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            int effectiveDamage = amount;
            bool shieldBroken = false;

            if (Kind == EnemyKind.Shield && ShieldActive)
            {
                bool attackerInFront =
                    (Facing == 1 && fromX >= cx) || (Facing == -1 && fromX <= cx);

                if (!isParriedBullet && attackerInFront)
                {
                    HitFlashTicks = Math.Max(HitFlashTicks, 5);
                    events.Add(new GameEvent
                    {
                        Type = GameEventType.ShieldBlock,
                        X = cx + Facing * (W * 0.5f),
                        Y = cy,
                        Id = Id,
                    });
                    return new EnemyDamageResult(0, true, false, false, Facing);
                }

                // Backstab (player or Echo from behind) OR parried bullet shatters shield!
                ShieldActive = false;
                Stunned = true;
                _stunTicks = ShieldStunTicks;
                State = EnemyState.Stunned;
                Vx = 0f;
                shieldBroken = true;
                effectiveDamage = amount * 2;
                events.Add(new GameEvent
                {
                    Type = GameEventType.ShieldBreak,
                    X = cx,
                    Y = cy,
                    Id = Id,
                });
            }
            else if (Kind == EnemyKind.Shield && Stunned)
            {
                effectiveDamage = amount * 2;
            }

            Hp = Math.Max(0, Hp - effectiveDamage);
            HitFlashTicks = HitFlashMaxTicks;
            InvulnTicks = isParriedBullet ? 4 : InvulnOnHitTicks;

            // Slight knockback for grounded enemies
            if (Kind != EnemyKind.Turret)
            {
                int pushDir = fromX <= cx ? 1 : -1;
                Vx = pushDir * 110f;
            }

            events.Add(new GameEvent
            {
                Type = GameEventType.EnemyHit,
                FromEcho = fromEcho,
                X = cx,
                Y = cy,
                Id = Id,
                Intensity = (shieldBroken || isParriedBullet) ? 1.4f : 1.0f,
            });

            if (Hp <= 0)
            {
                Alive = false;
                State = EnemyState.Dead;
                ShieldActive = false;
                Telegraph = 0f;
                Vx = 0f;
                Vy = 0f;
                events.Add(new GameEvent
                {
                    Type = GameEventType.EnemyDie,
                    X = cx,
                    Y = cy,
                    Id = Id,
                    Kind = Kind,
                });
                return new EnemyDamageResult(effectiveDamage, false, shieldBroken, true, 0);
            }

            return new EnemyDamageResult(effectiveDamage, false, shieldBroken, false, 0);
        }

        public void HashInto(Fnv1aHasher h)
        {
            if (IsHunter) h.Int((int)Move).Int(_beat).Bool(_grounded).Bool(_followUp);
            h.String(Id).Int(Poise).Int(LastStrikeTick).Bool(LastEcho)
                .String(KindToString(Kind))
                .Float(X)
                .Float(Y)
                .Float(Vx)
                .Float(Vy)
                .Int(Facing)
                .Int(Hp)
                .String(StateToString(State))
                .Float(Telegraph)
                .Bool(ShieldActive)
                .Bool(Stunned)
                .Bool(Alive)
                .Int(HitFlashTicks)
                .Int(InvulnTicks)
                .Int(_stateTicks)
                .Int(_cooldownTicks).Int(_knightBeat)
                .Int(_stunTicks)
                .Float(_aimDirX)
                .Float(_aimDirY);
        }

        public EnemyView ToView()
        {
            return new EnemyView
            {
                Id = Id, HunterAction = Move,
                Poise = Poise, Sweeping = Sweeping,
                Kind = Kind,
                X = X,
                Y = Y,
                PrevX = PrevX,
                PrevY = PrevY,
                Vx = Vx,
                Vy = Vy,
                W = W,
                H = H,
                Facing = Facing,
                Hp = Hp,
                MaxHp = MaxHp,
                State = StateToString(State),
                Telegraph = Telegraph,
                ShieldActive = ShieldActive,
                Stunned = Stunned,
                Alive = Alive,
                HitFlash = (float)HitFlashTicks / HitFlashMaxTicks,
            };
        }

        private bool HasFloorAhead(LevelData level, int dir)
        {
            const float tileSize = GameConstants.TileSize;
            float probeX = dir == 1 ? X + W + 4f : X - 4f;
            float probeY = Y + H + 4f;
            int tx = (int)Math.Floor((double)probeX / tileSize);
            int ty = (int)Math.Floor((double)probeY / tileSize);
            TileType tileBelow = Physics2D.GetTile(level, tx, ty);
            if (!IsSupportTile(tileBelow))
            {
                return false;
            }
            int bodyTx = tx;
            int bodyTy = (int)Math.Floor((double)(Y + H - 4f) / tileSize);
            return Physics2D.GetTile(level, bodyTx, bodyTy) != TileType.Spike;
        }

        private bool ApplyGroundPhysics(EnemyUpdateContext ctx)
        {
            Vy = Math.Min(MaxFallSpeed, Vy + Gravity * GameConstants.FixedDtF);
            MoveResult res = Physics2D.MoveAndCollide(
                ctx.Level,
                ctx.ExtraSolids,
                new RectF(X, Y, W, H),
                Vx,
                Vy,
                GameConstants.FixedDtF,
                false);
            X = res.X;
            Y = res.Y;
            Vx = res.Vx;
            Vy = res.Vy;
            _grounded = res.Grounded;
            return res.HitX;
        }

        private static float ResolvePatrolRangePx(int? raw)
        {
            if (!raw.HasValue || raw.Value <= 0)
            {
                return ShieldDefaultPatrolPx;
            }
            return raw.Value <= 16 ? raw.Value * GameConstants.TileSize : raw.Value;
        }

        private static bool IsSupportTile(TileType tile)
        {
            return tile == TileType.Solid || tile == TileType.OneWay;
        }

        private static string KindToString(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Turret: return "turret";
                case EnemyKind.Shield: return "shield";
                case EnemyKind.Stalker: return "stalker";
                default: return "turret";
            }
        }

        private static string StateToString(EnemyState state)
        {
            switch (state)
            {
                case EnemyState.Idle: return "idle";
                case EnemyState.Charge: return "charge";
                case EnemyState.Recover: return "recover";
                case EnemyState.Patrol: return "patrol";
                case EnemyState.Alert: return "alert";
                case EnemyState.Stunned: return "stunned";
                case EnemyState.Telegraph: return "telegraph";
                case EnemyState.Lunge: return "lunge";
                case EnemyState.Dead: return "dead";
                default: return "idle";
            }
        }
    }
}
