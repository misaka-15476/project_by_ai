using System;
namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        private void UpdateJammer(EnemyUpdateContext ctx)
        {
            if(!ChargeReady(ctx,260,60,125-_tier*9)) return;
            float x=X+W/2,y=Y+H/2;
            float dx=ctx.PlayerRect.X+ctx.PlayerRect.W/2-x;
            float dy=ctx.PlayerRect.Y+ctx.PlayerRect.H/2-y;
            ctx.Events.Add(new GameEvent { Type=GameEventType.JamFire,X=x,Y=y });
            float length=Math.Max(1f,(float)Math.Sqrt(dx*dx+dy*dy));
            ctx.SpawnBullet(x,y,dx*190/length,dy*190/length,BulletOwner.Enemy,5f);
        }
    }
}
