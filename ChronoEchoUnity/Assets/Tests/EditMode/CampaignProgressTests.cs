using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEngine;
#else
using System.Text.Json;
#endif

namespace ChronoEcho.Tests
{
    public class CampaignProgressTests
    {
        private sealed class Memory : ISaveStorage
        {
            public Dictionary<string,string> Data=new Dictionary<string,string>();
            public bool ReadOnly;
            public string GetItem(string key) => Data.TryGetValue(key,out var raw)?raw:null;
            public void SetItem(string key,string value) { if (!ReadOnly) Data[key]=value; }
        }
        private static CampaignStore Store(Memory data)
        {
#if UNITY_EDITOR
            return new CampaignStore(data,s=>JsonUtility.ToJson(s),s=>JsonUtility.FromJson<CampaignSave>(s));
#else
            var options=new JsonSerializerOptions { IncludeFields=true, IgnoreReadOnlyProperties=true };
            return new CampaignStore(data,s=>JsonSerializer.Serialize(s,options),s=>JsonSerializer.Deserialize<CampaignSave>(s,options));
#endif
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void JobCanBeDeferredAndRecoveredAcrossSave(int zone)
        {
            var store=Store(new Memory());
            var file=new CampaignSave();
            var s=file.Current.Story;
            var run=file.Current.Run;
            run.Index=zone; run.Extension=1;
            string room=run.BuildRoom().Id;
            Assert.IsFalse(s.Fire(RadioJobs.Rules,room,StorySignal.Accept,true));
            Assert.IsTrue(s.Fire(RadioJobs.Rules,room,StorySignal.Talk,true));
            Assert.IsTrue(s.Fire(RadioJobs.Rules,room,StorySignal.Later,true));
            Assert.IsFalse(s.Fire(RadioJobs.Rules,room,StorySignal.Accept,true));
            Assert.IsFalse(s.Fire(RadioJobs.Rules,room,StorySignal.Pickup,true));
            run.Extension=2;
            Assert.IsTrue(store.Save(1,file));
            Assert.AreEqual(SlotStatus.Ready,store.Load(1,out var resumed));
            var world=resumed.Current.Story;
            string next=resumed.Current.Run.BuildRoom().Id;
            Assert.IsTrue(world.Fire(RadioJobs.Rules,next,StorySignal.Pickup,true));
            Assert.AreEqual(QuestPhase.Carrying,RadioJobs.Phase(world,zone));
            Assert.IsTrue(world.Fire(RadioJobs.Rules,next,StorySignal.Exit,true));
            Assert.IsFalse(world.Fire(RadioJobs.Rules,next,StorySignal.Exit,true));
            Assert.AreEqual(QuestPhase.Complete,RadioJobs.Phase(world,zone));
            Assert.AreEqual(1,world.Read("trust."+room));
            Assert.AreEqual(1,world.Read("facility."+room));
            Assert.AreEqual(2,world.Read("choice."+room));
        }

        [Test]
        public void CampaignSignalIsIsolatedFromPracticeAndOtherRooms()
        {
            var s=new StoryProgress();
            Assert.IsFalse(s.Fire(RadioJobs.Rules,"canal",StorySignal.Talk,false));
            Assert.IsFalse(s.Fire(RadioJobs.Rules,"forge",StorySignal.Talk,true));
            Assert.AreEqual(0,s.Facts.Count);
            s.Fire(RadioJobs.Rules,"canal",StorySignal.Exit,true);
            Assert.AreEqual(QuestPhase.Missed,RadioJobs.Phase(s,0));
        }

        [Test]
        public void AcceptedJobGetsOneRecoveryRoomThenFails()
        {
            var s=new StoryProgress();
            foreach(var signal in new[]{StorySignal.Talk,StorySignal.Accept,StorySignal.Exit})
                s.Fire(RadioJobs.Rules,"canal",signal,true);
            Assert.AreEqual(QuestPhase.Deferred,RadioJobs.Phase(s,0));
            s.Fire(RadioJobs.Rules,"roofs",StorySignal.Exit,true);
            Assert.AreEqual(QuestPhase.Failed,RadioJobs.Phase(s,0));
            Assert.AreEqual(1,s.Read("fate.canal"));
            Assert.IsFalse(s.Fire(RadioJobs.Rules,"roofs",StorySignal.Pickup,true));
        }

        [Test]
        public void RepeatEventAndOneShotUsePreSignalConditions()
        {
            var s=new StoryProgress();
            var rules=new[]{
                new StoryRule("a","r",StorySignal.Enter,Array.Empty<StoryFact>(),new[]{new StoryFact("door",1)}),
                new StoryRule("b","r",StorySignal.Enter,new[]{new StoryFact("door",1)},new[]{new StoryFact("lamp",1)},true)
            };
            s.Fire(rules,"r",StorySignal.Enter,true);
            Assert.AreEqual(0,s.Read("lamp"));
            s.Fire(rules,"r",StorySignal.Enter,true);
            Assert.AreEqual(1,s.Read("lamp"));
            s.Set("lamp",0);
            Assert.IsTrue(s.Fire(rules,"r",StorySignal.Enter,true));
            s.Set("door",0);
            Assert.IsFalse(s.Fire(rules,"r",StorySignal.Enter,true));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SkipAndPlaybackSettleOnce(bool skip)
        {
            var clock=new SceneClock();
            int commits=0;
            clock.Start(3,()=>commits++);
            clock.Advance(.5f,false);
            Assert.AreEqual(0,commits);
            clock.Advance(skip?0:2.5f,skip);
            clock.Advance(5,true);
            Assert.AreEqual(1,commits);
            clock.Start(1,()=>commits++);
            clock.Cancel();
            clock.Advance(5,false);
            Assert.AreEqual(1,commits);
        }

        [Test]
        public void DamagedPrimaryRecoversAndNeverRotatesCorruptionIntoBackup()
        {
            var memory=new Memory();
            var store=Store(memory);
            var save=new CampaignSave();
            save.Current.Story.Set("npc.1",1);
            Assert.IsTrue(store.Save(0,save));
            save.Current.Story.Set("npc.1",2);
            Assert.IsTrue(store.Save(0,save));
            memory.Data["CE.campaign.0"]="truncated";
            Assert.AreEqual(SlotStatus.Backup,store.Load(0,out var restored));
            Assert.AreEqual(1,restored.Current.Story.Read("npc.1"));
            Assert.IsTrue(store.Save(0,restored));
            memory.Data["CE.campaign.0"]="again";
            Assert.AreEqual(SlotStatus.Backup,store.Load(0,out _));
            memory.Data["CE.campaign.0.bak"]="broken";
            Assert.AreEqual(SlotStatus.Damaged,store.Load(0,out _));
            Assert.IsFalse(store.Save(0,save));
            Assert.IsTrue(store.Save(0,new CampaignSave(),true));
            Assert.AreEqual(SlotStatus.Empty,store.Load(1,out _));
        }

        [Test]
        public void RegionCopyRestoresStoryAndDropsLaterSnapshots()
        {
            var store=Store(new Memory());
            var file=new CampaignSave();
            file.Current.Story.Set("gate",1);
            store.MarkEntry(file);
            file.Current.Run.Index=1; file.Current.Story.Set("gate",2);
            store.MarkEntry(file);
            Assert.IsTrue(store.Save(0,file));
            store.Load(0,out var restored);
            var copy=store.Rewind(restored,0);
            Assert.AreEqual(1,copy.Current.Story.Read("gate"));
            Assert.IsTrue(string.IsNullOrEmpty(copy.Entries[1]));
            Assert.IsTrue(store.Save(2,copy));
            store.Load(0,out var original);
            Assert.AreEqual(2,original.Current.Story.Read("gate"));
            Assert.AreEqual(1,original.Current.Run.Index);
            Assert.IsNull(store.Rewind(original,2));
        }

        [Test]
        public void LegacyMasksAndCompletedCampaignCarryForward()
        {
            var run=new ChapterRun {Index=4,Contacts=5,Requests=5,Memories=1};
            var p=new CampaignPoint{Run=run,Story=RadioJobs.Migrate(run),Finished=true};
            Assert.AreEqual(QuestPhase.Complete,RadioJobs.Phase(p.Story,0));
            Assert.AreEqual(QuestPhase.Failed,RadioJobs.Phase(p.Story,1));
            var next=p.NextChapter();
            Assert.AreEqual(2,next.Chapter);
            Assert.AreEqual(1,next.Story.Read("facility.canal"));
            next.Story.Set("facility.canal",2);
            Assert.AreEqual(1,p.Story.Read("facility.canal"));
            Assert.AreEqual(0,next.Run.Memories);
            Assert.AreEqual(0,new CampaignPoint().Story.Read("facility.canal"));
        }

        [Test]
        public void FullRouteSavesAfterEveryExitAndPracticeCannotMutateBranch()
        {
            var store=Store(new Memory());
            var file=new CampaignSave();
            for (int step=0;step<24;step++)
            {
                var point=file.Current;
                store.MarkEntry(file);
                var room=point.Run.BuildRoom();
                var state=point.Story;
                if (!point.Run.Trial && point.Run.Extension==1)
                {
                    state.Fire(RadioJobs.Rules,room.Id,StorySignal.Talk,true);
                    state.Fire(RadioJobs.Rules,room.Id,StorySignal.Accept,true);
                    state.Fire(RadioJobs.Rules,room.Id,StorySignal.Pickup,true);
                }
                state.Fire(RadioJobs.Rules,room.Id,StorySignal.Exit,!point.Run.Trial);
                point.Finished=!point.Run.Advance(new WorldView {Level=room,Cleared=true},true);
                Assert.IsTrue(store.Save(0,file));
                Assert.AreEqual(SlotStatus.Ready,store.Load(0,out file));
                Assert.AreEqual(step==23,file.Current.Finished);
            }
            for(int i=0;i<5;i++)
            {
                Assert.AreEqual(QuestPhase.Complete,RadioJobs.Phase(file.Current.Story,i));
                var branch=store.Rewind(file,i);
                Assert.NotNull(branch);
                Assert.AreEqual(QuestPhase.Hidden,RadioJobs.Phase(branch.Current.Story,i));
                Assert.AreEqual(i,branch.Current.Run.Index);
                Assert.IsFalse(branch.Current.Story.Fire(RadioJobs.Rules,ChapterRun.Routes[2*i],StorySignal.Talk,false));
            }
        }

        [Test]
        public void InvalidStateAndWriteFailureAreReported()
        {
            var save=new CampaignSave();
            var store=Store(new Memory{ReadOnly=true});
            Assert.IsFalse(store.Save(0,save));
            save.Current.Story.Set("quest.bad",99);
            Assert.IsFalse(save.Valid());
            save.Current.Story.Set("quest.bad",1);
            save.Current.Story.Facts.Add(new StoryFact("quest.bad",1));
            Assert.IsFalse(save.Valid());
            Assert.Throws<ArgumentOutOfRangeException>(()=>store.Load(3,out _));
        }
    }
}
