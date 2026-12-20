using NUnit.Framework;
using ChronoEcho.Core;

namespace ChronoEcho.Tests
{
    public class EastRingTests
    {
        [TestCase(0,1,100,22)]
        [TestCase(2,0,96,20)]
        [TestCase(3,0,98,20)]
        [TestCase(3,1,98,18)]
        [TestCase(4,1,88,18)]
        [TestCase(0,0,96,20)]
        [TestCase(1,0,98,20)]
        [TestCase(1,1,92,22)]
        [TestCase(4,0,96,22)]
        public void VerticalRooms(int zone,int side,int w,int h)
        {
            var level=new ChapterRun{Index=zone,Extension=side+1}.BuildRoom();
            Assert.AreEqual(w,level.Width);
            Assert.AreEqual(h,level.Height);
            Assert.AreEqual(w*h,level.Grid.Length);
            Assert.AreEqual((int)TileType.Goal,level.Grid[level.Goal.Ty*w+level.Goal.Tx]);
            foreach(var item in level.Checkpoints) Assert.Less(item.Tx,w-2);
        }

        [Test]
        public void PipeRequiresTwoPostBattleHits()
        {
            var s=new StoryProgress();
            EastRing.Act(s,"Basket");
            Assert.False(EastRing.Act(s,"Pipe"));
            s.Set(EastRing.Knight,1);
            EastRing.Act(s,"Pipe");
            Assert.AreEqual(1,s.Read(EastRing.Knight));
            EastRing.Act(s,"Pipe");
            EastRing.Act(s,"Xiaozhou");
            Assert.AreEqual(QuestPhase.Failed,EastRing.Phase(s,3));
            Assert.AreEqual(3,s.Read("choice.QST-104"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FinishOnce(bool skip)
        {
            var s=new StoryProgress();
            Assert.False(EastRing.Calibrate(s));
            s.Set(EastRing.Boss,1);
            var clock=new SceneClock();
            clock.Start(18,()=>EastRing.Calibrate(s));
            clock.Advance(3,false);
            clock.Cancel();
            Assert.Zero(s.Read(EastRing.Done));
            clock.Start(18,()=>EastRing.Calibrate(s));
            clock.Advance(skip?1:19,skip);
            Assert.AreEqual(17,s.Read("facility.LOST_17"));
            Assert.AreEqual(1,s.Read("facility.ESCAPE_SHAFT"));
            Assert.AreEqual(1,s.Read("item.ITM-002"));
            Assert.AreEqual(3,s.Read("fate.CHR-002"));
            Assert.False(EastRing.Calibrate(s));
            Assert.True(s.Valid());
        }
        [Test]
        public void AllChoices()
        {
            for(int mask=0;mask<32;mask++)
            {
                var s=new StoryProgress();
                for(int i=0;i<5;i++) EastRing.Act(s,new[]{"Valve","Gu","Elder","Tube","Basket"}[i],1+((mask>>i)&1));
                s.Set(EastRing.Knight,1);
                EastRing.Act(s,"Xiaozhou",2);
                EastRing.Leave(s,"shards");
                for(int i=1;i<=4;i++) Assert.AreEqual(QuestPhase.Complete,EastRing.Phase(s,i));
                Assert.AreEqual((mask&2)==0?2:3,s.Read("choice.QST-104"));
                Assert.True(s.Valid());
            }
        }
    }
}
