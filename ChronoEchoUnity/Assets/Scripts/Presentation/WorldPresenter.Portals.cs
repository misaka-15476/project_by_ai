using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    public sealed partial class WorldPresenter
    {
        private readonly List<SpriteRenderer> _portalRenderers = new List<SpriteRenderer>(24);
        private readonly Dictionary<string, Sprite> _portalSpriteCache = new Dictionary<string, Sprite>();

        private Sprite LoadPortalSprite(string primaryResourcePath, string fallbackMapArtPath)
        {
            string key = primaryResourcePath + "|" + fallbackMapArtPath;
            if (!_portalSpriteCache.TryGetValue(key, out Sprite s))
            {
                s = Resources.Load<Sprite>("Art/Sliced/Portals/" + primaryResourcePath);
                if (!s)
                    s = Resources.Load<Sprite>("Art/Sliced/Expansion/" + primaryResourcePath);
                if (!s)
                    s = Resources.Load<Sprite>("Art/Sliced/Puzzles/" + primaryResourcePath);
                if (!s && !string.IsNullOrEmpty(fallbackMapArtPath))
                    s = Resources.Load<Sprite>("Art/Sliced/Maps/" + fallbackMapArtPath);
                _portalSpriteCache[key] = s;
            }
            return s;
        }

        private void PlacePortal(ref int idx, Sprite sprite, float tx, float ty, float w, float h, float levelHeightPx, string layer, int order, Color tint, bool flipX = false)
        {
            if (!sprite) return;
            SpriteRenderer sr = GetOrAddRenderer(_portalRenderers, idx++, "Portal", _propsRoot, layer, order);
            sr.gameObject.SetActive(true);
            sr.sprite = sprite;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
            sr.color = tint;
            sr.flipX = flipX;
            sr.transform.position = WorldToUnity((tx + 0.5f) * GameConstants.TileSize, (ty + 0.5f) * GameConstants.TileSize, levelHeightPx);
            Fit(sr, w, h);
        }

        /// <summary>
        /// Renders Hollow Knight-style architectural doorways, grates, and passage archways
        /// for OldCity depth links and RingAtlas East/West/Upper room transitions.
        /// Automatically picks up bespoke Gemini sprites in Resources/Art/Sliced/Portals/ if present.
        /// </summary>
        public void RenderPortals(WorldView view, RingAtlas roads, bool pumpReady)
        {
            if (view == null || view.Level == null || roads == null)
            {
                HideTail(_portalRenderers, 0);
                return;
            }

            LevelData level = view.Level;
            float levelHeightPx = level.Height * GameConstants.TileSize;
            string room = level.Id ?? string.Empty;
            int idx = 0;
            float pulseGlow = 0.5f + 0.5f * Mathf.Sin(_visualTime * 3.2f);

            // 1. OldCity architectural doorways (standing solidly on floor tile (b.X, b.Y))
            for (int i = 0; i < OldCity.Links.Length; i++)
            {
                OldCity.Link link = OldCity.Links[i];
                if (!link.Has(room)) continue;
                OldCity.Bank b = link.Here(room);
                bool open = link.Allows(room, roads.CityFlags) && (link.Bit != 8 || pumpReady);

                // Pick architectural doorway frame by link theme
                string primary;
                string fallback;
                float w = 2.5f, h = 3.1f, yOff = -0.95f;
                bool isRope = b.Label.Contains("索");
                if (!open)
                {
                    primary = "portal_iron_door_closed";
                    fallback = "stage-2/stage_2_dual_lock_gate_0";
                }
                else if (b.Label.Contains("◆") || OldCity.IsPuzzle(room))
                {
                    primary = "portal_puzzle_arch";
                    fallback = "aqueduct/arch_trim_0";
                    w = 2.8f; h = 3.5f; yOff = -1.15f;
                }
                else if (b.Label.Contains("白宫") || b.Label.Contains("尖塔") || room == OldCity.WhiteSpire)
                {
                    primary = "portal_white_arch";
                    fallback = "aqueduct/arch_trim_0";
                    w = 2.8f; h = 3.5f; yOff = -1.15f;
                }
                else if (b.Label.Contains("熔炉") || b.Label.Contains("熔渣") || b.Label.Contains("锻造") || b.Label.Contains("铸造") || room == OldCity.FurnaceWell || room == OldCity.SlagGauntlet)
                {
                    primary = "portal_furnace_gate";
                    fallback = "aqueduct/arch_trim_0";
                    w = 2.8f; h = 3.4f; yOff = -1.1f;
                }
                else if (b.Label.Contains("洞") || b.Label.Contains("井") || b.Label.Contains("管"))
                {
                    primary = "portal_sewer_grate";
                    fallback = "sync/sync_watch_window_frame";
                    w = 2.7f; h = 2.5f; yOff = -0.7f;
                }
                else if (isRope)
                {
                    primary = "portal_bell_rope";
                    fallback = "roofs/roofs_zipline_pylon";
                    w = 1.9f; h = 3.2f; yOff = -1.05f;
                }
                else if (b.Label.Contains("铁门") || b.Label.Contains("开闸"))
                {
                    primary = "portal_iron_door_open";
                    fallback = "stage-2/stage_2_dual_lock_gate_1";
                }
                else
                {
                    primary = "portal_tower_arch";
                    fallback = "stage-4/stage_4_escape_well_arch";
                }

                // Interior doorway glow kept strictly inside the opening (skip boxy backing on open bell-rope hoist)
                if (!isRope)
                {
                    Color recessColor = open
                        ? new Color(0.24f, 0.88f, 0.86f, 0.18f + 0.10f * pulseGlow)
                        : new Color(0.18f, 0.08f, 0.10f, 0.45f);
                    PlacePortal(ref idx, _art.WhitePixel, b.X, b.Y + yOff + 0.15f, w * 0.44f, h * 0.54f, levelHeightPx, "BackgroundMid", 3, recessColor);
                }

                Sprite frame = LoadPortalSprite(primary, fallback);
                Color frameTint = open ? new Color(0.96f, 0.98f, 1f, 0.96f) : new Color(0.72f, 0.58f, 0.58f, 0.95f);
                PlacePortal(ref idx, frame, b.X, b.Y + yOff, w, h, levelHeightPx, "Props", 0, frameTint);
            }

            // 2. Side-edge architectural passage frames (West / East / Upper Ring Shortcuts)
            if (!OldCity.Side(room) && room != "prologue-home")
            {
                Sprite arch = LoadPortalSprite("portal_side_arch", "stage-4/stage_4_escape_well_arch");
                Sprite grate = LoadPortalSprite("portal_shortcut_grate", "stage-2/stage_2_dual_lock_gate_1");

                // West passage (only when room actually connects west)
                if (roads.Destination(room, true, false) != null)
                {
                    float wy = level.Spawn.Ty - 0.95f;
                    PlacePortal(ref idx, _art.WhitePixel, 0.35f, wy, 1.3f, 2.5f, levelHeightPx, "BackgroundMid", 3,
                        new Color(0.32f, 0.78f, 0.85f, 0.18f + 0.08f * pulseGlow));
                    PlacePortal(ref idx, arch, 0.55f, wy, 2.2f, 3.0f, levelHeightPx, "Props", 0, new Color(0.88f, 0.92f, 0.96f, 0.92f));
                }

                // East main exit passage
                if (level.Goal.Tx >= level.Width - 2)
                {
                    float ey = level.Goal.Ty - 0.95f;
                    bool ready = view.GoalReady;
                    PlacePortal(ref idx, _art.WhitePixel, level.Width - 1.35f, ey, 1.3f, 2.5f, levelHeightPx, "BackgroundMid", 3,
                        ready ? new Color(0.30f, 0.92f, 0.88f, 0.22f + 0.10f * pulseGlow) : new Color(0.55f, 0.16f, 0.16f, 0.35f));
                    PlacePortal(ref idx, arch, level.Width - 1.55f, ey, 2.2f, 3.0f, levelHeightPx, "Props", 0,
                        ready ? new Color(0.94f, 0.98f, 1f, 0.94f) : new Color(0.75f, 0.55f, 0.55f, 0.90f), true);
                }

                // Upper Ring Shortcut grate frames (East-side shortcut starts on left wall; unlocked West-side on right wall)
                if (Array.IndexOf(RingAtlas.East, room) >= 0)
                {
                    float uy = level.Spawn.Ty - 2.95f;
                    PlacePortal(ref idx, grate, 0.65f, uy, 2.0f, 2.4f, levelHeightPx, "Props", 0, new Color(0.95f, 0.88f, 0.72f, 0.92f));
                }
                int westIdx = Array.IndexOf(RingAtlas.West, room);
                if (westIdx >= 0 && roads.Open(westIdx))
                {
                    float uy = level.Goal.Ty - 2.95f;
                    PlacePortal(ref idx, grate, level.Width - 1.65f, uy, 2.0f, 2.4f, levelHeightPx, "Props", 0, new Color(0.82f, 0.96f, 1f, 0.92f), true);
                }
            }

            // 3. Bell Fast-Travel Stations (钟声驿站) in the 3 vertical hubs
            OldCity.BellStation station = OldCity.StationIn(room);
            if (station != null)
            {
                bool active = station.Unlocked(roads.CityFlags);
                Sprite pavilion = LoadPortalSprite("prop_bell_station", null);
                if (pavilion != null)
                {
                    if (active)
                    {
                        PlacePortal(ref idx, _art.WhitePixel, station.X, station.Y - 1.55f, 1.9f, 2.6f, levelHeightPx, "BackgroundMid", 3,
                            new Color(0.24f, 0.92f, 1f, 0.14f + 0.08f * pulseGlow));
                    }
                    PlacePortal(ref idx, pavilion, station.X, station.Y - 1.65f, 3.2f, 4.4f, levelHeightPx, "Props", 1,
                        active ? Color.white : new Color(0.72f, 0.72f, 0.78f, 0.92f));
                }
            }

            HideTail(_portalRenderers, idx);
        }

        private void PlaceExpansionProp(ref int idx, string spriteName, float tx, float ty, float w, float h, float levelHeightPx, string layer, int order, Color tint, float rotDeg = 0f)
        {
            Sprite s = LoadPortalSprite(spriteName, null);
            if (!s) return;
            SpriteRenderer sr = GetOrAddRenderer(_mapArtRenderers, idx++, "ExpProp", _propsRoot, layer, order);
            sr.gameObject.SetActive(true);
            sr.sprite = s;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
            sr.color = tint;
            sr.flipX = false;
            sr.transform.position = WorldToUnity((tx + 0.5f) * GameConstants.TileSize, (ty + 0.5f) * GameConstants.TileSize, levelHeightPx);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
            Fit(sr, w, h);
        }

        private void RenderExpansionProps(ref int idx, string id, float levelHeightPx)
        {
            float swing = Mathf.Sin(_visualTime * 1.9f) * 14f;
            float sawSpin = _visualTime * 210f;

            if (id == OldCity.FurnaceWell)
            {
                PlaceExpansionProp(ref idx, "prop_slag_pipe_vent", 11.5f, 23.0f, 2.0f, 3.0f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceExpansionProp(ref idx, "prop_slag_pipe_vent", 23.5f, 11.0f, 2.0f, 3.0f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 6.0f, 16.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
            }
            else if (id == OldCity.SpireShaft)
            {
                PlaceExpansionProp(ref idx, "prop_pendulum_giant", 16.5f, 19.0f, 3.0f, 6.0f, levelHeightPx, "BackgroundMid", 2, new Color(0.92f, 0.90f, 0.88f, 0.9f), swing);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 26.0f, 16.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
            }
            else if (id == OldCity.PendulumChasm)
            {
                PlaceExpansionProp(ref idx, "prop_pendulum_giant", 13.0f, 6.5f, 3.0f, 6.0f, levelHeightPx, "BackgroundMid", 2, Color.white, swing);
                PlaceExpansionProp(ref idx, "prop_pendulum_giant", 31.0f, 6.0f, 3.0f, 6.0f, levelHeightPx, "BackgroundMid", 2, Color.white, -swing);
                PlaceExpansionProp(ref idx, "prop_pendulum_giant", 49.0f, 5.5f, 3.0f, 6.0f, levelHeightPx, "BackgroundMid", 2, Color.white, swing * 1.15f);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 21.0f, 14.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 41.0f, 14.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
                PlaceExpansionProp(ref idx, "prop_victory_stele", 56.5f, 13.3f, 3.0f, 4.5f, levelHeightPx, "Props", 1, Color.white);
            }
            else if (id == OldCity.SlagGauntlet)
            {
                PlaceExpansionProp(ref idx, "prop_slag_pipe_vent", 14.5f, 10.5f, 2.0f, 3.0f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceExpansionProp(ref idx, "prop_slag_pipe_vent", 34.0f, 10.5f, 2.0f, 3.0f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceExpansionProp(ref idx, "prop_slag_pipe_vent", 51.0f, 10.5f, 2.0f, 3.0f, levelHeightPx, "BackgroundMid", 2, Color.white);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 22.0f, 14.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 43.0f, 14.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
                PlaceExpansionProp(ref idx, "prop_victory_stele", 58.5f, 13.3f, 3.0f, 4.5f, levelHeightPx, "Props", 1, Color.white);
            }
            else if (id == OldCity.WhiteSpire)
            {
                // Hollow Knight White Palace spinning saw decor along the spire!
                PlaceExpansionProp(ref idx, "prop_white_saw_decor", 12.0f, 18.0f, 2.8f, 2.8f, levelHeightPx, "BackgroundMid", 2, new Color(0.95f, 0.98f, 1f, 0.85f), sawSpin);
                PlaceExpansionProp(ref idx, "prop_white_saw_decor", 27.0f, 15.0f, 3.0f, 3.0f, levelHeightPx, "BackgroundMid", 2, new Color(0.95f, 0.98f, 1f, 0.85f), -sawSpin);
                PlaceExpansionProp(ref idx, "prop_white_saw_decor", 43.0f, 11.0f, 3.0f, 3.0f, levelHeightPx, "BackgroundMid", 2, new Color(0.95f, 0.98f, 1f, 0.85f), sawSpin * 1.2f);
                PlaceExpansionProp(ref idx, "prop_white_saw_decor", 56.0f, 10.0f, 2.8f, 2.8f, levelHeightPx, "BackgroundMid", 2, new Color(0.95f, 0.98f, 1f, 0.85f), -sawSpin * 1.2f);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 18.0f, 14.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 35.0f, 10.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
                PlaceExpansionProp(ref idx, "prop_parkour_checkpoint", 52.0f, 6.0f, 1.5f, 3.0f, levelHeightPx, "Props", 1, Color.white);
                PlaceExpansionProp(ref idx, "prop_victory_stele", 63.0f, 3.3f, 3.0f, 4.5f, levelHeightPx, "Props", 1, Color.white);
            }
        }
    }
}
