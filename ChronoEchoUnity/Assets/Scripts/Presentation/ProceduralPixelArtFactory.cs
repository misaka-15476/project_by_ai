using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Optional Inspector sprite overrides. Any non-null slot overrides both Resources and procedural fallback.
    /// </summary>
    [Serializable]
    public class SpriteOverrideConfig
    {
        public Sprite Hero;
        public Sprite Echo;
        public Sprite EnemyTurret;
        public Sprite EnemyShield;
        public Sprite EnemyStalker;
        public Sprite BossArchon;
        public Sprite TileSolid;
        public Sprite TileOneWay;
        public Sprite TileSpike;
        public Sprite PlateOff;
        public Sprite PlateOn;
        public Sprite GateClosed;
        public Sprite GateOpen;
        public Sprite CrystalActive;
        public Sprite CrystalEmpty;
        public Sprite CheckpointOff;
        public Sprite CheckpointOn;
        public Sprite GoalOpen;
        public Sprite GoalSealed;
        public Sprite BulletEnemy;
        public Sprite BulletParried;
        public Sprite BulletEcho;
        public Sprite SlashArc;
        public Sprite ShieldArc;
        public Sprite Particle;
    }

    /// <summary>
    /// Generates crisp Point-filtered 32-PPU pixel-art Sprites using Astra's 12-color
    /// Industrial Cyber-Ink palette, and seamlessly prefers sliced art in
    /// Resources/Art/Sliced/ or Inspector Sprite overrides whenever present.
    /// </summary>
    public sealed class ProceduralPixelArtFactory : IDisposable
    {
        // Astra 12-Color Industrial Cyber-Ink Palette
        public static readonly Color OutlineDark = Hex("#10131F");
        public static readonly Color ShadowDeep = Hex("#191F30");
        public static readonly Color SteelDarkBlue = Hex("#283449");
        public static readonly Color MetalMid = Hex("#43536A");
        public static readonly Color MetalLight = Hex("#758599");
        public static readonly Color BoneWhite = Hex("#D8D6C9");
        public static readonly Color HeroCyan = Hex("#45D6CF");
        public static readonly Color CyanHighlight = Hex("#B1F5E5");
        public static readonly Color HostileVermilion = Hex("#DD534E");
        public static readonly Color DarkCrimson = Hex("#803944");
        public static readonly Color RustBrown = Hex("#895447");
        public static readonly Color AmberWarn = Hex("#E6AD59");

        // Accent tint for Chrono-Echo hologram
        public static readonly Color EchoViolet = new Color(0.55f, 0.35f, 0.96f, 0.85f);

        private const float Ppu = GameConstants.TileSize;
        private const string ResourcesRoot = "Art/Sliced/";

        private readonly SpriteOverrideConfig _overrides;
        private readonly bool _loadResources;
        private readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(32);
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>(32);
        private readonly List<Sprite> _ownedSprites = new List<Sprite>(32);
        private bool _disposed;

        public ProceduralPixelArtFactory(SpriteOverrideConfig overrides = null, bool loadResources = true)
        {
            _overrides = overrides;
            _loadResources = loadResources;
        }

        public Sprite Hero => GetOrCreate("Hero", "Hero_Master/Hero_Master_r0_c0", _overrides != null ? _overrides.Hero : null, BuildHeroSprite);
        public Sprite Echo => GetOrCreate("Echo", "Hero_Master/Hero_Master_r0_c0", _overrides != null ? _overrides.Echo : null, BuildEchoSprite);
        public Sprite EnemyTurret => GetOrCreate("EnemyTurret", "Enemies_Master/Enemies_Master_r0_c0", _overrides != null ? _overrides.EnemyTurret : null, BuildTurretSprite);
        public Sprite EnemyShield => GetOrCreate("EnemyShield", "Enemies_Master/Enemies_Master_r2_c0", _overrides != null ? _overrides.EnemyShield : null, BuildShieldEnemySprite);
        public Sprite EnemyStalker => GetOrCreate("EnemyStalker", "Enemies_Master/Enemies_Master_r4_c0", _overrides != null ? _overrides.EnemyStalker : null, BuildStalkerSprite);
        public Sprite BossArchon => GetOrCreate("BossArchon", "Archon_Master/Archon_Master_r0_c0", _overrides != null ? _overrides.BossArchon : null, BuildBossSprite);

        public Sprite TileSolid => GetOrCreate("TileSolid", "Tileset_Master/Tileset_Master_r2_c0", _overrides != null ? _overrides.TileSolid : null, BuildTileSolidSprite);
        public Sprite TileOneWay => GetOrCreate("TileOneWay", "Tileset_Master/Tileset_Master_r4_c1", _overrides != null ? _overrides.TileOneWay : null, BuildTileOneWaySprite);
        public Sprite TileSpike => GetOrCreate("TileSpike", "Tileset_Master/Tileset_Master_r5_c0", _overrides != null ? _overrides.TileSpike : null, BuildTileSpikeSprite);

        public Sprite PlateOff => GetOrCreate("PlateOff", "Props_Master/Props_Master_r0_c0", _overrides != null ? _overrides.PlateOff : null, () => BuildPlateSprite(false));
        public Sprite PlateOn => GetOrCreate("PlateOn", "Props_Master/Props_Master_r0_c2", _overrides != null ? _overrides.PlateOn : null, () => BuildPlateSprite(true));
        public Sprite GateClosed => GetOrCreate("GateClosed", "Props_Master/Props_Master_r1_c0", _overrides != null ? _overrides.GateClosed : null, () => BuildGateSprite(false));
        public Sprite GateOpen => GetOrCreate("GateOpen", "Props_Master/Props_Master_r1_c5", _overrides != null ? _overrides.GateOpen : null, () => BuildGateSprite(true));
        public Sprite CrystalActive => GetOrCreate("CrystalActive", "Props_Master/Props_Master_r4_c0", _overrides != null ? _overrides.CrystalActive : null, () => BuildCrystalSprite(true));
        public Sprite CrystalEmpty => GetOrCreate("CrystalEmpty", "Props_Master/Props_Master_r4_c1", _overrides != null ? _overrides.CrystalEmpty : null, () => BuildCrystalSprite(false));
        public Sprite CheckpointOff => GetOrCreate("CheckpointOff", "Props_Master/Props_Master_r2_c0", _overrides != null ? _overrides.CheckpointOff : null, () => BuildCheckpointSprite(false));
        public Sprite CheckpointOn => GetOrCreate("CheckpointOn", "Props_Master/Props_Master_r2_c4", _overrides != null ? _overrides.CheckpointOn : null, () => BuildCheckpointSprite(true));
        public Sprite GoalOpen => GetOrCreate("GoalOpen", "Props_Master/Props_Master_r3_c5", _overrides != null ? _overrides.GoalOpen : null, () => BuildGoalSprite(false));
        public Sprite GoalSealed => GetOrCreate("GoalSealed", "Props_Master/Props_Master_r3_c0", _overrides != null ? _overrides.GoalSealed : null, () => BuildGoalSprite(true));

        public Sprite BulletEnemy => GetOrCreate("BulletEnemy", "VFX_Master/VFX_Master_r6_c0", _overrides != null ? _overrides.BulletEnemy : null, () => BuildBulletSprite(HostileVermilion, BoneWhite));
        public Sprite BulletParried => GetOrCreate("BulletParried", "VFX_Master/VFX_Master_r6_c6", _overrides != null ? _overrides.BulletParried : null, () => BuildBulletSprite(AmberWarn, CyanHighlight));
        public Sprite BulletEcho => GetOrCreate("BulletEcho", "VFX_Master/VFX_Master_r6_c6", _overrides != null ? _overrides.BulletEcho : null, () => BuildBulletSprite(EchoViolet, CyanHighlight));
        public Sprite SlashArc => GetOrCreate("SlashArc", "VFX_Master/VFX_Master_r0_c3", _overrides != null ? _overrides.SlashArc : null, BuildSlashArcSprite);
        public Sprite ShieldArc => GetOrCreate("ShieldArc", "VFX_Master/VFX_Master_r7_c4", _overrides != null ? _overrides.ShieldArc : null, BuildShieldArcSprite);
        public Sprite Particle => GetOrCreate("Particle", "VFX_Master/particle", _overrides != null ? _overrides.Particle : null, BuildParticleSprite);
        public Sprite WhitePixel => GetOrCreate("WhitePixel", "VFX_Master/white_pixel", null, BuildWhitePixelSprite);

        private readonly HashSet<Sprite> _assigned = new HashSet<Sprite>();

        internal bool IsOverride(Sprite sprite) => _assigned.Contains(sprite);

        private Sprite GetOrCreate(string cacheKey, string resourceSubPath, Sprite overrideSprite, Func<Sprite> proceduralFactory)
        {
            if (_cache.TryGetValue(cacheKey, out Sprite cached) && cached != null)
            {
                return cached;
            }

            if (overrideSprite != null)
            {
                _assigned.Add(overrideSprite);
                _cache[cacheKey] = overrideSprite;
                return overrideSprite;
            }

            // Try flat and nested Resources/Art/Sliced/ paths so user-dropped Gemini slices auto-load.
            Sprite loaded = _loadResources ? Resources.Load<Sprite>(ResourcesRoot + resourceSubPath) : null;
            if (_loadResources && loaded == null)
            {
                loaded = Resources.Load<Sprite>(ResourcesRoot + cacheKey);
            }

            if (loaded != null)
            {
                _cache[cacheKey] = loaded;
                return loaded;
            }

            Sprite generated = proceduralFactory();
            _cache[cacheKey] = generated;
            return generated;
        }

        private Sprite CreateSpriteFromBuffer(string name, int w, int h, Color[] pixels, Vector2 pivot)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "ProcTex_" + name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0,
            };
            tex.SetPixels(pixels);
            tex.Apply(false, false);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), pivot, Ppu, 0, SpriteMeshType.FullRect);
            sprite.name = "ProcSprite_" + name;

            _ownedTextures.Add(tex);
            _ownedSprites.Add(sprite);
            return sprite;
        }

        private static Color[] NewBuffer(int w, int h)
        {
            return new Color[w * h];
        }

        private static void FillRect(Color[] buf, int w, int h, int x, int y, int rw, int rh, Color col)
        {
            int x0 = Mathf.Max(0, x);
            int y0 = Mathf.Max(0, y);
            int x1 = Mathf.Min(w, x + rw);
            int y1 = Mathf.Min(h, y + rh);
            for (int py = y0; py < y1; py++)
            {
                int row = py * w;
                for (int px = x0; px < x1; px++)
                {
                    buf[row + px] = col;
                }
            }
        }

        private static void SetPx(Color[] buf, int w, int h, int x, int y, Color col)
        {
            if (x >= 0 && x < w && y >= 0 && y < h)
            {
                buf[y * w + x] = col;
            }
        }

        private static void StrokeRect(Color[] buf, int w, int h, int x, int y, int rw, int rh, Color col)
        {
            FillRect(buf, w, h, x, y, rw, 1, col);
            FillRect(buf, w, h, x, y + rh - 1, rw, 1, col);
            FillRect(buf, w, h, x, y, 1, rh, col);
            FillRect(buf, w, h, x + rw - 1, y, 1, rh, col);
        }

        private Sprite BuildTileSolidSprite()
        {
            const int s = 32;
            Color[] b = NewBuffer(s, s);
            FillRect(b, s, s, 0, 0, s, s, SteelDarkBlue);
            // Top bevel & inner panel seams
            FillRect(b, s, s, 1, s - 3, s - 2, 2, MetalMid);
            FillRect(b, s, s, 1, s - 2, s - 2, 1, MetalLight);
            FillRect(b, s, s, 1, 1, s - 2, 3, ShadowDeep);
            StrokeRect(b, s, s, 0, 0, s, s, OutlineDark);
            // Panel groove
            FillRect(b, s, s, 4, 15, s - 8, 2, ShadowDeep);
            FillRect(b, s, s, 15, 4, 2, s - 8, ShadowDeep);
            // Corner rivets
            SetPx(b, s, s, 3, 3, MetalLight);
            SetPx(b, s, s, s - 4, 3, MetalLight);
            SetPx(b, s, s, 3, s - 5, MetalLight);
            SetPx(b, s, s, s - 4, s - 5, MetalLight);
            // Subtle rust weathering accent
            FillRect(b, s, s, 21, 5, 5, 3, RustBrown);
            FillRect(b, s, s, 23, 8, 2, 4, RustBrown);
            return CreateSpriteFromBuffer("TileSolid", s, s, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildTileOneWaySprite()
        {
            const int s = 32;
            Color[] b = NewBuffer(s, s);
            // Top industrial catwalk bar (top 10 px of the 32px cell)
            FillRect(b, s, s, 0, s - 10, s, 10, SteelDarkBlue);
            FillRect(b, s, s, 0, s - 3, s, 2, MetalLight);
            FillRect(b, s, s, 0, s - 10, s, 2, OutlineDark);
            FillRect(b, s, s, 0, s - 1, s, 1, OutlineDark);
            // Hazard amber ticks
            for (int x = 2; x < s - 2; x += 6)
            {
                FillRect(b, s, s, x, s - 7, 3, 3, AmberWarn);
            }
            // Grating struts underneath
            FillRect(b, s, s, 4, s - 14, 3, 4, MetalMid);
            FillRect(b, s, s, s - 7, s - 14, 3, 4, MetalMid);
            return CreateSpriteFromBuffer("TileOneWay", s, s, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildTileSpikeSprite()
        {
            const int s = 32;
            Color[] b = NewBuffer(s, s);
            // Base plate
            FillRect(b, s, s, 0, 0, s, 5, OutlineDark);
            FillRect(b, s, s, 1, 1, s - 2, 3, MetalMid);
            // Two sharp industrial spikes with vermilion tips
            int[] centers = { 8, 23 };
            for (int i = 0; i < centers.Length; i++)
            {
                int cx = centers[i];
                for (int y = 5; y < 27; y++)
                {
                    int half = Mathf.Max(0, (27 - y) / 3);
                    for (int x = cx - half; x <= cx + half; x++)
                    {
                        Color col = y > 20 ? HostileVermilion : (x == cx - half || x == cx + half ? OutlineDark : (x > cx ? MetalLight : MetalMid));
                        SetPx(b, s, s, x, y, col);
                    }
                }
                SetPx(b, s, s, cx, 27, CyanHighlight);
            }
            return CreateSpriteFromBuffer("TileSpike", s, s, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildHeroSprite()
        {
            const int w = 24;
            const int h = 32;
            Color[] b = NewBuffer(w, h);
            // Boots & legs
            FillRect(b, w, h, 6, 1, 4, 8, OutlineDark);
            FillRect(b, w, h, 13, 1, 4, 8, OutlineDark);
            FillRect(b, w, h, 7, 2, 2, 6, SteelDarkBlue);
            FillRect(b, w, h, 14, 2, 2, 6, SteelDarkBlue);
            // Asymmetric dark navy jacket torso
            FillRect(b, w, h, 5, 9, 13, 12, OutlineDark);
            FillRect(b, w, h, 6, 10, 11, 10, SteelDarkBlue);
            FillRect(b, w, h, 7, 11, 8, 7, MetalMid);
            // Temporal core on back
            FillRect(b, w, h, 4, 14, 3, 5, HeroCyan);
            SetPx(b, w, h, 5, 16, CyanHighlight);
            // Cyan scarf collar
            FillRect(b, w, h, 6, 19, 12, 3, HeroCyan);
            FillRect(b, w, h, 8, 20, 8, 1, CyanHighlight);
            // Head + Bone-white half-mask + narrow cyan visor
            FillRect(b, w, h, 6, 22, 11, 9, OutlineDark);
            FillRect(b, w, h, 7, 23, 9, 7, ShadowDeep);
            FillRect(b, w, h, 10, 23, 6, 6, BoneWhite);
            FillRect(b, w, h, 12, 26, 4, 2, HeroCyan);
            SetPx(b, w, h, 15, 27, CyanHighlight);
            // Mechanical right arm + cyan energy blade
            FillRect(b, w, h, 16, 12, 4, 5, MetalLight);
            FillRect(b, w, h, 19, 13, 4, 2, HeroCyan);
            SetPx(b, w, h, 22, 14, CyanHighlight);
            return CreateSpriteFromBuffer("Hero", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildEchoSprite()
        {
            const int w = 24;
            const int h = 32;
            Color[] b = NewBuffer(w, h);
            Color body = new Color(0.52f, 0.36f, 0.94f, 0.78f);
            Color edge = new Color(0.27f, 0.84f, 0.81f, 0.92f);
            Color core = new Color(0.70f, 0.96f, 0.90f, 0.95f);

            FillRect(b, w, h, 6, 1, 4, 8, body);
            FillRect(b, w, h, 13, 1, 4, 8, body);
            FillRect(b, w, h, 5, 9, 13, 12, body);
            StrokeRect(b, w, h, 5, 9, 13, 12, edge);
            FillRect(b, w, h, 6, 19, 12, 3, core);
            FillRect(b, w, h, 6, 22, 11, 9, body);
            StrokeRect(b, w, h, 6, 22, 11, 9, edge);
            FillRect(b, w, h, 12, 26, 4, 2, core);

            // Subtle hologram scanline transparency
            for (int y = 0; y < h; y += 3)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = b[y * w + x];
                    if (c.a > 0f)
                    {
                        c.a *= 0.55f;
                        b[y * w + x] = c;
                    }
                }
            }
            return CreateSpriteFromBuffer("Echo", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildTurretSprite()
        {
            const int s = 28;
            Color[] b = NewBuffer(s, s);
            // Pedestal
            FillRect(b, s, s, 4, 1, 20, 8, OutlineDark);
            FillRect(b, s, s, 6, 2, 16, 6, SteelDarkBlue);
            // Armored turret head
            FillRect(b, s, s, 4, 9, 18, 14, OutlineDark);
            FillRect(b, s, s, 5, 10, 16, 12, MetalMid);
            FillRect(b, s, s, 6, 19, 14, 2, MetalLight);
            // Barrel pointing right
            FillRect(b, s, s, 20, 13, 7, 5, OutlineDark);
            FillRect(b, s, s, 21, 14, 5, 3, MetalLight);
            // Vermilion sensor eye
            FillRect(b, s, s, 14, 14, 5, 4, HostileVermilion);
            SetPx(b, s, s, 17, 16, BoneWhite);
            return CreateSpriteFromBuffer("EnemyTurret", s, s, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildShieldEnemySprite()
        {
            const int w = 28;
            const int h = 32;
            Color[] b = NewBuffer(w, h);
            // Heavy frame
            FillRect(b, w, h, 4, 1, 14, 28, OutlineDark);
            FillRect(b, w, h, 5, 2, 12, 26, SteelDarkBlue);
            FillRect(b, w, h, 6, 14, 10, 10, MetalMid);
            // Visor
            FillRect(b, w, h, 11, 22, 5, 3, HostileVermilion);
            // Bone-white ceramic front riot shield
            FillRect(b, w, h, 19, 3, 7, 25, OutlineDark);
            FillRect(b, w, h, 20, 4, 5, 23, BoneWhite);
            FillRect(b, w, h, 21, 12, 3, 8, DarkCrimson);
            FillRect(b, w, h, 22, 14, 2, 4, HostileVermilion);
            return CreateSpriteFromBuffer("EnemyShield", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildStalkerSprite()
        {
            const int w = 26;
            const int h = 28;
            Color[] b = NewBuffer(w, h);
            // Agile crouched chassis
            FillRect(b, w, h, 4, 1, 5, 8, OutlineDark);
            FillRect(b, w, h, 15, 1, 5, 8, OutlineDark);
            FillRect(b, w, h, 4, 9, 17, 11, OutlineDark);
            FillRect(b, w, h, 5, 10, 15, 9, ShadowDeep);
            FillRect(b, w, h, 7, 12, 11, 5, DarkCrimson);
            // Angular head + glowing vermilion visor
            FillRect(b, w, h, 8, 19, 12, 7, OutlineDark);
            FillRect(b, w, h, 9, 20, 10, 5, MetalMid);
            FillRect(b, w, h, 13, 21, 6, 3, HostileVermilion);
            SetPx(b, w, h, 17, 22, AmberWarn);
            // Forward claw blade
            FillRect(b, w, h, 19, 11, 6, 3, HostileVermilion);
            return CreateSpriteFromBuffer("EnemyStalker", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildBossSprite()
        {
            const int w = 56;
            const int h = 64;
            Color[] b = NewBuffer(w, h);

            // Floating broken clock halo behind shoulders
            for (int a = 0; a < 360; a += 6)
            {
                if (a > 75 && a < 115) continue; // broken arc
                float rad = a * Mathf.Deg2Rad;
                int hx = 28 + Mathf.RoundToInt(Mathf.Cos(rad) * 23f);
                int hy = 38 + Mathf.RoundToInt(Mathf.Sin(rad) * 21f);
                FillRect(b, w, h, hx - 1, hy - 1, 3, 3, AmberWarn);
            }

            // Legs / heavy mechanical greaves
            FillRect(b, w, h, 14, 2, 10, 18, OutlineDark);
            FillRect(b, w, h, 32, 2, 10, 18, OutlineDark);
            FillRect(b, w, h, 16, 4, 6, 15, MetalMid);
            FillRect(b, w, h, 34, 4, 6, 15, MetalMid);

            // Ceramic armored torso
            FillRect(b, w, h, 11, 19, 34, 28, OutlineDark);
            FillRect(b, w, h, 13, 21, 30, 24, BoneWhite);
            FillRect(b, w, h, 16, 23, 24, 18, MetalLight);
            // Central reactor fissure
            FillRect(b, w, h, 24, 25, 8, 12, DarkCrimson);
            FillRect(b, w, h, 26, 27, 4, 8, HostileVermilion);
            SetPx(b, w, h, 28, 31, AmberWarn);

            // Shoulder pauldrons
            FillRect(b, w, h, 5, 34, 11, 14, OutlineDark);
            FillRect(b, w, h, 7, 36, 8, 10, BoneWhite);
            FillRect(b, w, h, 40, 34, 11, 14, OutlineDark);
            FillRect(b, w, h, 41, 36, 8, 10, BoneWhite);

            // Head + crimson arbiter mono-eye
            FillRect(b, w, h, 19, 46, 18, 14, OutlineDark);
            FillRect(b, w, h, 21, 48, 14, 10, BoneWhite);
            FillRect(b, w, h, 24, 51, 8, 4, DarkCrimson);
            FillRect(b, w, h, 26, 52, 4, 2, HostileVermilion);

            // Temporal lance hilt on right
            FillRect(b, w, h, 45, 22, 9, 5, MetalMid);
            FillRect(b, w, h, 49, 23, 6, 3, HostileVermilion);

            return CreateSpriteFromBuffer("BossArchon", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildPlateSprite(bool pressed)
        {
            const int w = 32;
            const int h = 12;
            Color[] b = NewBuffer(w, h);
            Color glow = pressed ? HeroCyan : AmberWarn;
            FillRect(b, w, h, 0, 0, w, 5, OutlineDark);
            FillRect(b, w, h, 1, 1, w - 2, 3, MetalMid);
            int capH = pressed ? 3 : 6;
            FillRect(b, w, h, 2, 5, w - 4, capH, OutlineDark);
            FillRect(b, w, h, 3, 5, w - 6, capH - 1, glow);
            return CreateSpriteFromBuffer(pressed ? "PlateOn" : "PlateOff", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildGateSprite(bool open)
        {
            const int w = 24;
            const int h = 32;
            Color[] b = NewBuffer(w, h);
            Color barCol = open ? new Color(HeroCyan.r, HeroCyan.g, HeroCyan.b, 0.25f) : AmberWarn;
            // Side emitter rails
            FillRect(b, w, h, 0, 0, 4, h, OutlineDark);
            FillRect(b, w, h, w - 4, 0, 4, h, OutlineDark);
            FillRect(b, w, h, 1, 1, 2, h - 2, MetalLight);
            FillRect(b, w, h, w - 3, 1, 2, h - 2, MetalLight);
            // Energy barrier core
            FillRect(b, w, h, 5, 0, w - 10, h, barCol);
            if (!open)
            {
                for (int y = 3; y < h; y += 6)
                {
                    FillRect(b, w, h, 5, y, w - 10, 2, HostileVermilion);
                }
            }
            return CreateSpriteFromBuffer(open ? "GateOpen" : "GateClosed", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildCrystalSprite(bool active)
        {
            const int s = 24;
            Color[] b = NewBuffer(s, s);
            Color fill = active ? HeroCyan : new Color(MetalMid.r, MetalMid.g, MetalMid.b, 0.45f);
            Color core = active ? CyanHighlight : new Color(MetalLight.r, MetalLight.g, MetalLight.b, 0.4f);
            int cx = s / 2;
            int cy = s / 2;
            for (int y = 2; y < s - 2; y++)
            {
                int dy = Mathf.Abs(y - cy);
                int maxDx = Mathf.Max(0, 9 - dy);
                for (int x = cx - maxDx; x <= cx + maxDx; x++)
                {
                    bool border = x == cx - maxDx || x == cx + maxDx;
                    bool inner = Mathf.Abs(x - cx) <= 2 && dy <= 4;
                    SetPx(b, s, s, x, y, border ? OutlineDark : (inner ? core : fill));
                }
            }
            return CreateSpriteFromBuffer(active ? "CrystalActive" : "CrystalEmpty", s, s, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildCheckpointSprite(bool active)
        {
            const int w = 24;
            const int h = 36;
            Color[] b = NewBuffer(w, h);
            Color lamp = active ? HeroCyan : AmberWarn;
            FillRect(b, w, h, 6, 0, 12, 6, OutlineDark);
            FillRect(b, w, h, 8, 1, 8, 4, MetalMid);
            FillRect(b, w, h, 10, 6, 4, 22, OutlineDark);
            FillRect(b, w, h, 11, 6, 2, 22, MetalLight);
            // Beacon head
            FillRect(b, w, h, 6, 26, 12, 8, OutlineDark);
            FillRect(b, w, h, 8, 28, 8, 4, lamp);
            if (active)
            {
                FillRect(b, w, h, 9, 29, 6, 2, CyanHighlight);
            }
            return CreateSpriteFromBuffer(active ? "CheckpointOn" : "CheckpointOff", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildGoalSprite(bool sealedState)
        {
            const int w = 44;
            const int h = 56;
            Color[] b = NewBuffer(w, h);
            Color portal = sealedState ? new Color(DarkCrimson.r, DarkCrimson.g, DarkCrimson.b, 0.85f) : new Color(HeroCyan.r, HeroCyan.g, HeroCyan.b, 0.48f);
            Color accent = sealedState ? HostileVermilion : CyanHighlight;

            // Cyber-Torii pillars & lintel
            FillRect(b, w, h, 4, 0, 8, 44, OutlineDark);
            FillRect(b, w, h, 5, 1, 6, 42, SteelDarkBlue);
            FillRect(b, w, h, w - 12, 0, 8, 44, OutlineDark);
            FillRect(b, w, h, w - 11, 1, 6, 42, SteelDarkBlue);
            FillRect(b, w, h, 0, 44, w, 10, OutlineDark);
            FillRect(b, w, h, 2, 46, w - 4, 6, MetalMid);
            FillRect(b, w, h, 6, 48, w - 12, 2, accent);

            // Inner portal field
            FillRect(b, w, h, 12, 2, w - 24, 42, portal);
            if (sealedState)
            {
                // Crimson lock bars
                for (int y = 8; y < 40; y += 9)
                {
                    FillRect(b, w, h, 12, y, w - 24, 3, HostileVermilion);
                }
            }
            else
            {
                FillRect(b, w, h, 18, 8, w - 36, 30, new Color(CyanHighlight.r, CyanHighlight.g, CyanHighlight.b, 0.7f));
            }
            return CreateSpriteFromBuffer(sealedState ? "GoalSealed" : "GoalOpen", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildBulletSprite(Color outer, Color inner)
        {
            const int s = 14;
            Color[] b = NewBuffer(s, s);
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d <= 2.4f) SetPx(b, s, s, x, y, inner);
                    else if (d <= 4.8f) SetPx(b, s, s, x, y, outer);
                    else if (d <= 6.0f) SetPx(b, s, s, x, y, OutlineDark);
                }
            }
            return CreateSpriteFromBuffer("Bullet_" + ColorUtility.ToHtmlStringRGB(outer), s, s, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildSlashArcSprite()
        {
            const int w = 48;
            const int h = 36;
            Color[] b = NewBuffer(w, h);
            Vector2 center = new Vector2(10f, h * 0.5f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - center.x;
                    float dy = y - center.y;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dx < 0f) continue;
                    if (r >= 24f && r <= 34f)
                    {
                        SetPx(b, w, h, x, y, r >= 29f ? CyanHighlight : HeroCyan);
                    }
                }
            }
            return CreateSpriteFromBuffer("SlashArc", w, h, b, new Vector2(0.25f, 0.5f));
        }

        private Sprite BuildShieldArcSprite()
        {
            const int w = 16;
            const int h = 42;
            Color[] b = NewBuffer(w, h);
            for (int y = 2; y < h - 2; y++)
            {
                float ny = (y - h * 0.5f) / (h * 0.5f);
                int curveX = Mathf.RoundToInt((1f - ny * ny) * 8f) + 3;
                FillRect(b, w, h, curveX - 2, y, 4, 1, HeroCyan);
                SetPx(b, w, h, curveX + 1, y, CyanHighlight);
            }
            return CreateSpriteFromBuffer("ShieldArc", w, h, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildParticleSprite()
        {
            const int s = 6;
            Color[] b = NewBuffer(s, s);
            FillRect(b, s, s, 0, 0, s, s, Color.white);
            return CreateSpriteFromBuffer("Particle", s, s, b, new Vector2(0.5f, 0.5f));
        }

        private Sprite BuildWhitePixelSprite()
        {
            const int s = 4;
            Color[] b = NewBuffer(s, s);
            FillRect(b, s, s, 0, 0, s, s, Color.white);
            return CreateSpriteFromBuffer("WhitePixel", s, s, b, new Vector2(0.5f, 0.5f));
        }

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            for (int i = 0; i < _ownedSprites.Count; i++)
            {
                Sprite s = _ownedSprites[i];
                if (s != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(s);
                    else UnityEngine.Object.DestroyImmediate(s);
                }
            }
            _ownedSprites.Clear();

            for (int i = 0; i < _ownedTextures.Count; i++)
            {
                Texture2D t = _ownedTextures[i];
                if (t != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(t);
                    else UnityEngine.Object.DestroyImmediate(t);
                }
            }
            _ownedTextures.Clear();
            _cache.Clear();
        }
    }
}
