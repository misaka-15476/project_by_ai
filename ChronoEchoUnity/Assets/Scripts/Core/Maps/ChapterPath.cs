namespace ChronoEcho.Core
{
    public static class ChapterPath
    {
        // Work on a private copy: editor, isolated arenas and authored routes keep their markers.
        public static LevelData Connect(LevelData source)
        {
            var level = source.Clone();
            int w = level.Width, y = level.Goal.Ty;
            for (int x = level.Goal.Tx; x < w; x++)
            {
                for (int row = y - 2; row <= y; row++) level.Grid[row*w+x] = (int)TileType.Empty;
                if (level.Grid[(y+1)*w+x] != (int)TileType.OneWay)
                    level.Grid[(y+1)*w+x] = (int)TileType.Solid;
            }
            level.Goal = new GridPos(w-1, y);
            level.Grid[y*w+w-1] = (int)TileType.Goal;
            // Only open the west wall when the room actually has a west road connection.
            if (level.Id != "prologue-home" && level.Id != "stage-1")
            {
                for (int x = 0; x < level.Spawn.Tx; x++)
                {
                    for (int row = level.Spawn.Ty-2; row <= level.Spawn.Ty; row++)
                        level.Grid[row*w+x] = (int)TileType.Empty;
                    level.Grid[(level.Spawn.Ty+1)*w+x] = (int)TileType.Solid;
                }
            }
            return level;
        }
    }
}
