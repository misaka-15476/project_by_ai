using System;
namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        private void SharedFiringCycle(EnemyUpdateContext ctx)
        {
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;

            float dx = px - cx;
            float dy = py - cy;
            float dist = (float)Math.Sqrt((double)dx * dx + (double)dy * dy);

            if (State == EnemyState.Idle)
            {
                Telegraph = 0f;
                if (_cooldownTicks > 0)
                {
                    _cooldownTicks--;
                    return;
                }

                if (ctx.PlayerAlive && dist > 1f && dist <= TurretRange)
                {
                    RaycastHit hit = Physics2D.RaycastWorld(ctx.Level, ctx.ExtraSolids, cx, cy, px, py);
                    ctx.Rays.Add(new RayDebug
                    {
                        X1 = cx,
                        Y1 = cy,
                        X2 = hit.Hit ? hit.X : px,
                        Y2 = hit.Hit ? hit.Y : py,
                        Hit = hit.Hit,
                        Label = Id + ":los",
                    });

                    if (!hit.Hit)
                    {
                        Facing = dx >= 0f ? 1 : -1;
                        _aimDirX = dx / dist;
                        _aimDirY = dy / dist;
                        State = EnemyState.Charge;
                        _stateTicks = 0;
                        Telegraph = 0f;
                    }
                }
                return;
            }

            if (State == EnemyState.Charge)
            {
                _stateTicks++;
                Telegraph = Math.Min(1f, (float)_stateTicks / TurretChargeTicks);

                // Track player during early/mid charge, lock final 12 ticks for crisp readability
                if (ctx.PlayerAlive && dist > 1f && _stateTicks <= TurretChargeTicks - 12)
                {
                    Facing = dx >= 0f ? 1 : -1;
                    _aimDirX = dx / dist;
                    _aimDirY = dy / dist;
                }

                if (_stateTicks >= TurretChargeTicks)
                {
                    float muzzleX = cx + _aimDirX * 14f;
                    float muzzleY = cy + _aimDirY * 14f;
                    ctx.SpawnBullet(
                        muzzleX,
                        muzzleY,
                        _aimDirX * TurretBoltSpeed,
                        _aimDirY * TurretBoltSpeed,
                        BulletOwner.Enemy,
                        Id=="bell" ? 9f : 5f);
                    ctx.Events.Add(new GameEvent
                    {
                        Type = GameEventType.BulletFire,
                        X = muzzleX,
                        Y = muzzleY,
                        Owner = BulletOwner.Enemy,
                    });
                    State = EnemyState.Recover;
                    _stateTicks = 0;
                    Telegraph = 0f;
                }
                return;
            }

            // Recover
            Telegraph = 0f;
            _stateTicks++;
            if (_stateTicks >= TurretRecoverTicks)
            {
                State = EnemyState.Idle;
                _stateTicks = 0;
                _cooldownTicks = 12;
            }
        }
    }
}
