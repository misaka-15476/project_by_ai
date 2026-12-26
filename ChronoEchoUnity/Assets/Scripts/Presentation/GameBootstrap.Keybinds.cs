using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChronoEcho.Presentation
{
    public sealed partial class GameBootstrap
    {
        // All 18 customizable gameplay & system bindings
        private const int KeyJump = 0;
        private const int KeyDash = 1;
        private const int KeySlash = 2;
        private const int KeyEcho = 3;
        private const int KeyLeft = 4;
        private const int KeyRight = 5;
        private const int KeyUp = 6;
        private const int KeyDownAct = 7;
        private const int KeyFreeze = 8;
        private const int KeyCancelEcho = 9;
        private const int KeyInteract = 10;
        private const int KeyCityMap = 11;
        private const int KeySkill1 = 12;
        private const int KeySkill2 = 13;
        private const int KeySkill3 = 14;
        private const int KeySkill4 = 15;
        private const int KeyRestart = 16;
        private const int KeyMute = 17;

        private static readonly Key[] DefaultKeys =
        {
            Key.Space,      // 0 跳跃
            Key.LeftShift,  // 1 冲刺
            Key.J,          // 2 斩击 / 弹反
            Key.E,          // 3 录制 / 释放残影
            Key.A,          // 4 向左移动
            Key.D,          // 5 向右移动
            Key.W,          // 6 向上 / 抬头
            Key.S,          // 7 向下 / 下穿
            Key.F,          // 8 时停冻结
            Key.V,          // 9 取消残影
            Key.B,          // 10 入口 / 互动
            Key.N,          // 11 城图 / 地图
            Key.I,          // 12 脉冲·穿锋
            Key.O,          // 13 脉冲·星阵
            Key.H,          // 14 脉冲·升空
            Key.Y,          // 15 脉冲·停摆
            Key.R,          // 16 重开本关
            Key.M,          // 17 静音切换
        };

        private static readonly string[] KeyActionNames =
        {
            "跳跃", "冲刺", "斩击/弹反", "残影",
            "左移", "右移", "向上", "向下/下穿",
            "时停冻结", "取消残影", "入口/互动", "城图/地图",
            "脉冲·穿锋", "脉冲·星阵", "脉冲·升空", "脉冲·停摆",
            "重开本关", "静音切换",
        };

        private enum TitleMenuPage
        {
            Main = 0,
            Modes = 1,
            Settings = 2,
        }

        private readonly Key[] _keys = (Key[])DefaultKeys.Clone();
        private bool _keybindOpen;
        private bool _skillsGuideOpen;
        private TitleMenuPage _titlePage = TitleMenuPage.Main;
        private Texture2D _titleBgTex;
        private Texture2D _titleLogoTex;
        private bool _titleArtLoaded;
        private Texture2D _texGlassPanel;
        private Texture2D _texGlassCard;
        private Texture2D _texVignette;
        private Texture2D _texMenuScrim;
        private GUIStyle _heroTitleStyle;
        private GUIStyle _heroSubStyle;
        private GUIStyle _menuItemStyle;
        private GUIStyle _menuPrimaryStyle;

        private const string ExploreSealsKey = "CE.ExploreSeals";
        private const string CosmeticSkinKey = "CE.CosmeticSkin";
        private int _cosmeticSkin;
        private float _menuFade = 1f;
        private int _lastMenuViewKey = -1;

        private float BeginMenuFade(int viewKey)
        {
            if (viewKey != _lastMenuViewKey)
            {
                _lastMenuViewKey = viewKey;
                _menuFade = 0.08f;
            }
            if (Event.current.type == EventType.Repaint && _menuFade < 1f)
            {
                _menuFade = Mathf.MoveTowards(_menuFade, 1f, Time.unscaledDeltaTime * 6.5f);
            }
            return Mathf.Clamp01(_menuFade);
        }

        private int GlobalExploreSeals()
        {
            int g = PlayerPrefs.GetInt(ExploreSealsKey, 0);
            if (_save != null && _save.Current != null && _save.Current.Roads != null)
                g |= (_save.Current.Roads.CityFlags & OldCity.AllExploreSealsMask);
            return g;
        }

        private void SyncExploreSeals(int flags)
        {
            int prev = PlayerPrefs.GetInt(ExploreSealsKey, 0);
            int next = prev | (flags & OldCity.AllExploreSealsMask);
            if (next != prev)
            {
                PlayerPrefs.SetInt(ExploreSealsKey, next);
                PlayerPrefs.Save();
            }
        }

        private string SkinDisplayName(int skin, int seals)
        {
            if (skin == 1) return OldCity.HasWhiteSkin(seals) ? "圣白幻光（白宫纪念）" : "圣白幻光（未解锁·征服时序白宫）";
            if (skin == 2) return OldCity.HasPrismSkin(seals) ? "紫晶星纹（三密室纪念）" : "紫晶星纹（未解锁·解封三座解密殿堂）";
            return "时序青（默认）";
        }

        private void CycleCosmeticSkin()
        {
            int seals = GlobalExploreSeals();
            for (int step = 1; step <= 3; step++)
            {
                int cand = (_cosmeticSkin + step) % 3;
                if (cand == 0 || (cand == 1 && OldCity.HasWhiteSkin(seals)) || (cand == 2 && OldCity.HasPrismSkin(seals)))
                {
                    _cosmeticSkin = cand;
                    PlayerPrefs.SetInt(CosmeticSkinKey, _cosmeticSkin);
                    PlayerPrefs.Save();
                    if (_presenter != null) _presenter.CosmeticSkin = _cosmeticSkin;
                    return;
                }
            }
        }

        private void LoadAllKeyBindings()
        {
            int seals = PlayerPrefs.GetInt(ExploreSealsKey, 0);
            int savedSkin = PlayerPrefs.GetInt(CosmeticSkinKey, 0);
            if ((savedSkin == 1 && OldCity.HasWhiteSkin(seals)) || (savedSkin == 2 && OldCity.HasPrismSkin(seals)))
                _cosmeticSkin = savedSkin;
            else
                _cosmeticSkin = 0;
            if (_presenter != null) _presenter.CosmeticSkin = _cosmeticSkin;
            for (int i = 0; i < _keys.Length; i++)
            {
                Key saved = (Key)PlayerPrefs.GetInt("CE.Key" + i, (int)DefaultKeys[i]);
                _keys[i] = Bindable(saved) && Array.IndexOf(_keys, saved, 0, i) < 0 ? saved : Key.None;
            }
            for (int i = 0; i < _keys.Length; i++)
            {
                if (_keys[i] == Key.None)
                {
                    if (Array.IndexOf(_keys, DefaultKeys[i]) < 0)
                    {
                        _keys[i] = DefaultKeys[i];
                    }
                    else
                    {
                        foreach (Key fallback in DefaultKeys)
                        {
                            if (Array.IndexOf(_keys, fallback) < 0)
                            {
                                _keys[i] = fallback;
                                break;
                            }
                        }
                    }
                }
            }
        }

        private void ResetAllKeyBindings()
        {
            for (int i = 0; i < _keys.Length; i++)
            {
                _keys[i] = DefaultKeys[i];
                PlayerPrefs.SetInt("CE.Key" + i, (int)_keys[i]);
            }
            PlayerPrefs.Save();
            _binding = -1;
        }

        private static bool Bindable(Key k)
        {
            if (k == Key.None || k == Key.Escape) return false;
            if ((int)k >= (int)Key.A && (int)k <= (int)Key.Z) return true;
            if ((int)k >= (int)Key.Digit1 && (int)k <= (int)Key.Digit0) return true;
            switch (k)
            {
                case Key.Space:
                case Key.LeftShift:
                case Key.RightShift:
                case Key.LeftCtrl:
                case Key.RightCtrl:
                case Key.LeftAlt:
                case Key.RightAlt:
                case Key.Tab:
                case Key.Enter:
                case Key.Backspace:
                case Key.LeftArrow:
                case Key.RightArrow:
                case Key.UpArrow:
                case Key.DownArrow:
                case Key.Semicolon:
                case Key.Comma:
                case Key.Period:
                case Key.Slash:
                case Key.LeftBracket:
                case Key.RightBracket:
                case Key.Minus:
                case Key.Equals:
                    return true;
                default:
                    return false;
            }
        }

        private static string KeyLabel(Key k)
        {
            switch (k)
            {
                case Key.Space: return "Space";
                case Key.LeftShift: return "LShift";
                case Key.RightShift: return "RShift";
                case Key.LeftCtrl: return "LCtrl";
                case Key.RightCtrl: return "RCtrl";
                case Key.LeftAlt: return "LAlt";
                case Key.RightAlt: return "RAlt";
                case Key.LeftArrow: return "←";
                case Key.RightArrow: return "→";
                case Key.UpArrow: return "↑";
                case Key.DownArrow: return "↓";
                case Key.Backspace: return "Bksp";
                case Key.Semicolon: return ";";
                case Key.Comma: return ",";
                case Key.Period: return ".";
                case Key.Slash: return "/";
                case Key.LeftBracket: return "[";
                case Key.RightBracket: return "]";
                case Key.Minus: return "-";
                case Key.Equals: return "=";
                default:
                    string s = k.ToString();
                    return s.StartsWith("Digit") ? s.Substring(5) : s;
            }
        }

        private void CaptureBinding()
        {
            if (KeyDown(Key.Escape)) { _binding = -1; return; }
#if ENABLE_LEGACY_INPUT_MANAGER
            foreach (Key k in Enum.GetValues(typeof(Key)))
            {
                if (!Bindable(k)) continue;
                if (!KeyDown(k)) continue;
                AssignKey(_binding, k);
                _binding = -1;
                return;
            }
#else
            var kb = Keyboard.current;
            if (kb == null) { _binding = -1; return; }
            foreach (var key in kb.allKeys)
            {
                var k = key.keyCode;
                if (!Bindable(k) || !KeyDown(k)) continue;
                AssignKey(_binding, k);
                _binding = -1;
                return;
            }
#endif
        }

        private void AssignKey(int slot, Key newKey)
        {
            if (slot < 0 || slot >= _keys.Length) return;
            int existing = Array.IndexOf(_keys, newKey);
            if (existing >= 0 && existing != slot)
            {
                // Smart swap on conflict so no action is left unbound
                _keys[existing] = _keys[slot];
                PlayerPrefs.SetInt("CE.Key" + existing, (int)_keys[existing]);
            }
            _keys[slot] = newKey;
            PlayerPrefs.SetInt("CE.Key" + slot, (int)newKey);
            PlayerPrefs.Save();
        }

        private void EnsureTitleArt()
        {
            if (!_titleArtLoaded)
            {
                _titleArtLoaded = true;
                _titleBgTex = Resources.Load<Texture2D>("Art/Sliced/UI/title_bg");
                _titleLogoTex = Resources.Load<Texture2D>("Art/Sliced/UI/title_logo");
            }
            if (_texGlassPanel == null)
            {
                _texGlassPanel = MakeSolidTex(new Color(0.05f, 0.08f, 0.13f, 0.84f));
                _texGlassCard = MakeSolidTex(new Color(0.07f, 0.11f, 0.18f, 0.84f));
                _texVignette = MakeSolidTex(new Color(0.02f, 0.03f, 0.06f, 0.24f));
                _texMenuScrim = MakeSolidTex(new Color(0.02f, 0.04f, 0.08f, 0.62f));
            }
            if (_heroTitleStyle == null && _titleStyle != null)
            {
                _heroTitleStyle = new GUIStyle(_titleStyle)
                {
                    fontSize = 34,
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                };
                _heroSubStyle = new GUIStyle(_subtitleStyle)
                {
                    fontSize = 14,
                    alignment = TextAnchor.MiddleCenter,
                };
                _menuItemStyle = new GUIStyle(_buttonStyle)
                {
                    fontSize = 15,
                    alignment = TextAnchor.MiddleCenter,
                };
                _menuPrimaryStyle = new GUIStyle(_accentButtonStyle)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                };
            }
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void DrawTitleBackdrop()
        {
            EnsureTitleArt();
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            if (_titleBgTex != null)
            {
                // Aspect-preserving cover fill so 16:9 Gemini background fills any screen cleanly
                float imgAspect = (float)_titleBgTex.width / Math.Max(1, _titleBgTex.height);
                float scrAspect = (float)Screen.width / Math.Max(1, Screen.height);
                Rect uv = new Rect(0f, 0f, 1f, 1f);
                if (scrAspect > imgAspect)
                {
                    float h = imgAspect / scrAspect;
                    uv = new Rect(0f, (1f - h) * 0.5f, 1f, h);
                }
                else
                {
                    float w = scrAspect / imgAspect;
                    uv = new Rect((1f - w) * 0.5f, 0f, w, 1f);
                }
                GUI.DrawTextureWithTexCoords(full, _titleBgTex, uv);
                GUI.DrawTexture(full, _texVignette);
            }
            else
            {
                GUI.DrawTexture(full, _texBgDark);
            }
        }

        private void DrawKeybindsModal()
        {
            EnsureTitleArt();
            const float w = 980f;
            const float h = 520f;
            float scale = Mathf.Min(1.45f, Screen.width / (w + 32f), Screen.height / (h + 32f));
            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(Screen.width, Screen.height) * 0.5f);
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.DrawTexture(box, _texGlassPanel);
            DrawFrame(box, "UI_Panel_1_1");
            GUILayout.BeginArea(new Rect(box.x + 24f, box.y + 20f, box.width - 48f, box.height - 40f));

            GUILayout.BeginHorizontal();
            GUILayout.Label("全部键位自定义   /   KEYBINDINGS", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("恢复默认键位", _buttonStyle, GUILayout.Width(136f), GUILayout.Height(34f)))
                ResetAllKeyBindings();
            GUILayout.Space(8f);
            if (GUILayout.Button("完成并返回 [Esc]", _accentButtonStyle, GUILayout.Width(150f), GUILayout.Height(34f)))
            {
                _binding = -1;
                _keybindOpen = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Label(_binding >= 0
                ? $"正在为【{KeyActionNames[_binding]}】设置新按键 — 请按下目标键（Esc 取消，冲突键自动互换）"
                : "点击任意按钮后按下新键即可修改 · 冲突按键自动互换并即时保存 · 支持字母/数字/方向键/Shift/Ctrl/Alt/空格",
                _subtitleStyle);
            GUILayout.Space(12f);

            GUILayout.BeginHorizontal();
            DrawKeybindColumn("基础移动与动作", new[] { KeyLeft, KeyRight, KeyUp, KeyDownAct, KeyJump, KeyDash });
            GUILayout.Space(14f);
            DrawKeybindColumn("战斗与探索", new[] { KeySlash, KeyEcho, KeyFreeze, KeyCancelEcho, KeyInteract, KeyCityMap });
            GUILayout.Space(14f);
            DrawKeybindColumn("Pro 技能与系统", new[] { KeySkill1, KeySkill2, KeySkill3, KeySkill4, KeyRestart, KeyMute });
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.Label("手柄默认映射：A 跳 · B 冲刺 · X 斩击 · Y 残影 · RB 冻结 · LB 取消残影 · 方向键/摇杆移动", _monoStyle);

            GUILayout.EndArea();
            GUI.matrix = prev;
        }

        private void DrawKeybindColumn(string heading, int[] slots)
        {
            GUILayout.BeginVertical(_cardStyle, GUILayout.Width(300f), GUILayout.Height(362f));
            GUILayout.Label(heading, _headerStyle);
            GUILayout.Space(8f);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = slots[i];
                bool active = _binding == slot;
                GUILayout.BeginHorizontal();
                GUILayout.Label(KeyActionNames[slot], _labelStyle, GUILayout.Width(116f), GUILayout.Height(34f));
                var style = active ? _accentButtonStyle : _buttonStyle;
                string btnText = active ? "请按新键..." : KeyLabel(_keys[slot]);
                if (GUILayout.Button(btnText, style, GUILayout.Height(34f)))
                {
                    _binding = active ? -1 : slot;
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }
            GUILayout.EndVertical();
        }

        private void DrawCleanMainMenu()
        {
            const float vw = 1280f;
            const float vh = 720f;
            float scale = Mathf.Min(1.6f, Screen.width / vw, Screen.height / vh);
            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(Screen.width, Screen.height) * 0.5f);

            float ox = (Screen.width - vw) * 0.5f;
            float oy = (Screen.height - vh) * 0.5f;

            // Subtle centered column scrim only behind the title & vertical menu — leaves 75%+ of the Gemini clocktower art open!
            Rect scrim = new Rect(ox + (vw - 392f) * 0.5f, oy + 20f, 392f, 658f);
            GUI.DrawTexture(scrim, _texMenuScrim);

            GUILayout.BeginArea(new Rect(scrim.x + 26f, scrim.y + 14f, scrim.width - 52f, scrim.height - 24f));

            // Logo crest + clean title
            if (_titleLogoTex != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label(_titleLogoTex, GUILayout.Width(224f), GUILayout.Height(56f));
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("CHRONO-ECHO", _heroTitleStyle ?? _titleStyle);
            GUILayout.Label("时 序 回 响", _heroSubStyle ?? _subtitleStyle);
            GUILayout.Label("第一章 · 下城 · 东环子钟区", _monoStyle);
            GUILayout.Space(12f);

            bool hasSave = _status[_slot] == SlotStatus.Ready || _status[_slot] == SlotStatus.Backup;
            if (hasSave)
            {
                if (GUILayout.Button($"继续章节  (存档 0{_slot + 1})", _menuPrimaryStyle ?? _accentButtonStyle, GUILayout.Height(38f)))
                    ContinueChapter();
                GUILayout.Space(5f);
            }

            if (GUILayout.Button("开始新周目", hasSave ? (_menuItemStyle ?? _buttonStyle) : (_menuPrimaryStyle ?? _accentButtonStyle), GUILayout.Height(38f)))
                StartChapter();
            GUILayout.Space(5f);

            if (GUILayout.Button("★ 主角神技指南（无限蓝量） [F1]   ▸", _menuItemStyle ?? _buttonStyle, GUILayout.Height(34f)))
                _skillsGuideOpen = true;
            GUILayout.Space(5f);

            if (GUILayout.Button("模式与选关   ▸", _menuItemStyle ?? _buttonStyle, GUILayout.Height(34f)))
                _titlePage = TitleMenuPage.Modes;
            GUILayout.Space(5f);

            if (GUILayout.Button("钟城档案与试炼   ▸", _menuItemStyle ?? _buttonStyle, GUILayout.Height(34f)))
                _archiveOpen = true;
            GUILayout.Space(5f);

            if (GUILayout.Button($"存档管理  (0{_slot + 1})   ▸", _menuItemStyle ?? _buttonStyle, GUILayout.Height(34f)))
                OpenSlots();
            GUILayout.Space(5f);

            if (GUILayout.Button("系统与键位设置   ▸", _menuItemStyle ?? _buttonStyle, GUILayout.Height(34f)))
                _titlePage = TitleMenuPage.Settings;
            GUILayout.Space(8f);

            if (GUILayout.Button("退出游戏", _menuItemStyle ?? _buttonStyle, GUILayout.Height(34f)))
                Application.Quit();

            GUILayout.EndArea();

            // Minimal corner status whispers
            var oldCol = GUI.color;
            GUI.color = new Color(0.78f, 0.88f, 0.94f, 0.72f);
            GUI.Label(new Rect(ox + 20f, oy + vh - 30f, 220f, 22f), $"v{Application.version}{(ProEdition ? " PRO" : "")}", _labelStyle);
            GUI.Label(new Rect(ox + vw - 360f, oy + vh - 30f, 340f, 22f),
                $"Enter 开始 · F1 神技指南 · K 改键 · {KeyLabel(_keys[KeyMute])} 静音", _labelStyle);
            GUI.color = oldCol;

            GUI.matrix = prev;
        }

        private void DrawSkillsGuideModal()
        {
            EnsureTitleArt();
            const float w = 1000f;
            const float h = 540f;
            float scale = Mathf.Min(1.45f, Screen.width / (w + 32f), Screen.height / (h + 32f));
            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(Screen.width, Screen.height) * 0.5f);
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.DrawTexture(box, _texGlassPanel);
            DrawFrame(box, "UI_Panel_1_1");
            GUILayout.BeginArea(new Rect(box.x + 26f, box.y + 20f, box.width - 52f, box.height - 38f));

            GUILayout.BeginHorizontal();
            GUILayout.Label("主角神技与战斗图鉴   /   CHRONO PULSE ARTS", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("修改键位", _buttonStyle, GUILayout.Width(110f), GUILayout.Height(32f)))
            {
                _skillsGuideOpen = false;
                _keybindOpen = true;
            }
            GUILayout.Space(8f);
            if (GUILayout.Button("关闭 [F1 / Esc]", _accentButtonStyle, GUILayout.Width(140f), GUILayout.Height(32f)))
                _skillsGuideOpen = false;
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            Color savedCol = GUI.color;
            GUI.color = new Color(0.32f, 0.96f, 1.0f, 1f);
            GUILayout.Label("✦ PRO 版核心爽点：四大脉冲绝技【无限蓝量 · 零消耗】＋【极短冷却】＋【施法全程无敌帧】＋【范围自动全弹反】＋【9 HP / 双倍砍冲回转】✦", _headerStyle);
            GUI.color = savedCol;
            GUILayout.Space(10f);

            GUILayout.BeginHorizontal();
            DrawSkillCard(
                $"[{KeyLabel(_keys[KeySkill1])}]  脉冲 · 穿锋",
                "冷却仅 0.6 秒  |  无限蓝量 (0 消耗)",
                "瞬间刷新冲刺并高速突刺穿斩，施法全程无敌！\n造成 4 点破甲高伤，自动弹反沿途全部敌方弹幕。\n连招衔接、穿梭弹海、贴脸追击全能神技！");
            GUILayout.Space(12f);
            DrawSkillCard(
                $"[{KeyLabel(_keys[KeySkill2])}]  脉冲 · 星阵",
                "冷却仅 1.75 秒  |  无限蓝量 (0 消耗)",
                "展开超大直径旋转时序齿轮星阵，施法全程无敌！\n连续 5 段高频清场斩击（总计 10 点伤害），\n360° 弹反周身所有弹幕，群怪与 Boss 战极致解压！");
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            DrawSkillCard(
                $"[{KeyLabel(_keys[KeySkill3])}]  脉冲 · 升空",
                "冷却仅 1.25 秒  |  无限蓝量 (0 消耗)",
                "原地冲天跃起并【立即重置空中冲刺】！\n同时爆发 2 段范围斩击（总计 8 点伤害）并弹反弹幕。\n既能浮空连招，也是跳跳乐高台逃课与保命神器！");
            GUILayout.Space(12f);
            DrawSkillCard(
                $"[{KeyLabel(_keys[KeySkill4])}]  脉冲 · 停摆",
                "冷却仅 6.0 秒  |  无限蓝量 (0 消耗)",
                "超大范围【强制时停冻结 0.7 秒】，敌我时间凝固！\n随后引爆 10 点超高终结破盾重伤并反弹全屏弹幕，\nBoss 绝技频发时一键逆转战局！");
            GUILayout.EndHorizontal();

            GUILayout.Space(12f);
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("基础时序秘技（同样无需蓝瓶 · 随心连招）", _headerStyle);
            GUILayout.Space(4f);
            GUILayout.Label(
                $"• [{KeyLabel(_keys[KeyEcho])}] 残影分身：随时录制动作并释放紫色残影协助双打；跳到残影头顶可触发【残影二段弹跳】！\n" +
                $"• [{KeyLabel(_keys[KeyFreeze])}] 时停冻结：冻结敌人与弹幕，在解密殿堂中还可锁住【发条拉杆】倒计时！\n" +
                $"• [{KeyLabel(_keys[KeySlash])}] 斩击/弹反（长按蓄力重斩破盾）  ·  [{KeyLabel(_keys[KeyDash])}] 冲刺（精准闪避触发反击）  ·  [{KeyLabel(_keys[KeyCityMap])}] 30 房世界总图与钟声驿站传送",
                _labelStyle);
            GUILayout.EndVertical();

            GUILayout.EndArea();
            GUI.matrix = prev;
        }

        private void DrawSkillCard(string title, string badge, string desc)
        {
            GUILayout.BeginVertical(_cardStyle, GUILayout.Width(466f), GUILayout.Height(148f));
            GUILayout.Label(title, _headerStyle);
            Color prev = GUI.color;
            GUI.color = new Color(1.0f, 0.85f, 0.36f, 1f);
            GUILayout.Label(badge, _monoStyle);
            GUI.color = prev;
            GUILayout.Space(4f);
            GUILayout.Label(desc, _labelStyle);
            GUILayout.EndVertical();
        }

        private void DrawModesSubmenu()
        {
            const float w = 1140f;
            const float h = 470f;
            float scale = Mathf.Min(1.45f, Screen.width / (w + 32f), Screen.height / (h + 32f));
            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(Screen.width, Screen.height) * 0.5f);
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.DrawTexture(box, _texGlassPanel);
            DrawFrame(box, "UI_Panel_1_1");
            GUILayout.BeginArea(new Rect(box.x + 24f, box.y + 20f, box.width - 48f, box.height - 40f));

            GUILayout.BeginHorizontal();
            GUILayout.Label("模式与单区选关   /   STAGES & MODES", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("← 返回主菜单 [Esc]", _buttonStyle, GUILayout.Width(160f), GUILayout.Height(34f)))
                _titlePage = TitleMenuPage.Main;
            GUILayout.EndHorizontal();
            GUILayout.Space(12f);

            // Stage cards (1–5)
            GUILayout.BeginHorizontal();
            IReadOnlyList<LevelData> stages = BuiltinLevels.BuiltinStages;
            for (int i = 0; i < stages.Count; i++)
            {
                LevelData st = stages[i];
                bool selected = i == _selectedStageIndex;
                StageRecord rec = null;
                if (_saveData != null && _saveData.Stages != null)
                    _saveData.Stages.TryGetValue(st.Id, out rec);

                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = selected ? ProceduralPixelArtFactory.HeroCyan : new Color(0.86f, 0.90f, 0.96f, 0.94f);
                GUILayout.BeginVertical(_cardStyle, GUILayout.Width(212f), GUILayout.Height(196f));
                GUI.backgroundColor = prevBg;

                GUILayout.Label("STAGE 0" + (i + 1), _headerStyle);
                GUILayout.Label(st.Name, _labelStyle);
                GUILayout.Label(st.Subtitle, _monoStyle);
                GUILayout.Space(4f);
                GUILayout.Label("目标时间: " + st.ParTimeSec.ToString("F0") + "s", _labelStyle);
                if (rec != null)
                {
                    GUILayout.Label("标准最佳: " + rec.BestRank + " · " + rec.BestTimeSec.ToString("F2") + "s", _monoStyle);
                    GUILayout.Label("弹反: " + rec.BestParries + (rec.Deathless ? " · 零死亡" : string.Empty), _monoStyle);
                }
                else
                {
                    GUILayout.Label("尚未通关", _labelStyle);
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(selected ? "★ 已选中" : "选择关卡", selected ? _accentButtonStyle : _buttonStyle, GUILayout.Height(26f)))
                    _selectedStageIndex = i;
                GUILayout.EndVertical();
                if (i < stages.Count - 1) GUILayout.Space(6f);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(14f);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < ChallengeLabels.Length; i++)
            {
                var challenge = (ChallengeModifier)i;
                var style = challenge == _selectedChallenge ? _accentButtonStyle : _buttonStyle;
                if (GUILayout.Button(ChallengeLabels[i], style, GUILayout.Height(34f)))
                    _selectedChallenge = challenge;
            }
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("开始选中关卡 [P]", _accentButtonStyle, GUILayout.Width(210f), GUILayout.Height(42f)))
                StartSelectedBuiltinStage();
            GUILayout.Space(12f);
            if (GUILayout.Button("训练场 [T]", _buttonStyle, GUILayout.Width(136f), GUILayout.Height(42f)))
                StartTraining();
            GUILayout.Space(12f);
            if (GUILayout.Button("猎场试炼 [Y]", _buttonStyle, GUILayout.Width(136f), GUILayout.Height(42f)))
            {
                _levelOrigin = "training";
                StartLevelInternal(BuiltinLevels.HuntYard());
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
            GUI.matrix = prev;
        }

        private void DrawSettingsSubmenu()
        {
            const float w = 540f;
            const float h = 500f;
            float scale = Mathf.Min(1.45f, Screen.width / (w + 32f), Screen.height / (h + 32f));
            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), new Vector2(Screen.width, Screen.height) * 0.5f);
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUI.DrawTexture(box, _texGlassPanel);
            DrawFrame(box, "UI_Panel_1_1");
            GUILayout.BeginArea(new Rect(box.x + 26f, box.y + 22f, box.width - 52f, box.height - 44f));

            GUILayout.BeginHorizontal();
            GUILayout.Label("系统与键位设置", _titleStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("← 返回 [Esc]", _buttonStyle, GUILayout.Width(116f), GUILayout.Height(32f)))
                _titlePage = TitleMenuPage.Main;
            GUILayout.EndHorizontal();
            GUILayout.Space(14f);

            if (GUILayout.Button("全部键位自定义（18 项按键均可修改）   ▸", _accentButtonStyle, GUILayout.Height(40f)))
                _keybindOpen = true;
            GUILayout.Space(14f);

            GUILayout.Label($"音乐音量   {Mathf.RoundToInt(_audio.MusicLevel * 100)}%", _labelStyle);
            float music = GUILayout.HorizontalSlider(_audio.MusicLevel, 0f, 1f);
            if (!Mathf.Approximately(music, _audio.MusicLevel))
            {
                _audio.MusicLevel = music;
                PlayerPrefs.SetFloat("CE.Music", music);
            }
            GUILayout.Space(6f);

            GUILayout.Label($"总音量   {Mathf.RoundToInt(_audio.Volume * 100)}%", _labelStyle);
            float volume = GUILayout.HorizontalSlider(_audio.Volume, 0f, 1f);
            if (!Mathf.Approximately(volume, _audio.Volume))
            {
                _audio.Volume = volume;
                _saveData.Volume = volume;
                _volumeDirty = true;
            }
            if (_volumeDirty && Event.current.rawType == EventType.MouseUp) SaveVolume();
            GUILayout.Space(10f);

            if (GUILayout.Button(_audio.Muted ? $"静音状态：开 [{KeyLabel(_keys[KeyMute])}]" : $"静音状态：关 [{KeyLabel(_keys[KeyMute])}]", _buttonStyle, GUILayout.Height(34f)))
                ToggleMute();
            GUILayout.Space(6f);
            if (GUILayout.Button(_hintsEnabled ? "教学提示：开" : "教学提示：关", _buttonStyle, GUILayout.Height(34f)))
            {
                _hintsEnabled = !_hintsEnabled;
                PlayerPrefs.SetInt(HintKey, _hintsEnabled ? 1 : 0);
            }
            GUILayout.Space(6f);
            if (GUILayout.Button(_cameraRig.ShakeEnabled ? "镜头震动：开" : "镜头震动：关", _buttonStyle, GUILayout.Height(34f)))
            {
                _cameraRig.ShakeEnabled = !_cameraRig.ShakeEnabled;
                PlayerPrefs.SetInt(ShakeKey, _cameraRig.ShakeEnabled ? 1 : 0);
            }
            GUILayout.Space(6f);
            if (GUILayout.Button(_presenter.ReduceFlash ? "减少闪光：开" : "减少闪光：关", _buttonStyle, GUILayout.Height(34f)))
            {
                _presenter.ReduceFlash = !_presenter.ReduceFlash;
                PlayerPrefs.SetInt("CE.Flash", _presenter.ReduceFlash ? 1 : 0);
            }
            GUILayout.Space(6f);
            if (GUILayout.Button(_showXRay ? "技术透视：开 [F2]" : "技术透视：关 [F2]", _buttonStyle, GUILayout.Height(34f)))
                ShowXRay = !ShowXRay;
            GUILayout.Space(8f);
            int globalSeals = GlobalExploreSeals();
            if (GUILayout.Button("围巾与残影外观：" + SkinDisplayName(_cosmeticSkin, globalSeals), _buttonStyle, GUILayout.Height(34f)))
                CycleCosmeticSkin();
            GUILayout.Label($"探索纪念印记：{OldCity.FormatExploreSeals(globalSeals)}   （★跳跳乐 {OldCity.CountParkourSeals(globalSeals)}/3  ·  ◆解密 {OldCity.CountPuzzleSeals(globalSeals)}/3）", _monoStyle);

            GUILayout.EndArea();
            GUI.matrix = prev;
        }
    }
}
