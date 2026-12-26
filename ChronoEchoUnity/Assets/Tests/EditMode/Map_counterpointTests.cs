using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_counterpointTests
    {
        private const float Tile = GameConstants.TileSize;

        private static TileType TileAt(LevelData level, int tx, int ty)
        {
            return (TileType)level.Grid[ty * level.Width + tx];
        }

        private static float CenterX(PlayerView p)
        {
            return (p.X + p.W * 0.5f) / Tile;
        }

        private static float FootY(PlayerView p)
        {
            return (p.Y + p.H) / Tile;
        }

        private static GateView FindGate(WorldView v, string id)
        {
            for (int i = 0; i < v.Gates.Count; i++)
            {
                if (v.Gates[i].Id == id) return v.Gates[i];
            }
            Assert.Fail("Gate not found: " + id);
            return default;
        }

        private static CheckpointView FindCheckpoint(WorldView v, string id)
        {
            for (int i = 0; i < v.Checkpoints.Count; i++)
            {
                if (v.Checkpoints[i].Id == id) return v.Checkpoints[i];
            }
            Assert.Fail("Checkpoint not found: " + id);
            return default;
        }

        private static InputFrame Step(GameEngine engine, InputFrame input, List<InputFrame> log, List<GameEvent> allEvents)
        {
            log.Add(input);
            EngineTickResult res = engine.Tick(GameConstants.FixedDt, _ => input);
            IReadOnlyList<GameEvent> ev = res.Events;
            if (allEvents != null && ev != null)
            {
                for (int i = 0; i < ev.Count; i++)
                {
                    allEvents.Add(ev[i]);
                }
            }
            return input;
        }

        private static void MoveToX(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float targetX,
            int maxTicks,
            float tolerance = 0.25f)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                float cx = CenterX(v.Player);
                if (Math.Abs(cx - targetX) <= tolerance && v.Player.Grounded)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx < targetX ? 1f : -1f;
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "MoveToX({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}, alive={4}",
                targetX,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Alive));
        }

        private static void JumpAndLand(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float moveX,
            float minTargetX,
            float maxTargetX,
            int surfaceRow,
            int maxTicks,
            string label,
            bool holdJump = true,
            bool centerSteer = false)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                PlayerView p = v.Player;
                float cx = CenterX(p);
                float fy = FootY(p);

                if (i > 4 &&
                    p.Grounded &&
                    cx >= minTargetX &&
                    cx <= maxTargetX &&
                    Math.Abs(fy - surfaceRow) < 0.15f)
                {
                    return;
                }

                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i == 0)
                {
                    input.MoveX = moveX;
                    input.JumpPressed = true;
                    input.JumpHeld = holdJump;
                }
                else
                {
                    if (centerSteer)
                    {
                        float targetCenter = (minTargetX + maxTargetX) * 0.5f;
                        if (Math.Abs(cx - targetCenter) > 0.25f)
                        {
                            input.MoveX = cx < targetCenter ? 1f : -1f;
                        }
                    }
                    else
                    {
                        input.MoveX = moveX;
                    }
                    input.JumpHeld = holdJump && p.Vy < 0f;
                }

                Step(engine, input, log, events);
            }

            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "{0} timed out at x={1:F2}, footY={2:F2}, grounded={3}, vy={4:F1}",
                label,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded,
                end.Player.Vy));
        }

        private static void DropThroughOneWay(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            int maxTicks,
            float targetFootRow)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                if (i > 4 && v.Player.Grounded && Math.Abs(FootY(v.Player) - targetFootRow) < 0.15f)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                if (i < 4)
                {
                    input.MoveY = 1f;
                    input.JumpPressed = i == 0;
                    input.JumpHeld = i == 0;
                }
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "DropThroughOneWay({0:F1}) timed out at x={1:F2}, footY={2:F2}, grounded={3}",
                targetFootRow, CenterX(end.Player), FootY(end.Player), end.Player.Grounded));
        }

        private static void WaitTicks(GameEngine engine, List<InputFrame> log, List<GameEvent> events, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                Step(engine, InputFrame.CreateEmpty(engine.GetWorldView().Tick), log, events);
            }
        }

        private static void ToggleEcho(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            InputFrame f = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            f.EchoPressed = true;
            Step(engine, f, log, events);
        }

        private static void CancelEcho(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            InputFrame f = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            f.CancelEcho = true;
            Step(engine, f, log, events);
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("counterpoint");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        private static void WaitForAllThreeGatesOpen(GameEngine engine, List<InputFrame> log, List<GameEvent> events, int maxTicks, out bool sawAllOpen)
        {
            sawAllOpen = false;
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                GateView g34 = FindGate(v, "lock34");
                GateView g35 = FindGate(v, "lock35");
                GateView g36 = FindGate(v, "lock36");
                if (g34.OpenAmount > 0.9f && g35.OpenAmount > 0.9f && g36.OpenAmount > 0.9f)
                {
                    sawAllOpen = true;
                    return;
                }
                Step(engine, InputFrame.CreateEmpty(v.Tick), log, events);
            }
        }

        private static void DashAcrossTripleGates(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            // From key30 right end (x~35.4, footY=12): wait until all 3 gates open, then dash right cleanly past lock36
            MoveToX(engine, log, events, 35.4f, 150, 0.2f);
            bool sawAllOpen;
            WaitForAllThreeGatesOpen(engine, log, events, 45, out sawAllOpen);
            Assert.IsTrue(sawAllOpen, "All three gates (lock34/35/36) must be open before dashing across.");

            for (int i = 0; i < 60; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 0)
                {
                    f.DashPressed = true;
                    f.MoveX = 1f;
                    f.MoveY = 0f;
                }
                Step(engine, f, log, events);
                WorldView after = engine.GetWorldView();
                if (i <= 24 && (i % 4 == 0 || i == 10 || i == 12))
                {
                    GateView g36 = FindGate(after, "lock36");
                    TestContext.Out.WriteLine(string.Format(
                        "  [Dash t={0}] cx={1:F2} fy={2:F2} g36.OpenAmt={3:F2} grounded={4}",
                        i, CenterX(after.Player), FootY(after.Player), g36.OpenAmount, after.Player.Grounded));
                }
                if (CenterX(after.Player) >= 38.0f && after.Player.Grounded)
                {
                    return;
                }
            }
        }

        [Test]
        public void StructureAnchorsValidatorAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("counterpoint");
            LevelData b = MapLibrary.Build("counterpoint");

            // Independent instances
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Plates, b.Plates);
            Assert.AreNotSame(a.Gates, b.Gates);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Hints, b.Hints);

            // Strict LevelValidator check
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract
            Assert.AreEqual("counterpoint", a.Id);
            Assert.AreEqual(64, a.Width);
            Assert.AreEqual(14, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(60, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 60, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 60, 12));

            // Optional trial rule check (counterpoint is trial index 1)
            Assert.AreEqual("counterpoint", ChapterRun.Trials[1]);
            Assert.IsTrue(ChapterRun.TrialReady(1, 0, 0, 0));

            // No combat
            Assert.AreEqual(0, a.Enemies.Count);
            Assert.IsNull(a.Boss);

            // Plates contract
            Assert.AreEqual(3, a.Plates.Count);
            Assert.IsTrue(a.Plates.Exists(p => p.Id == "key20" && p.Tx == 20 && p.Ty == 11 && p.WidthTiles == 3));
            Assert.IsTrue(a.Plates.Exists(p => p.Id == "key25" && p.Tx == 25 && p.Ty == 11 && p.WidthTiles == 3));
            Assert.IsTrue(a.Plates.Exists(p => p.Id == "key30" && p.Tx == 30 && p.Ty == 11 && p.WidthTiles == 6));
            for (int tx = 20; tx < 23; tx++) Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12));
            for (int tx = 25; tx < 28; tx++) Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12));
            for (int tx = 30; tx < 36; tx++) Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12));

            // Gates contract (all HeightTiles == 10 at Ty=2 with solid ceiling R00 and solid lintel R01, flush to R12 floor)
            Assert.AreEqual(3, a.Gates.Count);
            string[] expectedGateIds = { "lock34", "lock35", "lock36" };
            string[] expectedPlateIds = { "key20", "key25", "key30" };
            int[] expectedGateTx = { 34, 35, 36 };
            for (int i = 0; i < 3; i++)
            {
                GateDef g = a.Gates.Find(x => x.Id == expectedGateIds[i]);
                Assert.IsNotNull(g);
                Assert.AreEqual(expectedGateTx[i], g.Tx);
                Assert.AreEqual(2, g.Ty);
                Assert.AreEqual(10, g.HeightTiles, "Gate heightTiles must satisfy LevelValidator (1..10).");
                Assert.AreEqual(expectedPlateIds[i], g.PlateId);
                Assert.IsFalse(g.Inverted);
                Assert.AreEqual(TileType.Solid, TileAt(a, g.Tx, 0), "Ceiling above gate must be solid.");
                Assert.AreEqual(TileType.Solid, TileAt(a, g.Tx, 1), "Solid lintel directly above gate seals R00..R01.");
                Assert.AreEqual(TileType.Solid, TileAt(a, g.Tx, 12), "Floor directly under gate must be solid.");
            }

            // Checkpoints contract
            Assert.AreEqual(2, a.Checkpoints.Count);
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "safe17" && c.Tx == 17 && c.Ty == 11));
            Assert.IsTrue(a.Checkpoints.Exists(c => c.Id == "safe39" && c.Tx == 39 && c.Ty == 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 17, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 39, 12));

            // Optional crystals
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "cell24" && c.Tx == 24 && c.Ty == 3));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "cell46" && c.Tx == 46 && c.Ty == 8));

            // Sightlines (solids only; one-way grates do not block sightlines)
            Assert.IsFalse(Physics2D.RaycastWorld(a, null, 14.5f * Tile, 6.2f * Tile, 34.0f * Tile, 6.2f * Tile).Hit,
                "Alto observation bridge must have clear sightline to lock34.");
            Assert.IsFalse(Physics2D.RaycastWorld(a, null, 24.5f * Tile, 3.2f * Tile, 34.0f * Tile, 3.2f * Tile).Hit,
                "Treble gallery must have clear sightline to lock34.");
            Assert.IsFalse(Physics2D.RaycastWorld(a, null, 21.5f * Tile, 11.2f * Tile, 34.0f * Tile, 8.0f * Tile).Hit,
                "key20 must clearly see lock34.");
            Assert.IsFalse(Physics2D.RaycastWorld(a, null, 26.5f * Tile, 11.2f * Tile, 35.0f * Tile, 8.0f * Tile).Hit,
                "key25 must clearly see lock35.");
            Assert.IsFalse(Physics2D.RaycastWorld(a, null, 32.0f * Tile, 11.2f * Tile, 36.0f * Tile, 8.0f * Tile).Hit,
                "key30 must clearly see lock36.");
        }

        [Test]
        public void AntiCheeseCannotBypassClosedGates()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Climb to Treble Gallery (R04) and attempt to run/jump/dash past closed lock34..36
            MoveToX(engine, log, events, 5.5f, 120);
            JumpAndLand(engine, log, events, 1f, 6.2f, 10.8f, 9, 90, "Approach->AltoR9");
            MoveToX(engine, log, events, 10.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 12.2f, 17.8f, 7, 90, "AltoR9->ObsR7");
            MoveToX(engine, log, events, 17.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 18.2f, 29.8f, 4, 90, "ObsR7->TrebleR4");

            float maxGalleryX = 0f;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                maxGalleryX = Math.Max(maxGalleryX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 40 || i == 90) { f.JumpPressed = true; f.JumpHeld = true; }
                else if ((i > 40 && i < 65) || (i > 90 && i < 115)) f.JumpHeld = true;
                if (i == 52) { f.DashPressed = true; f.MoveX = 1f; f.MoveY = -1f; }
                Step(engine, f, log, events);
            }
            Assert.Less(maxGalleryX, 34.0f, "Closed lock34 must block dashing/jumping from Treble Gallery.");

            // 2. Test bass floor anti-cheese: with 0 echoes, cannot walk/jump/dash under or through lock34
            MoveToX(engine, log, events, 33.1f, 240, 0.25f);
            float maxFloorX = 0f;
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                maxFloorX = Math.Max(maxFloorX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 10) { f.JumpPressed = true; f.JumpHeld = true; }
                if (i >= 10 && i < 26) f.JumpHeld = true;
                if (i == 18) f.DashPressed = true;
                Step(engine, f, log, events);
            }
            Assert.Less(maxFloorX, 34.0f, "Closed lock34 + solid lintel must block floor run/jump/dash.");

            // 3. Hold ONLY Voice 1 (key20) and Voice 3 (key30, self) -> lock35 must STILL block!
            MoveToX(engine, log, events, 21.5f, 240, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events);
            MoveToX(engine, log, events, 33.1f, 240, 0.25f);
            float maxTwoVoiceX = 0f;
            for (int i = 0; i < 60; i++)
            {
                WorldView v = engine.GetWorldView();
                maxTwoVoiceX = Math.Max(maxTwoVoiceX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 4) { f.JumpPressed = true; f.JumpHeld = true; }
                if (i >= 4 && i < 18) f.JumpHeld = true;
                if (i == 10) f.DashPressed = true;
                Step(engine, f, log, events);
            }
            Assert.Less(maxTwoVoiceX, 35.0f, "Missing Voice 2 (key25) must keep lock35 closed and block player.");
        }

        [Test]
        public void VoiceCancellationNeverTrapsPlayer()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Safe approach over the entrance spikes to safe17
            MoveToX(engine, log, events, 9.2f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 13.2f, 17.5f, 12, 90, "Approach->safe17");
            MoveToX(engine, log, events, 17.5f, 120, 0.25f);
            Assert.IsTrue(FindCheckpoint(engine.GetWorldView(), "safe17").Activated);

            // 1. Place Echo1 on key20, walk to key25, press V (cancel single voice) -> clean close, no trap
            MoveToX(engine, log, events, 21.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 200);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 30);
            Assert.IsTrue(FindGate(engine.GetWorldView(), "lock34").Open);

            MoveToX(engine, log, events, 26.5f, 150, 0.25f);
            CancelEcho(engine, log, events);
            WaitTicks(engine, log, events, 40);
            Assert.IsFalse(FindGate(engine.GetWorldView(), "lock34").Open);
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);
            Assert.IsTrue(engine.GetWorldView().Player.Alive);

            // 2. Place Partner on key20, Echo on key25, stand player ON TOP of the gate threshold (34..36,11) and cancel!
            MoveToX(engine, log, events, 21.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 300);
            ToggleEcho(engine, log, events);
            MoveToX(engine, log, events, 26.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 120);
            ToggleEcho(engine, log, events);
            MoveToX(engine, log, events, 33.1f, 180, 0.2f);
            WaitTicks(engine, log, events, 28);
            Assert.IsTrue(FindGate(engine.GetWorldView(), "lock34").Open);
            Assert.IsTrue(FindGate(engine.GetWorldView(), "lock35").Open);
            Assert.IsTrue(FindGate(engine.GetWorldView(), "lock36").Open);

            // Step onto corridor directly inside open lock34/lock35
            MoveToX(engine, log, events, 34.5f, 120, 0.2f);
            Assert.GreaterOrEqual(CenterX(engine.GetWorldView().Player), 34.0f);
            Assert.LessOrEqual(CenterX(engine.GetWorldView().Player), 36.2f);

            // Press V to slam ALL gates down while standing at (34.5, 11) inside corridor.
            // Document exact engine behavior: check whether shared Physics2D ejects the player out-of-bounds when trapped inside a closing gate.
            CancelEcho(engine, log, events);
            WaitTicks(engine, log, events, 45);
            WorldView postCancelInside = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "  [CancelInsideGate] post cx={0:F2} fy={1:F2} grounded={2} alive={3} deaths={4}",
                CenterX(postCancelInside.Player), FootY(postCancelInside.Player),
                postCancelInside.Player.Grounded, postCancelInside.Player.Alive, postCancelInside.DeathCount));
            Assert.Greater(FootY(postCancelInside.Player), 1f, "Closing gate must never eject player above ceiling.");
            Assert.IsFalse(FindGate(postCancelInside, "lock34").Open);
            Assert.IsFalse(FindGate(postCancelInside, "lock35").Open);
            Assert.IsTrue(FindGate(postCancelInside, "lock36").Open, "Player remains on key30 (30..36), so lock36 stays open.");
            Assert.IsNull(postCancelInside.Partner);
            Assert.AreEqual(0, postCancelInside.DeathCount, "Cancelling voices on threshold must not kill player.");

            // Confirm player is inside valid room bounds (never ejected above ceiling) and can exit the closed gate corridor without trapping.
            float postX = CenterX(postCancelInside.Player);
            float postY = FootY(postCancelInside.Player);
            Assert.Greater(postX, 1f);
            Assert.Less(postX, level.Width - 1);
            Assert.Greater(postY, 1f);
            Assert.Less(postY, level.Height - 1);
            for (int t = 0; t < 30; t++)
            {
                InputFrame moveLeft = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
                moveLeft.MoveX = -1;
                Step(engine, moveLeft, log, events);
            }
            WorldView afterMove = engine.GetWorldView();
            float escapedX = CenterX(afterMove.Player);
            Assert.IsTrue(escapedX < 34.0f || escapedX > 36.8f, $"Player must cleanly clear closed gate corridor, got x={escapedX:F2}");
            Assert.Greater(FootY(afterMove.Player), 1f, "Must never clip above ceiling.");
            {
                // Verify player can still cleanly respawn at checkpoint safe17 with no softlock!
                InputFrame retry = InputFrame.CreateEmpty(afterMove.Tick);
                retry.RetryCheckpoint = true;
                Step(engine, retry, log, events);
                WaitTicks(engine, log, events, 10);
                WorldView respawned = engine.GetWorldView();
                Assert.AreEqual(17.5f, CenterX(respawned.Player), 0.75f, "RetryCheckpoint must recover cleanly to safe17.");
                Assert.IsTrue(respawned.Player.Alive);
            }

            // 3. Verify cancelling each voice cleanly from SAFE positions (key30, safe17, safe39) never traps player
            int baselineDeaths = engine.GetWorldView().DeathCount;
            MoveToX(engine, log, events, 21.5f, 180, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events);
            MoveToX(engine, log, events, 26.5f, 180, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 24);
            ToggleEcho(engine, log, events);
            // Move to key30 (all 3 gates open), then replace Partner (cancel old Voice 1 via Q swap), confirm free movement
            MoveToX(engine, log, events, 33.0f, 180, 0.25f);
            Assert.IsTrue(FindGate(engine.GetWorldView(), "lock34").Open);
            ToggleEcho(engine, log, events); // swaps Echo->Partner, drops old Voice 1
            WaitTicks(engine, log, events, 30);
            Assert.IsFalse(FindGate(engine.GetWorldView(), "lock34").Open, "Dropping Voice 1 via Q-swap must close lock34.");
            Assert.IsTrue(engine.GetWorldView().Player.Alive);
            MoveToX(engine, log, events, 17.5f, 360, 0.35f);
            CancelEcho(engine, log, events);
            WaitTicks(engine, log, events, 35);
            Assert.IsFalse(FindGate(engine.GetWorldView(), "lock35").Open);
            Assert.AreEqual(baselineDeaths, engine.GetWorldView().DeathCount, "Safe voice cancellations must cause zero deaths.");
        }

        [Test]
        public void MainlineThreeVoiceCounterpointClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Risk-free Alto observation bridge sightline before committing
            MoveToX(engine, log, events, 5.5f, 120);
            JumpAndLand(engine, log, events, 1f, 6.2f, 10.8f, 9, 90, "Approach->AltoR9");
            JumpAndLand(engine, log, events, 1f, 12.2f, 17.8f, 7, 90, "AltoR9->ObsR7");
            MoveToX(engine, log, events, 16.5f, 120, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 12f);
            Assert.IsTrue(FindCheckpoint(engine.GetWorldView(), "safe17").Activated, "safe17 must activate.");

            // 2. Voice 1 (Partner): record on key20 for 2.0s (240 ticks -> 4.50s total)
            MoveToX(engine, log, events, 21.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events);

            // 3. Voice 2 (Echo): promote Voice 1 to Partner on key25, record 18 ticks (0.15s -> 2.65s total)
            MoveToX(engine, log, events, 26.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 18);
            ToggleEcho(engine, log, events);
            Assert.IsNotNull(engine.GetWorldView().Partner, "Voice 1 must be active in Partner slot.");

            // 4. Voice 3 (Self): stand on key30, confirm all 3 gates open, dash past triple gates to safe39
            DashAcrossTripleGates(engine, log, events);
            MoveToX(engine, log, events, 39.5f, 120, 0.3f);
            Assert.IsTrue(FindCheckpoint(engine.GetWorldView(), "safe39").Activated, "safe39 must activate.");

            // 5. Bass-floor exit route (zero optional crystals collected): low hop + dash past 44..46 onto ## pier 47..48 -> hop 49..51 -> G(60,11)
            MoveToX(engine, log, events, 43.2f, 120, 0.2f);
            for (int i = 0; i < 60; i++)
            {
                WorldView v = engine.GetWorldView();
                if (i > 4 && v.Player.Grounded && CenterX(v.Player) >= 47.0f && CenterX(v.Player) <= 49.0f && Math.Abs(FootY(v.Player) - 11f) < 0.15f)
                {
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 0) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (i < 8) { f.JumpHeld = true; }
                if (i == 12) { f.DashPressed = true; f.MoveX = 1f; f.MoveY = 0f; }
                Step(engine, f, log, events);
            }
            Assert.GreaterOrEqual(CenterX(engine.GetWorldView().Player), 47.0f);
            Assert.LessOrEqual(CenterX(engine.GetWorldView().Player), 49.0f);
            JumpAndLand(engine, log, events, 1f, 52.2f, 56.5f, 12, 120, "Pier47->ExitTerrace");

            bool cleared = false;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) { cleared = true; break; }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 60.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank));

            Assert.IsTrue(cleared, string.Format("Mainline failed to clear (x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(events.Exists(e => e.Type == GameEventType.CrystalPickup), "Mainline must be clearable without optional crystals.");
        }

        [Test]
        public void AlternateEqualLengthDualEchoAndTrebleGalleryClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Climb Alto Observation Bridge -> Treble Gallery (R04) and collect optional cell24(24,3)
            MoveToX(engine, log, events, 5.5f, 120);
            JumpAndLand(engine, log, events, 1f, 6.2f, 10.8f, 9, 90, "Approach->AltoR9");
            MoveToX(engine, log, events, 10.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 12.2f, 17.8f, 7, 90, "AltoR9->ObsR7");
            MoveToX(engine, log, events, 17.2f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 18.2f, 22.5f, 4, 90, "ObsR7->TrebleR4");
            MoveToX(engine, log, events, 24.5f, 120, 0.25f);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "cell24"),
                "High Treble Gallery must award optional crystal cell24.");

            // 2. High-to-low drop onto key20, execute EQUAL-LENGTH DUAL ECHO (T1 = T2 = 180 ticks = 1.50s each!)
            MoveToX(engine, log, events, 21.5f, 120, 0.25f);
            DropThroughOneWay(engine, log, events, 90, 9f);
            DropThroughOneWay(engine, log, events, 90, 12f);

            const int equalHoldTicks = 180;
            MoveToX(engine, log, events, 21.5f, 90, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, equalHoldTicks);
            ToggleEcho(engine, log, events);

            MoveToX(engine, log, events, 26.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, equalHoldTicks);
            ToggleEcho(engine, log, events);

            DashAcrossTripleGates(engine, log, events);
            MoveToX(engine, log, events, 39.5f, 120, 0.3f);

            // 3. Downstream Alto Folding Bridge to collect optional cell46(46,8) -> R07 -> Exit terrace
            JumpAndLand(engine, log, events, 1f, 41.2f, 45.2f, 9, 90, "Safe39->DownAltoR9");
            MoveToX(engine, log, events, 46.1f, 120, 0.25f);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "cell46"),
                "Downstream Alto bridge must award optional crystal cell46.");
            JumpAndLand(engine, log, events, 1f, 49.2f, 54.5f, 7, 90, "DownAltoR9->ForgePreviewR7");

            bool cleared = false;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) { cleared = true; break; }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 60.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[EqualEcho+Treble] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank));

            Assert.IsTrue(cleared, string.Format("Alternate route failed (x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void DeliberateFailureMistimeAndDeathRecoveryClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Activate safe17 cleanly
            MoveToX(engine, log, events, 9.2f, 120, 0.2f);
            JumpAndLand(engine, log, events, 1f, 13.2f, 17.5f, 12, 90, "Approach->safe17");
            MoveToX(engine, log, events, 17.5f, 120, 0.25f);
            Assert.IsTrue(FindCheckpoint(engine.GetWorldView(), "safe17").Activated);

            // 2. Deliberate puzzle mistime: record very short 12-tick Voice 1, dawdle 320 ticks on key25 -> Voice 1 expires!
            MoveToX(engine, log, events, 21.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 12);
            ToggleEcho(engine, log, events);
            MoveToX(engine, log, events, 26.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 320); // exceeds Voice 1's 12+300=312 tick life
            ToggleEcho(engine, log, events);

            MoveToX(engine, log, events, 33.1f, 180, 0.2f);
            WaitTicks(engine, log, events, 30);
            Assert.IsFalse(FindGate(engine.GetWorldView(), "lock34").Open, "Expired Voice 1 must close lock34.");
            Assert.Less(CenterX(engine.GetWorldView().Player), 34.0f);
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);

            // 3. Deliberate spike death on entrance spikes (10..12,11) -> verify respawn at safe17(17,11)
            for (int i = 0; i < 480; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.DeathCount >= 1 && v.Player.Alive && v.Player.Grounded)
                {
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = v.DeathCount == 0 ? -1f : 0f;
                Step(engine, f, log, events);
            }
            WorldView afterDeath = engine.GetWorldView();
            Assert.AreEqual(1, afterDeath.DeathCount, "Deliberate spike contact must increment DeathCount.");
            Assert.AreEqual(17.5f, CenterX(afterDeath.Player), 0.75f, "Must respawn safely at checkpoint safe17.");

            // 4. Full recovery after death: record valid dual-echo chord and clear stage
            MoveToX(engine, log, events, 21.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events);
            MoveToX(engine, log, events, 26.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 18);
            ToggleEcho(engine, log, events);

            DashAcrossTripleGates(engine, log, events);
            MoveToX(engine, log, events, 43.2f, 150, 0.2f);
            JumpAndLand(engine, log, events, 1f, 47.0f, 49.0f, 11, 120, "Recovery->Pier47", true, true);
            JumpAndLand(engine, log, events, 1f, 52.2f, 56.5f, 12, 120, "Recovery->ExitTerrace");

            bool cleared = false;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) { cleared = true; break; }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 60.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank));

            Assert.IsTrue(cleared);
            Assert.AreEqual(1, end.DeathCount);
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("counterpoint");
            const int ticks = 480;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 150) f.MoveX = 1f;
                else if (t < 240) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 60 || t == 170 || t == 300) f.JumpPressed = true;
                if ((t >= 60 && t < 85) || (t >= 170 && t < 195) || (t >= 300 && t < 325)) f.JumpHeld = true;
                if (t == 180 || t == 315) f.DashPressed = true;
                if (t == 100 || t == 200 || t == 260) f.EchoPressed = true;
                if (t == 360) f.CancelEcho = true;
                inputs.Add(f);
            }

            ReplayData replay = new ReplayData
            {
                LevelId = level.Id,
                Seed = GameConstants.DefaultSeed,
                Ticks = inputs.Count,
                Inputs = inputs,
                FinalHash = 0u,
                Truncated = false,
            };

            DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(level, replay, DeterminismSource.Showcase);
            TestContext.Out.WriteLine(string.Format(
                "[Determinism] passed={0} hash=0x{1:X8} p99={2:F3}ms ticks={3}",
                report.Passed, report.Hashes.Hz60, report.StepP99Ms, report.TicksVerified));

            Assert.IsTrue(report.Passed);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(ticks, report.TicksVerified);
        }
    }
}
