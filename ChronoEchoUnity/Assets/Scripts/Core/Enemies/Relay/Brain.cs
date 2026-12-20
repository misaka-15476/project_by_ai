using System;
namespace ChronoEcho.Core
{
    public sealed partial class EnemyEntity
    {
        private void UpdateRelay(EnemyUpdateContext ctx)
        {
            // Shared firing cycle. GameWorld derives support from the charge window.
            SharedFiringCycle(ctx);
        }
    }
}
