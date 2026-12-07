using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoopGame
{
    /// <summary>
    /// The 3D title screen (built by MainMenu3DBuilder in the MainMenu scene): a stone temple hall, the two heroes on a
    /// podium under the title board, a signpost with the buttons "GRAJ WE DWOJE (CO-OP)", "USTAWIENIA", "WYJŚĆ" on the
    /// right and "ZAPROŚ ZNAJOMEGO" over the chat board on the left.
    /// The buttons are <see cref="MenuButton3D"/> signs: the mouse ray picks one (click = choose), arrows / W S / d-pad
    /// move the focus and Enter / Space / gamepad A choose. The actions are those of <see cref="MainMenu"/>.
    /// The camera drifts a little after the mouse and breathes; "USTAWIENIA" turns it to the settings panel
    /// (<see cref="MenuSettings3D"/>) and back when the panel closes.
    /// </summary>
    public class MainMenu3D : MonoBehaviour
    {
        public MainMenu menu;
        public Camera cam;
        [Tooltip("Keyboard / gamepad order (top to bottom).")]
        public MenuButton3D[] buttons;
        public float swayAngle = 1.6f, swayMove = 0.15f, swaySmooth = 3f;
        [Tooltip("Settings panel; the camera turns to its view while it is open.")]
        public MenuSettings3D settings;
        [Tooltip("Party panel \"GRUPA\": \"GRAJ WE DWOJE (CO-OP)\" opens it; GOTOWY / WYJDŹ / NOWA GRA go to it.")]
        public MenuParty3D party;
        public float viewTurnTime = 0.75f;

        Vector3 camPos;
        Quaternion camRot;
        Vector2 sway;
        int focus = -1;
        bool mouseDriven = true, busy;
        Vector2 lastMouse;
        float view; // 0 = menu shot, 1 = settings shot

        void Start()
        {
            if (cam == null) cam = Camera.main;
            camPos = cam.transform.position;
            camRot = cam.transform.rotation;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (settings != null) settings.Closed += () => SetFocus(focus);
            if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        }

        void Update()
        {
            MoveCamera();
            // KONTYNUUJ is dimmed while there's no save to continue, and always for the other player in a party (host only).
            foreach (var b in buttons)
                if (b != null && b.kind == MenuButton3D.Kind.Continue) b.interactable = party != null && !party.IsGuest && party.ContinueInfo != null;
            if (busy || (settings != null && settings.IsOpen) || MenuChat.IsTyping || (party != null && party.IsTyping))
            {
                if (settings != null && settings.IsOpen) Highlight(null);
                return;
            }

            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;

            // Mouse: the button under the pointer (not when it is over the chat board or other UI).
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                if ((pos - lastMouse).sqrMagnitude > 4f) mouseDriven = true;
                lastMouse = pos;
                if (mouseDriven)
                {
                    var hit = PointedButton(pos);
                    focus = hit != null ? System.Array.IndexOf(buttons, hit) : -1;
                    Highlight(hit);
                    if (hit != null && mouse.leftButton.wasPressedThisFrame) Choose(hit);
                }
            }

            // Keys / gamepad: move the focus, choose.
            int step = 0;
            if (keyboard != null)
            {
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) step = -1;
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) step = 1;
            }
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) step = -1;
                if (pad.dpad.down.wasPressedThisFrame) step = 1;
            }
            if (step != 0)
            {
                mouseDriven = false;
                SetFocus(NextShown(focus < 0 ? (step > 0 ? -1 : buttons.Length) : focus, step));
            }
            bool choose = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (focus >= buttons.Length || (focus >= 0 && !buttons[focus].gameObject.activeInHierarchy)) SetFocus(NextShown(focus, 1)); // its sign went away
            if (choose && !mouseDriven && focus >= 0) Choose(buttons[focus]);
            if (choose && focus < 0) { mouseDriven = false; SetFocus(NextShown(-1, 1)); }
        }

        MenuButton3D PointedButton(Vector2 screen)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return null;
            var ray = cam.ScreenPointToRay(screen);
            if (!Physics.Raycast(ray, out var hit, 200f, ~0, QueryTriggerInteraction.Collide)) return null;
            var button = hit.collider.GetComponentInParent<MenuButton3D>();
            return System.Array.IndexOf(buttons, button) >= 0 ? button : null;
        }

        // The next button that is shown (signs come and go with the party panel), going round.
        int NextShown(int from, int step)
        {
            for (int k = 1; k <= buttons.Length; k++)
            {
                int i = ((from + step * k) % buttons.Length + buttons.Length) % buttons.Length;
                if (buttons[i] != null && buttons[i].gameObject.activeInHierarchy) return i;
            }
            return -1;
        }

        void SetFocus(int index)
        {
            focus = index;
            Highlight(index >= 0 && index < buttons.Length && !mouseDriven ? buttons[index] : null);
        }

        void Highlight(MenuButton3D target)
        {
            foreach (var b in buttons) b.highlighted = b == target;
        }

        void Choose(MenuButton3D button)
        {
            button.Press();
            StartCoroutine(Run(button.kind));
        }

        IEnumerator Run(MenuButton3D.Kind kind)
        {
            if (kind == MenuButton3D.Kind.Settings)
            {
                yield return new WaitForSecondsRealtime(0.12f);
                Highlight(null);
                settings.Open(cam, !mouseDriven);
                yield break;
            }

            if (party != null)
            {
                switch (kind)
                {
                    case MenuButton3D.Kind.PlayCoop:
                        if (!party.IsOpen)
                        {
                            party.Open();
                            if (party.ContinueInfo is { } overwritten)
                                MenuChat.Post("ZAPIS", L10n.Format("chat.save.overwrite", overwritten), MenuChat.HintColor);
                        }
                        else if (party.CanStart) { SoundManager.PlayUi(UiSound.Start); party.StartGame(fromSave: false); }
                        else MenuChat.Post("GRUPA", L10n.Get("chat.party.newGameWhenReady"), MenuChat.HintColor);
                        yield break;
                    case MenuButton3D.Kind.Continue:
                        if (party.IsGuest)
                            MenuChat.Post("ZAPIS", L10n.Get("chat.save.hostOnly"), MenuChat.HintColor);
                        else if (party.ContinueInfo is not { } save)
                            MenuChat.Post("ZAPIS", L10n.Get("chat.save.none"), MenuChat.HintColor);
                        else if (!party.IsOpen)
                        {
                            party.Open();
                            MenuChat.Post("ZAPIS", L10n.Format("chat.save.last", save), MenuChat.SystemColor);
                        }
                        else if (party.CanStart) { SoundManager.PlayUi(UiSound.Start); party.StartGame(fromSave: true); }
                        else MenuChat.Post("GRUPA", L10n.Get("chat.party.continueWhenReady"), MenuChat.HintColor);
                        yield break;
                    case MenuButton3D.Kind.Ready: party.ToggleReady(); yield break;
                    case MenuButton3D.Kind.LeaveParty: party.Leave(); yield break;
                }
            }

            busy = true;
            switch (kind)
            {
                case MenuButton3D.Kind.PlayCoop: MenuChat.Post("SYSTEM", L10n.Get("chat.system.openingLobby"), MenuChat.SystemColor); break;
                case MenuButton3D.Kind.InviteFriend: MenuChat.Post("SYSTEM", L10n.Get("chat.system.creatingLobby"), MenuChat.SystemColor); break;
                case MenuButton3D.Kind.Quit: MenuChat.Post("SYSTEM", L10n.Get("chat.system.bye"), MenuChat.SystemColor); break;
            }
            yield return new WaitForSecondsRealtime(0.25f);
            switch (kind)
            {
                case MenuButton3D.Kind.PlayCoop: menu.StartAdventure(); break;
                case MenuButton3D.Kind.InviteFriend: menu.InviteFriend(); break;
                case MenuButton3D.Kind.Quit: menu.QuitGame(); break;
            }
            busy = false;
        }

        void MoveCamera()
        {
            Vector2 target = Vector2.zero;
            var mouse = Mouse.current;
            if (mouse != null && Screen.width > 0 && Screen.height > 0 && (settings == null || !settings.IsOpen))
            {
                Vector2 p = mouse.position.ReadValue();
                target = new Vector2(Mathf.Clamp(p.x / Screen.width, 0, 1) - 0.5f, Mathf.Clamp(p.y / Screen.height, 0, 1) - 0.5f) * 2f;
            }
            sway = Vector2.Lerp(sway, target, 1f - Mathf.Exp(-swaySmooth * Time.unscaledDeltaTime));
            float t = Time.unscaledTime;
            var breathe = new Vector3(Mathf.Sin(t * 0.37f) * 0.03f, Mathf.Sin(t * 0.53f) * 0.02f, 0f);

            // turn to the settings panel while it is open
            bool toSettings = settings != null && settings.IsOpen && settings.cameraView != null;
            view = Mathf.MoveTowards(view, toSettings ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, viewTurnTime));
            Vector3 basePos = camPos;
            Quaternion baseRot = camRot;
            if (view > 0f && settings != null && settings.cameraView != null)
            {
                float k = Mathf.SmoothStep(0f, 1f, view);
                basePos = Vector3.Lerp(camPos, settings.cameraView.position, k);
                baseRot = Quaternion.Slerp(camRot, settings.cameraView.rotation, k);
            }
            cam.transform.SetPositionAndRotation(
                basePos + baseRot * (new Vector3(sway.x, sway.y, 0f) * swayMove + breathe),
                baseRot * Quaternion.Euler(-sway.y * swayAngle * 0.6f, sway.x * swayAngle, 0f));
        }
    }
}
