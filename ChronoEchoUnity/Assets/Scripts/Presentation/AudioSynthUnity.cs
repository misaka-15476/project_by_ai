using System;
using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;

namespace ChronoEcho.Presentation
{
    /// <summary>
    /// Procedural WebAudio-inspired synthesizer using Unity AudioClip.Create.
    /// Zero external WAV dependencies; maps every GameEventType to crisp Cyber-Industrial SFX.
    /// </summary>
    public sealed class AudioSynthUnity : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const int VoicePoolSize = 8;

        [SerializeField] [Range(0f, 1f)] private float _volume = 0.7f;
        [SerializeField] private bool _muted;

        private readonly Dictionary<GameEventType, AudioClip> _clips = new Dictionary<GameEventType, AudioClip>(24);
        private readonly List<AudioSource> _voices = new List<AudioSource>(VoicePoolSize);
        private AudioClip _plateOffClip;
        private AudioClip[] _chimeNotes;
        private AudioClip _chimeResetClip, _prismPingClip;
        private AudioClip _bossMeteorClip, _bossCycloneClip, _bossBlinkClip, _bossOrbitalClip;
        private AudioClip _whiteSpireBgm, _furnaceDeepBgm;
        private readonly Dictionary<GameEventType, AudioClip> _imported = new Dictionary<GameEventType, AudioClip>();
        private AudioClip _respawn;
        private AudioSource _music, _charging;
        private readonly Dictionary<StrikeKind, AudioClip> _swings = new Dictionary<StrikeKind, AudioClip>();
        private readonly Dictionary<string, AudioClip> _tracks = new Dictionary<string, AudioClip>();
        private string _trackName;
        private int _nextVoice;
        private bool _initialized;

        public bool Muted
        {
            get => _muted;
            set
            {
                _muted = value;
                ApplyMixerState();
            }
        }

        public float Volume
        {
            get => _volume;
            set
            {
                _volume = Mathf.Clamp01(value);
                ApplyMixerState();
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            for (int i = 0; i < VoicePoolSize; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.volume = _muted ? 0f : _volume;
                _voices.Add(src);
            }

            BuildAllClips();
            // Imported resources are owned by Unity. Only destroy the legacy generated clips.
            void Bind(GameEventType type, string name)
            {
                var clip = Resources.Load<AudioClip>("Audio/SFX/" + name);
                if (clip != null) _imported[type] = clip;
            }
            Bind(GameEventType.EchoRecordStart, "echo_record_start");
            Bind(GameEventType.EchoSpawn, "echo_release");
            Bind(GameEventType.EchoClear, "echo_disappear");
            Bind(GameEventType.EchoBounce, "echo_bounce");
            Bind(GameEventType.PlateToggle, "gate_open");
            Bind(GameEventType.Slash, "sword_swing");
            Bind(GameEventType.EnemyHit, "sword_hit");
            Bind(GameEventType.ShieldBlock, "shield_block");
            Bind(GameEventType.Parry, "perfect_parry");
            Bind(GameEventType.ShieldBreak, "shield_break");
            Bind(GameEventType.PlayerHit, "player_hurt");
            Bind(GameEventType.ChargeStart, "charge_start");
            Bind(GameEventType.ChargeReady, "charge_ready");
            Bind(GameEventType.PerfectDodge, "perfect_dodge");
            Bind(GameEventType.PoiseBreak, "poise_break");
            Bind(GameEventType.Cross, "echo_cross");
            Bind(GameEventType.Pogo, "pogo_hit");
            Bind(GameEventType.HammerWarn, "hammer_warn");
            Bind(GameEventType.HammerSlam, "hammer_slam");
            Bind(GameEventType.JamLock, "jammer_lock");
            Bind(GameEventType.JamFire, "jammer_fire");
            Bind(GameEventType.Execute, "execute");
            Bind(GameEventType.DummyReset, "dummy_reset");
            Bind(GameEventType.TrainingClear, "training_success");
            string[] sounds = { "combo_one","combo_two","combo_three","air_slash","uppercut","downstrike","dash_cut","charge_release","riposte","execute" };
            for (int i=0;i<sounds.Length;i++) _swings[(StrikeKind)(i+1)] = Resources.Load<AudioClip>("Audio/SFX/" + sounds[i]);
            Bind(GameEventType.ShieldBlock, "armor_hit");
            _charging = gameObject.AddComponent<AudioSource>();
            _charging.loop = true;
            _charging.playOnAwake = false;
            _charging.clip = Resources.Load<AudioClip>("Audio/SFX/charge_loop");
            _respawn = Resources.Load<AudioClip>("Audio/SFX/player_respawn");
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.spatialBlend = 0;
            ApplyMixerState();
        }

        public void PlayRespawn()
        {
            if (_respawn != null && !_muted) _voices[0].PlayOneShot(_respawn);
        }

        private float _fade;
        private float _combatUntil;
        public float MusicLevel { get; set; } = 0.46f;

        private float _storyMix=1f;
        public void SetStoryMix(float amount)
        {
            _storyMix=Mathf.Clamp01(amount);
            if (_music!=null) _music.volume=_muted ? 0 : _volume * MusicLevel * _fade * _storyMix;
            if (_storyMix<1f && _charging!=null && _charging.isPlaying) _charging.Stop();
        }

        public bool Twist;
        public void UpdateMusic(WorldView view)
        {
            bool charging = !_muted && view.Mode == GameMode.Playing && view.Player.ChargeTicks >= 18;
            _charging.volume = _volume * .32f;
            if (charging && !_charging.isPlaying) _charging.Play();
            if (!charging && _charging.isPlaying) _charging.Stop();
            if (view.Mode == GameMode.Paused)
            {
                if (_music.isPlaying) _music.Pause();
                return;
            }
            if (view.Mode == GameMode.Title || view.Tick < 3) _combatUntil = 0;
            foreach (var enemy in view.Enemies)
            {
                if (enemy.Alive && Mathf.Abs(enemy.X - view.Player.X) < 230 &&
                    Mathf.Abs(enemy.Y - view.Player.Y) < 120) _combatUntil = view.ElapsedSec + 4;
            }
            int zone = ChapterRun.Zone(view.Level.Id);
            string zoneTrack = ChapterRun.Areas[Mathf.Clamp(zone, 0, ChapterRun.Areas.Length - 1)] + "_Theme";
            string name = view.Mode == GameMode.Title ? "Echoes_of_Tomorrow"
                : Twist ? "Protocol_Collapse"
                : view.Level.Id == "dojo" ? "Clockwork_Dojo"
                : view.Level.Id == "prologue-home" ? "Prologue_Kettle99"
                : view.Level.Id == OldCity.WhiteSpire || view.Level.Id == OldCity.ChimeSanctum ? "WhiteSpire_Procedural"
                : view.Level.Id == OldCity.FurnaceWell || view.Level.Id == OldCity.SlagGauntlet ? "FurnaceDeep_Procedural"
                : view.Level.Id == "knight" && view.Enemies.Count > 0
                    ? (view.Enemies[0].Alive ? "Furnace_Pursuit" : "Knight_TwelveLamps")
                : view.Boss != null && view.Boss.Alive ? (view.Boss.Phase == 2 ? "Archon_Overdrive" : "ARCHON_0")
                : view.Level.Chapter ? zoneTrack
                : _combatUntil > view.ElapsedSec ? "Temporal_Rush" : "Broken_Clockwork";
            if (_music.clip != null && !_music.isPlaying) _music.UnPause();
            _fade = Mathf.MoveTowards(_fade, name == _trackName ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            _music.volume = _muted ? 0f : _volume * MusicLevel * _fade * _storyMix;
            if (_fade > 0 || name == _trackName) return;
            _trackName = name;
            if (!_tracks.TryGetValue(name, out var clip))
            {
                if (name == "WhiteSpire_Procedural") clip = _whiteSpireBgm;
                else if (name == "FurnaceDeep_Procedural") clip = _furnaceDeepBgm;
                else clip = Resources.Load<AudioClip>("Audio/BGM/" + name);
                _tracks[name] = clip;
            }
            _music.Stop();
            _music.clip = clip;
            if (clip != null) _music.Play();
            else Debug.LogError("Missing BGM " + name);
        }

        public void PlayEvent(GameEvent ev)
        {
            if (_muted || _volume <= 0.001f) return;
            EnsureInitialized();

            AudioClip clip = null;
            float gain = 1f;
            float pitch = 1f;

            if (ev.Type == GameEventType.PlateToggle)
            {
                if (ev.Pressed && ev.Id == "ch1" && _chimeNotes != null) { clip = _chimeNotes[0]; gain = 0.95f; }
                else if (ev.Pressed && ev.Id == "ch2" && _chimeNotes != null) { clip = _chimeNotes[1]; gain = 0.95f; }
                else if (ev.Pressed && ev.Id == "ch3" && _chimeNotes != null) { clip = _chimeNotes[2]; gain = 1.0f; }
                else if (ev.Pressed && ev.Id != null && ev.Id.StartsWith("pr") && _prismPingClip != null) { clip = _prismPingClip; gain = 0.95f; }
                else { clip = ev.Pressed ? GetClip(GameEventType.PlateToggle) : _plateOffClip; gain = 0.7f; }
            }
            else if (ev.Type == GameEventType.ShieldBlock && ev.Id != null && ev.Id.StartsWith("ch") && _chimeResetClip != null)
            {
                clip = _chimeResetClip;
                gain = 0.85f;
            }
            else if ((ev.Type == GameEventType.HammerSlam || ev.Type == GameEventType.HammerWarn) && ev.Id == "meteor" && _bossMeteorClip != null)
            {
                clip = _bossMeteorClip;
                gain = ev.Type == GameEventType.HammerSlam ? 0.98f : 0.62f;
                pitch = ev.Type == GameEventType.HammerSlam ? 0.92f : 1.25f;
            }
            else if ((ev.Type == GameEventType.HammerSlam || ev.Type == GameEventType.HammerWarn) && (ev.Id == "cyclone" || ev.Id == "bull") && _bossCycloneClip != null)
            {
                clip = _bossCycloneClip;
                gain = 0.92f;
            }
            else if (ev.Type == GameEventType.BulletFire && (ev.Id == "blink_cross" || ev.Id == "tri_thrust" || ev.Id == "mirage_converge") && _bossBlinkClip != null)
            {
                clip = _bossBlinkClip;
                gain = 0.88f;
            }
            else if (ev.Type == GameEventType.BulletFire && (ev.Id == "orbital" || ev.Id == "sweep_beam" || ev.Id == "spiral_nova") && _bossOrbitalClip != null)
            {
                clip = _bossOrbitalClip;
                gain = 0.82f;
            }
            else
            {
                clip = ev.Type == GameEventType.Slash && _swings.TryGetValue(ev.Strike, out var swing) ? swing : GetClip(ev.Type);
                switch (ev.Type)
                {
                    case GameEventType.Land:
                        gain = Mathf.Clamp(0.35f + ev.Intensity * 0.45f, 0.35f, 0.85f);
                        break;
                    case GameEventType.Parry:
                        gain = 1.0f;
                        break;
                    case GameEventType.BossPhase2:
                    case GameEventType.BossDie:
                    case GameEventType.StageClear:
                        gain = 0.95f;
                        break;
                    case GameEventType.BulletFire:
                        gain = 0.45f;
                        pitch = ev.FromEcho ? 1.18f : 1.0f;
                        break;
                    default:
                        gain = 0.78f;
                        break;
                }
            }

            if (clip == null || _voices.Count == 0) return;

            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Count;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, Mathf.Clamp01(gain));
        }

        public void StopVoices()
        {
            foreach (AudioSource voice in _voices)
                if (voice != null) voice.Stop();
        }

        private AudioClip GetClip(GameEventType type)
        {
            if (_imported.TryGetValue(type, out AudioClip imported)) return imported;
            return _clips.TryGetValue(type, out AudioClip clip) ? clip : null;
        }

        private void ApplyMixerState()
        {
            float v = _muted ? 0f : _volume;
            if (_music != null) _music.volume = v * MusicLevel * _fade * _storyMix;
            for (int i = 0; i < _voices.Count; i++)
            {
                if (_voices[i] != null)
                {
                    _voices[i].volume = v;
                }
            }
        }

        private void BuildAllClips()
        {
            _clips[GameEventType.Jump] = CreateSweep("Jump", 0.11f, 240f, 560f, WaveKind.Triangle, 0.5f, 0.0f);
            _clips[GameEventType.Land] = CreateSweep("Land", 0.09f, 140f, 52f, WaveKind.Sine, 0.45f, 0.25f);
            _clips[GameEventType.WallJump] = CreateSweep("WallJump", 0.12f, 320f, 720f, WaveKind.Triangle, 0.5f, 0.1f);
            _clips[GameEventType.Dash] = CreateSweep("Dash", 0.16f, 680f, 160f, WaveKind.Saw, 0.35f, 0.45f);
            _clips[GameEventType.Slash] = CreateSweep("Slash", 0.13f, 920f, 220f, WaveKind.Saw, 0.32f, 0.52f);
            _clips[GameEventType.Parry] = CreateParryChime();
            _clips[GameEventType.EchoRecordStart] = CreateArpeggio("EchoRecStart", new float[] { 440f, 660f }, 0.065f, WaveKind.Sine, 0.45f);
            _clips[GameEventType.EchoSpawn] = CreateArpeggio("EchoSpawn", new float[] { 523.25f, 659.25f, 987.77f }, 0.07f, WaveKind.Triangle, 0.5f);
            _clips[GameEventType.EchoClear] = CreateSweep("EchoClear", 0.18f, 620f, 210f, WaveKind.Sine, 0.4f, 0.05f);
            _clips[GameEventType.EchoBounce] = CreateSweep("EchoBounce", 0.16f, 340f, 880f, WaveKind.Triangle, 0.55f, 0.0f);
            _clips[GameEventType.PlateToggle] = CreateSweep("PlateOn", 0.07f, 480f, 740f, WaveKind.Square, 0.32f, 0.0f);
            _plateOffClip = CreateSweep("PlateOff", 0.07f, 520f, 300f, WaveKind.Square, 0.28f, 0.0f);
            _clips[GameEventType.CrystalPickup] = CreateArpeggio("Crystal", new float[] { 784f, 1174.66f }, 0.06f, WaveKind.Sine, 0.5f);
            _clips[GameEventType.EnemyHit] = CreateSweep("EnemyHit", 0.11f, 260f, 95f, WaveKind.Square, 0.45f, 0.28f);
            _clips[GameEventType.EnemyDie] = CreateSweep("EnemyDie", 0.26f, 320f, 55f, WaveKind.Saw, 0.48f, 0.48f);
            _clips[GameEventType.ShieldBlock] = CreateSweep("ShieldBlock", 0.10f, 410f, 350f, WaveKind.Square, 0.42f, 0.15f);
            _clips[GameEventType.ShieldBreak] = CreateShieldBreak();
            _clips[GameEventType.BossPhase2] = CreateBossSubBassDrop();
            _clips[GameEventType.BossStagger] = CreateArpeggio("BossStagger", new float[] { 330f, 247f, 165f }, 0.09f, WaveKind.Saw, 0.55f);
            _clips[GameEventType.BossDie] = CreateBossExplosion();
            _clips[GameEventType.PlayerHit] = CreateSweep("PlayerHit", 0.18f, 190f, 68f, WaveKind.Saw, 0.55f, 0.38f);
            _clips[GameEventType.PlayerDie] = CreateArpeggio("PlayerDie", new float[] { 293.66f, 220f, 146.83f, 98f }, 0.08f, WaveKind.Saw, 0.5f);
            _clips[GameEventType.StageClear] = CreateArpeggio("StageClear", new float[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.095f, WaveKind.Triangle, 0.55f);
            _clips[GameEventType.Checkpoint] = CreateArpeggio("Checkpoint", new float[] { 587.33f, 880f }, 0.085f, WaveKind.Sine, 0.48f);
            _clips[GameEventType.BulletFire] = CreateSweep("BulletFire", 0.08f, 760f, 280f, WaveKind.Square, 0.25f, 0.1f);

            // v2.2.0 Harmonic Resonance Chimes (I=C5, II=G5, III=C6), Prism Ping, Boss 12-Skill SFX & Procedural Room BGM
            _chimeNotes = new[]
            {
                CreateBellNote("Chime1", 523.25f, 0.72f),
                CreateBellNote("Chime2", 783.99f, 0.78f),
                CreateBellNote("Chime3", 1046.50f, 0.95f),
            };
            _chimeResetClip = CreateSweep("ChimeReset", 0.30f, 210f, 88f, WaveKind.Triangle, 0.55f, 0.22f);
            _prismPingClip = CreateArpeggio("PrismPing", new float[] { 880f, 1318.5f, 1760f }, 0.08f, WaveKind.Sine, 0.55f);
            _bossMeteorClip = CreateSweep("BossMeteor", 0.48f, 220f, 44f, WaveKind.Saw, 0.52f, 0.42f);
            _bossCycloneClip = CreateSweep("BossCyclone", 0.34f, 160f, 620f, WaveKind.Saw, 0.38f, 0.48f);
            _bossBlinkClip = CreateSweep("BossBlink", 0.22f, 1280f, 310f, WaveKind.Triangle, 0.48f, 0.24f);
            _bossOrbitalClip = CreateArpeggio("BossOrbital", new float[] { 659.25f, 987.77f, 493.88f }, 0.065f, WaveKind.Square, 0.42f);
            _whiteSpireBgm = CreateWhiteSpireMusicLoop();
            _furnaceDeepBgm = CreateFurnaceMusicLoop();
        }

        private static AudioClip CreateBellNote(string name, float fundamentalHz, float durationSec)
        {
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Min(1f, i / 120f) * Mathf.Exp(-t * 3.8f);
                float val =
                    0.55f * Mathf.Sin(2f * Mathf.PI * fundamentalHz * t) +
                    0.28f * Mathf.Sin(2f * Mathf.PI * (fundamentalHz * 2.0f) * t) * Mathf.Exp(-t * 2.5f) +
                    0.17f * Mathf.Sin(2f * Mathf.PI * (fundamentalHz * 2.756f) * t) * Mathf.Exp(-t * 6.0f);
                samples[i] = Mathf.Clamp(val * env * 0.9f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("SFX_" + name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateWhiteSpireMusicLoop()
        {
            // Ethereal crystalline music-box + organ drone loop (8s seamless, D minor -> A minor -> Bb -> A)
            const float dur = 8.0f;
            int count = Mathf.RoundToInt(dur * SampleRate);
            float[] samples = new float[count];
            float[] melody = { 587.33f, 698.46f, 880.00f, 698.46f, 523.25f, 659.25f, 783.99f, 659.25f,
                               466.16f, 587.33f, 698.46f, 587.33f, 440.00f, 554.37f, 659.25f, 880.00f };
            float[] bass = { 146.83f, 130.81f, 116.54f, 110.00f };
            float stepDur = dur / melody.Length;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                int step = Mathf.Min(melody.Length - 1, (int)(t / stepDur));
                float localT = t - step * stepDur;
                float mEnv = Mathf.Min(1f, localT * 80f) * Mathf.Exp(-localT * 5.2f);
                float mHz = melody[step];
                float chime = (Mathf.Sin(2f * Mathf.PI * mHz * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * mHz * 2f * t) * 0.25f) * mEnv * 0.34f;
                float bHz = bass[step / 4];
                float pad = (Mathf.Sin(2f * Mathf.PI * bHz * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * bHz * 1.5f * t) * 0.3f) * 0.20f;
                samples[i] = Mathf.Clamp(chime + pad, -0.85f, 0.85f);
            }
            AudioClip clip = AudioClip.Create("BGM_WhiteSpire", count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateFurnaceMusicLoop()
        {
            // Deep industrial forge drone + rhythmic anvil pulse (4s seamless loop)
            const float dur = 4.0f;
            int count = Mathf.RoundToInt(dur * SampleRate);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float beatT = t % 0.5f;
                float pulse = Mathf.Exp(-beatT * 9f) * Mathf.Sin(2f * Mathf.PI * 65.41f * t) * 0.36f;
                float drone = (Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 82.41f * t) * 0.3f) * 0.24f;
                float anvil = (t % 1.0f < 0.14f) ? Mathf.Exp(-(t % 1.0f) * 26f) * Mathf.Sin(2f * Mathf.PI * 311.13f * t) * 0.18f : 0f;
                samples[i] = Mathf.Clamp(pulse + drone + anvil, -0.85f, 0.85f);
            }
            AudioClip clip = AudioClip.Create("BGM_FurnaceDeep", count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private enum WaveKind
        {
            Sine,
            Triangle,
            Square,
            Saw,
        }

        private static float EvalWave(WaveKind kind, float phase)
        {
            float p = phase - Mathf.Floor(phase);
            switch (kind)
            {
                case WaveKind.Sine:
                    return Mathf.Sin(p * Mathf.PI * 2f);
                case WaveKind.Triangle:
                    return 4f * Mathf.Abs(p - 0.5f) - 1f;
                case WaveKind.Square:
                    return p < 0.5f ? 1f : -1f;
                case WaveKind.Saw:
                    return 2f * p - 1f;
                default:
                    return 0f;
            }
        }

        private static float PseudoNoise(int i)
        {
            unchecked
            {
                uint n = (uint)i * 747796405u + 2891336453u;
                n = ((n >> (int)((n >> 28) + 4u)) ^ n) * 277803737u;
                n = (n >> 22) ^ n;
                return (n / (float)uint.MaxValue) * 2f - 1f;
            }
        }

        private static AudioClip CreateSweep(string name, float durationSec, float startHz, float endHz, WaveKind kind, float toneAmp, float noiseAmp)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(durationSec * SampleRate));
            float[] samples = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Min(1f, i / 120f) * Mathf.Pow(1f - t, 1.8f);
                float hz = Mathf.Lerp(startHz, endHz, t);
                phase += hz / SampleRate;
                float val = EvalWave(kind, phase) * toneAmp + PseudoNoise(i) * noiseAmp * (1f - t);
                samples[i] = Mathf.Clamp(val * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_" + name, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateParryChime()
        {
            // Metallic gold parry ring: harmonic FM bell chord + sharp transient
            float durationSec = 0.42f;
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            float[] freqs = { 880f, 1318.5f, 1760f, 2637f, 3520f };
            float[] weights = { 0.34f, 0.28f, 0.22f, 0.14f, 0.08f };

            for (int i = 0; i < count; i++)
            {
                float tSec = i / (float)SampleRate;
                float env = Mathf.Min(1f, i / 45f) * Mathf.Exp(-tSec * 7.2f);
                float sum = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float mod = Mathf.Sin(tSec * freqs[k] * 2.75f * Mathf.PI * 2f) * Mathf.Exp(-tSec * 18f) * 1.1f;
                    sum += Mathf.Sin(tSec * freqs[k] * Mathf.PI * 2f + mod) * weights[k];
                }
                float ping = PseudoNoise(i) * Mathf.Exp(-tSec * 90f) * 0.28f;
                samples[i] = Mathf.Clamp((sum + ping) * env * 1.15f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Parry", count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateShieldBreak()
        {
            float durationSec = 0.34f;
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Pow(1f - t, 1.4f);
                float hz = Mathf.Lerp(1280f, 180f, t);
                phase += hz / SampleRate;
                float crack = PseudoNoise(i) * ((i % 7 < 3) ? 0.55f : 0.2f);
                samples[i] = Mathf.Clamp((EvalWave(WaveKind.Square, phase) * 0.35f + crack) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_ShieldBreak", count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateBossSubBassDrop()
        {
            float durationSec = 0.72f;
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            float phase = 0f;
            float alarmPhase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Min(1f, i / 200f) * Mathf.Pow(1f - t, 0.9f);
                float subHz = Mathf.Lerp(115f, 34f, Mathf.Pow(t, 0.7f));
                phase += subHz / SampleRate;
                alarmPhase += (t < 0.4f ? 220f : 165f) / SampleRate;
                float sub = Mathf.Sin(phase * Mathf.PI * 2f) * 0.72f;
                float growl = EvalWave(WaveKind.Saw, alarmPhase) * 0.22f * (1f - t);
                samples[i] = Mathf.Clamp((sub + growl) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_BossPhase2", count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateBossExplosion()
        {
            float durationSec = 0.85f;
            int count = Mathf.RoundToInt(durationSec * SampleRate);
            float[] samples = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Pow(1f - t, 1.3f);
                float hz = Mathf.Lerp(160f, 28f, t);
                phase += hz / SampleRate;
                float boom = Mathf.Sin(phase * Mathf.PI * 2f) * 0.55f + PseudoNoise(i) * 0.45f * (1f - t * 0.6f);
                samples[i] = Mathf.Clamp(boom * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_BossDie", count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateArpeggio(string name, float[] notesHz, float noteDurSec, WaveKind kind, float amp)
        {
            int samplesPerNote = Mathf.Max(64, Mathf.RoundToInt(noteDurSec * SampleRate));
            int total = samplesPerNote * notesHz.Length;
            float[] samples = new float[total];

            for (int n = 0; n < notesHz.Length; n++)
            {
                float hz = notesHz[n];
                float phase = 0f;
                int offset = n * samplesPerNote;
                for (int i = 0; i < samplesPerNote; i++)
                {
                    float t = i / (float)samplesPerNote;
                    float env = Mathf.Min(1f, i / 80f) * Mathf.Pow(1f - t, 1.4f);
                    phase += hz / SampleRate;
                    samples[offset + i] = Mathf.Clamp(EvalWave(kind, phase) * amp * env, -1f, 1f);
                }
            }

            AudioClip clip = AudioClip.Create("SFX_" + name, total, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            foreach (KeyValuePair<GameEventType, AudioClip> pair in _clips)
            {
                if (pair.Value != null) Destroy(pair.Value);
            }
            _clips.Clear();
            if (_plateOffClip != null)
            {
                Destroy(_plateOffClip);
                _plateOffClip = null;
            }
        }
    }
}
