using NUnit.Framework;
using ChronoEcho.Core;
using System.Collections.Generic;

public class ProDepthTests
{
    [Test]
    public void BossSurvivesTransitionAndRestartsAtFullHealth()
    {
        var w=new GameWorld(MapLibrary.Build("stage-4")){Pro=true};
        Assert.AreEqual(24,w.Boss.MaxHp);
        w.RestartStage();
        Assert.AreEqual(480,w.Boss.Hp);
        w.Boss.Damage(250,0,true,new List<GameEvent>());
        Assert.AreEqual(240,w.Boss.Hp);
        w.RestartStage();
        Assert.AreEqual(480,w.Boss.Hp);
        w.LoadLevel(MapLibrary.Build("knight"));
        Assert.AreEqual(240,w.Enemies.Find(e=>e.Id=="knight").Hp);
    }

    [Test]
    public void DepthIsStableOnRevisit()
    {
        var w=new GameWorld(MapLibrary.Build("stage-1")){Pro=true};
        int basic=w.Enemies[0].Hp;
        w.RestartStage();
        Assert.AreEqual(basic*2,w.Enemies[0].Hp);
        w.LoadLevel(MapLibrary.Build("stairs"));
        Assert.AreEqual(24,w.Enemies.Find(e=>e.Drone).Hp);
        w.LoadLevel(MapLibrary.Build("stage-1"));
        Assert.AreEqual(basic*2,w.Enemies[0].Hp);
    }
}
