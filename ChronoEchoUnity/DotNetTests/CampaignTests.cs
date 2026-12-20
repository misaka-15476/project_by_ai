using System.IO;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    public class CampaignTests
    {
        [TestCase(1, 868, 0, 2)]
        [TestCase(2, 929, 0, 3)]
        [TestCase(3, 1410, 1, 1)]
        [TestCase(4, 1038, 0, 2)]
        [TestCase(5, 1449, 0, 3)]
        public void ReplayStandardStage(int stage, int ticks, int deaths, int hp)
        {
            var rows = File.ReadAllLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Routes", stage == 4 ? "route4_v02.txt" : $"route{stage}.txt"));
            Assert.That(rows.Length, Is.EqualTo(ticks));
            var inputs = new InputFrame[ticks];
            for (int i = 0; i < ticks; i++)
            {
                var parts = rows[i].Split(',');
                Assert.That(parts.Length, Is.EqualTo(6));
                var f = InputFrame.CreateEmpty(i);
                f.MoveX = int.Parse(parts[0]);
                f.MoveY = int.Parse(parts[1]);
                f.JumpHeld = true;
                f.JumpPressed = parts[2] == "1";
                f.DashPressed = parts[3] == "1";
                f.SlashPressed = parts[4] == "1";
                f.EchoPressed = parts[5] == "1";
                inputs[i] = f;
            }
            uint? expected = null;
            foreach (int hz in new[] {30, 60, 144})
            {
                var engine = new GameEngine(BuiltinLevels.BuiltinStages[stage - 1], GameConstants.DefaultSeed, GameMode.Playing);
                var w = engine.GetWorld();
                for (int frame = 0; frame < hz * 20 && !w.Cleared; frame++)
                    engine.Tick(1.0 / hz, i => i < ticks ? inputs[i] : InputFrame.CreateEmpty(i));
                Assert.That(w.Cleared, Is.True);
                Assert.That(w.Tick, Is.EqualTo(ticks));
                Assert.That(w.DeathCount, Is.EqualTo(deaths));
                Assert.That(w.Player.Hp, Is.EqualTo(hp));
                expected ??= w.ComputeWorldHash();
                Assert.That(w.ComputeWorldHash(), Is.EqualTo(expected.Value));
            }
        }

        [Test]
        public void CheckpointRetryPreservesTimeAndClearsTransientState()
        {
            var world = new GameWorld(BuiltinLevels.BuiltinStages[0]);
            for (int i = 0; i < 30; i++)
            {
                var f = InputFrame.CreateEmpty(i);
                f.MoveX = 1;
                f.EchoPressed = i == 1 || i == 20;
                world.Step(f);
            }
            Assert.That(world.Echo.ToView().Active, Is.True);
            var retry = InputFrame.CreateEmpty(world.Tick);
            retry.RetryCheckpoint = true;
            var recorder = new ReplayRecorder();
            recorder.Record(retry);
            Assert.That(recorder.GetInputs()[0].RetryCheckpoint, Is.True);
            world.Step(retry);
            Assert.That(world.Tick, Is.EqualTo(31));
            Assert.That(world.DeathCount, Is.EqualTo(1));
            Assert.That(world.Echo.ToView().Active, Is.False);
            Assert.That(world.Player.Hp, Is.EqualTo(3));
        }

        [Test]
        public void LanceCounterOnlyUsesFirstSevenTicks()
        {
            var world = new GameWorld(BuiltinLevels.BuiltinStages[0]);
            for (int i = 0; i < 14; i++)
            {
                var f = InputFrame.CreateEmpty(i);
                f.SlashPressed = i == 0;
                world.Step(f);
                Assert.That(world.Player.CanCounterLance, Is.EqualTo(i < 7));
                Assert.That(world.Player.SlashTicks, Is.GreaterThan(0));
            }
        }

        [Test]
        public void ReplayThenHoldCountdownStopsAtDespawn()
        {
            var world = new GameWorld(BuiltinLevels.BuiltinStages[0]);
            bool replay = false, hold = false;
            for (int i = 0; i < 400; i++)
            {
                var f = InputFrame.CreateEmpty(i);
                f.EchoPressed = i == 1 || i == 21;
                world.Step(f);
                var e = world.Echo.ToView();
                if (e.PlaybackRemainingTicks > 0)
                {
                    replay = true;
                    Assert.That(e.HoldRemainingTicks, Is.EqualTo(300));
                }
                if (e.Active && e.HoldRemainingTicks < 300)
                {
                    hold = true;
                    Assert.That(e.PlaybackRemainingTicks, Is.Zero);
                }
                if (!e.Active) Assert.That(e.PlaybackRemainingTicks + e.HoldRemainingTicks, Is.Zero);
            }
            Assert.That(replay && hold && !world.Echo.ToView().Active, Is.True);
        }
    }
}
