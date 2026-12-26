using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    [Serializable]
    public sealed class RoomRecord
    {
        public string Id = "";
        public bool Cleared, Opened, Collected;
        public string[] Defeated = Array.Empty<string>();
        public string[] Checkpoints = Array.Empty<string>();
        public string LastCheckpoint = "";
    }

    [Serializable]
    public sealed class RingAtlas
    {
        public static readonly string[] Order = { "stage-1","aqueduct","canal","roofs",
            "stage-2","sync","stacks","pendulums","stage-3","forge","casting","knight",
            "stage-5","rift","shards","mirror","stairs","vestry","stage-4" };
        public static readonly string[] West = {"stage-1","stage-2","stage-3","stage-5","mirror"};
        public static readonly string[] East = {"roofs","pendulums","knight","mirror","vestry"};
        public static readonly string[] Names = {"泄水暗渠","书库夹层","运煤斜巷","逆轨支线","钟楼检修道"};
        public List<RoomRecord> Rooms = new List<RoomRecord>();
        public int Unlocked, CityFlags, CityEntry;
        public bool FromEast, Upper;
        public int TravelHp;

        public RoomRecord Get(string id)
        {
            if (Rooms == null) Rooms = new List<RoomRecord>();
            var row = Rooms.Find(r=>r!=null && r.Id==id);
            if (row!=null) return row;
            row = new RoomRecord { Id=id };
            Rooms.Add(row);
            return row;
        }

        public bool Open(int i) => i>=0 && i<West.Length && (Unlocked & (1<<i))!=0;

        public string Destination(string id, bool left, bool upper)
        {
            int i=Array.IndexOf(Order,id);
            if (i<0) return null;
            if (!upper) return left && i>0 ? Order[i-1] : null;
            int link=Array.IndexOf(left?East:West,id);
            if (link<0 || (!left && !Open(link))) return null;
            return left ? West[link] : East[link];
        }

        public void Move(ChapterRun run, string destination, bool left, bool upper, int hp)
        {
            var to = MapLibrary.StartAt(destination);
            CityEntry=0; run.Detour=to.Detour;
            run.Index=to.Index; run.Extension=to.Extension; run.Annex=to.Annex; run.Trial=false;
            FromEast=left; Upper=upper; TravelHp=hp;
            if (upper && left) Unlocked |= 1<<Array.IndexOf(West,destination);
        }

        // A grate above the normal exit can only be opened from its far side.
        public void AddLedges(LevelData level)
        {
            void Grate(bool left)
            {
                int y=(left ? level.Spawn.Ty : level.Goal.Ty)-1;
                for(int i=0;i<4;i++)
                {
                    int x=left ? i : level.Width-1-i;
                    level.Grid[y*level.Width+x]=(int)TileType.OneWay;
                    for(int j=1;j<=2;j++) level.Grid[(y-j)*level.Width+x]=(int)TileType.Empty;
                }
            }
            if (Array.IndexOf(East,level.Id)>=0) Grate(true);
            if (Open(Array.IndexOf(West,level.Id))) Grate(false);
        }
    }

    public sealed partial class GameWorld
    {
        public bool RoadCleared { get; private set; }

        public void RecordRoom(RoomRecord r)
        {
            if (r.Id!=Level.Id) throw new ArgumentException("Wrong room");
            r.Cleared |= Cleared;
            r.Opened |= _cacheOpen;
            r.Collected |= _memoryTaken;
            var defeated = new List<string>();
            foreach (var unit in Enemies) if (!unit.Alive) defeated.Add(unit.Id);
            r.Defeated=defeated.ToArray();
            var checkpoints = new List<string>();
            foreach (var cp in _checkpoints)
            {
                if (!cp.Activated) continue;
                checkpoints.Add(cp.Id);
                var at=SpawnPosForTile(cp.Tx,cp.Ty);
                if (Math.Abs(at.X-_respawnX)<.1f && Math.Abs(at.Y-_respawnY)<.1f) r.LastCheckpoint=cp.Id;
            }
            r.Checkpoints=checkpoints.ToArray();
        }

        public void RestoreRoom(RoomRecord r, bool east, bool upper, int hp, bool resume)
        {
            if (r.Id!=Level.Id) throw new ArgumentException("Wrong room");
            RoadCleared=r.Cleared;
            _cacheOpen=r.Opened || r.Collected;
            _memoryTaken=r.Collected;
            foreach (var unit in Enemies)
                if (r.Defeated!=null && Array.IndexOf(r.Defeated,unit.Id)>=0)
                {
                    unit.Alive=false; unit.Hp=0; unit.State=EnemyState.Dead;
                }
            if (RoadCleared)
                foreach (var gate in _gates) { gate.Open=true; gate.OpenAmount=1; }
            foreach (var cp in _checkpoints)
            {
                cp.Activated=r.Checkpoints!=null && Array.IndexOf(r.Checkpoints,cp.Id)>=0;
                if (!cp.Activated || cp.Id!=r.LastCheckpoint) continue;
                var pos=SpawnPosForTile(cp.Tx,cp.Ty);
                if (!IsSpawnPosSafe(pos.X,pos.Y,GetClosedGateSolids())) continue;
                _respawnX=pos.X; _respawnY=pos.Y;
                if (resume) { Player.Reset(pos.X,pos.Y); return; }
            }
            if (east || upper)
            {
                var pos=SpawnPosForTile(east ? Level.Width-3 : 2,
                    (east ? Level.Goal.Ty : Level.Spawn.Ty)-(upper ? 2 : 0));
                Player.Reset(pos.X,pos.Y);
                Player.Facing=east ? -1 : 1;
            }
            if (hp>0) Player.Hp=Math.Min(Player.MaxHp,hp);
        }
    }
}
