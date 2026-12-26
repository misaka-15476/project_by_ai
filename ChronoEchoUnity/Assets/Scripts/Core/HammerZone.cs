namespace ChronoEcho.Core
{
    public static class HammerZone
    {
        // Hurt sample is the top centre of the player, matching the original dodge heights.
        public static RectF Bounds(float x,float y,bool sweep)
        {
            float dx=sweep ? 64 : 85, dy=sweep ? 30 : 43;
            return new RectF(x-dx,y-dy,dx*2,dy*2);
        }

        public static bool Hits(RectF player,float x,float y,bool sweep)
        {
            var r=Bounds(x,y,sweep);
            float px=player.X+player.W/2;
            return px>r.X && px<r.X+r.W && player.Y>r.Y && player.Y<r.Y+r.H;
        }
    }
}
