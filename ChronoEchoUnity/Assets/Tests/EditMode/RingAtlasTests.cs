using System;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    public class RingAtlasTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void FarGrateOpensBidirectionalLoop(int i)
        {
            var roads=new RingAtlas();
            var a=RingAtlas.West[i];
            var b=RingAtlas.East[i];
            var run=MapLibrary.StartAt(b);
            run.Seconds=98;
            run.Memories=12;
            Assert.IsNull(roads.Destination(a,false,true));
            Assert.AreEqual(a,roads.Destination(b,true,true));
            roads.Move(run,a,true,true,2);
            Assert.AreEqual(a,run.RoomId);
            Assert.AreEqual(98,run.Seconds);
            Assert.AreEqual(12,run.Memories);
            Assert.IsTrue(run.Valid);
            Assert.AreEqual(b,roads.Destination(a,false,true));
            Assert.AreNotEqual(a,roads.Destination(b,true,false));
            foreach(var id in new[]{a,b})
            {
                var level=ChapterPath.Connect(MapLibrary.Build(id));
                roads.AddLedges(level);
                var w=new GameWorld(level);
                w.RestoreRoom(roads.Get(id),id==a,true,2,false);
                for (int tick=0;tick<20;tick++) w.Step(InputFrame.CreateEmpty(tick));
                Assert.IsTrue(w.Player.Grounded);
                Assert.AreEqual(2,w.Player.Hp);
                Assert.AreEqual((id==a ? level.Goal.Ty : level.Spawn.Ty)-1,(w.Player.Y+w.Player.H)/32,.05f);
            }
        }

        [Test]
        public void FullRouteHasReverseEdges()
        {
            var roads=new RingAtlas();
            Assert.IsNull(roads.Destination("stage-1",true,false));
            for(int i=1;i<RingAtlas.Order.Length;i++)
            {
                string id=RingAtlas.Order[i];
                Assert.AreEqual(RingAtlas.Order[i-1],roads.Destination(id,true,false));
                var run=MapLibrary.StartAt(id);
                roads.Move(run,RingAtlas.Order[i-1],true,false,1);
                Assert.IsTrue(run.Valid);
                Assert.AreEqual(RingAtlas.Order[i-1],run.RoomId);
            }
        }

        [Test]
        public void ReentryKeepsDefeatsAndRestoresClosedCacheOnlyWhenAppropriate()
        {
            var level=MapLibrary.Build("roofs");
            var w=new GameWorld(level);
            var r=new RoomRecord {Id=level.Id,Collected=true,Opened=true};
            w.RestoreRoom(r,false,false,3,false);
            w.Enemies[0].Alive=false;
            w.Enemies[1].Hp=1;
            w.RecordRoom(r);
            var next=new GameWorld(level);
            next.RestoreRoom(r,false,false,2,false);
            Assert.IsFalse(next.Enemies[0].Alive);
            Assert.AreEqual(next.Enemies[1].MaxHp,next.Enemies[1].Hp);
            Assert.IsTrue(next.ToWorldView().MemoryTaken && next.ToWorldView().CacheOpen);
            Assert.IsTrue(new GameWorld(level).Enemies[0].Alive);
        }

        [Test]
        public void SolvedAqueductKeepsGateOpenAndCheckpointOnReload()
        {
            var level=MapLibrary.Build("aqueduct");
            var cp=level.Checkpoints[0];
            var r=new RoomRecord { Id=level.Id,Cleared=true,Checkpoints=new[]{cp.Id},LastCheckpoint=cp.Id };
            var w=new GameWorld(level);
            w.RestoreRoom(r,false,false,0,true);
            for (int i=0;i<40;i++) w.Step(InputFrame.CreateEmpty(i));
            var v=w.ToWorldView();
            Assert.IsTrue(v.Checkpoints[0].Activated);
            Assert.AreEqual(cp.Tx+.5f,(v.Player.X+v.Player.W/2)/32,.1f);
            Assert.IsTrue(v.Gates[0].Open);
            Assert.AreEqual(1,v.Gates[0].OpenAmount);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void HammerBoundsMatchDodgeEdges(bool sweep)
        {
            var zone=HammerZone.Bounds(100,100,sweep);
            Assert.IsFalse(HammerZone.Hits(new RectF(zone.X-9,100,18,30),100,100,sweep));
            Assert.IsTrue(HammerZone.Hits(new RectF(zone.X-8,100,18,30),100,100,sweep));
            Assert.IsFalse(HammerZone.Hits(new RectF(91,zone.Y,18,30),100,100,sweep));
        }
    }
}
