using UnityEngine;
using UnityEngine.AI;

namespace CoopGame
{
    /// <summary>
    /// Cosmetic island life: the NPC walks (NavMeshAgent) to random spots inside its <see cref="NpcSector"/> and
    /// stands there for a while (IDLE). Sits on the NPC's root (the old marker cube); <see cref="NpcProceduralGait"/>
    /// on the model child reads how fast the root moves and switches IDLE/WALK by itself.
    ///
    /// Spot mode: <see cref="SendToSpot"/> makes the NPC stop wandering, walk to <see cref="spot"/> and stay there,
    /// turned the way the spot faces (A6 bidders go to their places when the auction starts, see
    /// <see cref="NpcAuctionCrowd"/>). It never teleports: it walks there from wherever it is.
    ///
    /// Networking: purely local and cosmetic, run the same way on the host and on every client, no NetworkObject
    /// and no RPCs. Each NPC's random choices are seeded from its name, so all machines start the same walk, but
    /// players may see an NPC a few steps apart later on. Nothing in gameplay depends on where these NPCs stand.
    ///
    /// Cutscenes: while one plays (<see cref="CutsceneSystem.IsPlaying"/>) the wanderer lets go of the root, so a
    /// timeline can move it (A2_Middle moves Island President (1)); afterwards it carries on from wherever the root
    /// is and walks back into its sector. The agent only plans the path (updatePosition off); this script moves the
    /// root and puts the feet on the ground colliders.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class NpcWanderer : MonoBehaviour
    {
        public NpcSector sector;
        [Tooltip("Walking speed in m/s.")]
        public float walkSpeed = 1.0f;
        [Tooltip("Seconds of standing (IDLE) between walks, random in this range.")]
        public Vector2 idleSeconds = new Vector2(3f, 9f);
        [Tooltip("Don't pick spots closer than this to the sector's edge.")]
        public float edgeMargin = 0.6f;
        [Tooltip("Degrees per second when turning.")]
        public float turnSpeed = 220f;
        [Tooltip("Layers the feet stand on.")]
        public LayerMask groundMask = 1;

        [Header("Natural movement (0 = off)")]
        [Tooltip("Slow down while the body still has to turn a lot toward the way it walks (0..1: how much slower at 120°+).")]
        [Range(0f, 1f)] public float turnSlowdown = 0f;
        [Tooltip("Wait while a player stands closer than this (m) in front, instead of walking into them.")]
        public float personalSpace = 0f;

        [Header("Spot mode")]
        [Tooltip("Where to walk and stay after SendToSpot(). Its blue axis (forward) is the way the NPC faces there.")]
        public Transform spot;

        NavMeshAgent agent;
        Collider[] own;
        System.Random rng;
        float rootAboveFeet;
        float idleUntil;
        bool walking, ready, paused;
        bool spotMode, headingToSpot, atSpot;
        float spotFrom, spotRetryAt, stuckFor, blockedFor;
        int plannedFrame = -1;
        NavMeshPath path;
        readonly RaycastHit[] hits = new RaycastHit[8];

        public bool IsWalking => walking;
        /// <summary>True once the NPC stands on its <see cref="spot"/> after <see cref="SendToSpot"/>.</summary>
        public bool AtSpot => atSpot;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.enabled = false;
            own = GetComponentsInChildren<Collider>(true);
            rng = new System.Random(Hash(gameObject.name));
            path = new NavMeshPath();
        }

        void Start()
        {
            float ground = GroundY(transform.position + Vector3.up * 0.5f, 4f, transform.position.y - 1f);
            rootAboveFeet = transform.position.y - ground;
            TryAttach();
            idleUntil = Time.time + Mathf.Lerp(0.5f, idleSeconds.y, (float)rng.NextDouble());
        }

        static int Hash(string s)
        {
            unchecked { int h = 23; foreach (char c in s) h = h * 31 + c; return h; }
        }

        Vector3 Feet => transform.position - Vector3.up * rootAboveFeet;

        /// <summary>
        /// Stop wandering and walk to <paramref name="target"/> (or the <see cref="spot"/> already set) after
        /// <paramref name="delay"/> seconds, then stay there facing the spot's forward. Local; call it on every machine.
        /// </summary>
        public void SendToSpot(Transform target = null, float delay = 0f)
        {
            if (target != null) spot = target;
            if (spot == null) return;
            spotMode = true;
            headingToSpot = false;
            atSpot = false;
            spotFrom = Time.time + Mathf.Max(0f, delay);
            spotRetryAt = 0f;
        }

        bool Sample(Vector3 at, float distance, out NavMeshHit hit)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
            return NavMesh.SamplePosition(at, out hit, distance, filter);
        }

        bool TryAttach()
        {
            if (!Sample(Feet, 2.5f, out var hit)) return ready = false;
            // Put the agent on the mesh without moving the visible root.
            Vector3 keep = transform.position;
            transform.position = hit.position;
            agent.enabled = true;
            transform.position = keep;
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.speed = walkSpeed;
            agent.Warp(hit.position);
            walking = false;
            headingToSpot = false;
            return ready = agent.isOnNavMesh;
        }

        void OnDisable()
        {
            if (agent != null && agent.enabled) agent.enabled = false;
            ready = false;
            walking = false;
            headingToSpot = false;
        }

        void OnEnable()
        {
            // Re-attach on the next frame (also after the GameObject was switched off and on by a cutscene).
            ready = false;
        }

        void Update()
        {
            if (CutsceneSystem.IsPlaying)
            {
                if (!paused) { paused = true; if (agent.enabled) agent.enabled = false; walking = false; headingToSpot = false; ready = false; }
                return;
            }
            if (paused) { paused = false; idleUntil = Time.time + 1f; }
            if (!ready)
            {
                if (Time.frameCount % 15 == 0) TryAttach();
                return;
            }

            // Standing on the spot but pushed off it (or put back after a cutscene somewhere else): walk back.
            if (atSpot && !walking && spot != null)
            {
                Vector3 off = Feet - spot.position;
                off.y = 0f;
                if (off.sqrMagnitude > 0.5f * 0.5f) atSpot = false;
            }

            // Spot mode: (re)plan the walk to the spot once its delay is over, also in the middle of a wander walk.
            if (spotMode && !atSpot && !headingToSpot && Time.time >= spotFrom && Time.time >= spotRetryAt)
            {
                if (PathToSpot()) { walking = true; headingToSpot = true; stuckFor = 0f; }
                else spotRetryAt = Time.time + 1f;
            }

            if (walking)
            {
                bool blocked = personalSpace > 0f && PlayerAhead();
                agent.isStopped = blocked;
                blockedFor = blocked ? blockedFor + Time.deltaTime : 0f;

                // Not in the frame the path was set: remainingDistance still belongs to the old path (0 when idle).
                bool fresh = Time.frameCount == plannedFrame;
                bool arrived = !fresh && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f;
                // Close to the spot but held up (another NPC's avoidance): count it as there instead of shuffling.
                if (!arrived && !fresh && headingToSpot && !blocked && !agent.pathPending && agent.remainingDistance < 0.5f)
                {
                    stuckFor = agent.velocity.sqrMagnitude < 0.01f ? stuckFor + Time.deltaTime : 0f;
                    arrived = stuckFor > 1.5f;
                }
                // A player won't move out of the way of a wander walk: give that walk up and stand for a while.
                if (!arrived && !headingToSpot && blockedFor > 3f) arrived = true;

                if (arrived)
                {
                    walking = false;
                    agent.isStopped = false;
                    agent.ResetPath();
                    if (headingToSpot) { headingToSpot = false; atSpot = true; }
                    else idleUntil = Time.time + Mathf.Lerp(idleSeconds.x, idleSeconds.y, (float)rng.NextDouble());
                }
            }
            else if (!spotMode && Time.time >= idleUntil)
            {
                walking = PickDestination();
                if (!walking) idleUntil = Time.time + 1f;
            }

            // Follow the agent: x/z from the agent, height from the ground under it.
            Vector3 next = agent.nextPosition;
            Vector3 feet = new Vector3(next.x, GroundY(next + Vector3.up * 1.2f, 3f, next.y), next.z);
            transform.position = feet + Vector3.up * rootAboveFeet;

            Vector3 flat = walking ? agent.desiredVelocity : Vector3.zero;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.04f)
            {
                if (turnSlowdown > 0f)
                {
                    float off = Vector3.Angle(transform.forward, flat);
                    agent.speed = walkSpeed * Mathf.Lerp(1f, 1f - turnSlowdown, Mathf.InverseLerp(25f, 120f, off));
                }
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), turnSpeed * Time.deltaTime);
            }
            else if (atSpot && spot != null)
            {
                Vector3 face = spot.forward;
                face.y = 0f;
                if (face.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), turnSpeed * 0.6f * Time.deltaTime);
            }
        }

        bool PathToSpot()
        {
            if (!Sample(spot.position, 2f, out var hit)) return false;
            if (!agent.CalculatePath(hit.position, path) || path.status == NavMeshPathStatus.PathInvalid) return false;
            agent.isStopped = false;
            agent.SetPath(path);
            plannedFrame = Time.frameCount;
            return true;
        }

        bool PlayerAhead()
        {
            Vector3 dir = agent.desiredVelocity;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();
            Vector3 feet = Feet;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsAlive) continue;
                Vector3 d = p.transform.position - feet;
                if (Mathf.Abs(d.y) > 2f) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < personalSpace && (dist < 0.01f || Vector3.Dot(d / dist, dir) > 0.4f)) return true;
            }
            return false;
        }

        bool PickDestination()
        {
            if (sector == null) return false;
            Vector3 feet = Feet;
            for (int i = 0; i < 12; i++)
            {
                Vector3 c = sector.RandomPoint(rng);
                c.y = feet.y;
                if (!Sample(c, 3f, out var hit)) continue;
                if (!sector.Contains(hit.position, edgeMargin)) continue;
                if ((hit.position - feet).sqrMagnitude < 2.25f) continue;
                if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                // Outside its sector (after a cutscene) it may walk any way back in; inside, the path must stay inside.
                if (sector.Contains(feet) && !PathInside(path)) continue;
                agent.isStopped = false;
                agent.SetPath(path);
                plannedFrame = Time.frameCount;
                return true;
            }
            return false;
        }

        bool PathInside(NavMeshPath p)
        {
            var corners = p.corners;
            for (int i = 1; i < corners.Length; i++)
                for (int k = 1; k <= 4; k++)
                    if (!sector.Contains(Vector3.Lerp(corners[i - 1], corners[i], k / 4f))) return false;
            return true;
        }

        float GroundY(Vector3 from, float down, float fallback)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, down, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                if (System.Array.IndexOf(own, hits[i].collider) >= 0) continue;
                if (hits[i].collider.GetComponentInParent<NpcWanderer>() != null) continue;
                if (hits[i].point.y > best) best = hits[i].point.y;
            }
            return best > float.NegativeInfinity ? best : fallback;
        }

        void OnDrawGizmosSelected()
        {
            if (sector != null)
            {
                Gizmos.color = sector.gizmoColor;
                Gizmos.DrawLine(transform.position, sector.transform.position);
            }
            if (spot != null)
            {
                Gizmos.color = new Color(1f, 0.75f, 0.2f, 1f);
                Gizmos.DrawLine(transform.position, spot.position);
                Gizmos.DrawWireSphere(spot.position, 0.35f);
                Gizmos.DrawLine(spot.position + Vector3.up * 0.05f, spot.position + Vector3.up * 0.05f + spot.forward * 0.8f);
            }
        }
    }
}
