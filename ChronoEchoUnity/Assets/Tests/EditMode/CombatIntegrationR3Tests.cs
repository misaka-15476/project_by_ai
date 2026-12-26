using System;
using NUnit.Framework;
using ChronoEcho.Core;

namespace ChronoEcho.Tests
{
    public class CombatIntegrationR3Tests
    {
        [TestCase(20.5f)]
        [TestCase(22.5f)]
        public void HunterPursuesAcrossBothPlatforms(float target)
        {
            var w = new GameWorld(EnemyLibrary.Arena("Stalker"));
            bool reached = false;
            for (int i = 0; i < 1800; i++)
            {
                var f = InputFrame.CreateEmpty(w.Tick);
                float dx = target - (w.Player.X + w.Player.W/2) / 32;
                f.MoveX = Math.Abs(dx) < .12f ? 0 : Math.Sign(dx);
                f.JumpHeld = true;
                f.JumpPressed = i == 42 || i == 198 || i == 235;
                f.DashPressed = i == 193;
                w.Step(f);
                reached |= Math.Abs(dx)<.2f && w.Player.Grounded && Math.Abs(w.Player.Y+w.Player.H-288)<1;
                if (w.Player.Hp < 3) break;
            }
            Assert.IsTrue(reached);
            Assert.Less(w.Player.Hp,3);
            Assert.AreEqual(0,w.DeathCount);
        }

        [Test]
        public void ForgeBlackoutAndAllyDeathBreakSupport()
        {
            var w = new GameWorld(MapLibrary.Build("forge"));
            var lamp = w.Enemies.Find(x=>x.Id=="relay");
            var guard = w.Enemies.Find(x=>x.Id=="forge-guard");
            var p = w.Player;
            p.X=20*32; p.Y=10*32-p.H; p.Hp=p.MaxHp=99;
            int blackout=0;
            bool supported=false;
            for(int i=0;i<600;i++)
            {
                w.Step(InputFrame.CreateEmpty(w.Tick));
                bool active=w.ToWorldView().Enemies[w.Enemies.IndexOf(guard)].Reinforced;
                supported |= active;
                if(lamp.RelayBlackoutRemainingTicks>0)
                {
                    blackout++;
                    Assert.IsFalse(active);
                }
            }
            Assert.IsTrue(supported);
            Assert.GreaterOrEqual(blackout,96);
            guard.Alive=false;
            for(int i=0;i<300;i++)
            {
                w.Step(InputFrame.CreateEmpty(w.Tick));
                Assert.IsFalse(lamp.RelayAllyAlive);
                Assert.IsFalse(lamp.RelayIsLinked);
            }
        }
    }
}
