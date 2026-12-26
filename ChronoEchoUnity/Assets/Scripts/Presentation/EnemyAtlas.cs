using System.Collections.Generic;
using ChronoEcho.Core;
using UnityEngine;
using static ChronoEcho.Core.EnemyEntity;

namespace ChronoEcho.Presentation
{
    // Each original 4x4 sheet occupies one strip. Row indices below are zero based,
    // four consecutive poses per row, in docs/GEMINI_ENEMIES order.
    internal static class EnemyAtlas
    {
        static readonly Dictionary<string, Sprite[]> Library = new Dictionary<string, Sprite[]>();

        public static bool Has(string name)
        {
            if (Library.TryGetValue(name, out var existing)) return existing != null && existing[0];
            var tex = Resources.Load<Texture2D>("Art/Sliced/Enemies/" + name);
            int count = name == "Archon" || name == "Zhou" ? 10 : name == "Stalker" ? 8 :
                name == "Hammer" || name == "Shield" ? 6 : 4;
            if (!tex || tex.width != 2048 || tex.height != count * 128)
            {
                Library[name] = null;
                Debug.LogWarning("Missing or resized enemy atlas " + name);
                return false;
            }
            var sprites = Library[name] = new Sprite[count * 16];
            for (int i = 0; i < sprites.Length; i++)
            {
                var rect = new Rect(i % 16 * 128, tex.height - 128 * (1 + i / 16), 128, 128);
                var sprite = Sprite.Create(tex, rect, Vector2.one * .5f, 128, 0, SpriteMeshType.FullRect);
                sprite.name = name + "_" + (i / 16 + 1).ToString("00") + "_" + (i % 16 + 1);
                sprites[i] = sprite;
            }
            return true;
        }

        static int Pose(EnemyView e, float age, int loop)
        {
            int tell = Mathf.Clamp((int)(4 * e.Telegraph), 0, 3);
            int hit = Mathf.Min(3, (int)(age * 18));
            int attack = Mathf.Clamp(e.AttackTicks / 5, 0, 3);
            bool warning = e.State == "telegraph" || e.State == "charge";
            bool moving = Mathf.Abs(e.Vx) > 2 || Mathf.Abs(e.X - e.PrevX) > .01f;
            bool recovery = e.State == "recover";
            int walk = (int)(age * 12) % 8;
            int death = Mathf.Min(7, (int)(age * 22));
            if (e.Id == "knight")
            {
                if (!e.Alive) return age < .35f ? 152 + death : 156 + loop;
                if (e.Stunned) return 148 + hit;
                if (e.HitFlash > 0 && e.Zhou == ZhouAction.None && !recovery) return 144 + loop;
                switch (e.Zhou)
                {
                    case ZhouAction.SlamWindup: return 64 + tell;
                    case ZhouAction.SweepWindup: return 32 + tell;
                    case ZhouAction.InterceptWindup: return 48 + tell;
                    case ZhouAction.InterceptLunge: return 52 + attack;
                    case ZhouAction.HighWindup: return 112 + tell;
                    case ZhouAction.HighLunge: return 116 + attack;
                }
                if (recovery)
                {
                    if (e.ZhouRecovery == ZhouAction.HighLunge) return 122 + Mathf.Min(5,e.AttackTicks/6);
                    if (e.ZhouRecovery == ZhouAction.InterceptLunge) return 60 + attack;
                    if (e.ZhouRecovery == ZhouAction.SweepWindup) return e.AttackTicks < 15 ? 38 + Mathf.Min(1,attack) : 28 + Mathf.Min(3,(e.AttackTicks-15)/3);
                    return 70 + Mathf.Min(5,e.AttackTicks/5);
                }
                if (e.Hp * 2 <= e.MaxHp) return (moving ? 104 : 100) + loop;
                return moving ? 16 + walk : loop;
            }
            if (e.Id == "dojo-hammer")
            {
                if (!e.Alive) return 88 + death;
                if (e.Stunned) return 76 + hit;
                if (e.HitFlash > 0 && !warning && !recovery && !e.HammerAir) return 72 + loop;
                if (e.HammerAir) return 52 + Mathf.Clamp((int)((e.Telegraph-.45f)*8),0,3);
                if (e.Hammer == HammerMoveKind.LeapSlam) return e.HammerImpact || recovery ? 58 + Mathf.Min(5,e.AttackTicks/8) : 48 + tell;
                if (e.Hammer == HammerMoveKind.Sweep) return e.HammerImpact || recovery ? (e.AttackTicks < 18 ? 38 + Mathf.Min(1,attack) : 44 + Mathf.Min(3,(e.AttackTicks-18)/8)) : 32 + tell;
                if (e.Hammer == HammerMoveKind.VerticalSlam && recovery)
                    return 22 + Mathf.Min(5,e.AttackTicks/8);
                if (warning) return e.HammerImpact ? 22 : 16 + tell;
                if (recovery) return 24 + hit;
                return moving ? 8 + walk : (e.Reinforced ? 80 : 0) + loop;
            }
            if (e.Id == "relay")
            {
                if (!e.Alive) return 56 + death;
                if (e.Stunned || e.HitFlash > 0) return (e.Stunned ? 52 : 48) + loop;
                if (e.Relay == RelayPhase.OverloadBlackout) return 40 + loop;
                if (e.Linked) return 36 + loop;
                if (warning) return 32 + tell;
                return moving ? 16 + loop : (recovery ? 44 : 0) + loop;
            }
            if (e.Id == "dojo-drone")
            {
                if (!e.Alive) return 56 + death;
                if (e.Stunned || e.HitFlash > 0) return (e.Stunned ? 52 : 48) + loop;
                if (e.Jammer == JammerPhase.Evade) return 24 + loop;
                if (warning) return e.Telegraph < .6f ? 32 + tell : 36 + loop;
                if (recovery) return 44 + hit;
                return (moving ? 8 : e.Vy < -5 ? 16 : e.Vy > 5 ? 20 : 0) + loop;
            }
            if (e.Kind == EnemyKind.Turret)
            {
                if (!e.Alive) return 56 + death;
                if (e.Stunned || e.HitFlash > 0) return 48 + loop;
                switch (e.Cannon)
                {
                    case TurretPhase.BurstCharge: return 24 + tell;
                    case TurretPhase.BurstGap: return 20 + loop;
                    case TurretPhase.Charge: return 16 + tell;
                    case TurretPhase.OverheatVent: return 40 + loop;
                    case TurretPhase.RoundRecover: return 20 + hit;
                    default: return (age < .5f ? 0 : 4) + loop;
                }
            }
            if (e.Kind == EnemyKind.Shield)
            {
                if (!e.Alive) return 88 + death;
                if (e.Stunned) return 76 + loop;
                if (e.HitFlash > 0 && e.State != "lunge" && !warning) return (e.ShieldActive ? 64 : 44) + loop;
                if (e.Guard == ShieldMove.WallRecoil) return 56 + attack;
                if (warning) return (e.Guard == ShieldMove.Charge ? 48 : 8) + tell;
                if (e.State == "lunge") return e.Guard == ShieldMove.Charge ? 52 + (e.AttackTicks/5)%4 : 24 + Mathf.Min(3,e.AttackTicks/4);
                if (recovery) return 40 + attack;
                return moving ? 16 + walk : (e.ShieldActive ? 8 : 0) + loop;
            }
            if (!e.Alive) return 120 + death;
            if (e.Stunned) return 108 + Mathf.Min(9, (int)(age * 20));
            if (e.HitFlash > 0) return 76 + loop;
            if (recovery) return 40 + attack;
            if (e.HunterAction == HunterMove.Retreat) return 44 + hit;
            if (warning || e.State == "lunge")
            {
                int start = e.HunterAction == HunterMove.DoubleClaw ? 64 :
                    e.HunterAction == HunterMove.Thrust ? 80 : e.HunterAction == HunterMove.Rising ? 90 :
                    e.HunterAction == HunterMove.Pounce ? 98 : 50;
                return start + (warning ? tell : 4 + hit);
            }
            return moving ? (Mathf.Abs(e.Vx) > 90 ? 24 : 16) + walk : (int)(age * 8) % 6;
        }

        public static bool Draw(SpriteRenderer sr, EnemyView e, float age, int facing, Vector3 center)
        {
            if (e.Id == "dojo-dummy") return false;
            string name = e.Id == "knight" ? "Zhou" : e.Id == "relay" ? "Relay" :
                e.Id == "dojo-hammer" ? "Hammer" : e.Id == "dojo-drone" ? "Jammer" :
                e.Kind == EnemyKind.Shield ? "Shield" : e.Kind == EnemyKind.Turret ? "Turret" : "Stalker";
            if (!Has(name)) return false;
            float size = name == "Zhou" ? 2.75f : name == "Hammer" ? 2.1f : name == "Stalker" ? 1.85f :
                name == "Jammer" ? 1.42f : name == "Turret" ? 1.55f : 1.9f;
            sr.sprite = Library[name][Pose(e, age, (int)(age * 9) % 4)];
            sr.transform.localScale = new Vector3(facing * size, size, 1);
            // Temporary braced advance until Shield_03 has distinct poses.
            if (name == "Shield" && e.Guard == ShieldMove.Bash)
                center.x += facing * (e.State == "lunge" ? .12f : -.06f * e.Telegraph);
            sr.transform.position = name == "Jammer" ? center :
                center + Vector3.up * (size * 62 / 128 - e.H / (2f * GameConstants.TileSize));
            return true;
        }

        public static Sprite[] Sheets(string name) => Has(name) ? Library[name] : null;

        public static Sprite ArchonFrame(int index) => Library["Archon"][index];

        public static void DrawBoss(SpriteRenderer body, SpriteRenderer[] parts, BossView b, float time, int facing)
        {
            int loop = (int)(time * 10) % 4;
            int tell = Mathf.Clamp((int)(4 * b.Telegraph), 0, 3);
            bool aim = b.State == "telegraph_lance", thrust = b.State == "lance_lunge";
            int frame = aim ? 16 + tell : thrust ? 20 + Mathf.Min(3,b.LanceTicks/10) :
                b.State == "telegraph_volley" ? 56 + tell : b.State == "volley_fire" ? 60 + loop :
                b.StaggerTimer > 0 ? 92 + loop : b.State == "intro" ? 4 + loop :
                b.Phase >= 2 ? 84 + loop : loop;
            body.sprite = ArchonFrame(frame);
            body.transform.localScale = new Vector3(facing * 3, 3, 1);
            for (int i = 0; i < parts.Length; i++) parts[i].enabled = i == 0 || i == 7;
            var ring = parts[0];
            ring.sprite = ArchonFrame((b.StaggerTimer > 0 ? 152 : 148) + loop);
            ring.transform.localPosition = new Vector3(-.18f, .34f, 0);
            ring.transform.localScale = Vector3.one * 3.25f;
            ring.transform.localRotation = Quaternion.Euler(0, 0, time * (b.Phase > 1 ? -48 : 18));
            var lance = parts[7];
            float angle = aim || thrust ? Mathf.Atan2(-Mathf.Sin(b.LanceAngle), facing * Mathf.Cos(b.LanceAngle)) : .38f;
            lance.sprite = ArchonFrame(144 + (thrust ? 2 : aim ? 1 : 0));
            lance.transform.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg);
            lance.transform.localScale = Vector3.one * 2.6f;
            lance.transform.localPosition = new Vector3(.38f, thrust ? .13f : -.12f, 0) +
                lance.transform.localRotation * Vector3.right * (thrust ? .9f : .60f);
        }
    }
}
