using System;

namespace ChronoEcho.Core
{
    // Coordinates denote the standing tile. Each side has its own landing, not a room-wide spawn.
    public static class OldCity
    {
        public const string Tower="broken-belfry", Pool="old-reservoir", Shaft="drain-shaft";
        public const string FurnaceWell="furnace-well", SpireShaft="spire-shaft";
        public const string PendulumChasm="pendulum-chasm", SlagGauntlet="slag-gauntlet", WhiteSpire="chrono-white-spire";
        public const string ChronoVault="chrono-vault-1", PrismChamber="prism-chamber", ChimeSanctum="chime-sanctum";
        public static bool Side(string id) =>
            id==Tower || id==Pool || id==Shaft ||
            id==FurnaceWell || id==SpireShaft ||
            id==PendulumChasm || id==SlagGauntlet || id==WhiteSpire ||
            id==ChronoVault || id==PrismChamber || id==ChimeSanctum;
        public static bool IsParkour(string id) => id==PendulumChasm || id==SlagGauntlet || id==WhiteSpire;
        public static bool IsPuzzle(string id) => id==ChronoVault || id==PrismChamber || id==ChimeSanctum;
        public readonly struct Bank
        {
            public readonly string Room, Label;
            public readonly int X,Y;
            public Bank(string room,int x,int y,string label) { Room=room; X=x; Y=y; Label=label; }
        }
        public sealed class Link
        {
            public readonly Bank A,B;
            public readonly int Bit;
            public Link(Bank a,Bank b,int bit=0) { A=a; B=b; Bit=bit; }
            public bool Has(string room) => room==A.Room || room==B.Room;
            public Bank Here(string room) => room==A.Room ? A : B;
            public Bank Other(string room) => room==A.Room ? B : A;
            public bool Allows(string room,int flags) => Has(room) && (Bit==0 || room==A.Room || (flags&Bit)!=0);
        }
        public sealed class BellStation
        {
            public readonly string Id, Room, Name, Region;
            public readonly int X, Y, Bit;
            public BellStation(string id, string room, int x, int y, string name, string region, int bit)
            { Id = id; Room = room; X = x; Y = y; Name = name; Region = region; Bit = bit; }
            public Bank ToBank() => new Bank(Room, X, Y, Name);
            public bool Unlocked(int flags) => (flags & Bit) != 0;
        }

        public static readonly BellStation[] Stations =
        {
            new BellStation("st-west", Tower, 13, 29, "西环 · 报时塔钟亭", "旧城钟塔区", 4096),
            new BellStation("st-mid", FurnaceWell, 9, 17, "中环 · 熔炉深井钟亭", "书库与熔炉区", 8192),
            new BellStation("st-east", SpireShaft, 25, 17, "东环 · 钟楼尖塔钟亭", "裂隙与圣堂区", 16384),
        };

        public static BellStation StationIn(string room)
        {
            for (int i = 0; i < Stations.Length; i++)
                if (Stations[i].Room == room) return Stations[i];
            return null;
        }

        // Exploration Seal Bitmasks (3 Parkour Gauntlets + 3 Puzzle Sanctuaries)
        public const int ParkourSealsMask = 64 | 128 | 256;
        public const int PuzzleSealsMask = 512 | 1024 | 2048;
        public const int AllExploreSealsMask = ParkourSealsMask | PuzzleSealsMask;
        public const int WhiteSpireSealBit = 256;
        public const int TotalWorldRooms = 30;

        public static int CountBits(int mask)
        {
            int c = 0;
            while (mask != 0) { c += mask & 1; mask >>= 1; }
            return c;
        }

        public static int CountParkourSeals(int flags) => CountBits(flags & ParkourSealsMask);
        public static int CountPuzzleSeals(int flags) => CountBits(flags & PuzzleSealsMask);
        public static bool HasWhiteSkin(int flags) => (flags & WhiteSpireSealBit) != 0;
        public static bool HasPrismSkin(int flags) => (flags & PuzzleSealsMask) == PuzzleSealsMask;

        public static string FormatExploreSeals(int flags)
        {
            char p1 = (flags & 64) != 0 ? '★' : '☆';
            char p2 = (flags & 128) != 0 ? '★' : '☆';
            char p3 = (flags & 256) != 0 ? '★' : '☆';
            char z1 = (flags & 512) != 0 ? '◆' : '◇';
            char z2 = (flags & 1024) != 0 ? '◆' : '◇';
            char z3 = (flags & 2048) != 0 ? '◆' : '◇';
            return $"{p1}{p2}{p3} {z1}{z2}{z3}";
        }

        public static readonly Link[] Links={
            new Link(new Bank("stage-1",10,5,"↑ 报时塔"),new Bank(Tower,4,29,"↓ 旧街")),
            new Link(new Bank(Tower,30,7,"→ 断廊"),new Bank("roofs",13,9,"← 钟塔")),
            new Link(new Bank("roofs",31,17,"↓ 泵轮井"),new Bank("canal",13,8,"↑ 瓦谷")),
            new Link(new Bank("aqueduct",21,11,"↓ 落水洞"),new Bank(Pool,4,7,"↑ 桥腹")),
            new Link(new Bank(Pool,44,17,"→ 泄水管"),new Bank(Shaft,4,15,"← 蓄水池"),1),
            new Link(new Bank(Shaft,23,5,"↑ 泵站"),new Bank("canal",16,17,"↓ 排水井")),
            new Link(new Bank(Shaft,5,29,"开闸 · 旧街"),new Bank("stage-1",6,14,"井底铁门"),2),
            new Link(new Bank("pendulums",81,11,"放下钟索"),new Bank(Tower,10,3,"北侧钟索"),4),
            new Link(new Bank("canal",86,11,"→ 档案馆"),new Bank("stage-2",10,14,"← 泵站"),8),
            // v2.0.0 Metroidvania Vertical Hubs & 3 Parkour Gauntlets (all bidirectional)
            new Link(new Bank("forge",32,13,"↓ 熔炉深井"),new Bank(FurnaceWell,4,17,"← 锻造间")),
            new Link(new Bank(FurnaceWell,29,13,"→ 铸造廊"),new Bank("casting",24,8,"← 熔炉深井")),
            new Link(new Bank(FurnaceWell,5,31,"← 双摆暗道"),new Bank("pendulums",16,11,"↓ 熔炉深井"),32),
            new Link(new Bank(FurnaceWell,28,5,"★ 熔渣尖刺廊"),new Bank(SlagGauntlet,4,15,"← 熔炉深井")),
            new Link(new Bank(SlagGauntlet,61,15,"→ 大钟厅高台"),new Bank("knight",8,9,"← 熔渣尖刺廊"),128),
            new Link(new Bank(Tower,13,3,"★ 钟摆深渊"),new Bank(PendulumChasm,4,15,"← 废弃报时塔")),
            new Link(new Bank(PendulumChasm,59,15,"→ 双摆高台"),new Bank("pendulums",24,4,"← 钟摆深渊"),64),
            new Link(new Bank("mirror",80,9,"↑ 钟楼尖塔"),new Bank(SpireShaft,4,33,"← 镜背密道")),
            new Link(new Bank(SpireShaft,29,17,"→ 圣堂前厅"),new Bank("vestry",16,8,"← 钟楼尖塔")),
            new Link(new Bank(SpireShaft,17,5,"★ 时序白宫"),new Bank(WhiteSpire,4,19,"↓ 钟楼尖塔")),
            new Link(new Bank(WhiteSpire,66,5,"↓ 返钟楼尖塔"),new Bank(SpireShaft,20,5,"★ 白宫顶捷径"),256),
            // v2.1.0 Deep Chrono-Puzzle Chambers (all bidirectional)
            new Link(new Bank(Tower,19,17,"◆ 双音时律室"),new Bank(ChronoVault,4,15,"← 废弃报时塔")),
            new Link(new Bank(ChronoVault,41,15,"→ 废弃蓄水池"),new Bank(Pool,4,17,"◆ 双音时律室"),512),
            new Link(new Bank(FurnaceWell,5,22,"◆ 折射棱镜厅"),new Bank(PrismChamber,4,15,"← 熔炉深井")),
            new Link(new Bank(PrismChamber,43,15,"→ 锻造间"),new Bank("forge",12,13,"◆ 折射棱镜厅"),1024),
            new Link(new Bank(SpireShaft,5,24,"◆ 三钟圣律密室"),new Bank(ChimeSanctum,4,19,"← 钟楼尖塔")),
            new Link(new Bank(ChimeSanctum,47,19,"→ 镜背密道"),new Bank("mirror",16,9,"◆ 三钟圣律密室"),2048)
        };

        public static LevelData Build(string id)
        {
            if (IsPuzzle(id)) return PuzzleRooms.Build(id);
            if (id==FurnaceWell || id==SpireShaft || id==PendulumChasm || id==SlagGauntlet || id==WhiteSpire)
                return ExpansionRooms.Build(id);
            bool tower=id==Tower, pool=id==Pool;
            if(!Side(id)) throw new ArgumentException(id);
            int w=tower?36:pool?49:30, h=pool?20:32;
            var rows=new string[h];
            for(int y=0;y<h;y++) rows[y]=y==0||y>=h-2 ? new string('#',w) : "#"+new string('.',w-2)+"#";
            void Strip(int x,int y,int n,char c='=') => rows[y]=rows[y].Remove(x,n).Insert(x,new string(c,n));
            // A dummy marker is required by Layout. Side rooms use explicit links only.
            Strip(w-2,h-3,1,'G');
            var spawn=new GridPos(4,tower?29:pool?7:15);
            if(tower)
            {
                Strip(3,28,9); Strip(10,26,9); Strip(17,24,14);
                Strip(24,22,8); Strip(17,20,9); Strip(4,18,19);
                Strip(3,16,8); Strip(9,14,9); Strip(16,12,16);
                Strip(25,10,7); Strip(17,8,16); Strip(12,6,8); Strip(6,4,8);
                Strip(12,17,2,'#'); Strip(21,11,2,'#');
                Strip(17,29,6,'^');
            }
            else if(pool)
            {
                for(int i=0;i<5;i++) Strip(2+i*3,8+i*2,7);
                Strip(19,12,5); Strip(22,10,6); Strip(26,8,5);
                Strip(26,16,4); Strip(30,14,5); Strip(35,12,5); Strip(41,10,5);
                Strip(20,17,2,'#'); Strip(35,17,3,'^');
            }
            else
            {
                Strip(2,16,12); Strip(10,14,8); Strip(16,12,11); Strip(21,10,6);
                Strip(14,8,9); Strip(19,6,8);
                Strip(11,18,10); Strip(18,20,9); Strip(12,22,10);
                Strip(5,24,10); Strip(3,26,6); Strip(10,28,4); Strip(1,24,9,'#');
                Strip(14,29,2,'#'); Strip(23,29,2,'#');
            }
            var m=MapLibrary.Layout(id,tower?"废弃报时塔":pool?"废弃蓄水池":"三号排水井",spawn,rows);
            m.Grid[(h-3)*w+w-2]=0;
            m.ParTimeSec=55;
            m.Subtitle=tower?"Bell and Counterweight":pool?"Under the Arches":"The Return Shaft";
            void Enemy(string key,EnemyKind kind,int x,int y,int dir=-1) =>
                m.Enemies.Add(new EnemyDef{Id=key,Kind=kind,Tx=x,Ty=y,Facing=dir,PatrolRange=2});
            void Hint(int x,int y,string message) => m.Hints.Add(new HintDef{Tx=x,Ty=y,Text=message});
            if(tower)
            {
                Enemy("bell-eye",EnemyKind.Turret,6,17,1);
                Enemy("bell-guard",EnemyKind.Shield,27,11);
                Hint(18,23,"左侧炮线 · 借钟座挡炮，或迎弹按 J");
                Hint(19,7,"断廊向东 · 上方还有一根松弛的钟索");
                m.Crystals.Add(new CrystalDef{Id="bell-glass",Tx=16,Ty=13});
            }
            else if(pool)
            {
                Enemy("tank-eye",EnemyKind.Turret,29,7);
                m.Plates.Add(new PlateDef{Id="spill",Tx=24,Ty=17,WidthTiles=3});
                m.Gates.Add(new GateDef{Id="spill-door",Tx=32,Ty=1,HeightTiles=17,PlateId="spill"});
                Hint(23,17,"铜板上按 E 留影守闸 · 过门后越过刺沟");
                Hint(14,15,"下层避炮，上层可拆掉炮眼");
            }
            else
            {
                Enemy("drain-shield",EnemyKind.Shield,19,29);
                Hint(9,15,"沿梯上行通泵站 · 井底铁门背后有熟悉的灯光");
                m.Plates.Add(new PlateDef{Id="brake",Tx=17,Ty=29,WidthTiles=3});
                m.Gates.Add(new GateDef{Id="brake-door",Tx=9,Ty=24,HeightTiles=6,PlateId="brake"});
                Hint(17,29,"绕背破盾 · 在制动板留影，穿过左闸开启回城路");
            }
            return m;
        }
    }

    public sealed partial class GameWorld
    {
        public bool CityExitBlocked;
        public void CityLanding(OldCity.Bank b,int hp)
        {
            if(b.Room!=Level.Id) throw new ArgumentException(b.Room);
            var pos=SpawnPosForTile(b.X,b.Y);
            _respawnX=pos.X; _respawnY=pos.Y;
            Player.Reset(pos.X,pos.Y);
            if(hp>0) Player.Hp=Math.Min(Player.MaxHp,hp);
        }
    }
}
