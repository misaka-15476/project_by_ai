#nullable enable
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ChronoEcho.Core
{
    /// <summary>
    /// Exact C# port of Astra-audited src/content/levelValidator.ts.
    /// Defends against malformed/malicious custom level JSON, reserved keys, stray goals,
    /// unsafe spawn/checkpoint bounding boxes (including all/inverted gates), and XSS/URL strings.
    /// </summary>
    public static class LevelValidator
    {
        public const int MaxLevelJsonBytes = 65536;
        public const int MaxJsonDepth = 8;

        public const int MaxPlates = 16;
        public const int MaxGates = 16;
        public const int MaxCrystals = 24;
        public const int MaxCheckpoints = 8;
        public const int MaxEnemies = 32;
        public const int MaxHints = 12;

        private static readonly HashSet<string> ForbiddenKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__",
            "constructor",
            "prototype",
        };

        private static readonly HashSet<string> ReservedIdNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__",
            "constructor",
            "prototype",
            "toString",
            "valueOf",
            "hasOwnProperty",
        };

        private static readonly Regex EntityIdRe = new Regex("^[a-zA-Z0-9_-]{1,24}$", RegexOptions.CultureInvariant);
        private static readonly Regex LevelIdRe = new Regex("^[a-zA-Z0-9_-]{1,32}$", RegexOptions.CultureInvariant);
        private static readonly Regex ControlCharsRe = new Regex("[\\u0000-\\u001F\\u007F]", RegexOptions.CultureInvariant);

        private static readonly Regex[] DangerousPatterns =
        {
            new Regex("https?://", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex("javascript:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex("data:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            new Regex("<[^>]*>", RegexOptions.CultureInvariant),
        };

        public static Result<LevelData> ParseLevelJson(string? jsonText)
        {
            if (jsonText == null)
            {
                return Result<LevelData>.Fail("Level JSON input must be a string.");
            }
            if (jsonText.Length > MaxLevelJsonBytes)
            {
                return Result<LevelData>.Fail($"Level JSON exceeds maximum size of {MaxLevelJsonBytes} bytes.");
            }
            if (string.IsNullOrWhiteSpace(jsonText))
            {
                return Result<LevelData>.Fail("Level JSON input cannot be empty.");
            }

            Result<object?> parsed = SafeJson.Parse(jsonText, MaxLevelJsonBytes, MaxJsonDepth, ForbiddenKeys);
            if (!parsed.Ok)
            {
                return Result<LevelData>.Fail(parsed.Error ?? "Malformed JSON syntax.");
            }

            return ValidateLevelInternal(parsed.Value, true);
        }

        public static Result<LevelData> ValidateLevel(object? raw)
        {
            if (raw is LevelData levelData)
            {
                return ValidateLevelObject(levelData);
            }
            return ValidateLevelInternal(raw, false);
        }

        private static Result<LevelData> ValidateLevelObject(LevelData level)
        {
            JsonObject obj = LevelToJsonObject(level);
            return ValidateLevelInternal(obj, false);
        }

        private static Result<bool> ScanObjectSafety(object? value, int depth)
        {
            if (depth > MaxJsonDepth)
            {
                return Result<bool>.Fail($"JSON nesting depth exceeds maximum ({MaxJsonDepth}).");
            }
            if (value == null)
            {
                return Result<bool>.Success(true);
            }
            if (value is JsonArray arr)
            {
                if (depth >= MaxJsonDepth)
                {
                    return Result<bool>.Fail($"JSON nesting depth exceeds maximum ({MaxJsonDepth}).");
                }
                for (int i = 0; i < arr.Count; i++)
                {
                    Result<bool> res = ScanObjectSafety(arr[i], depth + 1);
                    if (!res.Ok) return res;
                }
                return Result<bool>.Success(true);
            }
            if (value is JsonObject obj)
            {
                if (depth >= MaxJsonDepth)
                {
                    return Result<bool>.Fail($"JSON nesting depth exceeds maximum ({MaxJsonDepth}).");
                }
                IReadOnlyList<string> keys = obj.Keys;
                for (int i = 0; i < keys.Count; i++)
                {
                    string key = keys[i];
                    if (ForbiddenKeys.Contains(key))
                    {
                        return Result<bool>.Fail($"Forbidden object key detected: \"{key}\".");
                    }
                    Result<bool> res = ScanObjectSafety(obj[key], depth + 1);
                    if (!res.Ok) return res;
                }
                return Result<bool>.Success(true);
            }
            return Result<bool>.Success(true);
        }

        private static bool TryGetFiniteDouble(object? value, out double result)
        {
            result = 0;
            if (value is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d)) return false;
                result = d;
                return true;
            }
            if (value is float f)
            {
                if (float.IsNaN(f) || float.IsInfinity(f)) return false;
                result = f;
                return true;
            }
            if (value is int i)
            {
                result = i;
                return true;
            }
            if (value is long l)
            {
                result = l;
                return true;
            }
            return false;
        }

        private static bool TryGetFiniteInt(object? value, out int result)
        {
            result = 0;
            if (!TryGetFiniteDouble(value, out double d))
            {
                return false;
            }
            if (d != Math.Truncate(d) || d < int.MinValue || d > int.MaxValue)
            {
                return false;
            }
            result = (int)d;
            return true;
        }

        private static Result<string> ValidateSafeString(
            object? raw,
            string fieldName,
            int maxLen,
            bool allowEmpty = false)
        {
            if (!(raw is string str))
            {
                return Result<string>.Fail($"\"{fieldName}\" must be a string.");
            }
            string cleaned = ControlCharsRe.Replace(str, string.Empty).Trim();
            if (!allowEmpty && cleaned.Length == 0)
            {
                return Result<string>.Fail($"\"{fieldName}\" cannot be empty.");
            }
            if (cleaned.Length > maxLen)
            {
                return Result<string>.Fail($"\"{fieldName}\" exceeds max length ({maxLen}).");
            }
            for (int i = 0; i < DangerousPatterns.Length; i++)
            {
                if (DangerousPatterns[i].IsMatch(cleaned))
                {
                    return Result<string>.Fail($"\"{fieldName}\" contains disallowed content.");
                }
            }
            return Result<string>.Success(cleaned);
        }

        private static Result<string> ValidateEntityId(object? raw, string fieldName, HashSet<string> seen)
        {
            if (!(raw is string str))
            {
                return Result<string>.Fail($"\"{fieldName}\" must be a string.");
            }
            string trimmed = str.Trim();
            if (!EntityIdRe.IsMatch(trimmed))
            {
                return Result<string>.Fail($"\"{fieldName}\" must match {EntityIdRe}.");
            }
            if (ReservedIdNames.Contains(trimmed))
            {
                return Result<string>.Fail($"\"{fieldName}\" cannot use reserved identifier \"{trimmed}\".");
            }
            if (seen.Contains(trimmed))
            {
                return Result<string>.Fail($"Duplicate ID \"{trimmed}\" in {fieldName}.");
            }
            seen.Add(trimmed);
            return Result<string>.Success(trimmed);
        }

        private static RectF PlayerBoundingBoxAtTile(int tx, int ty)
        {
            return new RectF(
                tx * GameConstants.TileSize + (GameConstants.TileSize - GameConstants.PlayerW) * 0.5f,
                (ty + 1) * GameConstants.TileSize - GameConstants.PlayerH,
                GameConstants.PlayerW,
                GameConstants.PlayerH);
        }

        private static bool TryParseEnemyKind(string raw, out EnemyKind kind)
        {
            switch (raw)
            {
                case "turret":
                    kind = EnemyKind.Turret;
                    return true;
                case "shield":
                    kind = EnemyKind.Shield;
                    return true;
                case "stalker":
                    kind = EnemyKind.Stalker;
                    return true;
                default:
                    kind = EnemyKind.Turret;
                    return false;
            }
        }

        private static string EnemyKindToString(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Turret: return "turret";
                case EnemyKind.Shield: return "shield";
                case EnemyKind.Stalker: return "stalker";
                default: return "turret";
            }
        }

        private static Result<LevelData> ValidateLevelInternal(object? raw, bool skipScan)
        {
            if (!skipScan)
            {
                Result<bool> safety = ScanObjectSafety(raw, 0);
                if (!safety.Ok)
                {
                    return Result<LevelData>.Fail(safety.Error ?? "Unsafe JSON object.");
                }
            }

            if (!(raw is JsonObject obj))
            {
                return Result<LevelData>.Fail("Level data must be a JSON object.");
            }

            if (!obj.TryGetValue("version", out object? versionObj) ||
                !TryGetFiniteInt(versionObj, out int version) ||
                version != 1)
            {
                return Result<LevelData>.Fail("Level version must be 1.");
            }

            obj.TryGetValue("id", out object? rawId);
            Result<string> idRes = ValidateSafeString(rawId, "id", 32);
            if (!idRes.Ok) return Result<LevelData>.Fail(idRes.Error ?? "Invalid id.");
            if (!LevelIdRe.IsMatch(idRes.Value))
            {
                return Result<LevelData>.Fail($"\"id\" must match {LevelIdRe}.");
            }
            if (ReservedIdNames.Contains(idRes.Value))
            {
                return Result<LevelData>.Fail($"\"id\" cannot use reserved identifier \"{idRes.Value}\".");
            }

            obj.TryGetValue("name", out object? rawName);
            Result<string> nameRes = ValidateSafeString(rawName, "name", 40);
            if (!nameRes.Ok) return Result<LevelData>.Fail(nameRes.Error ?? "Invalid name.");

            object? rawSubtitle = obj.TryGetValue("subtitle", out object? subVal) && subVal != null ? subVal : string.Empty;
            Result<string> subtitleRes = ValidateSafeString(rawSubtitle, "subtitle", 64, true);
            if (!subtitleRes.Ok) return Result<LevelData>.Fail(subtitleRes.Error ?? "Invalid subtitle.");

            if (!obj.TryGetValue("width", out object? widthObj) ||
                !TryGetFiniteInt(widthObj, out int width) ||
                width < GameConstants.MinLevelWidth ||
                width > GameConstants.MaxLevelWidth)
            {
                return Result<LevelData>.Fail(
                    $"\"width\" must be an integer between {GameConstants.MinLevelWidth} and {GameConstants.MaxLevelWidth}.");
            }

            if (!obj.TryGetValue("height", out object? heightObj) ||
                !TryGetFiniteInt(heightObj, out int height) ||
                height < GameConstants.MinLevelHeight ||
                height > GameConstants.MaxLevelHeight)
            {
                return Result<LevelData>.Fail(
                    $"\"height\" must be an integer between {GameConstants.MinLevelHeight} and {GameConstants.MaxLevelHeight}.");
            }

            int expectedGridLen = width * height;
            if (!obj.TryGetValue("grid", out object? gridObj) ||
                !(gridObj is JsonArray gridArr) ||
                gridArr.Count != expectedGridLen)
            {
                return Result<LevelData>.Fail($"\"grid\" must be an array of exact length {expectedGridLen}.");
            }

            int[] grid = new int[expectedGridLen];
            for (int i = 0; i < expectedGridLen; i++)
            {
                if (!TryGetFiniteInt(gridArr[i], out int cell) || cell < 0 || cell > 4)
                {
                    return Result<LevelData>.Fail($"Invalid tile value at grid[{i}]. Expected 0..4.");
                }
                grid[i] = cell;
            }

            TileType TileAt(int tx, int ty) => (TileType)grid[ty * width + tx];

            if (!obj.TryGetValue("spawn", out object? spawnObj) ||
                !(spawnObj is JsonObject spawnMap) ||
                !spawnMap.TryGetValue("tx", out object? spawnTxObj) ||
                !spawnMap.TryGetValue("ty", out object? spawnTyObj) ||
                !TryGetFiniteInt(spawnTxObj, out int spawnTx) ||
                !TryGetFiniteInt(spawnTyObj, out int spawnTy))
            {
                return Result<LevelData>.Fail("\"spawn\" must have integer tx and ty.");
            }
            if (spawnTx < 1 || spawnTx > width - 2 || spawnTy < 1 || spawnTy > height - 2)
            {
                return Result<LevelData>.Fail("\"spawn\" must be strictly inside level bounds (1..w-2, 1..h-2).");
            }
            TileType spawnTile = TileAt(spawnTx, spawnTy);
            if (spawnTile == TileType.Solid || spawnTile == TileType.Spike)
            {
                return Result<LevelData>.Fail("\"spawn\" cannot be placed on a SOLID or SPIKE tile.");
            }

            if (!obj.TryGetValue("goal", out object? goalObj) ||
                !(goalObj is JsonObject goalMap) ||
                !goalMap.TryGetValue("tx", out object? goalTxObj) ||
                !goalMap.TryGetValue("ty", out object? goalTyObj) ||
                !TryGetFiniteInt(goalTxObj, out int goalTx) ||
                !TryGetFiniteInt(goalTyObj, out int goalTy))
            {
                return Result<LevelData>.Fail("\"goal\" must have integer tx and ty.");
            }
            if (goalTx < 1 || goalTx > width - 2 || goalTy < 1 || goalTy > height - 2)
            {
                return Result<LevelData>.Fail("\"goal\" must be strictly inside level bounds (1..w-2, 1..h-2).");
            }
            TileType goalTile = TileAt(goalTx, goalTy);
            if (goalTile == TileType.Solid || goalTile == TileType.Spike)
            {
                return Result<LevelData>.Fail("\"goal\" cannot be placed on a SOLID or SPIKE tile.");
            }

            if (spawnTx == goalTx && spawnTy == goalTy)
            {
                return Result<LevelData>.Fail("\"spawn\" and \"goal\" cannot overlap the same tile.");
            }

            for (int ty = 0; ty < height; ty++)
            {
                for (int tx = 0; tx < width; tx++)
                {
                    if (TileAt(tx, ty) == TileType.Goal && (tx != goalTx || ty != goalTy))
                    {
                        return Result<LevelData>.Fail(
                            $"Stray GOAL tile at ({tx}, {ty}) does not match level.goal ({goalTx}, {goalTy}).");
                    }
                }
            }

            // Normalize authoritative goal cell so reconstructed grid and level.goal always agree.
            grid[goalTy * width + goalTx] = (int)TileType.Goal;

            if (!obj.TryGetValue("parTimeSec", out object? parObj) ||
                !TryGetFiniteDouble(parObj, out double parTimeSec) ||
                parTimeSec < 5.0 ||
                parTimeSec > 600.0)
            {
                return Result<LevelData>.Fail("\"parTimeSec\" must be a finite number between 5 and 600.");
            }

            // Plates
            if (!obj.TryGetValue("plates", out object? platesObj) || !(platesObj is JsonArray platesArr))
            {
                return Result<LevelData>.Fail("\"plates\" must be an array.");
            }
            if (platesArr.Count > MaxPlates)
            {
                return Result<LevelData>.Fail($"\"plates\" exceeds maximum count ({MaxPlates}).");
            }
            HashSet<string> plateIds = new HashSet<string>(StringComparer.Ordinal);
            List<PlateDef> plates = new List<PlateDef>(platesArr.Count);
            for (int i = 0; i < platesArr.Count; i++)
            {
                if (!(platesArr[i] is JsonObject p))
                {
                    return Result<LevelData>.Fail($"plates[{i}] must be an object.");
                }
                p.TryGetValue("id", out object? rawPId);
                Result<string> pId = ValidateEntityId(rawPId, $"plates[{i}].id", plateIds);
                if (!pId.Ok) return Result<LevelData>.Fail(pId.Error ?? "Invalid plate id.");

                if (!p.TryGetValue("tx", out object? pTxObj) || !TryGetFiniteInt(pTxObj, out int pTx) || pTx < 0 || pTx >= width)
                {
                    return Result<LevelData>.Fail($"plates[{i}].tx is out of bounds.");
                }
                if (!p.TryGetValue("ty", out object? pTyObj) || !TryGetFiniteInt(pTyObj, out int pTy) || pTy < 0 || pTy >= height)
                {
                    return Result<LevelData>.Fail($"plates[{i}].ty is out of bounds.");
                }
                if (!p.TryGetValue("widthTiles", out object? pWObj) ||
                    !TryGetFiniteInt(pWObj, out int pW) ||
                    pW < 1 ||
                    pW > 8 ||
                    pTx + pW > width)
                {
                    return Result<LevelData>.Fail($"plates[{i}].widthTiles is invalid or out of bounds.");
                }
                plates.Add(new PlateDef
                {
                    Id = pId.Value,
                    Tx = pTx,
                    Ty = pTy,
                    WidthTiles = pW,
                });
            }

            // Gates
            if (!obj.TryGetValue("gates", out object? gatesObj) || !(gatesObj is JsonArray gatesArr))
            {
                return Result<LevelData>.Fail("\"gates\" must be an array.");
            }
            if (gatesArr.Count > MaxGates)
            {
                return Result<LevelData>.Fail($"\"gates\" exceeds maximum count ({MaxGates}).");
            }
            HashSet<string> gateIds = new HashSet<string>(StringComparer.Ordinal);
            List<GateDef> gates = new List<GateDef>(gatesArr.Count);
            for (int i = 0; i < gatesArr.Count; i++)
            {
                if (!(gatesArr[i] is JsonObject g))
                {
                    return Result<LevelData>.Fail($"gates[{i}] must be an object.");
                }
                g.TryGetValue("id", out object? rawGId);
                Result<string> gId = ValidateEntityId(rawGId, $"gates[{i}].id", gateIds);
                if (!gId.Ok) return Result<LevelData>.Fail(gId.Error ?? "Invalid gate id.");

                if (!g.TryGetValue("tx", out object? gTxObj) || !TryGetFiniteInt(gTxObj, out int gTx) || gTx < 0 || gTx >= width)
                {
                    return Result<LevelData>.Fail($"gates[{i}].tx is out of bounds.");
                }
                if (!g.TryGetValue("ty", out object? gTyObj) || !TryGetFiniteInt(gTyObj, out int gTy) || gTy < 0 || gTy >= height)
                {
                    return Result<LevelData>.Fail($"gates[{i}].ty is out of bounds.");
                }
                if (!g.TryGetValue("heightTiles", out object? gHObj) ||
                    !TryGetFiniteInt(gHObj, out int gH) ||
                    gH < 1 ||
                    gH > 10 ||
                    gTy + gH > height)
                {
                    return Result<LevelData>.Fail($"gates[{i}].heightTiles is invalid or out of bounds.");
                }
                if (!g.TryGetValue("plateId", out object? gPlateObj) ||
                    !(gPlateObj is string gPlateId) ||
                    !plateIds.Contains(gPlateId))
                {
                    return Result<LevelData>.Fail($"gates[{i}].plateId references a missing plate.");
                }
                bool inverted = false;
                if (g.TryGetValue("inverted", out object? gInvObj) && gInvObj != null)
                {
                    if (!(gInvObj is bool invBool))
                    {
                        return Result<LevelData>.Fail($"gates[{i}].inverted must be a boolean.");
                    }
                    inverted = invBool;
                }
                gates.Add(new GateDef
                {
                    Id = gId.Value,
                    Tx = gTx,
                    Ty = gTy,
                    HeightTiles = gH,
                    PlateId = gPlateId,
                    Inverted = inverted,
                });
            }

            // Crystals
            if (!obj.TryGetValue("crystals", out object? crystalsObj) || !(crystalsObj is JsonArray crystalsArr))
            {
                return Result<LevelData>.Fail("\"crystals\" must be an array.");
            }
            if (crystalsArr.Count > MaxCrystals)
            {
                return Result<LevelData>.Fail($"\"crystals\" exceeds maximum count ({MaxCrystals}).");
            }
            HashSet<string> crystalIds = new HashSet<string>(StringComparer.Ordinal);
            List<CrystalDef> crystals = new List<CrystalDef>(crystalsArr.Count);
            for (int i = 0; i < crystalsArr.Count; i++)
            {
                if (!(crystalsArr[i] is JsonObject c))
                {
                    return Result<LevelData>.Fail($"crystals[{i}] must be an object.");
                }
                c.TryGetValue("id", out object? rawCId);
                Result<string> cId = ValidateEntityId(rawCId, $"crystals[{i}].id", crystalIds);
                if (!cId.Ok) return Result<LevelData>.Fail(cId.Error ?? "Invalid crystal id.");

                if (!c.TryGetValue("tx", out object? cTxObj) || !TryGetFiniteInt(cTxObj, out int cTx) || cTx < 0 || cTx >= width)
                {
                    return Result<LevelData>.Fail($"crystals[{i}].tx is out of bounds.");
                }
                if (!c.TryGetValue("ty", out object? cTyObj) || !TryGetFiniteInt(cTyObj, out int cTy) || cTy < 0 || cTy >= height)
                {
                    return Result<LevelData>.Fail($"crystals[{i}].ty is out of bounds.");
                }
                crystals.Add(new CrystalDef
                {
                    Id = cId.Value,
                    Tx = cTx,
                    Ty = cTy,
                });
            }

            // Checkpoints
            if (!obj.TryGetValue("checkpoints", out object? checkpointsObj) || !(checkpointsObj is JsonArray checkpointsArr))
            {
                return Result<LevelData>.Fail("\"checkpoints\" must be an array.");
            }
            if (checkpointsArr.Count > MaxCheckpoints)
            {
                return Result<LevelData>.Fail($"\"checkpoints\" exceeds maximum count ({MaxCheckpoints}).");
            }
            HashSet<string> checkpointIds = new HashSet<string>(StringComparer.Ordinal);
            List<CheckpointDef> checkpoints = new List<CheckpointDef>(checkpointsArr.Count);
            for (int i = 0; i < checkpointsArr.Count; i++)
            {
                if (!(checkpointsArr[i] is JsonObject cp))
                {
                    return Result<LevelData>.Fail($"checkpoints[{i}] must be an object.");
                }
                cp.TryGetValue("id", out object? rawCpId);
                Result<string> cpId = ValidateEntityId(rawCpId, $"checkpoints[{i}].id", checkpointIds);
                if (!cpId.Ok) return Result<LevelData>.Fail(cpId.Error ?? "Invalid checkpoint id.");

                if (!cp.TryGetValue("tx", out object? cpTxObj) || !TryGetFiniteInt(cpTxObj, out int cpTx) || cpTx < 0 || cpTx >= width)
                {
                    return Result<LevelData>.Fail($"checkpoints[{i}].tx is out of bounds.");
                }
                if (!cp.TryGetValue("ty", out object? cpTyObj) || !TryGetFiniteInt(cpTyObj, out int cpTy) || cpTy < 0 || cpTy >= height)
                {
                    return Result<LevelData>.Fail($"checkpoints[{i}].ty is out of bounds.");
                }
                checkpoints.Add(new CheckpointDef
                {
                    Id = cpId.Value,
                    Tx = cpTx,
                    Ty = cpTy,
                });
            }

            // Enemies
            if (!obj.TryGetValue("enemies", out object? enemiesObj) || !(enemiesObj is JsonArray enemiesArr))
            {
                return Result<LevelData>.Fail("\"enemies\" must be an array.");
            }
            if (enemiesArr.Count > MaxEnemies)
            {
                return Result<LevelData>.Fail($"\"enemies\" exceeds maximum count ({MaxEnemies}).");
            }
            HashSet<string> enemyIds = new HashSet<string>(StringComparer.Ordinal);
            List<EnemyDef> enemies = new List<EnemyDef>(enemiesArr.Count);
            for (int i = 0; i < enemiesArr.Count; i++)
            {
                if (!(enemiesArr[i] is JsonObject e))
                {
                    return Result<LevelData>.Fail($"enemies[{i}] must be an object.");
                }
                e.TryGetValue("id", out object? rawEId);
                Result<string> eId = ValidateEntityId(rawEId, $"enemies[{i}].id", enemyIds);
                if (!eId.Ok) return Result<LevelData>.Fail(eId.Error ?? "Invalid enemy id.");

                if (!e.TryGetValue("kind", out object? eKindObj) ||
                    !(eKindObj is string eKindStr) ||
                    !TryParseEnemyKind(eKindStr, out EnemyKind eKind))
                {
                    return Result<LevelData>.Fail($"enemies[{i}].kind must be turret, shield, or stalker.");
                }
                if (!e.TryGetValue("tx", out object? eTxObj) || !TryGetFiniteInt(eTxObj, out int eTx) || eTx < 0 || eTx >= width)
                {
                    return Result<LevelData>.Fail($"enemies[{i}].tx is out of bounds.");
                }
                if (!e.TryGetValue("ty", out object? eTyObj) || !TryGetFiniteInt(eTyObj, out int eTy) || eTy < 0 || eTy >= height)
                {
                    return Result<LevelData>.Fail($"enemies[{i}].ty is out of bounds.");
                }

                int? patrolRange = null;
                if (e.TryGetValue("patrolRange", out object? prObj) && prObj != null)
                {
                    if (!TryGetFiniteDouble(prObj, out double prVal) || prVal < 0 || prVal > width)
                    {
                        return Result<LevelData>.Fail($"enemies[{i}].patrolRange is invalid.");
                    }
                    patrolRange = (int)Math.Round(prVal);
                }

                int? facing = null;
                if (e.TryGetValue("facing", out object? fObj) && fObj != null)
                {
                    if (!TryGetFiniteInt(fObj, out int fVal) || (fVal != -1 && fVal != 1))
                    {
                        return Result<LevelData>.Fail($"enemies[{i}].facing must be -1 or 1.");
                    }
                    facing = fVal;
                }

                enemies.Add(new EnemyDef
                {
                    Id = eId.Value,
                    Kind = eKind,
                    Tx = eTx,
                    Ty = eTy,
                    PatrolRange = patrolRange,
                    Facing = facing,
                });
            }

            // Boss
            BossDef? boss = null;
            if (obj.TryGetValue("boss", out object? bossObj) && bossObj != null)
            {
                if (!(bossObj is JsonObject b))
                {
                    return Result<LevelData>.Fail("\"boss\" must be null or an object.");
                }
                HashSet<string> bossIds = new HashSet<string>(StringComparer.Ordinal);
                b.TryGetValue("id", out object? rawBId);
                Result<string> bId = ValidateEntityId(rawBId, "boss.id", bossIds);
                if (!bId.Ok) return Result<LevelData>.Fail(bId.Error ?? "Invalid boss id.");

                if (!b.TryGetValue("tx", out object? bTxObj) || !TryGetFiniteInt(bTxObj, out int bTx) || bTx < 1 || bTx > width - 2)
                {
                    return Result<LevelData>.Fail("boss.tx is out of bounds.");
                }
                if (!b.TryGetValue("ty", out object? bTyObj) || !TryGetFiniteInt(bTyObj, out int bTy) || bTy < 1 || bTy > height - 2)
                {
                    return Result<LevelData>.Fail("boss.ty is out of bounds.");
                }
                if (!b.TryGetValue("arenaLeftTx", out object? leftObj) ||
                    !b.TryGetValue("arenaRightTx", out object? rightObj) ||
                    !TryGetFiniteInt(leftObj, out int leftTx) ||
                    !TryGetFiniteInt(rightObj, out int rightTx) ||
                    leftTx < 1 ||
                    leftTx >= rightTx ||
                    rightTx > width - 2)
                {
                    return Result<LevelData>.Fail("boss arena bounds must satisfy 1 <= arenaLeftTx < arenaRightTx <= width - 2.");
                }

                boss = new BossDef
                {
                    Id = bId.Value,
                    Tx = bTx,
                    Ty = bTy,
                    ArenaLeftTx = leftTx,
                    ArenaRightTx = rightTx,
                };
            }

            // Hints
            if (!obj.TryGetValue("hints", out object? hintsObj) || !(hintsObj is JsonArray hintsArr))
            {
                return Result<LevelData>.Fail("\"hints\" must be an array.");
            }
            if (hintsArr.Count > MaxHints)
            {
                return Result<LevelData>.Fail($"\"hints\" exceeds maximum count ({MaxHints}).");
            }
            List<HintDef> hints = new List<HintDef>(hintsArr.Count);
            for (int i = 0; i < hintsArr.Count; i++)
            {
                if (!(hintsArr[i] is JsonObject h))
                {
                    return Result<LevelData>.Fail($"hints[{i}] must be an object.");
                }
                if (!h.TryGetValue("tx", out object? hTxObj) || !TryGetFiniteInt(hTxObj, out int hTx) || hTx < 0 || hTx >= width)
                {
                    return Result<LevelData>.Fail($"hints[{i}].tx is out of bounds.");
                }
                if (!h.TryGetValue("ty", out object? hTyObj) || !TryGetFiniteInt(hTyObj, out int hTy) || hTy < 0 || hTy >= height)
                {
                    return Result<LevelData>.Fail($"hints[{i}].ty is out of bounds.");
                }
                h.TryGetValue("text", out object? rawText);
                Result<string> textRes = ValidateSafeString(rawText, $"hints[{i}].text", 80);
                if (!textRes.Ok) return Result<LevelData>.Fail(textRes.Error ?? "Invalid hint text.");

                hints.Add(new HintDef
                {
                    Tx = hTx,
                    Ty = hTy,
                    Text = textRes.Value,
                });
            }

            LevelData reconstructed = new LevelData
            {
                Version = 1,
                Id = idRes.Value,
                Name = nameRes.Value,
                Subtitle = subtitleRes.Value,
                Width = width,
                Height = height,
                Grid = grid,
                Spawn = new GridPos(spawnTx, spawnTy),
                Goal = new GridPos(goalTx, goalTy),
                Plates = plates,
                Gates = gates,
                Crystals = crystals,
                Checkpoints = checkpoints,
                Enemies = enemies,
                Boss = boss,
                Hints = hints,
                ParTimeSec = (float)parTimeSec,
            };

            // Validate full player bounding box safety for spawn and all checkpoints against ALL gates
            // (including inverted gates, which start open but can close during gameplay).
            List<SolidRect> allGateSolids = new List<SolidRect>(gates.Count);
            for (int i = 0; i < gates.Count; i++)
            {
                GateDef g = gates[i];
                allGateSolids.Add(new SolidRect(
                    g.Tx * GameConstants.TileSize,
                    g.Ty * GameConstants.TileSize,
                    GameConstants.TileSize,
                    g.HeightTiles * GameConstants.TileSize));
            }

            RectF spawnRect = PlayerBoundingBoxAtTile(spawnTx, spawnTy);
            RectF goalRect = new RectF(
                goalTx * GameConstants.TileSize,
                goalTy * GameConstants.TileSize,
                GameConstants.TileSize,
                GameConstants.TileSize);

            if (Physics2D.RectOverlap(spawnRect, goalRect))
            {
                return Result<LevelData>.Fail("\"spawn\" player bounds cannot overlap \"goal\".");
            }
            if (Physics2D.OverlapsAnySolid(reconstructed, allGateSolids, spawnRect.X, spawnRect.Y, spawnRect.W, spawnRect.H) ||
                Physics2D.IsPointOrRectOnSpike(reconstructed, spawnRect))
            {
                return Result<LevelData>.Fail("\"spawn\" player bounding box overlaps SOLID, SPIKE, or a gate.");
            }

            for (int i = 0; i < checkpoints.Count; i++)
            {
                CheckpointDef cp = checkpoints[i];
                RectF cpRect = PlayerBoundingBoxAtTile(cp.Tx, cp.Ty);
                if (Physics2D.OverlapsAnySolid(reconstructed, allGateSolids, cpRect.X, cpRect.Y, cpRect.W, cpRect.H) ||
                    Physics2D.IsPointOrRectOnSpike(reconstructed, cpRect))
                {
                    return Result<LevelData>.Fail(
                        $"checkpoints[{i}] player bounding box overlaps SOLID, SPIKE, or a gate.");
                }
            }

            return Result<LevelData>.Success(reconstructed);
        }

        public static JsonObject LevelToJsonObject(LevelData level)
        {
            JsonObject obj = new JsonObject();
            obj.Set("version", level.Version);
            obj.Set("id", level.Id ?? string.Empty);
            obj.Set("name", level.Name ?? string.Empty);
            obj.Set("subtitle", level.Subtitle ?? string.Empty);
            obj.Set("width", level.Width);
            obj.Set("height", level.Height);

            JsonArray gridArr = new JsonArray(level.Grid != null ? level.Grid.Length : 0);
            if (level.Grid != null)
            {
                for (int i = 0; i < level.Grid.Length; i++)
                {
                    gridArr.Add(level.Grid[i]);
                }
            }
            obj.Set("grid", gridArr);

            JsonObject spawnObj = new JsonObject();
            spawnObj.Set("tx", level.Spawn.Tx);
            spawnObj.Set("ty", level.Spawn.Ty);
            obj.Set("spawn", spawnObj);

            JsonObject goalObj = new JsonObject();
            goalObj.Set("tx", level.Goal.Tx);
            goalObj.Set("ty", level.Goal.Ty);
            obj.Set("goal", goalObj);

            JsonArray platesArr = new JsonArray(level.Plates != null ? level.Plates.Count : 0);
            if (level.Plates != null)
            {
                for (int i = 0; i < level.Plates.Count; i++)
                {
                    PlateDef p = level.Plates[i];
                    JsonObject po = new JsonObject();
                    po.Set("id", p.Id ?? string.Empty);
                    po.Set("tx", p.Tx);
                    po.Set("ty", p.Ty);
                    po.Set("widthTiles", p.WidthTiles);
                    platesArr.Add(po);
                }
            }
            obj.Set("plates", platesArr);

            JsonArray gatesArr = new JsonArray(level.Gates != null ? level.Gates.Count : 0);
            if (level.Gates != null)
            {
                for (int i = 0; i < level.Gates.Count; i++)
                {
                    GateDef g = level.Gates[i];
                    JsonObject go = new JsonObject();
                    go.Set("id", g.Id ?? string.Empty);
                    go.Set("tx", g.Tx);
                    go.Set("ty", g.Ty);
                    go.Set("heightTiles", g.HeightTiles);
                    go.Set("plateId", g.PlateId ?? string.Empty);
                    if (g.Inverted)
                    {
                        go.Set("inverted", true);
                    }
                    gatesArr.Add(go);
                }
            }
            obj.Set("gates", gatesArr);

            JsonArray crystalsArr = new JsonArray(level.Crystals != null ? level.Crystals.Count : 0);
            if (level.Crystals != null)
            {
                for (int i = 0; i < level.Crystals.Count; i++)
                {
                    CrystalDef c = level.Crystals[i];
                    JsonObject co = new JsonObject();
                    co.Set("id", c.Id ?? string.Empty);
                    co.Set("tx", c.Tx);
                    co.Set("ty", c.Ty);
                    crystalsArr.Add(co);
                }
            }
            obj.Set("crystals", crystalsArr);

            JsonArray checkpointsArr = new JsonArray(level.Checkpoints != null ? level.Checkpoints.Count : 0);
            if (level.Checkpoints != null)
            {
                for (int i = 0; i < level.Checkpoints.Count; i++)
                {
                    CheckpointDef cp = level.Checkpoints[i];
                    JsonObject cpo = new JsonObject();
                    cpo.Set("id", cp.Id ?? string.Empty);
                    cpo.Set("tx", cp.Tx);
                    cpo.Set("ty", cp.Ty);
                    checkpointsArr.Add(cpo);
                }
            }
            obj.Set("checkpoints", checkpointsArr);

            JsonArray enemiesArr = new JsonArray(level.Enemies != null ? level.Enemies.Count : 0);
            if (level.Enemies != null)
            {
                for (int i = 0; i < level.Enemies.Count; i++)
                {
                    EnemyDef e = level.Enemies[i];
                    JsonObject eo = new JsonObject();
                    eo.Set("id", e.Id ?? string.Empty);
                    eo.Set("kind", EnemyKindToString(e.Kind));
                    eo.Set("tx", e.Tx);
                    eo.Set("ty", e.Ty);
                    if (e.PatrolRange.HasValue)
                    {
                        eo.Set("patrolRange", e.PatrolRange.Value);
                    }
                    if (e.Facing.HasValue)
                    {
                        eo.Set("facing", e.Facing.Value);
                    }
                    enemiesArr.Add(eo);
                }
            }
            obj.Set("enemies", enemiesArr);

            if (level.Boss != null)
            {
                JsonObject bo = new JsonObject();
                bo.Set("id", level.Boss.Id ?? string.Empty);
                bo.Set("tx", level.Boss.Tx);
                bo.Set("ty", level.Boss.Ty);
                bo.Set("arenaLeftTx", level.Boss.ArenaLeftTx);
                bo.Set("arenaRightTx", level.Boss.ArenaRightTx);
                obj.Set("boss", bo);
            }
            else
            {
                obj.Set("boss", null);
            }

            JsonArray hintsArr = new JsonArray(level.Hints != null ? level.Hints.Count : 0);
            if (level.Hints != null)
            {
                for (int i = 0; i < level.Hints.Count; i++)
                {
                    HintDef h = level.Hints[i];
                    JsonObject ho = new JsonObject();
                    ho.Set("tx", h.Tx);
                    ho.Set("ty", h.Ty);
                    ho.Set("text", h.Text ?? string.Empty);
                    hintsArr.Add(ho);
                }
            }
            obj.Set("hints", hintsArr);

            obj.Set("parTimeSec", level.ParTimeSec);
            return obj;
        }

        public static string LevelToJson(LevelData level, bool pretty = true)
        {
            return SafeJson.Stringify(LevelToJsonObject(level), pretty);
        }

        public static string GetSampleCustomLevelJson()
        {
            const int width = 26;
            const int height = 14;
            string[] rows =
            {
                "##########################",
                "#                        #",
                "#                        #",
                "#                        #",
                "#                        #",
                "#                        #",
                "#                    === #",
                "#                        #",
                "#            ====      G #",
                "#         #       #  #####",
                "#         #       #  #####",
                "#    ^^   #       #  #####",
                "##########################",
                "##########################",
            };

            int[] grid = new int[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = rows[y];
                for (int x = 0; x < width; x++)
                {
                    char ch = row[x];
                    TileType tile;
                    if (ch == '#') tile = TileType.Solid;
                    else if (ch == '^') tile = TileType.Spike;
                    else if (ch == '=') tile = TileType.OneWay;
                    else if (ch == 'G') tile = TileType.Goal;
                    else tile = TileType.Empty;
                    grid[y * width + x] = (int)tile;
                }
            }

            LevelData sample = new LevelData
            {
                Version = 1,
                Id = "custom-sample-1",
                Name = "残影试炼 · Sample",
                Subtitle = "Custom Echo Showcase",
                Width = width,
                Height = height,
                Grid = grid,
                Spawn = new GridPos(2, 11),
                Goal = new GridPos(23, 8),
                Plates = new List<PlateDef>
                {
                    new PlateDef { Id = "p1", Tx = 13, Ty = 11, WidthTiles = 2 },
                },
                Gates = new List<GateDef>
                {
                    new GateDef { Id = "g1", Tx = 19, Ty = 9, HeightTiles = 3, PlateId = "p1" },
                },
                Crystals = new List<CrystalDef>
                {
                    new CrystalDef { Id = "c1", Tx = 10, Ty = 7 },
                },
                Checkpoints = new List<CheckpointDef>(),
                Enemies = new List<EnemyDef>
                {
                    new EnemyDef { Id = "t1", Kind = EnemyKind.Turret, Tx = 21, Ty = 5, Facing = -1 },
                },
                Boss = null,
                Hints = new List<HintDef>
                {
                    new HintDef { Tx = 3, Ty = 9, Text = "E 录制残影踩压机关 · 冲刺夺晶" },
                },
                ParTimeSec = 20f,
            };

            return LevelToJson(sample, true);
        }
    }
}
