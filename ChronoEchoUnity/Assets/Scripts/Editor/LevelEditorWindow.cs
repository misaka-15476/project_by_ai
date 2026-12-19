using ChronoEcho.Core;
using ChronoEcho.Presentation;
using UnityEditor;
using UnityEngine;

namespace ChronoEcho.Editor
{
    /// <summary>
    /// Unity EditorWindow for editing, security-validating, exporting, and hot-applying
    /// custom Level JSON directly through ChronoEcho.Core.LevelValidator.
    /// </summary>
    public sealed class LevelEditorWindow : EditorWindow
    {
        private string _jsonText = string.Empty;
        private Vector2 _scrollPos;
        private bool _hasValidated;
        private bool _isValid;
        private string _statusMessage = "Paste Level JSON or click 'Load Sample JSON' to validate.";
        private LevelData _validatedLevel;
        private int _selectedBuiltinIndex;

        [MenuItem("CHRONO-ECHO/2. Level JSON Validator", false, 20)]
        public static void OpenWindow()
        {
            LevelEditorWindow win = GetWindow<LevelEditorWindow>("Level JSON Validator");
            win.minSize = new Vector2(560f, 480f);
            win.Show();
        }

        private void OnEnable()
        {
            if (string.IsNullOrEmpty(_jsonText))
            {
                _jsonText = LevelValidator.GetSampleCustomLevelJson();
                RunValidation();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("CHRONO-ECHO // Level JSON Security & Schema Validator", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Validates custom JSON against LevelValidator (prototype-pollution keys __proto__/constructor/prototype, max depth 8, 64KB cap, spawn/checkpoint spike & gate safety, XSS/URL scrubbing).",
                MessageType.Info);

            // Row 1: Load Presets
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Load Sample JSON", GUILayout.Height(24f)))
            {
                _jsonText = LevelValidator.GetSampleCustomLevelJson();
                RunValidation();
                GUI.FocusControl(null);
            }

            if (GUILayout.Button("New Blank Level", GUILayout.Height(24f)))
            {
                _jsonText = LevelValidator.LevelToJson(BuiltinLevels.CreateBlankEditableLevel(), true);
                RunValidation();
                GUI.FocusControl(null);
            }

            string[] stageNames = new string[BuiltinLevels.BuiltinStages.Count];
            for (int i = 0; i < BuiltinLevels.BuiltinStages.Count; i++)
            {
                LevelData s = BuiltinLevels.BuiltinStages[i];
                stageNames[i] = s.Id + " (" + s.Name + ")";
            }
            _selectedBuiltinIndex = EditorGUILayout.Popup(_selectedBuiltinIndex, stageNames, GUILayout.Width(175f));
            if (GUILayout.Button("Load Builtin", GUILayout.Height(24f), GUILayout.Width(95f)))
            {
                LevelData stage = BuiltinLevels.BuiltinStages[_selectedBuiltinIndex];
                _jsonText = LevelValidator.LevelToJson(stage, true);
                RunValidation();
                GUI.FocusControl(null);
            }
            EditorGUILayout.EndHorizontal();

            // Row 2: Actions
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate Now", GUILayout.Height(24f)))
            {
                RunValidation();
            }
            if (GUILayout.Button("Format / Export Pretty JSON", GUILayout.Height(24f)))
            {
                RunValidation();
                if (_isValid && _validatedLevel != null)
                {
                    _jsonText = LevelValidator.LevelToJson(_validatedLevel, true);
                    GUI.FocusControl(null);
                }
            }
            if (GUILayout.Button("Copy JSON", GUILayout.Height(24f), GUILayout.Width(90f)))
            {
                EditorGUIUtility.systemCopyBuffer = _jsonText ?? string.Empty;
            }

            using (new EditorGUI.DisabledScope(!Application.isPlaying || !_isValid || _validatedLevel == null))
            {
                if (GUILayout.Button("Apply to Live PlayMode", GUILayout.Height(24f)))
                {
                    ApplyToPlayMode();
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);

            // Instant Pass / Fail Banner
            if (_hasValidated)
            {
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = _isValid
                    ? new Color(0.22f, 0.78f, 0.58f, 1f)
                    : new Color(0.92f, 0.30f, 0.30f, 1f);
                EditorGUILayout.HelpBox(_statusMessage, _isValid ? MessageType.Info : MessageType.Error);
                GUI.backgroundColor = prevBg;
            }

            // JSON Editor TextArea
            EditorGUILayout.LabelField("Level JSON Source (" + (_jsonText != null ? _jsonText.Length : 0) + " chars):", EditorStyles.miniBoldLabel);
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));
            EditorGUI.BeginChangeCheck();
            GUIStyle monoStyle = new GUIStyle(EditorStyles.textArea)
            {
                wordWrap = false,
                fontSize = 11,
            };
            _jsonText = EditorGUILayout.TextArea(_jsonText, monoStyle, GUILayout.ExpandHeight(true));
            if (EditorGUI.EndChangeCheck())
            {
                RunValidation();
            }
            EditorGUILayout.EndScrollView();

            if (!Application.isPlaying)
            {
                EditorGUILayout.LabelField("Tip: Enter PlayMode to hot-load validated JSON directly into GameBootstrap (isolated from official built-in scores).", EditorStyles.miniLabel);
            }
        }

        private void RunValidation()
        {
            _hasValidated = true;
            Result<LevelData> res = LevelValidator.ParseLevelJson(_jsonText);
            if (res.Ok && res.Value != null)
            {
                _isValid = true;
                _validatedLevel = res.Value;
                LevelData lv = res.Value;
                string bossInfo = lv.Boss != null ? "Boss=" + lv.Boss.Id : "No Boss";
                _statusMessage =
                    "PASS  |  ID: " + lv.Id + "  |  Name: " + lv.Name + " (" + lv.Width + "x" + lv.Height + ")\n" +
                    "Spawn=(" + lv.Spawn.Tx + "," + lv.Spawn.Ty + ")  Goal=(" + lv.Goal.Tx + "," + lv.Goal.Ty + ")  Par=" + lv.ParTimeSec.ToString("F1") + "s  |  " +
                    "Plates=" + lv.Plates.Count + " Gates=" + lv.Gates.Count + " Crystals=" + lv.Crystals.Count + " Enemies=" + lv.Enemies.Count + " " + bossInfo;
            }
            else
            {
                _isValid = false;
                _validatedLevel = null;
                _statusMessage = "FAIL  |  " + (string.IsNullOrEmpty(res.Error) ? "Unknown validation error." : res.Error);
            }
        }

        private void ApplyToPlayMode()
        {
            if (!Application.isPlaying || !_isValid || _validatedLevel == null) return;

            GameBootstrap bootstrap = FindObjectOfType<GameBootstrap>();
            if (bootstrap == null)
            {
                EditorUtility.DisplayDialog("CHRONO-ECHO", "No active GameBootstrap found in the current PlayMode scene.", "OK");
                return;
            }

            bool applied = bootstrap.LoadCustomLevel(_validatedLevel.Clone(), "editor");
            if (applied)
            {
                Debug.Log("[CHRONO-ECHO] Applied validated custom level '" + _validatedLevel.Id + "' to live GameBootstrap (origin=editor, official scores isolated).");
            }
            else
            {
                Debug.LogWarning("[CHRONO-ECHO] Failed to apply custom level to GameBootstrap.");
            }
        }
    }
}
