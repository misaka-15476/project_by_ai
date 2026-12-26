using System;
namespace ChronoEcho.Core
{
    public static class MapLibrary
    {
        internal static LevelData Layout(string id,string name,GridPos spawn,params string[] rows)
        {
            int w=rows[0].Length,h=rows.Length,goals=0;
            var m=new LevelData{Id=id,Name=name,Width=w,Height=h,Spawn=spawn,Chapter=true,Grid=new int[w*h]};
            for(int y=0;y<h;y++)
            {
                if(rows[y].Length!=w) throw new ArgumentException($"{id} row {y} width");
                for(int x=0;x<w;x++)
                {
                    int cell=".#^=G".IndexOf(rows[y][x]);
                    if(cell<0) throw new ArgumentException($"{id} unknown tile {x},{y}");
                    m.Grid[y*w+x]=cell;
                    if(cell==4){goals++;m.Goal=new GridPos(x,y);}
                }
            }
            if(goals!=1) throw new ArgumentException(id+" requires one goal");
            return m;
        }
        public static LevelData Build(string id)
        {
            if (OldCity.Side(id)) return OldCity.Build(id);
            switch (id)
            {
                case "prologue-home": return Room_prologue_home.Build();
                case "stage-1": return Room_stage_1.Build();
                case "aqueduct": return Room_aqueduct.Build();
                case "canal": return Room_canal.Build();
                case "roofs": return Room_roofs.Build();
                case "sluice-run": return Room_sluice_run.Build();
                case "stage-2": return Room_stage_2.Build();
                case "sync": return Room_sync.Build();
                case "stacks": return Room_stacks.Build();
                case "pendulums": return Room_pendulums.Build();
                case "counterpoint": return Room_counterpoint.Build();
                case "stage-3": return Room_stage_3.Build();
                case "forge": return Room_forge.Build();
                case "casting": return Room_casting.Build();
                case "knight": return Room_knight.Build();
                case "red-shift": return Room_red_shift.Build();
                case "stage-5": return Room_stage_5.Build();
                case "rift": return Room_rift.Build();
                case "shards": return Room_shards.Build();
                case "mirror": return Room_mirror.Build();
                case "skyline": return Room_skyline.Build();
                case "stairs": return Room_stairs.Build();
                case "vestry": return Room_vestry.Build();
                case "resonance": return Room_resonance.Build();
                case "stage-4": return Room_stage_4.Build();
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }
        public static ChapterRun StartAt(string id) => OldCity.Side(id) ? new ChapterRun { Detour=id } : StartMain(id);
        private static ChapterRun StartMain(string id)
        {
            switch (id)
            {
                case "prologue-home": return new ChapterRun { Index = 0, Annex = false, Extension = 0, Trial = false };
                case "stage-1": return new ChapterRun { Index = 0, Annex = false, Extension = 0, Trial = false };
                case "aqueduct": return new ChapterRun { Index = 0, Annex = true, Extension = 0, Trial = false };
                case "canal": return new ChapterRun { Index = 0, Annex = false, Extension = 1, Trial = false };
                case "roofs": return new ChapterRun { Index = 0, Annex = false, Extension = 2, Trial = false };
                case "sluice-run": return new ChapterRun { Index = 0, Annex = false, Extension = 2, Trial = true };
                case "stage-2": return new ChapterRun { Index = 1, Annex = false, Extension = 0, Trial = false };
                case "sync": return new ChapterRun { Index = 1, Annex = true, Extension = 0, Trial = false };
                case "stacks": return new ChapterRun { Index = 1, Annex = false, Extension = 1, Trial = false };
                case "pendulums": return new ChapterRun { Index = 1, Annex = false, Extension = 2, Trial = false };
                case "counterpoint": return new ChapterRun { Index = 1, Annex = false, Extension = 2, Trial = true };
                case "stage-3": return new ChapterRun { Index = 2, Annex = false, Extension = 0, Trial = false };
                case "forge": return new ChapterRun { Index = 2, Annex = true, Extension = 0, Trial = false };
                case "casting": return new ChapterRun { Index = 2, Annex = false, Extension = 1, Trial = false };
                case "knight": return new ChapterRun { Index = 2, Annex = false, Extension = 2, Trial = false };
                case "red-shift": return new ChapterRun { Index = 2, Annex = false, Extension = 2, Trial = true };
                case "stage-5": return new ChapterRun { Index = 3, Annex = false, Extension = 0, Trial = false };
                case "rift": return new ChapterRun { Index = 3, Annex = true, Extension = 0, Trial = false };
                case "shards": return new ChapterRun { Index = 3, Annex = false, Extension = 1, Trial = false };
                case "mirror": return new ChapterRun { Index = 3, Annex = false, Extension = 2, Trial = false };
                case "skyline": return new ChapterRun { Index = 3, Annex = false, Extension = 2, Trial = true };
                case "stairs": return new ChapterRun { Index = 4, Annex = false, Extension = 1, Trial = false };
                case "vestry": return new ChapterRun { Index = 4, Annex = false, Extension = 2, Trial = false };
                case "resonance": return new ChapterRun { Index = 4, Annex = false, Extension = 2, Trial = true };
                case "stage-4": return new ChapterRun { Index = 4, Annex = false, Extension = 0, Trial = false };
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }
        public static GridPos Copper(int route)
        {
            switch (route)
            {
                case 0: return Room_canal.Copper;
                case 1: return Room_roofs.Copper;
                case 2: return Room_stacks.Copper;
                case 3: return Room_pendulums.Copper;
                case 4: return Room_casting.Copper;
                case 5: return Room_knight.Copper;
                case 6: return Room_shards.Copper;
                case 7: return Room_mirror.Copper;
                case 8: return Room_stairs.Copper;
                case 9: return Room_vestry.Copper;
                default: throw new ArgumentOutOfRangeException(nameof(route));
            }
        }
    }
}
