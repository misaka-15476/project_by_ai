using NUnit.Framework;
using ChronoEcho.Core;

public class OldCityTests
{
    [Test]
    public void AllBanksStandOnFloors()
    {
        foreach(var link in OldCity.Links)
        foreach(var b in new[]{link.A,link.B})
        {
            var level=MapLibrary.StartAt(b.Room).BuildRoom();
            int i=b.Y*level.Width+b.X;
            Assert.That(level.Grid[i+level.Width],Is.EqualTo(1).Or.EqualTo(3),b.Room+" "+b.X);
            Assert.That(level.Grid[i],Is.EqualTo(0).Or.EqualTo(3),b.Room+" "+b.X);
            Assert.AreEqual(b.Room,link.Other(link.Other(b.Room).Room).Room);
            Assert.True(link.Allows(b.Room,link.Bit));
            if(link.Bit!=0) Assert.AreEqual(b.Room==link.A.Room,link.Allows(b.Room,0));
        }
    }

    [Test]
    public void DetoursDoNotAdvanceTheMainRoute()
    {
        var roads=new RingAtlas();
        var run=MapLibrary.StartAt("aqueduct");
        foreach(string id in new[]{OldCity.Pool,OldCity.Shaft,"stage-1",OldCity.Tower,"roofs","canal"})
        {
            roads.Move(run,id,false,false,2);
            Assert.True(run.Valid);
            Assert.AreEqual(id,run.RoomId);
            Assert.IsFalse(roads.Get(id).Cleared);
            Assert.AreEqual(2,roads.TravelHp);
        }
    }
}
