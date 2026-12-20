using System;
namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        private void UpdateHammer(EnemyUpdateContext ctx)
        {
            if(!ChargeReady(ctx,Sweeping?120:90,Sweeping?54:78,125-_tier*9)) return;
            bool sweep=Sweeping;
            HammerImpact(ctx);
            if(!sweep && _tier==4) _knightBeat++;
        }
    }
}
