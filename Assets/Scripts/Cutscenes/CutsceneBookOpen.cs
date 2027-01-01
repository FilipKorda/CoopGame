using UnityEngine;
using UnityEngine.Playables;

namespace CoopGame
{
    /// <summary>
    /// Opens a book in a cutscene: turns its front half (the hinge transform, about its own y axis) from closed to
    /// <see cref="angle"/> degrees open between <see cref="openStart"/> and <see cref="openEnd"/> on the director's
    /// Timeline, easing in and out, with a small settle; slams it shut between <see cref="shutStart"/> and
    /// <see cref="shutEnd"/> (when shutStart >= 0). From <see cref="dimAt"/> (when >= 0) its magic dies: the lights fade
    /// out over <see cref="dimTime"/> and the renderers show <see cref="deadMaterials"/> (matte, no glow). Everything
    /// follows the Timeline time, so scrubbing and skips show the right state. Prop_MysticBookOpenable: hinge
    /// "Visual/Front Hinge", 180 = flat.
    /// </summary>
    public class CutsceneBookOpen : MonoBehaviour
    {
        [SerializeField] PlayableDirector director;
        [SerializeField] Transform hinge;
        [SerializeField] float openStart = 47.6f;
        [SerializeField] float openEnd = 48.4f;
        [SerializeField] float angle = 168f;
        [SerializeField] float shutStart = -1f, shutEnd = -1f;
        [SerializeField] float dimAt = -1f, dimTime = 0.3f;
        [SerializeField] Renderer[] renderers;
        [SerializeField] Material[] deadMaterials;   // one per submesh slot, used on every renderer
        [SerializeField] Light[] lights;

        Material[][] live;
        float[] lightIntensity;
        bool dead;

        void LateUpdate()
        {
            if (director == null || hinge == null) return;
            float t = (float)director.time;
            float u = Mathf.Clamp01((t - openStart) / Mathf.Max(0.01f, openEnd - openStart));
            float open = u * u * (3f - 2f * u);
            // a little overshoot and settle as the cover lands
            float after = t - openEnd;
            float settle = after > 0f && after < 0.5f ? Mathf.Sin(after / 0.5f * Mathf.PI) * 4f * (1f - after / 0.5f) : 0f;
            float a = angle * open + settle;
            if (shutStart >= 0f && t > shutStart)
            {
                // slammed: fast at the end, a small bounce off the pages
                float s = Mathf.Clamp01((t - shutStart) / Mathf.Max(0.01f, shutEnd - shutStart));
                float bounce = t > shutEnd && t < shutEnd + 0.25f ? Mathf.Sin((t - shutEnd) / 0.25f * Mathf.PI) * 9f : 0f;
                a = Mathf.Lerp(a, 0f, s * s) + bounce;
            }
            hinge.localRotation = Quaternion.Euler(0f, -a, 0f);
            if (dimAt >= 0f) Dim(t);
        }

        void Dim(float t)
        {
            if (live == null)
            {
                live = new Material[renderers != null ? renderers.Length : 0][];
                for (int i = 0; i < live.Length; i++) live[i] = renderers[i] != null ? renderers[i].sharedMaterials : null;
                lightIntensity = new float[lights != null ? lights.Length : 0];
                for (int i = 0; i < lightIntensity.Length; i++) lightIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
            }
            float k = Mathf.Clamp01((t - dimAt) / Mathf.Max(0.01f, dimTime));
            for (int i = 0; i < lightIntensity.Length; i++)
                if (lights[i] != null) lights[i].intensity = lightIntensity[i] * (1f - k);
            bool wantDead = t >= dimAt;
            if (wantDead == dead || deadMaterials == null || deadMaterials.Length == 0) return;
            dead = wantDead;
            for (int i = 0; i < live.Length; i++)
            {
                if (renderers[i] == null || live[i] == null) continue;
                if (!dead) { renderers[i].sharedMaterials = live[i]; continue; }
                var m = new Material[live[i].Length];
                for (int j = 0; j < m.Length; j++) m[j] = deadMaterials[Mathf.Min(j, deadMaterials.Length - 1)];
                renderers[i].sharedMaterials = m;
            }
        }

        void OnDisable()
        {
            // back to the prefab look (edit mode scrubbing, the end of the cutscene)
            if (dead && live != null)
                for (int i = 0; i < live.Length; i++) if (renderers[i] != null && live[i] != null) renderers[i].sharedMaterials = live[i];
            if (lightIntensity != null)
                for (int i = 0; i < lightIntensity.Length; i++) if (lights[i] != null) lights[i].intensity = lightIntensity[i];
            dead = false;
        }

        /// <summary>Editor setup.</summary>
        public void Setup(PlayableDirector director, Transform hinge, float openStart, float openEnd, float angle)
        {
            this.director = director; this.hinge = hinge; this.openStart = openStart; this.openEnd = openEnd; this.angle = angle;
        }

        /// <summary>Editor setup: the slam and the dying glow.</summary>
        public void SetupEnd(float shutStart, float shutEnd, float dimAt, float dimTime, Renderer[] renderers, Material[] deadMaterials, Light[] lights)
        {
            this.shutStart = shutStart; this.shutEnd = shutEnd; this.dimAt = dimAt; this.dimTime = dimTime;
            this.renderers = renderers; this.deadMaterials = deadMaterials; this.lights = lights;
        }
    }
}
