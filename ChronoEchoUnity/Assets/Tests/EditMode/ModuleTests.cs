using NUnit.Framework;
using ChronoEcho.Core;

public class ModuleTests
{
    [TestCase("prologue-home")]
    [TestCase("stage-1")]
    [TestCase("aqueduct")]
    [TestCase("canal")]
    [TestCase("roofs")]
    [TestCase("sluice-run")]
    [TestCase("stage-2")]
    [TestCase("sync")]
    [TestCase("stacks")]
    [TestCase("pendulums")]
    [TestCase("counterpoint")]
    [TestCase("stage-3")]
    [TestCase("forge")]
    [TestCase("casting")]
    [TestCase("knight")]
    [TestCase("red-shift")]
    [TestCase("stage-5")]
    [TestCase("rift")]
    [TestCase("shards")]
    [TestCase("mirror")]
    [TestCase("skyline")]
    [TestCase("stairs")]
    [TestCase("vestry")]
    [TestCase("resonance")]
    [TestCase("stage-4")]
    public void MapEntry(string id)
    {
        var m=MapLibrary.Build(id);
        Assert.AreEqual(id,m.Id);
        Assert.AreEqual(m.Width*m.Height,m.Grid.Length);
        Assert.AreEqual(4,m.Grid[m.Goal.Ty*m.Width+m.Goal.Tx]);
        var r=MapLibrary.StartAt(id);
        if(id!="prologue-home") Assert.AreEqual(id,r.BuildRoom().Id);
        Assert.AreNotSame(m.Grid,MapLibrary.Build(id).Grid);
    }

    [TestCase("Shield")]
    [TestCase("Stalker")]
    [TestCase("Hammer")]
    [TestCase("Turret")]
    [TestCase("Relay")]
    [TestCase("Zhou")]
    [TestCase("Jammer")]
    [TestCase("Archon")]
    public void ArenaEntry(string id)
    {
        var m=EnemyLibrary.Arena(id);
        Assert.IsTrue(m.Enemies.Count>0 || m.Boss!=null);
    }
}
