using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// 2D icon that looks like a little block model: every pixel of a <see cref="HudIcons"/> pattern is a cube face,
    /// the whole shape is extruded up-right (lit top faces, shaded side faces), with rounded-looking front edges, a dark
    /// outline and a drop shadow. A one-letter pattern ("w") gives a single cube that takes the graphic colour.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class VoxelIcon : MaskableGraphic
    {
        [TextArea(4, 14)] [SerializeField] string pattern = "";
        [Tooltip("Extrusion depth in icon pixels (drawn up and to the right).")]
        [SerializeField] float depth = 0.6f;
        [Tooltip("Width of the lit / shaded front edges in icon pixels.")]
        [SerializeField] float edge = 0.2f;
        [Tooltip("Dark outline around the whole block shape, in icon pixels (0 = none).")]
        [SerializeField] float outline = 0.22f;
        [SerializeField] Color outlineColor = new Color(0.05f, 0.035f, 0.03f, 1f);
        [Tooltip("Drop shadow offset in icon pixels.")]
        [SerializeField] Vector2 shadowOffset = new Vector2(0.45f, -0.55f);
        [SerializeField] Color shadowColor = new Color(0f, 0f, 0f, 0.45f);

        char[,] grid;
        int cols, rows;

        public string Pattern
        {
            get => pattern;
            set
            {
                if (pattern == value) return;
                pattern = value;
                grid = null;
                SetVerticesDirty();
            }
        }

        void Parse()
        {
            var lines = (pattern ?? "").Replace("\r", "").Replace("\n", "/").Split('/');
            rows = lines.Length;
            cols = 0;
            foreach (var l in lines) cols = Mathf.Max(cols, l.Length);
            grid = new char[cols, rows];
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                    grid[x, y] = x < lines[y].Length ? lines[y][x] : '.';
        }

        bool Filled(int x, int y) => x >= 0 && y >= 0 && x < cols && y < rows && grid[x, y] != '.' && grid[x, y] != ' ';

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (string.IsNullOrEmpty(pattern)) return;
            if (grid == null) Parse();
            if (cols == 0) return;

            var r = GetPixelAdjustedRect();
            float o = outline;
            float totalW = cols + depth + 2f * o, totalH = rows + depth + 2f * o;
            float u = Mathf.Min(r.width / totalW, r.height / totalH);
            float left = r.center.x - totalW * u * 0.5f + o * u;
            float top = r.center.y + totalH * u * 0.5f - (depth + o) * u;
            float d = depth * u, e = edge * u, ou = o * u;

            Vector2 Min(int x, int y) => new(left + x * u, top - (y + 1) * u);

            // Drop shadow of the front silhouette.
            if (shadowColor.a > 0f)
            {
                var off = shadowOffset * u;
                for (int y = 0; y < rows; y++)
                    for (int x = 0; x < cols; x++)
                        if (Filled(x, y)) HudMesh.Quad(vh, Min(x, y) + off, Min(x, y) + off + new Vector2(u, u), shadowColor * color);
            }

            // Outline: each pixel's prism hull (front square + back square), grown by the outline width.
            if (ou > 0f)
            {
                Color32 oc = outlineColor * color;
                for (int y = 0; y < rows; y++)
                    for (int x = 0; x < cols; x++)
                    {
                        if (!Filled(x, y)) continue;
                        var a = Min(x, y) - new Vector2(ou, ou);
                        var b = Min(x, y) + new Vector2(u + ou, u + ou);
                        HudMesh.Quad(vh, a, new Vector2(a.x, b.y), new Vector2(a.x + d, b.y + d), new Vector2(b.x + d, b.y + d), oc, oc, oc, oc);
                        HudMesh.Quad(vh, new Vector2(b.x + d, b.y + d), new Vector2(b.x + d, a.y + d), new Vector2(b.x, a.y), a, oc, oc, oc, oc);
                    }
            }

            // Extruded side faces, back rows first.
            for (int y = 0; y < rows; y++)
                for (int x = cols - 1; x >= 0; x--)
                {
                    if (!Filled(x, y)) continue;
                    var c = Base(x, y);
                    var p = Min(x, y);
                    var q = p + new Vector2(u, u);
                    if (!Filled(x, y - 1))
                    {
                        Color32 front = Color.Lerp(c, Color.white, 0.38f), back = Color.Lerp(c, Color.white, 0.18f);
                        HudMesh.Quad(vh, new Vector2(p.x, q.y), new Vector2(p.x + d, q.y + d), new Vector2(q.x + d, q.y + d), new Vector2(q.x, q.y),
                            front, back, back, front);
                    }
                    if (!Filled(x + 1, y))
                    {
                        Color32 front = Scale(c, 0.58f), back = Scale(c, 0.42f);
                        HudMesh.Quad(vh, new Vector2(q.x, p.y), new Vector2(q.x, q.y), new Vector2(q.x + d, q.y + d), new Vector2(q.x + d, p.y + d),
                            front, front, back, back);
                    }
                }

            // Front faces with one soft light-to-shade gradient over the whole icon.
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    if (!Filled(x, y)) continue;
                    var c = Base(x, y);
                    var p = Min(x, y);
                    var q = p + new Vector2(u, u);
                    HudMesh.Gradient(vh, p, q, Scale(c, Shade(y)), Scale(c, Shade(y + 1)));
                }

            // Front edges: lit where the shape ends above / left, shaded below / right.
            if (e > 0f)
                for (int y = 0; y < rows; y++)
                    for (int x = 0; x < cols; x++)
                    {
                        if (!Filled(x, y)) continue;
                        var c = Base(x, y);
                        var p = Min(x, y);
                        var q = p + new Vector2(u, u);
                        if (!Filled(x, y - 1)) HudMesh.Quad(vh, new Vector2(p.x, q.y - e), q, Color.Lerp(c, Color.white, 0.5f));
                        if (!Filled(x - 1, y)) HudMesh.Quad(vh, p, new Vector2(p.x + e, q.y), Color.Lerp(c, Color.white, 0.28f));
                        if (!Filled(x, y + 1)) HudMesh.Quad(vh, p, new Vector2(q.x, p.y + e), Scale(c, 0.68f));
                        if (!Filled(x + 1, y)) HudMesh.Quad(vh, new Vector2(q.x - e, p.y), q, Scale(c, 0.76f));
                    }
        }

        Color Base(int x, int y) => HudIcons.PaletteColor(grid[x, y]) * color;

        float Shade(float y) => Mathf.Lerp(1.08f, 0.86f, rows > 0 ? y / rows : 0f);

        static Color Scale(Color c, float k) => new(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            grid = null;
            SetVerticesDirty();
        }
#endif
    }
}
