using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopGame
{
    /// <summary>Where the players stand after a save is loaded (see <see cref="GameSave"/>).</summary>
    public struct SavePoses : INetworkSerializable, IEquatable<SavePoses>
    {
        public int Serial;
        public FixedString128Bytes Scene;
        public bool Has0, Has1;
        public Vector3 Pos0, Pos1;
        public float Yaw0, Yaw1;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Serial);
            s.SerializeValue(ref Scene);
            s.SerializeValue(ref Has0);
            s.SerializeValue(ref Has1);
            s.SerializeValue(ref Pos0);
            s.SerializeValue(ref Pos1);
            s.SerializeValue(ref Yaw0);
            s.SerializeValue(ref Yaw1);
        }

        public bool Equals(SavePoses o) => Serial == o.Serial && Scene.Equals(o.Scene) && Has0 == o.Has0 && Has1 == o.Has1
            && Pos0 == o.Pos0 && Pos1 == o.Pos1 && Yaw0.Equals(o.Yaw0) && Yaw1.Equals(o.Yaw1);
    }

    /// <summary>
    /// Autosave and "KONTYNUUJ" (continue). Lives on the game session object, next to <see cref="CutsceneSystem"/>.
    /// The host saves (one file, the latest, see <see cref="SaveData"/>; the other player gets the same file) in act scenes ("A{n}_Start") at fixed points:
    /// <list type="bullet">
    /// <item>the start of an act (the level has loaded; if the act opens with a cutscene, that cutscene's save is the act-start save, so there are never two saves in a row of the same moment);</item>
    /// <item>the start of every cutscene (loading plays it again);</item>
    /// <item>a combat arena won, a boss fight won.</item>
    /// </list>
    /// A save holds the level, the finished cutscenes, the team's bolts and weapons, where the players stood, and the
    /// level's in-scene network objects: which of them are gone (killed, broken), where the movable ones are, and the values
    /// of their NetworkVariables (doors, levers, puzzles, arenas...; time stamps are moved to the new game's clock).
    /// Loading (<see cref="PendingLoad"/>, set by the title screen before the host starts) puts all of that back
    /// on the server as the level loads, so both players get it, and moves the players to where they stood.
    /// </summary>
    public class GameSave : NetworkBehaviour
    {
        public static GameSave Instance { get; private set; }

        /// <summary>Host, set by the title screen's "KONTYNUUJ" before the game starts: the save to continue.</summary>
        public static SaveData PendingLoad;

        // Label of the save made as an act's opening cutscene starts (it stands for the act start).
        const string OpeningLabel = "początek aktu";

        /// <summary>The save the host is restoring right now (null otherwise).</summary>
        public static SaveData Restoring => Instance != null ? Instance.loading : null;

        [Tooltip("\"Gra zapisana\" stays this long in the corner.")]
        [SerializeField] float noticeTime = 2.5f;

        readonly NetworkVariable<bool> restoring = new();
        readonly NetworkVariable<SavePoses> poses = new();

        // Server
        SaveData loading;
        string lastKey;
        readonly HashSet<uint> levelIds = new(); // in-scene objects the current level had when it loaded
        Scene level;
        bool captureQueued;
        SaveKind queuedKind;
        string queuedCutscene, queuedLabel;
        Scene queuedScene;

        // Every machine
        int appliedPoses;
        float poseWaitSince = -1f;
        float noticeAt = -100f;
        GUIStyle noticeStyle, blackStyle;

        double Now => NetworkManager.ServerTime.Time;

        void Awake() => Instance = this;

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (!IsServer) return;
            NetworkManager.SceneManager.OnLoadComplete += OnLoadComplete;
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            CutsceneSystem.ServerCutsceneRequested += OnCutsceneRequested;

            if (PendingLoad != null)
            {
                loading = PendingLoad;
                PendingLoad = null;
                lastKey = loading.CheckpointKey;
                restoring.Value = true;
                RestoreSession(loading);
                Debug.Log($"[GameSave] Loading {loading.scene} ({loading.Describe()}, {loading.savedAt}).");
            }
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer) return;
            if (NetworkManager != null && NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadComplete -= OnLoadComplete;
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
            }
            CutsceneSystem.ServerCutsceneRequested -= OnCutsceneRequested;
        }

        // ---------- Save points (server) ----------

        /// <summary>
        /// Server: autosave now (at the end of this frame, after everything this frame does). Several requests in one
        /// frame make one save, the most telling one (cutscene, boss, arena, act start). Ignored outside act scenes
        /// and while a save is being loaded.
        /// </summary>
        public static void ServerRequest(SaveKind kind, Scene scene, string cutsceneKey = null, string label = null)
        {
            var save = Instance;
            if (save == null || !save.IsSpawned || !save.IsServer || save.loading != null) return;
            if (SaveData.ActOf(scene.name) == 0) return;
            if (save.captureQueued && Priority(kind) < Priority(save.queuedKind)) return;
            save.queuedKind = kind;
            save.queuedCutscene = cutsceneKey;
            save.queuedLabel = label;
            save.queuedScene = scene;
            if (!save.captureQueued)
            {
                save.captureQueued = true;
                save.StartCoroutine(save.CaptureAtEndOfFrame());
            }
        }

        static int Priority(SaveKind kind) => kind switch { SaveKind.Cutscene => 3, SaveKind.Boss => 2, SaveKind.Arena => 1, _ => 0 };

        void OnCutsceneRequested(Cutscene cutscene)
        {
            if (cutscene == null) return;
            // The act's opening cutscene stands for the act start.
            string label = cutscene.StartsWithScene ? OpeningLabel : cutscene.Id;
            ServerRequest(SaveKind.Cutscene, cutscene.gameObject.scene, cutscene.Key.ToString(), label);
        }

        // Server, every level load: remember the level's in-scene objects (to tell later which are gone); a save being loaded is put back.
        void OnLoadComplete(ulong clientId, string sceneName, LoadSceneMode mode)
        {
            if (clientId != NetworkManager.LocalClientId) return;
            level = SceneManager.GetSceneByName(sceneName);
            levelIds.Clear();
            foreach (var no in NetworkManager.SpawnManager.SpawnedObjectsList)
                if (no != null && no.InScenePlaced && no.gameObject.scene == level) levelIds.Add(no.PrefabIdHash);

            if (loading == null) return;
            if (sceneName != loading.scene)
            {
                Debug.LogWarning($"[GameSave] '{sceneName}' loaded instead of the save's '{loading.scene}'; nothing restored.");
                loading = null;
                restoring.Value = false;
                return;
            }
            if (loading.hasWorld) ApplyWorld(loading, level);
            if (loading.hasPose[0] || loading.hasPose[1])
            {
                var p = new SavePoses { Serial = poses.Value.Serial + 1, Has0 = loading.hasPose[0], Has1 = loading.hasPose[1] };
                p.Scene.CopyFromTruncated(sceneName);
                p.Pos0 = loading.positions[0]; p.Yaw0 = loading.yaws[0];
                p.Pos1 = loading.positions[1]; p.Yaw1 = loading.yaws[1];
                poses.Value = p;
            }
        }

        void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (loading != null)
            {
                if (sceneName == loading.scene) StartCoroutine(FinishLoad(loading));
                return;
            }
            var scene = SceneManager.GetSceneByName(sceneName);
            if (SaveData.ActOf(sceneName) == 0 || HasOpeningCutscene(scene)) return;
            ServerRequest(SaveKind.ActStart, scene);
        }

        // An opening cutscene still to come: its own save is the act-start save.
        static bool HasOpeningCutscene(Scene scene)
        {
            var system = CutsceneSystem.Instance;
            foreach (var cutscene in Cutscene.All)
                if (cutscene.StartsWithScene && cutscene.isActiveAndEnabled && cutscene.gameObject.scene == scene && (system == null || !system.HasFinished(cutscene)))
                    return true;
            return false;
        }

        IEnumerator CaptureAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            captureQueued = false;
            if (!IsSpawned || loading != null || !queuedScene.IsValid() || !queuedScene.isLoaded) yield break;
            var data = Capture(queuedKind, queuedScene, queuedCutscene, queuedLabel);
            if (data.CheckpointKey == lastKey) yield break; // the same moment again (a cutscene played again after loading...)
            data.Write();
            lastKey = data.CheckpointKey;
            Debug.Log($"[GameSave] Saved: {data.Describe()} ({data.scene}, {data.objects.Count} objects) -> {SaveData.FilePath}");
            SendCopyToGuest(data);
            SavedRpc();
        }

        // ---------- The other player's copy ----------
        // The other player gets the same save on their own machine (zipped, in pieces under the transport's payload limit),
        // so either player can later host and continue it.

        const int ChunkSize = 4000;
        int copySerial;
        readonly Dictionary<int, byte[][]> copyParts = new(); // client: pieces received per save

        void SendCopyToGuest(SaveData data)
        {
            if (NetworkManager.ConnectedClientsIds.Count < 2) return;
            byte[] zipped;
            try { zipped = SaveData.Zip(JsonUtility.ToJson(data)); }
            catch (Exception e) { Debug.LogWarning($"[GameSave] Can't pack the copy: {e.Message}"); return; }
            int count = Mathf.Max(1, (zipped.Length + ChunkSize - 1) / ChunkSize);
            copySerial++;
            for (int i = 0; i < count; i++)
            {
                var part = new byte[Mathf.Min(ChunkSize, zipped.Length - i * ChunkSize)];
                Array.Copy(zipped, i * ChunkSize, part, 0, part.Length);
                SaveCopyRpc(copySerial, i, count, part);
            }
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        void SaveCopyRpc(int serial, int index, int count, byte[] part)
        {
            if (!copyParts.TryGetValue(serial, out var parts) || parts.Length != count) copyParts[serial] = parts = new byte[count][];
            if (index < 0 || index >= count) return;
            parts[index] = part;
            if (parts.Any(p => p == null)) return;
            copyParts.Remove(serial);
            try
            {
                var data = JsonUtility.FromJson<SaveData>(SaveData.Unzip(parts.SelectMany(p => p).ToArray()));
                if (data == null || string.IsNullOrEmpty(data.scene)) return;
                // Both players on one computer (testing): the host's file is this very save already.
                if (SaveData.Load() is { } mine && mine.CheckpointKey == data.CheckpointKey && mine.serverTime.Equals(data.serverTime))
                {
                    Debug.Log($"[GameSave] Copy of the host's save received ({data.Describe()}); this computer has it already.");
                    return;
                }
                data.SwapPlayers(); // slot 0 is whoever hosts when it is loaded: this player
                data.Write();
                Debug.Log($"[GameSave] Copy of the host's save: {data.Describe()} -> {SaveData.FilePath}");
            }
            catch (Exception e) { Debug.LogWarning($"[GameSave] Can't keep the host's save: {e.Message}"); }
        }

        SaveData Capture(SaveKind kind, Scene scene, string cutsceneKey, string label)
        {
            var data = new SaveData
            {
                scene = scene.name,
                act = SaveData.ActOf(scene.name),
                kind = kind,
                cutscene = cutsceneKey ?? "",
                label = label ?? "",
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                serverTime = Now,
            };
            if (CutsceneSystem.Instance != null) data.finishedCutscenes = CutsceneSystem.Instance.FinishedKeys.ToList();
            if (PickupSystem.Instance != null) data.teamBolts = PickupSystem.Instance.TeamBolts;
            data.weaponMask = PlayerWeapons.ServerTeamMask(NetworkManager);
            foreach (var player in PlayerHealth.All)
            {
                if (player == null || !player.IsSpawned) continue;
                if (player.TryGetComponent(out PlayerWeapons weapons)) data.weaponMask |= weapons.PickedUpMask;
                // The act starts on its spawn points (an opening cutscene starts before the players have even arrived).
                if (kind == SaveKind.ActStart || (kind == SaveKind.Cutscene && label == OpeningLabel)) continue;
                int slot = player.OwnerClientId == NetworkManager.ServerClientId ? 0 : 1;
                data.hasPose[slot] = true;
                data.positions[slot] = player.transform.position;
                data.yaws[slot] = player.transform.eulerAngles.y;
            }
            if (kind != SaveKind.ActStart && scene == level)
            {
                data.hasWorld = true;
                CaptureWorld(data, scene);
            }
            return data;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void SavedRpc() => noticeAt = Time.unscaledTime;

        // ---------- Loading (server) ----------

        void RestoreSession(SaveData data)
        {
            if (CutsceneSystem.Instance != null) CutsceneSystem.Instance.ServerRestoreFinished(data.finishedCutscenes);
            if (PickupSystem.Instance != null) PickupSystem.Instance.ServerSetBolts(data.teamBolts);
            PlayerWeapons.ServerRestoreTeam(NetworkManager, (ushort)data.weaponMask);
        }

        IEnumerator FinishLoad(SaveData data)
        {
            // The players exist now (the title screen's party gets its player objects once the level has loaded).
            PlayerWeapons.ServerRestoreTeam(NetworkManager, (ushort)data.weaponMask);
            yield return new WaitForSecondsRealtime(0.6f);
            if (data.kind == SaveKind.Cutscene && !string.IsNullOrEmpty(data.cutscene))
            {
                var key = new FixedString128Bytes();
                key.CopyFromTruncated(data.cutscene);
                var cutscene = Cutscene.Find(key);
                var system = CutsceneSystem.Instance;
                // An opening cutscene starts by itself (it isn't in the finished list).
                if (cutscene != null && system != null && !system.IsBusy && !system.HasFinished(cutscene)) system.ServerPlay(cutscene);
                else if (cutscene == null) Debug.LogWarning($"[GameSave] Cutscene '{data.cutscene}' of the save isn't in the level.");
            }
            yield return new WaitForSecondsRealtime(0.4f);
            if (loading == data) loading = null;
            restoring.Value = false;
            Debug.Log($"[GameSave] Loaded {data.scene} ({data.Describe()}).");
        }

        // ---------- Level objects ----------

        // NetworkVariable<T> fields of a behaviour type (base types included), in a fixed order.
        static readonly Dictionary<Type, FieldInfo[]> s_Fields = new();
        static readonly Dictionary<Type, (MethodInfo write, MethodInfo read)> s_Methods = new();

        static FieldInfo[] VariableFields(Type type)
        {
            if (s_Fields.TryGetValue(type, out var found)) return found;
            var list = new List<FieldInfo>();
            for (var t = type; t != null && t != typeof(NetworkBehaviour); t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var ft = f.FieldType;
                    if (!ft.IsGenericType || ft.GetGenericTypeDefinition() != typeof(NetworkVariable<>)) continue;
                    var value = ft.GetGenericArguments()[0];
                    // Values only; ulongs are client / object ids, which belong to one game.
                    if (!value.IsValueType || value == typeof(ulong)) continue;
                    list.Add(f);
                }
            list.Sort((a, b) => string.CompareOrdinal(a.DeclaringType.Name + "." + a.Name, b.DeclaringType.Name + "." + b.Name));
            return s_Fields[type] = list.ToArray();
        }

        static (MethodInfo write, MethodInfo read) Methods(Type valueType)
        {
            if (s_Methods.TryGetValue(valueType, out var m)) return m;
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            m = (typeof(GameSave).GetMethod(nameof(WriteVar), flags).MakeGenericMethod(valueType),
                 typeof(GameSave).GetMethod(nameof(ReadVar), flags).MakeGenericMethod(valueType));
            return s_Methods[valueType] = m;
        }

        static string WriteVar<T>(NetworkVariable<T> variable)
        {
            using var writer = new FastBufferWriter(64, Allocator.Temp, 1 << 16);
            T value = variable.Value;
            NetworkVariableSerialization<T>.Write(writer, ref value);
            return Convert.ToBase64String(writer.ToArray());
        }

        static void ReadVar<T>(NetworkVariable<T> variable, string data, double shift)
        {
            using var reader = new FastBufferReader(Convert.FromBase64String(data), Allocator.Temp);
            T value = default;
            NetworkVariableSerialization<T>.Read(reader, ref value);
            // A time stamp (server time): keep how long ago / ahead it was, on the new game's clock.
            // 0 and below are "never" in this project's scripts; a moment long ago becomes just after the start.
            if (value is double time && time > 0.0)
                value = (T)(object)Math.Max(0.001, time + shift);
            variable.Value = value; // marks it dirty (sent to everyone) and raises OnValueChanged, as a change in play would
        }

        // The behaviours of one object (not those of a nested NetworkObject), each with its key prefix "Type#n.".
        static IEnumerable<(NetworkBehaviour behaviour, string prefix)> Behaviours(NetworkObject no)
        {
            var count = new Dictionary<Type, int>();
            foreach (var nb in no.GetComponentsInChildren<NetworkBehaviour>(true))
            {
                if (nb.GetComponentInParent<NetworkObject>(true) != no || nb is NetworkTransform) continue;
                var type = nb.GetType();
                count.TryGetValue(type, out int n);
                count[type] = n + 1;
                yield return (nb, $"{type.Name}#{n}.");
            }
        }

        static bool IsEnemy(NetworkObject no) => no.GetComponent<EnemyController>() != null;

        void CaptureWorld(SaveData data, Scene scene)
        {
            var present = new HashSet<uint>();
            foreach (var no in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (no == null || !no.InScenePlaced || no.gameObject.scene != scene) continue;
                present.Add(no.PrefabIdHash);
                var saved = new SavedObject { id = no.PrefabIdHash };
                // Enemies come back on their posts at full health; only whether they're gone counts.
                if (!IsEnemy(no))
                {
                    var nt = no.GetComponent<NetworkTransform>();
                    if (nt != null && nt.CanCommitToTransform)
                    {
                        saved.moved = true;
                        saved.position = nt.InLocalSpace ? no.transform.localPosition : no.transform.position;
                        saved.rotation = nt.InLocalSpace ? no.transform.localRotation : no.transform.rotation;
                    }
                    foreach (var (nb, prefix) in Behaviours(no))
                        foreach (var field in VariableFields(nb.GetType()))
                        {
                            try
                            {
                                var variable = field.GetValue(nb);
                                var (write, _) = Methods(field.FieldType.GetGenericArguments()[0]);
                                saved.vars.Add(new SavedVariable { key = prefix + field.Name, data = (string)write.Invoke(null, new[] { variable }) });
                            }
                            catch (Exception e) { Debug.LogWarning($"[GameSave] {no.name}: can't save {prefix}{field.Name}: {e.InnerException?.Message ?? e.Message}", no); }
                        }
                }
                data.objects.Add(saved);
            }
            // Gone since the level loaded: killed, broken, collected. (Objects new in the scene since an older save stay.)
            foreach (uint id in levelIds)
                if (!present.Contains(id)) data.objects.Add(new SavedObject { id = id, moved = false, vars = null, position = Vector3.zero, rotation = Quaternion.identity, gone = true });
        }

        void ApplyWorld(SaveData data, Scene scene)
        {
            var byId = new Dictionary<uint, SavedObject>();
            foreach (var o in data.objects) byId[o.id] = o;
            double shift = Now - data.serverTime;
            var remove = new List<NetworkObject>();
            int restored = 0;
            foreach (var no in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (no == null || !no.InScenePlaced || no.gameObject.scene != scene) continue;
                if (!byId.TryGetValue(no.PrefabIdHash, out var saved)) continue; // new in the scene since that save
                if (saved.gone) { remove.Add(no); continue; }
                if (saved.moved && no.TryGetComponent(out NetworkTransform nt) && nt.CanCommitToTransform)
                {
                    try { nt.Teleport(saved.position, saved.rotation, no.transform.localScale); }
                    catch (Exception e) { Debug.LogWarning($"[GameSave] {no.name}: can't move it back: {e.Message}", no); }
                    if (no.TryGetComponent(out Rigidbody body) && !body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
                }
                if (saved.vars == null || saved.vars.Count == 0) continue;
                var values = new Dictionary<string, string>();
                foreach (var v in saved.vars) values[v.key] = v.data;
                foreach (var (nb, prefix) in Behaviours(no))
                    foreach (var field in VariableFields(nb.GetType()))
                    {
                        if (!values.TryGetValue(prefix + field.Name, out var value)) continue;
                        try
                        {
                            var (_, read) = Methods(field.FieldType.GetGenericArguments()[0]);
                            read.Invoke(null, new object[] { field.GetValue(nb), value, shift });
                        }
                        catch (Exception e) { Debug.LogWarning($"[GameSave] {no.name}: can't restore {prefix}{field.Name}: {e.InnerException?.Message ?? e.Message}", no); }
                    }
                restored++;
            }
            foreach (var no in remove)
                if (no != null && no.IsSpawned) no.Despawn(true);
            Debug.Log($"[GameSave] World of {scene.name}: {restored} objects restored, {remove.Count} removed.");
        }

        // ---------- Every machine ----------

        void Update()
        {
            if (!IsSpawned) return;
            ApplyPoses();
        }

        // After loading: this machine's player goes to where it stood (and comes back there after a team wipe).
        void ApplyPoses()
        {
            var p = poses.Value;
            if (p.Serial == 0 || p.Serial == appliedPoses) { poseWaitSince = -1f; return; }
            if (poseWaitSince < 0f) poseWaitSince = Time.unscaledTime;
            if (Time.unscaledTime - poseWaitSince > 20f) { appliedPoses = p.Serial; return; } // never got there
            var active = SceneManager.GetActiveScene();
            if (active.name != p.Scene.ToString() || PlayerSpawnPoints.Instance == null) return;
            var player = PlayerHealth.Local;
            if (player == null || !player.TryGetComponent(out PlayerMovement movement) || !movement.InLevel) return;

            var points = new Transform[2];
            for (int slot = 0; slot < 2; slot++)
            {
                bool has = slot == 0 ? p.Has0 : p.Has1;
                Vector3 pos = slot == 0 ? p.Pos0 : p.Pos1;
                float yaw = slot == 0 ? p.Yaw0 : p.Yaw1;
                if (!has)
                {
                    // The other player wasn't there when it was saved: next to the one who was.
                    bool other = slot == 0 ? p.Has1 : p.Has0;
                    if (!other) continue;
                    yaw = slot == 0 ? p.Yaw1 : p.Yaw0;
                    pos = (slot == 0 ? p.Pos1 : p.Pos0) + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (slot == 0 ? -1.5f : 1.5f);
                }
                var go = new GameObject($"Save Checkpoint P{slot + 1}");
                SceneManager.MoveGameObjectToScene(go, active); // goes away with the level
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                points[slot] = go.transform;
            }
            PlayerSpawnPoints.SetCheckpoint(points);
            movement.Respawn();
            appliedPoses = p.Serial;
        }

        void OnGUI()
        {
            // Black while the host puts the save back and this player isn't where it stood yet.
            bool waitingPose = poses.Value.Serial != 0 && poses.Value.Serial != appliedPoses && poseWaitSince >= 0f;
            if (restoring.Value || waitingPose)
            {
                GUI.depth = -900;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                blackStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                blackStyle.fontSize = Mathf.Max(20, Screen.height / 30);
                GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "Wczytywanie zapisu...", blackStyle);
                return;
            }

            float t = Time.unscaledTime - noticeAt;
            if (t < 0f || t > noticeTime) return;
            float alpha = Mathf.Clamp01(Mathf.Min(t / 0.25f, (noticeTime - t) / 0.5f));
            noticeStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight, fontStyle = FontStyle.Bold };
            noticeStyle.fontSize = Mathf.Max(14, Screen.height / 46);
            float m = Screen.height * 0.03f;
            var rect = new Rect(0f, 0f, Screen.width - m, Screen.height - m * 2.2f);
            const string dot = "";
            GUI.color = new Color(0f, 0f, 0f, 0.75f * alpha);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), dot + "Gra zapisana", noticeStyle);
            GUI.color = new Color(1f, 0.85f, 0.35f, alpha);
            GUI.Label(rect, dot + "Gra zapisana", noticeStyle);
            GUI.color = Color.white;
        }
    }
}
