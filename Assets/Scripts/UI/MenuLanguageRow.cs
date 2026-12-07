using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// One language in the list of the "Język" tab (<see cref="MenuSettings3D"/>): its name in its own language, a tick
    /// when it is the chosen one (<see cref="GameSettings.Language"/>), a small square when not. Click / Enter / gamepad A
    /// chooses it. Built by <see cref="MenuSettings3D.BuildUI"/>.
    /// </summary>
    public class MenuLanguageRow : MonoBehaviour
    {
        [Tooltip("Language code, one of GameSettings.LanguageCodes.")]
        public string code;
        public Button button;
        public TMP_Text label;
        [Tooltip("Shown on the chosen language.")]
        public GameObject tick;
        [Tooltip("Shown on the other languages.")]
        public GameObject bullet;

        public static readonly Color Chosen = new Color(0.98f, 0.93f, 0.78f), Other = new Color(0.72f, 0.68f, 0.6f);

        public bool IsChosen => GameSettings.Language == code;

        public void Bind()
        {
            button.onClick.AddListener(() => GameSettings.Language = code); // GameSettings.Changed refreshes the list
            Refresh();
        }

        public void Refresh()
        {
            bool chosen = IsChosen;
            tick.SetActive(chosen);
            bullet.SetActive(!chosen);
            label.color = chosen ? Chosen : Other;
        }
    }
}
