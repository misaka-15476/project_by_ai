using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class Map_syncTests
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

        private static GateView FindGate(WorldView view, string id)
        {
            for (int i = 0; i < view.Gates.Count; i++)
            {
                if (view.Gates[i].Id == id)
                {
                    return view.Gates[i];
                }
            }
            Assert.Fail("Gate not found: " + id);
            return default;
        }

        private static PlateView FindPlate(WorldView view, string id)
        {
            for (int i = 0; i < view.Plates.Count; i++)
            {
                if (view.Plates[i].Id == id)
                {
                    return view.Plates[i];
                }
            }
            Assert.Fail("Plate not found: " + id);
            return default;
        }

        private static void Step(GameEngine engine, InputFrame input, List<InputFrame> log, List<GameEvent> allEvents)
        {
            if (log != null) log.Add(input);
            EngineTickResult res = engine.Tick(GameConstants.FixedDt, _ => input);
            IReadOnlyList<GameEvent> ev = res.Events;
            if (allEvents != null && ev != null)
            {
                for (int i = 0; i < ev.Count; i++)
                {
                    allEvents.Add(ev[i]);
                }
            }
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
                targetX, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Alive));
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
                        if (Math.Abs(cx - targetCenter) > 0.2f)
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
                label, CenterX(end.Player), FootY(end.Player), end.Player.Grounded, end.Player.Vy));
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

        private static void CancelEchoes(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            InputFrame f = InputFrame.CreateEmpty(engine.GetWorldView().Tick);
            f.CancelEcho = true;
            Step(engine, f, log, events);
        }

        private static void ClimbToObservationWindow(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 4.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, 0f, 3.0f, 6.0f, 9, 90, "Lower->R09Step", true, true);
            JumpAndLand(engine, log, events, 1f, 6.2f, 9.8f, 7, 90, "R09Step->MidSwitchback", true, false);
            JumpAndLand(engine, log, events, 0f, 3.2f, 12.8f, 5, 90, "MidSwitchback->WatchWindow", true, false);
        }

        private static void ClimbFromPad1ToCentralCorridor(GameEngine engine, List<InputFrame> log, List<GameEvent> events)
        {
            MoveToX(engine, log, events, 12.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, 0f, 9.2f, 14.5f, 9, 90, "Pad1->CentralCorridor", true, true);
        }

        private static bool RunAcrossTwinGatesToGoal(
            GameEngine engine,
            List<InputFrame> log,
            List<GameEvent> events,
            out bool sawBothOpen)
        {
            sawBothOpen = false;
            for (int i = 0; i < 360; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    return true;
                }
                GateView d0 = FindGate(v, "door0");
                GateView d1 = FindGate(v, "door1");
                if (d0.OpenAmount > 0.9f && d1.OpenAmount > 0.9f)
                {
                    sawBothOpen = true;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = CenterX(v.Player) > 24.6f ? -1f : 1f;
                Step(engine, f, log, events);
            }
            return false;
        }

        private static GameEngine CreateEngine(out LevelData level)
        {
            level = MapLibrary.Build("sync");
            return new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
        }

        [Test]
        public void StructureAnchorsAndSightlinesAreValid()
        {
            LevelData a = MapLibrary.Build("sync");
            LevelData b = MapLibrary.Build("sync");

            // Independent instances per Build()
            Assert.AreNotSame(a.Grid, b.Grid);
            Assert.AreNotSame(a.Plates, b.Plates);
            Assert.AreNotSame(a.Gates, b.Gates);
            Assert.AreNotSame(a.Crystals, b.Crystals);
            Assert.AreNotSame(a.Hints, b.Hints);

            // Strict LevelValidator check (ensures HeightTiles <= 10, unique goal, safe bounds)
            Result<LevelData> validated = LevelValidator.ValidateLevel(a);
            Assert.IsTrue(validated.Ok, validated.Error ?? "LevelValidator failed.");

            // Route contract
            Assert.AreEqual("sync", a.Id);
            Assert.AreEqual(28, a.Width);
            Assert.AreEqual(14, a.Height);
            Assert.AreEqual(3, a.Spawn.Tx);
            Assert.AreEqual(11, a.Spawn.Ty);
            Assert.AreEqual(24, a.Goal.Tx);
            Assert.AreEqual(11, a.Goal.Ty);
            Assert.AreEqual(TileType.Goal, TileAt(a, 24, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 3, 12));
            Assert.AreEqual(TileType.Solid, TileAt(a, 24, 12));
            Assert.IsTrue(a.Chapter, "sync must run with Chapter=true to enable dual Echo/Partner.");

            // Pure non-lethal teaching puzzle: 0 enemies, 0 spikes, 0 checkpoints
            Assert.AreEqual(0, a.Enemies.Count);
            Assert.IsNull(a.Boss);
            Assert.AreEqual(0, a.Checkpoints.Count);
            int spikeCount = 0;
            for (int i = 0; i < a.Grid.Length; i++)
            {
                if (a.Grid[i] == (int)TileType.Spike) spikeCount++;
            }
            Assert.AreEqual(0, spikeCount, "sync must contain zero spikes.");

            // Plates contract
            Assert.AreEqual(2, a.Plates.Count);
            Assert.AreEqual("pad0", a.Plates[0].Id);
            Assert.AreEqual(6, a.Plates[0].Tx);
            Assert.AreEqual(11, a.Plates[0].Ty);
            Assert.AreEqual(3, a.Plates[0].WidthTiles);
            Assert.AreEqual("pad1", a.Plates[1].Id);
            Assert.AreEqual(11, a.Plates[1].Tx);
            Assert.AreEqual(11, a.Plates[1].Ty);
            Assert.AreEqual(3, a.Plates[1].WidthTiles);
            for (int tx = 6; tx < 9; tx++) Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12));
            for (int tx = 11; tx < 14; tx++) Assert.AreEqual(TileType.Solid, TileAt(a, tx, 12));

            // Gates contract + seamless anti-cheese seal (HeightTiles=10 + solid ceiling R00 + solid sill R11)
            Assert.AreEqual(2, a.Gates.Count);
            GateDef g0 = a.Gates[0];
            GateDef g1 = a.Gates[1];
            Assert.AreEqual("door0", g0.Id);
            Assert.AreEqual(15, g0.Tx);
            Assert.AreEqual(1, g0.Ty);
            Assert.AreEqual(10, g0.HeightTiles);
            Assert.AreEqual("pad0", g0.PlateId);
            Assert.IsFalse(g0.Inverted);

            Assert.AreEqual("door1", g1.Id);
            Assert.AreEqual(16, g1.Tx);
            Assert.AreEqual(1, g1.Ty);
            Assert.AreEqual(10, g1.HeightTiles);
            Assert.AreEqual("pad1", g1.PlateId);
            Assert.IsFalse(g1.Inverted);

            Assert.AreEqual(TileType.Solid, TileAt(a, 15, 0));
            Assert.AreEqual(TileType.Solid, TileAt(a, 16, 0));
            Assert.AreEqual(TileType.Solid, TileAt(a, 15, 11));
            Assert.AreEqual(TileType.Solid, TileAt(a, 16, 11));
            Assert.AreEqual(TileType.OneWay, TileAt(a, 15, 9));
            Assert.AreEqual(TileType.OneWay, TileAt(a, 16, 9));

            // Sightlines from Top Observation Window to BOTH gates and BOTH plates (solids only)
            RaycastHit windowToDoor0 = Physics2D.RaycastWorld(a, null, 7.5f * Tile, 4.0f * Tile, 15.0f * Tile, 3.5f * Tile);
            Assert.IsFalse(windowToDoor0.Hit, "Top observation window must see door0 clearly.");
            RaycastHit windowToDoor1 = Physics2D.RaycastWorld(a, null, 7.5f * Tile, 4.0f * Tile, 16.0f * Tile, 3.5f * Tile);
            Assert.IsFalse(windowToDoor1.Hit, "Top observation window must see door1 clearly.");
            RaycastHit windowToPad0 = Physics2D.RaycastWorld(a, null, 7.5f * Tile, 4.5f * Tile, 7.5f * Tile, 11.2f * Tile);
            Assert.IsFalse(windowToPad0.Hit, "Top observation window must look straight down at pad0.");
            RaycastHit windowToPad1 = Physics2D.RaycastWorld(a, null, 11.5f * Tile, 4.5f * Tile, 12.5f * Tile, 11.2f * Tile);
            Assert.IsFalse(windowToPad1.Hit, "Top observation window must look straight down at pad1.");
        }

        [Test]
        public void AntiCheeseAndSinglePlateFeedbackAreClear()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Lower deck run/jump/dash cannot pass solid sill (15..16,11) or closed gates
            float maxLowerX = 0f;
            for (int i = 0; i < 180; i++)
            {
                WorldView v = engine.GetWorldView();
                maxLowerX = Math.Max(maxLowerX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 95) { f.JumpPressed = true; f.JumpHeld = true; }
                else if (i > 95 && i < 118) f.JumpHeld = true;
                if (i == 105) { f.DashPressed = true; f.MoveX = 1f; }
                Step(engine, f, log, events);
            }
            Assert.Less(maxLowerX, 15.0f, "Lower deck sill and closed door0 must block bypass.");

            // 2. Only pad0 pressed by Echo -> door0 opens, door1 stays shut -> player can step to x~15.5 inside vestibule and see door1 closed!
            MoveToX(engine, log, events, 7.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 300); // 2.5s record + 2.5s hold = 5.0s so door0 stays open while inspecting vestibule
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 25);

            Assert.IsTrue(FindGate(engine.GetWorldView(), "door0").Open, "Echo on pad0 must open door0.");
            Assert.IsFalse(FindGate(engine.GetWorldView(), "door1").Open, "Without pad1 pressed, door1 must stay closed.");

            // Step on pad1 with player directly (NO second Echo), then try up-right dash race through door1
            MoveToX(engine, log, events, 13.4f, 150, 0.2f);
            WaitTicks(engine, log, events, 45);
            Assert.IsTrue(FindGate(engine.GetWorldView(), "door1").Open, "Player standing on pad1 opens door1.");
            for (int i = 0; i < 90; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                if (i == 1) { f.JumpPressed = true; f.JumpHeld = true; }
                if (i >= 1 && i < 20) f.JumpHeld = true;
                if (i == 8) { f.DashPressed = true; f.MoveX = 1f; f.MoveY = -1f; }
                Step(engine, f, log, events);
                Assert.Less(CenterX(v.Player), 16.0f, "Single Echo + player dash race must NOT bypass door1.");
            }

            // Climb onto central corridor with only door0 open -> blocked clearly inside door0 vestibule (x < 16)
            ClimbFromPad1ToCentralCorridor(engine, log, events);
            float maxVestibuleX = 0f;
            for (int i = 0; i < 90; i++)
            {
                WorldView v = engine.GetWorldView();
                maxVestibuleX = Math.Max(maxVestibuleX, CenterX(v.Player));
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.Greater(maxVestibuleX, 14.9f, "With door0 open, player should step into vestibule past x=15 for clear single-lock feedback.");
            Assert.Less(maxVestibuleX, 16.0f, "Closed door1 must still hold player strictly below x=16.");
            Assert.AreEqual(0, engine.GetWorldView().DeathCount);

            // Step back safely west of door0, then cancel Echoes with V -> both gates shut cleanly with zero death and zero softlock
            MoveToX(engine, log, events, 13.5f, 90, 0.25f);
            CancelEchoes(engine, log, events);
            WaitTicks(engine, log, events, 60);
            WorldView afterCancel = engine.GetWorldView();
            Assert.IsFalse(FindGate(afterCancel, "door0").Open);
            Assert.IsFalse(FindGate(afterCancel, "door1").Open);
            Assert.Less(CenterX(afterCancel.Player), 15.0f, "After stepping back and pressing V, player must stay safely west of x=15.");
            Assert.AreEqual(9f, FootY(afterCancel.Player), 0.2f, "Player must stay cleanly on the Central Axis Corridor.");
            Assert.AreEqual(0, afterCancel.DeathCount);
        }

        [Test]
        public void MainlineObserveThenLongHoldPad0ShortHoldPad1ClearsStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Zero-risk climb to Top Observation Window (R05) to read both locks and both plates
            ClimbToObservationWindow(engine, log, events);
            MoveToX(engine, log, events, 10.5f, 120, 0.25f);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "sync-watch"),
                "Observation window crystal sync-watch should reward initial inspection.");

            // Drop cleanly straight back down onto Lower Deck near pad0 (R09 is open above pad0!)
            MoveToX(engine, log, events, 7.5f, 120, 0.25f);
            DropThroughOneWay(engine, log, events, 90, 7f);
            DropThroughOneWay(engine, log, events, 90, 12f);

            // 2. First record LONG hold on far plate pad0 (240 ticks = 2.0s -> 4.5s total life)
            MoveToX(engine, log, events, 7.5f, 90, 0.25f);
            Assert.IsTrue(FindPlate(engine.GetWorldView(), "pad0").Pressed);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events); // Echo #1 active on pad0

            // 3. Move to near plate pad1 and record SHORT hold (30 ticks = 0.25s -> 2.75s total life)
            MoveToX(engine, log, events, 12.5f, 120, 0.25f);
            Assert.IsTrue(FindPlate(engine.GetWorldView(), "pad1").Pressed);
            ToggleEcho(engine, log, events); // swaps Echo #1 -> Partner, starts recording Echo #2
            WaitTicks(engine, log, events, 30);
            ToggleEcho(engine, log, events); // Echo #2 active on pad1

            WorldView dualView = engine.GetWorldView();
            Assert.IsNotNull(dualView.Partner, "Long-hold echo on pad0 must persist in Partner slot.");
            Assert.IsTrue(dualView.Echo.Active, "Short-hold echo on pad1 must be active in Echo slot.");

            // 4. Climb up to Central Axis Corridor (R09) and cross BOTH open gates to Goal(24,11)
            ClimbFromPad1ToCentralCorridor(engine, log, events);
            bool sawBothOpen;
            bool cleared = RunAcrossTwinGatesToGoal(engine, log, events, out sawBothOpen);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Mainline] cleared={0} ticks={1} sec={2:F2}s deaths={3} bothOpen={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, sawBothOpen, end.Rank));

            Assert.IsTrue(sawBothOpen, "Both twin gates must open simultaneously.");
            Assert.IsTrue(cleared, string.Format("Mainline failed to clear (ended x={0:F2}, footY={1:F2}).", CenterX(end.Player), FootY(end.Player)));
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void AlternateReverseOrderPad1FirstAndOptionalEastShelfClearStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // Reverse order: record LONG hold on pad1 first, then move WEST to pad0 and record SHORT hold!
            MoveToX(engine, log, events, 12.5f, 180, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 260);
            ToggleEcho(engine, log, events);

            MoveToX(engine, log, events, 7.5f, 120, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 24);
            ToggleEcho(engine, log, events);

            // Climb via R09 west stepping stone (3..5) -> MidSwitchback R07 (6..9) -> walk right and drop to Central Axis Corridor (R09, x=11..14)
            MoveToX(engine, log, events, 4.5f, 120, 0.25f);
            JumpAndLand(engine, log, events, 0f, 3.0f, 6.0f, 9, 90, "Alt->R09WestStep", true, true);
            JumpAndLand(engine, log, events, 1f, 6.2f, 9.8f, 7, 90, "Alt->MidSwitchback", true, false);
            MoveToX(engine, log, events, 11.2f, 120, 0.35f); // walks off right edge of R07 and lands on R09 corridor!
            Assert.AreEqual(9f, FootY(engine.GetWorldView().Player), 0.2f, "Must land cleanly on Central Axis Corridor (R09).");

            // Cross open twin gates to east side of corridor (x=19.5, R09)
            bool sawBothOpen = false;
            for (int i = 0; i < 240; i++)
            {
                WorldView v = engine.GetWorldView();
                if (FindGate(v, "door0").OpenAmount > 0.9f && FindGate(v, "door1").OpenAmount > 0.9f)
                {
                    sawBothOpen = true;
                }
                if (CenterX(v.Player) >= 19.5f && v.Player.Grounded && Math.Abs(FootY(v.Player) - 9f) < 0.2f)
                {
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.IsTrue(sawBothOpen, "Reverse-order dual Echo must open both gates simultaneously.");
            Assert.GreaterOrEqual(CenterX(engine.GetWorldView().Player), 19.5f);

            // Optional east bookshelf preview shelf crystal sync-stacks(22,6)
            JumpAndLand(engine, log, events, 1f, 21.0f, 24.8f, 7, 90, "EastCorridor->StacksShelf", true, false);
            Assert.IsTrue(events.Exists(e => e.Type == GameEventType.CrystalPickup && e.Id == "sync-stacks"),
                "Optional east shelf crystal sync-stacks should be collectible.");

            // Drop straight down from east bookshelf preview shelf onto Goal(24,11) (clears immediately on contact!)
            for (int i = 0; i < 90; i++)
            {
                WorldView v = engine.GetWorldView();
                if (v.Cleared)
                {
                    break;
                }
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                if (i < 4)
                {
                    f.MoveY = 1f;
                    f.JumpPressed = i == 0;
                    f.JumpHeld = i == 0;
                }
                else
                {
                    f.MoveX = CenterX(v.Player) < 24.4f ? 1f : 0f;
                }
                Step(engine, f, log, events);
            }

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Reverse+Shelf] cleared={0} ticks={1} sec={2:F2}s deaths={3} rank={4}",
                end.Cleared, end.Tick, end.ElapsedSec, end.DeathCount, end.Rank));

            Assert.IsTrue(end.Cleared);
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void DeliberateWrongOrderMistimeFailureAndRecoveryClearStage()
        {
            LevelData level;
            GameEngine engine = CreateEngine(out level);
            List<InputFrame> log = new List<InputFrame>();
            List<GameEvent> events = new List<GameEvent>();

            // 1. Deliberate wrong timing: SHORT hold on pad0 (10 ticks -> expires quickly), then linger & LONG hold on pad1 (240 ticks)
            MoveToX(engine, log, events, 7.5f, 150, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 10);
            ToggleEcho(engine, log, events); // total life = 310 ticks (2.58s)

            // Walk to pad1 and intentionally pause too long during the second recording
            MoveToX(engine, log, events, 12.5f, 120, 0.25f);
            ToggleEcho(engine, log, events); // swaps pad0 echo -> Partner
            WaitTicks(engine, log, events, 260);
            ToggleEcho(engine, log, events); // by now pad0 Partner has expired!

            // Confirm single-gate feedback: door0 CLOSED while door1 OPEN
            WorldView failView = engine.GetWorldView();
            Assert.IsFalse(FindGate(failView, "door0").Open, "Short first echo on pad0 must expire, closing door0.");
            Assert.IsTrue(FindGate(failView, "door1").Open, "Fresh second echo on pad1 keeps door1 open.");
            Assert.AreEqual(0, failView.DeathCount, "Mistiming must remain completely non-lethal.");

            // Climb and verify blocked cleanly at x < 15
            ClimbFromPad1ToCentralCorridor(engine, log, events);
            for (int i = 0; i < 60; i++)
            {
                WorldView v = engine.GetWorldView();
                InputFrame f = InputFrame.CreateEmpty(v.Tick);
                f.MoveX = 1f;
                Step(engine, f, log, events);
            }
            Assert.Less(CenterX(engine.GetWorldView().Player), 15.0f, "Closed door0 must stop player safely west of x=15.");

            // 2. Clean recovery: press V to clear echoes, drop through R09, re-record LONG pad0 -> SHORT pad1, clear!
            CancelEchoes(engine, log, events);
            MoveToX(engine, log, events, 12.5f, 90, 0.25f);
            DropThroughOneWay(engine, log, events, 90, 12f);

            MoveToX(engine, log, events, 7.5f, 120, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 240);
            ToggleEcho(engine, log, events);

            MoveToX(engine, log, events, 12.5f, 120, 0.25f);
            ToggleEcho(engine, log, events);
            WaitTicks(engine, log, events, 24);
            ToggleEcho(engine, log, events);

            ClimbFromPad1ToCentralCorridor(engine, log, events);
            bool sawBothOpen;
            bool cleared = RunAcrossTwinGatesToGoal(engine, log, events, out sawBothOpen);

            WorldView end = engine.GetWorldView();
            TestContext.Out.WriteLine(string.Format(
                "[Recovery] cleared={0} ticks={1} sec={2:F2}s deaths={3} bothOpen={4} rank={5}",
                cleared, end.Tick, end.ElapsedSec, end.DeathCount, sawBothOpen, end.Rank));

            Assert.IsTrue(sawBothOpen);
            Assert.IsTrue(cleared);
            Assert.AreEqual(0, end.DeathCount);
        }

        [Test]
        public void MultiHzDeterminismMatches30_60_144Hz()
        {
            LevelData level = MapLibrary.Build("sync");
            const int ticks = 420;
            List<InputFrame> inputs = new List<InputFrame>(ticks);
            for (int t = 0; t < ticks; t++)
            {
                InputFrame f = InputFrame.CreateEmpty(t);
                if (t < 110) f.MoveX = 1f;
                else if (t < 220) f.MoveX = -1f;
                else f.MoveX = 1f;

                if (t == 45 || t == 145 || t == 260) f.JumpPressed = true;
                if ((t >= 45 && t < 70) || (t >= 145 && t < 170) || (t >= 260 && t < 285)) f.JumpHeld = true;
                if (t == 155 || t == 290) f.DashPressed = true;
                if (t == 80 || t == 180 || t == 210 || t == 240) f.EchoPressed = true;
                if (t == 320) f.CancelEcho = true;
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
                "[Determinism] passed={0} hash={1} p99={2:F3}ms ticks={3}",
                report.Passed, report.Hashes.Hz60, report.StepP99Ms, report.TicksVerified));

            Assert.IsTrue(report.Passed);
            Assert.IsTrue(report.CadenceConsistent);
            Assert.AreEqual(report.Hashes.Hz30, report.Hashes.Hz60);
            Assert.AreEqual(report.Hashes.Hz60, report.Hashes.Hz144);
            Assert.AreEqual(ticks, report.TicksVerified);
        }
    }
}
