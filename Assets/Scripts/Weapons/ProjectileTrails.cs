using System.Collections.Generic;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Flies and draws every trail puff of every projectile (<see cref="ProjectileLook"/>) without a GameObject per
    /// puff: one hidden runner, drawn instanced per layer (Graphics.RenderMeshInstanced; the builder turns instancing
    /// on in the trail materials, one draw per puff otherwise). A puff pops up, grows or shrinks to its layer's end
    /// size and then shrinks away, the low-poly way, no alpha fade. Puffs outlive their projectile, so a trail hangs in
    /// the air after the hit. Local and cosmetic.
    /// </summary>
    public class ProjectileTrails : MonoBehaviour
    {
        const int MaxPuffs = 3000;
        const int BatchSize = 1023;

        struct Puff
        {
            public TrailLayer layer;
            public Vector3 position, velocity, axis;
            public Quaternion rotation;
            public float size, age, life, spin;
        }

        class Batch
        {
            public readonly Matrix4x4[] matrices = new Matrix4x4[BatchSize];
            public int count;
        }

        static ProjectileTrails s_Runner;

        readonly List<Puff> puffs = new(512);
        readonly Dictionary<TrailLayer, Batch> batches = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Runner = null;

        static ProjectileTrails Runner
        {
            get
            {
                if (s_Runner == null)
                {
                    var go = new GameObject("ProjectileTrails") { hideFlags = HideFlags.HideAndDontSave };
                    DontDestroyOnLoad(go);
                    s_Runner = go.AddComponent<ProjectileTrails>();
                }
                return s_Runner;
            }
        }

        /// <summary>Drops one puff of <paramref name="layer"/> at <paramref name="at"/> behind a projectile flying at <paramref name="velocity"/>.</summary>
        public static void Emit(TrailLayer layer, Vector3 at, Vector3 velocity, Vector3 direction)
        {
            if (!Application.isPlaying) return;
            var runner = Runner;
            if (runner.puffs.Count >= MaxPuffs) return;
            runner.puffs.Add(new Puff
            {
                layer = layer,
                position = at + (layer.scatter > 0f ? Random.insideUnitSphere * layer.scatter : Vector3.zero),
                velocity = velocity * layer.inherit + Random.insideUnitSphere * layer.jitter,
                axis = Random.onUnitSphere,
                rotation = layer.alignToFlight ? Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > 0.98f ? Vector3.forward : Vector3.up) : Random.rotation,
                size = Random.Range(layer.size.x, layer.size.y),
                life = Mathf.Max(0.02f, Random.Range(layer.life.x, layer.life.y)),
                spin = layer.alignToFlight ? 0f : layer.spin * Random.Range(0.6f, 1.2f),
            });
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            foreach (var batch in batches.Values) batch.count = 0;

            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.age += dt;
                float k = p.age / p.life;
                if (k >= 1f)
                {
                    int last = puffs.Count - 1;
                    puffs[i] = puffs[last];
                    puffs.RemoveAt(last);
                    continue;
                }
                var layer = p.layer;
                p.velocity += layer.accel * dt;
                p.velocity *= Mathf.Exp(-layer.drag * dt);
                p.position += p.velocity * dt;
                if (p.spin != 0f) p.rotation = Quaternion.AngleAxis(p.spin * dt, p.axis) * p.rotation;
                puffs[i] = p;

                if (layer.mesh == null || layer.material == null) continue;
                // pops up in the first tenth of its life, eases to its end size, then shrinks away from shrinkFrom on
                float grow = Mathf.Min(1f, k * 10f);
                float eased = 1f - (1f - k) * (1f - k);
                float from = Mathf.Min(layer.shrinkFrom, 0.999f);
                float away = k <= from ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (k - from) / (1f - from));
                float scale = p.size * grow * Mathf.Lerp(1f, layer.endSize, eased) * away;
                if (scale <= 0.0005f) continue;

                var matrix = Matrix4x4.TRS(p.position, p.rotation, layer.stretch * scale);
                if (!layer.material.enableInstancing)
                {
                    Graphics.DrawMesh(layer.mesh, matrix, layer.material, 0, null, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                    continue;
                }
                if (!batches.TryGetValue(layer, out var b)) batches[layer] = b = new Batch();
                b.matrices[b.count++] = matrix;
                if (b.count == BatchSize) Flush(layer, b);
            }

            foreach (var pair in batches)
                if (pair.Value.count > 0) Flush(pair.Key, pair.Value);
            // forget layers of looks that are gone (a scene change), so their arrays don't pile up
            if (puffs.Count == 0 && batches.Count > 32) batches.Clear();
        }

        static void Flush(TrailLayer layer, Batch batch)
        {
            var rp = new RenderParams(layer.material)
            {
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f),
            };
            Graphics.RenderMeshInstanced(rp, layer.mesh, 0, batch.matrices, batch.count);
            batch.count = 0;
        }
    }
}
