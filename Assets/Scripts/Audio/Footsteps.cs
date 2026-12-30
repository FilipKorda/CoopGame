using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame
{
    /// <summary>
    /// Everyone's footsteps: players and cutscene stand-ins (<see cref="PlayerCubeRig"/>), enemies
    /// (<see cref="EnemyModelAnimator"/>) and NPCs (<see cref="NpcProceduralGait"/>), called when a foot comes down or the figure lands, in
    /// the sound of what they walk on. What that is, in this order:
    /// a <see cref="FootstepSurface"/> on the thing or above it;
    /// the island's painted meshes (vertex colours: green = grass, sand / shore colours = sand);
    /// the thing's materials, then its own and its parents' names (keywords: steel, plank, cobble, rock...);
    /// grey paint = rock; for hidden gameplay colliders the smallest visible mesh there;
    /// else the scene's default (A2/A4 grass, A5 wood, A6 concrete, the rest stone). The city's stone is concrete.
    /// Every client plays them for everyone (3D, at the foot); an enemy's volume and pitch are on its animator.
    /// </summary>
    public static class Footsteps
    {
        static readonly RaycastHit[] hits = new RaycastHit[8];
        // a whole collider's sound, once known
        static readonly Dictionary<int, FootSurface> byCollider = new Dictionary<int, FootSurface>();
        // what the visible meshes say for a hidden collider, per 2 m cell of it
        static readonly Dictionary<(int, int, int, int), FootSurface> byCell = new Dictionary<(int, int, int, int), FootSurface>();
        static readonly Dictionary<int, Painted> painted = new Dictionary<int, Painted>();
        static readonly Dictionary<int, VisibleGrid> grids = new Dictionary<int, VisibleGrid>();
        static int lastVariant = -1;
        // Steps further than this from the listener aren't heard (the clips fade out by 20-22 m): with crowds of NPCs
        // they would only take the shared 3D sources from sounds that matter.
        const float Audible = 23f;
        static AudioListener listener;
        static float listenerLookedAt = -10f;

        class Painted { public Color32[] colours; public int[] triangles; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            Clear();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => Clear();
        static void OnSceneUnloaded(Scene s) => Clear();

        static void Clear()
        {
            byCollider.Clear(); byCell.Clear(); painted.Clear(); grids.Clear();
        }

        /// <summary>A step of <paramref name="player"/> (a player or an enemy: its own colliders are skipped) at <paramref name="foot"/> (on the ground under it).</summary>
        public static void Step(Transform player, Vector3 foot, float volume, float pitch = 1f)
        {
            if (player == null || !InEarshot(foot)) return;
            if (!TryGround(player, foot, out RaycastHit hit)) return;
            FootSurface surface = SurfaceAt(hit);
            int variant = Random.Range(0, 3);
            if (variant == lastVariant) variant = (variant + 1 + Random.Range(0, 2)) % 3;
            lastVariant = variant;
            SoundManager.PlayImpact((ImpactSound)((int)ImpactSound.FootGrass1 + (int)surface * 3 + variant), hit.point, volume, pitch);
        }

        static bool InEarshot(Vector3 p)
        {
            if ((listener == null || !listener.isActiveAndEnabled) && Time.unscaledTime - listenerLookedAt > 1f)
            {
                listenerLookedAt = Time.unscaledTime;
                listener = Object.FindAnyObjectByType<AudioListener>();
            }
            return listener == null || !listener.isActiveAndEnabled || (listener.transform.position - p).sqrMagnitude < Audible * Audible;
        }

        /// <summary>The surface under a point (for tests and tools).</summary>
        public static bool TrySurfaceAt(Vector3 point, out FootSurface surface, Transform ignore = null)
        {
            surface = FootSurface.Stone;
            if (!TryGround(ignore, point, out RaycastHit hit)) return false;
            surface = SurfaceAt(hit);
            return true;
        }

        static bool TryGround(Transform player, Vector3 foot, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(foot + Vector3.up * 0.5f, Vector3.down, hits, 1.3f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || (player != null && c.transform.IsChildOf(player))) continue;
                if (hits[i].distance < nearest) { nearest = hits[i].distance; best = hits[i]; }
            }
            return nearest < float.MaxValue;
        }

        static FootSurface SurfaceAt(RaycastHit hit)
        {
            Collider c = hit.collider;
            Scene scene = c.gameObject.scene;
            var over = c.GetComponentInParent<FootstepSurface>();
            if (over != null) return over.surface;
            int id = c.GetInstanceID();
            if (byCollider.TryGetValue(id, out FootSurface known)) return known;

            // The island is one material, painted: the paint says grass or sand (a painted crate or deck still sounds
            // of wood: a made thing's name beats the paint).
            bool rock = false;
            var r = c.GetComponent<Renderer>();
            FootSurface? paint = c is MeshCollider mc && (r == null || IslandPainted(r)) ? FromPaint(mc.sharedMesh, hit, out rock) : null;
            bool shown = r != null && r.enabled;
            FootSurface? named = FromNames(c);
            if (paint.HasValue && named != FootSurface.Metal && named != FootSurface.Wood) return paint.Value;

            FootSurface? found = shown ? FromMaterials(r) : null;
            if (!found.HasValue) found = named;
            if (found.HasValue) return byCollider[id] = ForScene(found.Value, scene);
            if (rock) return ForScene(FootSurface.Stone, scene);

            // A hidden gameplay collider (greybox, the ship's box): what is seen there.
            if (!shown)
            {
                Vector3 p = hit.point;
                var key = (id, Mathf.FloorToInt(p.x / 2f), Mathf.FloorToInt(p.y / 2f), Mathf.FloorToInt(p.z / 2f));
                if (!byCell.TryGetValue(key, out FootSurface seen))
                    seen = byCell[key] = ForScene(FromVisible(scene, p) ?? Default(scene), scene);
                return seen;
            }
            return byCollider[id] = ForScene(Default(scene), scene);
        }

        // The city's stone floors are concrete.
        static FootSurface ForScene(FootSurface s, Scene scene) =>
            s == FootSurface.Stone && scene.name.StartsWith("A6") ? FootSurface.Concrete : s;

        static FootSurface Default(Scene scene)
        {
            string n = scene.name;
            if (n.StartsWith("A2") || n.StartsWith("A4")) return FootSurface.Grass;
            if (n.StartsWith("A5")) return FootSurface.Wood;
            if (n.StartsWith("A6") || n == "Game") return FootSurface.Concrete;
            return FootSurface.Stone;
        }

        // ---------------- vertex colours ----------------

        // only the island's painted material (props have their own colours, a brown mushroom isn't sand)
        static bool IslandPainted(Renderer r)
        {
            foreach (var m in r.sharedMaterials)
                if (m != null && m.name.StartsWith("Island_")) return true;
            return false;
        }

        static FootSurface? FromPaint(Mesh mesh, RaycastHit hit, out bool rock)
        {
            rock = false;
            if (mesh == null || hit.triangleIndex < 0) return null;
            int mid = mesh.GetInstanceID();
            if (!painted.TryGetValue(mid, out Painted p))
            {
                p = null;
                if (mesh.isReadable)
                {
                    var colours = mesh.colors32;
                    if (colours != null && colours.Length == mesh.vertexCount && colours.Length > 0)
                        p = new Painted { colours = colours, triangles = mesh.triangles };
                }
                painted[mid] = p;
            }
            int t = hit.triangleIndex * 3;
            if (p == null || t + 2 >= p.triangles.Length) return null;
            Vector3 w = hit.barycentricCoordinate;
            float rr = 0f, gg = 0f, bb = 0f;
            for (int k = 0; k < 3; k++)
            {
                Color32 c = p.colours[p.triangles[t + k]];
                rr += c.r * w[k]; gg += c.g * w[k]; bb += c.b * w[k];
            }
            // in steps of 32 (the island's palette)
            rr /= 32f; gg /= 32f; bb /= 32f;
            if (gg - Mathf.Max(rr, bb) >= 0.7f) return FootSurface.Grass;           // grass, meadows, mountain tops
            if (bb - rr >= 0.7f && gg >= rr) return FootSurface.Sand;                // shore, sea floor
            if (rr - bb >= 1.7f && rr >= gg) return FootSurface.Sand;                // beach, dunes
            rock = true;                                                            // grey and dark: rock, caves
            return null;
        }

        // ---------------- materials and names ----------------

        static readonly (FootSurface surface, string[] words)[] keywords =
        {
            (FootSurface.Metal, new[] { "steel", "metal", "iron", "grate", "grating", "tether", "mechanism", "turbine", "glass",
                "chain", "cable", "gear", "pipe", "hatch", "rail", "vent", "antenna", "antena", "satellite", "comms", "padbase", "elevator", "brass", "copper" }),
            (FootSurface.Wood, new[] { "wood", "wooden", "plank", "deck", "crate", "board", "dock", "pier", "hut", "shed", "boat",
                "barrel", "timber", "oak", "pine", "bridgewood" }),
            (FootSurface.Sand, new[] { "sand", "beach", "dune", "shore", "seabed" }),
            (FootSurface.Grass, new[] { "grass", "lawn", "meadow", "turf", "moss", "leaf", "leaves" }),
            (FootSurface.Concrete, new[] { "concrete", "asphalt", "pavement", "sidewalk", "road", "street", "cobble", "plaster",
                "stair", "verns", "gable", "city", "curb", "kerb" }),
            (FootSurface.Stone, new[] { "stone", "rock", "cave", "mortar", "marble", "brick", "cliff", "boulder", "slab", "granite",
                "mountain", "plateau", "column", "heavy", "tile", "pebble", "gravel" }),
        };

        static FootSurface? FromMaterials(Renderer r)
        {
            foreach (var m in r.sharedMaterials)
                if (m != null)
                {
                    var s = FromText(m.name);
                    if (s.HasValue) return s;
                }
            return null;
        }

        static FootSurface? FromNames(Collider c)
        {
            if (c is MeshCollider mc && mc.sharedMesh != null)
            {
                var s = FromText(mc.sharedMesh.name);
                if (s.HasValue) return s;
            }
            for (Transform t = c.transform; t != null; t = t.parent)
            {
                var s = FromText(t.name);
                if (s.HasValue) return s;
            }
            return null;
        }

        static readonly List<string> tokens = new List<string>();

        /// <summary>A keyword at the start of a word of the text ("CobbleFloor_3", "Ship_Surface_Steel", "Planks").</summary>
        static FootSurface? FromText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string lower = text.ToLowerInvariant();
            if (lower.Contains("pcave_solid")) return FootSurface.Metal;   // the iron cave's iron
            if (lower.Contains("healthcrate")) return FootSurface.Metal;   // steel and glass, not a wooden crate
            Split(text, tokens);
            foreach (var (surface, words) in keywords)
                foreach (var token in tokens)
                    foreach (var w in words)
                        if (token.StartsWith(w)) return surface;
            return null;
        }

        // words: split at anything but letters, and where a capital starts one (PCave -> p, cave)
        static void Split(string text, List<string> into)
        {
            into.Clear();
            int start = -1;
            for (int i = 0; i <= text.Length; i++)
            {
                char ch = i < text.Length ? text[i] : ' ';
                bool letter = char.IsLetter(ch);
                bool boundary = !letter || (start >= 0 && i > start && char.IsUpper(ch) &&
                    (char.IsLower(text[i - 1]) || (i + 1 < text.Length && char.IsLower(text[i + 1]))));
                if (boundary && start >= 0) { into.Add(text.Substring(start, i - start).ToLowerInvariant()); start = -1; }
                if (letter && start < 0) start = i;
            }
        }

        // ---------------- what is seen at a point ----------------

        const float Cell = 4f;

        class VisibleGrid
        {
            public readonly Dictionary<long, List<Renderer>> cells = new Dictionary<long, List<Renderer>>();
            public readonly List<Renderer> big = new List<Renderer>();
        }

        static long CellKey(int x, int z) => ((long)x << 32) ^ (uint)z;

        static VisibleGrid GridFor(Scene scene)
        {
            int h = scene.handle;
            if (grids.TryGetValue(h, out VisibleGrid g)) return g;
            g = grids[h] = new VisibleGrid();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.gameObject.scene != scene || !r.enabled) continue;
                Bounds b = r.bounds;
                int x0 = Mathf.FloorToInt(b.min.x / Cell), x1 = Mathf.FloorToInt(b.max.x / Cell);
                int z0 = Mathf.FloorToInt(b.min.z / Cell), z1 = Mathf.FloorToInt(b.max.z / Cell);
                if ((long)(x1 - x0 + 1) * (z1 - z0 + 1) > 256) { g.big.Add(r); continue; }
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                    {
                        long k = CellKey(x, z);
                        if (!g.cells.TryGetValue(k, out var list)) g.cells[k] = list = new List<Renderer>();
                        list.Add(r);
                    }
            }
            return g;
        }

        static readonly List<(float volume, Renderer r)> candidates = new List<(float, Renderer)>();

        // the smallest visible mesh around the point that says what it is
        static FootSurface? FromVisible(Scene scene, Vector3 p)
        {
            var g = GridFor(scene);
            candidates.Clear();
            if (g.cells.TryGetValue(CellKey(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)), out var list)) Collect(list, p);
            Collect(g.big, p);
            candidates.Sort((a, b) => a.volume.CompareTo(b.volume));
            foreach (var (_, r) in candidates)
            {
                var s = FromMaterials(r);
                if (!s.HasValue)
                    for (Transform t = r.transform; t != null && !s.HasValue; t = t.parent) s = FromText(t.name);
                if (s.HasValue) return s;
            }
            return null;
        }

        static void Collect(List<Renderer> list, Vector3 p)
        {
            foreach (var r in list)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                b.Expand(new Vector3(0.4f, 0.6f, 0.4f));
                if (!b.Contains(p)) continue;
                if (r.GetComponentInParent<PlayerMovement>() != null) continue;
                Vector3 s = r.bounds.size;
                candidates.Add((Mathf.Max(0.01f, s.x) * Mathf.Max(0.01f, s.y) * Mathf.Max(0.01f, s.z), r));
            }
        }
    }
}
