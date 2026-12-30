using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Sounds of water pouring out of a pipe (a falling-stream particle system): when it comes on, the pipe spits out
    /// the first water; then the rush at the mouth and, where the stream lands (straight below, found once), water
    /// pounding the ground or plunging into a pool, starting when the first water gets there. Local and cosmetic, on
    /// every client; added at runtime by <see cref="TaskObjective"/> to its streams, so the scene needs no changes.
    /// </summary>
    public class PipeWaterSound : MonoBehaviour
    {
        [Tooltip("How far down to look for where the stream lands (metres).")]
        [SerializeField] float maxDrop = 60f;

        SoundLoop gush, fall;
        float fallDelay, onAt;

        void Awake()
        {
            gush = new SoundLoop(transform, ImpactSound.PipeGushLoop);

            // Where the water lands: the first solid surface or water straight below the mouth.
            Vector3 mouth = transform.position;
            float drop = maxDrop;
            bool intoWater = false;
            var hits = Physics.RaycastAll(mouth + Vector3.down * 0.3f, Vector3.down, maxDrop, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                var water = h.collider.isTrigger ? h.collider.GetComponent<WaterVolume>() : null;
                if (h.collider.isTrigger && water == null) continue;
                intoWater = water != null;
                drop = intoWater ? Mathf.Max(0f, mouth.y - water.SurfaceY) : h.distance + 0.3f;
                break;
            }
            var spot = new GameObject("Water Fall Sound").transform;
            spot.SetParent(transform, false);
            spot.position = mouth + Vector3.down * drop;
            fall = new SoundLoop(spot, intoWater ? ImpactSound.PipeFallPoolLoop : ImpactSound.PipeFallGroundLoop);

            // How long the first water takes to fall that far (the particles' start speed, pulled by gravity).
            float v0 = 0f, g = Physics.gravity.magnitude;
            var ps = GetComponent<ParticleSystem>();
            if (ps != null)
            {
                var main = ps.main;
                v0 = Mathf.Max(0f, main.startSpeed.constantMax * Vector3.Dot(transform.forward, Vector3.down));
                g *= main.gravityModifier.constantMax;
            }
            fallDelay = g > 0.01f ? (-v0 + Mathf.Sqrt(v0 * v0 + 2f * g * drop)) / g : (v0 > 0.01f ? drop / v0 : 0f);
        }

        void OnEnable()
        {
            onAt = Time.time;
            SoundManager.PlayImpact(ImpactSound.PipeWaterStart, transform.position);
        }

        void Update()
        {
            float on = Time.time - onAt;
            gush?.Set(on > 0.5f ? 1f : 0f, 0f, 0.8f);
            fall?.Set(on > fallDelay ? 1f : 0f, 0f, 1.5f);
        }

        void OnDisable()
        {
            gush?.Set(0f, 0f, 1000f);
            fall?.Set(0f, 0f, 1000f);
        }
    }
}
