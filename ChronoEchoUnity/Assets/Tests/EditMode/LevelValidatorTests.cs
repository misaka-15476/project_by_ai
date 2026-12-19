using System.Collections.Generic;
using ChronoEcho.Core;
using NUnit.Framework;

namespace ChronoEcho.Tests
{
    [TestFixture]
    public class LevelValidatorTests
    {
        private static LevelData MakeValidLevel()
        {
            return BuiltinLevels.CreateBlankEditableLevel().Clone();
        }

        [Test]
        public void AcceptsAllFiveBuiltinStagesBlankLevelAndSampleCustomJson()
        {
            Assert.AreEqual(5, BuiltinLevels.BuiltinStages.Count);
            for (int i = 0; i < BuiltinLevels.BuiltinStages.Count; i++)
            {
                LevelData level = BuiltinLevels.BuiltinStages[i];
                Result<LevelData> res = LevelValidator.ValidateLevel(level);
                Assert.IsTrue(res.Ok, "Expected built-in level \"" + level.Id + "\" to be valid: " + res.Error);
            }

            Result<LevelData> blankRes = LevelValidator.ValidateLevel(BuiltinLevels.CreateBlankEditableLevel());
            Assert.IsTrue(blankRes.Ok, "Expected blank editable level to be valid: " + blankRes.Error);

            Result<LevelData> sampleRes = LevelValidator.ParseLevelJson(LevelValidator.GetSampleCustomLevelJson());
            Assert.IsTrue(sampleRes.Ok, "Expected sample custom level JSON to be valid: " + sampleRes.Error);
        }

        [Test]
        public void RejectsRawJsonExceedingMaxLevelJsonBytes()
        {
            string padding = new string('x', LevelValidator.MaxLevelJsonBytes + 1);
            string oversized = "{\"padding\":\"" + padding + "\"}";

            Result<LevelData> res = LevelValidator.ParseLevelJson(oversized);
            Assert.IsFalse(res.Ok);
            Assert.IsNotNull(res.Error);
            StringAssert.Contains(LevelValidator.MaxLevelJsonBytes.ToString(), res.Error);
        }

        [Test]
        public void RejectsJsonNestingDepthGreaterThanMaxJsonDepth()
        {
            string nested = "\"leaf\"";
            for (int i = 0; i < LevelValidator.MaxJsonDepth + 2; i++)
            {
                nested = "{\"child\":" + nested + "}";
            }

            Result<LevelData> res = LevelValidator.ParseLevelJson(nested);
            Assert.IsFalse(res.Ok);
            Assert.IsNotNull(res.Error);
            StringAssert.Contains("depth", res.Error.ToLowerInvariant());
        }

        [Test]
        public void RejectsNineLevelNestedEmptyContainerAndAcceptsEightLevelContainer()
        {
            // 8 nested objects (depths 0..7) -> accepted by SafeJson
            string eightLevelObj = "{}";
            for (int i = 1; i < LevelValidator.MaxJsonDepth; i++)
            {
                eightLevelObj = "{\"a\":" + eightLevelObj + "}";
            }
            Result<object> eightObjParse = SafeJson.Parse(eightLevelObj, LevelValidator.MaxLevelJsonBytes, LevelValidator.MaxJsonDepth);
            Assert.IsTrue(eightObjParse.Ok, "Expected 8-level nested empty object to pass: " + eightObjParse.Error);

            // 8 nested arrays (depths 0..7) -> accepted by SafeJson
            string eightLevelArr = "[]";
            for (int i = 1; i < LevelValidator.MaxJsonDepth; i++)
            {
                eightLevelArr = "[" + eightLevelArr + "]";
            }
            Result<object> eightArrParse = SafeJson.Parse(eightLevelArr, LevelValidator.MaxLevelJsonBytes, LevelValidator.MaxJsonDepth);
            Assert.IsTrue(eightArrParse.Ok, "Expected 8-level nested empty array to pass: " + eightArrParse.Error);

            // 9 nested empty objects (depths 0..8) -> rejected by SafeJson & LevelValidator.ParseLevelJson
            string nineLevelObj = "{\"a\":" + eightLevelObj + "}";
            Result<LevelData> nineObjRes = LevelValidator.ParseLevelJson(nineLevelObj);
            Assert.IsFalse(nineObjRes.Ok, "Expected 9-level nested empty object to be rejected.");
            Assert.IsNotNull(nineObjRes.Error);
            StringAssert.Contains("depth", nineObjRes.Error.ToLowerInvariant());

            // 9 nested empty arrays (depths 0..8) -> rejected by SafeJson & LevelValidator.ParseLevelJson
            string nineLevelArr = "[" + eightLevelArr + "]";
            Result<LevelData> nineArrRes = LevelValidator.ParseLevelJson(nineLevelArr);
            Assert.IsFalse(nineArrRes.Ok, "Expected 9-level nested empty array to be rejected.");
            Assert.IsNotNull(nineArrRes.Error);
            StringAssert.Contains("depth", nineArrRes.Error.ToLowerInvariant());

            // Valid level with an 8-level total nested container (root depth 0 + 7 nested objects = 8 levels) -> accepted by ScanObjectSafety
            JsonObject validLevelWith8Levels = LevelValidator.LevelToJsonObject(MakeValidLevel());
            JsonObject leaf7 = new JsonObject();
            JsonObject cur8 = leaf7;
            for (int i = 1; i < LevelValidator.MaxJsonDepth - 1; i++)
            {
                JsonObject parent = new JsonObject();
                parent.Set("n", cur8);
                cur8 = parent;
            }
            validLevelWith8Levels.Set("meta", cur8);
            Result<LevelData> scan8Res = LevelValidator.ValidateLevel(validLevelWith8Levels);
            Assert.IsTrue(scan8Res.Ok, "Expected valid level with 8-level container to pass ScanObjectSafety: " + scan8Res.Error);

            // Valid level with a 9-level total nested empty container (root depth 0 + 8 nested objects = 9 levels) -> rejected by ScanObjectSafety
            JsonObject validLevelWith9Levels = LevelValidator.LevelToJsonObject(MakeValidLevel());
            JsonObject cur9 = new JsonObject();
            for (int i = 1; i < LevelValidator.MaxJsonDepth; i++)
            {
                JsonObject parent = new JsonObject();
                parent.Set("n", cur9);
                cur9 = parent;
            }
            validLevelWith9Levels.Set("meta", cur9);
            Result<LevelData> scan9Res = LevelValidator.ValidateLevel(validLevelWith9Levels);
            Assert.IsFalse(scan9Res.Ok, "Expected valid level with 9-level empty container to be rejected by ScanObjectSafety.");
            Assert.IsNotNull(scan9Res.Error);
            StringAssert.Contains("depth", scan9Res.Error.ToLowerInvariant());
        }

        [Test]
        public void RejectsPrototypePollutionPayloadsIncludingUnicodeEscapedProto()
        {
            string[] payloads =
            {
                "{\"__proto__\":{\"polluted\":true}}",
                "{\"constructor\":{\"prototype\":{\"polluted\":true}}}",
                "{\"prototype\":{\"polluted\":true}}",
                @"{""\u005f\u005fproto\u005f\u005f"":{""polluted"":true}}",
            };

            for (int i = 0; i < payloads.Length; i++)
            {
                Result<LevelData> res = LevelValidator.ParseLevelJson(payloads[i]);
                Assert.IsFalse(res.Ok, "Expected prototype pollution payload to be rejected: " + payloads[i]);
            }

            JsonObject objWithProto = LevelValidator.LevelToJsonObject(MakeValidLevel());
            JsonObject polluted = new JsonObject();
            polluted.Set("polluted", true);
            objWithProto.Set("__proto__", polluted);

            Result<LevelData> objRes = LevelValidator.ValidateLevel(objWithProto);
            Assert.IsFalse(objRes.Ok);
        }

        [Test]
        public void RejectsXssAndDangerousUrlsInLevelTextFields()
        {
            string[] dangerousStrings =
            {
                "<script>alert(1)</script>",
                "javascript:alert(1)",
                "https://evil.test/payload",
                "data:text/html,<svg onload=alert(1)>",
            };

            for (int i = 0; i < dangerousStrings.Length; i++)
            {
                string bad = dangerousStrings[i];

                LevelData nameLevel = MakeValidLevel();
                nameLevel.Name = bad;
                Result<LevelData> nameRes = LevelValidator.ValidateLevel(nameLevel);
                Assert.IsFalse(nameRes.Ok, "Expected \"" + bad + "\" in name to be rejected.");

                LevelData hintLevel = MakeValidLevel();
                hintLevel.Hints = new List<HintDef>
                {
                    new HintDef { Tx = 3, Ty = 3, Text = bad },
                };
                Result<LevelData> hintRes = LevelValidator.ValidateLevel(hintLevel);
                Assert.IsFalse(hintRes.Ok, "Expected \"" + bad + "\" in hint text to be rejected.");
            }
        }

        [Test]
        public void RejectsOutOfBoundsNaNInfinityInvalidTilesMismatchedGridAndOrphanGates()
        {
            // Out-of-bounds spawn
            LevelData oobSpawn = MakeValidLevel();
            oobSpawn.Spawn = new GridPos(0, 0);
            Assert.IsFalse(LevelValidator.ValidateLevel(oobSpawn).Ok);

            // NaN parTimeSec
            LevelData nanPar = MakeValidLevel();
            nanPar.ParTimeSec = float.NaN;
            Assert.IsFalse(LevelValidator.ValidateLevel(nanPar).Ok);

            // Infinity parTimeSec
            LevelData infPar = MakeValidLevel();
            infPar.ParTimeSec = float.PositiveInfinity;
            Assert.IsFalse(LevelValidator.ValidateLevel(infPar).Ok);

            // Invalid tile type
            LevelData badTile = MakeValidLevel();
            badTile.Grid[0] = 99;
            Assert.IsFalse(LevelValidator.ValidateLevel(badTile).Ok);

            // Mismatched grid length
            LevelData badGridLen = MakeValidLevel();
            int[] shortened = new int[badGridLen.Grid.Length - 1];
            System.Array.Copy(badGridLen.Grid, shortened, shortened.Length);
            badGridLen.Grid = shortened;
            Assert.IsFalse(LevelValidator.ValidateLevel(badGridLen).Ok);

            // Orphan gate referencing missing plateId
            LevelData orphanGate = MakeValidLevel();
            orphanGate.Plates = new List<PlateDef>();
            orphanGate.Gates = new List<GateDef>
            {
                new GateDef
                {
                    Id = "g1",
                    Tx = 10,
                    Ty = 5,
                    HeightTiles = 3,
                    PlateId = "nonexistent-plate",
                },
            };
            Result<LevelData> orphanRes = LevelValidator.ValidateLevel(orphanGate);
            Assert.IsFalse(orphanRes.Ok);
            Assert.IsNotNull(orphanRes.Error);
            StringAssert.Contains("missing plate", orphanRes.Error);
        }

        [Test]
        public void RejectsEntityCountDoSWhenEnemiesExceed32()
        {
            LevelData level = MakeValidLevel();
            level.Enemies = new List<EnemyDef>();
            for (int i = 0; i < 33; i++)
            {
                level.Enemies.Add(new EnemyDef
                {
                    Id = "e" + i.ToString(),
                    Kind = EnemyKind.Turret,
                    Tx = 5 + (i % 15),
                    Ty = 5 + (i / 15),
                    Facing = -1,
                });
            }

            Result<LevelData> res = LevelValidator.ValidateLevel(level);
            Assert.IsFalse(res.Ok);
            Assert.IsNotNull(res.Error);
            StringAssert.Contains("32", res.Error);
        }

        [Test]
        public void ReconstructsFreshObjectsSoMutatingOriginalDoesNotMutateValidatedOutput()
        {
            LevelData raw = MakeValidLevel();
            raw.Plates = new List<PlateDef>
            {
                new PlateDef { Id = "p1", Tx = 8, Ty = 11, WidthTiles = 2 },
            };
            raw.Gates = new List<GateDef>
            {
                new GateDef { Id = "g1", Tx = 12, Ty = 9, HeightTiles = 3, PlateId = "p1" },
            };
            raw.Hints = new List<HintDef>
            {
                new HintDef { Tx = 4, Ty = 8, Text = "Original hint" },
            };

            Result<LevelData> res = LevelValidator.ValidateLevel(raw);
            Assert.IsTrue(res.Ok);
            LevelData validated = res.Value;

            raw.Name = "MUTATED";
            raw.Grid[0] = (int)TileType.Empty;
            raw.Spawn = new GridPos(1, raw.Spawn.Ty);
            raw.Plates[0].Tx = 1;
            raw.Gates[0].HeightTiles = 1;
            raw.Hints[0].Text = "MUTATED";

            Assert.AreNotEqual("MUTATED", validated.Name);
            Assert.AreEqual((int)TileType.Solid, validated.Grid[0]);
            Assert.AreEqual(3, validated.Spawn.Tx);
            Assert.AreEqual(8, validated.Plates[0].Tx);
            Assert.AreEqual(3, validated.Gates[0].HeightTiles);
            Assert.AreEqual("Original hint", validated.Hints[0].Text);
        }

        [Test]
        public void RejectsCheckpointPlacedOnSpikeOrSolid()
        {
            LevelData onSpike = MakeValidLevel();
            int spikeTx = 10;
            int spikeTy = onSpike.Height - 3;
            onSpike.Grid[spikeTy * onSpike.Width + spikeTx] = (int)TileType.Spike;
            onSpike.Checkpoints = new List<CheckpointDef>
            {
                new CheckpointDef { Id = "cp-spike", Tx = spikeTx, Ty = spikeTy },
            };
            Assert.IsFalse(LevelValidator.ValidateLevel(onSpike).Ok);

            LevelData onSolid = MakeValidLevel();
            onSolid.Grid[spikeTy * onSolid.Width + spikeTx] = (int)TileType.Solid;
            onSolid.Checkpoints = new List<CheckpointDef>
            {
                new CheckpointDef { Id = "cp-solid", Tx = spikeTx, Ty = spikeTy },
            };
            Assert.IsFalse(LevelValidator.ValidateLevel(onSolid).Ok);
        }

        [Test]
        public void RejectsInvertedGateOverlappingSpawnOrCheckpoint()
        {
            LevelData onSpawn = MakeValidLevel();
            onSpawn.Plates = new List<PlateDef>
            {
                new PlateDef { Id = "p1", Tx = 8, Ty = onSpawn.Height - 2, WidthTiles = 2 },
            };
            onSpawn.Gates = new List<GateDef>
            {
                new GateDef
                {
                    Id = "g-inv-spawn",
                    Tx = onSpawn.Spawn.Tx,
                    Ty = onSpawn.Spawn.Ty - 1,
                    HeightTiles = 2,
                    PlateId = "p1",
                    Inverted = true,
                },
            };
            Result<LevelData> spawnRes = LevelValidator.ValidateLevel(onSpawn);
            Assert.IsFalse(spawnRes.Ok);
            Assert.IsNotNull(spawnRes.Error);
            StringAssert.Contains("gate", spawnRes.Error.ToLowerInvariant());

            LevelData onCheckpoint = MakeValidLevel();
            onCheckpoint.Plates = new List<PlateDef>
            {
                new PlateDef { Id = "p1", Tx = 8, Ty = onCheckpoint.Height - 2, WidthTiles = 2 },
            };
            onCheckpoint.Checkpoints = new List<CheckpointDef>
            {
                new CheckpointDef { Id = "cp1", Tx = 12, Ty = onCheckpoint.Height - 2 },
            };
            onCheckpoint.Gates = new List<GateDef>
            {
                new GateDef
                {
                    Id = "g-inv-cp",
                    Tx = 12,
                    Ty = onCheckpoint.Height - 3,
                    HeightTiles = 2,
                    PlateId = "p1",
                    Inverted = true,
                },
            };
            Result<LevelData> cpRes = LevelValidator.ValidateLevel(onCheckpoint);
            Assert.IsFalse(cpRes.Ok);
            Assert.IsNotNull(cpRes.Error);
            StringAssert.Contains("gate", cpRes.Error.ToLowerInvariant());
        }

        [Test]
        public void RejectsReservedIdsAsLevelIdOrEntityIds()
        {
            string[] reservedIds =
            {
                "toString",
                "constructor",
                "valueOf",
                "hasOwnProperty",
                "__proto__",
            };

            for (int i = 0; i < reservedIds.Length; i++)
            {
                string badId = reservedIds[i];

                LevelData badLevel = MakeValidLevel();
                badLevel.Id = badId;
                Assert.IsFalse(LevelValidator.ValidateLevel(badLevel).Ok, "Expected level.id \"" + badId + "\" to be rejected.");

                LevelData badCrystal = MakeValidLevel();
                badCrystal.Crystals = new List<CrystalDef>
                {
                    new CrystalDef { Id = badId, Tx = 8, Ty = 8 },
                };
                Assert.IsFalse(LevelValidator.ValidateLevel(badCrystal).Ok, "Expected crystal.id \"" + badId + "\" to be rejected.");
            }
        }

        [Test]
        public void RejectsStrayExtraGoalTile()
        {
            LevelData level = MakeValidLevel();
            level.Grid[6 * level.Width + 6] = (int)TileType.Goal;

            Result<LevelData> res = LevelValidator.ValidateLevel(level);
            Assert.IsFalse(res.Ok);
            Assert.IsNotNull(res.Error);
            StringAssert.Contains("goal", res.Error.ToLowerInvariant());
        }

        [Test]
        public void RejectsSpawnOverlappingGoal()
        {
            LevelData level = MakeValidLevel();
            level.Spawn = new GridPos(level.Goal.Tx, level.Goal.Ty);

            Result<LevelData> res = LevelValidator.ValidateLevel(level);
            Assert.IsFalse(res.Ok);
        }

        [Test]
        public void NormalizesMissingGoalTileAtGoalCoordsToTileTypeGoal()
        {
            LevelData level = MakeValidLevel();
            int goalIdx = level.Goal.Ty * level.Width + level.Goal.Tx;
            level.Grid[goalIdx] = (int)TileType.Empty;

            Result<LevelData> res = LevelValidator.ValidateLevel(level);
            Assert.IsTrue(res.Ok);
            Assert.AreEqual((int)TileType.Goal, res.Value.Grid[goalIdx]);
        }
    }
}
