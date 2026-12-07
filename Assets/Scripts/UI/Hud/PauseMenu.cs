using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoopGame
{
    /// <summary>
    /// In-game pause menu in the pixel-HUD look (built into LevelEssentials by PauseMenuBuilder). Esc / pad Start opens
    /// and closes it; pad B goes back one page. It is a LOCAL overlay: the game is co-op, so time keeps running
    /// (no Time.timeScale) and only this player's controls stop: the "Player" action map is off and
    /// <see cref="GameplayUI.IsMenuOpen"/> frees the cursor and stops the camera. Pages: main (Wznów, Ustawienia, Menu
    /// główne, Wyjdź z gry), settings (the title screen's <see cref="MenuSettingRow"/> rows on <see cref="GameSettings"/>,
    /// tabs Dźwięk / Sterowanie / Grafika, Q/E or LB/RB) and a yes/no confirmation before leaving.
    /// It does not open during cutscenes and story interludes (there Start / Enter skip) nor over another menu (weapon wheel).
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] GameObject content;
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform window;

        [Header("Main page")]
        [SerializeField] GameObject mainPage;
        [SerializeField] PauseMenuButton resumeButton;
        [SerializeField] PauseMenuButton settingsButton;
        [SerializeField] PauseMenuButton mainMenuButton;
        [SerializeField] PauseMenuButton quitButton;
        [SerializeField] TMP_Text statusText;

        [Header("Settings page")]
        [SerializeField] GameObject settingsPage;
        [SerializeField] Button[] tabButtons;
        [SerializeField] HudBevel[] tabPlates;
        [SerializeField] TMP_Text[] tabLabels;
        [SerializeField] GameObject[] tabPages;
        [SerializeField] PauseMenuButton settingsBackButton;
        [Tooltip("Gold frame put behind the focused settings row.")]
        [SerializeField] RectTransform rowFocus;

        [Header("Confirm page")]
        [SerializeField] GameObject confirmPage;
        [SerializeField] TMP_Text confirmTitle;
        [SerializeField] TMP_Text confirmText;
        [SerializeField] PauseMenuButton confirmYes;
        [SerializeField] PauseMenuButton confirmNo;

        enum Page { Main, Settings, Confirm }
        enum Leave { None, MainMenu, Quit }

        /// <summary>This player's pause menu is on screen.</summary>
        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IsOpen = false;

        Page page;
        Leave pendingLeave;
        bool leaving;
        int tab;
        float openTime;
        bool otherMenuOpen;      // another menu (weapon wheel, credits) held GameplayUI at the end of the last frame
        bool mapDisabledByUs;
        InputActionMap playerMap;
        MenuSettingRow[] rows;

        void Awake()
        {
            rows = GetComponentsInChildren<MenuSettingRow>(true);
            foreach (var row in rows) row.Bind();
            for (int i = 0; i < tabPages.Length; i++) ChainPage(tabPages[i].transform);

            resumeButton.onClick.AddListener(Close);
            settingsButton.onClick.AddListener(() => ShowPage(Page.Settings));
            mainMenuButton.onClick.AddListener(() => AskLeave(Leave.MainMenu));
            quitButton.onClick.AddListener(() => AskLeave(Leave.Quit));
            settingsBackButton.onClick.AddListener(BackFromSettings);
            confirmNo.onClick.AddListener(CancelLeave);
            confirmYes.onClick.AddListener(ConfirmLeave);
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int index = i;
                tabButtons[i].onClick.AddListener(() => { SoundManager.PlayUi(UiSound.Tab); SelectTab(index); });
            }
            content.SetActive(false);
        }

        void OnEnable() => GameSettings.Changed += RefreshRows;

        void OnDisable()
        {
            GameSettings.Changed -= RefreshRows;
            if (IsOpen) SetOpen(false, silent: true);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool esc = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            bool start = pad != null && pad.startButton.wasPressedThisFrame;

            if (!IsOpen)
            {
                if ((esc || start) && CanOpen()) SetOpen(true);
                return;
            }

            // A cutscene started meanwhile (the other player triggered it): it hides the screen canvases and owns the controls.
            if (CutsceneSystem.IsPlaying || (SceneFlow.Instance != null && SceneFlow.Instance.IsShowingInterlude))
            {
                SetOpen(false, silent: true);
                return;
            }

            // Somebody switched the player's controls back on while the menu is open (e.g. a cutscene ended): off again.
            if (playerMap != null && playerMap.enabled)
            {
                playerMap.Disable();
                mapDisabledByUs = true;
            }
            GameplayUI.IsMenuOpen = true;

            float t = Mathf.Clamp01((Time.unscaledTime - openTime) / 0.14f);
            float ease = 1f - (1f - t) * (1f - t);
            group.alpha = ease;
            float s = Mathf.Lerp(0.9f, 1f, ease);
            window.localScale = new Vector3(s, s, 1f);

            if (leaving) return;

            if (start || (esc && page == Page.Main))
            {
                SetOpen(false);
                return;
            }
            if (esc || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                Back();
                return;
            }

            if (page == Page.Settings)
            {
                int step = 0;
                if (keyboard != null && keyboard.qKey.wasPressedThisFrame) step = -1;
                if (keyboard != null && keyboard.eKey.wasPressedThisFrame) step = 1;
                if (pad != null && pad.leftShoulder.wasPressedThisFrame) step = -1;
                if (pad != null && pad.rightShoulder.wasPressedThisFrame) step = 1;
                if (step != 0)
                {
                    SoundManager.PlayUi(UiSound.Tab);
                    SelectTab(tab + step);
                    Focus(FirstOfTab());
                }
            }

            // Keys / pad after using the mouse: nothing focused, so give the page its first control back.
            var es = EventSystem.current;
            if (es != null && (es.currentSelectedGameObject == null || !es.currentSelectedGameObject.activeInHierarchy))
            {
                bool nav = (keyboard != null && (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame
                        || keyboard.wKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame))
                    || (pad != null && (pad.dpad.ReadValue().sqrMagnitude > 0.25f || pad.leftStick.ReadValue().sqrMagnitude > 0.25f));
                if (nav) Focus(DefaultFocus());
            }

            if (page == Page.Main) RefreshStatus();
            UpdateRowFocus();
            if (page == Page.Settings) UpdateScroll(keyboard, pad);
        }

        void LateUpdate()
        {
            if (!IsOpen) otherMenuOpen = GameplayUI.IsMenuOpen;
        }

        bool CanOpen()
        {
            if (otherMenuOpen || GameplayUI.IsMenuOpen) return false;
            if (CutsceneSystem.IsPlaying) return false;
            var flow = SceneFlow.Instance;
            if (flow != null && (flow.IsShowingInterlude || flow.IsTransitioning)) return false;
            return true;
        }

        void SetOpen(bool open, bool silent = false)
        {
            if (open == IsOpen) return;
            IsOpen = open;
            content.SetActive(open);
            if (open)
            {
                leaving = false;
                openTime = Time.unscaledTime;
                group.alpha = 0f;
                // A screen canvas a cutscene switched off stays off until it ends; the menu needs its own on.
                var canvas = GetComponent<Canvas>();
                if (canvas != null) canvas.enabled = true;

                if (playerMap == null && InputSystem.actions != null) playerMap = InputSystem.actions.FindActionMap("Player");
                if (playerMap != null && playerMap.enabled)
                {
                    playerMap.Disable();
                    mapDisabledByUs = true;
                }
                GameplayUI.IsMenuOpen = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                ShowPage(Page.Main);
                if (!silent) SoundManager.PlayUi(UiSound.Tab);
            }
            else
            {
                GameSettings.Save();
                // Controls back, unless a cutscene took them meanwhile (it gives them back when it ends).
                if (mapDisabledByUs && playerMap != null && !CutsceneSystem.ControlsLocked) playerMap.Enable();
                mapDisabledByUs = false;
                GameplayUI.IsMenuOpen = false;
                otherMenuOpen = false;
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                if (!silent) SoundManager.PlayUi(UiSound.Back);
            }
        }

        /// <summary>Button "Wznów" (also usable from other scripts).</summary>
        public void Close() => SetOpen(false);

        void Back()
        {
            switch (page)
            {
                case Page.Main: SetOpen(false); break;
                case Page.Settings: BackFromSettings(); break;
                case Page.Confirm: CancelLeave(); break;
            }
        }

        void ShowPage(Page next)
        {
            page = next;
            mainPage.SetActive(next == Page.Main);
            settingsPage.SetActive(next == Page.Settings);
            confirmPage.SetActive(next == Page.Confirm);
            if (next == Page.Settings)
            {
                SelectTab(tab);
                RefreshRows();
            }
            if (next == Page.Main) RefreshStatus();
            Focus(DefaultFocus());
        }

        void BackFromSettings()
        {
            GameSettings.Save();
            SoundManager.PlayUi(UiSound.Back);
            ShowPage(Page.Main);
            Focus(settingsButton);
        }

        Selectable DefaultFocus() => page switch
        {
            Page.Settings => FirstOfTab(),
            Page.Confirm => confirmNo,
            _ => resumeButton,
        };

        static void Focus(Selectable s)
        {
            if (s == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(s.gameObject);
        }

        // ---------- Settings ----------

        void SelectTab(int index)
        {
            tab = (index % tabPages.Length + tabPages.Length) % tabPages.Length;
            for (int i = 0; i < tabPages.Length; i++) tabPages[i].SetActive(i == tab);
            for (int i = 0; i < tabPlates.Length; i++)
            {
                bool on = i == tab;
                if (on) tabPlates[i].SetColors(new Color32(0xfd, 0xe0, 0x47, 255), new Color32(0xe0, 0xa8, 0x00, 255), new Color32(0xff, 0xfb, 0xe0, 255), new Color32(0xb0, 0x7c, 0x08, 255));
                else tabPlates[i].SetColors(new Color32(0x3f, 0x35, 0x23, 255), new Color32(0x29, 0x22, 0x1a, 255), new Color32(0x7a, 0x66, 0x38, 255), new Color32(0x17, 0x12, 0x0a, 255));
                tabLabels[i].color = on ? new Color32(0x1c, 0x19, 0x17, 255) : new Color32(0xfa, 0xcc, 0x15, 255);
            }
            // POWRÓT sits under the open tab's last row (and above its first one)
            var lines = Lines(tabPages[tab].transform);
            var nav = settingsBackButton.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = lines.Count > 0 ? lines[lines.Count - 1][0] : null;
            nav.selectOnDown = FirstOfTab();
            settingsBackButton.navigation = nav;
            if (lines.Count > 0)
            {
                foreach (var s in lines[lines.Count - 1]) { var n = s.navigation; n.selectOnDown = settingsBackButton; s.navigation = n; }
                foreach (var s in lines[0]) { var n = s.navigation; n.selectOnUp = settingsBackButton; s.navigation = n; }
            }
            var sr = tabPages[tab].GetComponentInChildren<ScrollRect>(true);
            if (sr != null) sr.verticalNormalizedPosition = 1f;
        }

        Selectable FirstOfTab()
        {
            var lines = Lines(tabPages[tab].transform);
            return lines.Count > 0 ? lines[0][0] : settingsBackButton;
        }

        static Selectable[] Controls(MenuSettingRow row) =>
            row.slider != null ? new Selectable[] { row.slider }
            : row.onButton != null ? new Selectable[] { row.onButton, row.offButton }
            : new Selectable[] { row.prevButton, row.nextButton };

        /// <summary>The focusable lines of a tab, top to bottom: setting rows (their controls) and key-list rows
        /// (<see cref="MenuBindingRow"/>, one Selectable each).</summary>
        static System.Collections.Generic.List<Selectable[]> Lines(Transform page)
        {
            var list = new System.Collections.Generic.List<Selectable[]>();
            foreach (var t in page.GetComponentsInChildren<Transform>(true))
            {
                if (t.TryGetComponent<MenuSettingRow>(out var row)) list.Add(Controls(row));
                else if (t.TryGetComponent<MenuBindingRow>(out _) && t.TryGetComponent<Selectable>(out var s)) list.Add(new[] { s });
            }
            return list;
        }

        /// <summary>Explicit up / down between the lines of one tab, left / right inside a row (a slider keeps left / right
        /// for its value), so the focus never leaves the menu.</summary>
        static void ChainPage(Transform page)
        {
            var lines = Lines(page);
            for (int r = 0; r < lines.Count; r++)
            {
                var c = lines[r];
                for (int i = 0; i < c.Length; i++)
                    c[i].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnUp = r > 0 ? lines[r - 1][0] : null,
                        selectOnDown = r < lines.Count - 1 ? lines[r + 1][0] : null,
                        selectOnLeft = i > 0 ? c[i - 1] : null,
                        selectOnRight = i < c.Length - 1 ? c[i + 1] : null,
                    };
            }
        }

        static Transform LineOf(GameObject sel)
        {
            if (sel == null) return null;
            var row = sel.GetComponentInParent<MenuSettingRow>();
            if (row != null) return row.transform;
            var bind = sel.GetComponentInParent<MenuBindingRow>();
            return bind != null ? bind.transform : null;
        }

        void UpdateRowFocus()
        {
            if (rowFocus == null) return;
            var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var line = page == Page.Settings ? LineOf(sel) : null;
            if (line == null || !line.gameObject.activeInHierarchy)
            {
                if (rowFocus.gameObject.activeSelf) rowFocus.gameObject.SetActive(false);
                return;
            }
            if (rowFocus.parent != line)
            {
                rowFocus.SetParent(line, false);
                rowFocus.SetAsFirstSibling();
                rowFocus.anchorMin = Vector2.zero;
                rowFocus.anchorMax = Vector2.one;
                rowFocus.offsetMin = new Vector2(2f, 1f);
                rowFocus.offsetMax = new Vector2(-2f, -1f);
            }
            if (!rowFocus.gameObject.activeSelf) rowFocus.gameObject.SetActive(true);
        }

        /// <summary>Scroll view of the open tab (Sterowanie): PageUp / PageDown and the right stick scroll it; after a move
        /// with keys / pad it keeps the focused line in view.</summary>
        void UpdateScroll(Keyboard keyboard, Gamepad pad)
        {
            var sr = tabPages[tab].GetComponentInChildren<ScrollRect>();
            if (sr == null) return;
            var content = sr.content;
            float view = sr.viewport.rect.height;
            float max = Mathf.Max(0f, content.rect.height - view);
            float dy = 0f;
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
            bool keysMoved = (keyboard != null && (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.leftStick.ReadValue().sqrMagnitude > 0.25f));
            if (keysMoved) followFocus = true;
            if (Mouse.current != null && Mouse.current.scroll.ReadValue().y != 0f) followFocus = false;
            if (dy != 0f) followFocus = false;
            var p = content.anchoredPosition;
            if (dy != 0f) p.y = Mathf.Clamp(p.y + dy, 0f, max);
            else if (followFocus)
            {
                var line = LineOf(EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null);
                if (line == null || !line.IsChildOf(content)) return;
                var b = RectTransformUtility.CalculateRelativeRectTransformBounds(sr.viewport, line);
                const float Margin = 6f;
                float top = sr.viewport.rect.yMax - Margin, bottom = sr.viewport.rect.yMin + Margin, shift = 0f;
                if (b.max.y > top) shift = top - b.max.y;
                else if (b.min.y < bottom) shift = bottom - b.min.y;
                if (Mathf.Abs(shift) < 0.5f) return;
                p.y = Mathf.Clamp(p.y + shift * (1f - Mathf.Exp(-16f * Time.unscaledDeltaTime)), 0f, max);
            }
            else return;
            content.anchoredPosition = p;
            sr.velocity = Vector2.zero;
        }

        bool followFocus;

        void RefreshRows()
        {
            if (rows == null) return;
            foreach (var row in rows) row.Refresh();
            foreach (var bind in GetComponentsInChildren<MenuBindingRow>(true)) bind.Refresh();
        }

        // ---------- Status line ----------

        void RefreshStatus()
        {
            if (statusText == null) return;
            int players = PlayerHealth.All.Count;
            HudText.Set(statusText, players > 1
                ? L10n.Get("pause.status") + "  -  " + L10n.Get("pause.players") + " <color=#facc15>" + players + "</color>"
                : L10n.Get("pause.status"));
        }

        // ---------- Leaving ----------

        static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;

        static bool HasPartner
        {
            get
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsListening) return false;
                if (nm.IsServer) return nm.ConnectedClientsIds.Count > 1;
                return true; // a client always has the host
            }
        }

        void AskLeave(Leave what)
        {
            pendingLeave = what;
            HudText.Set(confirmTitle, L10n.Get(what == Leave.Quit ? "pause.confirm.quit" : "pause.confirm.mainMenu"));
            string who = L10n.Get(!HasPartner ? "pause.confirm.solo" : IsHost ? "pause.confirm.host" : "pause.confirm.client");
            HudText.Set(confirmText, who);
            ShowPage(Page.Confirm);
        }

        void CancelLeave()
        {
            var from = pendingLeave == Leave.Quit ? quitButton : mainMenuButton;
            pendingLeave = Leave.None;
            SoundManager.PlayUi(UiSound.Back);
            ShowPage(Page.Main);
            Focus(from);
        }

        void ConfirmLeave()
        {
            if (leaving) return;
            leaving = true;
            confirmYes.interactable = confirmNo.interactable = false;
            HudText.Set(confirmText, L10n.Get("pause.disconnecting"));

            GameSettings.Save();
            if (pendingLeave == Leave.Quit) QuitGame();
            else BackToMainMenu();
        }

        /// <summary>Leaves the session (the host leaving ends it for both) and loads the title screen; NetworkBootstrap drops
        /// the persistent NetworkManager on the way. Without a network (a level opened on its own) it loads MainMenu directly.</summary>
        static void BackToMainMenu()
        {
            NetworkBootstrap.LeaveToMainMenu = true;
            var nm = NetworkManager.Singleton;
            if (FindAnyObjectByType<NetworkBootstrap>() != null && nm != null && nm.IsListening)
                NetworkBootstrap.LeaveGame();
            else
            {
                NetworkBootstrap.LeaveToMainMenu = false;
                SceneManager.LoadScene("MainMenu");
            }
        }

        static void QuitGame()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening) nm.Shutdown();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
