using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class DeterminismTests
    {
        private static List<InputFrame> CreateCustomEchoSequence(int ticks = 320)
        {
            List<InputFrame> frames = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);

                // Move right and record an Echo, jump, dash, slash, deploy Echo, then attempt head-bounce
                if (t < 80)
                {
                    f.MoveX = 1f;
                    f.AimX = 1f;
                }
                else if (t < 150)
                {
                    f.MoveX = -1f;
                    f.AimX = -1f;
                }
                else if (t < 240)
                {
                    f.MoveX = 1f;
                    f.AimX = 1f;
                }
                else
                {
                    f.MoveX = 0f;
                    f.AimX = 1f;
                }

                // Start Echo recording at tick 10, spawn at tick 70
                if (t == 10 || t == 70)
                {
                    f.EchoPressed = true;
                }

                // Jumps (including fall-onto-echo timing window after spawn)
                if (t == 24 || t == 96 || t == 160 || t == 210)
                {
                    f.JumpPressed = true;
                }
                if ((t >= 24 && t < 44) ||
                    (t >= 96 && t < 116) ||
                    (t >= 160 && t < 182) ||
                    (t >= 210 && t < 230))
                {
                    f.JumpHeld = true;
                }

                // Dashes
                if (t == 45 || t == 130 || t == 190)
                {
                    f.DashPressed = true;
                }

                // Slashes
                if (t == 35 || t == 110 || t == 175 || t == 250)
                {
                    f.SlashPressed = true;
                }

                frames.Add(f);
            }
            return frames;
        }

        private static ReplayData RecordNinetyTicks(LevelData level)
        {
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            List<InputFrame> showcase = ReplayVerifier.CreateShowcaseReplayInputs(90);
            int idx = 0;
            while (engine.GetWorld().Tick < 90)
            {
                engine.Tick(
                    1.0 / 60.0,
                    tick => idx < showcase.Count ? showcase[idx++] : InputFrame.CreateEmpty(tick));
            }
            return engine.GetRecorder().Finalize(engine.GetWorld().ComputeWorldHash());
        }

        [TestCase("stage-1")]
        [TestCase("stage-4")]
        public void ShowcaseReplayMatchesBitExactAt30_60_144Hz(string stageId)
        {
            LevelData level = BuiltinLevels.GetStageById(stageId);
            Assert.IsNotNull(level);

            List<InputFrame> inputs = ReplayVerifier.CreateShowcaseReplayInputs(360);
            ReplayData replay = new ReplayData
            {
                LevelId = stageId,
                Seed = GameConstants.DefaultSeed,
                Ticks = inputs.Count,
                Inputs = inputs,
                FinalHash = 0u,
                Truncated = false,
            };

            DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(level, replay, DeterminismSource.Showcase);
            Assert.IsTrue(report.Passed);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.IsNull(report.MatchesRecording);
            Assert.IsFalse(report.Truncated);
            Assert.AreEqual(DeterminismSource.Showcase, report.Source);
            Assert.IsNull(report.FirstDivergenceTick);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(360, report.TicksVerified);
            Assert.GreaterOrEqual(report.StepP99Ms, 0.0);
        }

        [TestCase("stage-1")]
        [TestCase("stage-4")]
        public void ScriptedEchoSequenceMatchesBitExactAt30_60_144Hz(string stageId)
        {
            LevelData level = BuiltinLevels.GetStageById(stageId);
            Assert.IsNotNull(level);

            List<InputFrame> inputs = CreateCustomEchoSequence(320);
            ReplayData replay = new ReplayData
            {
                LevelId = stageId,
                Seed = GameConstants.DefaultSeed,
                Ticks = inputs.Count,
                Inputs = inputs,
                FinalHash = 0u,
                Truncated = false,
            };

            DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(level, replay, DeterminismSource.Showcase);
            Assert.IsTrue(report.Passed);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.IsFalse(report.Truncated);
            Assert.IsNull(report.FirstDivergenceTick);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(320, report.TicksVerified);
            Assert.GreaterOrEqual(report.StepP99Ms, 0.0);
        }

        [Test]
        public void TamperedFinalHashZeroWithOmittedDefaultSourceFailsAsRecorded()
        {
            LevelData level = BuiltinLevels.GetStageById("stage-1");
            Assert.IsNotNull(level);

            ReplayData recorded = RecordNinetyTicks(level);
            DeterminismReport validReport = ReplayVerifier.VerifyMultiHzDeterminism(level, recorded, DeterminismSource.Recorded);
            Assert.IsTrue(validReport.Passed);
            Assert.AreEqual(DeterminismSource.Recorded, validReport.Source);
            Assert.IsTrue(validReport.CadenceConsistent);
            Assert.AreEqual(true, validReport.MatchesRecording);
            Assert.IsFalse(validReport.Truncated);

            ReplayData tamperedZero = new ReplayData
            {
                LevelId = recorded.LevelId,
                Seed = recorded.Seed,
                Ticks = recorded.Ticks,
                Inputs = recorded.Inputs,
                FinalHash = 0u,
                Truncated = recorded.Truncated,
            };

            DeterminismReport defaultSourceZeroReport = ReplayVerifier.VerifyMultiHzDeterminism(level, tamperedZero);
            Assert.AreEqual(DeterminismSource.Recorded, defaultSourceZeroReport.Source);
            Assert.IsFalse(defaultSourceZeroReport.Passed);
            Assert.AreEqual(false, defaultSourceZeroReport.MatchesRecording);
            Assert.IsNotNull(defaultSourceZeroReport.Error);
        }

        [Test]
        public void TamperedFinalHashExplicitlyRecordedFails()
        {
            LevelData level = BuiltinLevels.GetStageById("stage-1");
            Assert.IsNotNull(level);

            ReplayData recorded = RecordNinetyTicks(level);
            ReplayData tampered = new ReplayData
            {
                LevelId = recorded.LevelId,
                Seed = recorded.Seed,
                Ticks = recorded.Ticks,
                Inputs = recorded.Inputs,
                FinalHash = recorded.FinalHash ^ 0x1u,
                Truncated = recorded.Truncated,
            };

            DeterminismReport tamperedReport = ReplayVerifier.VerifyMultiHzDeterminism(level, tampered, DeterminismSource.Recorded);
            Assert.IsFalse(tamperedReport.Passed);
            Assert.IsTrue(tamperedReport.CadenceConsistent);
            Assert.AreEqual(false, tamperedReport.MatchesRecording);
            Assert.IsNotNull(tamperedReport.Error);
        }

        [Test]
        public void TruncatedReplayFailsVerification()
        {
            LevelData level = BuiltinLevels.GetStageById("stage-1");
            Assert.IsNotNull(level);

            ReplayData recorded = RecordNinetyTicks(level);
            ReplayData truncatedReplay = new ReplayData
            {
                LevelId = recorded.LevelId,
                Seed = recorded.Seed,
                Ticks = recorded.Ticks,
                Inputs = recorded.Inputs,
                FinalHash = recorded.FinalHash,
                Truncated = true,
            };

            DeterminismReport truncatedReport = ReplayVerifier.VerifyMultiHzDeterminism(level, truncatedReplay, DeterminismSource.Recorded);
            Assert.IsFalse(truncatedReport.Passed);
            Assert.IsTrue(truncatedReport.Truncated);
            Assert.IsNotNull(truncatedReport.Error);
        }

        [Test]
        public void ExecutesExactly120TicksPerSecondAcross30_60_144Hz()
        {
            LevelData level = BuiltinLevels.GetStageById("stage-1");
            Assert.IsNotNull(level);

            int RunOneSecondAtHz(int hz)
            {
                GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
                double dt = 1.0 / hz;
                for (int i = 0; i < hz; i++)
                {
                    engine.Tick(dt, tick => InputFrame.CreateEmpty(tick));
                }
                return engine.GetWorld().Tick;
            }

            Assert.AreEqual(120, RunOneSecondAtHz(30));
            Assert.AreEqual(120, RunOneSecondAtHz(60));
            Assert.AreEqual(120, RunOneSecondAtHz(144));
        }
    }
}
