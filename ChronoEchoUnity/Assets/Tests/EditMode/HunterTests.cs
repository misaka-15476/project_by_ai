using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    public class HunterTests
    {
        private EnemyEntity h;
        private EnemyUpdateContext ctx;
        [SetUp]
        public void Reset()
        {
            h=new EnemyEntity(new EnemyDef {Id="test",Kind=EnemyKind.Stalker,Tx=10,Ty=11,Facing=1,PatrolRange=2});
            ctx=new EnemyUpdateContext{Level=BuiltinLevels.CreateBlankEditableLevel(),PlayerAlive=true,
                ExtraSolids=Array.Empty<SolidRect>(),Events=new List<GameEvent>(),Rays=new List<RayDebug>()};
        }
        private void Step(float dx,float dy=0)
        {
            ctx.PlayerRect=new RectF(h.X+dx,h.Y+dy,h.W,h.H);
            h.Update(ctx);
        }
        [TestCase(25,0,HunterMove.Claw)]
        [TestCase(90,0,HunterMove.Thrust)]
        [TestCase(30,-55,HunterMove.Rising)]
        public void Commit(int dx,int dy,HunterMove move)
        {
            for(int i=0;i<40 && h.State!=EnemyState.Telegraph;i++) Step(dx,dy);
            Assert.AreEqual(move,h.Move);
            Assert.False(h.IsHazardousContact());
            int sign=h.Facing;
            for(int i=0;i<65 && h.State==EnemyState.Telegraph;i++) Step(-dx);
            Assert.AreEqual(sign,h.Facing);
            Assert.True(h.IsHazardousContact());
            for(int i=0;i<110 && h.State==EnemyState.Lunge;i++) Step(-dx);
            Assert.AreEqual(EnemyState.Recover,h.State);
            Assert.False(h.IsHazardousContact());
        }
        [Test]
        public void PatrolAndChase()
        {
            float x=h.X;
            ctx.PlayerAlive=false;
            for(int i=0;i<80;i++) Step(180);
            Assert.Greater(h.X,x);
            Assert.AreEqual(EnemyState.Patrol,h.State);
            ctx.PlayerAlive=true;
            Step(180);
            Assert.AreEqual(HunterMove.Pursue,h.Move);
        }
        [Test]
        public void WallBlocksSight()
        {
            ctx.Level.Grid[11*ctx.Level.Width+12]=(int)TileType.Solid;
            for(int i=0;i<80;i++) { Step(100); Assert.AreEqual(EnemyState.Patrol,h.State); }
        }
        [Test]
        public void AlternatesAndRecovers()
        {
            int tells=0;
            for(int i=0;i<260;i++)
            {
                var before=h.State;
                Step(28);
                if(h.State==EnemyState.Telegraph && before!=h.State) tells++;
            }
            Assert.AreEqual(3,tells);
        }
    }
}
