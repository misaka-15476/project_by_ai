using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    public class RoadCombatTests
    {
        [TestCase("prologue-home")]
        [TestCase("roofs")]
        [TestCase("forge")]
        [TestCase("stairs")]
        [TestCase("stage-4")]
        [TestCase("red-shift")]
        public void RoadReachesOuterEdgeWithoutEditingSource(string id)
        {
            var original = MapLibrary.Build(id);
            var road = ChapterPath.Connect(original);
            int w = road.Width, y = road.Goal.Ty;
            Assert.AreEqual(w-1,road.Goal.Tx);
            Assert.AreEqual((int)TileType.Goal,original.Grid[y*w+original.Goal.Tx]);
            for (int x=original.Goal.Tx; x<w; x++)
            {
                Assert.AreEqual((int)TileType.Empty,road.Grid[(y-1)*w+x]);
                var tile=(TileType)road.Grid[(y+1)*w+x];
                Assert.IsTrue(tile==TileType.Solid || tile==TileType.OneWay);
            }
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void LanceTipCanBeCounteredBeforeBodyContact(int direction)
        {
            var w = new GameWorld(MapLibrary.Build("stage-4"));
            var boss = w.Boss;
            boss.State = BossState.LanceLunge;
            boss.Facing = direction;
            boss.X = 600;
            boss.Y = 14*32-boss.H;
            w.Player.X = boss.X+boss.W/2+direction*102-w.Player.W/2;
            w.Player.Y = 14*32-w.Player.H;
            w.Player.Facing = -direction;
            for (int i=0;i<7 && w.ParryCount==0;i++)
            {
                var input = InputFrame.CreateEmpty(w.Tick);
                input.SlashPressed = i==0;
                input.AimX = -direction;
                w.Step(input);
            }
            Assert.AreEqual(1,w.ParryCount);
            Assert.AreEqual(w.Player.MaxHp,w.Player.Hp);
            Assert.IsFalse(boss.IsHazardousContact());
        }

        [TestCase("knight")]
        [TestCase("dojo-hammer")]
        [TestCase("shield")]
        public void AttackStartAndTelegraphMatchSimulation(string id)
        {
            var enemy = new EnemyEntity(new EnemyDef { Id=id, Kind=id=="shield"?EnemyKind.Shield:EnemyKind.Stalker,
                Facing=-1,Tx=25,Ty=13,PatrolRange=10 });
            var context = new EnemyUpdateContext {
                Level=MapLibrary.Build("knight"), ExtraSolids=Array.Empty<SolidRect>(),
                PlayerRect=new RectF(25*32+16-55,13*32+2,18,30),PlayerAlive=true,Events=new List<GameEvent>(),
                SpawnBullet=(x,y,vx,vy,owner,radius)=>{} };
            bool warning=false;
            for (int i=0;i<360;i++)
            {
                var before=enemy.ToView();
                context.Events.Clear();
                enemy.Update(context);
                var after=enemy.ToView();
                if (after.Telegraph>0 && after.State!="lunge")
                {
                    warning=true;
                    Assert.IsFalse(enemy.IsHazardousContact());
                }
                if (id=="shield")
                {
                    if (!enemy.IsHazardousContact()) continue;
                    Assert.IsTrue(warning);
                    Assert.AreEqual("lunge",after.State);
                    Assert.AreEqual(0,after.AttackTicks);
                    Assert.Less(enemy.AttackContact().X,enemy.X);
                    return;
                }
                foreach (var ev in context.Events)
                {
                    if (ev.Type!=GameEventType.HammerSlam) continue;
                    Assert.IsTrue(warning);
                    Assert.AreEqual(before.DangerX,ev.X,.5f);
                    Assert.AreEqual(before.DangerY,ev.Y,.5f);
                    Assert.AreEqual(0,after.AttackTicks);
                    return;
                }
            }
            Assert.Fail("Missing attack");
        }
    }
}
