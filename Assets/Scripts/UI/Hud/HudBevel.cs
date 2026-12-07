using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// 2D HUD plate that reads as 3D: soft drop shadow, dark outline, a mitred bevel (lit top-left, shaded
    /// bottom-right, or the other way round when <see cref="sunken"/>), a gradient face, an optional gloss band and
    /// an inner line. Sizes are canvas units. The graphic colour tints everything.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class HudBevel : MaskableGraphic
    {
        [Header("Shadow")]
        [SerializeField] Vector2 shadowOffset = new Vector2(4f, -4f);
        [SerializeField] Color shadowColor = new Color(0f, 0f, 0f, 0f);
        [Header("Outline")]
        [SerializeField] float outline = 2f;
        [SerializeField] Color outlineColor = new Color(0.04f, 0.035f, 0.03f, 1f);
        [Header("Bevel")]
        [SerializeField] float bevel = 3f;
        [SerializeField] Color lightEdge = new Color(0.43f, 0.4f, 0.35f, 1f);
        [SerializeField] Color darkEdge = new Color(0.09f, 0.08f, 0.06f, 1f);
        [Tooltip("Pressed in: dark top-left, light bottom-right.")]
        [SerializeField] bool sunken;
        [Header("Face")]
        [SerializeField] Color fillTop = new Color(0.2f, 0.19f, 0.17f, 1f);
        [SerializeField] Color fillBottom = new Color(0.12f, 0.11f, 0.1f, 1f);
        [Tooltip("Alpha of a white band over the upper part of the face.")]
        [SerializeField] float gloss;
        [Header("Inner line")]
        [SerializeField] float innerLine;
        [SerializeField] float innerLineInset = 2f;
        [SerializeField] Color innerLineColor = new Color(0.54f, 0.45f, 0.25f, 0.7f);

        /// <summary>Recolours face and edges at once (one rebuild).</summary>
        public void SetColors(Color top, Color bottom, Color light, Color dark)
        {
            if (fillTop == top && fillBottom == bottom && lightEdge == light && darkEdge == dark) return;
            fillTop = top;
            fillBottom = bottom;
            lightEdge = light;
            darkEdge = dark;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            Vector2 min = r.min, max = r.max;

            if (shadowColor.a > 0f)
            {
                var soft = shadowColor;
                soft.a *= 0.35f;
                Rect(vh, min + shadowOffset * 1.6f, max + shadowOffset * 1.6f, soft);
                Rect(vh, min + shadowOffset, max + shadowOffset, shadowColor);
            }
            if (outline > 0f)
            {
                Rect(vh, min, max, outlineColor);
                min += Vector2.one * outline;
                max -= Vector2.one * outline;
            }
            if (bevel > 0f)
            {
                float b = bevel;
                Color top = sunken ? darkEdge : lightEdge;
                Color bottom = sunken ? lightEdge : darkEdge;
                Color left = Color.Lerp(top, bottom, 0.22f);
                Color right = Color.Lerp(bottom, top, 0.22f);
                Vector2 tl = new(min.x, max.y), tr = max, br = new(max.x, min.y), bl = min;
                Vector2 itl = tl + new Vector2(b, -b), itr = tr + new Vector2(-b, -b), ibr = br + new Vector2(-b, b), ibl = bl + new Vector2(b, b);
                Poly(vh, tl, tr, itr, itl, top);
                Poly(vh, bl, tl, itl, ibl, left);
                Poly(vh, br, bl, ibl, ibr, bottom);
                Poly(vh, tr, br, ibr, itr, right);
                min += Vector2.one * b;
                max -= Vector2.one * b;
            }
            if (max.x <= min.x || max.y <= min.y) return;

            HudMesh.Gradient(vh, min, max, fillTop * color, fillBottom * color);
            if (sunken)
            {
                // Inner shadow under the top edge sells the depth of a recess.
                float s = Mathf.Min(4f, (max.y - min.y) * 0.3f);
                HudMesh.Gradient(vh, new Vector2(min.x, max.y - s), max, new Color(0f, 0f, 0f, 0.45f) * color, new Color(0f, 0f, 0f, 0f));
            }
            if (gloss > 0f)
            {
                float h = (max.y - min.y) * 0.48f;
                HudMesh.Gradient(vh, new Vector2(min.x, max.y - h), max, new Color(1f, 1f, 1f, gloss) * color, new Color(1f, 1f, 1f, gloss * 0.15f) * color);
            }
            if (innerLine > 0f && innerLineColor.a > 0f)
            {
                var a = min + Vector2.one * innerLineInset;
                var c = max - Vector2.one * innerLineInset;
                float t = innerLine;
                Rect(vh, new Vector2(a.x, c.y - t), c, innerLineColor);
                Rect(vh, a, new Vector2(c.x, a.y + t), innerLineColor);
                Rect(vh, new Vector2(a.x, a.y + t), new Vector2(a.x + t, c.y - t), innerLineColor);
                Rect(vh, new Vector2(c.x - t, a.y + t), new Vector2(c.x, c.y - t), innerLineColor);
            }
        }

        void Rect(VertexHelper vh, Vector2 a, Vector2 b, Color c)
        {
            if (b.x <= a.x || b.y <= a.y) return;
            HudMesh.Quad(vh, a, b, c * color);
        }

        void Poly(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            Color32 k = col * color;
            HudMesh.Quad(vh, a, b, c, d, k, k, k, k);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif
    }
}
