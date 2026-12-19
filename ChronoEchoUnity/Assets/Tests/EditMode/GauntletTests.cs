using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class GauntletTests
    {
        private static LevelData Stage => BuiltinLevels.GetStageById("stage-5")!;

        private static InputFrame Route(int i)
        {
            var f = InputFrame.CreateEmpty(i);
            f.EchoPressed = i is 1 or 15 or 260 or 295;
            f.JumpPressed = i is 16 or 1073 or 1265;
            f.JumpHeld = true;
            f.MoveX = i >= 95 && (i < 260 || (i >= 295 && i < 550) || i >= 730) ? 1 : 0;
            f.SlashPressed = i > 500 && i % 30 == 0;
            f.DashPressed = i == 1353;
            return f;
        }

        [Test]
        public void GauntletOpensBothGatesAndClearsWithoutDamage()
        {
            Assert.That(BuiltinLevels.BuiltinStages.Count, Is.EqualTo(5));
            Assert.That(LevelValidator.ValidateLevel(Stage).Ok, Is.True);
            var w = new GameWorld(Stage);
            bool dual = false;
            for (int i = 0; i < 1500 && !w.Cleared; i++)
            {
                w.Step(Route(i));
                dual |= w.GetClosedGateSolids().Count == 0;
            }
            var v = w.ToWorldView();
            Assert.That(dual, Is.True);
            Assert.That(v.Cleared, Is.True);
            Assert.That(v.DeathCount, Is.Zero);
            Assert.That(v.Player.Hp, Is.EqualTo(3));
            Assert.That(v.EchoBounceCount, Is.EqualTo(1));
            Assert.That(v.EnemiesKilled, Is.EqualTo(2));
            Assert.That(v.ParryCount, Is.EqualTo(2));
            Assert.That(v.StylePoints, Is.EqualTo(1300));
            Assert.That(v.PeakStyleCombo, Is.EqualTo(5));
        }

        [TestCase(ChallengeModifier.Turbo, 1200)]
        [TestCase(ChallengeModifier.Standard, 960)]
        [TestCase(ChallengeModifier.GlassCannon, 960)]
        public void IdenticalHashesAtAllCadences(ChallengeModifier challenge, int ticks)
        {
            var expected = new uint[ticks];
            var reference = new GameWorld(Stage, 42, GameMode.Playing, challenge);
            for (int i = 0; i < ticks; i++)
            {
                reference.Step(Route(i));
                expected[i] = reference.ComputeWorldHash();
            }
            foreach (int hz in new[] { 30, 60, 144 })
            {
                var engine = new GameEngine(Stage, 42, GameMode.Playing, challenge);
                var w = engine.GetWorld();
                // Input is requested immediately before each fixed step, including substeps.
                InputFrame CheckAndRoute(int tick)
                {
                    if (tick > 0)
                        Assert.That(w.ComputeWorldHash(), Is.EqualTo(expected[tick - 1]), $"Hz {hz}, tick {tick}");
                    return Route(tick);
                }
                for (int i = 0; i < hz * 8; i++) engine.Tick(1.0 / hz, CheckAndRoute);
                Assert.That(w.Tick, Is.EqualTo(ticks));
                Assert.That(w.DynamicStyleRank, Is.EqualTo(StyleRank.A));
                Assert.That(engine.VerifyDeterminism().Passed, Is.True);
                Assert.That(w.ComputeWorldHash(), Is.EqualTo(expected[ticks - 1]));
            }
        }

        private static void Hit(GameWorld w)
        {
            var shot = w.Bullets.Acquire()!;
            shot.Active = true;
            shot.Owner = BulletOwner.Enemy;
            shot.X = w.Player.X + 10;
            shot.Y = w.Player.Y + 15;
            shot.LifeTicks = 10;
            w.Step(InputFrame.CreateEmpty(w.Tick));
        }

        [Test]
        public void DamageBreaksChainButPreservesPointsAndPeak()
        {
            var w = new GameWorld(Stage);
            for (int i = 0; i < 100; i++) w.Step(Route(i));
            Assert.That(w.DynamicStyleRank, Is.EqualTo(StyleRank.C));
            Hit(w);
            var v = w.ToWorldView();
            Assert.That(v.Player.Hp, Is.EqualTo(2));
            Assert.That(v.StylePoints, Is.EqualTo(150));
            Assert.That(v.PeakStyleCombo, Is.EqualTo(1));
            Assert.That(v.StyleCombo, Is.Zero);
            Assert.That(v.StyleDecayTicks, Is.Zero);
            Assert.That(v.DynamicStyleRank, Is.EqualTo(StyleRank.D));
        }

        [Test]
        public void ComboExpiresOnTick540EvenDuringHitstop()
        {
            var w = new GameWorld(Stage);
            for (int i = 0; i <= 90; i++) w.Step(Route(i));
            Assert.That(w.StyleDecayTicks, Is.EqualTo(540));
            w.HitstopTicks = 540;
            for (int i = 0; i < 539; i++) w.Step(InputFrame.CreateEmpty(w.Tick));
            Assert.That(w.StyleCombo, Is.EqualTo(1));
            w.Step(InputFrame.CreateEmpty(w.Tick));
            Assert.That(w.StyleCombo, Is.Zero);
        }

        [Test]
        public void GlassCannonDiesOnHitAndRetainsOneHpCap()
        {
            var w = new GameWorld(Stage, challenge: ChallengeModifier.GlassCannon);
            Assert.That(w.Player.Hp, Is.EqualTo(1));
            Hit(w);
            Assert.That(w.DeathCount, Is.EqualTo(1));
            w.RespawnAtCheckpoint();
            Assert.That(w.Player.Hp, Is.EqualTo(1));
            w.RestartStage();
            Assert.That(w.Player.MaxHp, Is.EqualTo(1));
        }
    }
}
