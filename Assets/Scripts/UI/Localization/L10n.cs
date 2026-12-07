using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CoopGame
{
    /// <summary>
    /// Game texts from Unity Localization (String Table <see cref="Table"/>, locales "pl" default + "en").
    /// <see cref="Get"/> returns the text of a key in the selected language (cached until the language changes),
    /// <see cref="Format"/> fills {0}, {1}... in it. <see cref="Changed"/> fires after the language changed, so code
    /// that caches a text can rebuild it. The language follows <see cref="GameSettings.Language"/> (settings menu,
    /// PlayerPrefs): at startup through <see cref="GameSettingsLocaleSelector"/>, later through GameSettings.Changed.
    /// Labels with a fixed text use the package's LocalizeStringEvent instead (wired by the editor builder).
    /// </summary>
    public static class L10n
    {
        public const string Table = "UI";

        /// <summary>Raised after the selected language changed (and the cache was cleared).</summary>
        public static event Action Changed;

        static readonly Dictionary<string, string> cache = new();
        static bool hooked;

        /// <summary>Code of the selected locale ("pl" / "en"), or the saved setting while Localization is not ready.</summary>
        public static string Code
        {
            get
            {
                var locale = SafeSelectedLocale();
                return locale != null ? locale.Identifier.Code : GameSettings.Language;
            }
        }

        /// <summary>Text of <paramref name="key"/> in the selected language; the key itself if it is missing.</summary>
        public static string Get(string key)
        {
            Hook();
            if (cache.TryGetValue(key, out var text)) return text;
            text = Lookup(key);
            cache[key] = text;
            return text;
        }

        /// <summary><see cref="Get"/> with string.Format arguments ({0}, {1}...).</summary>
        public static string Format(string key, params object[] args)
        {
            var text = Get(key);
            try { return string.Format(text, args); }
            catch (FormatException) { return text; }
        }

        /// <summary>
        /// For texts whose Polish is kept in the content itself (cutscene dialogue clips): the Polish
        /// <paramref name="source"/> in Polish (or with no key), otherwise the table's text of <paramref name="key"/>,
        /// falling back to <paramref name="source"/> when it has no translation.
        /// </summary>
        public static string Translate(string key, string source)
        {
            if (string.IsNullOrEmpty(key) || Code == SourceLanguage) return source;
            var text = Get(key);
            return text == key ? source : text;
        }

        /// <summary>Language the game's content is written in.</summary>
        public const string SourceLanguage = "pl";

        static string Lookup(string key)
        {
            try
            {
                if (LocalizationSettings.Instance == null || LocalizationSettings.StringDatabase == null) return key;
                var entry = LocalizationSettings.StringDatabase.GetTableEntry(Table, key);
                var value = entry.Entry?.Value;
                if (!string.IsNullOrEmpty(value)) return value;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[L10n] {Table}/{key}: {e.Message}");
            }
            return key;
        }

        static Locale SafeSelectedLocale()
        {
            try { return LocalizationSettings.Instance != null ? LocalizationSettings.SelectedLocale : null; }
            catch { return null; }
        }

        static void Hook()
        {
            if (hooked || !Application.isPlaying) return;
            hooked = true;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            GameSettings.Changed += ApplySetting;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Enter Play Mode without a domain reload keeps statics: start clean.
            if (hooked)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                GameSettings.Changed -= ApplySetting;
            }
            hooked = false;
            cache.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Hook();
            ApplySetting();
        }

        /// <summary>Selects the locale saved in <see cref="GameSettings.Language"/> (no-op if it already is).</summary>
        public static void ApplySetting()
        {
            if (LocalizationSettings.Instance == null) return;
            var code = GameSettings.Language;
            var current = SafeSelectedLocale();
            if (current != null && current.Identifier.Code == code) return;
            var locale = LocalizationSettings.AvailableLocales?.GetLocale(new LocaleIdentifier(code));
            if (locale != null) LocalizationSettings.SelectedLocale = locale;
        }

        static void OnLocaleChanged(Locale locale)
        {
            cache.Clear();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Startup locale selector (first in the Localization Settings' list): the language saved in the settings menu
    /// (<see cref="GameSettings.Language"/>); null lets the next selector decide.
    /// </summary>
    [Serializable]
    public class GameSettingsLocaleSelector : IStartupLocaleSelector
    {
        public Locale GetStartupLocale(ILocalesProvider availableLocales)
        {
            if (!PlayerPrefs.HasKey("CoopGame.Language")) return null;
            return availableLocales.GetLocale(new LocaleIdentifier(GameSettings.Language));
        }
    }
}
