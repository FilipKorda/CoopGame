using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CoopGame
{
    /// <summary>
    /// Player settings of the game, kept in PlayerPrefs ("CoopGame.*"), set in the title screen's settings panel
    /// (<see cref="MenuSettings3D"/>) and read by the game: sound on/off (AudioListener), music / effects / voice volume,
    /// mouse and gamepad look sensitivity and inverted Y (ThirdPersonCameraRig), language, and graphics:
    /// V-Sync, FPS limit, a quality preset (Niska / Średnia / Wysoka / Ultra, "Własna" once a detail is changed) over
    /// shadows, anti-aliasing and render scale, and post-processing. Resolution and full screen Unity keeps itself.
    /// <see cref="Apply"/> runs after the first scene loads.
    /// Shadows (quality) and render scale are set on the active URP asset; in the editor its values are put back when
    /// Play ends, so the project's asset does not change. Shadows off, anti-aliasing and post-processing are set on every
    /// game camera before it renders (a camera that had shadows / post-processing off keeps them off).
    /// </summary>
    public static class GameSettings
    {
        const string P = "CoopGame.";

        /// <summary>Raised after any setting changes.</summary>
        public static event Action Changed;

        public static readonly string[] LanguageCodes = { "pl", "en" };
        /// <summary>Each language in its own words (not translated).</summary>
        public static readonly string[] LanguageNames = { "Polski", "English" };

        public static bool SoundOn { get => GetBool("SoundOn", true); set { SetBool("SoundOn", value); Apply(); } }
        public static float Music { get => Get("Music", 0.8f); set => Set("Music", value); }
        public static float Effects { get => Get("Effects", 0.8f); set => Set("Effects", value); }
        public static float Voice { get => Get("Voice", 1f); set => Set("Voice", value); }

        /// <summary>0..1, 0.5 = the camera's own speed.</summary>
        public static float MouseSensitivity { get => Get("MouseSensitivity", 0.5f); set => Set("MouseSensitivity", value); }
        public static float PadSensitivity { get => Get("PadSensitivity", 0.5f); set => Set("PadSensitivity", value); }
        public static bool InvertY { get => GetBool("InvertY", false); set => SetBool("InvertY", value); }

        /// <summary>Language code ("pl", "en"); <see cref="L10n"/> turns it into LocalizationSettings.SelectedLocale.</summary>
        public static string Language
        {
            get => PlayerPrefs.GetString(P + "Language", "pl");
            set { PlayerPrefs.SetString(P + "Language", value); Changed?.Invoke(); }
        }

        // ---------- graphics ----------

        public static bool VSync { get => GetBool("VSync", true); set { SetBool("VSync", value); Apply(); } }

        public static readonly int[] FpsLimits = { 0, 30, 60, 120, 144, 240 };
        /// <summary>Index into <see cref="FpsLimits"/> (0 = no limit). Works with V-Sync off.</summary>
        public static int FpsLimit { get => GetIndex("FpsLimit", 0, FpsLimits.Length); set { SetInt("FpsLimit", value); Apply(); } }

        /// <summary>String Table UI keys of the presets (Niska / Średnia / Wysoka / Ultra / Własna).</summary>
        public static readonly string[] QualityKeys = { "settings.quality.low", "settings.quality.medium", "settings.quality.high", "settings.quality.ultra", "settings.quality.custom" };
        public const int CustomQuality = 4;
        /// <summary>Preset: setting it (0..3) sets shadows, anti-aliasing and render scale; changing one of those makes it 4 ("Własna").</summary>
        public static int Quality
        {
            get => GetIndex("Quality", 2, QualityKeys.Length);
            set
            {
                if (value >= 0 && value < CustomQuality)
                {
                    var (shadows, aa, scale) = Presets[value];
                    PlayerPrefs.SetInt(P + "Shadows", shadows);
                    PlayerPrefs.SetInt(P + "AntiAliasing", aa);
                    PlayerPrefs.SetInt(P + "RenderScale", scale);
                }
                SetInt("Quality", value);
                Apply();
            }
        }

        // shadows, anti-aliasing, render scale of Niska / Średnia / Wysoka / Ultra
        static readonly (int, int, int)[] Presets = { (1, 0, 2), (2, 1, 3), (3, 2, 4), (4, 3, 4) };

        /// <summary>String Table UI keys (Wył. / Niskie / Średnie / Wysokie / Ultra).</summary>
        public static readonly string[] ShadowKeys = { "settings.off", "settings.shadows.low", "settings.shadows.medium", "settings.shadows.high", "settings.shadows.ultra" };
        public static int Shadows { get => GetIndex("Shadows", 3, ShadowKeys.Length); set => SetDetail("Shadows", value); }

        /// <summary>Shown names; index 0 (off) is shown as String Table UI "settings.off" (Wył.).</summary>
        public static readonly string[] AntiAliasingNames = { "Off", "FXAA", "SMAA", "SMAA+" };
        public static int AntiAliasing { get => GetIndex("AntiAliasing", 2, AntiAliasingNames.Length); set => SetDetail("AntiAliasing", value); }

        public static readonly float[] RenderScales = { 0.5f, 0.67f, 0.75f, 0.85f, 1f };
        public static int RenderScale { get => GetIndex("RenderScale", 4, RenderScales.Length); set => SetDetail("RenderScale", value); }

        public static bool PostProcessing { get => GetBool("PostProcessing", true); set { SetBool("PostProcessing", value); Apply(); } }

        /// <summary>Look speed factor for a 0..1 sensitivity: 0.3x .. 1x (middle) .. 2.5x.</summary>
        public static float LookFactor(float sensitivity) => sensitivity <= 0.5f
            ? Mathf.Lerp(0.3f, 1f, sensitivity * 2f)
            : Mathf.Lerp(1f, 2.5f, (sensitivity - 0.5f) * 2f);

        public static void Save() => PlayerPrefs.Save();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Apply()
        {
            AudioListener.volume = SoundOn ? 1f : 0f;
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            int fps = FpsLimits[FpsLimit];
            Application.targetFrameRate = !VSync && fps > 0 ? fps : -1;
            ApplyPipeline();
            if (!hooked)
            {
                hooked = true;
                RenderPipelineManager.beginCameraRendering += OnBeginCamera;
                Application.quitting += RestorePipeline;
            }
        }

        // ---------- URP asset (shadow quality, render scale) ----------

        struct AssetDefaults { public float scale, distance; public int resolution, cascades; }
        static readonly Dictionary<UniversalRenderPipelineAsset, AssetDefaults> assetDefaults = new Dictionary<UniversalRenderPipelineAsset, AssetDefaults>();
        static bool hooked;

        static void ApplyPipeline()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)) return;
            if (!assetDefaults.TryGetValue(asset, out var d))
            {
                d = new AssetDefaults { scale = asset.renderScale, distance = asset.shadowDistance, resolution = asset.mainLightShadowmapResolution, cascades = asset.shadowCascadeCount };
                assetDefaults[asset] = d;
            }
            asset.renderScale = d.scale * RenderScales[RenderScale];
            switch (Shadows)
            {
                case 1: SetShadows(asset, 1024, Mathf.Min(d.distance, 30f), 1); break;
                case 2: SetShadows(asset, 2048, Mathf.Min(d.distance, 40f), 2); break;
                case 4: SetShadows(asset, 4096, Mathf.Max(d.distance, 80f), 4); break;
                default: SetShadows(asset, d.resolution, d.distance, d.cascades); break; // Wysokie = the project's own; Wył. = cameras
            }
        }

        static void SetShadows(UniversalRenderPipelineAsset asset, int resolution, float distance, int cascades)
        {
            asset.mainLightShadowmapResolution = resolution;
            asset.shadowDistance = distance;
            asset.shadowCascadeCount = cascades;
        }

        /// <summary>Puts the URP assets' own values back (in the editor this keeps the project's assets unchanged).</summary>
        static void RestorePipeline()
        {
            foreach (var pair in assetDefaults)
            {
                if (pair.Key == null) continue;
                pair.Key.renderScale = pair.Value.scale;
                SetShadows(pair.Key, pair.Value.resolution, pair.Value.distance, pair.Value.cascades);
            }
            assetDefaults.Clear();
        }

        // ---------- cameras (shadows off, anti-aliasing, post-processing) ----------

        struct CameraDefaults { public bool shadows, post; }
        static readonly Dictionary<int, CameraDefaults> cameraDefaults = new Dictionary<int, CameraDefaults>();

        static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            // The hook outlives Play Mode in the editor (no domain reload on exit): never touch edit-mode cameras,
            // otherwise the Game view keeps writing the cached play values back over the scene's own settings.
            if (!Application.isPlaying) { cameraDefaults.Clear(); return; }
            if (camera.cameraType != CameraType.Game || !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)) return;
            int id = camera.GetInstanceID();
            if (!cameraDefaults.TryGetValue(id, out var d))
            {
                d = new CameraDefaults { shadows = data.renderShadows, post = data.renderPostProcessing };
                cameraDefaults[id] = d;
            }
            data.renderShadows = d.shadows && Shadows > 0;
            data.renderPostProcessing = d.post && PostProcessing;
            if (data.renderType == CameraRenderType.Base)
            {
                int aa = AntiAliasing;
                data.antialiasing = aa == 0 ? AntialiasingMode.None : aa == 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = aa == 3 ? AntialiasingQuality.High : AntialiasingQuality.Medium;
            }
        }

        // ---------- PlayerPrefs ----------

        static void SetDetail(string key, int value)
        {
            PlayerPrefs.SetInt(P + key, value);
            PlayerPrefs.SetInt(P + "Quality", MatchingPreset());
            Changed?.Invoke();
            Apply();
        }

        static int MatchingPreset()
        {
            for (int i = 0; i < Presets.Length; i++)
                if (Presets[i] == (Shadows, AntiAliasing, RenderScale)) return i;
            return CustomQuality;
        }

        static float Get(string key, float def) => PlayerPrefs.GetFloat(P + key, def);
        static void Set(string key, float v) { PlayerPrefs.SetFloat(P + key, Mathf.Clamp01(v)); Changed?.Invoke(); }
        static bool GetBool(string key, bool def) => PlayerPrefs.GetInt(P + key, def ? 1 : 0) != 0;
        static void SetBool(string key, bool v) { PlayerPrefs.SetInt(P + key, v ? 1 : 0); Changed?.Invoke(); }
        static int GetIndex(string key, int def, int count) => Mathf.Clamp(PlayerPrefs.GetInt(P + key, def), 0, count - 1);
        static void SetInt(string key, int v) { PlayerPrefs.SetInt(P + key, v); Changed?.Invoke(); }
    }
}
