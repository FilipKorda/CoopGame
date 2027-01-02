using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame
{
    /// <summary>
    /// Sounds of a breakable thing (crates, rock piles): what it sounds like when a hit hurts it, as it breaks, and as
    /// a hit it is immune to bounces off it (a wrench on a metal crate). Local on every client, from the
    /// <see cref="Damageable"/> events. Rock piles (Rubble) get theirs at scene load (<see cref="AddRockSounds"/>).
    /// </summary>
    [RequireComponent(typeof(Damageable))]
    public class DamageableSounds : MonoBehaviour
    {
        [Tooltip("A hit that hurts it (not the one that breaks it). Variants = this sound and the ones after it.")]
        [SerializeField] bool playHurt;
        [SerializeField] ImpactSound hurtSound = ImpactSound.RockHit1;
        [SerializeField, Min(1)] int hurtVariants = 1;
        [SerializeField] float hurtVolume = 1f;

        [SerializeField] bool playBreak = true;
        [SerializeField] ImpactSound breakSound = ImpactSound.WoodBreak;
        [SerializeField] float breakVolume = 1f;

        [Tooltip("Hits it shrugs off (it isn't vulnerable to them).")]
        [SerializeField] bool playDeflect;
        [SerializeField] ImpactSound deflectSound = ImpactSound.MetalCrateHit;
        [SerializeField] float deflectVolume = 1f;

        Damageable damageable;
        int lastVariant = -1;

        void Awake() => damageable = GetComponent<Damageable>();

        void OnEnable()
        {
            damageable.Hurt += OnHurt;
            damageable.Broken += OnBroken;
            damageable.Deflected += OnDeflected;
        }

        void OnDisable()
        {
            damageable.Hurt -= OnHurt;
            damageable.Broken -= OnBroken;
            damageable.Deflected -= OnDeflected;
        }

        void OnHurt()
        {
            if (!playHurt || damageable.IsDead) return; // the breaking hit gets the break sound
            int v = Random.Range(0, hurtVariants);
            if (hurtVariants > 1 && v == lastVariant) v = (v + 1) % hurtVariants;
            lastVariant = v;
            SoundManager.PlayImpact(hurtSound + v, damageable.Center, hurtVolume);
        }

        void OnBroken(Vector3 hitDirection)
        {
            if (playBreak) SoundManager.PlayImpact(breakSound, damageable.Center, breakVolume);
        }

        void OnDeflected(Vector3 point)
        {
            if (playDeflect) SoundManager.PlayImpact(deflectSound, point, deflectVolume);
        }

        /// <summary>
        /// Gives every breakable rock pile in the scene (a <see cref="Damageable"/> without sounds of its own, named
        /// Rubble / Rock / Boulder or built from rock meshes) stone hit and crumble sounds. Called on scene load.
        /// </summary>
        public static void AddRockSounds(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var d in root.GetComponentsInChildren<Damageable>(true))
                {
                    if (d.GetComponent<DamageableSounds>() != null || !IsRock(d.transform)) continue;
                    var s = d.gameObject.AddComponent<DamageableSounds>();
                    s.playHurt = true;
                    s.hurtSound = ImpactSound.RockHit1;
                    s.hurtVariants = 3;
                    s.breakSound = ImpactSound.RockBreak;
                }
        }

        static bool IsRock(Transform t)
        {
            if (RockName(t.name)) return true;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                if (r.transform != t && RockName(r.name)) return true;
            return false;
        }

        static bool RockName(string name)
        {
            string n = name.ToLowerInvariant();
            return n.Contains("rubble") || n.Contains("rock") || n.Contains("boulder");
        }
    }
}
