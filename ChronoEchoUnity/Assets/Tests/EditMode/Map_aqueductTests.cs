using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_aqueductTests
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

        private static void MoveToXNoGroundCheck(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            float targetX,
            int maxTicks,
            float tolerance = 0.35f)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                WorldView v = engine.GetWorldView();
                float cx = CenterX(v.Player);
                if (Math.Abs(cx - targetX) <= tolerance)
                {
                    return;
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                input.MoveX = cx < targetX ? 1f : -1f;
                Step(engine, input, log, events);
            }
            WorldView end = engine.GetWorldView();
            Assert.Fail(string.Format(
                "MoveToXNoGroundCheck({0:F2}) timed out at x={1:F2}, footY={2:F2}, grounded={3}",
                targetX,
                CenterX(end.Player),
                FootY(end.Player),
                end.Player.Grounded));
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
            int dashAtTick = -1,
            float dashMoveX = 1f,
            float dashMoveY = 0f,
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
                    if (dashAtTick >= 0 && i == dashAtTick)
                    {
                        input.DashPressed = true;
                        input.MoveX = dashMoveX;
                        input.MoveY = dashMoveY;
                    }
                    else if (centerSteer)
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

        private static void ClimbCentralLadderToDeck(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 31.5f, 180, 0.35f);
            JumpAndLand(engine, log, events, 0f, 29.0f, 34.0f, 10, 90, "Ladder->R10", true, -1, 1f, 0f, true);
            // Full jump from R10 clears 3.35 tiles, reaching R07 bridge deck directly in 2 crisp hops.
            JumpAndLand(engine, log, events, 0f, 29.0f, 34.0f, 7, 90, "Ladder->R7", true, -1, 1f, 0f, true);
        }

        private static bool RunFromDeckAcrossLockToGoal(GameEngine engine, List<InputFrame> log, List<GameEvent> events, out bool sawGateOpen)
        {
            sawGateOpen = false;
            bool cleared = false;
            for (int i = 0; i < 480; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    cleared = true;
                    break;
                }
                for (int g = 0; g < v.Gates.Count; g++)
                {
                    if (v.Gates[g].Id == "lock" && v.Gates[g].OpenAmount > 0.9f)
                    {
                        sawGateOpen = true;
                    }
                }
                InputFrame input = InputFrame.CreateEmpty(v.Tick);
                float cx = CenterX(v.Player);
                input.MoveX = cx > 60.6f ? -1f : 1f;
                Step(engine, input, log, events);
            }
            return cleared;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("aqueduct");
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            return engine;
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("aqueduct");
            LevelData b = MapLibrary.Build("aqueduct");

            // Independent instances
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Plates, b.Plates);
            Assert.AreNotSame(a.Gates, b.Gates);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Checkpoints, b.Checkpoints);
            Assert.AreNotSame(a.Hints, b.Hints);

            // LevelValidator strict validation (catches HeightTiles > 10, stray goals, unsafe spawns)
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract coordinates
            Assert.AreEqual("aqueduct", a.Id);
            Assert.AreEqual(64, a.Width);
            Assert.AreEqual(14, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(60, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 60, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 60, 12));

            // No enemies, no lethal spikes (non-lethal teaching)
            Assert.AreEqual(0, a.Enemies.Count);
            Assert.IsNull(a.Boss);
            int spikeCount = 0;
            for (int i = 0; i < a.Grid.Length; i++)
            {
                if (a.Grid[i] == (int)TileType.Spike) spikeCount++;
            }
            Assert.AreEqual(0, spikeCount, "aqueduct must be non-lethal teaching with zero spikes.");

            // Plate, Gate, Checkpoint contract
            Assert.AreEqual(1, a.Plates.Count);
            Assert.AreEqual("sluice", a.Plates[0].Id);
            Assert.AreEqual(36, a.Plates[0].Tx);
            Assert.AreEqual(11, a.Plates[0].Ty);
            Assert.AreEqual(3, a.Plates[0].WidthTiles);
            for (int tx = 36; tx < 39; tx++)
            {
                Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12), "Plate sluice must rest on solid floor.");
            }

            Assert.AreEqual(1, a.Gates.Count);
            Assert.AreEqual("lock", a.Gates[0].Id);
            Assert.AreEqual(44, a.Gates[0].Tx);
            Assert.AreEqual(1, a.Gates[0].Ty);
            Assert.AreEqual(10, a.Gates[0].HeightTiles, "Gate heightTiles must satisfy LevelValidator (<=10).");
            Assert.AreEqual("sluice", a.Gates[0].PlateId);
            Assert.IsFalse(a.Gates[0].Inverted);
            Assert.AreEqual(TileType.Solid, TileAt(a, 44, 0), "Ceiling above lock must be solid.");
            Assert.AreEqual(TileType.Solid, TileAt(a, 44, 11), "Solid sill directly under lock prevents any gap cheese.");

            Assert.AreEqual(1, a.Checkpoints.Count);
            Assert.AreEqual("bridge-31", a.Checkpoints[0].Id);
            Assert.AreEqual(31, a.Checkpoints[0].Tx);
            Assert.AreEqual(11, a.Checkpoints[0].Ty);
            Assert.AreEqual(TileType.Solid, TileAt(a, 31, 12));

            // Optional bypass crystals
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "charge-20" && c.Tx == 22 && c.Ty == 10));
            Assert.IsTrue(a.Crystals.Exists(c => c.Id == "charge-52" && c.Tx == 52 && c.Ty == 6));

            // Sightline rays (solids only, closed gate excluded)
            RaycastHit deckToGate = Physics2D.RaycastWorld(a, null, 20.5f * Tile, 6.2f * Tile, 44.0f * Tile, 6.2f * Tile);
            Assert.IsFalse(deckToGate.Hit, "West arch deck observation vantage must have unobstructed sightline to lock.");

            RaycastHit plateToGate = Physics2D.RaycastWorld(a, null, 37.5f * Tile, 11.2f * Tile, 44.0f * Tile, 7.0f * Tile);
            Assert.IsFalse(plateToGate.Hit, "Standing on sluice(36..38,11) must clearly see lock through the east arch.");

            RaycastHit hatchToCrystal = Physics2D.RaycastWorld(a, null, 22.5f * Tile, 6.2f * Tile, 22.5f * Tile, 10.5f * Tile);
            Assert.IsFalse(hatchToCrystal.Hit, "West arch hatch must reveal under-bridge bypass crystal charge-20.");
        }

        [Test]
        public void AntiCheeseCannotBypassClosedGateWithoutEcho()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Climb to west bridge deck and try running + jumping + dashing straight through closed lock(44,1..10)
            MoveToX(engine, log, events, 7.5f, 120);
            JumpAndLand(engine, log, events, 1f, 8.2f, 11.8f, 10, 90, "Approach->R10");
            JumpAndLand(engine, log, events, 1f, 12.2f, 15.8f, 8, 90, "Approach->R8");
            JumpAndLand(engine, log, events, 1f, 16.2f, 21.5f, 7, 90, "Approach->WestDeck");

            // Test drop-through on west arch hatch (22..24,7)
            MoveToX(engine, log, events, 23.0f, 120);
            DropThroughOneWay(engine, log, events, 120, 12f);
            Assert.AreEqual(12f, FootY(engine.GetWorldView().Player), 0.2f);

            // Climb central ladder back to deck and ram/jump/dash closed gate
            ClimbCentralLadderToDeck(engine, log, events);
            float maxDeckX = 0f;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                maxDeckX = Math.Max(maxDeckX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 90 || i == 150) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (i > 90 && i < 115) { f.JumpHeld = true; }
                if (i == 105) { f.DashPressed = true; }
                Step(engine, f, log, events);
            }
            Assert.Less(maxDeckX, 44.0f, "Closed lock must completely block running, jumping, and dashing from deck.");

            // 2. Drop down through the grate (40..42,8) onto belly floor, step on sluice directly (NO Echo), then jump + up-right dash to race the gate
            MoveToX(engine, log, events, 41.5f, 180, 0.35f);
            DropThroughOneWay(engine, log, events, 90, 12f);
            MoveToX(engine, log, events, 37.5f, 180, 0.35f);
            for (int i = 0; i < 120; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 12) { f.JumpPressed = true; f.JumpHeld = true; }
                if (i >= 12 && i < 36) f.JumpHeld = true;
                if (i == 22) { f.DashPressed = true; f.MoveX = 1f; f.MoveY = -1f; }
                Step(engine, f, log, events);
                Assert.Less(CenterX(v.Player), 44.0f, "Pressing sluice without an Echo must NOT let player dash past closing lock.");
            }

            // 3. Test V cancel echo and dual-echo swap do not softlock
            MoveToX(engine, log, events, 37.5f, 180, 0.35f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 20);
            ToggleEcho(engine, log, events); // spawns echo1
            WaitTicks(engine, log, events, 10);
            Assert.IsTrue(engine.GetWorldView().Gates[0].Open, "Echo on sluice must open lock.");
            ToggleEcho(engine, log, events); // swaps echo1 to Partner and starts recording echo2
            WaitTicks(engine, log, events, 10);
            Assert.IsNotNull(engine.GetWorldView().Partner, "Dual-echo Partner should be active in Chapter mode.");
            // Step off sluice so only Echo/Partner holds the plate, then press V cancel
            MoveToX(engine, log, events, 34.0f, 120, 0.25f);
            InputFrame cancel = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            cancel.CancelEcho = true;
            Step(engine, cancel, log, events);
            WaitTicks(engine, log, events, 45);
            Assert.IsFalse(engine.GetWorldView().Gates[0].Open, "After V cancel, lock must close cleanly.");
            Assert.IsNull(engine.GetWorldView().Partner);
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);
        }

        private static float ClampCameraX(float desiredX, float levelWidth, float orthoSize, float aspect)
        {
            float halfW = orthoSize * Math.Max(0.5f, aspect);
            if (levelWidth <= halfW * 2f)
            {
                return levelWidth * 0.5f;
            }
            if (desiredX < halfW) return halfW;
            if (desiredX > levelWidth - halfW) return levelWidth - halfW;
            return desiredX;
        }

        private static void CameraBoundsX(float playerX, float lookAhead, float levelWidth, float orthoSize, float aspect, out float leftX, out float rightX)
        {
            float halfW = orthoSize * Math.Max(0.5f, aspect);
            float cx = ClampCameraX(playerX + lookAhead, levelWidth, orthoSize, aspect);
            leftX = cx - halfW;
            rightX = cx + halfW;
        }

        private static HintDef SelectNearbyHint(LevelData level, float playerCenterX, float playerCenterY)
        {
            // Mirrors GameBootstrap.NearbyHint distance rule: dx^2 + dy^2 * 0.35f < 42f.
            float best = 42f;
            HintDef chosen = null;
            for (int i = 0; i < level.Hints.Count; i++)
            {
                HintDef h = level.Hints[i];
                float dx = playerCenterX - h.Tx;
                float dy = playerCenterY - h.Ty;
                float dist = dx * dx + dy * dy * 0.35f;
                if (dist < best)
                {
                    best = dist;
                    chosen = h;
                }
            }
            return chosen;
        }

        [Test]
        public void HintsExcludeInternalIdsAndObservationIsCoVisibleWithGate()
        {
            const float orthoSize = 8.5f;   // Main.unity & GameBootstrap.cs real orthographicSize
            const float lookAhead = 2.2f;   // CameraRig2D._lookAheadUnits & Main.unity
            const float aspect16x9 = 16f / 9f;
            const float aspect4x3 = 4f / 3f;

            LevelData level = MapLibrary.Build("aqueduct");
            Assert.GreaterOrEqual(level.Hints.Count, 4);

            // 1. No player-facing hint text may leak internal room IDs or entity IDs.
            string[] forbiddenIds = new[]
            {
                "prologue-home", "stage-1", "aqueduct", "canal", "roofs", "sluice-run",
                "stage-2", "sync", "stacks", "pendulums", "counterpoint",
                "stage-3", "forge", "casting", "knight", "red-shift",
                "stage-5", "rift", "shards", "mirror", "skyline",
                "stairs", "vestry", "resonance", "stage-4",
                "sluice", "bridge-31", "charge-20", "charge-52"
            };
            for (int i = 0; i < level.Hints.Count; i++)
            {
                string text = level.Hints[i].Text ?? string.Empty;
                Assert.IsFalse(string.IsNullOrWhiteSpace(text), string.Format("hints[{0}] must not be empty.", i));
                for (int j = 0; j < forbiddenIds.Length; j++)
                {
                    Assert.Less(
                        text.IndexOf(forbiddenIds[j], StringComparison.OrdinalIgnoreCase),
                        0,
                        string.Format("hints[{0}] leaks internal ID '{1}': {2}", i, forbiddenIds[j], text));
                }
                Assert.Less(
                    text.IndexOf("lock", StringComparison.OrdinalIgnoreCase),
                    0,
                    string.Format("hints[{0}] leaks internal gate ID 'lock': {1}", i, text));
            }

            // 2. Document baseline finding: standing at x=20.5 cannot see gate lock(x=44) in either 16:9 or 4:3.
            float oldLeft16, oldRight16, oldLeft43, oldRight43;
            CameraBoundsX(20.5f, lookAhead, level.Width, orthoSize, aspect16x9, out oldLeft16, out oldRight16);
            CameraBoundsX(20.5f, lookAhead, level.Width, orthoSize, aspect4x3, out oldLeft43, out oldRight43);
            Assert.Less(oldRight16, 44.0f, "At x=20.5 (16:9, +2.2 look-ahead), x=44 gate is off-screen.");
            Assert.Less(oldRight43, 44.0f, "At x=20.5 (4:3, +2.2 look-ahead), x=44 gate is off-screen.");

            // 3. Observation hint must be co-visible with the full lock column [44, 45] in both 16:9 and 4:3.
            HintDef obsHint = level.Hints.Find(h => h.Text.Contains("右侧闸门"));
            Assert.IsNotNull(obsHint, "Observation hint guiding player to view the right-side gate is required.");
            Assert.IsTrue(obsHint.Text.Contains("踩板") && obsHint.Text.Contains("回梯"),
                "Observation hint must explain viewing gate -> plate echo -> return ladder.");

            float[] lookAheads = new[] { lookAhead, 0f, -lookAhead };
            for (int k = 0; k < lookAheads.Length; k++)
            {
                float la = lookAheads[k];
                float l16, r16, l43, r43;
                CameraBoundsX(obsHint.Tx, la, level.Width, orthoSize, aspect16x9, out l16, out r16);
                CameraBoundsX(obsHint.Tx, la, level.Width, orthoSize, aspect4x3, out l43, out r43);

                Assert.IsTrue(l16 <= 44.0f && r16 >= 45.0f,
                    string.Format("16:9 (lookAhead={0:F1}) at obsHint x={1} [{2:F2}, {3:F2}] must show full gate [44,45].", la, obsHint.Tx, l16, r16));
                Assert.IsTrue(l43 <= 44.0f && r43 >= 45.0f,
                    string.Format("4:3 (lookAhead={0:F1}) at obsHint x={1} [{2:F2}, {3:F2}] must show full gate [44,45].", la, obsHint.Tx, l43, r43));
                Assert.IsTrue(l16 <= obsHint.Tx && obsHint.Tx <= r16);
                Assert.IsTrue(l43 <= obsHint.Tx && obsHint.Tx <= r43);
            }

            // Sightline from observation vantage on east arch crown to lock(44, 6.2) must be unobstructed.
            RaycastHit obsToGate = Physics2D.RaycastWorld(level, null, (obsHint.Tx + 0.5f) * Tile, 6.2f * Tile, 44.0f * Tile, 6.2f * Tile);
            Assert.IsFalse(obsToGate.Hit, "Observation hint vantage must have unobstructed sightline to lock.");

            // 4. NearbyHint selection must not let the upper observation hint hijack the sluice plate hint.
            HintDef atObsDeck = SelectNearbyHint(level, obsHint.Tx, 6.2f);
            Assert.AreSame(obsHint, atObsDeck, "Standing at observation vantage must show observation hint.");

            HintDef atSluice = SelectNearbyHint(level, 37.5f, 11.2f);
            Assert.IsNotNull(atSluice);
            Assert.IsTrue(atSluice.Text.Contains("铜板") && atSluice.Text.Contains("残影"),
                "Standing on sluice(36..38,11) must display the copper plate echo hint.");

            // 5. Exit hint keeps natural Chinese landmark wording for canal pump station without internal ID.
            HintDef exitHint = level.Hints.Find(h => h.Tx >= 54);
            Assert.IsNotNull(exitHint);
            Assert.IsTrue(exitHint.Text.Contains("暗渠泵站"), "Exit hint should name the Chinese landmark '暗渠泵站'.");
        }

        [Test]
        public void MainlineDoubleArchEchoRouteClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Calm approach -> West Arch bridge deck observation (R07, skip under-bridge crystal)
            MoveToX(engine, log, events, 7.5f, 120);
            JumpAndLand(engine, log, events, 1f, 8.2f, 11.8f, 10, 90, "Approach->R10");
            JumpAndLand(engine, log, events, 1f, 12.2f, 15.8f, 8, 90, "Approach->R8");
            JumpAndLand(engine, log, events, 1f, 16.2f, 21.5f, 7, 90, "Approach->WestDeck");

            // Walk across observation deck to central pier hatch (29..33,7)
            MoveToX(engine, log, events, 31.5f, 240, 0.3f);
            DropThroughOneWay(engine, log, events, 90, 8f);
            DropThroughOneWay(engine, log, events, 90, 10f);
            DropThroughOneWay(engine, log, events, 90, 12f);

            // Confirm checkpoint bridge-31 activated
            WorldView cpView = engine.GetWorldView();
            Assert.IsTrue(cpView.Checkpoints[0].Activated, "Checkpoint bridge-31 must activate.");

            // 2. Walk to sluice(36..38,11) and record Echo holding plate for 2.0s (240 ticks -> 4.5s total active)
            MoveToX(engine, log, events, 37.5f, 150, 0.3f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events); // Echo replays 240 ticks + holds 300 ticks = 540 ticks (4.50s)

            // 3. Climb back via central arch return ladder to bridge deck and sprint through open lock to Goal
            ClimbCentralLadderToDeck(engine, log, events);
            bool sawGateOpen;
            bool cleared = RunFromDeckAcrossLockToGoal(engine, log, events, out sawGateOpen);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} gateOpenSeen={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, sawGateOpen, end.Rank));

            Assert.IsTrue(sawGateOpen, "Gate lock must open while Echo holds sluice.");
            Assert.IsTrue(cleared, string.Format("Mainline failed to clear (ended x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
            Assert.IsFalse(events.Exists(e => e.Type == GameEventType.CrystalPickup), "Mainline must be clearable without any optional crystal.");
        }

        [Test]
        public void AlternateUnderBridgeBypassCollectsCrystalAndClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Run straight under the West Arch bypass to collect charge-20(22,10) and reach bridge-31
            MoveToX(engine, log, events, 22.5f, 360, 0.25f);
            JumpAndLand(engine, log, events, 0f, 21.5f, 23.5f, 12, 90, "UnderBridge->Crystal");
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "charge-20"),
                "Under-bridge bypass must collect optional crystal charge-20.");

            // 2. Reach sluice, record Echo (240 ticks), loop back via central ladder, cross open lock
            MoveToX(engine, log, events, 37.5f, 240, 0.3f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events);

            ClimbCentralLadderToDeck(engine, log, events);
            bool sawGateOpen = false;
            for (int i = 0; i < 360; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Gates[0].OpenAmount > 0.9f) sawGateOpen = true;
                if (CenterX(v.Player) >= 48.0f && v.Player.Grounded && Math.Abs(FootY(v.Player) - 8f) < 0.2f)
                {
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(sawGateOpen);
            Assert.GreaterOrEqual(CenterX(engine.GetWorldView().Player), 48.0f);

            // 3. Optional upper downstream alcove crystal charge-52(52,6)
            MoveToX(engine, log, events, 49.0f, 90, 0.25f);
            JumpAndLand(engine, log, events, 1f, 51.0f, 54.5f, 7, 90, "Abutment->Overlook");
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "charge-52"),
                "Upper downstream overlook should award optional crystal charge-52.");

            // Descend cleanly to Goal(60,11)
            bool cleared = false;
            for (int i = 0; i < 300; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared) { cleared = true; break; }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 60.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Bypass] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank));

            Assert.IsTrue(cleared);
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void DeliberateMistimeFailureAndZeroDeathRecoveryClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Walk to checkpoint bridge-31 and sluice
            MoveToX(engine, log, events, 37.5f, 720, 0.3f);
            Assert.IsTrue(engine.GetWorldView().Checkpoints[0].Activated);

            // 2. Deliberate mistime: record a very brief 12-tick (0.10s) Echo -> holds only 312 ticks (2.60s)
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 12);
            ToggleEcho(engine, log, events);

            // Climb return ladder slowly (no dash) and try crossing lock; Echo expires before reaching x=44
            ClimbCentralLadderToDeck(engine, log, events);
            bool blockedByClosedGate = false;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
                if (CenterX(v.Player) >= 42.8f && !v.Gates[0].Open)
                {
                    blockedByClosedGate = true;
                    break;
                }
            }
            WorldView failView = engine.GetWorldView();
            Assert.IsTrue(blockedByClosedGate, string.Format(
                "Short 12-tick Echo should expire before player walks across deck (x={0:F2}, gateOpen={1}, echoActive={2}).",
                CenterX(failView.Player), failView.Gates[0].Open, failView.Echo.Active));
            Assert.Less(CenterX(failView.Player), 44.0f);
            Assert.AreEqual(0, failView.DeathCount, "Mistiming must be non-lethal (zero deaths).");

            // 3. Safe non-lethal recovery: drop through grate plank (40..42,8) -> land safely on belly floor!
            MoveToX(engine, log, events, 41.5f, 120, 0.35f);
            DropThroughOneWay(engine, log, events, 90, 12f);
            Assert.AreEqual(12f, FootY(engine.GetWorldView().Player), 0.2f, "Must drop safely back to belly floor.");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);

            // 4. Re-record a proper 240-tick (2.0s) Echo and clear cleanly with zero deaths
            MoveToX(engine, log, events, 37.5f, 180, 0.3f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events);

            ClimbCentralLadderToDeck(engine, log, events);
            bool sawGateOpen;
            bool cleared = RunFromDeckAcrossLockToGoal(engine, log, events, out sawGateOpen);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} blockedOnce={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, blockedByClosedGate, end.Rank));

            Assert.IsTrue(sawGateOpen);
            Assert.IsTrue(cleared);
            Assert.AreEqual(0, end.DeathCount, "Full deliberate mistime + recovery must finish with zero deaths.");
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("aqueduct");
            const int ticks = 420;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 150) f.MoveX = 1f;
                else if (t < 240) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 65 || t == 165 || t == 280) f.JumpPressed = true;
                if ((t >= 65 && t < 90) || (t >= 165 && t < 190) || (t >= 280 && t < 305)) f.JumpHeld = true;
                if (t == 175 || t == 310) f.DashPressed = true;
                if (t == 100 || t == 200) f.EchoPressed = true;
                if (t == 260) f.CancelEcho = true;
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
