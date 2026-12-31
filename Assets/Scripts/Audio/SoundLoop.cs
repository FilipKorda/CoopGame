using UnityEngine;

namespace CoopGame
{
    /// <summary>
    /// A looping 3D library sound (<see cref="ImpactSound"/>) kept on a transform, for things that sound as long as
    /// they move or strain (a sliding bridge, a block being dragged). <see cref="Set"/> each frame with how strong it
    /// is (0..1): the volume eases there (and the pitch a little with it), at the Effects slider; silent loops pause.
    /// Local to each machine.
    /// </summary>
    public class SoundLoop
    {
        readonly AudioSource source;
        readonly float baseVolume;
        float level;

        /// <summary>Multiplies the pitch <see cref="Set"/> gives (a loop's own variation, e.g. a ray's sweep).</summary>
        public float PitchScale = 1f;

        public SoundLoop(Transform parent, ImpactSound sound)
        {
            if (!SoundManager.TryGetImpact(sound, out var clip, out baseVolume, out float maxDistance)) return;
            var go = new GameObject("Sound Loop " + sound);
            go.transform.SetParent(parent, false);
            source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.maxDistance = maxDistance;
            source.minDistance = Mathf.Min(2f, maxDistance * 0.25f);
            source.dopplerLevel = 0f;
            source.volume = 0f;
            source.time = Random.value * clip.length; // two of them never phase together
        }

        /// <param name="amount">0 silent .. 1 full.</param>
        /// <param name="pitchSpread">How much the pitch rises from silent to full (0.3 = 0.85 .. 1.15).</param>
        /// <param name="response">How fast the volume follows, per second.</param>
        public void Set(float amount, float pitchSpread = 0.3f, float response = 8f)
        {
            if (source == null) return;
            level = Mathf.MoveTowards(level, Mathf.Clamp01(amount), response * Time.deltaTime);
            source.volume = level * baseVolume * SoundManager.EffectsVolume;
            source.pitch = PitchScale * (1f + pitchSpread * (level - 0.5f));
            if (level > 0.001f && !source.isPlaying) source.Play();
            else if (level <= 0.001f && source.isPlaying) source.Pause();
        }

        public float Level => level;
    }
}
