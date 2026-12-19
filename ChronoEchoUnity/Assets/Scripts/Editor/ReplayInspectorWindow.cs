using System.Collections.Generic;
using ChronoEcho.Core;
using ChronoEcho.Presentation;
using UnityEditor;
using UnityEngine;

namespace ChronoEcho.Editor
{
    /// <summary>
    /// Unity EditorWindow running multi-Hz (30 / 60 / 144 Hz) determinism verification
    /// across all 4 BuiltinStages plus the active PlayMode recording when playing.
    /// </summary>
    public sealed class ReplayInspectorWindow : EditorWindow
    {
        private sealed class StageRow
        {
            public string Label = string.Empty;
            public DeterminismReport Report;
        }

        private readonly List<StageRow> _rows = new List<StageRow>(5);
        private int _showcaseTicks = 360;
        private Vector2 _scroll;
        private bool _allPassed;

        [MenuItem("CHRONO-ECHO/3. Determinism Verifier (30-60-144Hz)", false, 30)]
        public static void OpenWindow()
        {
            ReplayInspectorWindow win = GetWindow<ReplayInspectorWindow>("Determinism Verifier");
            win.minSize = new Vector2(720f, 440f);
            win.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("CHRONO-ECHO // Multi-Hz Determinism Verifier (30 / 60 / 144 Hz)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Runs the 120Hz fixed-step Core simulation under 30Hz, 60Hz, and 144Hz frame cadences and asserts bit-identical FNV-1a world state hashes at every tick.",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            _showcaseTicks = EditorGUILayout.IntSlider("Showcase Ticks", _showcaseTicks, 60, 1200);
            if (GUILayout.Button("Verify All 4 Builtin Stages", GUILayout.Height(26f), GUILayout.Width(190f)))
            {
                RunAllBuiltinVerification();
            }

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Verify Live PlayMode", GUILayout.Height(26f), GUILayout.Width(160f)))
                {
                    RunLivePlayModeVerification();
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);

            if (_rows.Count > 0)
            {
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = _allPassed
                    ? new Color(0.22f, 0.78f, 0.58f, 1f)
                    : new Color(0.92f, 0.30f, 0.30f, 1f);
                EditorGUILayout.HelpBox(
                    _allPassed
                        ? "ALL VERIFIED SUITES PASSED — 30Hz / 60Hz / 144Hz state hashes are bit-identical."
                        : "DETERMINISM FAILURE DETECTED — inspect rows below.",
                    _allPassed ? MessageType.Info : MessageType.Error);
                GUI.backgroundColor = prevBg;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            for (int i = 0; i < _rows.Count; i++)
            {
                DrawReportRow(_rows[i]);
                EditorGUILayout.Space(4f);
            }
            EditorGUILayout.EndScrollView();
        }

        private void RunAllBuiltinVerification()
        {
            _rows.Clear();
            List<InputFrame> showcaseInputs = ReplayVerifier.CreateShowcaseReplayInputs(_showcaseTicks);

            for (int i = 0; i < BuiltinLevels.BuiltinStages.Count; i++)
            {
                LevelData stage = BuiltinLevels.BuiltinStages[i];
                ReplayData replay = new ReplayData
                {
                    LevelId = stage.Id,
                    Seed = GameConstants.DefaultSeed,
                    Ticks = showcaseInputs.Count,
                    Inputs = showcaseInputs,
                    FinalHash = 0u,
                    Truncated = false,
                };

                DeterminismReport report = ReplayVerifier.VerifyMultiHzDeterminism(
                    stage.Clone(),
                    replay,
                    DeterminismSource.Showcase);

                _rows.Add(new StageRow
                {
                    Label = "STAGE 0" + (i + 1) + " · " + stage.Id + " (" + stage.Name + ")",
                    Report = report,
                });
            }

            if (Application.isPlaying)
            {
                AppendLivePlayModeRow();
            }

            RecomputeAllPassed();
        }

        private void RunLivePlayModeVerification()
        {
            _rows.Clear();
            AppendLivePlayModeRow();
            RecomputeAllPassed();
        }

        private void AppendLivePlayModeRow()
        {
            GameBootstrap bootstrap = FindObjectOfType<GameBootstrap>();
            if (bootstrap == null || bootstrap.Engine == null)
            {
                Debug.LogWarning("[CHRONO-ECHO] No active GameBootstrap in PlayMode.");
                return;
            }

            DeterminismReport liveReport = bootstrap.Engine.VerifyDeterminism();
            _rows.Add(new StageRow
            {
                Label = "LIVE PLAYMODE · " + liveReport.LevelId + " (" + liveReport.Source + ")",
                Report = liveReport,
            });
        }

        private void RecomputeAllPassed()
        {
            _allPassed = _rows.Count > 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Report == null || !_rows[i].Report.Passed)
                {
                    _allPassed = false;
                    break;
                }
            }
        }

        private static void DrawReportRow(StageRow row)
        {
            DeterminismReport r = row.Report;
            if (r == null) return;

            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = r.Passed
                ? new Color(0.18f, 0.36f, 0.32f, 1f)
                : new Color(0.45f, 0.16f, 0.18f, 1f);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUI.backgroundColor = prevBg;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(row.Label, EditorStyles.boldLabel);
            GUIStyle badge = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = r.Passed ? new Color(0.35f, 0.95f, 0.72f, 1f) : new Color(1f, 0.42f, 0.42f, 1f) },
            };
            EditorGUILayout.LabelField(r.Passed ? "PASS" : "FAIL", badge, GUILayout.Width(60f));
            EditorGUILayout.EndHorizontal();

            string recMatch = r.MatchesRecording.HasValue
                ? (r.MatchesRecording.Value ? "MATCH" : "MISMATCH")
                : "N/A";
            string firstDiv = r.FirstDivergenceTick.HasValue
                ? ("Tick " + r.FirstDivergenceTick.Value)
                : "None";

            EditorGUILayout.LabelField(
                "Source: " + r.Source +
                "   |   Ticks: " + r.TicksVerified +
                "   |   Cadence: " + (r.CadenceConsistent ? "CONSISTENT" : "DIVERGED") +
                "   |   RecMatch: " + recMatch +
                "   |   FirstDiv: " + firstDiv +
                "   |   Step P99: " + r.StepP99Ms.ToString("F4") + " ms");

            string h30 = r.Hashes != null ? r.Hashes.Hz30 : "-";
            string h60 = r.Hashes != null ? r.Hashes.Hz60 : "-";
            string h144 = r.Hashes != null ? r.Hashes.Hz144 : "-";
            EditorGUILayout.SelectableLabel("30Hz: " + h30 + "   |   60Hz: " + h60 + "   |   144Hz: " + h144, EditorStyles.miniLabel, GUILayout.Height(16f));

            if (!string.IsNullOrEmpty(r.Error))
            {
                EditorGUILayout.HelpBox(r.Error, MessageType.Error);
            }

            EditorGUILayout.EndVertical();
        }
    }
}
