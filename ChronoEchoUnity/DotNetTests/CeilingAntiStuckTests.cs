using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    public sealed class CeilingAntiStuckTests
    {
        [TestCase("mirror", 51)]
        [TestCase("vestry", 51)]
        public void ProLaunchAndTopGateNeverTrapPlayerInRow0Ceiling(string roomId, int gateTx)
        {
            var level = MapLibrary.Build(roomId);
            var world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing) { Pro = true };
            world.ReadyPro();

            // Place player directly adjacent to the Ty=1 ceiling gate near Row 0 and spam Pro Launch (CastRequest = 3).
            world.Player.Reset(gateTx * 32f - 4f, 34f);
            for (int t = 0; t < 240; t++)
            {
                if (t % 40 == 0) world.CastRequest = 3;
                world.Step(new InputFrame { MoveX = t < 120 ? 1f : -1f, JumpHeld = t < 60 });
                Assert.That(world.Player.Y, Is.GreaterThanOrEqualTo(32f),
                    $"{roomId} tick={t}: player clipped into Row 0 solid ceiling (Y={world.Player.Y})");
                Assert.That(Physics2D.OverlapsAnySolid(level, null, world.Player.X, world.Player.Y, world.Player.W, world.Player.H),
                    Is.False, $"{roomId} tick={t}: player embedded inside solid geometry");
            }
            // After stopping launches and letting gravity pull for 60 ticks, player must fall freely away from ceiling.
            for (int t = 0; t < 60; t++)
                world.Step(default);
            Assert.That(world.Player.Y, Is.GreaterThan(80f), $"{roomId}: player remained stuck near ceiling");
        }

        [Test]
        public void EmbeddedInMultiRowCeilingEjectsDownwardCleanly()
        {
            var level = MapLibrary.Build("forge");
            var world = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);
            // Forge has solid ceiling on Rows 0..2 (y=0..96); simulate accidental ceiling embed at y=16.
            world.Player.Reset(10 * 32f, 16f);
            world.Step(default);
            Assert.That(Physics2D.OverlapsAnySolid(level, null, world.Player.X, world.Player.Y, world.Player.W, world.Player.H),
                Is.False, $"Player stayed embedded inside forge multi-row ceiling (Y={world.Player.Y})");
            Assert.That(world.Player.Y, Is.GreaterThanOrEqualTo(96f));
        }
    }
}
