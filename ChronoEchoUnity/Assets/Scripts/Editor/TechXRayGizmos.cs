using System.Collections.Generic;
using ChronoEcho.Core;
using ChronoEcho.Presentation;
using UnityEditor;
using UnityEngine;

namespace ChronoEcho.Editor
{
    /// <summary>
    /// Scene View Engineering X-Ray Gizmos for GameBootstrap.
    /// Strictly uses WorldPresenter.WorldToUnity / SimRectToUnityCenter / SimDirToUnity
    /// so Scene View AABBs, rays, velocity vectors, and Echo trails never drift from rendered sprites.
    /// </summary>
    public static class TechXRayGizmos
    {
        private static readonly Color CyanColor = new Color(0.27f, 0.84f, 0.81f, 0.95f);
        private static readonly Color CyanLight = new Color(0.69f, 0.96f, 0.90f, 0.95f);
        private static readonly Color VioletColor = new Color(0.55f, 0.35f, 0.96f, 0.95f);
        private static readonly Color VermilionColor = new Color(0.87f, 0.33f, 0.31f, 0.95f);
        private static readonly Color CrimsonColor = new Color(0.95f, 0.16f, 0.28f, 1.0f);
        private static readonly Color AmberColor = new Color(0.90f, 0.68f, 0.35f, 0.95f);
        private static readonly Color GridBoundColor = new Color(0.46f, 0.52f, 0.60f, 0.35f);

        [DrawGizmo(GizmoType.Active | GizmoType.NonSelected)]
        private static void DrawChronoEchoGizmos(GameBootstrap bootstrap, GizmoType gizmoType)
        {
            if (bootstrap == null) return;
            WorldView view = bootstrap.CurrentView;
            if (view == null || view.Level == null) return;

            LevelData level = view.Level;
            float levelHeightPx = level.Height * GameConstants.TileSize;
            float alpha = Mathf.Clamp01(bootstrap.LastAlpha);

            // 1. Level bounds outline
            Gizmos.color = GridBoundColor;
            Vector3 boundsCenter = new Vector3(level.Width * 0.5f, level.Height * 0.5f, 0f);
            Gizmos.DrawWireCube(boundsCenter, new Vector3(level.Width, level.Height, 0.05f));

            // 2. Plate-to-Gate wiring & prop AABBs
            Dictionary<string, PlateView> plateMap = new Dictionary<string, PlateView>();
            if (view.Plates != null)
            {
                for (int i = 0; i < view.Plates.Count; i++)
                {
                    PlateView p = view.Plates[i];
                    plateMap[p.Id] = p;
                    DrawSimAabb(p.X, p.Y, p.W, p.H, levelHeightPx, p.Pressed ? CyanColor : AmberColor);
                }
            }

            if (view.Gates != null)
            {
                for (int i = 0; i < view.Gates.Count; i++)
                {
                    GateView g = view.Gates[i];
                    Color gateCol = g.Open ? CyanColor : AmberColor;
                    DrawSimAabb(g.X, g.Y, g.W, g.H, levelHeightPx, gateCol);

                    if (plateMap.TryGetValue(g.PlateId, out PlateView linked))
                    {
                        Vector3 pCenter = WorldPresenter.SimRectToUnityCenter(linked.X, linked.Y, linked.W, linked.H, levelHeightPx);
                        Vector3 gCenter = WorldPresenter.SimRectToUnityCenter(g.X, g.Y, g.W, g.H, levelHeightPx);
                        Vector3 midA = new Vector3((pCenter.x + gCenter.x) * 0.5f, pCenter.y, 0f);
                        Vector3 midB = new Vector3((pCenter.x + gCenter.x) * 0.5f, gCenter.y, 0f);

                        Gizmos.color = gateCol;
                        Gizmos.DrawLine(pCenter, midA);
                        Gizmos.DrawLine(midA, midB);
                        Gizmos.DrawLine(midB, gCenter);
                        Gizmos.DrawSphere(pCenter, 0.08f);
                        Gizmos.DrawSphere(gCenter, 0.08f);
                    }
                }
            }

            // 3. Echo recorded path polyline
            if (view.Echo != null && view.Echo.RecordingPath != null && view.Echo.RecordingPath.Count >= 2)
            {
                Gizmos.color = VioletColor;
                IReadOnlyList<Vec2> path = view.Echo.RecordingPath;
                int stride = Mathf.Max(1, path.Count / 96);
                Vector3 prev = WorldPresenter.WorldToUnity(path[0].X, path[0].Y, levelHeightPx);
                for (int i = stride; i < path.Count; i += stride)
                {
                    Vector3 cur = WorldPresenter.WorldToUnity(path[i].X, path[i].Y, levelHeightPx);
                    Gizmos.DrawLine(prev, cur);
                    prev = cur;
                }
                Vector3 tail = WorldPresenter.WorldToUnity(path[path.Count - 1].X, path[path.Count - 1].Y, levelHeightPx);
                Gizmos.DrawLine(prev, tail);
            }

            // 4. Player AABB (cyan), velocity vector, and slash hitbox
            if (view.Player != null)
            {
                PlayerView p = view.Player;
                float px = Mathf.Lerp(p.PrevX, p.X, alpha);
                float py = Mathf.Lerp(p.PrevY, p.Y, alpha);
                Vector3 pCenter = DrawSimAabb(px, py, p.W, p.H, levelHeightPx, CyanColor);
                DrawVelocityVector(pCenter, p.Vx, p.Vy, CyanLight);

                if (p.SlashTimer > 0f)
                {
                    DrawSlashHitbox(pCenter, p.SlashDirX, p.SlashDirY, p.Facing, CyanLight);
                }
            }

            // 5. Echo AABB (violet), velocity vector, and slash hitbox
            if (view.Echo != null && view.Echo.Active)
            {
                EchoView e = view.Echo;
                float ex = Mathf.Lerp(e.PrevX, e.X, alpha);
                float ey = Mathf.Lerp(e.PrevY, e.Y, alpha);
                Vector3 eCenter = DrawSimAabb(ex, ey, e.W, e.H, levelHeightPx, VioletColor);
                DrawVelocityVector(eCenter, e.Vx, e.Vy, VioletColor);

                if (e.SlashActive)
                {
                    DrawSlashHitbox(eCenter, e.SlashDirX, e.SlashDirY, e.Facing, VioletColor);
                }
            }

            // 6. Enemies AABBs (vermilion) & velocity vectors
            if (view.Enemies != null)
            {
                for (int i = 0; i < view.Enemies.Count; i++)
                {
                    EnemyView en = view.Enemies[i];
                    if (!en.Alive) continue;
                    float ex = Mathf.Lerp(en.PrevX, en.X, alpha);
                    float ey = Mathf.Lerp(en.PrevY, en.Y, alpha);
                    Vector3 center = DrawSimAabb(ex, ey, en.W, en.H, levelHeightPx, VermilionColor);
                    DrawVelocityVector(center, en.Vx, en.Vy, AmberColor);
                }
            }

            // 7. Boss ARCHON-0 AABB (crimson), velocity vector, and lance telegraph
            if (view.Boss != null && view.Boss.Active && view.Boss.Alive)
            {
                BossView b = view.Boss;
                float bx = Mathf.Lerp(b.PrevX, b.X, alpha);
                float by = Mathf.Lerp(b.PrevY, b.Y, alpha);
                Vector3 bCenter = DrawSimAabb(bx, by, b.W, b.H, levelHeightPx, CrimsonColor);
                DrawVelocityVector(bCenter, b.Vx, b.Vy, CrimsonColor);

                if (b.Telegraph > 0.01f)
                {
                    Vector3 dir = new Vector3(Mathf.Cos(b.LanceAngle), -Mathf.Sin(b.LanceAngle), 0f);
                    Gizmos.color = AmberColor;
                    Gizmos.DrawLine(bCenter, bCenter + dir * 11.5f);
                }
            }

            // 8. Turret LOS rays
            if (view.Rays != null)
            {
                for (int i = 0; i < view.Rays.Count; i++)
                {
                    RayDebug ray = view.Rays[i];
                    Gizmos.color = ray.Hit ? VermilionColor : CyanLight;
                    Vector3 a = WorldPresenter.WorldToUnity(ray.X1, ray.Y1, levelHeightPx);
                    Vector3 b = WorldPresenter.WorldToUnity(ray.X2, ray.Y2, levelHeightPx);
                    Gizmos.DrawLine(a, b);
                    if (ray.Hit)
                    {
                        Gizmos.DrawWireSphere(b, 0.14f);
                    }
                }
            }
        }

        private static Vector3 DrawSimAabb(float xPx, float yPx, float wPx, float hPx, float levelHeightPx, Color color)
        {
            Vector3 center = WorldPresenter.SimRectToUnityCenter(xPx, yPx, wPx, hPx, levelHeightPx);
            Vector3 size = new Vector3(wPx / GameConstants.TileSize, hPx / GameConstants.TileSize, 0.05f);
            Gizmos.color = color;
            Gizmos.DrawWireCube(center, size);
            return center;
        }

        private static void DrawVelocityVector(Vector3 origin, float vxPx, float vyPx, Color color)
        {
            Vector2 vUnity = WorldPresenter.SimDirToUnity(vxPx, vyPx);
            float mag = vUnity.magnitude;
            if (mag < 0.25f) return;

            Vector2 dir = vUnity / mag;
            float len = Mathf.Min(2.4f, mag * 0.16f);
            Vector3 tip = origin + new Vector3(dir.x * len, dir.y * len, 0f);

            Gizmos.color = color;
            Gizmos.DrawLine(origin, tip);

            Vector3 perp = new Vector3(-dir.y, dir.x, 0f) * 0.11f;
            Vector3 back = new Vector3(dir.x, dir.y, 0f) * 0.18f;
            Gizmos.DrawLine(tip, tip - back + perp);
            Gizmos.DrawLine(tip, tip - back - perp);
        }

        private static void DrawSlashHitbox(Vector3 origin, float dirX, float dirY, int facing, Color color)
        {
            Vector2 dir = WorldPresenter.SimDirToUnity(dirX, dirY);
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = new Vector2(facing == 0 ? 1f : Mathf.Sign(facing), 0f);
            }
            dir.Normalize();

            Vector3 slashCenter = origin + new Vector3(dir.x * 0.95f, dir.y * 0.95f, 0f);
            Gizmos.color = color;
            Gizmos.DrawWireCube(slashCenter, new Vector3(1.5f, 1.15f, 0.05f));
            Gizmos.DrawLine(origin, slashCenter);
        }
    }
}
