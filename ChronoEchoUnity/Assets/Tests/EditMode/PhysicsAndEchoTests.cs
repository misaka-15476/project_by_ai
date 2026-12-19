using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class PhysicsAndEchoTests
    {
        private static LevelData BuildTestArena(int width = 24, int height = 12)
        {
            int[] grid = new int[width * height];
            for (int x = 0; x < width; x++)
            {
                grid[x] = (int)TileType.Solid;
                grid[(height - 1) * width + x] = (int)TileType.Solid;
            }
            for (int y = 0; y < height; y++)
            {
                grid[y * width] = (int)TileType.Solid;
                grid[y * width + (width - 1)] = (int)TileType.Solid;
            }
            GridPos goal = new GridPos(width - 3, height - 2);
            grid[goal.Ty * width + goal.Tx] = (int)TileType.Goal;

            return new LevelData
            {
                Version = 1,
                Id = "test-arena",
                Name = "Test Arena",
                Subtitle = "Physics & Echo Tests",
                Width = width,
                Height = height,
                Grid = grid,
                Spawn = new GridPos(2, height - 2),
                Goal = goal,
                Plates = new List<PlateDef>(),
                Gates = new List<GateDef>(),
                Crystals = new List<CrystalDef>(),
                Checkpoints = new List<CheckpointDef>(),
                Enemies = new List<EnemyDef>(),
                Boss = null,
                Hints = new List<HintDef>(),
                ParTimeSec = 20f,
            };
        }

        private sealed class MemoryStorage : ISaveStorage
        {
            private readonly Dictionary<string, string> _store = new Dictionary<string, string>(StringComparer.Ordinal);
            public Exception ThrowOnSet;

            public string GetItem(string key)
            {
                string val;
                return _store.TryGetValue(key, out val) ? val : null;
            }

            public void SetItem(string key, string value)
            {
                if (ThrowOnSet != null)
                {
                    throw ThrowOnSet;
                }
                _store[key] = value;
            }
        }

        // -------------------------------------------------------------------
        // Physics CCD
        // -------------------------------------------------------------------

        [Test]
        public void HighSpeedDashCcdDoesNotTunnelThroughOneTileSolidWall()
        {
            LevelData level = BuildTestArena(24, 12);
            int wallTx = 10;
            for (int ty = 1; ty < level.Height - 1; ty++)
            {
                level.Grid[ty * level.Width + wallTx] = (int)TileType.Solid;
            }
            float wallLeft = wallTx * GameConstants.TileSize;

            // Extreme velocity moving 160px in a single tick (5x a 32px wall)
            float startX = wallLeft - GameConstants.PlayerW - 12f;
            float startY = (level.Height - 2) * GameConstants.TileSize - GameConstants.PlayerH;
            MoveResult res = Physics2D.MoveAndCollide(
                level,
                null,
                new RectF(startX, startY, GameConstants.PlayerW, GameConstants.PlayerH),
                160f / GameConstants.FixedDtF,
                0f,
                GameConstants.FixedDtF);

            Assert.IsTrue(res.HitX);
            Assert.LessOrEqual(res.X + GameConstants.PlayerW, wallLeft + 0.001f);
            Assert.AreEqual(0f, res.Vx);
        }

        [Test]
        public void HighSpeedBulletCcdDeactivatesOnOneTileSolidWall()
        {
            LevelData level = BuildTestArena(24, 12);
            int wallTx = 10;
            for (int ty = 1; ty < level.Height - 1; ty++)
            {
                level.Grid[ty * level.Width + wallTx] = (int)TileType.Solid;
            }
            float wallLeft = wallTx * GameConstants.TileSize;

            GameWorld world = new GameWorld(level);
            BulletEntity bullet = world.Bullets.Acquire();
            Assert.IsNotNull(bullet);

            bullet.Id = 1;
            bullet.X = wallLeft - 16f;
            bullet.Y = 6f * GameConstants.TileSize;
            bullet.PrevX = bullet.X;
            bullet.PrevY = bullet.Y;
            bullet.Vx = 12000f; // 100px per tick at 120Hz -> > 3x wall thickness
            bullet.Vy = 0f;
            bullet.Radius = 5f;
            bullet.Owner = BulletOwner.Enemy;
            bullet.Parried = false;
            bullet.Active = true;
            bullet.LifeTicks = 120;

            Assert.AreEqual(1, world.Bullets.ActiveCount);
            world.Step(InputFrame.CreateEmpty(0));
            Assert.AreEqual(0, world.Bullets.ActiveCount);
        }

        [Test]
        public void Radius5BulletGrazingWallBottomAtY416FromY417CollidesAndDeactivates()
        {
            // Wall tile at ty=12 spans y=[384..416], tx=23 spans x=[736..768]
            LevelData level = BuildTestArena(30, 16);
            level.Grid[12 * level.Width + 23] = (int)TileType.Solid;

            GameWorld world = new GameWorld(level);
            BulletEntity bullet = world.Bullets.Acquire();
            Assert.IsNotNull(bullet);

            bullet.Id = 1;
            bullet.X = 700f;
            bullet.Y = 417f; // 1px below wall bottom (y=416), well within radius=5
            bullet.PrevX = 700f;
            bullet.PrevY = 417f;
            bullet.Vx = 150f / GameConstants.FixedDtF; // Travels (700, 417) -> (850, 417) in 1 tick
            bullet.Vy = 0f;
            bullet.Radius = 5f;
            bullet.Owner = BulletOwner.Enemy;
            bullet.Parried = false;
            bullet.Active = true;
            bullet.LifeTicks = 120;

            Assert.AreEqual(1, world.Bullets.ActiveCount);
            world.Step(InputFrame.CreateEmpty(0));
            Assert.AreEqual(0, world.Bullets.ActiveCount);
        }

        [Test]
        public void HugeFiniteCoordinatesReturnCleanlyWithoutHanging()
        {
            LevelData level = BuildTestArena(24, 12);

            MoveResult moveRes = Physics2D.MoveAndCollide(
                level,
                null,
                new RectF(1e20f, 1e20f, GameConstants.PlayerW, GameConstants.PlayerH),
                500f,
                0f,
                GameConstants.FixedDtF);
            Assert.IsFalse(moveRes.HitX);
            Assert.IsFalse(moveRes.HitY);
            Assert.AreEqual(0f, moveRes.Vx);
            Assert.AreEqual(0f, moveRes.Vy);

            RaycastHit rayRes = Physics2D.RaycastWorld(level, null, 1e20f, 1e20f, 1e20f + 100f, 1e20f);
            Assert.IsFalse(rayRes.Hit);

            bool spikeRes = Physics2D.IsPointOrRectOnSpike(
                level,
                new RectF(1e20f, 1e20f, GameConstants.PlayerW, GameConstants.PlayerH));
            Assert.IsFalse(spikeRes);
        }

        // -------------------------------------------------------------------
        // Chrono-Echo mechanics & lifecycle
        // -------------------------------------------------------------------

        [Test]
        public void EchoHeadBounceTriggersOnceWhenFallingRefreshesDashIgnoresAscendingAndEnforcesCooldown()
        {
            ChronoEchoSystem echo = new ChronoEchoSystem();
            PlayerController player = new PlayerController(100f, 100f);
            List<GameEvent> events = new List<GameEvent>();

            // Activate echo with 6 recorded frames at (100, 200)
            echo.HandleToggle(player, events);
            player.X = 100f;
            player.Y = 200f;
            for (int i = 0; i < 6; i++)
            {
                echo.RecordFrame(player, events);
            }
            echo.HandleToggle(player, events);
            Assert.AreEqual(EchoState.Active, echo.State);

            // Ascending across Echo top edge must NOT trigger bounce
            player.X = 100f;
            player.PrevY = 200f - GameConstants.PlayerH + 6f;
            player.Y = 200f - GameConstants.PlayerH - 4f;
            player.Vy = -200f;
            player.DashReady = false;
            Assert.IsFalse(echo.CheckHeadBounce(player, events));
            Assert.IsFalse(player.DashReady);

            // Falling onto Echo top edge MUST trigger bounce and refresh dash
            player.PrevY = 200f - GameConstants.PlayerH - 6f;
            player.Y = 200f - GameConstants.PlayerH + 2f;
            player.Vy = 280f;
            player.DashReady = false;
            Assert.IsTrue(echo.CheckHeadBounce(player, events));
            Assert.IsTrue(player.DashReady);
            Assert.Less(player.Vy, 0f);
            Assert.Greater(echo.BounceCooldownTicks, 0);

            // Immediate re-trigger during cooldown must be blocked
            player.PrevY = 200f - GameConstants.PlayerH - 6f;
            player.Y = 200f - GameConstants.PlayerH + 2f;
            player.Vy = 280f;
            player.DashReady = false;
            Assert.IsFalse(echo.CheckHeadBounce(player, events));
        }

        [Test]
        public void EchoSlashEventIdDeduplicatesPerEventIdAndTargetId()
        {
            ChronoEchoSystem echo = new ChronoEchoSystem();
            Assert.IsTrue(echo.CanHitTarget(7, "enemy:t1"));
            echo.MarkTargetHit(7, "enemy:t1");
            Assert.IsFalse(echo.CanHitTarget(7, "enemy:t1"));
            Assert.IsTrue(echo.CanHitTarget(7, "enemy:t2"));
            Assert.IsTrue(echo.CanHitTarget(8, "enemy:t1"));
        }

        [Test]
        public void EchoDestroyedImmediatelyOnPlayerDeathRespawnAtCheckpointAndRestartStage()
        {
            LevelData level = BuildTestArena();
            GameWorld world = new GameWorld(level);

            void ActivateEcho()
            {
                InputFrame start = InputFrame.CreateEmpty(world.Tick);
                start.EchoPressed = true;
                world.Step(start);
                for (int i = 0; i < 8; i++)
                {
                    world.Step(InputFrame.CreateEmpty(world.Tick));
                }
                InputFrame spawn = InputFrame.CreateEmpty(world.Tick);
                spawn.EchoPressed = true;
                world.Step(spawn);
                Assert.AreEqual(EchoState.Active, world.Echo.State);
            }

            // 1. Player death clears Echo immediately
            ActivateEcho();
            int spikeTx = 10;
            int spikeTy = level.Height - 2;
            world.Level.Grid[spikeTy * world.Level.Width + spikeTx] = (int)TileType.Spike;
            world.Player.X = spikeTx * GameConstants.TileSize + 6f;
            world.Player.Y = spikeTy * GameConstants.TileSize + 2f;
            world.Player.Vx = 0f;
            world.Player.Vy = 0f;
            world.Step(InputFrame.CreateEmpty(world.Tick));
            Assert.IsFalse(world.Player.Alive);
            Assert.AreEqual(EchoState.Idle, world.Echo.State);

            // 2. RespawnAtCheckpoint() clears Echo immediately
            world.RespawnAtCheckpoint();
            ActivateEcho();
            world.RespawnAtCheckpoint();
            Assert.AreEqual(EchoState.Idle, world.Echo.State);

            // 3. RestartStage() clears Echo immediately
            ActivateEcho();
            world.RestartStage();
            Assert.AreEqual(EchoState.Idle, world.Echo.State);
        }

        [Test]
        public void SameFrameDeathTakesPriorityOverStageClear()
        {
            LevelData level = BuildTestArena();
            int tx = 10;
            int ty = level.Height - 2;
            level.Goal = new GridPos(tx, ty);
            level.Grid[ty * level.Width + tx] = (int)TileType.Goal;
            level.Grid[ty * level.Width + (tx + 1)] = (int)TileType.Spike;

            GameWorld world = new GameWorld(level);
            // Straddle both goal (320..352) and spike (357..379) rects simultaneously
            world.Player.X = tx * GameConstants.TileSize + 20f; // 340..360
            world.Player.Y = ty * GameConstants.TileSize + 2f; // 322..352
            world.Player.Vx = 0f;
            world.Player.Vy = 0f;

            world.Step(InputFrame.CreateEmpty(0));
            Assert.IsFalse(world.Player.Alive);
            Assert.IsFalse(world.Cleared);
            Assert.AreEqual(GameMode.Playing, world.Mode);
        }

        [Test]
        public void EchoPressedEdgeInputPreservedDuringHitstopAndStartsRecordingOnNextActiveTick()
        {
            LevelData level = BuildTestArena();
            GameWorld world = new GameWorld(level);
            world.HitstopTicks = 2;

            InputFrame pressEcho = InputFrame.CreateEmpty(0);
            pressEcho.EchoPressed = true;
            world.Step(pressEcho); // hitstop tick 1 -> latched
            Assert.AreEqual(EchoState.Idle, world.Echo.State);

            world.Step(InputFrame.CreateEmpty(1)); // hitstop tick 2 -> still latched
            Assert.AreEqual(EchoState.Idle, world.Echo.State);

            world.Step(InputFrame.CreateEmpty(2)); // first active tick -> consumes latched EchoPressed
            Assert.AreEqual(EchoState.Recording, world.Echo.State);
        }

        [Test]
        public void UpwardDashPressedDuringHitstopAndReleasedBeforeResumeDashesUpward()
        {
            LevelData level = BuildTestArena();
            GameWorld world = new GameWorld(level);
            world.HitstopTicks = 2;

            InputFrame upDash = InputFrame.CreateEmpty(0);
            upDash.MoveY = -1f;
            upDash.DashPressed = true;
            world.Step(upDash); // hitstop tick 1 -> latches dash + moveY=-1

            world.Step(InputFrame.CreateEmpty(1)); // hitstop tick 2 -> key already released
            Assert.IsFalse(world.Player.Dashing);

            world.Step(InputFrame.CreateEmpty(2)); // first active tick -> executes latched upward dash
            Assert.IsTrue(world.Player.Dashing);
            Assert.Less(world.Player.Vy, 0f);
        }

        [Test]
        public void UpwardDashPressedDuringSlowMoSkipTickAndReleasedBeforeResumeDashesUpward()
        {
            LevelData level = BuildTestArena();
            GameWorld world = new GameWorld(level);
            world.SlowMoTicks = 3; // odd -> first tick is skipped

            InputFrame upDash = InputFrame.CreateEmpty(0);
            upDash.MoveY = -1f;
            upDash.DashPressed = true;
            world.Step(upDash); // skipped slow-mo tick -> latches dash + moveY=-1
            Assert.IsFalse(world.Player.Dashing);

            world.Step(InputFrame.CreateEmpty(1)); // active slow-mo tick with key released
            Assert.IsTrue(world.Player.Dashing);
            Assert.Less(world.Player.Vy, 0f);
        }

        [Test]
        public void HitstopUpwardDashThenRightwardSlashKeepsIndependentDirectionsOnResume()
        {
            LevelData level = BuildTestArena();
            GameWorld world = new GameWorld(level);
            world.HitstopTicks = 2;

            InputFrame upDash = InputFrame.CreateEmpty(0);
            upDash.MoveX = 0f;
            upDash.MoveY = -1f;
            upDash.DashPressed = true;
            world.Step(upDash); // hitstop tick 1 -> latches upward dash

            InputFrame rightSlash = InputFrame.CreateEmpty(1);
            rightSlash.MoveX = 1f;
            rightSlash.MoveY = 0f;
            rightSlash.SlashPressed = true;
            world.Step(rightSlash); // hitstop tick 2 -> latches rightward slash without overwriting dash dir
            Assert.IsFalse(world.Player.Dashing);

            world.Step(InputFrame.CreateEmpty(2)); // active tick -> executes both with their own directions
            Assert.IsTrue(world.Player.Dashing);
            Assert.AreEqual(0f, world.Player.Vx);
            Assert.AreEqual(-560f, world.Player.Vy);
            Assert.Greater(world.Player.SlashTicks, 0);
            Assert.AreEqual(1f, world.Player.SlashDirX);
            Assert.AreEqual(0f, world.Player.SlashDirY);
        }

        [Test]
        public void SlowMoSkipTickRightwardSlashDoesNotOverwriteFreshActiveTickUpwardDash()
        {
            LevelData level = BuildTestArena();
            GameWorld world = new GameWorld(level);
            world.SlowMoTicks = 3; // odd -> first tick is skipped

            InputFrame rightSlash = InputFrame.CreateEmpty(0);
            rightSlash.MoveX = 1f;
            rightSlash.MoveY = 0f;
            rightSlash.SlashPressed = true;
            world.Step(rightSlash); // skipped slow-mo tick -> latches rightward slash
            Assert.IsFalse(world.Player.Dashing);

            InputFrame upDash = InputFrame.CreateEmpty(1);
            upDash.MoveX = 0f;
            upDash.MoveY = -1f;
            upDash.DashPressed = true;
            world.Step(upDash); // active tick -> fresh upward dash + latched rightward slash
            Assert.IsTrue(world.Player.Dashing);
            Assert.AreEqual(0f, world.Player.Vx);
            Assert.AreEqual(-560f, world.Player.Vy);
            Assert.Greater(world.Player.SlashTicks, 0);
            Assert.AreEqual(1f, world.Player.SlashDirX);
            Assert.AreEqual(0f, world.Player.SlashDirY);
        }

        [Test]
        public void HandleVisibilityPauseClearsLatchedDashInputBeforeResume()
        {
            LevelData level = BuildTestArena();
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Playing);
            GameWorld world = engine.GetWorld();
            world.HitstopTicks = 2;

            // Tick 1 (during hitstop): latch an upward dash input
            engine.Tick(GameConstants.FixedDt, tick =>
            {
                InputFrame upDash = InputFrame.CreateEmpty(tick);
                upDash.MoveY = -1f;
                upDash.DashPressed = true;
                return upDash;
            });
            Assert.IsFalse(world.Player.Dashing);
            Assert.AreEqual(1, world.HitstopTicks);

            // Simulate alt-tab / focus loss during hitstop
            engine.HandleVisibilityPause();
            Assert.AreEqual(GameMode.Paused, engine.GetWorldView().Mode);

            // Resume gameplay with neutral inputs; remaining hitstop finishes and active tick runs
            engine.SetMode(GameMode.Playing);
            engine.Tick(GameConstants.FixedDt, tick => InputFrame.CreateEmpty(tick)); // hitstop tick 2 -> 0
            engine.Tick(GameConstants.FixedDt, tick => InputFrame.CreateEmpty(tick)); // first active tick

            Assert.AreEqual(3, world.Tick);
            Assert.IsFalse(world.Player.Dashing, "Stale latched dash input must not fire after HandleVisibilityPause resume.");
            Assert.GreaterOrEqual(world.Player.Vy, 0f);
        }

        [Test]
        public void RespawnAtCheckpointResetsPlatesAndGatesWhenSpawnBlockedByClosedInvertedGate()
        {
            LevelData level = BuildTestArena();
            level.Plates = new List<PlateDef>
            {
                new PlateDef { Id = "p1", Tx = 8, Ty = level.Height - 2, WidthTiles = 2 },
            };
            level.Gates = new List<GateDef>
            {
                new GateDef
                {
                    Id = "g-inv",
                    Tx = level.Spawn.Tx,
                    Ty = level.Spawn.Ty - 1,
                    HeightTiles = 2,
                    PlateId = "p1",
                    Inverted = true,
                },
            };

            GameWorld world = new GameWorld(level);
            // Stand on plate long enough to close the inverted gate over spawn
            world.Player.X = 8f * GameConstants.TileSize + 4f;
            world.Player.Y = (level.Height - 1) * GameConstants.TileSize - GameConstants.PlayerH;
            for (int i = 0; i < 60; i++)
            {
                world.Step(InputFrame.CreateEmpty(i));
            }
            Assert.AreEqual(1, world.GetClosedGateSolids().Count);

            // Respawning must reset plates/gates so spawn is unobstructed
            world.RespawnAtCheckpoint();
            Assert.AreEqual(0, world.GetClosedGateSolids().Count);
        }

        [Test]
        public void EditorCommandRejectsNaNSpawnCoordinatesAndDanglingGatePlacementWithoutPlates()
        {
            LevelData level = BuildTestArena();
            GameEngine engine = new GameEngine(level, GameConstants.DefaultSeed, GameMode.Editor);
            GridPos origSpawn = engine.GetCurrentLevel().Spawn;

            // Validate NaN spawn rejection at the validator layer (C# EditorCommand uses int coordinates)
            JsonObject nanSpawnObj = LevelValidator.LevelToJsonObject(engine.GetCurrentLevel());
            JsonObject badSpawn = new JsonObject();
            badSpawn.Set("tx", double.NaN);
            badSpawn.Set("ty", 5);
            nanSpawnObj.Set("spawn", badSpawn);
            Assert.IsFalse(LevelValidator.ValidateLevel(nanSpawnObj).Ok);

            // EditorCommand must also reject invalid out-of-bounds spawn coordinates
            bool badCoordRes = engine.ApplyEditorCommand(EditorCommand.PlaceEntity(EditorTool.Spawn, int.MinValue, 5));
            Assert.IsFalse(badCoordRes);
            Assert.AreEqual(origSpawn.Tx, engine.GetCurrentLevel().Spawn.Tx);
            Assert.AreEqual(origSpawn.Ty, engine.GetCurrentLevel().Spawn.Ty);

            // EditorCommand must reject dangling gate placement when no plates exist
            bool danglingGateRes = engine.ApplyEditorCommand(EditorCommand.PlaceEntity(EditorTool.Gate, 10, 5));
            Assert.IsFalse(danglingGateRes);
            Assert.AreEqual(0, engine.GetCurrentLevel().Gates.Count);
        }

        // -------------------------------------------------------------------
        // SaveStore resilience (4 tests)
        // -------------------------------------------------------------------

        [Test]
        public void SaveStoreFallsBackToDefaultSaveOnCorruptedJson()
        {
            MemoryStorage storage = new MemoryStorage();
            storage.SetItem(SaveStore.StorageKey, "{not valid json!!!");

            SaveData loaded = SaveStore.LoadSaveData(storage);
            SaveData defaults = SaveStore.CreateDefaultSaveData();

            Assert.AreEqual(defaults.Version, loaded.Version);
            Assert.AreEqual(defaults.Muted, loaded.Muted);
            Assert.AreEqual(defaults.Volume, loaded.Volume);
            Assert.AreEqual(0, loaded.Stages.Count);
            Assert.AreEqual(0, loaded.CustomLevels.Count);
        }

        [Test]
        public void SaveStoreStripsReservedAndPrototypePollutionKeysInStages()
        {
            MemoryStorage storage = new MemoryStorage();
            // SafeJson rejects __proto__ at parse time, so test both __proto__ rejection and
            // reserved-ID stripping (toString / valueOf / hasOwnProperty) at LoadSaveData level.
            string protoRaw =
                "{\"version\":1,\"muted\":true,\"volume\":0.5,\"stages\":{\"__proto__\":{\"polluted\":true},\"stage-1\":{\"bestTimeSec\":15,\"bestRank\":\"S\",\"deathless\":true,\"bestParries\":3}},\"customLevels\":[]}";
            storage.SetItem(SaveStore.StorageKey, protoRaw);
            SaveData protoFallback = SaveStore.LoadSaveData(storage);
            Assert.IsFalse(protoFallback.Stages.ContainsKey("__proto__"));

            string reservedRaw =
                "{\"version\":1,\"muted\":true,\"volume\":0.5,\"stages\":{\"toString\":{\"bestTimeSec\":1,\"bestRank\":\"S\",\"deathless\":true,\"bestParries\":9},\"valueOf\":{\"bestTimeSec\":1,\"bestRank\":\"S\",\"deathless\":true,\"bestParries\":9},\"hasOwnProperty\":{\"bestTimeSec\":1,\"bestRank\":\"S\",\"deathless\":true,\"bestParries\":9},\"stage-1\":{\"bestTimeSec\":15,\"bestRank\":\"S\",\"deathless\":true,\"bestParries\":3}},\"customLevels\":[]}";
            storage.SetItem(SaveStore.StorageKey, reservedRaw);
            SaveData loaded = SaveStore.LoadSaveData(storage);

            Assert.IsFalse(loaded.Stages.ContainsKey("toString"));
            Assert.IsFalse(loaded.Stages.ContainsKey("valueOf"));
            Assert.IsFalse(loaded.Stages.ContainsKey("hasOwnProperty"));
            Assert.IsTrue(loaded.Stages.ContainsKey("stage-1"));
            StageRecord rec = loaded.Stages["stage-1"];
            Assert.AreEqual(15f, rec.BestTimeSec);
            Assert.AreEqual(RankGrade.S, rec.BestRank);
            Assert.IsTrue(rec.Deathless);
            Assert.AreEqual(3, rec.BestParries);
            Assert.IsTrue(loaded.Muted);
            Assert.AreEqual(0.5f, loaded.Volume);
        }

        [Test]
        public void SaveStoreReturnsFalseWithoutThrowingWhenWriteThrows()
        {
            MemoryStorage storage = new MemoryStorage();
            storage.ThrowOnSet = new InvalidOperationException("QuotaExceededError");

            bool ok = SaveStore.SaveSaveData(SaveStore.CreateDefaultSaveData(), storage);
            Assert.IsFalse(ok);
        }

        [Test]
        public void SaveStoreRecordStageCompletionTracksBestStats()
        {
            SaveData baseSave = SaveStore.CreateDefaultSaveData();

            var first = SaveStore.RecordStageCompletion(baseSave, "stage-1", 30.0, RankGrade.B, 1, 1);
            Assert.IsTrue(first.IsNewBest);
            Assert.AreEqual(30f, first.Updated.Stages["stage-1"].BestTimeSec);
            Assert.AreEqual(RankGrade.B, first.Updated.Stages["stage-1"].BestRank);
            Assert.IsFalse(first.Updated.Stages["stage-1"].Deathless);
            Assert.AreEqual(1, first.Updated.Stages["stage-1"].BestParries);

            var fasterDeathless = SaveStore.RecordStageCompletion(first.Updated, "stage-1", 20.0, RankGrade.S, 0, 2);
            Assert.IsTrue(fasterDeathless.IsNewBest);
            Assert.AreEqual(20f, fasterDeathless.Updated.Stages["stage-1"].BestTimeSec);
            Assert.AreEqual(RankGrade.S, fasterDeathless.Updated.Stages["stage-1"].BestRank);
            Assert.IsTrue(fasterDeathless.Updated.Stages["stage-1"].Deathless);
            Assert.AreEqual(2, fasterDeathless.Updated.Stages["stage-1"].BestParries);

            var slowerHigherParry = SaveStore.RecordStageCompletion(fasterDeathless.Updated, "stage-1", 45.0, RankGrade.C, 3, 5);
            Assert.IsFalse(slowerHigherParry.IsNewBest);
            Assert.AreEqual(20f, slowerHigherParry.Updated.Stages["stage-1"].BestTimeSec);
            Assert.AreEqual(RankGrade.S, slowerHigherParry.Updated.Stages["stage-1"].BestRank);
            Assert.IsTrue(slowerHigherParry.Updated.Stages["stage-1"].Deathless);
            Assert.AreEqual(5, slowerHigherParry.Updated.Stages["stage-1"].BestParries);
        }
    }
}
