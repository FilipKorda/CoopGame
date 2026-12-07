using System.Collections.Generic;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// The storm bellows' blast (<see cref="ShotgunWeapon"/>), seen by everyone: square frames of glowing cubes rush out
    /// of the horn one after another, each growing with the cone and turning a little, a spray of lime splinters
    /// ahead of them and a puff of grey-green dust at the horn. No GameObject per cube: drawn instanced every frame.
    /// Prefab Resources/Projectiles/Fx_ShotgunBlast (ProjectileModelsBuilder); local and cosmetic.
    /// </summary>
    public class ShotgunBlastEffect : MonoBehaviour
    {
        public Mesh cubeMesh;
        public Mesh puffMesh;
        [Tooltip("Frames 1, 3, ...")] public Material frameMaterial;
        [Tooltip("Frames 2, 4, ...")] public Material frameCoreMaterial;
        public Material shardMaterial;
        public Material dustMaterial;

        [Header("Frames")]
        public int frames = 4;
        public float frameDelay = 0.035f;
        [Tooltip("Seconds a frame takes to reach the end of the cone.")]
        public float frameTravel = 0.3f;
        public float frameCube = 0.11f;
        public float frameStartHalf = 0.15f;
        [Tooltip("Share of the cone's width the frames fill.")]
        public float frameWidth = 0.6f;

        [Header("Splinters and dust")]
        public int shards = 24;
        public Vector2 shardSpeed = new Vector2(12f, 22f);
        public float shardLife = 0.35f;
        public float shardSize = 0.08f;
        public int dust = 7;
        public float dustSize = 0.38f;
        public float dustLife = 0.55f;

        static ShotgunBlastEffect s_Prefab;
        static bool s_Loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_Prefab = null; s_Loaded = false; }

        float range, coneTan, age, end;
        Vector3[] shardDir; float[] shardV; Quaternion[] shardRot;
        Vector3[] dustPos; Vector3[] dustVel; Quaternion[] dustRot; float[] dustScale;

        class Batch { public readonly Matrix4x4[] m = new Matrix4x4[1023]; public int n; }
        readonly Dictionary<Material, Batch> batches = new();

        /// <summary>A blast from <paramref name="from"/> along <paramref name="aim"/>. False if the effect isn't built.</summary>
        public static bool Play(Vector3 from, Vector3 aim, float range, float coneAngle)
        {
            if (!s_Loaded)
            {
                s_Prefab = Resources.Load<ShotgunBlastEffect>("Projectiles/Fx_ShotgunBlast");
                s_Loaded = true;
            }
            if (s_Prefab == null) return false;
            var fx = Instantiate(s_Prefab, from, Quaternion.LookRotation(aim.sqrMagnitude > 0.0001f ? aim : Vector3.forward));
            fx.range = range;
            fx.coneTan = Mathf.Tan(Mathf.Clamp(coneAngle, 1f, 80f) * Mathf.Deg2Rad);
            fx.Begin();
            return true;
        }

        void Begin()
        {
            shardDir = new Vector3[shards]; shardV = new float[shards]; shardRot = new Quaternion[shards];
            for (int i = 0; i < shards; i++)
            {
                Vector2 d = Random.insideUnitCircle * coneTan * 0.95f;
                shardDir[i] = transform.rotation * new Vector3(d.x, d.y, 1f).normalized;
                shardV[i] = Random.Range(shardSpeed.x, shardSpeed.y);
                shardRot[i] = Quaternion.LookRotation(shardDir[i]) * Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
            }
            dustPos = new Vector3[dust]; dustVel = new Vector3[dust]; dustRot = new Quaternion[dust]; dustScale = new float[dust];
            for (int i = 0; i < dust; i++)
            {
                dustPos[i] = transform.position + Random.insideUnitSphere * 0.15f;
                dustVel[i] = transform.rotation * (new Vector3(Random.Range(-1f, 1f), Random.Range(-0.6f, 1f), Random.Range(1.5f, 4f)));
                dustRot[i] = Random.rotation;
                dustScale[i] = dustSize * Random.Range(0.6f, 1.1f);
            }
            end = Mathf.Max((frames - 1) * frameDelay + frameTravel, Mathf.Max(shardLife, dustLife));
        }

        void LateUpdate()
        {
            age += Time.deltaTime;
            if (age >= end)
            {
                Destroy(gameObject);
                return;
            }
            foreach (var b in batches.Values) b.n = 0;
            Vector3 origin = transform.position;
            Quaternion rot = transform.rotation;

            // ---- frames: square rings of cubes riding out along the cone
            for (int i = 0; i < frames; i++)
            {
                float t = age - i * frameDelay;
                if (t < 0f) continue;
                float k = t / frameTravel;
                if (k >= 1f) continue;
                float ease = 1f - (1f - k) * (1f - k) * (1f - k);
                float dist = Mathf.Lerp(0.1f, range * 0.92f, ease);
                float half = frameStartHalf + coneTan * dist * frameWidth;
                float size = frameCube * (1f + dist * 0.18f) * (k < 0.65f ? 1f : 1f - (k - 0.65f) / 0.35f);
                if (size <= 0.002f) continue;
                Quaternion roll = rot * Quaternion.Euler(0f, 0f, i * 22.5f + (Even(i) ? 40f : -40f) * k);
                Vector3 centre = origin + rot * new Vector3(0f, 0f, dist);
                int n = Mathf.Clamp(Mathf.RoundToInt(2f * half / (size * 1.2f)), 2, 18);
                var material = Even(i) ? frameMaterial : frameCoreMaterial;
                var scale = Vector3.one * size;
                for (int e = 0; e < 4; e++)
                    for (int j = 0; j < n; j++)
                    {
                        float u = -half + 2f * half * j / n;   // corner j = 0 belongs to this edge, the far one to the next
                        Vector2 p = e == 0 ? new Vector2(u, half) : e == 1 ? new Vector2(half, -u) : e == 2 ? new Vector2(-u, -half) : new Vector2(-half, u);
                        Add(material, Matrix4x4.TRS(centre + roll * new Vector3(p.x, p.y, 0f), roll, scale));
                    }
            }

            // ---- splinters: fast, slowing down, shrinking away
            if (age < shardLife)
            {
                float k = age / shardLife;
                float travelled = (1f - Mathf.Exp(-5f * age)) / 5f;
                var scale = new Vector3(1f, 1f, 2.5f) * (shardSize * (1f - k));
                for (int i = 0; i < shards; i++)
                    Add(shardMaterial, Matrix4x4.TRS(origin + shardDir[i] * (shardV[i] * travelled), shardRot[i], scale));
            }

            // ---- dust at the horn: swells, drifts, shrinks away
            if (age < dustLife)
            {
                float k = age / dustLife;
                float dt = Time.deltaTime;
                for (int i = 0; i < dust; i++)
                {
                    dustVel[i] *= Mathf.Exp(-3f * dt);
                    dustPos[i] += dustVel[i] * dt;
                    float s = dustScale[i] * Mathf.Min(1f, k * 8f) * (k < 0.5f ? 1f : 1f - (k - 0.5f) / 0.5f) * (0.6f + 0.6f * k);
                    if (s > 0.002f) Add(dustMaterial, Matrix4x4.TRS(dustPos[i], dustRot[i], Vector3.one * s), puffMesh);
                }
            }

            foreach (var pair in batches) Flush(pair.Key, pair.Value);
        }

        static bool Even(int i) => (i & 1) == 0;

        readonly Dictionary<Material, Mesh> meshOf = new();

        void Add(Material material, Matrix4x4 matrix, Mesh mesh = null)
        {
            if (material == null) return;
            mesh ??= cubeMesh;
            if (mesh == null) return;
            meshOf[material] = mesh;
            if (!material.enableInstancing)
            {
                Graphics.DrawMesh(mesh, matrix, material, 0, null, 0, null, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                return;
            }
            if (!batches.TryGetValue(material, out var b)) batches[material] = b = new Batch();
            b.m[b.n++] = matrix;
            if (b.n == b.m.Length) Flush(material, b);
        }

        void Flush(Material material, Batch b)
        {
            if (b.n == 0) return;
            var rp = new RenderParams(material)
            {
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(transform.position, Vector3.one * (range * 2f + 10f)),
            };
            Graphics.RenderMeshInstanced(rp, meshOf[material], 0, b.m, b.n);
            b.n = 0;
        }
    }
}
