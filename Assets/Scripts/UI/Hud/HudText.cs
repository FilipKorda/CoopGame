using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>Small helpers for the HUD's TextMeshPro labels.</summary>
    public static class HudText
    {
        /// <summary>Sets the text only when it changed (no mesh rebuild every frame). Returns whether it changed.</summary>
        public static bool Set(TMP_Text label, string text)
        {
            if (label == null || label.text == text) return false;
            label.text = text;
            return true;
        }
    }

    /// <summary>Quad helper for the HUD's procedural graphics (<see cref="PixelBox"/>, <see cref="PixelIcon"/>).</summary>
    public static class HudMesh
    {
        public static void Quad(VertexHelper vh, Vector2 min, Vector2 max, Color32 c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(min.x, min.y), c, Vector4.zero);
            vh.AddVert(new Vector3(min.x, max.y), c, Vector4.zero);
            vh.AddVert(new Vector3(max.x, max.y), c, Vector4.zero);
            vh.AddVert(new Vector3(max.x, min.y), c, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }

        /// <summary>Any four-corner shape (a, b, c, d in order around it) with a colour per corner.</summary>
        public static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, ca, Vector4.zero);
            vh.AddVert(b, cb, Vector4.zero);
            vh.AddVert(c, cc, Vector4.zero);
            vh.AddVert(d, cd, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }

        /// <summary>Axis-aligned quad with one colour at the top edge and another at the bottom edge.</summary>
        public static void Gradient(VertexHelper vh, Vector2 min, Vector2 max, Color32 top, Color32 bottom)
        {
            if (max.x <= min.x || max.y <= min.y) return;
            Quad(vh, min, new Vector2(min.x, max.y), max, new Vector2(max.x, min.y), bottom, top, top, bottom);
        }
    }
}
