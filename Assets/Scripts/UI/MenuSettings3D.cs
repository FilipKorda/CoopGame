using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// Settings panel of the 3D title screen: a rusty metal board right of the signpost with the title "USTAWIENIA",
    /// four 3D tabs (Dźwięk, Sterowanie, Grafika, Język), a screen (world-space canvas) with the rows of the chosen tab
    /// (<see cref="MenuSettingRow"/>, values in <see cref="GameSettings"/>) and a "POWRÓT" button.
    /// <see cref="MainMenu3D"/> turns the camera to <see cref="cameraView"/> and calls <see cref="Open"/>; the panel grows
    /// up out of its base. Tabs: click, Q / E, gamepad LB / RB. Back: "POWRÓT", Esc, gamepad B. The rows take the mouse
    /// and the keyboard / gamepad through uGUI (arrows / d-pad, left / right change the value).
    /// "Sterowanie" also lists the keys of the game's actions (<see cref="MenuBindingRow"/>) in a scroll view: mouse wheel,
    /// scrollbar, PageUp / PageDown, right stick; the view follows the focused row.
    /// All texts are TextMeshPro (localizable).
    /// </summary>
    public class MenuSettings3D : MonoBehaviour
    {
        [Tooltip("Where the camera looks from while the panel is open.")]
        public Transform cameraView;
        [Tooltip("The part that grows when the panel opens (everything but the root).")]
        public Transform body;
        public Canvas canvas;
        public MenuButton3D[] tabs;
        [Tooltip("Neon frame of each tab, shown on the chosen one.")]
        public GameObject[] tabGlow;
        public GameObject[] pages;
        public MenuButton3D back;
        [Tooltip("Lanterns on chains: they come down from the ceiling while the panel opens and go back up.")]
        public Transform[] hanging;
        public float hangDrop = 6.5f;
        public float growTime = 0.45f;

        public bool IsOpen { get; private set; }
        public event Action Closed;

        Camera cam;
        int tab;
        float grow;
        bool keys, follow;
        ScrollRect[] scrolls;
        MenuButton3D hovered;
        Vector2 lastMouse;
        Vector3[] hangRest;

        MenuSettingRow[] rows;
        MenuLanguageRow[] languages;

        void Awake()
        {
            hangRest = new Vector3[hanging.Length];
            for (int i = 0; i < hanging.Length; i++) { hangRest[i] = hanging[i].localPosition; hanging[i].gameObject.SetActive(false); }
            rows = GetComponentsInChildren<MenuSettingRow>(true);
            foreach (var row in rows) row.Bind();
            languages = GetComponentsInChildren<MenuLanguageRow>(true);
            foreach (var language in languages) language.Bind();
            GameSettings.Changed += RefreshRows; // a quality preset changes the rows below it, a detail the preset
            L10n.Changed += RefreshTexts; // texts built in code (values, key names) follow the language
            foreach (var row in GetComponentsInChildren<MenuBindingRow>(true)) row.Refresh();
            scrolls = new ScrollRect[pages.Length];
            for (int i = 0; i < pages.Length; i++) scrolls[i] = pages[i].GetComponentInChildren<ScrollRect>(true);
            grow = 0f;
            body.localScale = new Vector3(1f, 0f, 1f);
            body.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            GameSettings.Changed -= RefreshRows;
            L10n.Changed -= RefreshTexts;
        }

        void RefreshTexts()
        {
            foreach (var row in rows) row.Refresh();
            foreach (var row in GetComponentsInChildren<MenuBindingRow>(true)) row.Refresh();
        }

        void RefreshRows()
        {
            if (!IsOpen) return;
            foreach (var row in rows) row.Refresh();
            foreach (var language in languages) language.Refresh();
        }

        public void Open(Camera camera, bool withKeys)
        {
            cam = camera;
            canvas.worldCamera = camera;
            IsOpen = true;
            keys = withKeys;
            body.gameObject.SetActive(true);
            foreach (var h in hanging) h.gameObject.SetActive(true);
            foreach (var row in GetComponentsInChildren<MenuSettingRow>(true)) row.Refresh();
            foreach (var row in GetComponentsInChildren<MenuBindingRow>(true)) row.Refresh();
            foreach (var sr in scrolls) if (sr != null) { sr.velocity = Vector2.zero; sr.content.anchoredPosition = Vector2.zero; }
            follow = withKeys;
            SelectTab(tab);
            if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            back.Press();
            GameSettings.Save();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Closed?.Invoke();
        }

        public void SelectTab(int index)
        {
            tab = (index + tabs.Length) % tabs.Length;
            for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == tab);
            for (int i = 0; i < tabGlow.Length; i++) tabGlow[i].SetActive(i == tab);
            if (keys) FocusFirstRow();
        }

        void FocusFirstRow()
        {
            if (EventSystem.current == null) return;
            GameObject first = null;
            foreach (var language in pages[tab].GetComponentsInChildren<MenuLanguageRow>())
                if (first == null || language.IsChosen) first = language.gameObject;
            var row = pages[tab].GetComponentInChildren<MenuSettingRow>();
            if (first == null && row != null) first = row.First.gameObject;
            EventSystem.current.SetSelectedGameObject(first);
        }

        void Update()
        {
            // grow / shrink (pivot at the floor), with a little overshoot when opening
            grow = Mathf.MoveTowards(grow, IsOpen ? 1f : 0f, Time.unscaledDeltaTime / growTime);
            float s = IsOpen ? EaseOutBack(grow) : grow * grow;
            body.localScale = new Vector3(Mathf.Lerp(0.6f, 1f, s), Mathf.Max(0.0001f, s), Mathf.Lerp(0.6f, 1f, s));
            float drop = Mathf.SmoothStep(0f, 1f, grow);
            for (int i = 0; i < hanging.Length; i++) hanging[i].localPosition = hangRest[i] + Vector3.up * (hangDrop * (1f - drop));
            if (!IsOpen)
            {
                if (grow <= 0f && body.gameObject.activeSelf)
                {
                    body.gameObject.SetActive(false);
                    foreach (var h in hanging) h.gameObject.SetActive(false);
                }
                return;
            }

            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;

            if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                Close();
                return;
            }

            int step = 0;
            if (keyboard != null && keyboard.qKey.wasPressedThisFrame) step = -1;
            if (keyboard != null && keyboard.eKey.wasPressedThisFrame) step = 1;
            if (pad != null && pad.leftShoulder.wasPressedThisFrame) step = -1;
            if (pad != null && pad.rightShoulder.wasPressedThisFrame) step = 1;
            bool navKey = (keyboard != null && (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.leftStick.ReadValue().sqrMagnitude > 0.25f));
            if (step != 0 || navKey)
            {
                bool wasKeys = keys;
                keys = true;
                follow = true;
                if (step != 0) { tabs[(tab + step + tabs.Length) % tabs.Length].Press(); SelectTab(tab + step); }
                else if (!wasKeys || EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null) FocusFirstRow();
            }

            ScrollPage(keyboard, pad, mouse);

            // mouse on the 3D tabs and the back button
            hovered = null;
            if (mouse != null && cam != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                if ((pos - lastMouse).sqrMagnitude > 4f) { keys = false; follow = false; }
                lastMouse = pos;
                if (Physics.Raycast(cam.ScreenPointToRay(pos), out var hit, 100f, ~0, QueryTriggerInteraction.Collide))
                {
                    var b = hit.collider.GetComponentInParent<MenuButton3D>();
                    if (b != null && (b == back || Array.IndexOf(tabs, b) >= 0)) hovered = b;
                }
                if (hovered != null && mouse.leftButton.wasPressedThisFrame)
                {
                    if (hovered == back) { Close(); return; }
                    hovered.Press();
                    SelectTab(Array.IndexOf(tabs, hovered));
                }
            }
            for (int i = 0; i < tabs.Length; i++) tabs[i].highlighted = i == tab || tabs[i] == hovered;
            back.highlighted = back == hovered;
        }

        /// <summary>Scroll view of the open tab: PageUp / PageDown and the right stick scroll it; after a move with the
        /// arrows / d-pad it follows the focused row.</summary>
        void ScrollPage(Keyboard keyboard, Gamepad pad, Mouse mouse)
        {
            var sr = scrolls != null && tab < scrolls.Length ? scrolls[tab] : null;
            if (sr == null) return;
            float view = sr.viewport.rect.height, dy = 0f;
            if (keyboard != null)
            {
                if (keyboard.pageDownKey.wasPressedThisFrame) dy += view * 0.8f;
                if (keyboard.pageUpKey.wasPressedThisFrame) dy -= view * 0.8f;
            }
            if (pad != null)
            {
                float y = pad.rightStick.ReadValue().y;
                if (Mathf.Abs(y) > 0.2f) dy -= y * 900f * Time.unscaledDeltaTime;
            }
            if (mouse != null && mouse.scroll.ReadValue().y != 0f) follow = false;
            if (dy != 0f) { follow = false; ScrollBy(sr, dy); return; }
            if (!follow || EventSystem.current == null) return;

            var sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null || !sel.transform.IsChildOf(sr.content)) return;
            Transform target = sel.transform;
            var settingRow = sel.GetComponentInParent<MenuSettingRow>();
            if (settingRow != null) target = settingRow.transform;
            var b = RectTransformUtility.CalculateRelativeRectTransformBounds(sr.viewport, target);
            const float Margin = 8f;
            float top = sr.viewport.rect.yMax - Margin, bottom = sr.viewport.rect.yMin + Margin, shift = 0f;
            if (b.max.y > top) shift = top - b.max.y;
            else if (b.min.y < bottom) shift = bottom - b.min.y;
            // the first / last row: all the way to the end, padding included
            if (target.parent == sr.content && target.GetSiblingIndex() == 0) shift = -sr.content.anchoredPosition.y;
            else if (target.parent == sr.content && target.GetSiblingIndex() == sr.content.childCount - 1)
                shift = Mathf.Max(0f, sr.content.rect.height - sr.viewport.rect.height) - sr.content.anchoredPosition.y;
            if (Mathf.Abs(shift) > 0.5f) ScrollBy(sr, shift * (1f - Mathf.Exp(-14f * Time.unscaledDeltaTime)));
        }

        static void ScrollBy(ScrollRect sr, float dy)
        {
            var content = sr.content;
            float max = Mathf.Max(0f, content.rect.height - sr.viewport.rect.height);
            var p = content.anchoredPosition;
            p.y = Mathf.Clamp(p.y + dy, 0f, max);
            content.anchoredPosition = p;
            sr.velocity = Vector2.zero;
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.4f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        // ---------- UI on the screen (built in the editor by MainMenu3DBuilder) ----------

        static readonly Color LabelColor = new Color(0.93f, 0.87f, 0.72f);
        static readonly Color FrameIdle = new Color(0.12f, 0.12f, 0.13f), FrameFocus = new Color(0.98f, 0.9f, 0.7f);

        /// <summary>
        /// Makes one page per tab under <paramref name="screen"/> (size in canvas units): the rows of labels and controls.
        /// Earlier children are removed first. <paramref name="labelMaterial"/>: TMP material preset of the labels.
        /// </summary>
        public void BuildUI(RectTransform screen, TMP_FontAsset font, Material labelMaterial)
        {
            for (int i = screen.childCount - 1; i >= 0; i--) DestroyImmediate(screen.GetChild(i).gameObject);
            var pageRows = PageRows;
            string[] pageNames = { "Page Dzwiek", "Page Sterowanie", "Page Grafika", "Page Jezyk" };
            pages = new GameObject[pageRows.Length];
            float w = screen.rect.width;
            for (int p = 0; p < pageRows.Length; p++)
            {
                var page = Rect(pageNames[p], screen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                pages[p] = page.gameObject;
                if (p == ControlsPage || pageRows[p].Length > PageFits)
                {
                    // more rows than the screen holds (Sterowanie: the settings, then the list of keys): a scroll view
                    var content = MakeScroll(page);
                    float cw = w - ScrollBarSpace;
                    bool narrow = p != ControlsPage; // Grafika: shorter labels, wider choices
                    foreach (var (text, setting) in pageRows[p])
                        Fit(MakeSettingRow(content, text, setting, cw, 12f, font, labelMaterial, narrow ? 304f : LabelW, narrow ? 30f : 38f), narrow ? 74f : RowH);
                    if (p == ControlsPage)
                    {
                        Fit(MakeBindingHeader(content, font, labelMaterial), 50f);
                        foreach (var (text, action) in ControlActions)
                            Fit(MakeBindingRow(content, text, action, font, labelMaterial), BindRowH);
                    }
                    ChainRows(content);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                    continue;
                }
                if (p == LanguagePage) MakeLanguageList(page, font, labelMaterial);
                for (int r = 0; r < pageRows[p].Length; r++)
                {
                    var (text, setting) = pageRows[p][r];
                    var rowRect = MakeSettingRow(page, text, setting, w, Pad, font, labelMaterial, LabelW, 38f);
                    rowRect.anchoredPosition = new Vector2(0, -Top - r * RowH);
                }
                ChainRows(page);
            }
        }

        /// <summary>The rows of the tabs Dźwięk, Sterowanie, Grafika, Język (label, setting). The in-game pause menu (PauseMenuBuilder)
        /// builds its tabs from the same list, so both show the same settings.</summary>
        public static readonly (string, MenuSettingRow.Setting)[][] PageRows =
        {
            new[] { ("Muzyka", MenuSettingRow.Setting.Music), ("Efekty", MenuSettingRow.Setting.Effects), ("Głos", MenuSettingRow.Setting.Voice), ("Wł/Wył", MenuSettingRow.Setting.SoundOn) },
            new[] { ("Czułość myszy", MenuSettingRow.Setting.MouseSensitivity), ("Czułość pada", MenuSettingRow.Setting.PadSensitivity), ("Odwróć oś Y", MenuSettingRow.Setting.InvertY) },
            new[]
            {
                ("Rozdzielczość", MenuSettingRow.Setting.Resolution), ("Pełny ekran", MenuSettingRow.Setting.FullScreen),
                ("Jakość grafiki", MenuSettingRow.Setting.Quality), ("Cienie", MenuSettingRow.Setting.Shadows),
                ("Antyaliasing", MenuSettingRow.Setting.AntiAliasing), ("Skala obrazu", MenuSettingRow.Setting.RenderScale),
                ("Post-processing", MenuSettingRow.Setting.PostProcessing), ("V-Sync", MenuSettingRow.Setting.VSync),
                ("Limit FPS", MenuSettingRow.Setting.FpsLimit),
            },
            Array.Empty<(string, MenuSettingRow.Setting)>(), // Język: a list of the languages (MakeLanguageList)
        };

        const int ControlsPage = 1, LanguagePage = 3, PageFits = 4;
        const float RowH = 88f, Top = 34f, LabelW = 330f, Pad = 34f, BindRowH = 58f, ScrollBarSpace = 34f;
        const float KeyX = 300f, KeyW = 156f, PadX = 458f, PadW = 140f;

        /// <summary>Actions shown in the key list of the "Sterowanie" tab (also in the pause menu) (name, action in the project's input actions).</summary>
        public static readonly (string, string)[] ControlActions =
        {
            ("Ruch", "Player/Move"), ("Rozglądanie", "Player/Look"), ("Skok", "Player/Jump"), ("Atak / strzał", "Player/Attack"),
            ("Celowanie", "Player/Aim"), ("Interakcja", "Player/Interact"), ("Bieg", "Player/Sprint"), ("Unik", "Player/Dodge"),
            ("Nurkowanie", "Player/Dive"), ("Poprzednia broń", "Player/Previous"), ("Następna broń", "Player/Next"),
            ("Menu broni", "Player/WeaponMenu"), ("Broń główna", "Player/SelectMainWeapon"), ("Broń dodatkowa", "Player/SelectSecondaryWeapon"),
        };

        /// <summary>A row with a label and the control of one setting, at the top of <paramref name="parent"/>.</summary>
        static RectTransform MakeSettingRow(RectTransform parent, string text, MenuSettingRow.Setting setting, float width, float padRight, TMP_FontAsset font, Material mat, float labelW, float labelSize)
        {
            var rowRect = Rect("Row " + text, parent, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, RowH));
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.anchoredPosition = Vector2.zero;
            var row = rowRect.gameObject.AddComponent<MenuSettingRow>();
            row.setting = setting;
            row.label = Text(Rect("Label", rowRect, new Vector2(0, 0), new Vector2(0, 1), new Vector2(Pad, 0), new Vector2(labelW - 14f, 0)), font, text, labelSize, TextAlignmentOptions.Left, mat);
            row.label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            row.label.enableAutoSizing = true; // long labels (e.g. "CZUŁOŚĆ MYSZY") shrink instead of running into the control
            row.label.fontSizeMin = Mathf.Min(26f, labelSize - 6f);
            row.label.fontSizeMax = labelSize;
            float cx = Pad + labelW, cw = width - cx - padRight;
            switch (setting)
            {
                case MenuSettingRow.Setting.SoundOn:
                case MenuSettingRow.Setting.InvertY:
                case MenuSettingRow.Setting.FullScreen:
                case MenuSettingRow.Setting.VSync:
                case MenuSettingRow.Setting.PostProcessing:
                    MakeSwitch(row, rowRect, cx + cw - 140f);
                    break;
                case MenuSettingRow.Setting.Quality:
                case MenuSettingRow.Setting.Language:
                case MenuSettingRow.Setting.Resolution:
                case MenuSettingRow.Setting.FpsLimit:
                case MenuSettingRow.Setting.Shadows:
                case MenuSettingRow.Setting.AntiAliasing:
                case MenuSettingRow.Setting.RenderScale:
                    MakeChoice(row, rowRect, cx, cw, font, mat);
                    break;
                default:
                    MakeSlider(row, rowRect, cx, cw);
                    break;
            }
            return rowRect;
        }

        /// <summary>Explicit keyboard / gamepad moves between the rows under <paramref name="parent"/> (in their order): up / down
        /// to the row above / below, left / right inside a row (switch squares, choice arrows; a slider keeps left / right for its
        /// value). Nothing leads out of the page, e.g. to the chat board of the menu.</summary>
        static void ChainRows(Transform parent)
        {
            var rows = new System.Collections.Generic.List<Selectable[]>();
            foreach (Transform child in parent)
            {
                var setting = child.GetComponent<MenuSettingRow>();
                if (setting != null)
                    rows.Add(setting.slider != null ? new Selectable[] { setting.slider }
                        : setting.onButton != null ? new Selectable[] { setting.onButton, setting.offButton }
                        : new Selectable[] { setting.prevButton, setting.nextButton });
                else if (child.GetComponent<MenuBindingRow>() != null)
                    rows.Add(new[] { child.GetComponent<Selectable>() });
                else if (child.TryGetComponent<MenuLanguageRow>(out var language))
                    rows.Add(new Selectable[] { language.button });
            }
            for (int r = 0; r < rows.Count; r++)
                for (int i = 0; i < rows[r].Length; i++)
                    rows[r][i].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnUp = r > 0 ? rows[r - 1][0] : null,
                        selectOnDown = r < rows.Count - 1 ? rows[r + 1][0] : null,
                        selectOnLeft = i > 0 ? rows[r][i - 1] : null,
                        selectOnRight = i < rows[r].Length - 1 ? rows[r][i + 1] : null,
                    };
        }

        /// <summary>"Język": one row per language of <see cref="GameSettings.LanguageCodes"/>, its name in its own language, a tick on
        /// the chosen one (<see cref="MenuLanguageRow"/>).</summary>
        static void MakeLanguageList(RectTransform page, TMP_FontAsset font, Material mat)
        {
            const float H = 70f;
            for (int i = 0; i < GameSettings.LanguageCodes.Length; i++)
            {
                string name = GameSettings.LanguageNames[i];
                var rect = Rect("Language " + name, page, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, H));
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0, -Top - i * (H + 6f));
                var bg = Rect("Highlight", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                bg.offsetMin = new Vector2(Pad - 14f, 3f);
                bg.offsetMax = new Vector2(-Pad + 14f, -3f);
                var bgImg = bg.gameObject.AddComponent<Image>();
                bgImg.color = Color.white;
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = bgImg;
                button.colors = new ColorBlock
                {
                    normalColor = new Color(1f, 1f, 1f, 0.035f),
                    highlightedColor = new Color(1f, 1f, 1f, 0.1f),
                    selectedColor = new Color(FrameFocus.r, FrameFocus.g, FrameFocus.b, 0.22f),
                    pressedColor = new Color(FrameFocus.r, FrameFocus.g, FrameFocus.b, 0.32f),
                    disabledColor = new Color(1f, 1f, 1f, 0.035f),
                    colorMultiplier = 1f,
                    fadeDuration = 0.08f,
                };

                var row = rect.gameObject.AddComponent<MenuLanguageRow>();
                row.code = GameSettings.LanguageCodes[i];
                row.button = button;
                var mark = Rect("Mark", rect, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(Pad + 8f, 0), new Vector2(36f, 36f));
                // tick of two bars (the font has no check mark glyph)
                var tick = Rect("Tick", mark, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Bar(tick, new Vector2(-6.5f, -3.5f), 15f, -42f);
                Bar(tick, new Vector2(5.5f, 2.5f), 27f, 50f);
                row.tick = tick.gameObject;
                var bullet = Rect("Bullet", mark, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
                var bulletImg = bullet.gameObject.AddComponent<Image>();
                bulletImg.color = MenuLanguageRow.Other;
                bulletImg.raycastTarget = false;
                row.bullet = bullet.gameObject;
                row.label = Text(Rect("Label", rect, new Vector2(0, 0), new Vector2(0, 1), new Vector2(Pad + 62f, 0), new Vector2(400f, 0)), font, name, 40f, TextAlignmentOptions.Left, mat);
                row.label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                row.Refresh();
            }

            static void Bar(RectTransform parent, Vector2 center, float length, float angle)
            {
                var bar = Rect("Bar", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), center, new Vector2(length, 7f));
                bar.localRotation = Quaternion.Euler(0, 0, angle);
                var img = bar.gameObject.AddComponent<Image>();
                img.color = MenuLanguageRow.Chosen;
                img.raycastTarget = false;
            }
        }

        static void Fit(RectTransform row, float height) => row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;

        /// <summary>Scroll view over the page with a scrollbar on the right; returns the content (rows go there, top to bottom).</summary>
        static RectTransform MakeScroll(RectTransform page)
        {
            var view = Rect("Scroll View", page, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            view.offsetMin = new Vector2(0f, 6f);
            view.offsetMax = new Vector2(-ScrollBarSpace, -6f);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0); // takes the mouse wheel / drag

            var content = Rect("Content", view, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, (int)Top - 6, 24);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bar = Rect("Scrollbar", page, new Vector2(1, 0), new Vector2(1, 1), Vector2.zero, new Vector2(16f, -28f));
            bar.pivot = new Vector2(1f, 0.5f);
            bar.anchoredPosition = new Vector2(-10f, 0f);
            bar.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.07f, 0.08f);
            var area = Rect("Sliding Area", bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            area.offsetMin = new Vector2(3f, 3f);
            area.offsetMax = new Vector2(-3f, -3f);
            var handle = Rect("Handle", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.color = Color.white;
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImg;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.colors = Colors(MenuSettingRow.SegmentOn, FrameFocus);
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return content;
        }

        static RectTransform MakeBindingHeader(RectTransform parent, TMP_FontAsset font, Material mat)
        {
            var rect = Rect("Header Klawisze", parent, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 50f));
            var color = new Color(0.62f, 0.58f, 0.5f);
            void Column(string name, string text, float x, float width, TextAlignmentOptions align)
            {
                var t = Text(Rect(name, rect, new Vector2(0, 0), new Vector2(0, 1), new Vector2(x, 0), new Vector2(width, 0)), font, text, 24f, align, mat);
                t.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                t.color = color;
                t.margin = new Vector4(0f, 0f, 0f, 12f);
            }
            Column("Akcja", "Akcja", Pad, 260f, TextAlignmentOptions.BottomLeft);
            Column("Klawiatura", "Klawiatura", KeyX, KeyW, TextAlignmentOptions.Bottom);
            Column("Pad", "Pad", PadX, PadW, TextAlignmentOptions.Bottom);
            var line = Rect("Line", rect, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 5f), new Vector2(-2f * Pad + 20f, 3f));
            var lineImg = line.gameObject.AddComponent<Image>();
            lineImg.color = new Color(0.62f, 0.58f, 0.5f, 0.6f);
            lineImg.raycastTarget = false;
            return rect;
        }

        /// <summary>One action of the key list: its name, keyboard / mouse keys and gamepad buttons (<see cref="MenuBindingRow"/>).
        /// The row takes the focus, so arrows / d-pad walk down the list and the view follows.</summary>
        static RectTransform MakeBindingRow(RectTransform parent, string text, string action, TMP_FontAsset font, Material mat)
        {
            var rect = Rect("Bind " + text, parent, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, BindRowH));
            var bg = Rect("Highlight", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bg.offsetMin = new Vector2(Pad - 14f, 3f);
            bg.offsetMax = new Vector2(-6f, -3f);
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = Color.white;
            var selectable = rect.gameObject.AddComponent<Selectable>();
            selectable.targetGraphic = bgImg;
            selectable.colors = new ColorBlock
            {
                normalColor = new Color(1f, 1f, 1f, 0.035f),
                highlightedColor = new Color(1f, 1f, 1f, 0.09f),
                selectedColor = new Color(FrameFocus.r, FrameFocus.g, FrameFocus.b, 0.22f),
                pressedColor = new Color(FrameFocus.r, FrameFocus.g, FrameFocus.b, 0.3f),
                disabledColor = new Color(1f, 1f, 1f, 0.035f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f,
            };

            var row = rect.gameObject.AddComponent<MenuBindingRow>();
            row.action = action;
            row.label = Text(Rect("Label", rect, new Vector2(0, 0), new Vector2(0, 1), new Vector2(Pad, 0), new Vector2(KeyX - Pad - 8f, 0)), font, text, 30f, TextAlignmentOptions.Left, mat);
            row.label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            row.label.enableAutoSizing = true; // longer names in other languages (Secondary weapon)
            row.label.fontSizeMax = 30f;
            row.label.fontSizeMin = 18f;
            TMP_Text Keys(string name, float x, float width, Color color)
            {
                var t = Text(Rect(name, rect, new Vector2(0, 0), new Vector2(0, 1), new Vector2(x, 0), new Vector2(width, 0)), font, "-", 28f, TextAlignmentOptions.Center, mat);
                t.fontStyle = FontStyles.Bold;
                t.color = color;
                t.enableAutoSizing = true;
                t.fontSizeMin = 14f;
                t.fontSizeMax = 28f;
                return t;
            }
            row.keyText = Keys("Keys", KeyX, KeyW, MenuSettingRow.SegmentOn);
            row.padText = Keys("Pad", PadX, PadW, new Color(0.6f, 0.78f, 0.85f));
            return rect;
        }

        static void MakeSlider(MenuSettingRow row, RectTransform rowRect, float x, float width)
        {
            const int Count = 12;
            const float H = 40f, Gap = 5f;
            var rect = Rect("Slider", rowRect, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(width, H + 20f));
            // invisible hit area over the whole bar
            rect.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            float segW = (width - (Count - 1) * Gap) / Count;
            row.segments = new Image[Count];
            for (int i = 0; i < Count; i++)
            {
                var seg = Rect("Segment " + (i + 1), rect, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(i * (segW + Gap), 0), new Vector2(segW, H * (0.7f + 0.3f * i / (Count - 1f))));
                var img = seg.gameObject.AddComponent<Image>();
                img.color = MenuSettingRow.SegmentOff;
                img.raycastTarget = false;
                row.segments[i] = img;
            }
            var area = Rect("Handle Slide Area", rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            area.offsetMin = new Vector2(segW * 0.5f, 0);
            area.offsetMax = new Vector2(-segW * 0.5f, 0);
            var handle = Rect("Handle", area, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(12, 0));
            handle.pivot = new Vector2(0.5f, 0.5f);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.color = Color.white;
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.colors = Colors(new Color(0.55f, 0.5f, 0.4f), FrameFocus);
            row.slider = slider;
        }

        static void MakeSwitch(MenuSettingRow row, RectTransform rowRect, float x)
        {
            (Button, Image) Square(string name, float px)
            {
                var frame = Rect(name, rowRect, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(px, 0), new Vector2(58, 58));
                var frameImg = frame.gameObject.AddComponent<Image>();
                frameImg.color = Color.white;
                var fill = Rect("Fill", frame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                fill.offsetMin = new Vector2(7, 7);
                fill.offsetMax = new Vector2(-7, -7);
                var fillImg = fill.gameObject.AddComponent<Image>();
                fillImg.raycastTarget = false;
                var mark = Rect("Mark", fill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12));
                var markImg = mark.gameObject.AddComponent<Image>();
                markImg.color = new Color(0, 0, 0, 0.35f);
                markImg.raycastTarget = false;
                var button = frame.gameObject.AddComponent<Button>();
                button.targetGraphic = frameImg;
                button.colors = Colors(FrameIdle, FrameFocus);
                return (button, fillImg);
            }
            (row.onButton, row.onFill) = Square("On", x);
            (row.offButton, row.offFill) = Square("Off", x + 82f);
        }

        static void MakeChoice(MenuSettingRow row, RectTransform rowRect, float x, float width, TMP_FontAsset font, Material mat)
        {
            Button Arrow(string name, string text, float px)
            {
                var r = Rect(name, rowRect, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(px, 0), new Vector2(58, 58));
                var img = r.gameObject.AddComponent<Image>();
                img.color = Color.white;
                var b = r.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                b.colors = Colors(new Color(0.3f, 0.36f, 0.3f), FrameFocus);
                var t = Text(Rect("Text", r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), font, text, 38f, TextAlignmentOptions.Center, mat);
                t.fontStyle = FontStyles.Bold;
                return b;
            }
            row.prevButton = Arrow("Prev", "<", x);
            row.nextButton = Arrow("Next", ">", x + width - 58f);
            row.valueText = Text(Rect("Value", rowRect, new Vector2(0, 0), new Vector2(0, 1), new Vector2(x + 64f, 0), new Vector2(width - 128f, 0)), font, "", 34f, TextAlignmentOptions.Center, mat);
            row.valueText.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            row.valueText.enableAutoSizing = true; // "1920×1080", "Bez limitu"
            row.valueText.fontSizeMin = 20f;
            row.valueText.fontSizeMax = 34f;
        }

        static ColorBlock Colors(Color normal, Color focus) => new ColorBlock
        {
            normalColor = normal,
            highlightedColor = focus,
            selectedColor = focus,
            pressedColor = Color.Lerp(focus, Color.white, 0.5f),
            disabledColor = new Color(0.3f, 0.3f, 0.3f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f,
        };

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        static TextMeshProUGUI Text(RectTransform rect, TMP_FontAsset font, string text, float size, TextAlignmentOptions align, Material mat)
        {
            var t = rect.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            if (mat != null) t.fontSharedMaterial = mat;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = LabelColor;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }
}
