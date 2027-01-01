using UnityEngine;
using UnityEngine.Playables;

namespace CoopGame
{
    /// <summary>
    /// A floor that cracks and caves in under a cutscene's Timeline: its pieces (the children) tremble and sag along
    /// the cracks from <see cref="crackTime"/>, then break away at <see cref="breakTime"/>, each a moment after the
    /// one before, and fall tumbling (gravity, a little drift and spin) until they lie at <see cref="floorY"/>.
    /// Positions follow the Timeline's time, so scrubbing and skipping show the right picture. Play mode only.
    /// </summary>
    public class CutsceneDebrisFall : MonoBehaviour
    {
        [SerializeField] PlayableDirector director;
        [SerializeField] float crackTime = 36.6f;
        [SerializeField] float breakTime = 38.4f;
        [SerializeField] float gravity = 26f;
        [Tooltip("World height the pieces come to rest at (the bottom of the shaft).")]
        [SerializeField] float floorY;
        [SerializeField] Transform[] pieces = new Transform[0];
        [SerializeField] Vector3[] restPos = new Vector3[0];
        [SerializeField] Quaternion[] restRot = new Quaternion[0];
        [Tooltip("Per piece: seconds after the break it lets go; its sideways drift (m/s); its spin (degrees/s).")]
        [SerializeField] float[] delay = new float[0];
        [SerializeField] Vector3[] drift = new Vector3[0];
        [SerializeField] Vector3[] spin = new Vector3[0];
        [Tooltip("Per piece: it breaks up on impact (shrinks away in a puff) instead of lying there, e.g. where the players land.")]
        [SerializeField] bool[] crumble = new bool[0];
        [Tooltip("Per piece: half its height, so it lies on the floor, not in it.")]
        [SerializeField] float[] halfHeight = new float[0];
        [Tooltip("A collider that carries the actors while the floor is whole; off at the break.")]
        [SerializeField] Collider carrier;

        void LateUpdate()
        {
            if (!Application.isPlaying || director == null || pieces == null) return;
            float t = (float)director.time;
            if (carrier != null) carrier.enabled = t < breakTime;
            float crack = Mathf.Clamp01((t - crackTime) / Mathf.Max(0.01f, breakTime - crackTime));
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                if (p == null) continue;
                Vector3 pos = restPos[i];
                Quaternion rot = restRot[i];
                float fall = t - breakTime - delay[i];
                if (fall <= 0f)
                {
                    // Cracking: a growing tremble, and the pieces sag a few centimetres along the cracks.
                    float shake = crack * crack;
                    p.localScale = Vector3.one;
                    pos += new Vector3(Mathf.Sin(t * 41f + i * 1.7f), Mathf.Sin(t * 53f + i * 2.3f) - 1.5f * crack, Mathf.Sin(t * 47f + i * 0.9f)) * 0.012f * shake;
                    rot *= Quaternion.Euler(spin[i] * 0.004f * shake);
                }
                else
                {
                    Vector3 world = p.parent != null ? p.parent.TransformPoint(pos) : pos;
                    Vector3 move = drift[i] * fall + Vector3.down * (0.5f * gravity * fall * fall);
                    Vector3 fallen = world + move;
                    float half = halfHeight != null && i < halfHeight.Length ? halfHeight[i] : 0f;
                    float drop = world.y - (floorY + half);
                    float hit = Mathf.Sqrt(2f * Mathf.Max(0f, drop) / gravity);
                    Vector3 scale = Vector3.one;
                    if (fall < hit)
                    {
                        pos = p.parent != null ? p.parent.InverseTransformPoint(fallen) : fallen;
                        rot *= Quaternion.Euler(spin[i] * fall);
                    }
                    else
                    {
                        // Came down: a small bounce, then it settles flat where it hit, keeping its turn about up.
                        float after = fall - hit;
                        Vector3 at = world + drift[i] * hit;
                        at.y = floorY + half + 0.12f * Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(after / 0.28f) * Mathf.PI)) * Mathf.Min(1f, drop / 4f);
                        Quaternion tumbling = rot * Quaternion.Euler(spin[i] * hit);
                        Quaternion flat = rot * Quaternion.Euler(0f, spin[i].y * hit * 1.5f, 0f);
                        rot = Quaternion.Slerp(tumbling, flat, Mathf.SmoothStep(0f, 1f, after / 0.3f));
                        pos = p.parent != null ? p.parent.InverseTransformPoint(at) : at;
                        if (crumble != null && i < crumble.Length && crumble[i])
                            scale = Vector3.one * Mathf.Max(0f, 1f - after / 0.22f);
                    }
                    p.localScale = scale;
                }
                p.localPosition = pos;
                p.localRotation = rot;
            }
        }

        /// <summary>Editor setup.</summary>
        public void Setup(PlayableDirector director, float crackTime, float breakTime, float floorY, Transform[] pieces, float[] delay, Vector3[] drift, Vector3[] spin)
        {
            this.director = director; this.crackTime = crackTime; this.breakTime = breakTime; this.floorY = floorY;
            this.pieces = pieces; this.delay = delay; this.drift = drift; this.spin = spin;
            restPos = new Vector3[pieces.Length]; restRot = new Quaternion[pieces.Length];
            for (int i = 0; i < pieces.Length; i++) { restPos[i] = pieces[i].localPosition; restRot[i] = pieces[i].localRotation; }
            halfHeight = new float[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                var mf = pieces[i].GetComponent<MeshFilter>();
                halfHeight[i] = mf != null && mf.sharedMesh != null ? -mf.sharedMesh.bounds.min.y * pieces[i].lossyScale.y : 0.1f;
            }
        }
    }
}
