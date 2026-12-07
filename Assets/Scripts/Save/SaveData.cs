using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CoopGame
{
    /// <summary>What an autosave was made at (see <see cref="GameSave"/>).</summary>
    public enum SaveKind
    {
        /// <summary>An act's start scene has loaded (and it has no opening cutscene: that one's save stands for the act start).</summary>
        ActStart,
        /// <summary>A cutscene is starting; loading plays it again.</summary>
        Cutscene,
        /// <summary>A combat arena has been won.</summary>
        Arena,
        /// <summary>A boss fight has been won.</summary>
        Boss,
    }

    /// <summary>One in-scene NetworkObject of the level as it was when the game was saved.</summary>
    [Serializable]
    public class SavedObject
    {
        /// <summary>NetworkObject.PrefabIdHash (GlobalObjectIdHash of the in-scene object).</summary>
        public uint id;
        /// <summary>Gone since the level loaded (killed, broken, collected): removed when loading.</summary>
        public bool gone;
        public bool moved;
        public Vector3 position;
        public Quaternion rotation;
        public List<SavedVariable> vars = new();
    }

    /// <summary>The value of one NetworkVariable of an in-scene object.</summary>
    [Serializable]
    public class SavedVariable
    {
        /// <summary>"ComponentType#n.field".</summary>
        public string key;
        public string data; // base64 of NetworkVariableBase.WriteField
    }

    /// <summary>
    /// The one save of the game ("the latest"), written by the host as JSON to
    /// <c>Application.persistentDataPath/coop_save.json</c>. The host makes it and sends the other player the same save
    /// (their copy, <see cref="SwapPlayers"/>), so either of them can host and continue later. In a party only the host
    /// can pick "KONTYNUUJ", and the game continues from the host's save.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;
        static readonly Regex ActScene = new(@"^A(\d+)_Start$");

        public int version = CurrentVersion;
        public string scene;
        public int act;
        public SaveKind kind;
        /// <summary>Kind Cutscene: the cutscene's key ("Scene/id"), played again after loading.</summary>
        public string cutscene;
        /// <summary>Arena / boss name, for the menu.</summary>
        public string label;
        public string savedAt;
        /// <summary>The host's server time when saved (time stamps in the objects' variables are moved by it).</summary>
        public double serverTime;

        public List<string> finishedCutscenes = new();
        public int teamBolts;
        public int weaponMask;

        /// <summary>Where the players stood (slot 0 = host, 1 = the other player); none at an act start (spawn points).</summary>
        public bool[] hasPose = new bool[2];
        public Vector3[] positions = new Vector3[2];
        public float[] yaws = new float[2];

        /// <summary>False at an act start: the level is as it loads.</summary>
        public bool hasWorld;
        public List<SavedObject> objects = new();

        /// <summary>Act number of an act start scene ("A2_Start" -> 2), else 0 (no saves there, e.g. the test scene).</summary>
        public static int ActOf(string sceneName)
        {
            var m = ActScene.Match(sceneName ?? "");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        /// <summary>The same place as <paramref name="other"/> (same scene, same kind, same cutscene / arena).</summary>
        public string CheckpointKey => $"{scene}|{kind}|{cutscene}|{label}";

        /// <summary>For the title screen: "Akt 2 · Początek aktu" ...</summary>
        public string Describe()
        {
            string what = kind switch
            {
                SaveKind.ActStart => L10n.Get("save.actStart"),
                SaveKind.Cutscene => string.IsNullOrEmpty(label) ? L10n.Get("save.cutscene") : label,
                SaveKind.Arena => L10n.Get("save.arena"),
                SaveKind.Boss => L10n.Get("save.boss"),
                _ => "",
            };
            return L10n.Format("save.describe", act, what);
        }

        // ---------- File ----------

        public static string FilePath => Path.Combine(Application.persistentDataPath, "coop_save.json");

        public static bool Exists => File.Exists(FilePath);

        /// <summary>The save on this machine, or null (none, unreadable or from an unknown version).</summary>
        public static SaveData Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (data == null || data.version != CurrentVersion || string.IsNullOrEmpty(data.scene)) return null;
                if (!Application.CanStreamedLevelBeLoaded(data.scene)) return null;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveData] Can't read the save: {e.Message}");
                return null;
            }
        }

        /// <summary>The other player's copy: their pose becomes slot 0, because they host when they load it.</summary>
        public void SwapPlayers()
        {
            (hasPose[0], hasPose[1]) = (hasPose[1], hasPose[0]);
            (positions[0], positions[1]) = (positions[1], positions[0]);
            (yaws[0], yaws[1]) = (yaws[1], yaws[0]);
        }

        public static byte[] Zip(string text)
        {
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, System.IO.Compression.CompressionLevel.Optimal))
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(text);
                gzip.Write(bytes, 0, bytes.Length);
            }
            return output.ToArray();
        }

        public static string Unzip(byte[] zipped)
        {
            using var gzip = new GZipStream(new MemoryStream(zipped), CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, System.Text.Encoding.UTF8);
            return reader.ReadToEnd();
        }

        /// <summary>Write it (a temporary file first, so a crash never leaves half a save).</summary>
        public void Write()
        {
            try
            {
                string path = FilePath, temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(this));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveData] Can't write the save: {e.Message}");
            }
        }
    }
}
