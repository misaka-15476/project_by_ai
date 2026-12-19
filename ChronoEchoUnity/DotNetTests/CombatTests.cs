using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    public class CombatTests
    {
        private static GameWorld Start()
        {
            var world = new GameWorld(BuiltinLevels.BuiltinStages[0]);
            for (int i = 0; i < 4; i++) Step(world);
            return world;
        }

        private static void Step(GameWorld w, bool slash = false, float y = 0, bool dash = false, bool jump = false)
        {
            var frame = InputFrame.CreateEmpty(w.Tick);
            frame.SlashPressed = slash;
            frame.MoveY = y;
            frame.DashPressed = dash;
            frame.JumpPressed = jump;
            frame.JumpHeld = true;
            w.Step(frame);
        }

        [Test]
        public void ChainFinishesThenRestarts()
        {
            var w = Start();
            foreach (var type in new[] { StrikeKind.First, StrikeKind.Second, StrikeKind.Finisher, StrikeKind.First })
            {
                Step(w, true);
                Assert.That(w.Player.Strike, Is.EqualTo(type));
                for (int i = 1; i < 24; i++) Step(w);
            }
            for (int i = 0; i < 60; i++) Step(w);
            Step(w, true);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.First));
        }

        [Test]
        public void BufferedDirectionFiresOnlyOnce()
        {
            var w = Start();
            Step(w, true);
            for (int i = 1; i < 22; i++) Step(w);
            Step(w, true, -1);
            Step(w);
            Step(w);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Rising));
            Assert.That(w.Player.SlashDirY, Is.EqualTo(-1));
            for (int i = 0; i < 30; i++) Step(w);
            Assert.That(w.Player.NextSlashId, Is.EqualTo(2));
        }

        [Test]
        public void PlungeBouncesOnlyOnceOnDamage()
        {
            var w = Start();
            Step(w, jump: true);
            for (int i = 0; i < 8; i++) Step(w);
            Step(w, true, 1);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Plunge));
            w.Player.DashReady = false;
            w.Player.OnStrikeDamage();
            Assert.That(w.Player.Vy, Is.LessThan(0));
            Assert.That(w.Player.DashReady, Is.True);
            w.Player.Vy = 12;
            w.Player.OnStrikeDamage();
            Assert.That(w.Player.Vy, Is.EqualTo(12));
        }

        [Test]
        public void DashAndAirAreDistinct()
        {
            var w = Start();
            Step(w, true, dash: true);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Dash));
            w = Start();
            Step(w, jump: true);
            Step(w, true);
            Assert.That(w.Player.Strike, Is.EqualTo(StrikeKind.Air));
        }

        [Test]
        public void EchoRetainsRecordedStrike()
        {
            var w = Start();
            var echo = w.Echo;
            var events = new System.Collections.Generic.List<GameEvent>();
            echo.HandleToggle(w.Player, events);
            for (int i = 0; i < 12; i++) Step(w, i == 0, dash: i == 0);
            echo.HandleToggle(w.Player, events);
            echo.StepPlayback(events);
            Assert.That(echo.Strike, Is.EqualTo(StrikeKind.Dash));
        }

        [Test]
        public void FinisherStunsStalkerButDoesNotBypassShield()
        {
            var enemy = new EnemyEntity(new EnemyDef { Kind = EnemyKind.Stalker });
            enemy.ApplyImpact(StrikeKind.Finisher, enemy.X - 1);
            Assert.That(enemy.Stunned && enemy.Vx > 0, Is.True);
            var guard = new EnemyEntity(new EnemyDef { Kind = EnemyKind.Shield });
            guard.ApplyImpact(StrikeKind.Finisher, guard.X - 1);
            Assert.That(guard.Stunned, Is.False);
        }
    }
}
