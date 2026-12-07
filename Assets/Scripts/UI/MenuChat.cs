using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// Chat board of the 3D title screen: a world-space canvas on the stone panel left of the podium, with the message
    /// log and a field to type in (Enter sends). The title screen has no network session yet, so it shows the system
    /// messages and hints of the menu (<see cref="Post"/>, any script may add one) and echoes what this player types.
    /// The UI is TextMeshPro (localizable) and is made by <see cref="BuildUI"/> (run by the editor builder, so the board
    /// shows in the scene too).
    /// </summary>
    public class MenuChat : MonoBehaviour
    {
        public TMP_Text log;
        public TMP_InputField input;
        public int maxLines = 11;

        static MenuChat instance;
        readonly List<string> lines = new List<string>();

        public static readonly Color SystemColor = new Color(0.45f, 0.85f, 1f);
        public static readonly Color HintColor = new Color(1f, 0.82f, 0.35f);
        public static readonly Color PlayerColor = new Color(0.55f, 0.95f, 0.5f);

        void Awake()
        {
            instance = this;
            if (input != null) input.onSubmit.AddListener(OnSubmit);
            if (log != null) log.text = "";
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        IEnumerator Start()
        {
            var wait = new WaitForSecondsRealtime(0.6f);
            Post("SYSTEM", L10n.Get("chat.welcome"), SystemColor);
            yield return wait;
            Post("SYSTEM", L10n.Get("chat.twoPlayers"), SystemColor);
            yield return wait;
            Post("PORADA", L10n.Get("chat.tip.party"), HintColor);
            yield return wait;
            Post("PORADA", L10n.Get("chat.tip.ready"), HintColor);
            yield return wait;
            Post("PORADA", L10n.Get("chat.tip.keys"), HintColor);
        }

        // The authors code passes (SYSTEM, PORADA, GRUPA, ZAPIS, TY) in the selected language (String Table UI chat.author.*).
        static readonly System.Collections.Generic.Dictionary<string, string> AuthorKeys = new()
        {
            ["SYSTEM"] = "chat.author.system", ["PORADA"] = "chat.author.tip", ["GRUPA"] = "chat.author.party",
            ["ZAPIS"] = "chat.author.save", ["TY"] = "chat.author.you",
        };

        static string AuthorName(string author) => AuthorKeys.TryGetValue(author, out var key) ? L10n.Get(key) : author;

        /// <summary>Adds a line to the board (no board in this scene: ignored). The text may hold TMP rich text tags.</summary>
        public static void Post(string author, string text, Color color)
        {
            if (instance == null) return;
            instance.Add($"<color=#{ColorUtility.ToHtmlStringRGB(color)}>[{AuthorName(author)}]</color> {text}");
        }

        void Add(string line)
        {
            lines.Add(line);
            while (lines.Count > maxLines) lines.RemoveAt(0);
            if (log != null) log.text = string.Join("\n", lines);
        }

        void OnSubmit(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            // No rich text from the player: shown as typed.
            text = System.Text.RegularExpressions.Regex.Replace(text, "</?noparse>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            Post("TY", "<noparse>" + text + "</noparse>", PlayerColor);
            input.text = "";
            input.ActivateInputField();
        }

        /// <summary>True while the player types in the chat field (the menu keys must not react then).</summary>
        public static bool IsTyping => instance != null && instance.input != null && instance.input.isFocused;

        // ---------- UI (built in the editor by MainMenu3DBuilder) ----------

        /// <summary>
        /// Makes the board's UI under this canvas (size in canvas units, the canvas is scaled into metres): a "CZAT" tab,
        /// the log and the input line. Earlier children are removed first.
        /// </summary>
        public void BuildUI(TMP_FontAsset font, Vector2 size)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
            var root = (RectTransform)transform;
            root.sizeDelta = size;

            // Tab "CZAT" over the top left corner.
            var tab = Rect("Tab", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -10), new Vector2(150, 50));
            tab.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.2f, 0.27f);
            var tabText = Label(Rect("Text", tab, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, "CZAT", 30, TextAlignmentOptions.Center);
            tabText.fontStyle = FontStyles.Bold;
            var tab2 = Rect("Tab Empty", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(176, -10), new Vector2(110, 50));
            tab2.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.13f, 0.18f);

            // Log: bottom-aligned text that grows upwards, the oldest lines clipped by the mask at the top.
            var maskRect = Rect("Log Mask", root, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            maskRect.offsetMin = new Vector2(22, 92);
            maskRect.offsetMax = new Vector2(-40, -72);
            maskRect.gameObject.AddComponent<RectMask2D>();
            var logRect = Rect("Log", maskRect, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            log = Label(logRect, font, "", 24, TextAlignmentOptions.BottomLeft);
            log.textWrappingMode = TextWrappingModes.Normal;
            log.overflowMode = TextOverflowModes.Overflow;
            log.lineSpacing = 4f;
            log.text = "<color=#73D9FF>[SYSTEM]</color> Witaj w Co-op Adventure Duo!";

            // Scroll bar look on the right.
            var bar = Rect("Scroll", root, new Vector2(1, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            bar.offsetMin = new Vector2(-30, 96);
            bar.offsetMax = new Vector2(-14, -76);
            bar.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.15f, 0.2f);
            var thumb = Rect("Thumb", bar, new Vector2(0, 0), new Vector2(1, 0.3f), Vector2.zero, Vector2.zero);
            thumb.gameObject.AddComponent<Image>().color = new Color(0.42f, 0.48f, 0.55f);

            // Input line: field image, icon, text area (viewport with a mask) holding the placeholder and the text.
            var field = Rect("Input", root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 16), Vector2.zero);
            field.offsetMin = new Vector2(16, 16);
            field.offsetMax = new Vector2(-16, 76);
            field.pivot = new Vector2(0.5f, 0);
            field.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.1f, 0.14f);
            var icon = Rect("Icon", field, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(34, 26));
            icon.gameObject.AddComponent<Image>().color = new Color(0.75f, 0.8f, 0.85f);
            var area = Rect("Text Area", field, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            area.offsetMin = new Vector2(66, 4);
            area.offsetMax = new Vector2(-12, -4);
            area.gameObject.AddComponent<RectMask2D>();
            var hint = Label(Rect("Placeholder", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, "Napisz wiadomość...", 24, TextAlignmentOptions.Left);
            hint.fontStyle = FontStyles.Italic;
            hint.color = new Color(1, 1, 1, 0.35f);
            hint.textWrappingMode = TextWrappingModes.NoWrap;
            var text = Label(Rect("Text", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, "", 26, TextAlignmentOptions.Left);
            text.richText = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = hint;
            input.fontAsset = font;
            input.pointSize = 26;
            input.richText = false;
            input.characterLimit = 80;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.customCaretColor = true;
            input.caretColor = Color.white;
            input.caretWidth = 2;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        static TextMeshProUGUI Label(RectTransform rect, TMP_FontAsset font, string text, float size, TextAlignmentOptions anchor)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.alignment = anchor;
            label.color = new Color(0.92f, 0.93f, 0.95f);
            label.richText = true;
            label.raycastTarget = false;
            return label;
        }
    }
}
