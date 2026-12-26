#nullable enable
using System;

namespace ChronoEcho.Core
{
    [Serializable]
    public sealed class CampaignPoint
    {
        public ChapterRun Run = new ChapterRun();
        public StoryProgress Story = new StoryProgress();
        public int Chapter=1;
        public RingAtlas Roads = new RingAtlas();
        public bool Finished;
        public bool Valid() => Chapter>0 && Run!=null && Run.Valid && Story!=null && Story.Valid() &&
            (!Finished || (Run.Index==4 && Run.Extension==0));
        public CampaignPoint NextChapter()
        {
            if (!Finished) throw new InvalidOperationException("Chapter is still in progress");
            var next=new CampaignPoint { Chapter=Chapter+1, Run=new ChapterRun { Challenge=Run.Challenge } };
            foreach (var fact in Story.Facts) next.Story.Set(fact.Id,fact.Value);
            return next;
        }
    }

    [Serializable]
    public sealed class CampaignSave
    {
        public int Version=1;
        public CampaignPoint Current=new CampaignPoint();
        public long SavedUtc;
        // Frozen entry snapshots are strings to prevent accidental shared references.
        public string[] Entries=new string[5];
        public bool Valid() => Version==1 && Current!=null && Current.Valid() && Entries!=null && Entries.Length==5;
    }

    public enum SlotStatus { Empty, Ready, Backup, Damaged, Newer }

    public sealed class CampaignStore
    {
        public const int Slots=3;
        private readonly ISaveStorage _storage;
        private readonly Func<CampaignSave,string> _encode;
        private readonly Func<string,CampaignSave> _decode;
        public CampaignStore(ISaveStorage storage,Func<CampaignSave,string> encode,Func<string,CampaignSave> decode)
        {
            _storage=storage; _encode=encode; _decode=decode;
        }
        private static string Key(int slot)
        {
            if (slot<0 || slot>=Slots) throw new ArgumentOutOfRangeException(nameof(slot));
            return "CE.campaign."+slot;
        }
        private static string Pack(string payload) => new Fnv1aHasher().String(payload).Digest().ToString("X8")+"|"+payload;
        private CampaignSave? Unpack(string? raw)
        {
            if (raw==null || raw.Length<11 || raw.Length>1000000 || raw[8]!='|') return null;
            string json=raw.Substring(9);
            if (Pack(json)!=raw) return null;
            try
            {
                var save=_decode(json);
                if (save==null || (!save.Valid() && save.Version<=1)) return null;
                return save;
            }
            catch(Exception) { return null; }
        }
        public SlotStatus Load(int slot,out CampaignSave? save)
        {
            string key=Key(slot);
            string? raw=_storage.GetItem(key);
            save=Unpack(raw);
            bool backup=save==null;
            if (backup)
            {
                string? copy=_storage.GetItem(key+".bak");
                if (raw==null && copy==null) return SlotStatus.Empty;
                save=Unpack(copy);
            }
            if (save==null) return SlotStatus.Damaged;
            if (save.Version>1) { save=null; return SlotStatus.Newer; }
            return backup ? SlotStatus.Backup : SlotStatus.Ready;
        }
        public bool Save(int slot,CampaignSave save,bool replace=false)
        {
            string key=Key(slot);
            if (!save.Valid()) return false;
            try
            {
                var status=Load(slot,out _);
                if (status==SlotStatus.Newer || (status==SlotStatus.Damaged && !replace)) return false;
                save.SavedUtc=DateTime.UtcNow.Ticks;
                string raw=Pack(_encode(save));
                if (Unpack(raw)==null) return false;
                if (status==SlotStatus.Ready && !replace)
                {
                    string old=_storage.GetItem(key)!;
                    _storage.SetItem(key+".bak",old);
                    if (_storage.GetItem(key+".bak")!=old) return false;
                }
                _storage.SetItem(key,raw);
                if (_storage.GetItem(key)!=raw) return false;
                if (status==SlotStatus.Empty || replace)
                {
                    _storage.SetItem(key+".bak",raw);
                    if (_storage.GetItem(key+".bak")!=raw) return false;
                }
                return true;
            }
            catch(Exception) { return false; }
        }
        public void MarkEntry(CampaignSave save)
        {
            int zone=save.Current.Run.Index;
            if (save.Current.Finished || !string.IsNullOrEmpty(save.Entries[zone])) return;
            save.Entries[zone]=Pack(_encode(new CampaignSave { Current=save.Current }));
        }
        public CampaignSave? Rewind(CampaignSave save,int zone)
        {
            if (zone<0 || zone>save.Current.Run.Index) return null;
            var snapshot=Unpack(save.Entries[zone]);
            if (snapshot==null || !snapshot.Valid() || snapshot.Current.Chapter!=save.Current.Chapter ||
                snapshot.Current.Run.Index!=zone || snapshot.Current.Finished) return null;
            Array.Copy(save.Entries,snapshot.Entries,zone+1);
            return snapshot;
        }
    }
}
