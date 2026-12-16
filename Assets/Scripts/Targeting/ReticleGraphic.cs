using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// The aiming HUD's crosshair and lock markers, drawn as UI geometry: a few plain, anti-aliased strokes, each with a
    /// thin dark outline so it reads on bright and dark scenes alike. <see cref="TargetingHUD"/> sets the fields every
    /// frame and calls SetVerticesDirty.
    /// - Crosshair: a dot and four short ticks; violet over something grabbable, red over an enemy.
    /// - Grab lock: one violet ring with a cyan dot (the beam's two colours); it snaps in, and thickens while the beam holds.
    /// - Enemy lock: four red corner brackets that snap in.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ReticleGraphic : MaskableGraphic
    {
        public enum Kind { Crosshair, GrabLock, EnemyLock }

        public Kind kind;
        /// <summary>Marker radius in canvas units.</summary>
        public float radius = 30f;
        /// <summary>0 → 1 while the lock snaps in.</summary>
        public float appear = 1f;
        /// <summary>Not drawn any more (kept so TargetingHUD needs no change).</summary>
        public float ping = -1f;
        /// <summary>The beam holds this object (0..1, eased).</summary>
        public float latched;
        /// <summary>Crosshair: over something grabbable (0..1, eased) / over an enemy (0..1, eased).</summary>
        public float overGrab, overEnemy;
        /// <summary>Seconds, drives the held pulse.</summary>
        public float clock;
        public Color colorA = new Color(0.45f, 0.95f, 1f);
        public Color colorB = new Color(0.72f, 0.42f, 1f);
        public Color idleColor = new Color(1f, 1f, 1f, 0.92f);
        public Color enemyColor = new Color(1f, 0.35f, 0.25f);
        [Tooltip("Dark outline round every stroke, for contrast on bright scenes.")]
        public Color outlineColor = new Color(0f, 0f, 0f, 0.55f);
        [Tooltip("Outline width on each side (canvas units).")]
        public float outline = 1.3f;
        [Tooltip("Anti-aliasing fade at stroke edges (canvas units).")]
        public float feather = 1f;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float fade = color.a;
            if (fade <= 0.001f) return;
            switch (kind)
            {
                case Kind.Crosshair: DrawCrosshair(vh, fade); break;
                case Kind.GrabLock: DrawGrabLock(vh, fade); break;
                case Kind.EnemyLock: DrawEnemyLock(vh, fade); break;
            }
        }

        // ---------- Shapes ----------

        void DrawCrosshair(VertexHelper vh, float fade)
        {
            float g = Mathf.Clamp01(overGrab), e = Mathf.Clamp01(overEnemy) * (1f - g);
            Color c = Color.Lerp(Color.Lerp(idleColor, colorB, g), enemyColor, e);
            float inner = Mathf.Lerp(7f, 5f, Mathf.Max(g, e));
            float outer = Mathf.Lerp(15f, 12f, Mathf.Max(g, e));
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Dir(i * 90f);
                Stroke(vh, d * inner, d * outer, 2.4f, c, fade);
            }
            Disc(vh, Vector2.zero, 2f, c, fade);
        }

        void DrawGrabLock(VertexHelper vh, float fade)
        {
            float a = Smooth(Mathf.Clamp01(appear));
            float lat = Mathf.Clamp01(latched);
            float r = radius * Mathf.Lerp(1.6f, 1f, a) * (1f - 0.1f * lat);
            float f = fade * a;
            float thick = Mathf.Lerp(2.6f, 3.6f, lat);
            Arc(vh, Vector2.zero, r, thick, 0f, 360f, colorB, f);
            float pulse = 1f + 0.25f * lat * Mathf.Sin(clock * 8f);
            Disc(vh, Vector2.zero, 2.8f * pulse, colorA, f);
        }

        void DrawEnemyLock(VertexHelper vh, float fade)
        {
            float a = Smooth(Mathf.Clamp01(appear));
            float r = radius * Mathf.Lerp(1.6f, 1f, a);
            float f = fade * a;
            float len = r * 0.4f;
            for (int i = 0; i < 4; i++)
            {
                float ang = 45f + i * 90f;
                Vector2 corner = Dir(ang) * r;
                Stroke(vh, corner, corner + Dir(ang + 135f) * len, 2.6f, enemyColor, f);
                Stroke(vh, corner, corner + Dir(ang - 135f) * len, 2.6f, enemyColor, f);
            }
        }

        // ---------- Primitives (each draws its dark outline first, then the colour on top) ----------

        static float Smooth(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

        static Vector2 Dir(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }

        Color Fade(Color c, float fade) { c.a *= fade; return c; }

        void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float thick, Color c, float fade)
        {
            Band(vh, a, b, thick * 0.5f + outline, Fade(outlineColor, fade));
            Band(vh, a, b, thick * 0.5f, Fade(c, fade));
        }

        void Arc(VertexHelper vh, Vector2 centre, float r, float thick, float from, float to, Color c, float fade)
        {
            Ring(vh, centre, r, thick * 0.5f + outline, from, to, Fade(outlineColor, fade));
            Ring(vh, centre, r, thick * 0.5f, from, to, Fade(c, fade));
        }

        void Disc(VertexHelper vh, Vector2 centre, float r, Color c, float fade)
        {
            DiscFill(vh, centre, r + outline, Fade(outlineColor, fade));
            DiscFill(vh, centre, r, Fade(c, fade));
        }

        /// <summary>A straight strip with round-ish soft ends: clear edge, solid middle, clear edge.</summary>
        void Band(VertexHelper vh, Vector2 a, Vector2 b, float half, Color c)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 0.0001f) return;
            d.Normalize();
            Vector2 n = new Vector2(-d.y, d.x);
            Color clear = c; clear.a = 0f;
            float e = feather;
            Vector2 a0 = a - d * (half * 0.5f), b0 = b + d * (half * 0.5f);   // square-ish caps under the feather
            int i0 = vh.currentVertCount;
            // 4 columns along (feather, solid, solid, feather) x 4 rows across.
            Vector2[] along = { a0 - d * e, a0, b0, b0 + d * e };
            float[] across = { half + e, half, -half, -half - e };
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 4; k++)
                {
                    bool solid = (i == 1 || i == 2) && (k == 1 || k == 2);
                    vh.AddVert(along[i] + n * across[k], solid ? c : clear, Vector4.zero);
                }
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < 3; k++)
                {
                    int p = i0 + i * 4 + k;
                    Quad(vh, p, p + 4, p + 5, p + 1);
                }
        }

        void Ring(VertexHelper vh, Vector2 centre, float r, float half, float from, float to, Color c)
        {
            Color clear = c; clear.a = 0f;
            int steps = Mathf.Max(8, Mathf.CeilToInt(Mathf.Abs(to - from) / 4f));
            float[] radii = { r + half + feather, r + half, Mathf.Max(0f, r - half), Mathf.Max(0f, r - half - feather) };
            Color[] cols = { clear, c, c, clear };
            int start = vh.currentVertCount;
            for (int s = 0; s <= steps; s++)
            {
                Vector2 d = Dir(Mathf.Lerp(from, to, (float)s / steps));
                for (int k = 0; k < 4; k++) vh.AddVert(centre + d * radii[k], cols[k], Vector4.zero);
            }
            for (int s = 0; s < steps; s++)
            {
                int a = start + s * 4, b = a + 4;
                for (int k = 0; k < 3; k++) Quad(vh, a + k, b + k, b + k + 1, a + k + 1);
            }
        }

        void DiscFill(VertexHelper vh, Vector2 centre, float r, Color c)
        {
            Color clear = c; clear.a = 0f;
            const int steps = 20;
            int s0 = vh.currentVertCount;
            vh.AddVert(centre, c, Vector4.zero);
            for (int s = 0; s < steps; s++)
            {
                Vector2 d = Dir(s * 360f / steps);
                vh.AddVert(centre + d * r, c, Vector4.zero);
                vh.AddVert(centre + d * (r + feather), clear, Vector4.zero);
            }
            for (int s = 0; s < steps; s++)
            {
                int i = s0 + 1 + s * 2, j = s0 + 1 + ((s + 1) % steps) * 2;
                vh.AddTriangle(s0, i, j);
                Quad(vh, i, i + 1, j + 1, j);
            }
        }

        static void Quad(VertexHelper vh, int a, int b, int c, int d)
        {
            vh.AddTriangle(a, b, c);
            vh.AddTriangle(c, d, a);
        }
    }
}
