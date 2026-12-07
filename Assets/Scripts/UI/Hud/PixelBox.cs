using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// Pixel-art box for the HUD drawn as flat quads: drop shadow, outer outline, frame with a light top-left and
    /// dark bottom-right bevel, fill, an optional thin inner line and a highlight "spark" pixel. Sizes are in
    /// box pixels of <see cref="unit"/> canvas units. The graphic colour tints everything.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PixelBox : MaskableGraphic
    {
        [SerializeField] float unit = 3f;
        [Header("Shadow")]
        [SerializeField] int shadow;
        [SerializeField] Color shadowColor = new Color(0f, 0f, 0f, 0.55f);
        [Header("Outline")]
        [SerializeField] int outline;
        [SerializeField] Color outlineColor = new Color(0.06f, 0.05f, 0.05f, 1f);
        [Header("Frame")]
        [SerializeField] int border = 1;
        [SerializeField] Color borderColor = new Color(0.55f, 0.45f, 0.25f, 1f);
        [SerializeField] Color bevelLight = new Color(1f, 1f, 1f, 0f);
        [SerializeField] Color bevelDark = new Color(0f, 0f, 0f, 0f);
        [Header("Fill")]
        [SerializeField] Color fill = new Color(0.17f, 0.15f, 0.14f, 1f);
        [Tooltip("Inner line, this many box pixels inside the frame (0 = none).")]
        [SerializeField] int innerLineInset;
        [SerializeField] Color innerLineColor = new Color(0.5f, 0.42f, 0.22f, 0.8f);
        [Tooltip("A light pixel in the top-left corner of the fill (alpha 0 = none).")]
        [SerializeField] Color spark = new Color(1f, 1f, 1f, 0f);

        public Color Fill { get => fill; set { if (fill == value) return; fill = value; SetVerticesDirty(); } }
        public Color BorderColor { get => borderColor; set { if (borderColor == value) return; borderColor = value; SetVerticesDirty(); } }
        public Color BevelLight { get => bevelLight; set { if (bevelLight == value) return; bevelLight = value; SetVerticesDirty(); } }
        public Color BevelDark { get => bevelDark; set { if (bevelDark == value) return; bevelDark = value; SetVerticesDirty(); } }
        public Color Spark { get => spark; set { if (spark == value) return; spark = value; SetVerticesDirty(); } }
        public Color InnerLineColor { get => innerLineColor; set { if (innerLineColor == value) return; innerLineColor = value; SetVerticesDirty(); } }
        public Color OutlineColor { get => outlineColor; set { if (outlineColor == value) return; outlineColor = value; SetVerticesDirty(); } }

        /// <summary>Sets the main colours at once (one rebuild).</summary>
        public void SetStyle(Color fill, Color border, Color light, Color dark)
        {
            if (this.fill == fill && borderColor == border && bevelLight == light && bevelDark == dark) return;
            this.fill = fill;
            borderColor = border;
            bevelLight = light;
            bevelDark = dark;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            var min = r.min;
            var max = r.max;
            float u = unit;

            if (shadow > 0) Add(vh, min + new Vector2(shadow * u, -shadow * u), max + new Vector2(shadow * u, -shadow * u), shadowColor);
            if (outline > 0)
            {
                Add(vh, min, max, outlineColor);
                min += Vector2.one * (outline * u);
                max -= Vector2.one * (outline * u);
            }
            if (border > 0)
            {
                float b = border * u;
                Add(vh, min, max, borderColor);
                if (bevelLight.a > 0f)
                {
                    Add(vh, new Vector2(min.x, max.y - b), new Vector2(max.x - b, max.y), bevelLight); // top
                    Add(vh, new Vector2(min.x, min.y + b), new Vector2(min.x + b, max.y - b), bevelLight); // left
                }
                if (bevelDark.a > 0f)
                {
                    Add(vh, new Vector2(min.x + b, min.y), new Vector2(max.x, min.y + b), bevelDark); // bottom
                    Add(vh, new Vector2(max.x - b, min.y + b), new Vector2(max.x, max.y - b), bevelDark); // right
                }
                min += Vector2.one * b;
                max -= Vector2.one * b;
            }
            if (fill.a > 0f) Add(vh, min, max, fill);
            if (innerLineInset > 0 && innerLineColor.a > 0f)
            {
                var a = min + Vector2.one * (innerLineInset * u);
                var b2 = max - Vector2.one * (innerLineInset * u);
                float t = Mathf.Max(1f, u * 0.5f);
                Add(vh, new Vector2(a.x, b2.y - t), b2, innerLineColor);
                Add(vh, a, new Vector2(b2.x, a.y + t), innerLineColor);
                Add(vh, new Vector2(a.x, a.y + t), new Vector2(a.x + t, b2.y - t), innerLineColor);
                Add(vh, new Vector2(b2.x - t, a.y + t), new Vector2(b2.x, b2.y - t), innerLineColor);
            }
            if (spark.a > 0f)
            {
                var p = new Vector2(min.x + u, max.y - u);
                Add(vh, new Vector2(p.x, p.y - u), new Vector2(p.x + u, p.y), spark);
            }
        }

        void Add(VertexHelper vh, Vector2 a, Vector2 b, Color c)
        {
            if (b.x <= a.x || b.y <= a.y) return;
            HudMesh.Quad(vh, a, b, c * color);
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
