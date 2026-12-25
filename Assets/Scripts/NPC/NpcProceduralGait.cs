using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// Two-state procedural animation (IDLE / WALK) for the cube-figure NPCs (Actor_Island* prefabs): bends the
    /// prefab joints (Hips, UpperBody, Neck, Shoulder/Elbow/Wrist, Hip/Knee/Ankle) on top of their rest pose.
    /// Speed comes from how fast <see cref="body"/> (default: the parent, i.e. the NPC root) moves, so it walks
    /// both under <see cref="NpcWanderer"/> and when a cutscene drags the root along. Purely cosmetic and local.
    /// </summary>
    public class NpcProceduralGait : MonoBehaviour
    {
        [Tooltip("What moves through the world. Empty = parent.")]
        public Transform body;
        [Tooltip("Speed (m/s) that counts as full WALK.")]
        public float walkSpeed = 1.0f;
        [Tooltip("Metres per step (one foot).")]
        public float stepLength = 0.5f;
        [Tooltip("Seconds to blend between IDLE and WALK.")]
        public float blendTime = 0.25f;
        [Range(0f, 2f)] public float amount = 1f;
        [Tooltip("How much the right arm swings while walking (1 = like the left). Lower it when the right hand holds something up, e.g. a bidding paddle.")]
        [Range(0f, 1f)] public float rightArmSwing = 1f;
        [Tooltip("Loudness of its footsteps on the ground under them (0 = silent), see Footsteps.")]
        [Range(0f, 2f)] public float footstepVolume = 0.7f;
        [Tooltip("Pitch of its footsteps (a bigger figure sounds lower on its own: this is divided by the square root of its scale).")]
        [Range(0.4f, 2.5f)] public float footstepPitch = 1f;
        [Tooltip("Cutscene walks: the foot on the ground stays put. While it carries the body the leg swings back " +
                 "linearly under the hip (asin of the distance) instead of on a sine, the swing is as wide as Step Length " +
                 "needs and the hips sink as far as the slanted leg loses height. Off = the old free swing (wandering NPCs).")]
        public bool matchedStance;
        [Tooltip("Hip to sole (m) for Matched Stance. 0 = from the joints (hip to ankle x 1.2).")]
        public float legLength;
        [Header("Run (cutscenes)")]
        [Tooltip("Speed (m/s) from which it runs instead of walking (a sprint: a flight phase, knees high, heels kicked up, " +
                 "bent arms pumping, leaning forwards); it blends in over the last third below it. 0 = never runs.")]
        public float runSpeed;
        [Tooltip("Metres per running step (one foot). About speed / 3.2 gives a natural cadence.")]
        public float runStepLength = 1.8f;

        enum J { Hips, Upper, Neck, ShL, ShR, ElL, ElR, WrL, WrR, HipL, HipR, KnL, KnR, AnL, AnR }
        static readonly string[] Names =
            { "Hips", "UpperBody", "Neck", "Shoulder_L", "Shoulder_R", "Elbow_L", "Elbow_R", "Wrist_L", "Wrist_R",
              "Hip_L", "Hip_R", "Knee_L", "Knee_R", "Ankle_L", "Ankle_R" };

        Transform[] joints;
        Quaternion[] rest;
        Vector3 hipsPos, upperPos;
        Vector3 lastPos;
        float speed, walk, walkVel, phase, seed, runBlend, runVel;

        /// <summary>0 = IDLE, 1 = WALK (blended).</summary>
        public float WalkBlend => walk;

        void Awake()
        {
            if (body == null) body = transform.parent != null ? transform.parent : transform;
            var all = GetComponentsInChildren<Transform>(true);
            joints = new Transform[Names.Length];
            rest = new Quaternion[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                foreach (var t in all) if (t.name == Names[i]) { joints[i] = t; break; }
                if (joints[i]) rest[i] = joints[i].localRotation;
            }
            if (joints[(int)J.Hips]) hipsPos = joints[(int)J.Hips].localPosition;
            if (joints[(int)J.Upper]) upperPos = joints[(int)J.Upper].localPosition;
            if (legLength <= 0f && joints[(int)J.HipL] && joints[(int)J.AnL])
                legLength = Vector3.Distance(joints[(int)J.HipL].position, joints[(int)J.AnL].position) * 1.2f;
            lastPos = body.position;
            unchecked { int h = 17; foreach (char c in name + body.name) h = h * 31 + c; seed = (h & 0xffff) * 0.0137f; }
        }

        void OnEnable()
        {
            if (body != null) lastPos = body.position;
        }

        // Which foot carries it at this point of the stride: the right from a quarter to three quarters.
        static int FootDown(float stridePhase) => Mathf.Repeat(stridePhase - Mathf.PI * 0.5f, Mathf.PI * 2f) < Mathf.PI ? 1 : 0;

        void Footstep(bool right, float w)
        {
            Transform ankle = joints[(int)(right ? J.AnR : J.AnL)];
            Vector3 at = ankle != null ? ankle.position : body.position;
            float size = Mathf.Max(0.3f, transform.lossyScale.y);
            Footsteps.Step(body, at, footstepVolume * Mathf.Lerp(0.8f, 1f, w), footstepPitch / Mathf.Sqrt(size));
        }

        // Matched Stance: forward angle (degrees) of a leg at phase p. On the ground (cos p < 0: from the front to the
        // back) the foot goes back linearly, x = half (1 - 2u) leg lengths; in the air a sine back to the front.
        static float MatchedLegAngle(float p, float half, float maxA)
        {
            p = Mathf.Repeat(p, Mathf.PI * 2f);
            if (Mathf.Cos(p) >= 0f) return maxA * Mathf.Sin(p);
            float u = (p - Mathf.PI * 0.5f) / Mathf.PI;
            return Mathf.Asin(half * (1f - 2f * u)) * Mathf.Rad2Deg;
        }

        void Set(J j, float x, float y = 0f, float z = 0f)
        {
            var t = joints[(int)j];
            if (t) t.localRotation = rest[(int)j] * Quaternion.Euler(x * amount, y * amount, z * amount);
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 d = body.position - lastPos;
            d.y = 0f;
            lastPos = body.position;
            float s = d.magnitude / dt;
            if (s > 8f) s = 0f; // a teleport, not a walk
            speed = Mathf.Lerp(speed, s, 1f - Mathf.Exp(-dt * 10f));
            float target = Mathf.Clamp01((speed - 0.08f) / Mathf.Max(0.1f, walkSpeed * 0.5f));
            walk = Mathf.SmoothDamp(walk, target, ref walkVel, blendTime);
            float w = walk, idle = 1f - walk;

            float run = runSpeed > 0.1f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(runSpeed * 0.66f, runSpeed, speed)) : 0f;
            runBlend = Mathf.SmoothDamp(runBlend, run, ref runVel, 0.15f);

            // Steps follow the distance walked; when it stops, the stride eases back to the rest pose via w.
            float phaseBefore = phase;
            float step = Mathf.Lerp(stepLength, Mathf.Max(stepLength, runStepLength), runBlend);
            phase = Mathf.Repeat(phase + speed * dt / Mathf.Max(0.1f, step) * Mathf.PI, Mathf.PI * 2f);
            float sn = Mathf.Sin(phase), cs = Mathf.Cos(phase);
            // A foot coming down (each leg reaches furthest forward at a quarter and three quarters of the stride) is heard.
            if (footstepVolume > 0f && w > 0.35f && FootDown(phaseBefore) != FootDown(phase)) Footstep(FootDown(phase) == 1, w);
            float t = Time.time + seed;

            // Legs (negative X = forward). The knee bends while that leg swings forward; the ankle keeps the foot flat.
            float hipA = 24f * w, kneeA = 36f * w;
            float hL = -hipA * sn, hR = hipA * sn;
            float sink = 0f;
            if (matchedStance && legLength > 0.05f)
            {
                // The foot under the body moves back as fast as the body moves on (forward angle +).
                float half = Mathf.Min(0.5f * stepLength / legLength, 0.9f);
                float maxA = Mathf.Asin(half) * Mathf.Rad2Deg;
                float aL = MatchedLegAngle(phase, half, maxA), aR = MatchedLegAngle(phase + Mathf.PI, half, maxA);
                hL = -aL * w;
                hR = -aR * w;
                sink = legLength * (1f - Mathf.Cos((cs < 0f ? aL : aR) * w * Mathf.Deg2Rad));
            }
            float kL = kneeA * Mathf.Max(0f, cs) + 4f * w, kR = kneeA * Mathf.Max(0f, -cs) + 4f * w;
            Set(J.HipL, hL); Set(J.HipR, hR);
            Set(J.KnL, kL); Set(J.KnR, kR);
            Set(J.AnL, -(hL + kL) * 0.6f); Set(J.AnR, -(hR + kR) * 0.6f);

            // Arms swing against the legs; idle: a slow small sway.
            float armA = 18f * w;
            float idleArm = 2.5f * idle * Mathf.Sin(t * 1.3f);
            Set(J.ShL, armA * sn + idleArm); Set(J.ShR, (-armA * sn + idleArm) * rightArmSwing);
            Set(J.ElL, -10f * w - 3f * idle * (0.5f + 0.5f * Mathf.Sin(t * 0.9f)));
            Set(J.ElR, (-10f * w - 3f * idle * (0.5f + 0.5f * Mathf.Sin(t * 0.9f + 1.3f))) * rightArmSwing);
            Set(J.WrL, 4f * w * sn); Set(J.WrR, -4f * w * sn * rightArmSwing);

            // Body: bob twice per stride, lean and roll while walking; breathing and looking around when idle.
            float bob = matchedStance ? 0f : w * 0.035f * (Mathf.Abs(sn) - 0.6f);
            if (sink > 0f && joints[(int)J.Hips] && joints[(int)J.Hips].parent)
                bob -= sink / Mathf.Max(0.01f, joints[(int)J.Hips].parent.lossyScale.y);
            float breath = idle * 0.008f * Mathf.Sin(t * 1.7f);
            if (joints[(int)J.Hips]) joints[(int)J.Hips].localPosition = hipsPos + new Vector3(0f, bob, 0f);
            if (joints[(int)J.Upper]) joints[(int)J.Upper].localPosition = upperPos + new Vector3(0f, bob + breath, 0f);
            Set(J.Hips, 0f, 6f * w * sn);
            Set(J.Upper, 5f * w + 1.5f * idle * Mathf.Sin(t * 1.7f), -5f * w * sn, 2.5f * w * cs);
            float look = idle * 18f * Mathf.Sin(t * 0.35f) * Mathf.Sin(t * 0.13f + 1f);
            Set(J.Neck, -3f * w + 3f * idle * Mathf.Sin(t * 0.5f), look + 4f * w * sn);

            if (runBlend > 0.001f) Run(runBlend * w, Mathf.Max(stepLength, runStepLength));
        }

        // Running, laid over the walk by r. Each leg's cycle (0..1, the right half a cycle later): on the ground for the
        // first RunStance (the foot planted, going back under the hip as fast as the body goes on), then in the air:
        // the heel kicks up, the thigh comes through high and reaches forwards for the next landing. Between the two
        // contacts both feet are off the ground and the body floats a little higher.
        const float RunStance = 0.32f;

        void Run(float r, float step)
        {
            float leg = legLength > 0.05f ? legLength : 0.9f;
            float half = Mathf.Min(RunStance * step / leg, 0.85f);     // half the ground contact, in leg lengths
            float reach = Mathf.Asin(half) * Mathf.Rad2Deg;
            float u = phase / (Mathf.PI * 2f);
            RunLeg(u, reach, out float hipL, out float kneeL, out float ankleL, out float dropL, out bool downL);
            RunLeg(u + 0.5f, reach, out float hipR, out float kneeR, out float ankleR, out float dropR, out bool downR);
            Blend(J.HipL, -hipL, r); Blend(J.HipR, -hipR, r);
            Blend(J.KnL, kneeL, r); Blend(J.KnR, kneeR, r);
            Blend(J.AnL, ankleL, r); Blend(J.AnR, ankleR, r);

            // How far the hips sink so the foot on the ground touches it; in the air, a small float between contacts.
            float drop;
            if (downL) drop = dropL;
            else if (downR) drop = dropR;
            else
            {
                float f = Mathf.Repeat(u, 0.5f);                                   // RunStance..0.5 = in the air
                float air = Mathf.InverseLerp(RunStance, 0.5f, f);
                drop = Mathf.Lerp(dropL, dropR, 0.5f) - 0.06f * Mathf.Sin(air * Mathf.PI);
            }
            drop *= leg;
            var hips = joints[(int)J.Hips];
            if (hips && hips.parent)
            {
                float y = -drop / Mathf.Max(0.01f, hips.parent.lossyScale.y);
                Vector3 hp = hips.localPosition; hp.y = Mathf.Lerp(hp.y, hipsPos.y + y, r); hips.localPosition = hp;
                var upper = joints[(int)J.Upper];
                if (upper) { Vector3 up = upper.localPosition; up.y = Mathf.Lerp(up.y, upperPos.y + y, r); upper.localPosition = up; }
            }

            // Arms bent near a right angle pump against the legs; the body leans into the run and twists with it.
            float sw = Mathf.Sin(u * Mathf.PI * 2f);
            Blend(J.ShL, -42f * sw - 6f, r, 0f, -8f); Blend(J.ShR, (42f * sw - 6f) * Mathf.Max(0.35f, rightArmSwing), r, 0f, 8f);
            Blend(J.ElL, -88f - 12f * Mathf.Max(0f, sw), r); Blend(J.ElR, (-88f - 12f * Mathf.Max(0f, -sw)) * Mathf.Max(0.5f, rightArmSwing), r);
            Blend(J.WrL, 0f, r); Blend(J.WrR, 0f, r);
            Blend(J.Upper, 14f, r, -9f * sw, 0f);
            Blend(J.Hips, 2f, r, 7f * sw, 0f);
            Blend(J.Neck, -12f, r, 4f * sw, 0f);
        }

        // One running leg at cycle point u: forward angle of the thigh, knee and ankle bend (degrees, + = forward /
        // bent) and how much shorter it stands than its full length (fraction of the leg, only meaningful when down).
        static void RunLeg(float u, float reach, out float hip, out float knee, out float ankle, out float drop, out bool down)
        {
            u = Mathf.Repeat(u, 1f);
            if (u < RunStance)
            {
                float s = u / RunStance;
                hip = Mathf.Lerp(reach, -reach, s);                                // the foot goes back at the body's speed
                knee = 14f + 16f * Mathf.Sin(s * Mathf.PI);                       // it gives a little under the weight
                down = true;
            }
            else
            {
                float s = (u - RunStance) / (1f - RunStance);
                // Pushed off behind, the thigh swings through high (over the landing angle) and comes down to land.
                hip = Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, s)) + 34f * Mathf.Sin(Mathf.Pow(s, 0.8f) * Mathf.PI);
                knee = 14f + 104f * Mathf.Pow(Mathf.Sin(Mathf.Min(1f, s * 1.15f) * Mathf.PI), 0.9f);
                down = false;
            }
            // Thigh and shin of the same length: how high the hip is over the foot, as a share of the leg.
            float a = hip * Mathf.Deg2Rad, b = (hip - knee) * Mathf.Deg2Rad;
            drop = 1f - 0.5f * (Mathf.Cos(a) + Mathf.Cos(b));
            ankle = down ? -(-hip + knee) : -0.35f * knee + 10f;                  // flat on the ground; toes down in the air
        }

        // A joint's run pose (on top of the rest pose) blended over what the walk set by r.
        void Blend(J j, float x, float r, float y = 0f, float z = 0f)
        {
            var tr = joints[(int)j];
            if (!tr) return;
            tr.localRotation = Quaternion.Slerp(tr.localRotation, rest[(int)j] * Quaternion.Euler(x, y, z), r);
        }
    }
}
