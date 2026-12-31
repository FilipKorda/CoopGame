using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame
{
    /// <summary>
    /// The game's one sound player, made by itself before the first scene and kept across scenes (DontDestroyOnLoad):
    /// - music: the clip of each scene from <see cref="SoundLibrary"/> (Resources/SoundLibrary), cross-faded when a
    ///   scene with another clip loads (single loads only, additive ones keep the music); the same clip goes on playing;
    /// - UI sounds (<see cref="PlayUi"/>), 2D effects (<see cref="PlayEffect"/>), 3D effects at a point
    ///   (<see cref="PlayAt"/>, weapon hits: <see cref="PlayImpact"/>) and voice lines (<see cref="PlayVoice"/>).
    /// The volumes are the settings' sliders (<see cref="GameSettings.Music"/>, Effects, Voice; "Dźwięk" off silences
    /// the AudioListener). They are saved in PlayerPrefs and taken up at once when a slider moves (GameSettings.Changed),
    /// so they hold in every scene.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        const int PoolSize = 24;

        SoundLibrary library;
        readonly AudioSource[] music = new AudioSource[2];
        int current; // music[current] is the one fading in / playing
        float[] fade = { 0f, 0f };
        AudioSource ui, effects, voice;
        readonly List<AudioSource> pool = new List<AudioSource>();
        int poolNext;
        float musicVolume, effectsVolume, voiceVolume;
        float lastUi = -10f, lastHover = -10f, lastTick = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("SoundManager");
            DontDestroyOnLoad(go);
            go.AddComponent<SoundManager>();
        }

        static SoundManager Get()
        {
            if (Instance == null && Application.isPlaying) Boot();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            library = Resources.Load<SoundLibrary>("SoundLibrary");
            for (int i = 0; i < 2; i++) music[i] = NewSource("Music " + (i + 1), true);
            ui = NewSource("UI", false);
            effects = NewSource("Effects 2D", false);
            voice = NewSource("Voice", false);
            ReadVolumes();
            GameSettings.Changed += ReadVolumes;
            SceneManager.sceneLoaded += OnSceneLoaded;
            gameObject.AddComponent<AmbientSound>();
        }

        void Start()
        {
            if (music[current].clip == null) OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            GameSettings.Changed -= ReadVolumes;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }

        AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            return s;
        }

        void ReadVolumes()
        {
            musicVolume = GameSettings.Music;
            effectsVolume = GameSettings.Effects;
            voiceVolume = GameSettings.Voice;
            voice.volume = voiceVolume;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && library != null) PlayMusic(library.MusicFor(scene.name));
            DamageableSounds.AddRockSounds(scene);
        }

        void Update()
        {
            float gain = library != null ? library.musicGain : 0.7f;
            float speed = library != null && library.crossFade > 0.01f ? 1f / library.crossFade : 100f;
            for (int i = 0; i < 2; i++)
            {
                var s = music[i];
                float target = i == current && s.clip != null ? 1f : 0f;
                fade[i] = Mathf.MoveTowards(fade[i], target, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * speed); // a long load frame does not skip the fade
                s.volume = fade[i] * fade[i] * musicVolume * gain;
                if (fade[i] <= 0f && i != current && s.isPlaying) s.Stop();
            }
        }

        // ---------- music ----------

        /// <summary>Cross-fades to this clip (null = fade out). The clip that already plays goes on.</summary>
        public static void PlayMusic(AudioClip clip)
        {
            var m = Get();
            if (m == null) return;
            var now = m.music[m.current];
            if (clip != null && now.clip == clip && now.isPlaying) return;
            if (clip == null) { m.current = 1 - m.current; m.music[m.current].clip = null; return; }
            m.current = 1 - m.current;
            var next = m.music[m.current];
            next.clip = clip;
            next.time = 0f;
            m.fade[m.current] = 0f;
            next.Play();
        }

        public static void StopMusic() => PlayMusic(null);

        /// <summary>The clip that plays now (null = none).</summary>
        public static AudioClip CurrentMusic => Instance != null ? Instance.music[Instance.current].clip : null;

        // ---------- effects ----------

        /// <summary>A sound of the menus / UI, at the Effects volume.</summary>
        public static void PlayUi(UiSound sound)
        {
            var m = Get();
            if (m == null || m.library == null) return;
            float now = Time.unscaledTime;
            switch (sound)
            {
                // the hover of a sign that lights up because it was just pressed / a tab switched is not heard
                case UiSound.Hover: if (now - m.lastUi < 0.25f || now - m.lastHover < 0.05f) return; m.lastHover = now; break;
                case UiSound.Tick: if (now - m.lastTick < 0.06f) return; m.lastTick = now; break;
                default: m.lastUi = now; break;
            }
            var u = m.library.Ui(sound);
            if (u == null || u.clip == null) return;
            m.ui.pitch = 1f + Random.Range(-u.pitchJitter, u.pitchJitter);
            m.ui.PlayOneShot(u.clip, u.volume * m.library.uiGain * m.effectsVolume);
        }

        /// <summary>A 2D effect (not placed in the world), at the Effects volume.</summary>
        public static void PlayEffect(AudioClip clip, float volume = 1f)
        {
            var m = Get();
            if (m == null || clip == null) return;
            m.effects.PlayOneShot(clip, volume * m.effectsVolume);
        }

        /// <summary>A 3D effect heard from this point, at the Effects volume (pooled sources).</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float maxDistance = 40f, float pitch = 1f)
        {
            var m = Get();
            if (m == null || clip == null) return;
            AudioSource s = null;
            for (int k = 0; k < m.pool.Count && s == null; k++)
            {
                var c = m.pool[(m.poolNext + k) % m.pool.Count];
                if (!c.isPlaying) s = c;
            }
            if (s == null && m.pool.Count < PoolSize)
            {
                s = m.NewSource("Effect 3D", false);
                s.ignoreListenerPause = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.dopplerLevel = 0f;
                m.pool.Add(s);
            }
            if (s == null) s = m.pool[m.poolNext]; // all busy: the oldest one
            m.poolNext = (m.pool.IndexOf(s) + 1) % m.pool.Count;
            s.transform.position = position;
            s.maxDistance = maxDistance;
            s.minDistance = Mathf.Min(2f, maxDistance * 0.25f);
            s.clip = clip;
            s.volume = volume * m.effectsVolume;
            s.pitch = pitch;
            s.Play();
        }

        readonly float[] lastImpact = new float[512];   // one slot per ImpactSound (291 now): more than that and two sounds share a 25 ms limit

        /// <summary>A library sound was just played by <see cref="PlayImpact"/> (sound, where): for tests and debugging.</summary>
        public static event System.Action<ImpactSound, Vector3> Played;

        /// <summary>The Effects slider (0..1) as the manager holds it.</summary>
        public static float EffectsVolume => Instance != null ? Instance.effectsVolume : GameSettings.Effects;

        /// <summary>A library sound's clip, its volume (with the library's impact gain) and range, for sources kept
        /// elsewhere (<see cref="SoundLoop"/>). False if the library has no clip for it.</summary>
        public static bool TryGetImpact(ImpactSound sound, out AudioClip clip, out float volume, out float maxDistance)
        {
            var m = Get();
            var c = m != null && m.library != null ? m.library.Impact(sound) : null;
            clip = c?.clip;
            volume = c != null ? c.volume * m.library.impactGain : 0f;
            maxDistance = c != null ? c.maxDistance : 40f;
            return clip != null;
        }

        /// <summary>A weapon / projectile hit heard from <paramref name="position"/> (library clip, volume, range, pitch jitter;
        /// the same sound twice in 25 ms plays once). Local: call it on every client where the hit shows.</summary>
        public static void PlayImpact(ImpactSound sound, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            var m = Get();
            if (m == null || m.library == null) return;
            var c = m.library.Impact(sound);
            if (c == null || c.clip == null) return;
            int i = (int)sound % m.lastImpact.Length;
            float now = Time.unscaledTime;
            if (now - m.lastImpact[i] < 0.025f && m.lastImpact[i] > 0f) return;
            m.lastImpact[i] = now;
            Played?.Invoke(sound, position);
            PlayAt(c.clip, position, c.volume * m.library.impactGain * volume, c.maxDistance, pitch * (1f + Random.Range(-c.pitchJitter, c.pitchJitter)));
        }

        /// <summary>A voice line (2D), at the Voice volume.</summary>
        public static void PlayVoice(AudioClip clip, float volume = 1f)
        {
            var m = Get();
            if (m == null || clip == null) return;
            m.voice.PlayOneShot(clip, volume);
        }

    }
}
