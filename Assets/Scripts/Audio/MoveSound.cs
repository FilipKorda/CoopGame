using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Mechanical sound of a moving thing (beam blocks, bridges, drawbridges, heavy blocks): a loop that gets louder
    /// the faster this transform moves or turns, and a knock when it comes to a stop. Measures the movement it sees,
    /// so it works the same on every client (whatever moves it: the server, a NetworkTransform, an animation).
    /// </summary>
    public class MoveSound : MonoBehaviour
    {
        [SerializeField] ImpactSound loopSound = ImpactSound.MoveGearLoop;
        [Tooltip("Speed (m/s, turning counts at the edge of the object) at which the loop is at full volume.")]
        [SerializeField] float fullSpeed = 2.5f;
        [Tooltip("Slower than this counts as standing still.")]
        [SerializeField] float minSpeed = 0.12f;
        [SerializeField] bool playStop = true;
        [SerializeField] ImpactSound stopSound = ImpactSound.MoveStopMetal;
        [Tooltip("It has to move at least this long before stopping knocks.")]
        [SerializeField] float minMoveTime = 0.2f;
        [Tooltip("A sound as it sets off from standing still (a gate's latch letting go).")]
        [SerializeField] bool playStart;
        [SerializeField] ImpactSound startSound = ImpactSound.GateUnlatch;

        /// <summary>Set up when added from code (before its Start).</summary>
        public void Configure(ImpactSound loop, float fullSpeed, float minSpeed, bool playStop, ImpactSound stop, bool playStart, ImpactSound start)
        {
            loopSound = loop;
            this.fullSpeed = fullSpeed;
            this.minSpeed = minSpeed;
            this.playStop = playStop;
            stopSound = stop;
            this.playStart = playStart;
            startSound = start;
        }

        SoundLoop loop;
        Vector3 lastPosition;
        Quaternion lastRotation;
        float radius = 1f, smoothed, movingFor, peak;
        bool started;

        void Start()
        {
            loop = new SoundLoop(transform, loopSound);
            // How far the edge is from the pivot: turning by an angle moves it that far times this.
            var bounds = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (any)
            {
                Vector3 far = bounds.extents + new Vector3(Mathf.Abs(bounds.center.x - transform.position.x), Mathf.Abs(bounds.center.y - transform.position.y), Mathf.Abs(bounds.center.z - transform.position.z));
                radius = Mathf.Clamp(far.magnitude, 0.3f, 8f);
            }
            lastPosition = transform.position;
            lastRotation = transform.rotation;
            started = true;
        }

        void OnDisable()
        {
            loop?.Set(0f, 0.3f, 1000f);
            smoothed = 0f;
            movingFor = 0f;
        }

        void Update()
        {
            if (!started) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float linear = (transform.position - lastPosition).magnitude / dt;
            float angular = Quaternion.Angle(lastRotation, transform.rotation) * Mathf.Deg2Rad * radius / dt;
            lastPosition = transform.position;
            lastRotation = transform.rotation;
            float speed = Mathf.Max(linear, angular);
            if (speed > 30f) speed = 0f; // a teleport (spawn, snap), not movement

            // Network updates come in steps: smooth over a few frames so the loop doesn't stutter.
            smoothed = Mathf.Lerp(smoothed, speed, 1f - Mathf.Exp(-12f * dt));
            bool moving = smoothed > minSpeed;
            loop?.Set(moving ? Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(minSpeed, fullSpeed, smoothed)) : 0f);

            if (moving)
            {
                if (playStart && movingFor == 0f) SoundManager.PlayImpact(startSound, transform.position);
                movingFor += dt;
                peak = Mathf.Max(peak, smoothed);
            }
            else
            {
                if (playStop && movingFor >= minMoveTime)
                    SoundManager.PlayImpact(stopSound, transform.position, Mathf.Lerp(0.4f, 1f, Mathf.InverseLerp(minSpeed, fullSpeed, peak)));
                movingFor = 0f;
                peak = 0f;
            }
        }
    }
}
