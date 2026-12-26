using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Renders dedicated VFX &amp; telegraphs for Zhou (Pendulum Knight) and ARCHON-0 new boss skills.
    /// Automatically uses bespoke Gemini sprites from Resources/Art/Sliced/BossSkills/ when present,
    /// and falls back cleanly to crisp pixel-styled procedural beams/rings otherwise.
    /// </summary>
    public sealed partial class WorldPresenter
    {
        private readonly List<SpriteRenderer> _bossSkillPool = new List<SpriteRenderer>();
        private static readonly Dictionary<string, Sprite> _bossSkillSpriteCache = new Dictionary<string, Sprite>();
        private static Sprite _bossSkillWhiteSprite;

        private static Sprite LoadBossSkillSprite(string name)
        {
            if (_bossSkillSpriteCache.TryGetValue(name, out Sprite cached))
                return cached;
            Sprite s = Resources.Load<Sprite>("Art/Sliced/BossSkills/" + name);
            if (s == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Art/Sliced/BossSkills/" + name);
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Point;
                    s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 32f);
                }
            }
            _bossSkillSpriteCache[name] = s;
            return s;
        }

        private static Sprite BossSkillFallbackSprite()
        {
            if (_bossSkillWhiteSprite == null)
            {
                Texture2D t = Texture2D.whiteTexture;
                _bossSkillWhiteSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width);
            }
            return _bossSkillWhiteSprite;
        }

        private void PlaceBossSkillFx(ref int idx, string spriteName, Vector3 pos, float widthTiles, float heightTiles, float angleDeg, Color color, int order = 26)
        {
            SpriteRenderer sr = GetOrAddRenderer(_bossSkillPool, idx++, "BossSkillFx", _vfxRoot, "VFX", order);
            Sprite bespoke = LoadBossSkillSprite(spriteName);
            sr.sprite = bespoke != null ? bespoke : BossSkillFallbackSprite();
            sr.color = bespoke != null ? new Color(1f, 1f, 1f, color.a) : color;
            sr.transform.position = pos;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);
            Fit(sr, widthTiles, heightTiles);
            sr.gameObject.SetActive(true);
        }

        private void RenderBossSkills(WorldView view, float alpha, float levelHeightPx)
        {
            int idx = 0;

            // 1) Zhou (Pendulum Knight) skill VFX
            if (view.Enemies != null)
            {
                for (int i = 0; i < view.Enemies.Count; i++)
                {
                    EnemyView e = view.Enemies[i];
                    if (e.Id != "knight" || !e.Alive) continue;

                    float ex = Mathf.Lerp(e.PrevX, e.X, alpha);
                    float ey = Mathf.Lerp(e.PrevY, e.Y, alpha);
                    Vector3 center = SimRectToUnityCenter(ex, ey, e.W, e.H, levelHeightPx);

                    // Skill 1: Pendulum Cyclone Charge (钟摆飓风斩)
                    if (e.Zhou == EnemyEntity.ZhouAction.CycloneWindup || e.Zhou == EnemyEntity.ZhouAction.CycloneDash)
                    {
                        bool dashing = e.Zhou == EnemyEntity.ZhouAction.CycloneDash;
                        float spin = _visualTime * (dashing ? 720f : 320f) * (e.Facing >= 0 ? -1f : 1f);
                        float pulse = 0.85f + Mathf.Sin(_visualTime * 28f) * 0.15f;
                        Color c = dashing
                            ? new Color(1f, 0.78f, 0.28f, 0.88f)
                            : new Color(0.35f, 0.92f, 1f, 0.45f + 0.4f * e.Telegraph);
                        PlaceBossSkillFx(ref idx, "boss_zhou_cyclone", center, (dashing ? 3.2f : 2.3f) * pulse, (dashing ? 2.4f : 1.9f) * pulse, spin, c, 26);
                        if (dashing)
                        {
                            // Trailing golden kinetic streak behind cyclone dash
                            Vector3 trailPos = center - new Vector3(e.Facing * 1.15f, 0f, 0f);
                            PlaceBossSkillFx(ref idx, "boss_zhou_cyclone_trail", trailPos, 2.4f, 0.9f, 0f, new Color(1f, 0.65f, 0.2f, 0.52f), 25);
                        }
                    }

                    // Skill 2: Twelve-Lamp Meteor Slam (十二灯审判砸)
                    if (e.Zhou == EnemyEntity.ZhouAction.MeteorWindup ||
                        e.Zhou == EnemyEntity.ZhouAction.MeteorLeap ||
                        e.Zhou == EnemyEntity.ZhouAction.MeteorCrash)
                    {
                        float floorY = (view.Level.Height - 2) * GameConstants.TileSize;
                        Vector3 beaconCenter = WorldToUnity(e.DangerX, floorY * 0.5f, levelHeightPx);
                        float beamW = e.Zhou == EnemyEntity.ZhouAction.MeteorCrash ? 2.4f : 0.9f + 0.7f * e.Telegraph;
                        float beamA = e.Zhou == EnemyEntity.ZhouAction.MeteorCrash ? 0.78f : 0.24f + 0.34f * Mathf.Abs(Mathf.Sin(_visualTime * 18f));
                        PlaceBossSkillFx(ref idx, "boss_zhou_meteor_beam", beaconCenter, beamW, view.Level.Height - 2f, 0f, new Color(1f, 0.82f, 0.32f, beamA), 24);

                        Vector3 groundRing = WorldToUnity(e.DangerX, floorY - 6f, levelHeightPx);
                        PlaceBossSkillFx(ref idx, "boss_zhou_meteor_ring", groundRing, 3.6f, 0.65f, 0f, new Color(1f, 0.48f, 0.18f, 0.85f), 27);
                    }

                    // Skill 3: Brass Pendulum Boomerang (黄铜摆锤回旋)
                    if (e.Zhou == EnemyEntity.ZhouAction.BoomerangWindup || e.Zhou == EnemyEntity.ZhouAction.BoomerangThrow)
                    {
                        float spin = _visualTime * 680f * (e.Facing >= 0 ? -1f : 1f);
                        Vector3 handPos = center + new Vector3(e.Facing * 0.9f, 0.1f, 0f);
                        PlaceBossSkillFx(ref idx, "boss_zhou_boomerang", handPos, 1.85f, 1.85f, spin, new Color(1f, 0.74f, 0.25f, 0.85f), 26);
                    }

                    // Skill 4: Twelve-Lamp Ember Rain (十二灯火雨)
                    if (e.Zhou == EnemyEntity.ZhouAction.LanternWindup || e.Zhou == EnemyEntity.ZhouAction.LanternRain)
                    {
                        float ceilingY = GameConstants.TileSize * 2.2f;
                        for (int k = -1; k <= 1; k++)
                        {
                            float lampX = e.X + e.W * 0.5f + k * 165f;
                            Vector3 lampPos = WorldToUnity(lampX, ceilingY, levelHeightPx);
                            float a = 0.45f + 0.45f * Mathf.Abs(Mathf.Sin(_visualTime * 16f + k));
                            PlaceBossSkillFx(ref idx, "boss_zhou_lantern_rain", lampPos, 2.2f, 2.2f, 0f, new Color(1f, 0.58f, 0.16f, a), 25);
                        }
                    }

                    // Skill 5: Tremor Triple-Cascade (震地连环三连波)
                    if (e.Zhou == EnemyEntity.ZhouAction.TremorWindup || e.Zhou == EnemyEntity.ZhouAction.TremorSlam)
                    {
                        float pulse = 1.0f + 0.4f * Mathf.Abs(Mathf.Sin(_visualTime * 26f));
                        Vector3 footPos = center + new Vector3(0f, -0.7f, 0f);
                        PlaceBossSkillFx(ref idx, "boss_zhou_tremor_wave", footPos, 4.2f * pulse, 0.95f, 0f, new Color(1f, 0.52f, 0.22f, 0.82f), 26);
                    }

                    // Skill 6: Ironclad Bull Rush (重甲冲撞铁壁)
                    if (e.Zhou == EnemyEntity.ZhouAction.BullWindup || e.Zhou == EnemyEntity.ZhouAction.BullCharge)
                    {
                        bool charging = e.Zhou == EnemyEntity.ZhouAction.BullCharge;
                        Vector3 frontPos = center + new Vector3(e.Facing * 0.95f, 0f, 0f);
                        PlaceBossSkillFx(ref idx, "boss_zhou_bull_shield", frontPos, charging ? 1.5f : 1.1f, 2.4f, 0f, new Color(1f, 0.34f, 0.18f, charging ? 0.92f : 0.65f), 27);
                    }
                }
            }

            // 2) ARCHON-0 skill VFX
            BossView boss = view.Boss;
            if (boss != null && boss.Active && boss.Alive)
            {
                float bx = Mathf.Lerp(boss.PrevX, boss.X, alpha);
                float by = Mathf.Lerp(boss.PrevY, boss.Y, alpha);
                Vector3 bCenter = SimRectToUnityCenter(bx, by, boss.W, boss.H, levelHeightPx);

                // Skill 1: Chrono Blink Cross-Slash (时序闪现十字斩)
                if (boss.State == "telegraph_blink" || boss.State == "blink_strike")
                {
                    bool struck = boss.State == "blink_strike";
                    float a = struck ? 0.88f : 0.35f + 0.5f * boss.Telegraph;
                    Color riftColor = struck ? new Color(1f, 0.28f, 0.34f, a) : new Color(0.28f, 0.94f, 1f, a);
                    PlaceBossSkillFx(ref idx, "boss_archon_blink_rift", bCenter, struck ? 3.4f : 2.2f, struck ? 3.4f : 2.8f, _visualTime * 240f, riftColor, 26);
                    if (struck)
                    {
                        // Dramatic X-cross blade flash
                        PlaceBossSkillFx(ref idx, "boss_archon_cross_slash", bCenter, 4.4f, 0.42f, 32f, new Color(1f, 0.85f, 0.45f, 0.9f), 27);
                        PlaceBossSkillFx(ref idx, "boss_archon_cross_slash", bCenter, 4.4f, 0.42f, -32f, new Color(1f, 0.32f, 0.36f, 0.9f), 27);
                    }
                }

                // Skill 2: Sanctum Orbital Barrage (圣堂星轨光雨)
                if (boss.State == "telegraph_orbital" || boss.State == "orbital_barrage")
                {
                    int cols = boss.Phase >= 2 ? 7 : 5;
                    float leftPx = 2f * GameConstants.TileSize;
                    float rightPx = (view.Level.Width - 2f) * GameConstants.TileSize;
                    float span = Mathf.Max(128f, (rightPx - leftPx) - 128f);
                    bool firing = boss.State == "orbital_barrage";
                    float pulse = firing ? 0.48f : (0.16f + 0.34f * boss.Telegraph) * (0.75f + 0.25f * Mathf.Sin(_visualTime * 24f));
                    Color colColor = firing ? new Color(1f, 0.34f, 0.28f, pulse) : new Color(0.98f, 0.78f, 0.32f, pulse);

                    for (int c = 0; c < cols; c++)
                    {
                        float frac = cols > 1 ? (float)c / (cols - 1) : 0.5f;
                        float colX = leftPx + 64f + span * frac;
                        Vector3 colPos = WorldToUnity(colX, levelHeightPx * 0.5f, levelHeightPx);
                        PlaceBossSkillFx(ref idx, "boss_archon_orbital_beam", colPos, firing ? 0.65f : 0.42f, view.Level.Height - 2f, 0f, colColor, 24);
                    }
                }

                // Skill 3: Chrono Spiral Nova (时序螺旋星环)
                if (boss.State == "telegraph_spiral" || boss.State == "spiral_nova")
                {
                    bool firing = boss.State == "spiral_nova";
                    float spin = _visualTime * (firing ? 420f : 180f);
                    Color c = firing ? new Color(0.28f, 0.95f, 1f, 0.9f) : new Color(1f, 0.82f, 0.32f, 0.45f + 0.4f * boss.Telegraph);
                    PlaceBossSkillFx(ref idx, "boss_archon_spiral_nova", bCenter, firing ? 4.2f : 2.8f, firing ? 4.2f : 2.8f, spin, c, 25);
                }

                // Skill 4: Phantom Triple-Thrust (极速三连影枪)
                if (boss.State == "telegraph_tri_thrust" || boss.State == "tri_thrust")
                {
                    bool thrusting = boss.State == "tri_thrust";
                    Vector3 streakPos = bCenter - new Vector3(boss.Facing * 1.1f, 0f, 0f);
                    PlaceBossSkillFx(ref idx, "boss_archon_tri_thrust", streakPos, thrusting ? 3.8f : 2.2f, 0.85f, 0f, new Color(1f, 0.25f, 0.36f, thrusting ? 0.92f : 0.6f), 26);
                }

                // Skill 5: Judgment Twin-Sweep (审判双扫光束)
                if (boss.State == "telegraph_sweep" || boss.State == "sweep_beam")
                {
                    bool firing = boss.State == "sweep_beam";
                    float deg = -boss.LanceAngle * Mathf.Rad2Deg;
                    Vector3 dir = new Vector3(Mathf.Cos(boss.LanceAngle), -Mathf.Sin(boss.LanceAngle), 0f);
                    Vector3 beamCenter = bCenter + dir * 5.2f;
                    Color c = firing ? new Color(1f, 0.22f, 0.32f, 0.88f) : new Color(1f, 0.76f, 0.26f, 0.35f + 0.4f * boss.Telegraph);
                    PlaceBossSkillFx(ref idx, "boss_archon_sweep_beam", beamCenter, 10.5f, firing ? 0.55f : 0.25f, deg, c, 26);
                }

                // Skill 6: Echo Mirage Convergence (时停回响分身阵)
                if (boss.State == "telegraph_mirage" || boss.State == "mirage_converge")
                {
                    float leftX = 2f * GameConstants.TileSize + 72f;
                    float rightX = (view.Level.Width - 2f) * GameConstants.TileSize - 72f;
                    float mY = by + boss.H * 0.25f;
                    float a = boss.State == "mirage_converge" ? 0.92f : 0.35f + 0.45f * boss.Telegraph;
                    PlaceBossSkillFx(ref idx, "boss_archon_mirage_clone", WorldToUnity(leftX, mY, levelHeightPx), 2.1f, 2.6f, 0f, new Color(0.28f, 0.92f, 1f, a), 25);
                    PlaceBossSkillFx(ref idx, "boss_archon_mirage_clone", WorldToUnity(rightX, mY, levelHeightPx), 2.1f, 2.6f, 0f, new Color(0.28f, 0.92f, 1f, a), 25);
                }
            }

            // Deactivate unused VFX pool entries
            for (int i = idx; i < _bossSkillPool.Count; i++)
            {
                if (_bossSkillPool[i] != null) _bossSkillPool[i].gameObject.SetActive(false);
            }
        }
    }
}
