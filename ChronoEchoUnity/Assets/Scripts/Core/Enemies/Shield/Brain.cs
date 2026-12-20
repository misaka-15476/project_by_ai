using System;
namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        private void UpdateShield(EnemyUpdateContext ctx)
        {
            float cx = X + W * 0.5f;
            float cy = Y + H * 0.5f;
            float px = ctx.PlayerRect.X + ctx.PlayerRect.W * 0.5f;
            float py = ctx.PlayerRect.Y + ctx.PlayerRect.H * 0.5f;

            if (Stunned)
            {
                State = EnemyState.Stunned;
                Telegraph = 0f;
                Vx *= 0.85f;
                if (Math.Abs(Vx) < 2f)
                {
                    Vx = 0f;
                }
                _stunTicks--;
                if (_stunTicks <= 0)
                {
                    Stunned = false;
                    ShieldActive = Kind == EnemyKind.Shield;
                    State = EnemyState.Patrol;
                }
                ApplyGroundPhysics(ctx);
                return;
            }

            float dx = px - cx;
            float dy = py - cy;
            bool seesPlayer =
                ctx.PlayerAlive &&
                Math.Abs(dx) <= ShieldAlertRangeX &&
                Math.Abs(dy) <= ShieldAlertRangeY;

            if (seesPlayer)
            {
                State = EnemyState.Alert;
                if (Math.Abs(dx) > 10f)
                {
                    Facing = dx >= 0f ? 1 : -1;
                }
                float nextCenterX = cx + Facing * ShieldAlertSpeed * GameConstants.FixedDtF;
                bool withinPatrol = Math.Abs(nextCenterX - HomeX) <= PatrolRangePx + 16f;
                bool hasFloorAhead = HasFloorAhead(ctx.Level, Facing);
                if (withinPatrol && hasFloorAhead && Math.Abs(dx) > 26f)
                {
                    Vx = Facing * ShieldAlertSpeed;
                }
                else
                {
                    Vx = 0f;
                }
            }
            else
            {
                State = EnemyState.Patrol;
                bool atPatrolLimit =
                    (Facing == 1 && cx >= HomeX + PatrolRangePx) ||
                    (Facing == -1 && cx <= HomeX - PatrolRangePx);
                bool hasFloorAhead = HasFloorAhead(ctx.Level, Facing);

                if (atPatrolLimit || !hasFloorAhead)
                {
                    Facing = Facing == 1 ? -1 : 1;
                }
                Vx = Facing * ShieldPatrolSpeed;
            }

            bool hitX = ApplyGroundPhysics(ctx);
            if (hitX && State == EnemyState.Patrol)
            {
                Facing = Facing == 1 ? -1 : 1;
            }
        }
    }
}
