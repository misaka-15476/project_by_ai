using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class PuzzleMechanicsTests
    {
        private const float Tile = GameConstants.TileSize;

        [Test]
        public void ChronoVault_AndGateTimedLeverFreezeAndXorAirlock()
        {
            LevelData level = MapLibrary.Build(OldCity.ChronoVault);
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);

            // 1. AND Gate ("p1&p2"): standing on p1 alone must NOT open cv-and
            w.Player.Reset(8.5f * Tile, 16f * Tile - w.Player.H);
            w.Step(InputFrame.CreateEmpty(w.Tick));
            WorldView v1 = w.ToWorldView();
            Assert.IsFalse(FindGate(v1, "cv-and").Open, "Single plate p1 must not open AND gate.");

            // 2. Timed Lever t1: slashing activates it for 420 ticks, and TimeFreeze pauses countdown!
            w.Player.Reset(21.6f * Tile, 16f * Tile - w.Player.H);
            w.Player.Facing = 1;
            var slash = InputFrame.CreateEmpty(w.Tick);
            slash.SlashPressed = true;
            w.Step(slash);
            w.Step(InputFrame.CreateEmpty(w.Tick));
            WorldView vSlash = w.ToWorldView();
            PuzzleNodeView t1 = FindNode(vSlash, "t1");
            Assert.IsTrue(t1.Active, "Slashing timed lever t1 must activate it.");
            Assert.IsTrue(FindGate(vSlash, "cv-timed").Open, "Active t1 with p3 unpressed must open cv-timed.");

            // Trigger TimeFreeze and verify timer freezes!
            float ratioBeforeFreeze = t1.TimerRatio;
            var freeze = InputFrame.CreateEmpty(w.Tick);
            freeze.Freeze = true;
            w.Step(freeze);
            for (int i = 0; i < 30; i++) w.Step(InputFrame.CreateEmpty(w.Tick));
            WorldView vFrozen = w.ToWorldView();
            Assert.Greater(vFrozen.FreezeTicks, 0, "TimeFreeze must be active.");
            Assert.AreEqual(ratioBeforeFreeze, FindNode(vFrozen, "t1").TimerRatio, 0.01f,
                "TimeFreeze must pause timed lever countdown!");

            // Stepping on trap plate p3 while t1 is active must close cv-timed ("t1&!p3")
            w.Player.Reset(26f * Tile, 16f * Tile - w.Player.H);
            w.Step(InputFrame.CreateEmpty(w.Tick));
            Assert.IsFalse(FindGate(w.ToWorldView(), "cv-timed").Open, "Trap plate p3 must block t1&!p3 gate.");

            // 3. XOR Gate ("p4^lv1"): p4 alone opens it; toggling lv1 while on p4 closes it!
            w.Player.Reset(32.5f * Tile, 16f * Tile - w.Player.H);
            w.Step(InputFrame.CreateEmpty(w.Tick));
            Assert.IsTrue(FindGate(w.ToWorldView(), "cv-xor").Open, "p4 alone must open XOR gate.");

            // Leave p4, slash lv1 -> lv1 alone opens XOR gate!
            w.Player.Reset(32.5f * Tile, 11f * Tile - w.Player.H);
            w.Player.Facing = 1;
            var slash2 = InputFrame.CreateEmpty(w.Tick);
            slash2.SlashPressed = true;
            w.Step(slash2);
            w.Step(InputFrame.CreateEmpty(w.Tick));
            Assert.IsTrue(FindNode(w.ToWorldView(), "lv1").Active);
            Assert.IsTrue(FindGate(w.ToWorldView(), "cv-xor").Open, "lv1 alone must open XOR gate.");

            // Now stand on p4 while lv1 is active -> BOTH active -> XOR closes!
            w.Player.Reset(32.5f * Tile, 16f * Tile - w.Player.H);
            w.Step(InputFrame.CreateEmpty(w.Tick));
            Assert.IsFalse(FindGate(w.ToWorldView(), "cv-xor").Open, "Both p4 and lv1 active must CLOSE XOR gate.");
        }

        [Test]
        public void PrismChamber_DirectSlashIgnored_ParriedBulletActivatesPrism()
        {
            LevelData level = MapLibrary.Build(OldCity.PrismChamber);
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);

            // Direct slash at PrismTarget must NOT activate it (requires parried bullet!)
            w.Player.Reset(24.5f * Tile, 12f * Tile - w.Player.H);
            w.Player.Facing = 1;
            var slash = InputFrame.CreateEmpty(w.Tick);
            slash.SlashPressed = true;
            w.Step(slash);
            Assert.IsFalse(FindNode(w.ToWorldView(), "pr1").Active, "Direct slash must NOT trigger PrismTarget.");
            Assert.IsFalse(FindGate(w.ToWorldView(), "pc-g1").Open);

            // Stand on the row-12 parry ledge at (16.5, 11) facing the turret (-1) to parry its bolt into pr1 (25,11)
            w.Player.Reset(16.5f * Tile, 12f * Tile - w.Player.H);
            w.Player.Facing = -1;
            // Wait until pc-turret fires and parry the approaching bolt through the slit!
            bool activated = false;
            for (int t = 0; t < 480; t++)
            {
                var input = InputFrame.CreateEmpty(w.Tick);
                WorldView cur = w.ToWorldView();
                for (int b = 0; b < cur.Bullets.Count; b++)
                {
                    var bul = cur.Bullets[b];
                    if (bul.Active && bul.Owner == BulletOwner.Enemy && Math.Abs(bul.X - (w.Player.X + w.Player.W * 0.5f)) < 44f)
                    {
                        input.SlashPressed = true;
                        break;
                    }
                }
                w.Step(input);
                if (FindNode(w.ToWorldView(), "pr1").Active)
                {
                    w.Step(InputFrame.CreateEmpty(w.Tick));
                    activated = true;
                    break;
                }
            }
            Assert.IsTrue(activated, "Parried bullet passing through slit must energize PrismTarget pr1.");
            Assert.IsTrue(FindGate(w.ToWorldView(), "pc-g1").Open, "Energized pr1 must open pc-g1.");
        }

        [Test]
        public void ChimeSanctum_RequiresStrictOrder_WrongOrderResets()
        {
            LevelData level = MapLibrary.Build(OldCity.ChimeSanctum);
            var w = new GameWorld(level, GameConstants.DefaultSeed, GameMode.Playing);

            void SlashAt(float tx, float ty)
            {
                w.Player.Reset((tx - 0.5f) * Tile, ty * Tile - w.Player.H);
                w.Player.Facing = 1;
                var f = InputFrame.CreateEmpty(w.Tick);
                f.SlashPressed = true;
                w.Step(f);
                // Clear slash cooldown
                for (int i = 0; i < 24; i++) w.Step(InputFrame.CreateEmpty(w.Tick));
            }

            // Strike Bell II first (wrong order!) -> must stay at 0
            SlashAt(13f, 12f);
            Assert.AreEqual(0, FindNode(w.ToWorldView(), "ch1").ChimeProgress);
            Assert.IsFalse(FindGate(w.ToWorldView(), "cs-seal").Open);

            // Strike Bell I -> Progress = 1
            SlashAt(31f, 19f);
            Assert.AreEqual(1, FindNode(w.ToWorldView(), "ch1").ChimeProgress);

            // Strike Bell III out of order -> Resets to 0!
            SlashAt(32f, 8f);
            Assert.AreEqual(0, FindNode(w.ToWorldView(), "ch1").ChimeProgress);
            Assert.IsFalse(FindNode(w.ToWorldView(), "ch1").Active);

            // Strike strict I -> II -> III -> Unlocks cs-seal permanently!
            SlashAt(31f, 19f);
            Assert.AreEqual(1, FindNode(w.ToWorldView(), "ch1").ChimeProgress);
            SlashAt(13f, 12f);
            Assert.AreEqual(2, FindNode(w.ToWorldView(), "ch2").ChimeProgress);
            SlashAt(32f, 8f);
            Assert.AreEqual(3, FindNode(w.ToWorldView(), "ch3").ChimeProgress);
            Assert.IsTrue(FindGate(w.ToWorldView(), "cs-seal").Open, "Solving I -> II -> III must open cs-seal.");
        }

        private static GateView FindGate(WorldView v, string id)
        {
            for (int i = 0; i < v.Gates.Count; i++)
                if (v.Gates[i].Id == id) return v.Gates[i];
            Assert.Fail("Gate not found: " + id);
            return null;
        }

        private static PuzzleNodeView FindNode(WorldView v, string id)
        {
            for (int i = 0; i < v.PuzzleNodes.Count; i++)
                if (v.PuzzleNodes[i].Id == id) return v.PuzzleNodes[i];
            Assert.Fail("PuzzleNode not found: " + id);
            return null;
        }
    }
}
