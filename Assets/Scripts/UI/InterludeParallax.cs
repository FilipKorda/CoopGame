using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// 2D parallax of the interlude theater's stage. Each layer (a RectTransform under the Stage, drawn back to front in
    /// sibling order) shifts by the view offset times its depth: the frame (depth 0) stays put, the back wall (depth 1)
    /// moves the most. The view drifts slowly by itself (<see cref="sway"/>); scripts can add their own camera move
    /// through <see cref="view"/>. Offsets are in stage pixels (the stage is 1920x1080). Things that ride the rails
    /// go under their layer (e.g. Rails 1) so they move and are hidden with it.
    /// </summary>
    public class InterludeParallax : MonoBehaviour
    {
        [System.Serializable]
        public class Layer
        {
            public RectTransform layer;
            [Tooltip("0 = moves with the frame (front), 1 = moves the full view offset (back wall).")]
            [Range(0f, 1f)] public float depth;
        }

        [Tooltip("Front to back.")]
        public Layer[] layers = new Layer[0];
        [Tooltip("Extra view offset set by scripts (stage px at depth 1).")]
        public Vector2 view;
        [Tooltip("Slow idle drift of the view (stage px at depth 1). The layers are filled about 85 px behind each other, keep it well under that.")]
        public Vector2 sway = new(18f, 4f);
        [Tooltip("Seconds for one drift back and forth.")]
        [Min(1f)] public float swayPeriod = 14f;

        void OnEnable() => Apply();

        void LateUpdate() => Apply();

        void Apply()
        {
            float phase = Time.unscaledTime * 2f * Mathf.PI / swayPeriod;
            var offset = view + new Vector2(sway.x * Mathf.Sin(phase), sway.y * Mathf.Sin(phase * 0.71f + 1.3f));
            foreach (var l in layers)
                if (l != null && l.layer != null) l.layer.anchoredPosition = offset * l.depth;
        }
    }
}
