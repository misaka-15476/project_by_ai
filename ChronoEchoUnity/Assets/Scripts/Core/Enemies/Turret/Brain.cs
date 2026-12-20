using System;
namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        private void UpdateTurret(EnemyUpdateContext ctx)
        {
            // Shared firing cycle. GameWorld derives support from the charge window.
            SharedFiringCycle(ctx);
        }
    }
}
