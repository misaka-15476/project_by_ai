using System;
namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        private void UpdateZhou(EnemyUpdateContext ctx)
        {
            if(!ChargeReady(ctx,146,Sweeping?54:78,Hp<=12?81:110)) return;
            bool sweep=Sweeping;
            HammerImpact(ctx);
            if(sweep) return;
            _knightBeat++;
            foreach(int side in new[]{-1,1})
            {
                ctx.SpawnBullet(X+W/2,Y+H/2+6,side*260,0,BulletOwner.Enemy,8f);
                if(Hp<=12) ctx.SpawnBullet(X+W/2,Y+H/2-9,side*175,0,BulletOwner.Enemy,9f);
            }
        }
    }
}
