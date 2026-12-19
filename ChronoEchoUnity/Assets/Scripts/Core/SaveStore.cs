#nullable enable
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ChronoEcho.Core
{
    public interface ISaveStorage
    {
        string? GetItem(string key);
        void SetItem(string key, string value);
    }

    /// <summary>
    /// Pure C# persistence abstraction matching src/storage/saveStore.ts.
    /// Zero UnityEngine / System.Text.Json dependencies.
    /// </summary>
    public static class SaveStore
    {
        public const string StorageKey = "chrono_echo_save_v1";
        private const int MaxCustomLevels = 5;
        private const int MaxSaveJsonBytes = 524288;
        private const int MaxSaveJsonDepth = 10;

        private static readonly HashSet<string> ForbiddenKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "__proto__",
            "constructor",
            "prototype",
            "toString",
            "valueOf",
            "hasOwnProperty",
        };

        private static readonly Regex StageIdRe = new Regex("^[a-zA-Z0-9_-]{1,32}$", RegexOptions.CultureInvariant);

        public static SaveData CreateDefaultSaveData()
        {
            return new SaveData
            {
                Version = 1,
                Muted = false,
                Volume = 0.7f,
                Stages = new Dictionary<string, StageRecord>(StringComparer.Ordinal),
                CustomLevels = new List<LevelData>(),
            };
        }

        private static bool TryParseRank(object? value, out RankGrade rank)
        {
            rank = RankGrade.C;
            if (!(value is string str))
            {
                return false;
            }
            switch (str)
            {
                case "S": rank = RankGrade.S; return true;
                case "A": rank = RankGrade.A; return true;
                case "B": rank = RankGrade.B; return true;
                case "C": rank = RankGrade.C; return true;
                default: return false;
            }
        }

        private static string RankToString(RankGrade rank)
        {
            switch (rank)
            {
                case RankGrade.S: return "S";
                case RankGrade.A: return "A";
                case RankGrade.B: return "B";
                case RankGrade.C: return "C";
                default: return "C";
            }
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

        public static SaveData LoadSaveData(ISaveStorage? storage)
        {
            try
            {
                if (storage == null)
                {
                    return CreateDefaultSaveData();
                }

                string? rawText = storage.GetItem(StorageKey);
                if (string.IsNullOrWhiteSpace(rawText))
                {
                    return CreateDefaultSaveData();
                }

                // Allow default forbidden key filtering while also explicitly skipping reserved IDs below.
                Result<object?> parsedRes = SafeJson.Parse(rawText, MaxSaveJsonBytes, MaxSaveJsonDepth);
                if (!parsedRes.Ok || !(parsedRes.Value is JsonObject parsed))
                {
                    return CreateDefaultSaveData();
                }

                if (!parsed.TryGetValue("version", out object? versionObj) ||
                    !TryGetFiniteInt(versionObj, out int version) ||
                    version != 1)
                {
                    return CreateDefaultSaveData();
                }

                bool muted = parsed.TryGetValue("muted", out object? mutedObj) && mutedObj is bool m && m;

                double rawVolume = 0.7;
                if (parsed.TryGetValue("volume", out object? volObj) && TryGetFiniteDouble(volObj, out double parsedVol))
                {
                    rawVolume = parsedVol;
                }
                float volume = (float)Math.Min(1.0, Math.Max(0.0, rawVolume));

                Dictionary<string, StageRecord> stages = new Dictionary<string, StageRecord>(StringComparer.Ordinal);
                if (parsed.TryGetValue("stages", out object? stagesObj) && stagesObj is JsonObject stagesMap)
                {
                    IReadOnlyList<string> keys = stagesMap.Keys;
                    for (int i = 0; i < keys.Count; i++)
                    {
                        string key = keys[i];
                        if (ForbiddenKeys.Contains(key) || !StageIdRe.IsMatch(key))
                        {
                            continue;
                        }
                        if (!(stagesMap[key] is JsonObject entry))
                        {
                            continue;
                        }

                        if (!entry.TryGetValue("bestTimeSec", out object? timeObj) ||
                            !TryGetFiniteDouble(timeObj, out double bestTimeSec) ||
                            bestTimeSec <= 0.0)
                        {
                            continue;
                        }
                        if (!entry.TryGetValue("bestRank", out object? rankObj) ||
                            !TryParseRank(rankObj, out RankGrade bestRank))
                        {
                            continue;
                        }
                        if (!entry.TryGetValue("deathless", out object? deathlessObj) ||
                            !(deathlessObj is bool deathless))
                        {
                            continue;
                        }
                        if (!entry.TryGetValue("bestParries", out object? parriesObj) ||
                            !TryGetFiniteInt(parriesObj, out int bestParries) ||
                            bestParries < 0)
                        {
                            continue;
                        }

                        stages[key] = new StageRecord
                        {
                            BestTimeSec = (float)bestTimeSec,
                            BestRank = bestRank,
                            Deathless = deathless,
                            BestParries = bestParries,
                        };
                    }
                }

                List<LevelData> customLevels = new List<LevelData>();
                if (parsed.TryGetValue("customLevels", out object? customObj) && customObj is JsonArray customArr)
                {
                    for (int i = 0; i < customArr.Count && customLevels.Count < MaxCustomLevels; i++)
                    {
                        Result<LevelData> res = LevelValidator.ValidateLevel(customArr[i]);
                        if (res.Ok)
                        {
                            customLevels.Add(res.Value);
                        }
                    }
                }

                return new SaveData
                {
                    Version = 1,
                    Muted = muted,
                    Volume = volume,
                    Stages = stages,
                    CustomLevels = customLevels,
                };
            }
            catch
            {
                return CreateDefaultSaveData();
            }
        }

        public static bool SaveSaveData(SaveData? data, ISaveStorage? storage)
        {
            try
            {
                if (data == null || storage == null)
                {
                    return false;
                }

                JsonObject root = new JsonObject();
                root.Set("version", 1);
                root.Set("muted", data.Muted);
                root.Set("volume", Math.Min(1f, Math.Max(0f, float.IsNaN(data.Volume) || float.IsInfinity(data.Volume) ? 0.7f : data.Volume)));

                JsonObject stagesObj = new JsonObject();
                if (data.Stages != null)
                {
                    foreach (KeyValuePair<string, StageRecord> kv in data.Stages)
                    {
                        if (ForbiddenKeys.Contains(kv.Key) || !StageIdRe.IsMatch(kv.Key) || kv.Value == null)
                        {
                            continue;
                        }
                        JsonObject recObj = new JsonObject();
                        recObj.Set("bestTimeSec", kv.Value.BestTimeSec);
                        recObj.Set("bestRank", RankToString(kv.Value.BestRank));
                        recObj.Set("deathless", kv.Value.Deathless);
                        recObj.Set("bestParries", kv.Value.BestParries);
                        stagesObj.Set(kv.Key, recObj);
                    }
                }
                root.Set("stages", stagesObj);

                JsonArray customArr = new JsonArray();
                if (data.CustomLevels != null)
                {
                    for (int i = 0; i < data.CustomLevels.Count && customArr.Count < MaxCustomLevels; i++)
                    {
                        LevelData lvl = data.CustomLevels[i];
                        if (lvl != null)
                        {
                            customArr.Add(LevelValidator.LevelToJsonObject(lvl));
                        }
                    }
                }
                root.Set("customLevels", customArr);

                storage.SetItem(StorageKey, SafeJson.Stringify(root, false));
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static (SaveData Updated, bool IsNewBest) RecordStageCompletion(
            SaveData data,
            string stageId,
            double timeSec,
            RankGrade rank,
            int deaths,
            int parries)
        {
            float safeTime = !double.IsNaN(timeSec) && !double.IsInfinity(timeSec) && timeSec > 0.0
                ? (float)timeSec
                : 0.01f;
            int safeParries = parries > 0 ? parries : 0;
            bool safeDeathless = deaths == 0;

            StageRecord? prev = null;
            if (data.Stages != null && !string.IsNullOrEmpty(stageId) && data.Stages.TryGetValue(stageId, out StageRecord? existing))
            {
                prev = existing;
            }

            bool isNewBest;
            StageRecord nextRecord;

            if (prev == null)
            {
                isNewBest = true;
                nextRecord = new StageRecord
                {
                    BestTimeSec = safeTime,
                    BestRank = rank,
                    Deathless = safeDeathless,
                    BestParries = safeParries,
                };
            }
            else
            {
                bool faster = safeTime < prev.BestTimeSec;
                bool betterRank = GameConstants.GetRankOrder(rank) > GameConstants.GetRankOrder(prev.BestRank);
                isNewBest = faster || betterRank;
                nextRecord = new StageRecord
                {
                    BestTimeSec = faster ? safeTime : prev.BestTimeSec,
                    BestRank = betterRank ? rank : prev.BestRank,
                    Deathless = prev.Deathless || safeDeathless,
                    BestParries = safeParries > prev.BestParries ? safeParries : prev.BestParries,
                };
            }

            Dictionary<string, StageRecord> nextStages = new Dictionary<string, StageRecord>(StringComparer.Ordinal);
            if (data.Stages != null)
            {
                foreach (KeyValuePair<string, StageRecord> kv in data.Stages)
                {
                    nextStages[kv.Key] = new StageRecord
                    {
                        BestTimeSec = kv.Value.BestTimeSec,
                        BestRank = kv.Value.BestRank,
                        Deathless = kv.Value.Deathless,
                        BestParries = kv.Value.BestParries,
                    };
                }
            }

            if (!string.IsNullOrEmpty(stageId) && !ForbiddenKeys.Contains(stageId) && StageIdRe.IsMatch(stageId))
            {
                nextStages[stageId] = nextRecord;
            }

            List<LevelData> nextCustom = new List<LevelData>();
            if (data.CustomLevels != null)
            {
                for (int i = 0; i < data.CustomLevels.Count && nextCustom.Count < MaxCustomLevels; i++)
                {
                    nextCustom.Add(data.CustomLevels[i]);
                }
            }

            SaveData updated = new SaveData
            {
                Version = 1,
                Muted = data.Muted,
                Volume = data.Volume,
                Stages = nextStages,
                CustomLevels = nextCustom,
            };

            return (updated, isNewBest);
        }
    }
}
