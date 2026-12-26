using NUnit.Framework;
using ChronoEcho.Core;
using System.Collections.Generic;
public class OverdriveTests
{
    [Test]
    public void AllMainRoomsSupportReinforcements()
    {
        int total=0, after=0;
        foreach(var id in RingAtlas.Order)
        {
            var m=ChapterPath.Connect(MapLibrary.Build(id));
            int n=m.Enemies.Count;
            GameWorld.Reinforce(m);
            total+=n;after+=m.Enemies.Count;
            var keys=new HashSet<string>();
            foreach(var e in m.Enemies) Assert.True(keys.Add(e.Id));
            var w=new GameWorld(m){Pro=true};
            w.ReadyPro();
            Assert.AreEqual(9,w.Player.MaxHp);
            for(int t=0;t<480;t++)
            {
                if(t%120==5) w.CastRequest=t/120+1;
                w.Step(InputFrame.CreateEmpty(t));
            }
        }
        System.Console.WriteLine("Enemy total "+total+" -> "+after);
        Assert.Greater(after,3*total);
    }
}
