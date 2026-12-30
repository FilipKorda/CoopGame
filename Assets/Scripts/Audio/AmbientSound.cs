using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame
{
    /// <summary>
    /// The background sound of each scene, mixed by where the listener is. Made by <see cref="SoundManager"/>, local
    /// on every machine, nothing in the scenes.
    /// - Beds: 2D loops (wind, sea, cave, ship's hull, town murmur, machinery, room tone) whose levels follow the
    ///   surroundings, measured a few times a second around the AudioListener: how covered it is (rays up: roof,
    ///   cave), how much open sea is around (rays down on a ring: nothing or under y 0.4 = sea), how high it is,
    ///   and whether the local player is under water.
    /// - Spots: sounds now and then at a random point around the listener (birds, gulls, drips, creaks, clanks,
    ///   steam, chains, pigeons, a far bell, pebbles), each with its own gap and how likely it is right here.
    /// What a scene has: <see cref="ProfileFor"/>, by the scene's name (MainMenu, A1..A8, Game; Bootstrap = none).
    /// All under the Effects volume.
    /// </summary>
    public class AmbientSound : MonoBehaviour
    {
        const float Gain = 1.1f;
        const float SampleEvery = 0.3f;
        const float SeaLevel = 0.4f;

        struct Env
        {
            public float cover;    // 0 open sky .. 1 roof / rock over the listener
            public float sea;      // 0 inland .. 1 open sea all around
            public float height;   // metres above the sea
            public float under;    // 1 = the local player is under water
        }

        class Bed
        {
            public ImpactSound sound;
            public Func<Env, float> level;
        }

        class Spot
        {
            public ImpactSound first;
            public int variants = 1;
            public float minGap, maxGap;
            public Func<Env, float> chance = _ => 1f;
            public float minDistance = 8f, maxDistance = 25f, minHeight = 1f, maxHeight = 6f;
            public float next;
        }

        class Profile
        {
            public string name;
            public Bed[] beds = new Bed[0];
            public Spot[] spots = new Spot[0];
            public bool needsSea;
        }

        class Playing
        {
            public ImpactSound sound;
            public AudioSource source;
            public float clipVolume, shown;
            public Func<Env, float> level; // null = fading out
        }

        readonly List<Playing> playing = new List<Playing>();
        Profile profile;
        string profileScene;
        Env env, target;
        float nextSample;
        AudioListener listener;
        float nextListenerLookup;
        PlayerMovement localMovement;
        readonly System.Random rng = new System.Random();
        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---------- what each scene sounds like ----------

        static Bed B(ImpactSound s, Func<Env, float> level) => new Bed { sound = s, level = level };
        static float Open(Env e) => 1f - e.cover;
        static float Dry(Env e) => 1f - 0.85f * e.under;
        static float Windy(Env e) => 1f + 0.6f * Mathf.Clamp01((e.height - 20f) / 40f);

        static Spot Birds(float minGap, float maxGap, float chance) => new Spot
        {
            first = ImpactSound.AmbBird1, variants = 3, minGap = minGap, maxGap = maxGap,
            chance = e => chance * Open(e) * (1f - 0.6f * e.sea) * (1f - e.under),
            minDistance = 12f, maxDistance = 35f, minHeight = 4f, maxHeight = 12f
        };

        static Spot Gulls(float minGap, float maxGap) => new Spot
        {
            first = ImpactSound.AmbGull, minGap = minGap, maxGap = maxGap,
            chance = e => e.sea * Open(e) * (1f - e.under),
            minDistance = 25f, maxDistance = 55f, minHeight = 10f, maxHeight = 25f
        };

        static Spot Creaks(float minGap, float maxGap, Func<Env, float> chance, float near, float far) => new Spot
        {
            first = ImpactSound.AmbCreak1, variants = 2, minGap = minGap, maxGap = maxGap, chance = chance,
            minDistance = near, maxDistance = far, minHeight = 0.5f, maxHeight = 3f
        };

        static Spot Drips(float minGap, float maxGap, Func<Env, float> chance) => new Spot
        {
            first = ImpactSound.AmbDrip1, variants = 2, minGap = minGap, maxGap = maxGap, chance = chance,
            minDistance = 4f, maxDistance = 18f, minHeight = 2f, maxHeight = 6f
        };

        static Spot Far(ImpactSound s, float minGap, float maxGap, float near, float far, Func<Env, float> chance = null) => new Spot
        {
            first = s, minGap = minGap, maxGap = maxGap, chance = chance ?? (_ => 1f),
            minDistance = near, maxDistance = far, minHeight = 1f, maxHeight = 8f
        };

        static Profile Island(string name) => new Profile
        {
            name = name, needsSea = true,
            beds = new[]
            {
                B(ImpactSound.AmbWindLoop, e => 0.55f * Open(e) * Windy(e) * Dry(e)),
                B(ImpactSound.AmbSeaLoop, e => e.sea * (1f - 0.6f * e.cover)),
                B(ImpactSound.AmbRoomLoop, e => 0.7f * e.cover),
            },
            spots = new[]
            {
                Birds(3f, 9f, 1f),
                Gulls(8f, 20f),
                Creaks(15f, 30f, e => e.cover, 4f, 10f),
            }
        };

        static Profile ProfileFor(string scene)
        {
            if (scene.StartsWith("MainMenu"))
                return new Profile
                {
                    name = "menu",
                    beds = new[] { B(ImpactSound.AmbWindLoop, _ => 0.35f) },
                    spots = new[] { Birds(8f, 16f, 1f) }
                };
            if (scene.StartsWith("A1"))
                return new Profile
                {
                    name = "treasure house",
                    beds = new[]
                    {
                        B(ImpactSound.AmbRoomLoop, e => 0.5f + 0.3f * e.cover),
                        B(ImpactSound.AmbWindLoop, e => 0.4f * Open(e)),
                    },
                    spots = new[]
                    {
                        Creaks(12f, 25f, _ => 1f, 5f, 15f),
                        Far(ImpactSound.AmbMetalClank, 20f, 40f, 15f, 30f, e => e.cover),
                        Birds(10f, 20f, 0.6f),
                    }
                };
            if (scene.StartsWith("A2") || scene.StartsWith("A4") || scene.StartsWith("A8")) return Island(scene);
            if (scene.StartsWith("A3"))
                return new Profile
                {
                    name = "cave",
                    beds = new[]
                    {
                        B(ImpactSound.AmbCaveLoop, e => 0.6f + 0.25f * e.cover),
                        B(ImpactSound.AmbWindLoop, e => 0.35f * Open(e)),
                    },
                    spots = new[]
                    {
                        Drips(2f, 6f, e => 0.3f + 0.7f * e.cover),
                        Far(ImpactSound.AmbPebbles, 15f, 35f, 10f, 25f),
                        Creaks(25f, 45f, _ => 0.5f, 10f, 25f),
                    }
                };
            if (scene.StartsWith("A5"))
                return new Profile
                {
                    name = "ship", needsSea = true,
                    beds = new[]
                    {
                        B(ImpactSound.AmbSeaLoop, e => Mathf.Max(0.35f, e.sea) * (1f - 0.5f * e.cover)),
                        B(ImpactSound.AmbHullLoop, e => 0.2f + 0.6f * e.cover),
                        B(ImpactSound.AmbWindLoop, e => 0.6f * Open(e) * Windy(e) * Dry(e)),
                    },
                    spots = new[]
                    {
                        Creaks(4f, 10f, _ => 1f, 3f, 10f),
                        Gulls(10f, 25f),
                    }
                };
            if (scene.StartsWith("A6"))
                return new Profile
                {
                    name = "city",
                    beds = new[]
                    {
                        B(ImpactSound.AmbCityLoop, e => 0.8f * (1f - 0.6f * e.cover)),
                        B(ImpactSound.AmbRoomLoop, e => 0.6f * e.cover),
                        B(ImpactSound.AmbWindLoop, e => 0.25f * Open(e) * Windy(e)),
                    },
                    spots = new[]
                    {
                        new Spot { first = ImpactSound.AmbPigeon, minGap = 6f, maxGap = 15f, chance = Open,
                                   minDistance = 6f, maxDistance = 20f, minHeight = 1f, maxHeight = 6f },
                        Far(ImpactSound.AmbBell, 45f, 90f, 60f, 90f, e => 0.3f + 0.7f * Open(e)),
                        Birds(10f, 25f, 0.4f),
                    }
                };
            if (scene.StartsWith("A7"))
                return new Profile
                {
                    name = "machine cave",
                    beds = new[]
                    {
                        B(ImpactSound.AmbCaveLoop, _ => 0.7f),
                        B(ImpactSound.AmbMachineLoop, _ => 0.75f),
                    },
                    spots = new[]
                    {
                        Drips(4f, 9f, _ => 1f),
                        Far(ImpactSound.AmbMetalClank, 8f, 18f, 12f, 30f),
                        Far(ImpactSound.AmbSteamHiss, 10f, 22f, 8f, 20f),
                        Far(ImpactSound.AmbChainRattle, 12f, 25f, 8f, 25f),
                    }
                };
            if (scene.StartsWith("Game")) return Island(scene);
            return new Profile { name = "none" };
        }

        // ---------- running ----------

        void Update()
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene != profileScene) SetProfile(scene);

            if (Time.unscaledTime >= nextListenerLookup || listener == null || !listener.isActiveAndEnabled)
            {
                nextListenerLookup = Time.unscaledTime + 1f;
                listener = FindAnyObjectByType<AudioListener>();
                localMovement = PlayerHealth.Local != null ? PlayerHealth.Local.GetComponent<PlayerMovement>() : null;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (listener != null && Time.unscaledTime >= nextSample)
            {
                nextSample = Time.unscaledTime + SampleEvery;
                Measure(listener.transform.position);
            }
            float k = 1f - Mathf.Exp(-1.5f * dt);
            env.cover += (target.cover - env.cover) * k;
            env.sea += (target.sea - env.sea) * k;
            env.height += (target.height - env.height) * k;
            env.under += (target.under - env.under) * (1f - Mathf.Exp(-6f * dt));

            float effects = SoundManager.EffectsVolume * Gain;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                var p = playing[i];
                float want = p.level != null && listener != null ? Mathf.Clamp01(p.level(env)) : 0f;
                want *= 1f - 0.7f * env.under; // under water the own underwater loop takes over
                p.shown = Mathf.MoveTowards(p.shown, want, dt * 0.5f);
                p.source.volume = p.shown * p.clipVolume * effects;
                if (p.shown > 0.001f && !p.source.isPlaying) p.source.Play();
                if (p.shown <= 0.001f && p.level == null)
                {
                    Destroy(p.source.gameObject);
                    playing.RemoveAt(i);
                }
                else if (p.shown <= 0.001f && p.source.isPlaying) p.source.Pause();
            }

            if (profile != null && listener != null && Time.timeScale > 0f)
                foreach (var s in profile.spots)
                {
                    if (Time.unscaledTime < s.next) continue;
                    s.next = Time.unscaledTime + Rand(s.minGap, s.maxGap);
                    if ((float)rng.NextDouble() > Mathf.Clamp01(s.chance(env))) continue;
                    float angle = Rand(0f, Mathf.PI * 2f);
                    var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float dist = Rand(s.minDistance, s.maxDistance);
                    Vector3 at = listener.transform.position + new Vector3(dir.x, 0f, dir.y) * dist
                                 + Vector3.up * Rand(s.minHeight, s.maxHeight);
                    SoundManager.PlayImpact(s.first + rng.Next(s.variants), at);
                }
        }

        void SetProfile(string scene)
        {
            profileScene = scene;
            profile = ProfileFor(scene);
            foreach (var p in playing) p.level = null;
            foreach (var b in profile.beds)
            {
                var p = playing.Find(x => x.sound == b.sound);
                if (p == null)
                {
                    if (!SoundManager.TryGetImpact(b.sound, out var clip, out float volume, out _)) continue;
                    var go = new GameObject("Ambience " + b.sound);
                    go.transform.SetParent(transform, false);
                    var src = go.AddComponent<AudioSource>();
                    src.clip = clip;
                    src.loop = true;
                    src.playOnAwake = false;
                    src.spatialBlend = 0f;
                    src.volume = 0f;
                    src.time = Rand(0f, clip.length * 0.95f);
                    p = new Playing { sound = b.sound, source = src, clipVolume = volume };
                    playing.Add(p);
                }
                p.level = b.level;
            }
            float now = Time.unscaledTime;
            foreach (var s in profile.spots) s.next = now + Rand(1f, s.maxGap);
            nextSample = 0f;
            target = new Env { height = 10f };
        }

        // Straight up (a roof, the rock over a cave: most of it), and four tilted ones that only count close by (walls
        // and overhangs around, not a hill in the distance).
        static readonly Vector3[] TiltRays =
        {
            Quaternion.Euler(45f, 0f, 0f) * Vector3.up, Quaternion.Euler(-45f, 0f, 0f) * Vector3.up,
            Quaternion.Euler(0f, 0f, 45f) * Vector3.up, Quaternion.Euler(0f, 0f, -45f) * Vector3.up,
        };

        void Measure(Vector3 p)
        {
            float cover = Physics.Raycast(p, Vector3.up, 40f, ~0, QueryTriggerInteraction.Ignore) ? 0.6f : 0f;
            foreach (var d in TiltRays)
                if (Physics.Raycast(p, d, 15f, ~0, QueryTriggerInteraction.Ignore)) cover += 0.1f;
            target.cover = cover;
            target.height = p.y - SeaLevel;
            target.under = localMovement != null && localMovement.SwimStateForVisuals == PlayerMovement.SwimMode.Underwater ? 1f : 0f;

            if (profile != null && profile.needsSea)
            {
                int sea = 0;
                const int Points = 12;
                for (int i = 0; i < Points; i++)
                {
                    float a = i * Mathf.PI * 2f / Points;
                    float r = i % 2 == 0 ? 18f : 40f;
                    var from = new Vector3(p.x + Mathf.Cos(a) * r, Mathf.Max(p.y, 0f) + 60f, p.z + Mathf.Sin(a) * r);
                    if (!Physics.Raycast(from, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y < SeaLevel)
                        sea++;
                }
                float s = Mathf.SmoothStep(0f, 1f, sea / (float)Points * 1.3f);
                target.sea = s * Mathf.Clamp01(1f - (target.height - 15f) / 60f);
            }
            else target.sea = 0f;
        }

        /// <summary>For tests: the scene profile, the surroundings and each bed's level.</summary>
        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(profile != null ? profile.name : "-").Append(" cover=").Append(env.cover.ToString("F2"))
              .Append(" sea=").Append(env.sea.ToString("F2")).Append(" h=").Append(env.height.ToString("F0"))
              .Append(" under=").Append(env.under.ToString("F1"));
            foreach (var p in playing)
                sb.Append(" | ").Append(p.sound.ToString().Replace("Amb", "").Replace("Loop", ""))
                  .Append('=').Append(p.source.volume.ToString("F2")).Append(p.level == null ? "(out)" : "");
            return sb.ToString();
        }
    }
}
