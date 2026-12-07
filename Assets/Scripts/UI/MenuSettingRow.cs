using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// One row of the settings panel (<see cref="MenuSettings3D"/>): a label and its control, bound to one
    /// <see cref="GameSettings"/> value. Sliders show 12 segments, switches two squares (on: light, off: red),
    /// choices "&lt; value &gt;". Built by <see cref="MenuSettings3D.BuildUI"/>.
    /// </summary>
    public class MenuSettingRow : MonoBehaviour
    {
        /// <summary>Quality = the graphics preset (Niska .. Ultra). New values go at the end (the scene stores the numbers).</summary>
        public enum Setting { Music, Effects, Voice, SoundOn, MouseSensitivity, PadSensitivity, InvertY, Quality, FullScreen, VSync, Language, Resolution, FpsLimit, Shadows, AntiAliasing, RenderScale, PostProcessing }

        public Setting setting;
        public TMP_Text label;

        [Header("Slider")]
        public Slider slider;
        public Image[] segments;

        [Header("Switch")]
        public Button onButton, offButton;
        public Image onFill, offFill;

        [Header("Choice")]
        public Button prevButton, nextButton;
        public TMP_Text valueText;

        public static readonly Color SegmentOn = new Color(0.84f, 0.73f, 0.52f), SegmentOff = new Color(0.22f, 0.22f, 0.23f);
        public static readonly Color SwitchOn = new Color(0.86f, 0.86f, 0.82f), SwitchOff = new Color(0.8f, 0.13f, 0.12f);
        public static readonly Color SwitchIdle = new Color(0.2f, 0.2f, 0.21f);

        public bool IsSlider => slider != null;
        public bool IsSwitch => onButton != null;

        /// <summary>The control the keyboard / gamepad focus goes to.</summary>
        public Selectable First => slider != null ? slider : onButton != null ? onButton : (Selectable)nextButton;

        public void Bind()
        {
            // sounds: a tick as a slider moves (at the new Effects volume when that one moves), a click on the buttons
            if (slider != null) slider.onValueChanged.AddListener(v => { SetFloat(v); ShowSegments(v); SoundManager.PlayUi(UiSound.Tick); });
            if (onButton != null)
            {
                onButton.onClick.AddListener(() => { SetBool(true); Refresh(); SoundManager.PlayUi(UiSound.Click); });
                offButton.onClick.AddListener(() => { SetBool(false); Refresh(); SoundManager.PlayUi(UiSound.Click); });
            }
            if (nextButton != null)
            {
                nextButton.onClick.AddListener(() => { Step(1); Refresh(); SoundManager.PlayUi(UiSound.Click); });
                prevButton.onClick.AddListener(() => { Step(-1); Refresh(); SoundManager.PlayUi(UiSound.Click); });
            }
            Refresh();
        }

        public void Refresh()
        {
            if (slider != null)
            {
                float v = GetFloat();
                slider.SetValueWithoutNotify(v);
                ShowSegments(v);
            }
            if (onButton != null)
            {
                bool on = GetBool();
                onFill.color = on ? SwitchOn : SwitchIdle;
                offFill.color = on ? SwitchIdle : SwitchOff;
            }
            if (valueText != null) valueText.text = ChoiceText();
        }

        void ShowSegments(float v)
        {
            if (segments == null) return;
            int lit = Mathf.RoundToInt(v * segments.Length);
            for (int i = 0; i < segments.Length; i++) segments[i].color = i < lit ? SegmentOn : SegmentOff;
        }

        float GetFloat() => setting switch
        {
            Setting.Music => GameSettings.Music,
            Setting.Effects => GameSettings.Effects,
            Setting.Voice => GameSettings.Voice,
            Setting.MouseSensitivity => GameSettings.MouseSensitivity,
            Setting.PadSensitivity => GameSettings.PadSensitivity,
            _ => 0f,
        };

        void SetFloat(float v)
        {
            switch (setting)
            {
                case Setting.Music: GameSettings.Music = v; break;
                case Setting.Effects: GameSettings.Effects = v; break;
                case Setting.Voice: GameSettings.Voice = v; break;
                case Setting.MouseSensitivity: GameSettings.MouseSensitivity = v; break;
                case Setting.PadSensitivity: GameSettings.PadSensitivity = v; break;
            }
        }

        bool GetBool() => setting switch
        {
            Setting.SoundOn => GameSettings.SoundOn,
            Setting.InvertY => GameSettings.InvertY,
            Setting.FullScreen => wantFullScreen ?? Screen.fullScreen,
            Setting.VSync => GameSettings.VSync,
            Setting.PostProcessing => GameSettings.PostProcessing,
            _ => false,
        };

        bool? wantFullScreen; // Screen.fullScreen changes only on the next frame

        void SetBool(bool v)
        {
            switch (setting)
            {
                case Setting.SoundOn: GameSettings.SoundOn = v; break;
                case Setting.InvertY: GameSettings.InvertY = v; break;
                case Setting.FullScreen: wantFullScreen = v; Screen.fullScreen = v; break;
                case Setting.VSync: GameSettings.VSync = v; break;
                case Setting.PostProcessing: GameSettings.PostProcessing = v; break;
            }
        }

        void Step(int step)
        {
            switch (setting)
            {
                case Setting.Quality:
                    // "Własna" only shows (after a detail was changed); the arrows go through the presets
                    int q = GameSettings.Quality;
                    GameSettings.Quality = q == GameSettings.CustomQuality ? (step > 0 ? 0 : GameSettings.CustomQuality - 1) : Wrap(q + step, GameSettings.CustomQuality);
                    break;
                case Setting.Language:
                    int n = GameSettings.LanguageCodes.Length;
                    int i = Array.IndexOf(GameSettings.LanguageCodes, GameSettings.Language);
                    GameSettings.Language = GameSettings.LanguageCodes[Wrap((i < 0 ? 0 : i) + step, n)];
                    break;
                case Setting.FpsLimit: GameSettings.FpsLimit = Wrap(GameSettings.FpsLimit + step, GameSettings.FpsLimits.Length); break;
                case Setting.Shadows: GameSettings.Shadows = Wrap(GameSettings.Shadows + step, GameSettings.ShadowKeys.Length); break;
                case Setting.AntiAliasing: GameSettings.AntiAliasing = Wrap(GameSettings.AntiAliasing + step, GameSettings.AntiAliasingNames.Length); break;
                case Setting.RenderScale: GameSettings.RenderScale = Wrap(GameSettings.RenderScale + step, GameSettings.RenderScales.Length); break;
                case Setting.Resolution:
                    var sizes = Resolutions();
                    int r = sizes.IndexOf(CurrentResolution());
                    var size = sizes[Wrap((r < 0 ? sizes.Count - 1 : r) + step, sizes.Count)];
                    wantResolution = size;
                    Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);
                    break;
            }
        }

        static int Wrap(int i, int n) => (i % n + n) % n;

        Vector2Int? wantResolution; // Screen.width / height change only on the next frame

        Vector2Int CurrentResolution() => wantResolution ?? new Vector2Int(Screen.width, Screen.height);

        /// <summary>The screen's sizes (each width x height once, from 800 wide up), with the current one.</summary>
        List<Vector2Int> Resolutions()
        {
            var sizes = new List<Vector2Int>();
            foreach (var res in Screen.resolutions)
            {
                var s = new Vector2Int(res.width, res.height);
                if (s.x >= 800 && !sizes.Contains(s)) sizes.Add(s);
            }
            var current = CurrentResolution();
            if (!sizes.Contains(current)) sizes.Add(current);
            sizes.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return sizes;
        }

        string ChoiceText()
        {
            switch (setting)
            {
                case Setting.Quality: return L10n.Get(GameSettings.QualityKeys[GameSettings.Quality]);
                case Setting.Language:
                    int i = Array.IndexOf(GameSettings.LanguageCodes, GameSettings.Language);
                    return GameSettings.LanguageNames[i < 0 ? 0 : i];
                case Setting.FpsLimit:
                    int fps = GameSettings.FpsLimits[GameSettings.FpsLimit];
                    return fps > 0 ? fps.ToString() : L10n.Get("settings.fps.unlimited");
                case Setting.Shadows: return L10n.Get(GameSettings.ShadowKeys[GameSettings.Shadows]);
                case Setting.AntiAliasing: return GameSettings.AntiAliasing == 0 ? L10n.Get("settings.off") : GameSettings.AntiAliasingNames[GameSettings.AntiAliasing];
                case Setting.RenderScale: return Mathf.RoundToInt(GameSettings.RenderScales[GameSettings.RenderScale] * 100f) + "%";
                case Setting.Resolution:
                    var size = CurrentResolution();
                    return size.x + "×" + size.y;
            }
            return "";
        }
    }
}
