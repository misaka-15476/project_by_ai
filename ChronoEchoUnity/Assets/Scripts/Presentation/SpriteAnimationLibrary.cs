using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    public sealed class SpriteAnimationLibrary
    {
        private readonly ProceduralPixelArtFactory _art;
        private readonly Sprite[] _hero = Load("Hero_Master", 8, 8);
        private readonly Sprite[] _enemy = Load("Enemies_Master", 6, 6);
        private readonly Sprite[] _archon = Load("Archon_Master", 4, 4);
        private readonly Sprite[] _tiles = Load("Tileset_Master", 8, 8);
        private readonly Sprite[] _props = Load("Props_Master", 6, 6);
        private readonly Sprite[] _fx = Load("VFX_Master", 8, 8);
        private readonly Sprite[] _far = Load("Background_Far", 1, 2);
        private readonly Sprite[] _near = Load("Background_Near", 1, 2);

        public SpriteAnimationLibrary(ProceduralPixelArtFactory art)
        {
            _art = art;
        }

        private static Sprite[] Load(string name, int columns, int rows)
        {
            Sprite[] frames = new Sprite[columns * rows];
            string prefix = "Art/Sliced/" + name + "/" + name;
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Resources.Load<Sprite>(prefix + "_r" + (i / columns) + "_c" + (i % columns));
            return frames;
        }

        public struct Motion
        {
            private PlayerAnimState _state;
            public float Age { get; private set; }

            public void Advance(PlayerAnimState state, float dt)
            {
                Age = state == _state ? Age + dt : 0f;
                _state = state;
            }

            // Durations mirror PlayerController's fixed-step action windows.
            private const float SlashDuration = 14f * GameConstants.FixedDtF;
            private const float DashDuration = 18f * GameConstants.FixedDtF;
            public int SlashFrame => Mathf.Min(7, (int)(Age * 8f / SlashDuration));

            public int Index
            {
                get
                {
                    int frame = (int)(Age * 12f);
                    switch (_state)
                    {
                        case PlayerAnimState.Run: return 8 + (int)(Age * 16f) % 8;
                        case PlayerAnimState.Jump: return 16 + Mathf.Min(7, (int)(Age * 24f));
                        case PlayerAnimState.Wall: return 24 + frame % 4;
                        case PlayerAnimState.Fall: return 28 + frame % 4;
                        case PlayerAnimState.Dash: return 32 + Mathf.Min(7, (int)(Age * 8f / DashDuration));
                        case PlayerAnimState.Slash: return 40 + Mathf.Min(15, (int)(Age * 16f / SlashDuration));
                        case PlayerAnimState.Dead: return 56 + Mathf.Min(7, (int)(Age * 24f));
                        default: return (int)(Age * 8f) % 8;
                    }
                }
            }
        }

        private Sprite Choose(Sprite slice, Sprite fallback) =>
            slice == null || _art.IsOverride(fallback) ? fallback : slice;

        public Sprite Hero(Motion motion, bool echo) =>
            Choose(_hero[motion.Index], echo ? _art.Echo : _art.Hero);

        public Sprite Enemy(EnemyView e, float age)
        {
            int frame = (int)(age * 12f);
            int progress = Mathf.Clamp((int)(e.Telegraph * 4f), 0, 3);
            int die = 9 + Mathf.Min(frame, 2);
            if (e.Kind == EnemyKind.Turret)
            {
                int index = !e.Alive ? die : e.State == "charge" ? 3 + progress :
                    e.State == "recover" ? 7 + Mathf.Min(1, frame) : frame % 3;
                return Choose(_enemy[index], _art.EnemyTurret);
            }
            if (e.Kind == EnemyKind.Shield)
            {
                int index = !e.Alive ? die : e.Stunned || e.State == "stunned" ? 7 + frame % 2 :
                    e.State == "alert" || e.State == "block" ? 4 + frame % 3 : frame % 4;
                return Choose(_enemy[12 + index], _art.EnemyShield);
            }
            int stalker = !e.Alive ? die : e.State == "telegraph" ? 2 + progress / 2 :
                e.State == "lunge" ? 4 + Mathf.Min(2, frame) :
                e.State == "recover" ? 7 + Mathf.Min(1, frame) : frame % 2;
            return Choose(_enemy[24 + stalker], _art.EnemyStalker);
        }

        // A missing body piece requires the whole procedural boss, never a torso in a limb slot.
        public bool HasBody(int phase)
        {
            return !_art.IsOverride(_art.BossArchon) && _archon[phase] && _archon[2 + phase] && _archon[4 + phase] &&
                _archon[6 + phase] && _archon[8] && _archon[9];
        }

        public Sprite Part(int index) => _archon[index] ?? (index == 14 ? _art.ShieldArc :
            index == 15 ? _art.Particle : index >= 12 ? _art.ShieldArc :
            index >= 10 ? _art.WhitePixel : _art.BossArchon);

        public Sprite Background(int layer, out bool fallback)
        {
            Sprite sprite = layer < 2 ? _far[layer] : _near[layer - 2];
            fallback = sprite == null;
            return sprite ?? _art.WhitePixel;
        }

        public Sprite Prop(int row, int column, Sprite fallback) => Choose(_props[row * 6 + column], fallback);
        public Sprite Hud(int column) => Prop(5, column, _art.WhitePixel);
        public Sprite Fx(int row, int column, Sprite fallback) => Choose(_fx[row * 8 + column], fallback);

        // V05 atlas cells carry different margins from the original grid cut.
        private static readonly int[] TileLeft = { 21,17,13,9,4,0 };
        private static readonly int[] SpikeTop = { 51,58,53,53,50,55 };
        private readonly System.Collections.Generic.Dictionary<int,Sprite> _trimmed = new System.Collections.Generic.Dictionary<int,Sprite>();

        public void ReleaseTiles()
        {
            foreach (Sprite tile in _trimmed.Values) Object.Destroy(tile);
            _trimmed.Clear();
        }

        private Sprite TrimCell(Sprite source, int row, int column, bool left, bool right)
        {
            if (source.texture.width != 208 || source.texture.height != 208) return source;
            int key = (row * 6 + column) * 4 + (left ? 1 : 0) + (right ? 2 : 0);
            if (_trimmed.TryGetValue(key, out Sprite cached)) return cached;
            int insetL = row == 2 ? 19 : row == 3 ? 0 : left ? 9 : 2;
            int insetR = row == 2 ? 19 : row == 3 ? 0 : right ? 9 : 2;
            int top = row == 0 ? 23 : row == 1 ? 20 : row == 2 ? 27 : SpikeTop[column];
            int bottom = row == 0 ? 205 : row == 1 ? 201 : row == 2 ? (column < 2 ? 153 : 103) : 187;
            var rect = new Rect(TileLeft[column]+insetL, 208-bottom, 187-insetL-insetR, bottom-top);
            return _trimmed[key] = Sprite.Create(source.texture, rect, Vector2.one * .5f, rect.width, 0, SpriteMeshType.FullRect);
        }

        public Sprite Tile(LevelData level, int x, int y, TileType type)
        {
            bool Solid(int tx, int ty)
            {
                if (tx < 0 || tx >= level.Width || ty < 0 || ty >= level.Height) return false;
                int i = ty * level.Width + tx;
                return i < level.Grid.Length && level.Grid[i] == (int)TileType.Solid;
            }

            bool up = Solid(x, y - 1), down = Solid(x, y + 1);
            bool left = Solid(x - 1, y), right = Solid(x + 1, y);

            {
                int zoneCol = level.Chapter ? Mathf.Clamp(ChapterRun.Zone(level.Id), 0, 4) : 5;
                int row = type == TileType.Spike ? 3 : type == TileType.OneWay ? 2 : !up ? 0 : 1;
                Sprite zoneTile = Art02.Get($"Zone_Tiles_{row}_{zoneCol}");
                if (zoneTile != null)
                {
                    Sprite fallback = type == TileType.OneWay ? _art.TileOneWay
                        : type == TileType.Spike ? _art.TileSpike : _art.TileSolid;
                    return Choose(TrimCell(zoneTile, row, zoneCol, left, right), fallback);
                }
            }

            int hash = unchecked(x * 73856093 ^ y * 19349663);
            hash ^= hash >> 13;
            if (type == TileType.OneWay) return Choose(_tiles[32 + (hash & 3)], _art.TileOneWay);
            if (type == TileType.Spike)
                return Choose(_tiles[40 + (down ? 0 : up ? 1 : right ? 2 : left ? 3 : 0)], _art.TileSpike);

            int index = !up ? (!left ? 0 : !right ? 2 : 1) :
                !down ? (!left ? 8 : !right ? 10 : 9) :
                !left ? 3 : !right ? 5 : 16 + (hash & 7);
            return Choose(_tiles[index], _art.TileSolid);
        }
    }
}
