using System.Collections.Generic;
using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// One layer of a projectile's trail: low-poly puffs, sparks or flakes dropped along its path (every
    /// <see cref="spacing"/> metres it moves) and then flown, faded and shrunk by <see cref="ProjectileTrails"/>.
    /// </summary>
    [System.Serializable]
    public class TrailLayer
    {
        public string name;
        public Mesh mesh;
        public Material material;
        [Tooltip("Where the puffs leave, in the look's own space (e.g. the rocket's bell, the grenade's fuse).")]
        public Vector3 offset;
        [Tooltip("Metres of flight between two puffs.")]
        public float spacing = 0.1f;
        [Range(0f, 1f)] public float chance = 1f;
        [Tooltip("Start size, random between x and y (metres).")]
        public Vector2 size = new Vector2(0.08f, 0.12f);
        [Tooltip("Size at the end of its life, times the start size (0 = shrinks away, 3 = swells).")]
        public float endSize;
        [Tooltip("Seconds it lives, random between x and y.")]
        public Vector2 life = new Vector2(0.3f, 0.5f);
        [Tooltip("Random start spot round the emit point (radius).")]
        public float scatter;
        [Tooltip("Random start speed (any direction).")]
        public float jitter = 0.3f;
        [Tooltip("Share of the projectile's speed it starts with (negative = blown back behind it).")]
        public float inherit;
        [Tooltip("World acceleration: up = rises like smoke, down = falls like sparks or snow.")]
        public Vector3 accel;
        [Tooltip("How fast it loses its speed.")]
        public float drag = 3f;
        [Tooltip("Spin, degrees per second (random axis).")]
        public float spin = 90f;
        [Tooltip("Shape: scale along x, y, z (z along the flight when aligned).")]
        public Vector3 stretch = Vector3.one;
        [Tooltip("Turned along the flight (streaks) instead of a random tumble.")]
        public bool alignToFlight;
        [Tooltip("From this share of its life on it shrinks away to nothing (after growing or shrinking to its end size).")]
        [Range(0f, 1f)] public float shrinkFrom = 0.6f;
        [Tooltip("Blinks on and off this many times a second (0 = steady), e.g. a police siren.")]
        public float blink;
        [Range(0f, 1f)] public float blinkPhase;
    }

    /// <summary>
    /// The look of a projectile: a cube model (children, built by ProjectileModelsBuilder) and its trail layers.
    /// Prefabs live in Resources/Projectiles/Proj_&lt;name&gt;; a projectile asks for one with <see cref="Attach"/> and
    /// keeps its old primitive look if there is none. Everything here is local and cosmetic: the look reads how
    /// its projectile moves and drops the trail itself, so the projectiles' flight code stays as it was.
    /// </summary>
    public class ProjectileLook : MonoBehaviour
    {
        [Tooltip("Flickers in length (a rocket's flame).")]
        public Transform flicker;
        public Vector2 flickerScale = new Vector2(0.7f, 1.4f);
        [Tooltip("Turns all the time (degrees per second, local axes), e.g. a slug rolling round its axis.")]
        public Transform spinPart;
        public Vector3 spin;
        public TrailLayer[] trail = new TrailLayer[0];

        static readonly Dictionary<string, ProjectileLook> s_Prefabs = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Prefabs.Clear();

        float[] distanceLeft;
        Vector3 lastPosition;
        bool started;
        Vector3 flicker0;

        // visual-only flight (Fly)
        bool flying;
        Vector3 flyTo;
        float flySpeed;

        static ProjectileLook Prefab(string look)
        {
            if (string.IsNullOrEmpty(look)) return null;
            if (!s_Prefabs.TryGetValue(look, out var prefab))
            {
                prefab = Resources.Load<ProjectileLook>("Projectiles/Proj_" + look);
                s_Prefabs[look] = prefab;
            }
            return prefab;
        }

        /// <summary>Puts the look <paramref name="look"/> on a projectile (its forward = the flight). Null if there is no such look.</summary>
        public static ProjectileLook Attach(string look, Transform projectile, float scale = 1f)
        {
            var prefab = Prefab(look);
            if (prefab == null || projectile == null) return null;
            var made = Instantiate(prefab, projectile, false);
            made.transform.localPosition = Vector3.zero;
            made.transform.localRotation = Quaternion.identity;
            made.transform.localScale = Vector3.one * scale;
            return made;
        }

        /// <summary>
        /// A look that only flies from → to at <paramref name="speed"/> and goes (shotgun pellets: the hit is already
        /// decided, this is the tracer). False if there is no such look.
        /// </summary>
        public static bool Fly(string look, Vector3 from, Vector3 to, float speed, float scale = 1f)
        {
            var prefab = Prefab(look);
            if (prefab == null) return false;
            Vector3 delta = to - from;
            var made = Instantiate(prefab, from, Quaternion.LookRotation(delta.sqrMagnitude > 0.0001f ? delta : Vector3.forward));
            made.transform.localScale = Vector3.one * scale;
            made.flying = true;
            made.flyTo = to;
            made.flySpeed = speed;
            return true;
        }

        void Awake()
        {
            distanceLeft = new float[trail.Length];
            if (flicker != null) flicker0 = flicker.localScale;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // Hidden and shown again (a disc waiting for the server): start the trail afresh, no line across the gap.
        void OnEnable() => started = false;

        void Update()
        {
            if (!flying) return;
            Vector3 position = Vector3.MoveTowards(transform.position, flyTo, flySpeed * Time.deltaTime);
            transform.position = position;
            if ((position - flyTo).sqrMagnitude < 0.0001f) Destroy(gameObject, 0f);
        }

        // After the projectile moved in its own Update.
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (spinPart != null && spin != Vector3.zero) spinPart.Rotate(spin * dt, Space.Self);
            if (flicker != null)
                flicker.localScale = new Vector3(flicker0.x, flicker0.y, flicker0.z * Random.Range(flickerScale.x, flickerScale.y));

            Vector3 position = transform.position;
            if (!started)
            {
                started = true;
                lastPosition = position;
                return;
            }
            Vector3 moved = position - lastPosition;
            float distance = moved.magnitude;
            if (distance < 0.0001f || dt <= 0f) return;
            Vector3 velocity = moved / dt;
            Vector3 direction = moved / distance;

            for (int i = 0; i < trail.Length; i++)
            {
                var layer = trail[i];
                if (layer == null || layer.mesh == null || layer.material == null || layer.spacing <= 0f) continue;
                distanceLeft[i] += distance;
                bool on = layer.blink <= 0f || Mathf.Repeat(Time.time * layer.blink + layer.blinkPhase, 1f) < 0.5f;
                int guard = 0;
                while (distanceLeft[i] >= layer.spacing && guard++ < 24)
                {
                    distanceLeft[i] -= layer.spacing;
                    if (!on || (layer.chance < 1f && Random.value > layer.chance)) continue;
                    // where along this frame's move that puff belongs (a fast bullet drops an even line, not clumps)
                    float back = distanceLeft[i] / distance;
                    Vector3 at = transform.TransformPoint(layer.offset) - moved * Mathf.Clamp01(back);
                    ProjectileTrails.Emit(layer, at, velocity, direction);
                }
                if (guard >= 24) distanceLeft[i] = 0f;
            }
            lastPosition = position;
        }
    }
}
