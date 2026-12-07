using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// Ring sector (or a full disc) for the weapon wheel, centred on the rect's centre: a frame, a radial gradient
    /// fill, an optional thin ring line and an optional band along the outer edge. Sectors keep a constant-width gap
    /// between neighbours. Angles in degrees, 0 = right, counter-clockwise. The graphic colour tints everything.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class WheelSector : MaskableGraphic
    {
        [SerializeField] float innerRadius = 120f;
        [SerializeField] float outerRadius = 280f;
        [SerializeField] float centerAngle = 90f;
        [Tooltip("360 = full ring / disc.")]
        [SerializeField] float sweep = 45f;
        [Tooltip("Width of the gap to the neighbouring sectors, in canvas units.")]
        [SerializeField] float gap = 8f;
        [SerializeField] float borderWidth = 2f;
        [SerializeField] Color borderColor = new Color(0.36f, 0.29f, 0.15f, 1f);
        [SerializeField] Color innerFill = new Color(0.1f, 0.09f, 0.08f, 0.95f);
        [SerializeField] Color outerFill = new Color(0.17f, 0.15f, 0.13f, 0.95f);
        [Tooltip("Thin ring line at this radius (0 = none).")]
        [SerializeField] float ringRadius;
        [SerializeField] Color ringColor = new Color(0.25f, 0.21f, 0.15f, 1f);
        [Tooltip("Band along the outer edge, inside the frame (0 = none).")]
        [SerializeField] float bandWidth;
        [SerializeField] Color bandColor = new Color(0.83f, 0.64f, 0.2f, 1f);
        [SerializeField] int segmentsPer45 = 10;

        public float OuterRadius { get => outerRadius; set { outerRadius = value; SetVerticesDirty(); } }
        public float InnerRadius { get => innerRadius; set { innerRadius = value; SetVerticesDirty(); } }
        public float CenterAngle { get => centerAngle; set { centerAngle = value; SetVerticesDirty(); } }
        public float Sweep { get => sweep; set { sweep = value; SetVerticesDirty(); } }

        /// <summary>Sets the look at once (one rebuild).</summary>
        public void SetStyle(Color border, float borderWidth, Color inner, Color outer, float band, Color bandColor, float outerRadius)
        {
            if (borderColor == border && Mathf.Approximately(this.borderWidth, borderWidth) && innerFill == inner && outerFill == outer
                && Mathf.Approximately(bandWidth, band) && this.bandColor == bandColor && Mathf.Approximately(this.outerRadius, outerRadius)) return;
            borderColor = border;
            this.borderWidth = borderWidth;
            innerFill = inner;
            outerFill = outer;
            bandWidth = band;
            this.bandColor = bandColor;
            this.outerRadius = outerRadius;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var c = GetPixelAdjustedRect().center;
            bool full = sweep >= 359.9f;
            float g = full ? 0f : gap * 0.5f;
            float a0 = (centerAngle - sweep * 0.5f) * Mathf.Deg2Rad;
            float a1 = (centerAngle + sweep * 0.5f) * Mathf.Deg2Rad;
            int n = Mathf.Max(2, Mathf.CeilToInt(sweep / 45f * segmentsPer45));

            float bw = borderWidth;
            if (bw > 0f) Ring(vh, c, innerRadius, outerRadius, a0, a1, g, n, borderColor, borderColor);
            float ri = innerRadius > 0f ? innerRadius + bw : 0f;
            float ro = outerRadius - bw;
            float gi = full ? 0f : g + bw;
            if (bandWidth > 0f)
            {
                Ring(vh, c, ro - bandWidth, ro, a0, a1, gi, n, bandColor, bandColor);
                ro -= bandWidth;
            }
            Ring(vh, c, ri, ro, a0, a1, gi, n, innerFill, outerFill);
            if (ringRadius > 0f && ringRadius > ri && ringRadius < ro)
                Ring(vh, c, ringRadius - 1f, ringRadius + 1f, a0, a1, gi, n, ringColor, ringColor);
        }

        void Ring(VertexHelper vh, Vector2 c, float ri, float ro, float a0, float a1, float halfGap, int n, Color inner, Color outer)
        {
            if (ro <= ri) return;
            Color32 ci = inner * color, co = outer * color;
            int start = vh.currentVertCount;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float ai = ri > 0f ? Mathf.Lerp(a0 + halfGap / ri, a1 - halfGap / ri, t) : Mathf.Lerp(a0, a1, t);
                float ao = Mathf.Lerp(a0 + halfGap / ro, a1 - halfGap / ro, t);
                vh.AddVert(c + new Vector2(Mathf.Cos(ai), Mathf.Sin(ai)) * ri, ci, Vector4.zero);
                vh.AddVert(c + new Vector2(Mathf.Cos(ao), Mathf.Sin(ao)) * ro, co, Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int k = start + i * 2;
                vh.AddTriangle(k, k + 1, k + 3);
                vh.AddTriangle(k + 3, k + 2, k);
            }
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
