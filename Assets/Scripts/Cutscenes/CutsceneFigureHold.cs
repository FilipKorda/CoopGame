using UnityEngine;
using UnityEngine.Playables;

namespace CoopGame
{
    /// <summary>
    /// A cube figure (prefab joints Shoulder/Elbow/Wrist _L/_R, e.g. the island president) holds something in a
    /// cutscene: between <see cref="start"/> and <see cref="end"/> on the director's Timeline both wrists reach their
    /// targets (two-bone IK, elbows out and down), blending in and out over <see cref="blend"/> seconds. Runs after the
    /// figure's own animation (NpcProceduralGait), on top of whatever pose that gives.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CutsceneFigureHold : MonoBehaviour
    {
        [SerializeField] PlayableDirector director;
        [SerializeField] Transform shoulderL, elbowL, wristL, shoulderR, elbowR, wristR;
        [SerializeField] Transform targetL, targetR;
        [SerializeField] float start = 46.3f, end = 80f, blend = 0.35f;

        // the arm pose before the reach: put back every frame, so a figure with no animation of its own (nothing resets
        // its joints) drops its arms again when the hold ends, and an animated one never builds the reach up
        readonly Quaternion[] basePose = new Quaternion[4];
        bool touched;

        void Update()
        {
            if (!touched) return;
            touched = false;
            if (shoulderL != null) shoulderL.localRotation = basePose[0];
            if (elbowL != null) elbowL.localRotation = basePose[1];
            if (shoulderR != null) shoulderR.localRotation = basePose[2];
            if (elbowR != null) elbowR.localRotation = basePose[3];
        }

        void LateUpdate()
        {
            if (director == null) return;
            float t = (float)director.time;
            float w = Mathf.Clamp01((t - start) / blend) * Mathf.Clamp01((end - t) / blend);
            w = w * w * (3f - 2f * w);
            if (w <= 0.001f) return;
            if (shoulderL != null) basePose[0] = shoulderL.localRotation;
            if (elbowL != null) basePose[1] = elbowL.localRotation;
            if (shoulderR != null) basePose[2] = shoulderR.localRotation;
            if (elbowR != null) basePose[3] = elbowR.localRotation;
            touched = true;
            Vector3 side = transform.right;
            if (targetL != null) Solve(shoulderL, elbowL, wristL, targetL.position, -side - transform.up * 0.6f - transform.forward * 0.3f, w);
            if (targetR != null) Solve(shoulderR, elbowR, wristR, targetR.position, side - transform.up * 0.6f - transform.forward * 0.3f, w);
        }

        static void Solve(Transform s, Transform e, Transform wrist, Vector3 target, Vector3 hint, float weight)
        {
            if (s == null || e == null || wrist == null) return;
            Quaternion s0 = s.localRotation, e0 = e.localRotation;
            Vector3 a = s.position, b = e.position, c = wrist.position;
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude;
            Vector3 at = target - a;
            float d = Mathf.Clamp(at.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
            // the elbow bend that gives the reach
            Vector3 axis = Vector3.Cross(a - b, c - b);
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(at, hint);
            if (axis.sqrMagnitude > 1e-8f)
            {
                float cur = Vector3.Angle(a - b, c - b);
                float want = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
                e.rotation = Quaternion.AngleAxis(want - cur, axis.normalized) * e.rotation;
            }
            // the whole arm aimed at the target
            s.rotation = Quaternion.FromToRotation(wrist.position - a, at) * s.rotation;
            // turned about that line so the elbow goes the hint's way
            Vector3 line = at.normalized;
            Vector3 bp = Vector3.ProjectOnPlane(e.position - a, line), hp = Vector3.ProjectOnPlane(hint, line);
            if (bp.sqrMagnitude > 1e-6f && hp.sqrMagnitude > 1e-6f)
                s.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(bp, hp, line), line) * s.rotation;
            Quaternion s1 = s.localRotation, e1 = e.localRotation;
            s.localRotation = Quaternion.Slerp(s0, s1, weight);
            e.localRotation = Quaternion.Slerp(e0, e1, weight);
        }

        /// <summary>Editor setup: joints found by name under the figure.</summary>
        public void Setup(PlayableDirector director, Transform figure, Transform targetL, Transform targetR, float start, float end)
        {
            this.director = director; this.targetL = targetL; this.targetR = targetR; this.start = start; this.end = end;
            Transform F(string n) { foreach (var t in figure.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
            shoulderL = F("Shoulder_L"); elbowL = F("Elbow_L"); wristL = F("Wrist_L");
            shoulderR = F("Shoulder_R"); elbowR = F("Elbow_R"); wristR = F("Wrist_R");
        }
    }
}
