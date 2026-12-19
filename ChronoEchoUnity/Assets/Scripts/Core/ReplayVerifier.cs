#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace ChronoEcho.Core
{
    /// <summary>
    /// Fixed-tick input replay recorder with hard cap and truncation tracking.
    /// Exact C# port of Astra-audited TypeScript src/game/replay.ts.
    /// </summary>
    public sealed class ReplayRecorder
    {
        private string _levelId = string.Empty;
        private ChallengeModifier _challenge;
        private uint _seed = GameConstants.DefaultSeed;
        private readonly List<InputFrame> _inputs = new List<InputFrame>();
        private bool _truncated;

        public bool Truncated => _truncated;

        public void Reset(string levelId, uint seed = GameConstants.DefaultSeed, ChallengeModifier challenge = ChallengeModifier.Standard)
        {
            _levelId = levelId ?? string.Empty;
            _seed = seed;
            _challenge = challenge;
            _inputs.Clear();
            _truncated = false;
        }

        public void Record(InputFrame input)
        {
            if (_inputs.Count >= ReplayVerifier.MaxReplayTicks)
            {
                _truncated = true;
                return;
            }
            _inputs.Add(CloneInputFrame(input, _inputs.Count));
        }

        public ReplayData Finalize(uint finalHash)
        {
            List<InputFrame> copied = new List<InputFrame>(_inputs.Count);
            for (int i = 0; i < _inputs.Count; i++)
            {
                copied.Add(CloneInputFrame(_inputs[i], i));
            }
            return new ReplayData
            {
                LevelId = _levelId,
                Seed = _seed,
                Challenge = _challenge,
                Ticks = copied.Count,
                Inputs = copied,
                FinalHash = finalHash,
                Truncated = _truncated,
            };
        }

        public bool IsTruncated()
        {
            return _truncated;
        }

        public IReadOnlyList<InputFrame> GetInputs()
        {
            return _inputs;
        }

        public int GetTicks()
        {
            return _inputs.Count;
        }

        public string GetLevelId()
        {
            return _levelId;
        }

        public uint GetSeed()
        {
            return _seed;
        }

        private static InputFrame CloneInputFrame(InputFrame input, int tickOverride)
        {
            return new InputFrame
            {
                Tick = tickOverride,
                MoveX = input.MoveX,
                MoveY = input.MoveY,
                JumpHeld = input.JumpHeld,
                JumpPressed = input.JumpPressed,
                DashPressed = input.DashPressed,
                SlashPressed = input.SlashPressed,
                EchoPressed = input.EchoPressed,
                CancelEcho = input.CancelEcho,
                Freeze = input.Freeze,
                RetryCheckpoint = input.RetryCheckpoint,
                AttackHeld = input.AttackHeld,
                AimX = input.AimX,
                AimY = input.AimY,
            };
        }
    }

    /// <summary>
    /// Multi-Hz (30/60/144Hz) determinism verifier and showcase input generator.
    /// Exact C# port of Astra-audited TypeScript src/game/replay.ts.
    /// </summary>
    public static class ReplayVerifier
    {
        public const int MaxReplayTicks = 36000;

        private struct CadenceRunResult
        {
            public uint[] Hashes;
            public uint FinalHash;
            public double StepP99Ms;
        }

        /// <summary>
        /// Generates a deterministic showcase input sequence exercising run, jump,
        /// wall/air movement, dash, slash, and Chrono-Echo record/playback.
        /// </summary>
        public static List<InputFrame> CreateShowcaseReplayInputs(int ticks = 360)
        {
            int count = Math.Max(1, Math.Min(MaxReplayTicks, ticks));
            List<InputFrame> frames = new List<InputFrame>(count);
            for (int t = 0; t < count; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                // Run right, jump, record echo, dash, slash, deploy echo, backtrack & slash
                if (t < 120)
                {
                    f.MoveX = 1f;
                    f.AimX = 1f;
                    f.AimY = 0f;
                }
                else if (t < 210)
                {
                    f.MoveX = 1f;
                    f.AimX = 1f;
                    f.AimY = -0.25f;
                }
                else if (t < 270)
                {
                    f.MoveX = -1f;
                    f.AimX = -1f;
                    f.AimY = 0f;
                }
                else
                {
                    f.MoveX = 1f;
                    f.AimX = 1f;
                    f.AimY = 0f;
                }

                // Echo record start at tick 18, deploy at tick 150
                if (t == 18 || t == 150)
                {
                    f.EchoPressed = true;
                }

                // Jumps with held arc
                if (t == 36 || t == 120 || t == 210 || t == 290)
                {
                    f.JumpPressed = true;
                }
                if ((t >= 36 && t < 58) ||
                    (t >= 120 && t < 142) ||
                    (t >= 210 && t < 232) ||
                    (t >= 290 && t < 312))
                {
                    f.JumpHeld = true;
                }

                // Dashes
                if (t == 75 || t == 185 || t == 320)
                {
                    f.DashPressed = true;
                }

                // Slashes (including parry-capable swings)
                if (t == 60 || t == 105 || t == 168 || t == 245 || t == 335)
                {
                    f.SlashPressed = true;
                }

                frames.Add(f);
            }
            return frames;
        }

        public static DeterminismReport VerifyMultiHzDeterminism(
            LevelData level,
            ReplayData replay,
            DeterminismSource source = DeterminismSource.Recorded)
        {
            string levelId = !string.IsNullOrEmpty(replay.LevelId) ? replay.LevelId : level.Id;
            IReadOnlyList<InputFrame> inputs = replay.Inputs ?? (IReadOnlyList<InputFrame>)Array.Empty<InputFrame>();
            int totalTicks = inputs.Count;
            DeterminismSource resolvedSource = source;
            bool truncated = replay.Truncated || replay.Ticks > totalTicks;

            if (totalTicks == 0)
            {
                return new DeterminismReport
                {
                    Passed = false,
                    LevelId = levelId,
                    TicksVerified = 0,
                    FirstDivergenceTick = null,
                    Hashes = new DeterminismHashes
                    {
                        Hz30 = "0x00000000",
                        Hz60 = "0x00000000",
                        Hz144 = "0x00000000",
                    },
                    StepP99Ms = 0.0,
                    CadenceConsistent = false,
                    MatchesRecording = resolvedSource == DeterminismSource.Recorded ? (bool?)false : null,
                    Truncated = truncated,
                    Source = resolvedSource,
                    Error = "Replay has 0 recorded input ticks.",
                };
            }

            uint seed = replay.Seed;
            CadenceRunResult run30 = RunCadencePass(level, seed, replay.Challenge, inputs, 1.0 / 30.0, false);
            CadenceRunResult run60 = RunCadencePass(level, seed, replay.Challenge, inputs, 1.0 / 60.0, true);
            CadenceRunResult run144 = RunCadencePass(level, seed, replay.Challenge, inputs, 1.0 / 144.0, false);

            int? firstDivergenceTick = null;
            for (int i = 0; i < totalTicks; i++)
            {
                uint h30 = run30.Hashes[i];
                uint h60 = run60.Hashes[i];
                uint h144 = run144.Hashes[i];
                if (h30 != h60 || h60 != h144)
                {
                    firstDivergenceTick = i;
                    break;
                }
            }

            bool cadenceConsistent = !firstDivergenceTick.HasValue;
            uint expectedHash = replay.FinalHash;
            bool? matchesRecording = resolvedSource == DeterminismSource.Recorded
                ? (bool?)(cadenceConsistent &&
                          run30.FinalHash == expectedHash &&
                          run60.FinalHash == expectedHash &&
                          run144.FinalHash == expectedHash)
                : null;

            bool passed = cadenceConsistent && matchesRecording != false && !truncated;

            string? error = null;
            if (!cadenceConsistent)
            {
                error = "Multi-Hz divergence detected at tick " +
                        firstDivergenceTick!.Value.ToString(CultureInfo.InvariantCulture) + ".";
            }
            else if (matchesRecording == false)
            {
                error = "Verified final hash " + FormatHex(run60.FinalHash) +
                        " does not match recorded hash " + FormatHex(expectedHash) + ".";
            }
            else if (truncated)
            {
                error = "Replay recording was truncated at " +
                        MaxReplayTicks.ToString(CultureInfo.InvariantCulture) + " ticks.";
            }

            return new DeterminismReport
            {
                Passed = passed,
                LevelId = levelId,
                TicksVerified = totalTicks,
                FirstDivergenceTick = firstDivergenceTick,
                Hashes = new DeterminismHashes
                {
                    Hz30 = FormatHex(run30.FinalHash),
                    Hz60 = FormatHex(run60.FinalHash),
                    Hz144 = FormatHex(run144.FinalHash),
                },
                StepP99Ms = Math.Round(run60.StepP99Ms, 4),
                CadenceConsistent = cadenceConsistent,
                MatchesRecording = matchesRecording,
                Truncated = truncated,
                Source = resolvedSource,
                Error = error,
            };
        }

        private static CadenceRunResult RunCadencePass(
            LevelData level,
            uint seed,
            ChallengeModifier challenge,
            IReadOnlyList<InputFrame> inputs,
            double frameDt,
            bool measureTimings)
        {
            int totalTicks = inputs.Count;
            GameWorld world = new GameWorld(level, seed, GameMode.Playing, challenge);
            uint[] hashes = new uint[totalTicks];
            double[]? timings = measureTimings ? new double[totalTicks] : null;
            double ticksToMs = 1000.0 / Stopwatch.Frequency;

            double accumulator = 0.0;
            int tickIndex = 0;
            int guardFrames = 0;
            int maxFrames = totalTicks * 12 + 1024;
            double maxRemainder = GameConstants.MaxSubsteps * GameConstants.FixedDt;

            while (tickIndex < totalTicks && guardFrames < maxFrames)
            {
                guardFrames++;
                accumulator += frameDt * (challenge == ChallengeModifier.Turbo ? 1.25 : 1.0);
                int substeps = 0;

                while (accumulator + GameConstants.FixedStepEps >= GameConstants.FixedDt &&
                       tickIndex < totalTicks &&
                       substeps < GameConstants.MaxSubsteps)
                {
                    InputFrame input = inputs[tickIndex];
                    if (timings != null)
                    {
                        long t0 = Stopwatch.GetTimestamp();
                        world.Step(input);
                        long dtTicks = Stopwatch.GetTimestamp() - t0;
                        timings[tickIndex] = dtTicks > 0 ? dtTicks * ticksToMs : 0.0;
                    }
                    else
                    {
                        world.Step(input);
                    }
                    hashes[tickIndex] = world.ComputeWorldHash();
                    tickIndex++;
                    substeps++;
                    accumulator -= GameConstants.FixedDt;
                    if (accumulator < 0.0)
                    {
                        accumulator = 0.0;
                    }
                }

                if (accumulator > maxRemainder)
                {
                    accumulator = maxRemainder;
                }
            }

            double stepP99Ms = 0.0;
            if (timings != null && totalTicks > 0)
            {
                Array.Sort(timings);
                int p99Idx = Math.Min(timings.Length - 1, Math.Max(0, (int)Math.Floor((timings.Length - 1) * 0.99)));
                stepP99Ms = timings[p99Idx];
            }

            uint finalHash = totalTicks > 0 ? hashes[totalTicks - 1] : world.ComputeWorldHash();

            return new CadenceRunResult
            {
                Hashes = hashes,
                FinalHash = finalHash,
                StepP99Ms = stepP99Ms,
            };
        }

        private static string FormatHex(uint hash)
        {
            return "0x" + Fnv1aHasher.ToHexHash(hash);
        }
    }
}
