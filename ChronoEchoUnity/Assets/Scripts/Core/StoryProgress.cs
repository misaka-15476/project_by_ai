#nullable enable
using System;
using System.Collections.Generic;

namespace ChronoEcho.Core
{
    public enum QuestPhase { Hidden, Offered, Active, Carrying, Deferred, Complete, Missed, Failed }
    public enum StorySignal { Enter, Talk, Accept, Later, Pickup, Exit, FinishScene, Checkpoint, BossDown, Interact }
    [Serializable]
    public sealed class StoryFact
    {
        public string Id = "";
        public int Value;
        public StoryFact() {}
        public StoryFact(string id, int value) { Id=id; Value=value; }
    }

    // Effects are absolute assignments. Branches are selected against pre-event state.
    public sealed class StoryRule
    {
        public readonly string Id, Room;
        public readonly StorySignal Signal;
        public readonly bool Repeat;
        public readonly StoryFact[] Requires, Effects;
        public StoryRule(string id, string room, StorySignal signal, StoryFact[] requires,
            StoryFact[] effects, bool repeat=false)
        {
            Id=id; Room=room; Signal=signal; Requires=requires; Effects=effects; Repeat=repeat;
        }
    }

    [Serializable]
    public sealed class StoryProgress
    {
        public List<StoryFact> Facts = new List<StoryFact>();
        public int Read(string id)
        {
            foreach (var fact in Facts) if (fact.Id==id) return fact.Value;
            return 0;
        }
        public bool Set(string id, int value)
        {
            foreach (var fact in Facts)
            {
                if (fact.Id!=id) continue;
                if (fact.Value==value) return false;
                fact.Value=value;
                return true;
            }
            if (value==0) return false;
            Facts.Add(new StoryFact(id,value));
            return true;
        }
        public bool Valid()
        {
            if (Facts==null || Facts.Count>4096) return false;
            var ids=new HashSet<string>();
            foreach (var f in Facts)
                if (f==null || string.IsNullOrWhiteSpace(f.Id) || f.Id.Length>128 || !ids.Add(f.Id) ||
                    (f.Id.StartsWith("quest.",StringComparison.Ordinal) && !Enum.IsDefined(typeof(QuestPhase),f.Value))) return false;
            return true;
        }

        public bool Fire(IEnumerable<StoryRule> rules, string room, StorySignal signal, bool campaign)
        {
            if (!campaign) return false;
            List<StoryRule>? matches=null;
            foreach (var rule in rules)
            {
                if (rule.Signal!=signal || rule.Room!=room || (!rule.Repeat && Read("event."+rule.Id)!=0)) continue;
                bool ok=true;
                foreach (var check in rule.Requires) if (Read(check.Id)!=check.Value) { ok=false; break; }
                if (ok) (matches ??= new List<StoryRule>()).Add(rule);
            }
            if (matches==null) return false;
            bool changed=false;
            foreach (var rule in matches)
            {
                if (!rule.Repeat) changed |= Set("event."+rule.Id,1);
                foreach (var f in rule.Effects) changed |= Set(f.Id,f.Value);
            }
            return changed;
        }
    }

    // Provisional radio jobs only. The production script can supply different stable IDs and rules.
    public static class RadioJobs
    {
        public static readonly StoryRule[] Rules=Build();
        public static string Key(int area) => "quest.radio."+ChapterRun.Routes[2*area];
        public static QuestPhase Phase(StoryProgress state,int area) => (QuestPhase)state.Read(Key(area));
        private static StoryRule[] Build()
        {
            var rules=new List<StoryRule>();
            for (int i=0;i<5;i++)
            {
                string room=ChapterRun.Routes[i*2], next=ChapterRun.Routes[i*2+1], key=Key(i);
                var item=new StoryFact("item."+room,1);
                var done=new StoryFact("facility."+room,1);
                var trust=new StoryFact("trust."+room,1);
                void Add(string at,StorySignal signal,QuestPhase from,QuestPhase to,params StoryFact[] extra)
                {
                    var changes=new List<StoryFact>{new StoryFact(key,(int)to)};
                    changes.AddRange(extra);
                    rules.Add(new StoryRule(key+"."+at+"."+signal+"."+from,at,signal,
                        new[]{new StoryFact(key,(int)from)},changes.ToArray()));
                }
                Add(room,StorySignal.Talk,QuestPhase.Hidden,QuestPhase.Offered,new StoryFact("met."+room,1));
                Add(room,StorySignal.Accept,QuestPhase.Offered,QuestPhase.Active,new StoryFact("choice."+room,1));
                Add(room,StorySignal.Later,QuestPhase.Offered,QuestPhase.Deferred,new StoryFact("choice."+room,2));
                Add(room,StorySignal.Pickup,QuestPhase.Active,QuestPhase.Carrying,item);
                Add(room,StorySignal.Exit,QuestPhase.Carrying,QuestPhase.Complete,done,trust);
                Add(room,StorySignal.Exit,QuestPhase.Active,QuestPhase.Deferred);
                Add(room,StorySignal.Exit,QuestPhase.Offered,QuestPhase.Missed);
                Add(room,StorySignal.Exit,QuestPhase.Hidden,QuestPhase.Missed);
                Add(next,StorySignal.Pickup,QuestPhase.Deferred,QuestPhase.Carrying,new StoryFact("item."+next,1));
                Add(next,StorySignal.Exit,QuestPhase.Carrying,QuestPhase.Complete,done,trust);
                Add(next,StorySignal.Exit,QuestPhase.Deferred,QuestPhase.Failed,new StoryFact("fate."+room,1));
            }
            rules.Add(new StoryRule("demo.link","canal",StorySignal.FinishScene,
                Array.Empty<StoryFact>(),new[]{new StoryFact("scene.link",1)}));
            return rules.ToArray();
        }

        public static StoryProgress Migrate(ChapterRun run)
        {
            var state=new StoryProgress();
            for (int i=0;i<5;i++)
            {
                string room=ChapterRun.Routes[i*2];
                int bit=1<<(i*2);
                if ((run.Contacts&bit)!=0) state.Fire(Rules,room,StorySignal.Talk,true);
                if ((run.Requests&bit)!=0) state.Fire(Rules,room,StorySignal.Accept,true);
                if ((run.Memories&bit)!=0) state.Fire(Rules,room,StorySignal.Pickup,true);
                if (i<run.Index || (i==run.Index && (run.Extension==2 || (i==4 && run.Extension==0))))
                    state.Fire(Rules,room,StorySignal.Exit,true);
                if (i<run.Index || (i==run.Index && (run.Trial || (i==4 && run.Extension==0))))
                    state.Fire(Rules,ChapterRun.Routes[i*2+1],StorySignal.Exit,true);
            }
            return state;
        }
    }

    // One commit point for natural completion and skip. Cancel on interruption without granting effects.
    public sealed class SceneClock
    {
        private Action? _finish;
        public float Time { get; private set; }
        public float Duration { get; private set; }
        public bool Playing => _finish!=null;
        public void Start(float duration,Action finish)
        {
            if (Playing || !(duration>0) || float.IsInfinity(duration)) throw new InvalidOperationException();
            Duration=duration; Time=0; _finish=finish ?? throw new ArgumentNullException(nameof(finish));
        }
        public void Advance(float delta,bool skip)
        {
            if (!Playing) return;
            Time=skip ? Duration : Math.Min(Duration,Time+Math.Max(0,delta));
            if (Time<Duration) return;
            var complete=_finish;
            _finish=null;
            complete?.Invoke();
        }
        public void Cancel() => _finish=null;
    }
}
